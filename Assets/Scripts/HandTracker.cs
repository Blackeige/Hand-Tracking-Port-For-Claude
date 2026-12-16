using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HandTracker : MonoBehaviour {

    public HandBoneId boneId;
    [SerializeField]
    private HandSkeletonRig skeleton;

    private LineDrawer line;
    private Transform refTransform;
    
    private void Start() {
        SetParent();
    }
    
    private void SetParent() {
        transform.parent = skeleton.GetBone(boneId);
        transform.localPosition = Vector3.zero;
        transform.rotation = Quaternion.identity;
    }

}


