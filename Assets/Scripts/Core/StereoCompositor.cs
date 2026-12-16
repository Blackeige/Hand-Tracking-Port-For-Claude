using UnityEngine;

/// <summary>
/// Draws the two eye render textures side by side on screen with lens (barrel) pre-distortion.
/// Lives on a dedicated camera that renders after both eye cameras.
/// </summary>
[RequireComponent(typeof(Camera))]
public sealed class StereoCompositor : MonoBehaviour
{
    StereoRig _rig;
    Material _mat;
    static readonly int Distortion = Shader.PropertyToID("_Distortion");
    static readonly int Zoom = Shader.PropertyToID("_Zoom");

    public void Init(StereoRig rig)
    {
        _rig = rig;
        var sh = Shader.Find("Hidden/HandVR/LensDistortion");
        if (sh == null) { Debug.LogError("LensDistortion shader missing (must be in Resources)"); return; }
        _mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
    }

    void OnDestroy() { if (_mat != null) Destroy(_mat); }

    void OnPostRender()
    {
        if (_rig == null || _mat == null || _rig.LeftRT == null || _rig.RightRT == null) return;
        float w = Screen.width, h = Screen.height, half = w * 0.5f;
        float shift = _rig.ViewSeparation * half; // + moves views apart (outward), - brings them together
        _mat.SetFloat(Zoom, _rig.DistortionZoom);

        GL.PushMatrix();
        GL.LoadPixelMatrix(0f, w, h, 0f);
        Draw(_rig.LeftRT, new Rect(-shift, 0f, half, h));
        Draw(_rig.RightRT, new Rect(half + shift, 0f, half, h));
        GL.PopMatrix();
    }

    void Draw(RenderTexture rt, Rect r)
    {
        // lens centre stays at the middle of each eye viewport (shifted viewport already carries separation)
        _mat.SetVector(Distortion, new Vector4(_rig.LensK1, _rig.LensK2, 0.5f, 0.5f));
        Graphics.DrawTexture(r, rt, _mat);
    }
}
