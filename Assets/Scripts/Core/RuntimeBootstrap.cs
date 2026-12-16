using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds the hardware-independent services to the gameplay scene without editing scene YAML:
/// as soon as a scene containing a StereoRig loads, a HandTrackingHub is created.
/// </summary>
public static class RuntimeBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register() { SceneManager.sceneLoaded += OnSceneLoaded; }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Object.FindObjectOfType<StereoRig>() == null) return; // launcher or other scene
        if (Object.FindObjectOfType<HandTrackingHub>() == null)
            new GameObject("HandTrackingHub").AddComponent<HandTrackingHub>();
    }
}
