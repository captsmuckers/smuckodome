using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>NEON CITY's road surface all the way round, and the data tunnel: a square black tunnel under the middle of town with lines
    /// of light down its walls. The solid shapes are <see cref="RoadCut"/>'s; this draws them.</summary>
    public sealed partial class NeonView
    {
        /// <summary>The tunnel's ceiling over its road; the heights of the lines of light along its walls.</summary>
        const double TunnelHigh = 6.5;
        static readonly double[] LineHigh = { 0.9, 2.6, 4.3 };

        /// <summary>The wet road, edge to edge on the mitred lines, down with the ground.</summary>
        void Streets()
        {
            if (!Draws || RoadMaterial == null)
                return;
            double half = W * 0.5;
            for (int i = 0; i < Wp.Count; i++)
            {
                double s0 = T.Cum[i], s1 = T.Cum[i + 1], mid = (s0 + s1) * 0.5;
                int n = Math.Max(1, (int)Math.Ceiling((s1 - s0) / 2.0));
                var m = new RockMesh();
                for (int k = 0; k < n; k++)
                {
                    double u0 = s0 + (s1 - s0) * k / n, u1 = s0 + (s1 - s0) * (k + 1) / n;
                    double y0 = 0.05 - T.Dips[0].DepthAt(u0), y1 = 0.05 - T.Dips[0].DepthAt(u1);
                    for (int q = 0; q < 4; q++)
                    {
                        double a = -half + half * 0.5 * q, b = a + half * 0.5;
                        m.Quad(U(_cut.Mitred(u0, a, mid), y0), U(_cut.Mitred(u0, b, mid), y0), U(_cut.Mitred(u1, b, mid), y1), U(_cut.Mitred(u1, a, mid), y1), Vector3.up, RoadTile);
                    }
                }
                var at = (Wp[i] + Wp[(i + 1) % Wp.Count]) * 0.5f;
                bool hall = T.Rooms.Exists(r => r.Floor.HasPoint(at));
                m.Commit(Root, "road", hall ? _hallRoad ??= HallRoad() : RoadMaterial, false);
            }
        }

        Material? _hallRoad;
        /// <summary>The road inside the halls: dry, so the lamps lie on it as a wide sheen, not as spots.</summary>
        Material HallRoad()
        {
            var m = new Material(RoadMaterial!) { name = "neon_hall_road" };
            m.SetFloat("_Smoothness", 0.22f);
            return m;
        }

        void TunnelLooks()
        {
            if (!Draws)
                return;
            var c = _cut;
            var black = Mats.Lit(new Color(0.03f, 0.03f, 0.045f), "neon_tunnel");
            black.SetFloat("_Smoothness", 0.85f);
            var cyan = Mats.Glowing(new Color(0.03f, 0.1f, 0.12f), new Color(0.3f, 1.9f, 2.4f), "neon_line_cyan");
            var pink = Mats.Glowing(new Color(0.12f, 0.03f, 0.08f), new Color(2.4f, 0.35f, 1.3f), "neon_line_pink");
            // the ground over it and round its ramps, in pieces of 8 m
            for (int j0 = 0; j0 < c.Nz; j0 += 8)
                for (int i0 = 0; i0 < c.Nx; i0 += 8)
                {
                    RockMesh top = new RockMesh(), low = new RockMesh();
                    for (int j = j0; j < Math.Min(j0 + 8, c.Nz); j++)
                        for (int i = i0; i < Math.Min(i0 + 8, c.Nx); i++)
                        {
                            Vector3 P(int a, int b, float[,] y, double lift) => U(c.Corner(a, b), y[a, b] + lift);
                            if (c.Covered(i, j))
                                top.Quad(P(i, j, c.Top, 0), P(i + 1, j, c.Top, 0), P(i + 1, j + 1, c.Top, 0), P(i, j + 1, c.Top, 0), Vector3.up, GroundTile);
                            if (c.Floor[i, j] < -0.0001f || c.Floor[i + 1, j + 1] < -0.0001f || c.Floor[i + 1, j] < -0.0001f || c.Floor[i, j + 1] < -0.0001f)
                                low.Quad(P(i, j, c.Floor, 0.01), P(i + 1, j, c.Floor, 0.01), P(i + 1, j + 1, c.Floor, 0.01), P(i, j + 1, c.Floor, 0.01), Vector3.up, 6f);
                        }
                    top.Commit(Root, "ground", GroundMaterial!, false);
                    low.Commit(Root, "tunnel floor", black, false);
                }
            // walls, their lines of light, the kerbs round the open ramps
            foreach (var w in c.Walls())
            {
                RockMesh wall = new RockMesh(), line = new RockMesh();
                var inw = U(-w.Out) - U(Vec2.Zero);
                wall.Quad(U(w.A, w.Bottom), U(w.B, w.Bottom), U(w.B, w.Top), U(w.A, w.Top), inw, 4f);
                double y0 = -c.Dip.DepthAt(w.S0), y1 = -c.Dip.DepthAt(w.S1);
                Vec2 a = w.A - w.Out * 0.03f, b = w.B - w.Out * 0.03f;
                foreach (double h in LineHigh)
                    if (Math.Max(y0, y1) + h + 0.1 < w.Top)
                        line.Quad(U(a, y0 + h), U(b, y1 + h), U(b, y1 + h + 0.09), U(a, y0 + h + 0.09), inw, 4f);
                if (!c.Dip.RoofedAt(w.S))
                {
                    var o = w.Out * (float)RoadCut.Wall;
                    wall.Quad(U(w.A, w.Top), U(w.B, w.Top), U(w.B + o, w.Top), U(w.A + o, w.Top), Vector3.up, 4f);
                    wall.Quad(U(w.A + o, -0.05), U(w.B + o, -0.05), U(w.B + o, w.Top), U(w.A + o, w.Top), -inw, 4f);
                    line.Quad(U(w.A, w.Top + 0.02), U(w.B, w.Top + 0.02), U(w.B + w.Out * 0.12f, w.Top + 0.02), U(w.A + w.Out * 0.12f, w.Top + 0.02), Vector3.up, 4f);
                }
                wall.Commit(Root, "tunnel wall", black, false);
                line.Commit(Root, "light line", Vec2.Dot(w.Out, Right(w.S)) > 0f ? pink : cyan, false);
            }
            // the ceiling, and a hoop every 8 m, faint: four of them a second go by overhead
            Material dimC = Mats.Glowing(new Color(0.03f, 0.05f, 0.06f), new Color(0.03f, 0.13f, 0.16f), "neon_hoop_c"), dimP = Mats.Glowing(new Color(0.05f, 0.03f, 0.05f), new Color(0.17f, 0.04f, 0.12f), "neon_hoop_p");
            var cuts = c.Breaks(0.0);
            double hw = c.Dip.HalfW;
            double Ceiling(double s) => Math.Min(-0.4, TunnelHigh - c.Dip.DepthAt(s));
            for (int k = 0; k < cuts.Count - 1; k++)
            {
                double s0 = cuts[k], s1 = cuts[k + 1], mid = (s0 + s1) * 0.5;
                if (s1 - s0 < 0.05 || !c.Dip.RoofedAt(mid))
                    continue;
                int n = Math.Max(1, (int)Math.Ceiling((s1 - s0) / 4.0));
                for (int q = 0; q < n; q++)
                {
                    double u0 = s0 + (s1 - s0) * q / n, u1 = s0 + (s1 - s0) * (q + 1) / n;
                    var roof = new RockMesh();
                    roof.Quad(U(c.Mitred(u0, -hw, mid), Ceiling(u0)), U(c.Mitred(u0, hw, mid), Ceiling(u0)), U(c.Mitred(u1, hw, mid), Ceiling(u1)), U(c.Mitred(u1, -hw, mid), Ceiling(u1)), Vector3.down, 4f);
                    roof.Commit(Root, "tunnel roof", black, false);
                    if (q % 2 != 0)
                        continue;
                    var hoop = new RockMesh();
                    double y = Ceiling(u0) - 0.03, e = Math.Min(u1, u0 + 0.14);
                    hoop.Quad(U(c.Mitred(u0, -hw, mid), y), U(c.Mitred(u0, hw, mid), y), U(c.Mitred(e, hw, mid), y), U(c.Mitred(e, -hw, mid), y), Vector3.down, 4f);
                    hoop.Commit(Root, "hoop", (k + q / 2) % 2 == 0 ? Calm.On ? dimC : cyan : Calm.On ? dimP : pink, false);   // LARGE
                    if (q % 4 == 0)
                        Light(W3(T.AtLap(u0), Ceiling(u0) - 1.2), Calm.On ? Col(0.6, 0.6, 0.95) : (k + q / 4) % 2 == 0 ? Col(0.3, 0.85, 1.0) : Col(1.0, 0.35, 0.75), 18.0, Calm.On ? 18.0 : 22.0);
                }
            }
            // the lintels over its mouths, a line of light along each
            foreach (double s in new[] { c.Roof0, c.Roof1 })
            {
                var d = c.Going(s) * (s == c.Roof0 ? 1f : -1f);
                var r = new Vec2(-d.Y, d.X) * (float)(hw + 0.8);
                Vec2 at = T.AtLap(s), back = at + d * 0.9f;
                RockMesh m = new RockMesh(), line = new RockMesh();
                var face = U(-d) - U(Vec2.Zero);
                double low = Math.Max(-1.0, Ceiling(s) - 0.6);
                m.Quad(U(at - r, low), U(at + r, low), U(at + r, 0.9), U(at - r, 0.9), face, 4f);
                m.Quad(U(at - r, 0.9), U(at + r, 0.9), U(back + r, 0.9), U(back - r, 0.9), Vector3.up, 4f);
                m.Quad(U(back - r, -0.05), U(back + r, -0.05), U(back + r, 0.9), U(back - r, 0.9), -face, 4f);
                m.Quad(U(at - r, low), U(at + r, low), U(back + r, low), U(back - r, low), Vector3.down, 4f);
                foreach (double y in new[] { low + 0.12, 0.6 })
                    line.Quad(U(at - r - d * 0.03f, y), U(at + r - d * 0.03f, y), U(at + r - d * 0.03f, y + 0.14), U(at - r - d * 0.03f, y + 0.14), face, 4f);
                m.Commit(Root, "mouth", black, false);
                line.Commit(Root, "mouth light", s == c.Roof0 ? cyan : pink, false);
            }
        }

        Vec2 Right(double s)
        {
            var d = _cut.Going(s);
            return new Vec2(-d.Y, d.X);
        }
    }
}
