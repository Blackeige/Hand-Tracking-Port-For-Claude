using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;

public enum Handedness {None, Left, Right}
public enum InputMode {Hands, Controllers}

public interface IMap {
    void Map();
}

[Serializable]
public class TransformOffset {
    public Vector3 rotation, position;
}

[Serializable]
public class FingerIkMap : IMap {

    public Transform collisionModelTransform; //should be collider
    public Transform ikTarget;
    [Range(-0.03f, 0.03f)]
    public float trackingPositionOffset;
    public Vector3 trackingRotationOffset;
    
    public void Map() {
        ikTarget.position = collisionModelTransform.position + collisionModelTransform.right * trackingPositionOffset;
        ikTarget.rotation = collisionModelTransform.rotation * Quaternion.Euler(trackingRotationOffset);
    }

}

[RequireComponent(typeof(RigBuilder)), RequireComponent(typeof(HandCapsules))]
public class PhysicsHand : MonoBehaviour {

    public Handedness handedness;
    public InputMode inputMode = InputMode.Hands;
    public Animator controllerAnim; //controller model is driven by animator that takes blend values from controller input
    public TransformOffset handtrackingOffsets, controllerOffsets; //rotation offsets for hand-tracking mode
    public FingerIkMap index, middle, pinky, ring, thumb;

    private static readonly int HandTrackingIsActive = Animator.StringToHash("handTrackingIsActive");
    
    private HandCapsules _handCapsules;

    private void Start() {
        _handCapsules = GetComponent<HandCapsules>();
    }

    private void FixedUpdate() {

        // 1. Align capsules with the correct target to serve as a model for our mesh
        // 2. Map IK targets to capsules to update mesh
        switch (inputMode) {
            case InputMode.Hands:
                _handCapsules.AlignToHandInputs();
                MapIkTargetsToColliders();
                break;
            case InputMode.Controllers:
                _handCapsules.AlignToControllerInputs();
                AnimateControllerInputRig();
                MapIkTargetsToColliders();
                break;
        }
    }

    private void MapIkTargetsToColliders() {
        index.Map();
        middle.Map();
        pinky.Map();
        ring.Map();
        thumb.Map();
    }

    private static readonly int OpenThumb = Animator.StringToHash("open_thumb");
    private static readonly int OpenIndex = Animator.StringToHash("open_index");
    private static readonly int OpenFingers = Animator.StringToHash("open_fingers");

    // Controller-style finger animation. The original read the Oculus controller buttons and
    // triggers here; the same normalised 0..1 "open" values now come from the
    // hardware-independent FingerInput.Provider (touch screen by default).
    private void AnimateControllerInputRig() {

        if (handedness == Handedness.None) {
            Debug.LogError($"{transform.name} handedness not set!!!");
            return;
        }

        FingerInput.Provider.GetFingerOpen(handedness, out float openThumb, out float openIndex, out float openFingers);

        controllerAnim.SetFloat(OpenThumb, openThumb);
        controllerAnim.SetFloat(OpenIndex, openIndex);
        controllerAnim.SetFloat(OpenFingers, openFingers);

    }

    public void SetInputMode(InputMode newInputMode) {

        inputMode = newInputMode;

        switch (newInputMode) {
            case InputMode.Hands:

                transform.localPosition = handtrackingOffsets.position;
                transform.localRotation = Quaternion.Euler(handtrackingOffsets.rotation);
                controllerAnim.SetBool(HandTrackingIsActive, true);

                break;
            case InputMode.Controllers:

                transform.localPosition = controllerOffsets.position;
                transform.localRotation = Quaternion.Euler(controllerOffsets.rotation);
                controllerAnim.SetBool(HandTrackingIsActive, false);

                break;
        }
    }
    
}