using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// <c>--shot-cam=T:x,y,z,tx,ty,tz;T2:...</c> (Unity metres; "-" = the game's camera): from T seconds after start the
    /// drawing client's camera is pinned there, so screenshots are taken from the same spot. Pins the camera just before
    /// it renders, after every rig update.
    /// </summary>
    public sealed class ShotCam : MonoBehaviour
    {
        readonly List<(float t, Vector3? pos, Vector3 target)> _poses = new List<(float, Vector3?, Vector3)>();
        UnityEngine.Camera _cam = null!;

        public static void Attach(UnityEngine.Camera cam)
        {
            string? arg = null;
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith("--shot-cam=", StringComparison.Ordinal))
                    arg = a.Substring(11);
            if (arg == null || cam.GetComponent<ShotCam>() != null)
                return;
            var sc = cam.gameObject.AddComponent<ShotCam>();
            sc._cam = cam;
            foreach (var e in arg.Split(';'))
            {
                int c = e.IndexOf(':');
                if (c < 0)
                    continue;
                float t = float.Parse(e.Substring(0, c), CultureInfo.InvariantCulture);
                var rest = e.Substring(c + 1);
                if (rest == "-")
                {
                    sc._poses.Add((t, null, default));
                    continue;
                }
                var f = Array.ConvertAll(rest.Split(','), x => float.Parse(x, CultureInfo.InvariantCulture));
                if (f.Length == 6)
                    sc._poses.Add((t, new Vector3(f[0], f[1], f[2]), new Vector3(f[3], f[4], f[5])));
            }
            sc._poses.Sort((a, b) => a.t.CompareTo(b.t));
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Pin;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Pin;

        void Pin(ScriptableRenderContext ctx, UnityEngine.Camera cam)
        {
            if (cam != _cam)
                return;
            float now = Time.realtimeSinceStartup;
            Vector3? pos = null;
            Vector3 tgt = default;
            foreach (var p in _poses)
                if (p.t <= now)
                {
                    pos = p.pos;
                    tgt = p.target;
                }
            if (pos == null)
                return;
            cam.transform.position = pos.Value;
            cam.transform.rotation = Quaternion.LookRotation(tgt - pos.Value, Vector3.up);
        }
    }
}
