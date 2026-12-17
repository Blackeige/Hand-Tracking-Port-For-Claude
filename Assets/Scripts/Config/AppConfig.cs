using System;
using System.Collections.Generic;

// Pure C# (no UnityEngine) so validation and profiles can be unit-tested outside Unity.
// Only settings that have a real runtime effect are exposed here.

[Serializable]
public class GraphicsConfig
{
    // 0 = native, 1..7 = 320x240 426x240 480x270 640x360 800x450 960x540 1280x720, 8 = custom
    public int resolutionPreset = 0;
    public int customWidth = 960;
    public int customHeight = 540;
    public int resolutionPercent = 100;        // 25..100, applied on top of the preset
    public bool perEyeIndependent = false;     // stereo only
    public int leftEyePercent = 100;           // 25..100, multiplies the common scale
    public int rightEyePercent = 100;
    public int textureMipLimit = 0;            // 0 full .. 3 eighth resolution
    public int anisotropic = 0;                // 0 off, 1 per-texture, 2 forced
    public int msaa = 1;                       // 1, 2, 4, 8
    public int shadows = 2;                    // 0 off, 1 hard, 2 soft
    public int shadowDistance = 20;            // metres
    public int shadowResolution = 1;           // 0 low .. 3 very high
    public int shadowCascades = 1;             // 1, 2, 4
    public int drawDistance = 200;             // camera far plane
    public float lodBias = 1.0f;
    public int maxLodLevel = 0;
    public int pixelLightCount = 2;
    public int shaderMaxLod = 600;             // 150 low / 300 medium / 600 full
    public int skinWeights = 4;                // 1, 2, 4 bones per vertex
}

[Serializable]
public class PerformanceConfig
{
    public int targetFps = 60;                 // 0 = unlimited (display rate)
    public bool vSync = false;
}

[Serializable]
public class PhysicsConfig
{
    public float fixedTimestep = 0.01f;        // original project: 0.005
    public int solverIterations = 10;          // original project: 10
    public int solverVelocityIterations = 15;  // original project: 30
    public float maxDeltaTime = 0.05f;         // Time.maximumDeltaTime, prevents catch-up spirals
    public bool continuousHands = true;        // ContinuousDynamic on hand bodies (original)
}

[Serializable]
public class TrackingConfig
{
    public bool enabled = true;
    public int source = 0;                     // 0 auto, 1 simulation, 2 touch, 3 camera
    public int cameraFacing = 0;               // 0 front, 1 back
    public int cameraWidth = 640;
    public int cameraHeight = 480;
    public int analysisHz = 30;                // frames sent to the landmarker per second
    public int pollHz = 60;                    // hub polling rate
    public float minConfidence = 0.5f;         // sensitivity (lower = more sensitive)
    public bool smoothing = true;
    public float smoothingMinCutoff = 1.5f;
    public float smoothingBeta = 0.4f;
    public float lostTimeout = 0.4f;
    public float maxDistanceM = 0.9f;          // detection distance (depth clamp)
    public int modelComplexity = 0;            // 0 fast (input reduced to 320 px wide), 1 precise (full capture resolution)
    public float cameraFovOverrideDeg = 0f;    // 0 = read from the camera; otherwise horizontal FOV used for depth (calibration)
    public int delegateType = 1;               // 0 CPU, 1 GPU
    public int maxHands = 2;
    public bool showLandmarks = false;
    public bool showSkeleton = false;
    public bool debug = false;
}

[Serializable]
public class VrConfig
{
    public bool stereo = true;                 // false = classic screen mode
    public float ipdMm = 64f;
    public float fovDeg = 90f;
    public float lensK1 = 0.22f;
    public float lensK2 = 0.24f;
    public float distortionZoom = 1.0f;
    public float viewSeparation = 0f;
    public float gyroSensitivity = 1f;
    public int gyroRollOffsetDeg = 90;         // 0, 90, 180, 270
}

