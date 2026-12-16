#if UNITY_EDITOR
using UnityEditor;
#endif

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HandPhysicsGenerator : MonoBehaviour {
    [SerializeField] 
    private HandSkeletonRig skeleton;

    public void Generate() {
        DeleteChildren();
        for (int i = 0; i < (int) HandBoneId.Hand_End; i++) {
            GameObject handTracker = new GameObject($"ht:{(HandBoneId) i}");
            handTracker.transform.parent = transform;
        }
    }

    private void DeleteChildren() {
        while (transform.childCount > 0) {
            DestroyImmediate(transform.GetChild(0).gameObject);
        }
    }
    
}

#if UNITY_EDITOR
[CustomEditor(typeof(HandPhysicsGenerator))]
public class HandPhysicsGeneratorEditor : Editor {
    public override void OnInspectorGUI() {
        if (GUILayout.Button("GetReferences Hand Physics")) {
            ((HandPhysicsGenerator)target)?.Generate();
        }
        DrawDefaultInspector();
    }
}

#endif
