using UnityEngine;

/// <summary>Capabilities actually present in the running build.</summary>
public static class TrackingBackends
{
    static int _state; // 0 unknown, 1 yes, 2 no

    /// <summary>True when the Java MediaPipe bridge class is part of this APK (Android device only).</summary>
    public static bool MediaPipeAvailable
    {
        get
        {
            if (_state == 0) _state = Detect() ? 1 : 2;
            return _state == 1;
        }
    }

    /// <summary>Same as MediaPipeAvailable (kept for the launcher UI).</summary>
    public static bool MediaPipeCompiled => MediaPipeAvailable;

    static bool Detect()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            System.IntPtr cls = AndroidJNI.FindClass("com/handphysics/bridge/HandLandmarkerBridge");
            if (cls == System.IntPtr.Zero) { AndroidJNI.ExceptionClear(); return false; }
            AndroidJNI.DeleteLocalRef(cls);
            return true;
        }
        catch (System.Exception) { AndroidJNI.ExceptionClear(); return false; }
#else
        return false;
#endif
    }
}