[Serializable]
public class AdvancedConfig
{
    public bool showMonitor = false;
    public int monitorIntervalMs = 500;
}

[Serializable]
public class AppConfig
{
    public const int CurrentVersion = 1;
    public static readonly string[] ProfileNames = { "Ultra Performance", "Performance", "Équilibré", "Qualité", "Personnalisé" };
    public static readonly int[] FpsChoices = { 0, 20, 24, 30, 45, 60, 72 };
    public static readonly int[,] ResolutionPresets =
    {
        { 0, 0 }, { 320, 240 }, { 426, 240 }, { 480, 270 }, { 640, 360 }, { 800, 450 }, { 960, 540 }, { 1280, 720 }
    };

    public int version = CurrentVersion;
    public string profile = "Équilibré";
    public GraphicsConfig graphics = new GraphicsConfig();
    public PerformanceConfig performance = new PerformanceConfig();
    public PhysicsConfig physics = new PhysicsConfig();
    public TrackingConfig tracking = new TrackingConfig();
    public VrConfig vr = new VrConfig();
    public AdvancedConfig advanced = new AdvancedConfig();

    // ---------------------------------------------------------------- helpers
    static int Ci(int v, int lo, int hi, string name, List<string> log)
    { int r = v < lo ? lo : (v > hi ? hi : v); if (r != v && log != null) log.Add(name + ": " + v + " -> " + r); return r; }
    static float Cf(float v, float lo, float hi, string name, List<string> log)
    {
        float orig = v;
        bool invalid = float.IsNaN(v) || float.IsInfinity(v);
        if (invalid) v = lo;
        float r = v < lo ? lo : (v > hi ? hi : v);
        if ((invalid || r != v) && log != null) log.Add(name + ": " + orig + " -> " + r);
        return r;
    }
    static int Snap(int v, int[] allowed, string name, List<string> log)
    {
        int best = allowed[0];
        for (int i = 1; i < allowed.Length; i++) if (Math.Abs(allowed[i] - v) < Math.Abs(best - v)) best = allowed[i];
        if (best != v && log != null) log.Add(name + ": " + v + " -> " + best);
        return best;
    }

