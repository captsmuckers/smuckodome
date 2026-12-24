using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Frostbite Pass' warnings for those still far off: a tall pole before each hazard with a black board of lamps on it, dark until its warning
    /// begins. Then amber arrows run towards the side of the road that stays clear (down at the road where nothing does), red while it hits.
    /// Looks only.</summary>
    public sealed partial class SnowView
    {
        /// <summary>How far before its hazard a pole stands, m: at 25 m/s the last half second is for steering, not for reading.</summary>
        const double ArrowAhead = 13.0;

        readonly List<(KartHazard H, Renderer[] Lit)> _arrows = new List<(KartHazard, Renderer[])>();

        void Arrow(KartHazard h, Material lamp)
        {
            if (!Draws || h.Shortcut >= 0)
                return;
            // where it is when it hits, from the middle of the road (+ = the driver's right)
            var at = h.Strike ? h.B : h.A == h.B ? h.A : (h.A + h.B) * 0.5f;
            double s = T.LapOf(at);
            Vec2 mid = T.AtLap(s), way = Vec2.Normalize(T.AtLap(GdMath.FPosMod(s + 1.0, T.LapLen)) - mid);
            double lat = Vec2.Dot(at - mid, new Vec2(-way.Y, way.X));
            bool across = !h.Strike && h.A != h.B;
            foreach (int side in across ? new[] { -1, 1 } : new[] { lat < 0.0 ? -1 : 1 })
            {
                double s0 = GdMath.FPosMod(s - ArrowAhead, T.LapLen);
                Vec2 p0 = T.AtLap(s0), d = Vec2.Normalize(T.AtLap(GdMath.FPosMod(s0 + 1.0, T.LapLen)) - p0), right = new Vec2(-d.Y, d.X);
                var foot = p0 + right * (float)(side * (W * 0.5 + 1.5));
                if (T.RoadDist(foot).D < W * 0.5 + 0.9)
                    continue;   // (the road bends back under it)
                var g = Node("warning arrow");
                g.localPosition = O(foot, 0.0);
                g.localRotation = Quaternion.LookRotation(new Vector3(d.X, 0f, -d.Y));
                var dark = Plain("snow_board", new Color(0.02f, 0.02f, 0.03f), 0.3f);
                var pole = new RockMesh();
                Block(pole, new Vector3(0, 1.9f, 0.1f), new Vector3(0.16f, 4.2f, 0.16f));
                Block(pole, new Vector3(0, 4.3f, 0.06f), new Vector3(2.7f, 1.5f, 0.12f));
                pole.Commit(g, "pole", dark, false);
                // three arrows, lit one after the other; x is the driver's right
                var lit = new Renderer[3];
                for (int k = 0; k < 3; k++)
                {
                    var m = new RockMesh();
                    foreach (float e in new[] { -1f, 1f })
                    {
                        Vector2 dir = across ? Vector2.down : new Vector2(-side, 0f), up = new Vector2(-dir.y, dir.x);
                        Vector2 o = new Vector2(0f, 4.3f) + (across ? new Vector2((k - 1) * 0.8f, 0f) : dir * ((k - 1) * 0.78f)), tip = o + dir * 0.32f, tail = o - dir * 0.2f + up * e * 0.52f, w = -dir * 0.3f;
                        Vector3 P(Vector2 q) => new Vector3(q.x, q.y, -0.03f);
                        if (e > 0f)
                            m.Quad(P(tail), P(tip), P(tip + w), P(tail + w), Vector3.back);
                        else
                            m.Quad(P(tip), P(tail), P(tail + w), P(tip + w), Vector3.back);
                    }
                    if (m.Commit(g, "lamps", lamp, false) is GameObject go)
                        lit[k] = go.GetComponent<Renderer>();
                }
                _arrows.Add((h, lit));
            }
        }

        static void Block(RockMesh m, Vector3 c, Vector3 size)
        {
            foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.forward, Vector3.back })
            {
                var u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                var v = Vector3.Cross(n, u);
                Vector3 half = size * 0.5f, a = Vector3.Scale(u, half), b = Vector3.Scale(v, half), f = c + Vector3.Scale(n, half);
                m.Quad(f - a - b, f + a - b, f + a + b, f - a + b, n);
            }
        }

        void ArrowsFrame(double t, float now)
        {
            foreach (var (h, lit) in _arrows)
            {
                var s = h.At(t).S;
                for (int k = 0; k < lit.Length; k++)
                {
                    if (lit[k] == null)
                        continue;
                    float glow = s == KartHazardState.Active ? 1f : s == KartHazardState.Warn ? (Calm.On ? 1f : Mathf.Repeat(now * 3.2f - k / 3f, 1f) < 0.55f ? 1f : 0.12f): 0.03f;
                    _mpb!.Clear();
                    _mpb.SetColor(EmitId, Calm.Glow(lit[k]!, (s == KartHazardState.Active ? new Color(2.6f, 0.12f, 0.05f) : new Color(2.8f, 1.05f, 0.08f)) * glow));
                    lit[k].SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
