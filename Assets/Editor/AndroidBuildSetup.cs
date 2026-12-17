#if UNITY_EDITOR
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Makes the MediaPipe Java bridge buildable without hand-editing Gradle files:
///  1) copies Unity's own mainTemplate.gradle (matching this exact Unity version) into the project
///     and adds the MediaPipe Tasks dependency,
///  2) adds the camera permission / features to the generated AndroidManifest.
/// UNVERIFIED on a real build in this repository's history: check the first CI log (see docs/KNOWN_ISSUES.md).
/// </summary>
public sealed class AndroidBuildSetup : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
{
    public const string MediaPipeDependency = "implementation 'com.google.mediapipe:tasks-vision:0.10.14'";
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android) return;
        string dst = "Assets/Plugins/Android/mainTemplate.gradle";
        if (!File.Exists(dst))
        {
            string src = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer/Tools/GradleTemplates/mainTemplate.gradle");
            if (!File.Exists(src)) { Debug.LogError("[AndroidBuildSetup] Unity gradle template not found: " + src); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(src, dst);
        }
        string text = File.ReadAllText(dst);
        if (!text.Contains("com.google.mediapipe:tasks-vision"))
        {
            if (!text.Contains("**DEPS**")) { Debug.LogError("[AndroidBuildSetup] **DEPS** marker not found in mainTemplate.gradle"); return; }
            text = text.Replace("**DEPS**", "    " + MediaPipeDependency + "\n**DEPS**");
            File.WriteAllText(dst, text);
            AssetDatabase.Refresh();
            Debug.Log("[AndroidBuildSetup] MediaPipe dependency added to mainTemplate.gradle");
        }
    }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
        if (!File.Exists(manifest)) { Debug.LogWarning("[AndroidBuildSetup] manifest not found at " + manifest); return; }
        const string ns = "http://schemas.android.com/apk/res/android";
        var doc = new XmlDocument(); doc.Load(manifest);
        XmlNode root = doc.DocumentElement;
        AddUnique(doc, root, "uses-permission", "android:name", "android.permission.CAMERA", ns, null);
        AddUnique(doc, root, "uses-feature", "android:name", "android.hardware.camera", ns, "false");
        AddUnique(doc, root, "uses-feature", "android:name", "android.hardware.sensor.gyroscope", ns, "false");
        doc.Save(manifest);
    }

    static void AddUnique(XmlDocument doc, XmlNode root, string tag, string attr, string value, string ns, string required)
    {
        foreach (XmlNode n in root.ChildNodes)
            if (n.Name == tag && n.Attributes != null && n.Attributes[attr] != null && n.Attributes[attr].Value == value) return;
        XmlElement e = doc.CreateElement(tag);
        e.SetAttribute("name", ns, value);
        if (required != null) e.SetAttribute("required", ns, required);
        root.AppendChild(e);
    }
}
#endif
