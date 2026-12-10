using UnityEngine;

/// <summary>
/// Optional extra data for a camera position / look target (the transforms in the "Position" group):
/// the field of view the camera should use there. 0 = keep the normal field of view.
/// </summary>
public class CameraViewPreset : MonoBehaviour
{
    [Tooltip("Camera field of view (degrees) at this view. 0 = default.")]
    public float fieldOfView = 0f;

    [Tooltip("Seconds the camera takes to turn / zoom to this view when it is used as a look target.")]
    public float duration = 0.8f;
}
