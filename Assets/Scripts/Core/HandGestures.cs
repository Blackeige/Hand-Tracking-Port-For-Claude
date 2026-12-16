using UnityEngine;

public struct HandGesture
{
    public float pinchStrength; // 0..1, thumb tip - index tip proximity
    public bool isPinching;
    public float openness;      // ~1 = fist, ~2+ = open (mean tip distance / knuckle distance)
    public bool isOpen;
    public bool isFist;
}

/// <summary>Geometric gesture detection on the 24-bone pose. Allocation free.</summary>
public static class HandGestures
{
    const float PinchStart = 0.015f, PinchEnd = 0.06f;

    public static void Analyze(Vector3[] p, ref HandGesture g)
    {
        float d = Vector3.Distance(p[(int)HandBoneId.Hand_ThumbTip], p[(int)HandBoneId.Hand_IndexTip]);
        g.pinchStrength = 1f - Mathf.Clamp01((d - PinchStart) / (PinchEnd - PinchStart));
        // hysteresis
        g.isPinching = g.isPinching ? g.pinchStrength > 0.35f : g.pinchStrength > 0.7f;

        Vector3 w = p[(int)HandBoneId.Hand_WristRoot];
        float sum = 0f;
        sum += Ratio(w, p[(int)HandBoneId.Hand_IndexTip], p[(int)HandBoneId.Hand_Index1]);
        sum += Ratio(w, p[(int)HandBoneId.Hand_MiddleTip], p[(int)HandBoneId.Hand_Middle1]);
        sum += Ratio(w, p[(int)HandBoneId.Hand_RingTip], p[(int)HandBoneId.Hand_Ring1]);
        sum += Ratio(w, p[(int)HandBoneId.Hand_PinkyTip], p[(int)HandBoneId.Hand_Pinky1]);
        g.openness = sum * 0.25f;
        g.isFist = g.isFist ? g.openness < 1.45f : g.openness < 1.2f;
        g.isOpen = g.isOpen ? g.openness > 1.6f : g.openness > 1.85f;
    }

    static float Ratio(Vector3 wrist, Vector3 tip, Vector3 knuckle)
    {
        float k = Vector3.Distance(wrist, knuckle);
        return k < 1e-4f ? 0f : Vector3.Distance(wrist, tip) / k;
    }
}
