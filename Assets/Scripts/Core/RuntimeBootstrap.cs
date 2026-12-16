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
        if (Object.FindObjectOfType<HandDebugDraw>() == null)
            new GameObject("HandDebugDraw").AddComponent<HandDebugDraw>();
        GameSettingsApplier.ApplyToScene(ConfigStore.Current);
        // HandCapsules creates its rigidbodies in Awake/Start: re-apply once everything exists.
        new GameObject("SettingsReapply").AddComponent<DeferredSettingsApply>();
    }
}

/// <summary>Re-applies scene settings one frame after load, then removes itself.</summary>
public sealed class DeferredSettingsApply : MonoBehaviour
{
    System.Collections.IEnumerator Start()
    {
        yield return null; yield return null;
        GameSettingsApplier.ApplyToScene(ConfigStore.Current);
        Destroy(gameObject);
    }
}
