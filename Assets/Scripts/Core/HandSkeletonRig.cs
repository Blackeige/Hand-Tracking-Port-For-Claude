using UnityEngine;

public enum HandSkeletonType { None = -1, HandLeft = 0, HandRight = 1 }

/// <summary>
/// Replaces OVRSkeleton. Owns the 24 bone transforms (same indices as OVRPlugin.BoneId)
/// that HandCapsules aligns the physics capsules to. Poses come from HandTrackingHub,
/// so any provider (camera, touch, simulation) drives the unchanged PhysicsHand system.
/// Bones are created under a separate scene-root object so non-uniform scale on the
/// prefab hierarchy can never skew bone world rotations.
/// </summary>
[DefaultExecutionOrder(-150)]
public sealed class HandSkeletonRig : MonoBehaviour, IHandSkeleton
{
    // Same serialized names as OVRSkeleton so property overrides stored in the scene stay valid.
    [SerializeField] private HandSkeletonType _skeletonType = HandSkeletonType.HandLeft;
    [SerializeField] private bool _updateRootPose;
    [SerializeField] private bool _updateRootScale;
    [SerializeField] private bool _enablePhysicsCapsules;

    [Tooltip("Extra rotation applied to every bone. Used to calibrate bone-axis conventions on device.")]
    [SerializeField] private Vector3 boneRotationOffsetEuler = Vector3.zero;

    // OVR bone hierarchy (parent index per bone id)
    static readonly int[] Parent =
    {
        -1, 0, 0, 2, 3, 4, 0, 6, 7, 0, 9, 10, 0, 12, 13, 0, 15, 16, 17,
        5, 8, 11, 14, 18 // tips: thumb, index, middle, ring, pinky
    };

    readonly Transform[] _bones = new Transform[HandTrackingHub.BoneCount];
    readonly Vector3[] _pos = new Vector3[HandTrackingHub.BoneCount];
    readonly Quaternion[] _rot = new Quaternion[HandTrackingHub.BoneCount];
    Transform _root;
    HandTrackingState _state;
    bool _built;

    public Handedness Handedness =>
        _skeletonType == HandSkeletonType.HandRight ? Handedness.Right : Handedness.Left;
    public bool IsInitialized => _built;
    public HandTrackingState State => _state;
    public Transform Root => _root;

    public Transform GetBone(HandBoneId id)
    {
        if (!_built) Build();
        int i = (int)id;
        return (i >= 0 && i < _bones.Length) ? _bones[i] : null;
    }

    void Awake() { Build(); }

    void Build()
    {
        if (_built) return;
        var rootGo = new GameObject("HandBones_" + Handedness);
        _root = rootGo.transform;
        for (int i = 0; i < _bones.Length; i++)
        {
            var go = new GameObject(((HandBoneId)i).ToString());
            go.transform.SetParent(Parent[i] < 0 ? _root : _bones[Parent[i]], false);
            _bones[i] = go.transform;
        }
        _built = true;
    }

    void OnDestroy()
    {
        if (_root != null) Destroy(_root.gameObject);
    }

    void Update()
    {
        var hub = HandTrackingHub.Instance;
        if (hub == null) return;
        if (!hub.TryCopyPose(Handedness, _pos, _rot, out _state)) return;

        Transform head = hub.HeadSpace;
        Quaternion offset = Quaternion.Euler(boneRotationOffsetEuler);
        for (int i = 0; i < _bones.Length; i++)
        {
            Vector3 p = _pos[i];
            Quaternion r = _rot[i] * offset;
            if (head != null) { p = head.TransformPoint(p); r = head.rotation * r; }
            // Parent chain is flat in world space: set world pose directly.
            _bones[i].SetPositionAndRotation(p, r);
        }
    }
}
