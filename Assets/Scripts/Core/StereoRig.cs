using UnityEngine;

/// <summary>
/// Replaces OVRCameraRig/OVRManager. Provides:
///  - 3DoF head tracking from the gyroscope (Android rotation-vector, already fused with the accelerometer),
///  - true stereoscopic rendering: two cameras at +/- IPD/2, each rendering into its OWN render texture
///    (independent resolution per eye), composited side-by-side with a lens-distortion pass,
///  - a classic single-camera mode for troubleshooting.
/// Eye anchors are the scene's existing LeftEyeAnchor / CenterEyeAnchor / RightEyeAnchor.
/// </summary>
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public sealed class StereoRig : MonoBehaviour, IVRRenderer, IHeadTrackingProvider
{
    public static StereoRig Instance { get; private set; }

    [SerializeField] Transform trackingSpace, leftEyeAnchor, centerEyeAnchor, rightEyeAnchor;

    [Header("Stereo")]
    [SerializeField] bool stereoEnabled = true;
    [SerializeField, Range(0.05f, 0.08f)] float ipd = 0.064f;
    [SerializeField, Range(40f, 120f)] float fov = 90f;
    [SerializeField, Range(-0.1f, 0.6f)] float lensK1 = 0.22f;
    [SerializeField, Range(-0.1f, 0.6f)] float lensK2 = 0.24f;
    [SerializeField, Range(-0.3f, 0.3f)] float viewSeparation = 0f;   // shifts both views toward (-) / away from (+) the centre
    [SerializeField, Range(0.5f, 1.5f)] float distortionZoom = 1.0f;
    [SerializeField, Range(0.1f, 1f)] float leftScale = 0.75f, rightScale = 0.75f;
    [SerializeField] int msaa = 1;

    [Header("Head tracking")]
    [SerializeField, Range(0.25f, 3f)] float gyroSensitivity = 1f;
    [SerializeField] int gyroRollOffsetDeg = 90;   // must be validated on device (see docs/KNOWN_ISSUES.md)

    Camera _camL, _camC, _camR;
    RenderTexture _rtL, _rtR;
    StereoCompositor _compositor;
    Quaternion _headRot = Quaternion.identity, _recenter = Quaternion.identity;
    bool _gyroOk, _dirty = true;
    float _mouseYaw, _mouseePitch;
    int _lastW, _lastH;

    public Transform CenterEye => centerEyeAnchor;
    public bool IsAvailable => SystemInfo.supportsGyroscope;
    public Quaternion Orientation => _headRot;

    public bool StereoEnabled { get => stereoEnabled; set { stereoEnabled = value; _dirty = true; } }
    public float Ipd { get => ipd; set { ipd = Mathf.Clamp(value, 0.05f, 0.08f); } }
    public float Fov { get => fov; set { fov = Mathf.Clamp(value, 40f, 120f); _dirty = true; } }
    public float LensK1 { get => lensK1; set => lensK1 = value; }
    public float LensK2 { get => lensK2; set => lensK2 = value; }
    public float ViewSeparation { get => viewSeparation; set => viewSeparation = Mathf.Clamp(value, -0.3f, 0.3f); }
    public float DistortionZoom { get => distortionZoom; set => distortionZoom = Mathf.Clamp(value, 0.5f, 1.5f); }
    public float GyroSensitivity { get => gyroSensitivity; set => gyroSensitivity = Mathf.Clamp(value, 0.25f, 3f); }
    public int GyroRollOffsetDeg { get => gyroRollOffsetDeg; set => gyroRollOffsetDeg = value; }
    public int Msaa { get => msaa; set { msaa = value; _dirty = true; } }
    public float LeftScale => leftScale;
    public float RightScale => rightScale;
    public Vector2Int LeftEyeResolution => _rtL != null ? new Vector2Int(_rtL.width, _rtL.height) : Vector2Int.zero;
    public Vector2Int RightEyeResolution => _rtR != null ? new Vector2Int(_rtR.width, _rtR.height) : Vector2Int.zero;

    /// <summary>Independent render scale per eye (relative to the on-screen eye viewport).</summary>
    public void SetEyeScales(float left, float right)
    {
        leftScale = Mathf.Clamp(left, 0.1f, 1f); rightScale = Mathf.Clamp(right, 0.1f, 1f); _dirty = true;
    }

    public void Recenter()
    {
        // keep only the yaw of the current orientation
        Vector3 f = _headRot * Vector3.forward; f.y = 0f;
        if (f.sqrMagnitude < 1e-6f) return;
        _recenter = Quaternion.Inverse(Quaternion.LookRotation(f.normalized, Vector3.up));
    }

    void Awake()
    {
        Instance = this;
        if (trackingSpace == null) trackingSpace = transform.Find("TrackingSpace");
        if (leftEyeAnchor == null) leftEyeAnchor = Find("LeftEyeAnchor");
        if (centerEyeAnchor == null) centerEyeAnchor = Find("CenterEyeAnchor");
        if (rightEyeAnchor == null) rightEyeAnchor = Find("RightEyeAnchor");
        _camL = leftEyeAnchor.GetComponent<Camera>();
        _camC = centerEyeAnchor.GetComponent<Camera>();
        _camR = rightEyeAnchor.GetComponent<Camera>();

        foreach (var c in new[] { _camL, _camR })
        {
            c.CopyFrom(_camC);
            c.stereoTargetEye = StereoTargetEyeMask.None;
            c.depth = -10;
            c.allowMSAA = msaa > 1;
        }
        _camC.stereoTargetEye = StereoTargetEyeMask.None;
        var al = leftEyeAnchor.GetComponent<AudioListener>(); if (al != null) al.enabled = false;
        al = rightEyeAnchor.GetComponent<AudioListener>(); if (al != null) al.enabled = false;

        var cgo = new GameObject("VRCompositeCamera");
        cgo.transform.SetParent(transform, false);
        var cc = cgo.AddComponent<Camera>();
        cc.clearFlags = CameraClearFlags.SolidColor; cc.backgroundColor = Color.black;
        cc.cullingMask = 0; cc.depth = 100; cc.orthographic = true;
        cc.allowMSAA = false; cc.allowHDR = false; cc.useOcclusionCulling = false;
        cc.stereoTargetEye = StereoTargetEyeMask.None;
        _compositor = cgo.AddComponent<StereoCompositor>();
        _compositor.Init(this);

        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        _gyroOk = SystemInfo.supportsGyroscope;
        if (_gyroOk) Input.gyro.enabled = true;
    }

    Transform Find(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        Debug.LogError("StereoRig: missing child " + n); return null;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        ReleaseRT(ref _rtL); ReleaseRT(ref _rtR);
    }

    static void ReleaseRT(ref RenderTexture rt)
    {
        if (rt == null) return;
        rt.Release(); Destroy(rt); rt = null;
    }

    float _lastRecenter;

    void Update()
    {
        if (Input.touchCount == 3 && Time.unscaledTime - _lastRecenter > 1.5f && Input.GetTouch(2).phase == TouchPhase.Began)
        { Recenter(); _lastRecenter = Time.unscaledTime; }
        UpdateHead();
        if (_dirty || Screen.width != _lastW || Screen.height != _lastH) Apply();
        PlaceEyes();
    }

    void UpdateHead()
    {
        if (_gyroOk)
        {
            Quaternion a = Input.gyro.attitude;
            Quaternion q = Quaternion.Euler(90f, 0f, 0f) * new Quaternion(a.x, a.y, -a.z, -a.w);
            q = q * Quaternion.Euler(0f, 0f, gyroRollOffsetDeg);
            Quaternion rel = _recenter * q;
            _headRot = Mathf.Approximately(gyroSensitivity, 1f) ? rel
                     : Quaternion.SlerpUnclamped(Quaternion.identity, rel, gyroSensitivity);
        }
        else if (Input.GetMouseButton(1)) // desktop/editor fallback
        {
            _mouseYaw += Input.GetAxis("Mouse X") * 2f; _mouseePitch -= Input.GetAxis("Mouse Y") * 2f;
            _headRot = Quaternion.Euler(Mathf.Clamp(_mouseePitch, -89f, 89f), _mouseYaw, 0f);
        }
    }

    void PlaceEyes()
    {
        Vector3 c = centerEyeAnchor.localPosition;
        Quaternion q = _headRot;
        centerEyeAnchor.localRotation = q;
        leftEyeAnchor.localRotation = q; rightEyeAnchor.localRotation = q;
        float h = ipd * 0.5f;
        leftEyeAnchor.localPosition = c + q * new Vector3(-h, 0f, 0f);
        rightEyeAnchor.localPosition = c + q * new Vector3(h, 0f, 0f);
    }

    /// <summary>Re-creates render targets and camera state after a settings or screen change.</summary>
    void Apply()
    {
        _dirty = false; _lastW = Screen.width; _lastH = Screen.height;
        _camC.enabled = !stereoEnabled;
        _camL.enabled = stereoEnabled; _camR.enabled = stereoEnabled;
        _compositor.enabled = stereoEnabled;
        if (!stereoEnabled)
        {
            ReleaseRT(ref _rtL); ReleaseRT(ref _rtR);
            _camL.targetTexture = null; _camR.targetTexture = null;
            return;
        }
        int ew = Mathf.Max(64, Screen.width / 2), eh = Mathf.Max(64, Screen.height);
        int max = SystemInfo.maxTextureSize;
        Rebuild(ref _rtL, _camL, ew, eh, leftScale, max);
        Rebuild(ref _rtR, _camR, ew, eh, rightScale, max);
    }

    void Rebuild(ref RenderTexture rt, Camera cam, int ew, int eh, float scale, int max)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(ew * scale), 64, max);
        int h = Mathf.Clamp(Mathf.RoundToInt(eh * scale), 64, max);
        if (rt == null || rt.width != w || rt.height != h || rt.antiAliasing != Mathf.Max(1, msaa))
        {
            ReleaseRT(ref rt);
            rt = new RenderTexture(w, h, 16, RenderTextureFormat.Default)
            {
                antiAliasing = Mathf.Max(1, msaa), useMipMap = false, autoGenerateMips = false,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                name = cam.name + "_RT"
            };
            rt.Create();
        }
        cam.targetTexture = rt;
        cam.fieldOfView = fov;
        cam.aspect = (float)w / h;
    }

    public RenderTexture LeftRT => _rtL;
    public RenderTexture RightRT => _rtR;
}
