using UnityEngine;

/// <summary>
/// Central, hardware-independent hand-tracking service. Polls the active provider
/// (camera / touch / simulation) at a configurable rate, smooths with a One Euro filter,
/// handles tracking loss, detects gestures, and exposes the result to HandSkeletonRig.
/// Poses are in HEAD space (metres: +X right, +Y up, +Z forward from the viewer).
/// No per-frame heap allocation.
/// </summary>
[DefaultExecutionOrder(-200)]
public sealed class HandTrackingHub : MonoBehaviour
{
    public const int BoneCount = (int)HandBoneId.Hand_End;
    public enum SourceMode { Auto = 0, Simulation = 1, Touch = 2, Camera = 3 }

    public static HandTrackingHub Instance { get; private set; }

    [SerializeField] SourceMode sourceMode = SourceMode.Auto;
    [SerializeField] bool smoothing = true;
    [SerializeField, Range(0.05f, 10f)] float smoothingMinCutoff = 1.5f;
    [SerializeField, Range(0f, 5f)] float smoothingBeta = 0.4f;
    [SerializeField, Range(1, 120)] int trackingRateHz = 60;
    [SerializeField, Range(0f, 3f)] float lostTimeout = 0.4f;
    [SerializeField, Range(0f, 1f)] float minConfidence = 0.35f;
    [SerializeField] bool driveHandAnchors = true;

    sealed class HandData
    {
        public readonly Vector3[] raw = new Vector3[BoneCount];
        public readonly Quaternion[] rawRot = new Quaternion[BoneCount];
        public readonly Vector3[] smooth = new Vector3[BoneCount];
        public readonly Quaternion[] smoothRot = new Quaternion[BoneCount];
        public readonly Vector3[] disp = new Vector3[BoneCount];
        public readonly Quaternion[] dispRot = new Quaternion[BoneCount];
        public readonly OneEuroFilter[] filter = new OneEuroFilter[BoneCount * 3];
        public HandTrackingState state;
        public HandGesture gesture;
        public float lastSeen = -999f;
        public bool hasPose;
        public Transform anchor;
        public HandData() { for (int i = 0; i < filter.Length; i++) filter[i] = new OneEuroFilter(); }
    }

    readonly HandData[] _hands = { new HandData(), new HandData() }; // 0 = left, 1 = right
    readonly SimulatedHandProvider _sim = new SimulatedHandProvider();
    readonly TouchHandProvider _touch = new TouchHandProvider();
    IHandTrackingProvider _camera;      // registered by the MediaPipe backend when present
    IHandTrackingProvider _active;
    float _pollTimer, _lastPollDt = 1f / 60f, _selectTimer;
    Transform _headSpace;

    public Transform HeadSpace
    {
        get
        {
            if (_headSpace == null)
            {
                var rig = StereoRig.Instance;
                if (rig != null && rig.CenterEye != null) _headSpace = rig.CenterEye;
                else if (Camera.main != null) _headSpace = Camera.main.transform;
            }
            return _headSpace;
        }
    }

    public bool DebugLog;
    public string ActiveProviderName => _active != null ? _active.ProviderName : "none";
    public bool HasCameraProvider => _camera != null;
    public float ActiveLatencyMs => _active != null ? _active.EstimatedLatencyMs : -1f;
    public int TrackedHandCount => (IsHandUsable(Handedness.Left) ? 1 : 0) + (IsHandUsable(Handedness.Right) ? 1 : 0);
    public HandGesture GetGesture(Handedness h) => _hands[h == Handedness.Right ? 1 : 0].gesture;
    public HandTrackingState GetState(Handedness h) => _hands[h == Handedness.Right ? 1 : 0].state;
    /// <summary>True while the hand is tracked or was seen less than lostTimeout seconds ago.</summary>
    public bool IsHandUsable(Handedness h)
    {
        var d = _hands[h == Handedness.Right ? 1 : 0];
        return d.hasPose && (Time.unscaledTime - d.lastSeen) <= lostTimeout;
    }

    // ---- configuration (called by SettingsApplier) ----
    public void Configure(SourceMode mode, bool smooth, float minCutoff, float beta, int rateHz,
                          float lostTimeoutSeconds, float confidenceThreshold)
    {
        sourceMode = mode; smoothing = smooth;
        smoothingMinCutoff = Mathf.Clamp(minCutoff, 0.05f, 10f);
        smoothingBeta = Mathf.Clamp(beta, 0f, 5f);
        trackingRateHz = Mathf.Clamp(rateHz, 1, 120);
        lostTimeout = Mathf.Clamp(lostTimeoutSeconds, 0f, 3f);
        minConfidence = Mathf.Clamp01(confidenceThreshold);
        _selectTimer = 0f; // force re-selection
    }

    public void RegisterCameraProvider(IHandTrackingProvider p) { _camera = p; _selectTimer = 0f; }

    void Awake()
    {
        Instance = this;
        _hands[0].anchor = FindAnchor("LeftHandAnchor");
        _hands[1].anchor = FindAnchor("RightHandAnchor");
    }

    static Transform FindAnchor(string n) { var g = GameObject.Find(n); return g != null ? g.transform : null; }

