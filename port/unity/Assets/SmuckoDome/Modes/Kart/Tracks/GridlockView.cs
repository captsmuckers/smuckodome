using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// GRIDLOCK (track id "alley", the 2026-12-21 rework of Back Alley 500): a flat-out drive through a big city at its worst hour.
    /// Up the avenue between the towers, round the grand hotel (or through its lobby), down into the subway, up through a
    /// building site, down a storm drain into the sewer, out through a burst street. The course and its timed hazards are Core's
    /// <see cref="AlleyTrack"/>. This file: the sky, the streets; .Solid what stops a kart; .City the towers; .Under the two
    /// tunnels. All the looks are made in code or are the packs' with a plain stand-in, and only where something draws.
    /// </summary>
    public sealed partial class GridlockView : KitView
    {
        AlleyTrack A => (AlleyTrack)T;

        protected override void Define()
        {
            GroundC = Col(0.36, 0.35, 0.35);
            LampColor = Col(1.0, 0.78, 0.5);
            Look["top"] = Col(0.16, 0.2, 0.42);
            Look["horizon"] = Col(0.98, 0.6, 0.42);
            Look["haze"] = Col(0.95, 0.6, 0.42);
            Look["ground"] = Col(0.2, 0.17, 0.2);
            Look["clouds"] = 0.45;
            Look["cloud_lit"] = Col(1.0, 0.62, 0.42);
            Look["cloud_shade"] = Col(0.35, 0.28, 0.42);
            Look["sky_energy"] = 1.0;
            Look["ambient"] = 1.9;
            Look["sun"] = 1.5;
            Look["sun_color"] = Col(1.0, 0.66, 0.4);
            Look["sun_rot"] = new List<object?> { -47.0, 14.0, 0.0 };   // (down the avenue, steep enough to get past the roofs)
            Look["fog"] = Col(0.72, 0.47, 0.38);
            Look["fog_begin"] = 25.0;
            Look["fog_end"] = 330.0;
            Look["exposure"] = 1.1;
        }

        protected override void BuildScene()
        {
            foreach (var d in T.Dips)
                _cuts.Add(new Cut(T, d));
            foreach (var c in _cuts)
                GroundCuts.Add(c.Dig);
            BuildGround();
            HotelSolid();
            foreach (var c in _cuts)
                CutSolid(c);
           
            PlacesSolid();
            SidePlan();
            Towers();
            if (!Draws)
                return;
            Later(CityMaterials);
            Later(() => _pave = Pavement());
            Later(Pavements);
            Later(SignPlan);
            Later(CityLooks);
            Later(Streets);
            Later(HotelLook);
            Later(StreetDress);
            Later(Signs);
            Later(() =>
            {
                foreach (var c in _cuts)
                    CutLooks(c);
            });
            Later(PlacesLook);
            Later(HazardLooks);
            Later(Crowds);
            Later(LifeLook);
            Later(LobbyLife);
        }

        /// <summary>The pavement over all the flat ground, in pieces of 24 m or less (the tunnels' own squares are .Under's).</summary>
        void Pavements()
        {
            var e = K.Extent().Grow(40f);
            var xs = new SortedSet<float>();
            var zs = new SortedSet<float>();
            for (double x = Math.Floor(e.Position.X); x <= e.End.X; x += 24.0)
                xs.Add((float)x);
            for (double z = Math.Floor(e.Position.Y); z <= e.End.Y; z += 24.0)
                zs.Add((float)z);
            foreach (var c in _cuts)
            {
                xs.Add(c.Dig.Position.X);
                xs.Add(c.Dig.End.X);
                zs.Add(c.Dig.Position.Y);
                zs.Add(c.Dig.End.Y);
            }
            var lx = new List<float>(xs);
            var lz = new List<float>(zs);
            for (int i = 0; i < lx.Count - 1; i++)
                for (int j = 0; j < lz.Count - 1; j++)
                {
                    Vec2 a = V(lx[i], lz[j]), b = V(lx[i + 1], lz[j + 1]);
                    if (_cuts.Exists(c => c.Dig.HasPoint((a + b) * 0.5f)))
                        continue;
                    var m = new RockMesh();
                    m.Quad(U(a, 0.012), U(V(b.X, a.Y), 0.012), U(b, 0.012), U(V(a.X, b.Y), 0.012), Vector3.up, 6f);
                    m.Commit(Root, "pavement", _pave, false);
                }
        }

        /// <summary>Paving slabs, 6 m to a repeat: 1.5 m squares, each its own grey, stained, a few cracked.</summary>
        static Material Pavement()
        {
            const int N = 512, C = N / 4;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int i = x / C, j = y / C, u = x % C, v = y % C;
                        float g = 0.4f + 0.07f * RockMesh.Hash(i, j, 8701) + 0.045f * RockMesh.Hash(x / 2, y / 2, 8702) + 0.05f * Mathf.Sin(x * Mathf.PI * 4f / N) * Mathf.Sin(y * Mathf.PI * 6f / N);
                        if (RockMesh.Hash(i, j, 8703) < 0.2f && Mathf.Abs(u - v * 0.7f - 12f - 7f * Mathf.Sin(v * 0.13f)) < 1.3f)
                            g *= 0.6f;
                        if (u < 3 || v < 3)
                            g *= 0.55f;
                        else if (u < 5 || v < 5)
                            g *= 1.12f;
                        px[y * N + x] = new Color(g * 1.03f, g, g * 0.98f, 1f);
                    }
                });
            });
            var m = Paint("city_pavement", Color.white, 0.12f);
            m.SetTexture("_BaseMap", Tex("city_pavement", N, N, sheet));
            return m;
        }

        /// <summary>Is p's road at street level (not down a ramp or a tunnel)?</summary>
        bool Street(Vec2 p) => T.DipAt(p).Dip == null;

        // ------------------------------------------------------------------ the streets

        void Streets()
        {
            for (int i = 0; i < Wp.Count; i++)
                RoadPieces(i, _asphalt, 0.05, s => !T.Dips.Exists(d => s > d.S0 && s < d.S1));   // (.Under draws the rest)
            for (int i = 0; i < Wp.Count; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
                var d = Vec2.Normalize(b - a);
                float len = Vec2.Distance(a, b);
                var line = new RockMesh();
                // the middle: a double yellow line, worn away here and there
                for (float s = 0.5f; s < len - 0.5f; s += 1.5f)
                    if (Street(a + d * s) && Street(a + d * (s + 1.5f)) && RockMesh.Hash((int)s, i, 8101) > 0.14f)
                        foreach (float o in new[] { -0.14f, 0.14f })
                            Stripe(line, a + d * s, a + d * Math.Min(len, s + 1.5f), 0.1f, 0.062, o);
                line.Commit(Root, "yellow line", _yellow, false);
                // the kerbs, with the mitred corners' own line
                var kerb = new RockMesh();
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    var o = T.Offset(T.Cum[i] - (i == 0 ? 0.0 : 1.0), T.Cum[i + 1] + (i == Wp.Count - 1 ? 0.0 : 1.0), side * (W * 0.5 + 0.12));
                    Vec2 p = i == 0 ? o[0] : o[1], q = i == 0 ? o[1] : o[Math.Min(2, o.Count - 1)];
                    int n = Math.Max(1, (int)(len / 2f));
                    for (int k = 0; k < n; k++)
                    {
                        Vec2 u = Vec2.Lerp(p, q, (float)k / n), v = Vec2.Lerp(p, q, (float)(k + 1) / n);
                        if (Street(u) && Street(v) && ShortcutDist((u + v) * 0.5f) > 2.6)
                            Bar(kerb, u, v, 0.24f, 0.0, 0.14);
                    }
                }
                kerb.Commit(Root, "kerb", _kerb, false);
            }
            // crossings: broad white bars where people would cross
            var zebra = new RockMesh();
            foreach (var (seg, t) in new[] { (1, 0.88), (3, 0.12), (5, 0.12), (7, 0.06), (7, 0.94), (9, 0.12), (17, 0.5), (28, 0.12), (30, 0.2), (32, 0.08) })
            {
                Vec2 a = Wp[seg], b = Wp[(seg + 1) % Wp.Count];
                var d = Vec2.Normalize(b - a);
                var r = new Vec2(-d.Y, d.X);
                var c = Vec2.Lerp(a, b, (float)t);
                for (double x = -W * 0.5 + 0.6; x < W * 0.5; x += 1.1)
                    Stripe(zebra, c + r * (float)x - d * 1.4f, c + r * (float)x + d * 1.4f, 0.5f, 0.064, 0f);
            }
            zebra.Commit(Root, "crossing", _paint, false);
        }

        /// <summary>A flat strip from a to b, w wide, moved o to its right.</summary>
        void Stripe(RockMesh m, Vec2 a, Vec2 b, float w, double y, float o)
        {
            var d = Vec2.Normalize(b - a);
            var r = new Vec2(-d.Y, d.X);
            m.Quad(U(a + r * (o - w * 0.5f), y), U(a + r * (o + w * 0.5f), y), U(b + r * (o + w * 0.5f), y), U(b + r * (o - w * 0.5f), y), Vector3.up, 3f);
        }

        /// <summary>A long box from a to b, w wide, y0 to y1.</summary>
        void Bar(RockMesh m, Vec2 a, Vec2 b, float w, double y0, double y1, float tile = 3f)
        {
            var d = Vec2.Normalize(b - a);
            var r = new Vec2(-d.Y, d.X) * (w * 0.5f);
            var mid = U((a + b) * 0.5f, (y0 + y1) * 0.5);
            void F(Vector3 p, Vector3 q, Vector3 s, Vector3 t) => m.Quad(p, q, s, t, (p + s) * 0.5f - mid, tile);
            F(U(a - r, y1), U(a + r, y1), U(b + r, y1), U(b - r, y1));
            F(U(a - r, y0), U(a + r, y0), U(b + r, y0), U(b - r, y0));
            F(U(a - r, y0), U(b - r, y0), U(b - r, y1), U(a - r, y1));
            F(U(a + r, y0), U(b + r, y0), U(b + r, y1), U(a + r, y1));
            F(U(a - r, y0), U(a + r, y0), U(a + r, y1), U(a - r, y1));
            F(U(b - r, y0), U(b + r, y0), U(b + r, y1), U(b - r, y1));
        }

        /// <summary>Segment i's road where ok (asked every half metre, in metres round the lap), in pieces of 8 m that follow the ground, and its corner.</summary>
        void RoadPieces(int i, Material mat, double lift, Func<double, bool> ok)
        {
            Vec2 a = Wp[i], b = Wp[(i + 1) % Wp.Count];
            var d = Vec2.Normalize(b - a);
            var r = new Vec2(-d.Y, d.X);
            float len = Vec2.Distance(a, b), hw = (float)W * 0.5f;
            int n = Math.Max(1, (int)Math.Round(len / 8f));
            Vector3 P(Vec2 p, double y) => U(p, y + FloorAt(p));
            for (int k = 0; k < n; k++)
            {
                float s0 = len * k / n, s1 = len * (k + 1) / n;
                var m = new RockMesh();
                for (float s = s0; s < s1 - 0.01f; s += 0.5f)
                {
                    float e = Math.Min(s + 0.5f, s1);
                    if (!ok(T.Cum[i] + (s + e) * 0.5))
                        continue;
                    for (int q = -2; q < 2; q++)
                        m.Quad(P(a + d * s + r * (hw * q * 0.5f), lift), P(a + d * s + r * (hw * (q + 1) * 0.5f), lift),
                            P(a + d * e + r * (hw * (q + 1) * 0.5f), lift), P(a + d * e + r * (hw * q * 0.5f), lift), Vector3.up, 6f);
                }
                if (k == 0 && ok(T.Cum[i] + 0.01))
                    for (int q = 0; q < 28; q++)
                    {
                        double a0 = q * Math.PI * 2.0 / 28.0, a1 = (q + 1) * Math.PI * 2.0 / 28.0;
                        m.Tri(P(a, lift - 0.002), P(a + V(Math.Cos(a0), Math.Sin(a0)) * hw, lift - 0.002), P(a + V(Math.Cos(a1), Math.Sin(a1)) * hw, lift - 0.002), Vector3.up, 6f);
                    }
                m.Commit(Root, "road", mat, false);
            }
        }
    }
}
