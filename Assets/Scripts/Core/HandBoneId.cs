// Hardware-independent replacement for OVRSkeleton.BoneId.
// Integer values are IDENTICAL to OVRPlugin.BoneId so that data already serialized
// in prefabs/scenes (BoneCapsule.boneId) stays valid after the Oculus removal.
public enum HandBoneId
{
    Invalid = -1,
    Hand_Start = 0,
    Hand_WristRoot = 0,
    Hand_ForearmStub = 1,
    Hand_Thumb0 = 2,
    Hand_Thumb1 = 3,
    Hand_Thumb2 = 4,
    Hand_Thumb3 = 5,
    Hand_Index1 = 6,
    Hand_Index2 = 7,
    Hand_Index3 = 8,
    Hand_Middle1 = 9,
    Hand_Middle2 = 10,
    Hand_Middle3 = 11,
    Hand_Ring1 = 12,
    Hand_Ring2 = 13,
    Hand_Ring3 = 14,
    Hand_Pinky0 = 15,
    Hand_Pinky1 = 16,
    Hand_Pinky2 = 17,
    Hand_Pinky3 = 18,
    Hand_MaxSkinnable = 19,
    Hand_ThumbTip = 19,
    Hand_IndexTip = 20,
    Hand_MiddleTip = 21,
    Hand_RingTip = 22,
    Hand_PinkyTip = 23,
    Hand_End = 24,
    Max = 24
}
