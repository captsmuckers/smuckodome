using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SmuckoDome.Game.World
{
    /// <summary>A grain too fine to see on one camera's picture (URP's dithering): without it soft light on dark walls falls off in steps of the
    /// screen's 8 bits, wide bands of colour. Off as a rule; a dark room switches it on while you're in it (the casino floor).</summary>
    public static class CameraGrain
    {
        public static void Set(UnityEngine.Camera? cam, bool on)
        {
            if (cam != null)
                cam.GetUniversalAdditionalCameraData().dithering = on;
        }
    }
}
