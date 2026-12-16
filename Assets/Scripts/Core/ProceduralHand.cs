using UnityEngine;

/// <summary>
/// Builds a plausible 24-bone hand pose (OVR bone layout) from three curl amounts.
/// Used by the simulation and touch providers so the original physics hands can be
/// exercised without a camera. Hand frame: fingers along +Z, back of hand +Y.
/// Bone convention: local +X points along the bone toward its child, +Y towards the back of the hand.
/// </summary>
public static class ProceduralHand
{
    static readonly float[] IdxLen = { 0.040f, 0.025f, 0.020f };
    static readonly float[] MidLen = { 0.044f, 0.028f, 0.021f };
    static readonly float[] RngLen = { 0.041f, 0.026f, 0.020f };
    static readonly float[] PnkLen = { 0.032f, 0.020f, 0.018f };
    static readonly float[] ThbLen = { 0.045f, 0.032f, 0.028f };
    static readonly float[] MaxCurl = { 80f, 100f, 70f };       // MCP, PIP, DIP (degrees)
    static readonly float[] ThumbCurl = { 25f, 35f, 40f };

    /// <param name="thumbOpen">1 = extended, 0 = closed</param>
    public static void Build(Handedness hand, Vector3 wristPos, Quaternion wristRot,
                             float thumbOpen, float indexOpen, float fingersOpen,
                             Vector3[] pos, Quaternion[] rot)
    {
        float side = hand == Handedness.Right ? -1f : 1f; // x position of the thumb side
        Vector3 up = Vector3.up;

        Set(pos, rot, wristPos, wristRot, HandBoneId.Hand_WristRoot, Vector3.zero, Vector3.forward, up);
        Set(pos, rot, wristPos, wristRot, HandBoneId.Hand_ForearmStub, new Vector3(0, 0, -0.03f), Vector3.forward, up);

        Finger(pos, rot, wristPos, wristRot, HandBoneId.Hand_Index1, HandBoneId.Hand_IndexTip,
               new Vector3(side * 0.027f, 0, 0.088f), IdxLen, 1f - indexOpen);
        Finger(pos, rot, wristPos, wristRot, HandBoneId.Hand_Middle1, HandBoneId.Hand_MiddleTip,
               new Vector3(side * 0.009f, 0, 0.090f), MidLen, 1f - fingersOpen);
        Finger(pos, rot, wristPos, wristRot, HandBoneId.Hand_Ring1, HandBoneId.Hand_RingTip,
               new Vector3(-side * 0.009f, 0, 0.086f), RngLen, 1f - fingersOpen);
        Finger(pos, rot, wristPos, wristRot, HandBoneId.Hand_Pinky1, HandBoneId.Hand_PinkyTip,
               new Vector3(-side * 0.027f, 0, 0.078f), PnkLen, 1f - fingersOpen);

        Vector3 pk0 = new Vector3(-side * 0.016f, 0, 0.012f);
        Vector3 pk1 = new Vector3(-side * 0.027f, 0, 0.078f);
        Set(pos, rot, wristPos, wristRot, HandBoneId.Hand_Pinky0, pk0, (pk1 - pk0).normalized, up);

        // Thumb
        Vector3 t0 = new Vector3(side * 0.018f, -0.004f, 0.015f);
        Vector3 t1 = new Vector3(side * 0.024f, -0.006f, 0.026f);
        Set(pos, rot, wristPos, wristRot, HandBoneId.Hand_Thumb0, t0, (t1 - t0).normalized, up);
        Quaternion qBase = Quaternion.LookRotation(new Vector3(side * 0.55f, -0.15f, 0.82f).normalized, Vector3.up);
        float close = 1f - thumbOpen;
        Quaternion q = Quaternion.identity;
        Vector3 p = t1;
        for (int j = 0; j < 3; j++)
        {
            float a = ThumbCurl[j] * close;
            q = q * Quaternion.AngleAxis(a * 0.6f, Vector3.right) * Quaternion.AngleAxis(-side * a, Vector3.up);
            Vector3 dir = qBase * (q * Vector3.forward);
            Vector3 u = qBase * (q * Vector3.up);
            Set(pos, rot, wristPos, wristRot, HandBoneId.Hand_Thumb1 + j, p, dir, u);
            p += dir * ThbLen[j];
            if (j == 2) Set(pos, rot, wristPos, wristRot, HandBoneId.Hand_ThumbTip, p, dir, u);
        }
    }

    static void Finger(Vector3[] pos, Quaternion[] rot, Vector3 wp, Quaternion wr,
                       HandBoneId first, HandBoneId tip, Vector3 mcp, float[] len, float curl)
    {
        Quaternion q = Quaternion.identity;
        Vector3 p = mcp, dir = Vector3.forward, u = Vector3.up;
        for (int j = 0; j < 3; j++)
        {
            q = q * Quaternion.AngleAxis(MaxCurl[j] * curl, Vector3.right);
            dir = q * Vector3.forward;
            u = q * Vector3.up;
            Set(pos, rot, wp, wr, first + j, p, dir, u);
            p += dir * len[j];
        }
        Set(pos, rot, wp, wr, tip, p, dir, u);
    }

    static void Set(Vector3[] pos, Quaternion[] rot, Vector3 wp, Quaternion wr,
                    HandBoneId id, Vector3 localPos, Vector3 dir, Vector3 up)
    {
        Vector3 z = Vector3.Cross(dir, up).normalized;
        Vector3 y = Vector3.Cross(z, dir);
        Quaternion local = Quaternion.LookRotation(z, y); // right axis == dir
        pos[(int)id] = wp + wr * localPos;
        rot[(int)id] = wr * local;
    }
}
