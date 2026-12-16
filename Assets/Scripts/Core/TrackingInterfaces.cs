using UnityEngine;

/// <summary>Quality/state of one tracked hand for the current frame.</summary>
public struct HandTrackingState
{
    public bool isTracked;
    public float confidence;      // 0..1
    public float secondsSinceLost; // 0 while tracked
}

/// <summary>Skeleton consumed by HandCapsules (replaces OVRSkeleton).</summary>
public interface IHandSkeleton
{
    Handedness Handedness { get; }
    bool IsInitialized { get; }
    HandTrackingState State { get; }
    /// <summary>Bone transform indexed by (int)HandBoneId; never null once IsInitialized.</summary>
    Transform GetBone(HandBoneId id);
}

/// <summary>Source of hand poses (MediaPipe camera, touch fallback, simulation, ...).</summary>
public interface IHandTrackingProvider
{
    string ProviderName { get; }
    bool IsAvailable { get; }
    /// <summary>Capture-to-pose latency in ms; 0 for synthetic providers, -1 if unknown.</summary>
    float EstimatedLatencyMs { get; }
    void StartTracking();
    void StopTracking();
    /// <summary>Fills 24 local-to-rig bone poses for the hand. Must not allocate.</summary>
    bool TryGetHandPose(Handedness hand, Vector3[] bonePositions, Quaternion[] boneRotations, out HandTrackingState state);
}

public interface IHeadTrackingProvider
{
    bool IsAvailable { get; }
    Quaternion Orientation { get; }
    void Recenter();
}

public interface IVRRenderer
{
    bool StereoEnabled { get; set; }
    float Ipd { get; set; }
    float Fov { get; set; }
}

/// <summary>Normalized (0..1, 1 = open) finger input, replaces direct OVRInput calls in PhysicsHand.</summary>
public interface IInputProvider
{
    void GetFingerOpen(Handedness hand, out float thumb, out float index, out float fingers);
}
