using UnityEngine;

/// <summary>Deterministic animated hands for testing the physics without a camera.</summary>
public sealed class SimulatedHandProvider : IHandTrackingProvider
{
    bool _running;
    public string ProviderName => "Simulation";
    public bool IsAvailable => true;
    public float EstimatedLatencyMs => 0f;
    public void StartTracking() { _running = true; }
    public void StopTracking() { _running = false; }

    public bool TryGetHandPose(Handedness hand, Vector3[] bp, Quaternion[] br, out HandTrackingState state)
    {
        state = default(HandTrackingState);
        if (!_running) return false;
        bool right = hand == Handedness.Right;
        float t = Time.time + (right ? 0f : 1.7f);
        Vector3 wrist = new Vector3(right ? 0.22f : -0.22f,
                                    -0.12f + 0.03f * Mathf.Sin(t * 0.9f),
                                    0.42f + 0.05f * Mathf.Sin(t * 0.6f));
        Quaternion rot = Quaternion.Euler(10f * Mathf.Sin(t * 0.7f), 0f, (right ? -8f : 8f) * Mathf.Sin(t * 0.5f));
        float open = 0.5f + 0.5f * Mathf.Sin(t * 1.3f);
        ProceduralHand.Build(hand, wrist, rot, open, open, open, bp, br);
        state.isTracked = true; state.confidence = 1f; state.secondsSinceLost = 0f;
        return true;
    }
}

/// <summary>
/// Touch fallback: drag in the left/right half of the screen to move the left/right hand
/// in a plane in front of the head; 1 finger = fist, 2 fingers = pinch, none = open hand.
/// </summary>
public sealed class TouchHandProvider : IHandTrackingProvider
{
    readonly Vector3[] _target = { new Vector3(-0.2f, -0.12f, 0.45f), new Vector3(0.2f, -0.12f, 0.45f) };
    readonly float[] _thumb = { 1f, 1f }, _index = { 1f, 1f }, _fingers = { 1f, 1f };
    readonly float[] _last = new float[2];
    bool _running;

    public string ProviderName => "Touch";
    public bool IsAvailable => true;
    public float EstimatedLatencyMs => 0f;
    public void StartTracking() { _running = true; }
    public void StopTracking() { _running = false; }

    public bool TryGetHandPose(Handedness hand, Vector3[] bp, Quaternion[] br, out HandTrackingState state)
    {
        state = default(HandTrackingState);
        if (!_running) return false;
        int h = hand == Handedness.Right ? 1 : 0;
        float now = Time.unscaledTime;
        float dt = Mathf.Clamp(now - _last[h], 0f, 0.1f);
        _last[h] = now;

        float half = Screen.width * 0.5f;
        float x0 = h == 1 ? half : 0f;
        int n = 0;
        bool moved = false; Vector2 uv = Vector2.zero;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Vector2 sp = Input.GetTouch(i).position;
            if ((sp.x >= half) != (h == 1)) continue;
            if (n == 0) { uv = new Vector2((sp.x - x0) / half, sp.y / Screen.height); moved = true; }
            n++;
        }
        if (moved)
            _target[h] = new Vector3(Mathf.Lerp(-0.3f, 0.3f, uv.x), Mathf.Lerp(-0.3f, 0.2f, uv.y), 0.45f);

        float tThumb = n == 0 ? 1f : (n == 1 ? 0f : 0.25f);
        float tIndex = tThumb;
        float tFingers = n >= 2 ? 1f : tThumb;
        _thumb[h] = Mathf.MoveTowards(_thumb[h], tThumb, dt * 6f);
        _index[h] = Mathf.MoveTowards(_index[h], tIndex, dt * 6f);
        _fingers[h] = Mathf.MoveTowards(_fingers[h], tFingers, dt * 6f);

        ProceduralHand.Build(hand, _target[h], Quaternion.identity, _thumb[h], _index[h], _fingers[h], bp, br);
        state.isTracked = true; state.confidence = 1f; state.secondsSinceLost = 0f;
        return true;
    }
}
