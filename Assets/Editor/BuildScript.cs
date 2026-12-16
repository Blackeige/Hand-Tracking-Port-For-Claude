#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Headless / CI Android build. Entry point: BuildScript.BuildAndroid
/// All player settings are applied from code so that the build does not depend on
/// hand-edited ProjectSettings.asset (which Unity rewrites when migrating 2019.3 -> 2021.3).
/// </summary>
public static class BuildScript
{
    public const string PackageName = "com.handphysics.cardboard";
    const string DefaultOutput = "Builds/Android/HandtrackingPhysics.apk";

    [MenuItem("Build/Android ARM64 APK")]
    public static void BuildAndroid()
    {
        string output = GetArg("-outputPath") ?? DefaultOutput;
        string dir = Path.GetDirectoryName(output);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        ApplyAndroidSettings();

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Launcher.unity", "Assets/Scenes/Main.unity" },
            locationPathName = output,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary s = report.summary;
        Debug.Log($"[BuildScript] result={s.result} size={s.totalSize} errors={s.totalErrors} warnings={s.totalWarnings} path={s.outputPath}");
        if (s.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    public static void ApplyAndroidSettings()
    {
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.buildAppBundle = false;

        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageName);
        PlayerSettings.productName = "Handtracking Physics VR";
        PlayerSettings.companyName = "HandPhysics";
        PlayerSettings.bundleVersion = "0.2.0";

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; // arm64-v8a only
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Low);
        PlayerSettings.stripEngineCode = true;

        // Adreno 610: GLES3 is the safest path. Vulkan is left as fallback only.
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

        // Gamma is much cheaper than Linear on mobile GPUs (documented in docs/PERFORMANCE.md).
        PlayerSettings.colorSpace = ColorSpace.Gamma;

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.Android.startInFullscreen = true;
        PlayerSettings.gpuSkinning = true;
        PlayerSettings.MTRendering = true;
        PlayerSettings.Android.useCustomKeystore = false; // debug keystore: fine for sideloading

        // Needed by PerformanceMonitor (FrameTimingManager). Done through the serialized property so the
        // build does not depend on a specific PlayerSettings API surface.
        var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (ps != null && ps.Length > 0)
        {
            var so = new SerializedObject(ps[0]);
            var prop = so.FindProperty("enableFrameTimingStats");
            if (prop != null) { prop.boolValue = true; so.ApplyModifiedProperties(); }
            else Debug.LogWarning("[BuildScript] enableFrameTimingStats property not found; GPU/CPU frame timings may read n/a");
        }
    }

    static string GetArg(string name)
    {
        string[] a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
            if (a[i] == name) return a[i + 1];
        return null;
    }
}
#endif
