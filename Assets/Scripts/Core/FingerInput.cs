using UnityEngine;

/// <summary>Static access point for the finger-open input used by PhysicsHand (Controllers mode).</summary>
public static class FingerInput
{
    public static IInputProvider Provider = new TouchFingerInput();
}

/// <summary>
/// Touch-screen fallback for the original controller-driven hand animation.
/// Left half of the screen = left hand, right half = right hand.
/// 0 touches: open hand. 1 touch: fist. 2+ touches: pinch (thumb+index closed, others open).
/// Values use the same 0..1 "open" scale the original OVRInput mapping produced.
/// </summary>
public sealed class TouchFingerInput : IInputProvider
{
    public void GetFingerOpen(Handedness hand, out float thumb, out float index, out float fingers)
    {
        int n = CountTouches(hand);
        if (n == 0) { thumb = 1f; index = 1f; fingers = 1f; }
        else if (n == 1) { thumb = 0f; index = 0f; fingers = 0f; }
        else { thumb = 0.25f; index = 0.25f; fingers = 1f; }
    }

    public static int CountTouches(Handedness hand)
    {
        int count = 0;
        float mid = Screen.width * 0.5f;
        for (int i = 0; i < Input.touchCount; i++)
        {
            bool inRight = Input.GetTouch(i).position.x >= mid;
            if ((hand == Handedness.Right) == inRight) count++;
        }
        return count;
    }
}
