using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Applies an AppConfig to the running engine. Two phases:
///  ApplyGlobal  - before the gameplay scene loads (frame rate, quality, physics defaults, screen resolution)
///  ApplyToScene - after it loads (stereo rig, tracking hub, cameras, existing rigidbodies)
/// Every value here maps to a real engine API; nothing is a placeholder.
/// </summary>
public static class GameSettingsApplier
{
    static MediaPipeHandProvider _mp;
    public static float LastFrameScale { get; private set; } = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void EarlyApply()
    {
        // Covers opening the gameplay scene directly (editor, or no launcher): saved settings still apply first.
        ApplyGlobal(ConfigStore.Current, applyResolution: false);
    }

    /// <summary>Frame scale factor (0.1..1) relative to the native screen, from preset/custom size and percent.</summary>
    public static float ComputeFrameScale(GraphicsConfig g, int nativeW, int nativeH)
    {
        float s = 1f;
        if (g.resolutionPreset >= 1 && g.resolutionPreset <= 7)
            s = (float)AppConfig.ResolutionPresets[g.resolutionPreset, 1] / nativeH;
        else if (g.resolutionPreset == 8)
            s = Mathf.Min((float)g.customWidth / nativeW, (float)g.customHeight / nativeH);
        s *= g.resolutionPercent / 100f;
        return Mathf.Clamp(s, 0.1f, 1f); // never above the real screen
    }

    public static void ApplyGlobal(AppConfig c, bool applyResolution)
    {
        var g = c.graphics; var pf = c.performance; var ph = c.physics;

        // --- frame rate / vsync ---
        int refresh = Mathf.Max(30, Screen.currentResolution.refreshRate);
        int fps = pf.targetFps;
        if (fps > refresh) fps = refresh;                      // 72 FPS only if the panel can show it
        if (pf.vSync)
        {
            int target = fps > 0 ? fps : refresh;
            QualitySettings.vSyncCount = Mathf.Clamp(Mathf.RoundToInt(refresh / (float)target), 1, 4);
            Application.targetFrameRate = -1;
        }
        else
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fps > 0 ? fps : -1;
        }

        // --- quality ---
        QualitySettings.masterTextureLimit = g.textureMipLimit;
        QualitySettings.anisotropicFiltering = g.anisotropic == 0 ? AnisotropicFiltering.Disable
                                             : g.anisotropic == 1 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
        QualitySettings.shadows = g.shadows == 0 ? ShadowQuality.Disable : (g.shadows == 1 ? ShadowQuality.HardOnly : ShadowQuality.All);
        QualitySettings.shadowDistance = g.shadowDistance;
        QualitySettings.shadowResolution = (ShadowResolution)Mathf.Clamp(g.shadowResolution, 0, 3);
        QualitySettings.shadowCascades = g.shadowCascades;
        QualitySettings.lodBias = g.lodBias;
        QualitySettings.maximumLODLevel = g.maxLodLevel;
        QualitySettings.pixelLightCount = g.pixelLightCount;
        QualitySettings.skinWeights = g.skinWeights == 1 ? SkinWeights.OneBone : (g.skinWeights == 2 ? SkinWeights.TwoBones : SkinWeights.FourBones);
        QualitySettings.antiAliasing = c.vr.stereo ? 0 : (g.msaa == 1 ? 0 : g.msaa); // stereo: MSAA lives on the eye render textures
        Shader.globalMaximumLOD = g.shaderMaxLod;

        // --- physics defaults (affect bodies created after this call) ---
        Time.fixedDeltaTime = ph.fixedTimestep;
        Time.maximumDeltaTime = ph.maxDeltaTime;
        Physics.defaultSolverIterations = ph.solverIterations;
        Physics.defaultSolverVelocityIterations = ph.solverVelocityIterations;

        // --- screen resolution (classic mode only; in stereo the eye render textures are scaled instead) ---
        int nw = Mathf.Max(Screen.currentResolution.width, Screen.currentResolution.height);
        int nh = Mathf.Min(Screen.currentResolution.width, Screen.currentResolution.height);
        LastFrameScale = ComputeFrameScale(g, nw, nh);
        if (applyResolution && !c.vr.stereo)
        {
            int w = Mathf.Max(160, Mathf.RoundToInt(nw * LastFrameScale));
            int h = Mathf.Max(120, Mathf.RoundToInt(nh * LastFrameScale));
            Screen.SetResolution(w, h, true);
        }
    }

    public static void ApplyToScene(AppConfig c)
    {
        var g = c.graphics; var ph = c.physics; var v = c.vr; var t = c.tracking;

        // --- stereo rig ---
        var rig = StereoRig.Instance;
        if (rig != null)
        {
            rig.StereoEnabled = v.stereo;
            rig.Ipd = v.ipdMm / 1000f;
            rig.Fov = v.fovDeg;
            rig.LensK1 = v.lensK1; rig.LensK2 = v.lensK2;
            rig.DistortionZoom = v.distortionZoom;
            rig.ViewSeparation = v.viewSeparation;
            rig.GyroSensitivity = v.gyroSensitivity;
            rig.GyroRollOffsetDeg = v.gyroRollOffsetDeg;
            rig.Msaa = g.msaa;
            float s = LastFrameScale;
            float l = s * (g.perEyeIndependent ? g.leftEyePercent / 100f : 1f);
            float r = s * (g.perEyeIndependent ? g.rightEyePercent / 100f : 1f);
            rig.SetEyeScales(l, r);
        }

        // --- cameras ---
        foreach (var cam in Object.FindObjectsOfType<Camera>())
            if (cam.cullingMask != 0) cam.farClipPlane = g.drawDistance;

        // --- tracking hub ---
        var hub = HandTrackingHub.Instance;
        if (hub != null)
        {
            if (t.enabled && TrackingBackends.MediaPipeAvailable)
            {
                if (_mp == null) { _mp = new MediaPipeHandProvider(); hub.RegisterCameraProvider(_mp); }
                _mp.Configure(t);
            }
            var mode = t.enabled ? (HandTrackingHub.SourceMode)t.source : HandTrackingHub.SourceMode.Touch;
            hub.Configure(mode, t.smoothing, t.smoothingMinCutoff, t.smoothingBeta, t.pollHz, t.lostTimeout, t.minConfidence);
        }

        // --- debug / monitoring ---
        HandDebugDraw.ShowSkeleton = t.showSkeleton;
        HandDebugDraw.ShowLandmarks = t.showLandmarks;
        if (hub != null) hub.DebugLog = t.debug;
        PerformanceMonitor.OverlayVisible = c.advanced.showMonitor;
        PerformanceMonitor.IntervalSeconds = c.advanced.monitorIntervalMs / 1000f;
        if (c.advanced.showMonitor) PerformanceMonitor.Ensure();

        // --- bodies that already exist keep the old per-body solver values: update them explicitly ---
        foreach (var rb in Object.FindObjectsOfType<Rigidbody>())
        {
            rb.solverIterations = ph.solverIterations;
            rb.solverVelocityIterations = ph.solverVelocityIterations;
            if (!ph.continuousHands && rb.collisionDetectionMode == CollisionDetectionMode.ContinuousDynamic)
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        }
    }
}
