using System.Collections.Generic;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game
{
    /// <summary>aim.gd:19-26 add_target: something people throw at (a hoop). Within R metres of the camera ray the aim
    /// snaps to it; Lob = arrive coming down. Build it on every peer, under the mode (freed with it).</summary>
    public sealed class AimTarget : MonoBehaviour
    {
        public float R = 0.5f;
        public bool Lob;
    }

    /// <summary>
    /// scripts/aim.gd, the engine half: add_target and cam_point (the launch math is Core.Physics.Aim). Godot space.
    /// </summary>
    public static class AimPoint
    {
        /// <summary>aim.gd:33-34: {"p", "lob", "hit", "n"}; Valid false = no crosshair (no camera, scripted).</summary>
        public struct Xh
        {
            public bool Valid;
            public Vec3 P;
            public bool Lob;
            public bool Hit;
            public Vec3 N;
        }

        public static AimTarget AddTarget(Transform parent, Vec3 pos, float r, bool lob = false)
        {
            var go = new GameObject("AimTarget");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos.ToUnity();
            var t = go.AddComponent<AimTarget>();
            t.R = r;
            t.Lob = lob;
            return t;
        }

        /// <summary>aim.gd:35-60 cam_point: the first world hit (Godot layer 1) of the ray from `o` along `a` (80 m),
        /// or a declared target it passes within its radius of (the closest relative to its radius).</summary>
        public static Xh CamPoint(GameSession g, Vec3 o, Vec3 a, IReadOnlyList<int>? exclude)
        {
            a = Vec3.Normalize(a);
            float far = (float)Core.Physics.Aim.Ray;
            var hit = g.Physics.Ray(o, o + a * far, 1u, exclude);
            var outp = new Xh { Valid = true, P = o + a * far };
            if (hit != null)
            {
                far = Vec3.Distance(o, hit.Value.Position);
                outp = new Xh { Valid = true, P = hit.Value.Position, Hit = true, N = hit.Value.Normal };
            }
            if (g.ModeRoot != null)
            {
                float best = float.PositiveInfinity;
                foreach (var t in g.ModeRoot.GetComponentsInChildren<AimTarget>())
                {
                    var tp = t.transform.position.ToGd();
                    var v = tp - o;
                    float along = Vec3.Dot(v, a);
                    if (along < 0.5f || along > far + t.R)
                        continue;
                    float perp = (v - a * along).Length();
                    if (perp <= t.R && perp / t.R < best)
                    {
                        best = perp / t.R;
                        outp = new Xh { Valid = true, P = tp, Lob = t.Lob, Hit = true, N = Vec3.Zero };
                    }
                }
            }
            return outp;
        }
    }
}
