using UnityEngine;

namespace MixedSpace
{
    /// <summary>Identifies eye cameras provided by a device SDK outside Unity XR display subsystems.</summary>
    public interface IMixedSpaceEyeCameraProvider
    {
        bool TryGetEye(Camera camera, out Camera.StereoscopicEye eye);
    }
}
