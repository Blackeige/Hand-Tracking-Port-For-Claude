using UnityEngine;

/// <summary>
/// Draws the tracked hand skeleton (bone lines) and landmarks (small crosses) in the 3D view
/// using the bone transforms of every HandSkeletonRig. Rendered per camera, so it shows in
/// both eyes. Zero allocation per frame.
/// </summary>
public sealed class HandDebugDraw : MonoBehaviour
{
    public static bool ShowSkeleton, ShowLandmarks;
    static readonly int[] Parent = { -1, 0, 0, 2, 3, 4, 0, 6, 7, 0, 9, 10, 0, 12, 13, 0, 15, 16, 17, 5, 8, 11, 14, 18 };
    HandSkeletonRig[] _rigs;
    Material _mat;

    void OnEnable() { _rigs = FindObjectsOfType<HandSkeletonRig>(); }

    void OnRenderObject()
    {
        if (!ShowSkeleton && !ShowLandmarks) return;
        if (_rigs == null || _rigs.Length == 0) _rigs = FindObjectsOfType<HandSkeletonRig>();
        if (_mat == null)
        {
            var sh = Shader.Find("Hidden/Internal-Colored");
            if (sh == null) return;
            _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            _mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            _mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
        }
        _mat.SetPass(0);
        GL.PushMatrix(); GL.MultMatrix(Matrix4x4.identity);
        GL.Begin(GL.LINES);
        foreach (var rig in _rigs)
        {
            if (rig == null || !rig.IsInitialized) continue;
            Color c = rig.State.isTracked ? Color.green : new Color(1f, 0.6f, 0f);
            GL.Color(c);
            if (ShowSkeleton)
                for (int i = 1; i < Parent.Length; i++)
                {
                    var a = rig.GetBone((HandBoneId)i); var b = rig.GetBone((HandBoneId)Parent[i]);
                    if (a == null || b == null) continue;
                    GL.Vertex(a.position); GL.Vertex(b.position);
                }
            if (ShowLandmarks)
            {
                GL.Color(Color.cyan);
                for (int i = 0; i < Parent.Length; i++)
                {
                    var t = rig.GetBone((HandBoneId)i); if (t == null) continue;
                    Vector3 p = t.position; const float s = 0.006f;
                    GL.Vertex(p - Vector3.right * s); GL.Vertex(p + Vector3.right * s);
                    GL.Vertex(p - Vector3.up * s); GL.Vertex(p + Vector3.up * s);
                    GL.Vertex(p - Vector3.forward * s); GL.Vertex(p + Vector3.forward * s);
                }
            }
        }
        GL.End(); GL.PopMatrix();
    }
}