    /// <summary>Clamps every value to its legal range. Returns the list of corrections made.</summary>
    public List<string> Validate()
    {
        var log = new List<string>();
        if (graphics == null) { graphics = new GraphicsConfig(); log.Add("graphics reset"); }
        if (performance == null) { performance = new PerformanceConfig(); log.Add("performance reset"); }
        if (physics == null) { physics = new PhysicsConfig(); log.Add("physics reset"); }
        if (tracking == null) { tracking = new TrackingConfig(); log.Add("tracking reset"); }
        if (vr == null) { vr = new VrConfig(); log.Add("vr reset"); }
        if (advanced == null) { advanced = new AdvancedConfig(); log.Add("advanced reset"); }
        if (string.IsNullOrEmpty(profile)) { profile = "Personnalisé"; log.Add("profile reset"); }

        var g = graphics;
        g.resolutionPreset = Ci(g.resolutionPreset, 0, 8, "graphics.resolutionPreset", log);
        g.customWidth = Ci(g.customWidth, 160, 3840, "graphics.customWidth", log);
        g.customHeight = Ci(g.customHeight, 120, 2400, "graphics.customHeight", log);
        g.resolutionPercent = Ci(g.resolutionPercent, 25, 100, "graphics.resolutionPercent", log);
        g.leftEyePercent = Ci(g.leftEyePercent, 25, 100, "graphics.leftEyePercent", log);
        g.rightEyePercent = Ci(g.rightEyePercent, 25, 100, "graphics.rightEyePercent", log);
        g.textureMipLimit = Ci(g.textureMipLimit, 0, 3, "graphics.textureMipLimit", log);
        g.anisotropic = Ci(g.anisotropic, 0, 2, "graphics.anisotropic", log);
        g.msaa = Snap(g.msaa, new[] { 1, 2, 4, 8 }, "graphics.msaa", log);
        g.shadows = Ci(g.shadows, 0, 2, "graphics.shadows", log);
        g.shadowDistance = Ci(g.shadowDistance, 0, 100, "graphics.shadowDistance", log);
        g.shadowResolution = Ci(g.shadowResolution, 0, 3, "graphics.shadowResolution", log);
        g.shadowCascades = Snap(g.shadowCascades, new[] { 1, 2, 4 }, "graphics.shadowCascades", log);
        g.drawDistance = Ci(g.drawDistance, 5, 1000, "graphics.drawDistance", log);
        g.lodBias = Cf(g.lodBias, 0.1f, 4f, "graphics.lodBias", log);
        g.maxLodLevel = Ci(g.maxLodLevel, 0, 3, "graphics.maxLodLevel", log);
        g.pixelLightCount = Ci(g.pixelLightCount, 0, 4, "graphics.pixelLightCount", log);
        g.shaderMaxLod = Ci(g.shaderMaxLod, 100, 800, "graphics.shaderMaxLod", log);
        g.skinWeights = Snap(g.skinWeights, new[] { 1, 2, 4 }, "graphics.skinWeights", log);

        performance.targetFps = Snap(performance.targetFps, FpsChoices, "performance.targetFps", log);

        var p = physics;
        p.fixedTimestep = Cf(p.fixedTimestep, 0.004f, 0.04f, "physics.fixedTimestep", log);
        p.solverIterations = Ci(p.solverIterations, 1, 30, "physics.solverIterations", log);
        p.solverVelocityIterations = Ci(p.solverVelocityIterations, 1, 30, "physics.solverVelocityIterations", log);
        p.maxDeltaTime = Cf(p.maxDeltaTime, p.fixedTimestep, 0.3f, "physics.maxDeltaTime", log);

        var t = tracking;
        t.source = Ci(t.source, 0, 3, "tracking.source", log);
        t.cameraFacing = Ci(t.cameraFacing, 0, 1, "tracking.cameraFacing", log);
        t.cameraWidth = Snap(t.cameraWidth, new[] { 320, 640, 1280 }, "tracking.cameraWidth", log);
        t.cameraHeight = t.cameraWidth == 320 ? 240 : (t.cameraWidth == 640 ? 480 : 720);
        t.analysisHz = Ci(t.analysisHz, 5, 60, "tracking.analysisHz", log);
        t.pollHz = Ci(t.pollHz, 5, 120, "tracking.pollHz", log);
        t.minConfidence = Cf(t.minConfidence, 0.1f, 0.95f, "tracking.minConfidence", log);
        t.smoothingMinCutoff = Cf(t.smoothingMinCutoff, 0.05f, 10f, "tracking.smoothingMinCutoff", log);
        t.smoothingBeta = Cf(t.smoothingBeta, 0f, 5f, "tracking.smoothingBeta", log);
        t.lostTimeout = Cf(t.lostTimeout, 0f, 3f, "tracking.lostTimeout", log);
        t.maxDistanceM = Cf(t.maxDistanceM, 0.2f, 1.5f, "tracking.maxDistanceM", log);
        t.modelComplexity = Ci(t.modelComplexity, 0, 1, "tracking.modelComplexity", log);
        if (t.cameraFovOverrideDeg != 0f) t.cameraFovOverrideDeg = Cf(t.cameraFovOverrideDeg, 40f, 130f, "tracking.cameraFovOverrideDeg", log);
        t.delegateType = Ci(t.delegateType, 0, 1, "tracking.delegateType", log);
        t.maxHands = Ci(t.maxHands, 1, 2, "tracking.maxHands", log);

        var v = vr;
        v.ipdMm = Cf(v.ipdMm, 50f, 80f, "vr.ipdMm", log);
        v.fovDeg = Cf(v.fovDeg, 40f, 120f, "vr.fovDeg", log);
        v.lensK1 = Cf(v.lensK1, -0.1f, 0.6f, "vr.lensK1", log);
        v.lensK2 = Cf(v.lensK2, -0.1f, 0.6f, "vr.lensK2", log);
        v.distortionZoom = Cf(v.distortionZoom, 0.5f, 1.5f, "vr.distortionZoom", log);
        v.viewSeparation = Cf(v.viewSeparation, -0.3f, 0.3f, "vr.viewSeparation", log);
        v.gyroSensitivity = Cf(v.gyroSensitivity, 0.25f, 3f, "vr.gyroSensitivity", log);
        v.gyroRollOffsetDeg = Snap(v.gyroRollOffsetDeg, new[] { 0, 90, 180, 270 }, "vr.gyroRollOffsetDeg", log);

        advanced.monitorIntervalMs = Ci(advanced.monitorIntervalMs, 100, 5000, "advanced.monitorIntervalMs", log);
        return log;
    }

