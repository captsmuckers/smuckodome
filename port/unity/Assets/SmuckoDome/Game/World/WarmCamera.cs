using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SmuckoDome.Game.World
{
    /// <summary>A second camera that draws just as the game camera does (its formats, samples, shadows and effects) into a small texture nobody
    /// sees, so the graphics driver has prepared what's in front of it before the player gets there. Its owner moves it, and destroys both.</summary>
    public static class WarmCamera
    {
        public static (UnityEngine.Camera, RenderTexture) Make(Transform parent, UnityEngine.Camera main)
        {
            var urp = UniversalRenderPipeline.asset;
            bool hdr = urp != null && urp.supportsHDR && main.allowHDR;
            var color = !hdr ? SystemInfo.GetGraphicsFormat(DefaultFormat.LDR)
                : urp!.hdrColorBufferPrecision == HDRColorBufferPrecision._64Bits ? GraphicsFormat.R16G16B16A16_SFloat : GraphicsFormat.B10G11R11_UFloatPack32;
            var tex = new RenderTexture(new RenderTextureDescriptor(320, 180, color, CoreUtils.GetDefaultDepthStencilFormat())
            {
                msaaSamples = urp != null && main.allowMSAA ? Mathf.Max(1, urp.msaaSampleCount) : 1,
            }) { name = "warming up" };
            var g = new GameObject("camera, warming up");
            g.transform.SetParent(parent, false);
            var c = g.AddComponent<UnityEngine.Camera>();
            c.CopyFrom(main);
            c.targetTexture = tex;
            c.rect = new Rect(0f, 0f, 1f, 1f);
            c.aspect = 16f / 9f;
            c.fieldOfView = 90f;
            c.depth = main.depth - 10f;
            var d = c.GetUniversalAdditionalCameraData();
            var md = main.GetUniversalAdditionalCameraData();
            d.renderShadows = md.renderShadows;
            d.renderPostProcessing = md.renderPostProcessing;
            d.antialiasing = md.antialiasing;
            d.requiresDepthOption = md.requiresDepthOption;
            d.requiresColorOption = md.requiresColorOption;
            d.volumeLayerMask = md.volumeLayerMask;
            c.enabled = true;
            return (c, tex);
        }
    }
}
