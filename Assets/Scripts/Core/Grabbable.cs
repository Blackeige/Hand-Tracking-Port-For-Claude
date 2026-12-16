using UnityEngine;

/// <summary>
/// Marker replacing OVRGrabbable. In the original project nothing but the physics
/// hands (friction/joints) moves objects, so OVRGrabber was never used in Main.
/// The serialized fields are kept so existing scene data is preserved.
/// </summary>
public class Grabbable : MonoBehaviour
{
    [SerializeField] protected bool m_allowOffhandGrab = true;
    [SerializeField] protected bool m_snapPosition;
    [SerializeField] protected bool m_snapOrientation;
    [SerializeField] protected Transform m_snapOffset;
    [SerializeField] protected Collider[] m_grabPoints = null;

    public bool allowOffhandGrab => m_allowOffhandGrab;
    public Collider[] grabPoints => m_grabPoints;
}
