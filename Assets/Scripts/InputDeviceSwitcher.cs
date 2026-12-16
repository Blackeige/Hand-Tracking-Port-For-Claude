using UnityEngine;

/// <summary>
/// Original behaviour kept: Hands mode when hand input is available, Controllers mode otherwise.
/// OVRInput.GetActiveController is replaced by HandTrackingHub (any provider: camera, touch,
/// simulation). Controllers mode is entered only when no hand provider is usable, so the
/// original controller-animation path stays reachable (e.g. for a future gamepad provider).
/// </summary>
public class InputDeviceSwitcher : MonoBehaviour {

    [SerializeField]
    private PhysicsHand rightPhysicsHand, leftPhysicsHand;

    private bool _handsMode;
    private bool _initialised;
    private float _lostSince = -1f;
    private const float SwitchBackDelay = 0.5f; // avoid flicker on short tracking drops

    private void Update() {
        var hub = HandTrackingHub.Instance;
        if (hub == null) return;

        bool usable = hub.IsHandUsable(Handedness.Left) || hub.IsHandUsable(Handedness.Right);
        if (!usable) {
            if (_lostSince < 0f) _lostSince = Time.unscaledTime;
            if (_initialised && Time.unscaledTime - _lostSince < SwitchBackDelay) return;
        } else {
            _lostSince = -1f;
        }

        if (_initialised && usable == _handsMode) return;
        _initialised = true;
        _handsMode = usable;
        InputMode mode = usable ? InputMode.Hands : InputMode.Controllers;
        rightPhysicsHand.SetInputMode(mode);
        leftPhysicsHand.SetInputMode(mode);
    }
}
