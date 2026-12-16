using System.Text;
using UnityEngine;

/// <summary>
/// Real-time metrics. Only metrics that Android/Unity can really provide are reported;
/// anything unavailable on the device shows "n/a" instead of an invented value.
///  FPS / frame time ........ Time.unscaledDeltaTime (always available)
///  CPU / GPU frame time .... FrameTimingManager (needs "Frame Timing Stats"; GPU time needs timer-query support)
///  Managed heap ............ System.GC.GetTotalMemory
///  RAM free / total ........ ActivityManager.MemoryInfo (JNI, Android only)
///  Temperature ............. BATTERY temperature from the battery intent (CPU/GPU sensors are not exposed to apps)
/// </summary>
public sealed class PerformanceMonitor : MonoBehaviour
{
    public static PerformanceMonitor Instance { get; private set; }
    public static bool OverlayVisible;
    public static float IntervalSeconds = 0.5f;

    public float Fps, FrameMs, FpsMin1s;
    public double CpuMs = -1, CpuMainMs = -1, CpuRenderMs = -1, GpuMs = -1;
    public float ManagedMb, RamFreeMb = -1, RamTotalMb = -1, BatteryTempC = float.NaN;
    public string Text = "";

    readonly FrameTiming[] _ft = new FrameTiming[1];
    readonly StringBuilder _sb = new StringBuilder(512);
    float _acc, _accDt, _worstDt; int _frames;
    float _next;
    GUIStyle _style;
#if UNITY_ANDROID && !UNITY_EDITOR
    AndroidJavaObject _activity, _memInfo, _am, _filter;
#endif

    public static PerformanceMonitor Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("PerformanceMonitor");
        DontDestroyOnLoad(go);
        return go.AddComponent<PerformanceMonitor>();
    }

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        _accDt += dt; _frames++; if (dt > _worstDt) _worstDt = dt;
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Mathf.Max(0.1f, IntervalSeconds);
        FrameMs = _accDt / Mathf.Max(1, _frames) * 1000f;
        Fps = FrameMs > 0f ? 1000f / FrameMs : 0f;
        FpsMin1s = _worstDt > 0f ? 1f / _worstDt : 0f;
        _accDt = 0f; _frames = 0; _worstDt = 0f;

        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, _ft) > 0)
        {
            CpuMs = _ft[0].cpuFrameTime > 0 ? _ft[0].cpuFrameTime : -1;
            CpuMainMs = _ft[0].cpuMainThreadFrameTime > 0 ? _ft[0].cpuMainThreadFrameTime : -1;
            CpuRenderMs = _ft[0].cpuRenderThreadFrameTime > 0 ? _ft[0].cpuRenderThreadFrameTime : -1;
            GpuMs = _ft[0].gpuFrameTime > 0 ? _ft[0].gpuFrameTime : -1;
        }
        ManagedMb = System.GC.GetTotalMemory(false) / 1048576f;
        ReadAndroid();
        BuildText();
    }

    void ReadAndroid()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            if (_activity == null)
            {
                _activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");
                _am = _activity.Call<AndroidJavaObject>("getSystemService", "activity");
                _memInfo = new AndroidJavaObject("android.app.ActivityManager$MemoryInfo");
                _filter = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED");
            }
            _am.Call("getMemoryInfo", _memInfo);
            RamFreeMb = _memInfo.Get<long>("availMem") / 1048576f;
            RamTotalMb = _memInfo.Get<long>("totalMem") / 1048576f;
            using (var intent = _activity.Call<AndroidJavaObject>("registerReceiver", (AndroidJavaObject)null, _filter))
            {
                if (intent != null)
                {
                    int t = intent.Call<int>("getIntExtra", "temperature", int.MinValue);
                    BatteryTempC = t == int.MinValue ? float.NaN : t / 10f;
                }
            }
        }
        catch (System.Exception) { RamFreeMb = -1; }
#else
        RamTotalMb = SystemInfo.systemMemorySize;
#endif
    }

    static void Ms(StringBuilder sb, string label, double v)
    { sb.Append(label); if (v < 0) sb.Append("n/a"); else sb.Append(v.ToString("F1")).Append(" ms"); sb.Append('\n'); }

    void BuildText()
    {
        var sb = _sb; sb.Length = 0;
        sb.Append("FPS ").Append(Fps.ToString("F0")).Append("  (min ").Append(FpsMin1s.ToString("F0")).Append(")\n");
        sb.Append("Frame ").Append(FrameMs.ToString("F1")).Append(" ms\n");
        Ms(sb, "CPU ", CpuMs); Ms(sb, "CPU main ", CpuMainMs); Ms(sb, "CPU render ", CpuRenderMs); Ms(sb, "GPU ", GpuMs);
        sb.Append("Heap gérée ").Append(ManagedMb.ToString("F0")).Append(" Mo\n");
        sb.Append("RAM libre ");
        if (RamFreeMb < 0) sb.Append("n/a"); else sb.Append(RamFreeMb.ToString("F0")).Append(" / ").Append(RamTotalMb.ToString("F0")).Append(" Mo");
        sb.Append('\n');
        sb.Append("Temp. batterie ");
        if (float.IsNaN(BatteryTempC)) sb.Append("n/a"); else sb.Append(BatteryTempC.ToString("F1")).Append(" °C");
        sb.Append('\n');

        var rig = StereoRig.Instance;
        if (rig != null && rig.StereoEnabled)
            sb.Append("Résolution œil G ").Append(rig.LeftEyeResolution.x).Append('x').Append(rig.LeftEyeResolution.y)
              .Append("  D ").Append(rig.RightEyeResolution.x).Append('x').Append(rig.RightEyeResolution.y).Append('\n');
        else
            sb.Append("Résolution ").Append(Screen.width).Append('x').Append(Screen.height).Append('\n');

        var hub = HandTrackingHub.Instance;
        if (hub != null)
        {
            sb.Append("Tracking ").Append(hub.ActiveProviderName).Append(" — mains ").Append(hub.TrackedHandCount).Append("/2\n");
            float lat = hub.ActiveLatencyMs;
            sb.Append("Latence tracking ");
            if (lat < 0) sb.Append("n/a"); else sb.Append(lat.ToString("F0")).Append(" ms");
            sb.Append('\n');
        }
        Text = sb.ToString();
    }

    void OnGUI()
    {
        if (!OverlayVisible || string.IsNullOrEmpty(Text)) return;
        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 45), richText = false };
            _style.normal.textColor = Color.green;
        }
        var rig = StereoRig.Instance;
        float w = Screen.width, h = Screen.height;
        if (rig != null && rig.StereoEnabled)
        {   // same text in both eye halves so it is readable through the lenses
            GUI.Label(new Rect(w * 0.25f - w * 0.15f, h * 0.12f, w * 0.3f, h * 0.6f), Text, _style);
            GUI.Label(new Rect(w * 0.75f - w * 0.15f, h * 0.12f, w * 0.3f, h * 0.6f), Text, _style);
        }
        else GUI.Label(new Rect(16, 16, w * 0.5f, h * 0.6f), Text, _style);
    }
}
