using UnityEngine;

/// <summary>
/// Camera hand tracking through the Java bridge (Camera2 + MediaPipe HandLandmarker).
/// Android device only: in the editor or without the plugin classes IsAvailable is false and the
/// hub falls back to touch. 3D positions are ESTIMATED (see LandmarkMapper.Place).
/// </summary>
public sealed class MediaPipeHandProvider : IHandTrackingProvider
{
    const string BridgeClass = "com.handphysics.bridge.HandLandmarkerBridge";
    const int PerHand = 129;

    readonly Vector3[] _img = new Vector3[21], _world = new Vector3[21], _lm = new Vector3[21];
    readonly Vector3[][] _handLm = { new Vector3[21], new Vector3[21] };      // [0] left, [1] right, head-space metres
    readonly float[] _lastSeen = { -999f, -999f };
    readonly float[] _conf = new float[2];
    readonly bool[] _have = new bool[2];
    TrackingConfig _cfg = new TrackingConfig();
    float _latencyMs = -1f, _fov = 65f, _failedAt = -999f, _permAskedAt = -999f;
    bool _running, _failed;

    /// <summary>Phone camera position relative to the eyes (head space, metres). Documented default.</summary>
    public Vector3 CameraOffset = new Vector3(0f, 0f, 0.06f);

    public string ProviderName => "Caméra (MediaPipe)";
    public float EstimatedLatencyMs => _latencyMs;
    public string LastError { get; private set; } = "";
    public bool IsAvailable => TrackingBackends.MediaPipeAvailable && !_failed;

    public void Configure(TrackingConfig c)
    {
        bool restart = _running && (c.cameraFacing != _cfg.cameraFacing || c.cameraWidth != _cfg.cameraWidth || c.analysisHz != _cfg.analysisHz ||
                                    c.delegateType != _cfg.delegateType || c.maxHands != _cfg.maxHands || c.modelComplexity != _cfg.modelComplexity ||
                                    c.minConfidence != _cfg.minConfidence);
        _cfg = JsonUtility.FromJson<TrackingConfig>(JsonUtility.ToJson(c));
        if (restart) { StopTracking(); StartTracking(); }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    AndroidJavaObject _bridge;

    public void StartTracking()
    {
        _running = true; _failed = false;
        if (_bridge != null) return;
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
        {
            if (Time.unscaledTime - _permAskedAt > 5f)
            { _permAskedAt = Time.unscaledTime; UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera); }
            return; // retried on the next poll
        }
        try
        {
            var act = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");
            int inputW = _cfg.modelComplexity == 0 ? 320 : 0;   // "fast" = reduced input, "precise" = full capture resolution
            _bridge = new AndroidJavaObject(BridgeClass, act, _cfg.cameraFacing == 0, _cfg.cameraWidth, _cfg.cameraHeight,
                                            _cfg.maxHands, _cfg.delegateType == 1, _cfg.analysisHz, Mathf.Clamp(_cfg.minConfidence, 0.1f, 0.95f), inputW);
            if (!_bridge.Call<bool>("start"))
            {
                LastError = _bridge.Call<string>("getError"); Debug.LogWarning("[MediaPipe] start failed: " + LastError);
                _bridge.Dispose(); _bridge = null; _failed = true; _failedAt = Time.unscaledTime;
                return;
            }
            _fov = _cfg.cameraFovOverrideDeg > 1f ? _cfg.cameraFovOverrideDeg : _bridge.Call<float>("getHFovDeg");
        }
        catch (System.Exception e) { LastError = e.Message; Debug.LogWarning("[MediaPipe] " + e.Message); _bridge = null; _failed = true; }
    }

    public void StopTracking()
    {
        _running = false;
        if (_bridge != null) { try { _bridge.Call("stop"); _bridge.Dispose(); } catch { } _bridge = null; }
    }

    void Pump()
    {
        if (_bridge == null) { if (_running && !_failed) StartTracking(); return; }
        float[] r = _bridge.Call<float[]>("poll");
        if (r == null || r.Length < 3) return;
        _latencyMs = r[1];
        int n = (int)r[2];
        bool mirrored = _cfg.cameraFacing == 0;                 // selfie preview is mirrored
        var k = new LandmarkMapper.Intrinsics { hfovDeg = _fov, width = _cfg.cameraWidth, height = _cfg.cameraHeight };
        _have[0] = _have[1] = false;
        for (int h = 0; h < n && 3 + (h + 1) * PerHand <= r.Length; h++)
        {
            int o = 3 + h * PerHand;
            // MediaPipe assumes a mirrored input: with the (non-mirrored) rear camera its labels are swapped.
            bool isRight = mirrored ? r[o] > 0.5f : r[o] < 0.5f;
            for (int i = 0; i < 21; i++)
            {
                _img[i] = new Vector3(r[o + 2 + i * 3], r[o + 3 + i * 3], r[o + 4 + i * 3]);
                _world[i] = new Vector3(r[o + 65 + i * 3], r[o + 66 + i * 3], r[o + 67 + i * 3]);
            }
            float dist;
            if (!LandmarkMapper.Place(_img, _world, k, _cfg.maxDistanceM, mirrored, _lm, out dist)) continue;
            int slot = isRight ? 1 : 0;
            for (int i = 0; i < 21; i++) _handLm[slot][i] = _lm[i] + CameraOffset;
            _have[slot] = true; _conf[slot] = r[o + 1]; _lastSeen[slot] = Time.unscaledTime;
        }
    }
#else
    public void StartTracking() { _running = true; }
    public void StopTracking() { _running = false; }
    void Pump() { }
#endif

    float _lastPump = -1f;
    readonly Vector3[] _tmpPos = new Vector3[24];
    readonly Quaternion[] _tmpRot = new Quaternion[24];

    public bool TryGetHandPose(Handedness hand, Vector3[] bonePositions, Quaternion[] boneRotations, out HandTrackingState state)
    {
        state = default(HandTrackingState);
        if (!_running) return false;
        if (_lastPump != Time.unscaledTime) { _lastPump = Time.unscaledTime; Pump(); }
        int s = hand == Handedness.Right ? 1 : 0;
        float since = Time.unscaledTime - _lastSeen[s];
        if (since > 0.25f) { state.secondsSinceLost = since; return false; }   // hub applies its own loss timeout on top
        LandmarkMapper.ToBones(_handLm[s], hand, bonePositions, boneRotations);
        state.isTracked = true; state.confidence = _conf[s]; state.secondsSinceLost = 0f;
        return true;
    }
}