    void OnDestroy() { if (Instance == this) Instance = null; if (_active != null) _active.StopTracking(); }

    void SelectProvider()
    {
        IHandTrackingProvider want;
        switch (sourceMode)
        {
            case SourceMode.Simulation: want = _sim; break;
            case SourceMode.Touch: want = _touch; break;
            case SourceMode.Camera: want = (_camera != null && _camera.IsAvailable) ? _camera : _touch; break;
            default: // Auto: camera when available and seeing a hand, otherwise touch
                bool camSees = _camera != null && _camera.IsAvailable &&
                               (IsHandUsable(Handedness.Left) || IsHandUsable(Handedness.Right) || _active == _camera);
                want = camSees ? _camera : _touch;
                if (_camera != null && _camera.IsAvailable && _active == null) want = _camera;
                break;
        }
        if (want == _active) return;
        if (_active != null) _active.StopTracking();
        _active = want;
        _active.StartTracking();
        if (DebugLog) Debug.Log("[Hands] active provider: " + _active.ProviderName);
    }

    void Update()
    {
        float udt = Time.unscaledDeltaTime;
        _selectTimer -= udt;
        if (_selectTimer <= 0f) { _selectTimer = 0.5f; SelectProvider(); }
        if (_active == null) return;

        _pollTimer += udt;
        float interval = 1f / Mathf.Max(1, trackingRateHz);
        if (_pollTimer >= interval)
        {
            _lastPollDt = _pollTimer; _pollTimer = 0f;
            Poll(_hands[0], Handedness.Left, _lastPollDt);
            Poll(_hands[1], Handedness.Right, _lastPollDt);
        }
        // display interpolation so low tracking rates do not look steppy
        float tau = Mathf.Max(0.004f, _lastPollDt * 0.5f);
        float a = 1f - Mathf.Exp(-udt / tau);
        for (int h = 0; h < 2; h++)
        {
            var d = _hands[h];
            if (!d.hasPose) continue;
            for (int i = 0; i < BoneCount; i++)
            {
                d.disp[i] = Vector3.Lerp(d.disp[i], d.smooth[i], a);
                d.dispRot[i] = Quaternion.Slerp(d.dispRot[i], d.smoothRot[i], a);
            }
            DriveAnchor(d);
        }
    }

    void Poll(HandData d, Handedness hand, float dt)
    {
        HandTrackingState st;
        bool ok = _active.TryGetHandPose(hand, d.raw, d.rawRot, out st) && st.isTracked && st.confidence >= minConfidence;
        float now = Time.unscaledTime;
        if (ok)
        {
            Filter(d, dt, !d.hasPose || (now - d.lastSeen) > lostTimeout);
            d.lastSeen = now;
            HandGestures.Analyze(d.smooth, ref d.gesture);
            if (!d.hasPose)
            {
                System.Array.Copy(d.smooth, d.disp, BoneCount);
                System.Array.Copy(d.smoothRot, d.dispRot, BoneCount);
                d.hasPose = true;
            }
        }
        st.isTracked = ok;
        st.secondsSinceLost = ok ? 0f : (d.hasPose ? now - d.lastSeen : float.MaxValue);
        d.state = st;
    }

    void Filter(HandData d, float dt, bool reset)
    {
        float rotAlpha = 1f - Mathf.Exp(-dt * 2f * Mathf.PI * smoothingMinCutoff * 4f);
        for (int i = 0; i < BoneCount; i++)
        {
            if (!smoothing || reset)
            {
                d.smooth[i] = d.raw[i]; d.smoothRot[i] = d.rawRot[i];
                for (int k = 0; k < 3; k++) { var f = d.filter[i * 3 + k]; f.Reset(); f.Filter(d.raw[i][k], dt); }
                continue;
            }
            for (int k = 0; k < 3; k++)
            {
                var f = d.filter[i * 3 + k];
                f.MinCutoff = smoothingMinCutoff; f.Beta = smoothingBeta;
                Vector3 s = d.smooth[i]; s[k] = f.Filter(d.raw[i][k], dt); d.smooth[i] = s;
            }
            d.smoothRot[i] = Quaternion.Slerp(d.smoothRot[i], d.rawRot[i], rotAlpha);
        }
    }

    void DriveAnchor(HandData d)
    {
        if (!driveHandAnchors || d.anchor == null) return;
        Transform head = HeadSpace;
        if (head == null) return;
        int w = (int)HandBoneId.Hand_WristRoot;
        d.anchor.SetPositionAndRotation(head.TransformPoint(d.disp[w]), head.rotation * d.dispRot[w]);
    }

    /// <summary>Copies the display pose (head space) into the caller's arrays. No allocation.</summary>
    public bool TryCopyPose(Handedness hand, Vector3[] pos, Quaternion[] rot, out HandTrackingState state)
    {
        var d = _hands[hand == Handedness.Right ? 1 : 0];
        state = d.state;
        if (!d.hasPose) return false;
        System.Array.Copy(d.disp, pos, BoneCount);
        System.Array.Copy(d.dispRot, rot, BoneCount);
        return true;
    }
}