    // ---------------------------------------------------------------- profiles
    public static AppConfig CreateProfile(string name)
    {
        var c = new AppConfig();
        c.profile = name;
        var g = c.graphics; var pf = c.performance; var ph = c.physics; var t = c.tracking; var v = c.vr;
        switch (name)
        {
            case "Ultra Performance":
                g.resolutionPreset = 4; g.resolutionPercent = 100; g.textureMipLimit = 2; g.anisotropic = 0; g.msaa = 1;
                g.shadows = 0; g.shadowDistance = 0; g.drawDistance = 40; g.lodBias = 0.5f; g.maxLodLevel = 1;
                g.pixelLightCount = 1; g.shaderMaxLod = 150; g.skinWeights = 1;
                pf.targetFps = 30; pf.vSync = false;
                ph.fixedTimestep = 0.0166f; ph.solverIterations = 6; ph.solverVelocityIterations = 6; ph.continuousHands = false;
                t.analysisHz = 15; t.pollHz = 30; t.cameraWidth = 320; t.cameraHeight = 240; t.modelComplexity = 0; t.delegateType = 1;
                break;
            case "Performance":
                g.resolutionPreset = 6; g.textureMipLimit = 1; g.msaa = 1; g.shadows = 0; g.shadowDistance = 0;
                g.drawDistance = 80; g.lodBias = 0.7f; g.pixelLightCount = 1; g.shaderMaxLod = 300; g.skinWeights = 2;
                pf.targetFps = 45;
                ph.fixedTimestep = 0.0125f; ph.solverIterations = 8; ph.solverVelocityIterations = 10; ph.continuousHands = false;
                t.analysisHz = 24; t.pollHz = 45; t.cameraWidth = 640; t.cameraHeight = 480;
                break;
            case "Qualité":
                g.resolutionPreset = 0; g.textureMipLimit = 0; g.anisotropic = 1; g.msaa = 4; g.shadows = 2; g.shadowDistance = 30;
                g.shadowResolution = 2; g.shadowCascades = 2; g.drawDistance = 300; g.pixelLightCount = 3; g.shaderMaxLod = 600;
                pf.targetFps = 60;
                ph.fixedTimestep = 0.005f; ph.solverIterations = 10; ph.solverVelocityIterations = 30; ph.continuousHands = true; // original values
                t.analysisHz = 30; t.pollHz = 60; t.cameraWidth = 640; t.cameraHeight = 480; t.modelComplexity = 1;
                break;
            case "Équilibré":
            default:
                g.resolutionPreset = 7; g.textureMipLimit = 0; g.msaa = 1; g.shadows = 1; g.shadowDistance = 15;
                g.drawDistance = 150; g.pixelLightCount = 2;
                pf.targetFps = 60;
                ph.fixedTimestep = 0.01f; ph.solverIterations = 10; ph.solverVelocityIterations = 15; ph.continuousHands = true;
                t.analysisHz = 30; t.pollHz = 60;
                break;
        }
        c.Validate();
        return c;
    }

    public static bool IsPreset(string name)
    { return name == "Ultra Performance" || name == "Performance" || name == "Équilibré" || name == "Qualité"; }
}
