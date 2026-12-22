using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SmuckoDome.Game.World
{
    /// <summary>A cheap second camera for a picture inside the world (a screen): no shadows, no post, not HDR, off until its owner
    /// turns it on for a frame.</summary>
    public static class ScreenCamera
    {
        public static UnityEngine.Camera Make(Transform parent, RenderTexture target, Color sky, float far)
        {
            var g = new GameObject("screen camera");
            g.transform.SetParent(parent, false);
            var c = g.AddComponent<UnityEngine.Camera>();
            c.enabled = false;
            c.targetTexture = target;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = sky;
            c.nearClipPlane = 0.5f;
            c.farClipPlane = far;
            c.allowHDR = false;
            c.allowMSAA = false;
            var ad = g.AddComponent<UniversalAdditionalCameraData>();
            ad.renderPostProcessing = false;
            ad.renderShadows = false;
            ad.requiresColorOption = CameraOverrideOption.Off;
            ad.requiresDepthOption = CameraOverrideOption.Off;
            return c;
        }
    }
}
