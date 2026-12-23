using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// The catacombs' looks: raw earth down the grave's sides, then walls of stacked skulls under a stone vault, candles in
    /// niches, skull-crowned arches, and the ground over it all. The solid shapes are .Solid's; this draws them.
    /// </summary>
    public sealed partial class HauntedView
    {
        void CatacombsLooks()
        {
            if (!Draws)
                return;
            var earth = Rock(new Color(0.3f, 0.22f, 0.17f), "manor_earth");
            var bones = Mats.Lit(new Color(0.8f, 0.74f, 0.62f), "manor_bones");
            bones.SetTexture("_BaseMap", SkullWall());
            bones.SetFloat("_Smoothness", 0.1f);
            var vault = Rock(new Color(0.66f, 0.56f, 0.62f), "manor_vault");
            var slab = Rock(new Color(0.42f, 0.38f, 0.36f), "manor_crypt_floor", 0.25f);
            var path = Rock(new Color(0.62f, 0.56f, 0.5f), "manor_crypt_road", 0.3f);
            // the walls
            foreach (var w in CryptWalls())
            {
                bool roof = Dip.RoofedAt(w.S);
                Vec2 a = w.A - w.Out * 0.02f, b = w.B - w.Out * 0.02f;
                double y = w.Bottom + 0.9, top = roof ? -0.02 : 0.9;
                var m = new RockMesh();
                double fold = roof ? Math.Min(top, -Dip.DepthAt(w.S) + 5.0) : top;
                m.Quad(U(a, y), U(b, y), U(b, fold), U(a, fold), U(-w.Out) - U(Vec2.Zero), 4f);
                m.Commit(Root, "crypt wall", roof ? bones : earth, false);
                if (!roof)   // the kerb's top and outside
                    Block((a + b) * 0.5f + w.Out * (float)(CryptWall * 0.5), 0.5, V3(CryptWall + 0.3, 0.9, Vec2.Distance(a, b) + 0.2), _brick, YawDeg(b - a));
            }
            // the floor and the vault, in lengths of 6 m
            var cuts = new List<double> { Dip.S0 - 1.6, Dip.S0, Dip.S0 + 5.0, RoofS0, RoofS1, Dip.S1 - 5.0, Dip.S1, Dip.S1 + 1.6 };
            for (int i = HauntedTrack.GraveTop + 1; i < HauntedTrack.ClimbTop; i++)
                cuts.Add(T.Cum[i]);
            cuts.Sort();
            for (int k = 0; k < cuts.Count - 1; k++)
            {
                int n = Math.Max(1, (int)Math.Ceiling((cuts[k + 1] - cuts[k]) / 6.0));
                for (int q = 0; q < n; q++)
                    Length(cuts[k] + (cuts[k + 1] - cuts[k]) * q / n, cuts[k] + (cuts[k + 1] - cuts[k]) * (q + 1) / n, slab, vault);
            }
            Elsewhere(() =>
            {
                for (int i = HauntedTrack.GraveTop; i <= HauntedTrack.ClimbTop; i++)
                    RoadPieces(i, path, 0.05, p => T.DipAt(p).Dip != null);
            });
            Surface();
            // arches crowned with a skull, a candle either side; lights along the line
            int lamp = 0;
            for (double s1 = RoofS0 + 1.0; s1 < RoofS1; s1 += (RoofS1 - RoofS0 - 2.0) / 8.0, lamp++)
            {
                double s = s1;
                foreach (var row in T.HookRows)
                {   // (clear of an item row: its rail hangs where a keystone would)
                    double at0 = T.Cum[row.A] + row.T * (T.Cum[row.A + 1] - T.Cum[row.A]);
                    if (Math.Abs(s - at0) < 6.0)
                        s = at0 + (s < at0 ? -6.0 : 6.0);
                }
                var at = T.AtLap(s);
                var d = Vec2.Normalize(T.AtLap(s + 0.6) - T.AtLap(s - 0.6));
                var r = new Vec2(-d.Y, d.X);
                double y = -Dip.DepthAt(s);
                foreach (float side in new[] { -1f, 1f })
                {
                    var foot = at + r * side * (float)(Dip.HalfW - 0.5);
                    Turned2(foot, y, new[] { (0.75f, 0f), (0.55f, 0.6f), (0.5f, 4.6f), (0.9f, 5.2f) }, vault);
                    CandleAt(foot - r * side * 0.9f + d * 0.9f, y);
                }
                Block(at, y + 5.9, V3(1.1, 0.9, Dip.HalfW * 2.0), vault, YawDeg(r));
                // the keystone, a skull carved into it
                Block(at, y + 5.6, V3(1.5, 2.1, 2.7), vault, YawDeg(r));
                Rim(U(at - d * 0.75f, y + 5.55), U(-d) - U(Vec2.Zero), 0.84f, 1.12f, 0.22f, vault);
                Skull(U(at - d * 0.55f, y + 5.62), U(-d) - U(Vec2.Zero), 0.8f);
                if (lamp % 2 == 0 || lamp == 7)
                    HouseLight(at, y + 3.6, lamp % 4 == 0 ? Candle : Col(1.0, 0.55, 0.3), 20.0, 52.0);
            }
            HouseLight(T.AtLap(Dip.S0 + 14.0), 2.5, Swamp, 24.0, 40.0);
            HouseLight(T.AtLap(Dip.S1 - 14.0), 2.5, Candle, 24.0, 40.0);
            // the headstone at the grave's head
            var head = T.AtLap(RoofS0);
            var way = Vec2.Normalize(T.AtLap(RoofS0 + 0.5) - T.AtLap(RoofS0 - 0.5));
            Block(head + way * 1.2f, 3.4, V3(1.4, 7.0, 13.0), _brick, YawDeg(new Vec2(-way.Y, way.X)) + 90.0 - 90.0);
            Rim(U(head + way * 0.5f, 4.2), U(-way) - U(Vec2.Zero), 2.3f, 2.9f, 0.45f, _brick);
            Skull(U(head + way * 1.0f, 4.35), U(-way) - U(Vec2.Zero), 2.2f);
        }

        /// <summary>One length of floor and vault (under the roof) between two lap distances on one straight.</summary>
        void Length(double s0, double s1, Material slab, Material vault)
        {
            // (wider at the two ends, where the trench has no walls yet)
            double hw = s0 < Dip.S0 + 5.0 || s1 > Dip.S1 - 5.0 ? Dip.HalfW + 3.0 : Dip.HalfW + 0.1;
            Vec2 a = T.AtLap(s0), b = T.AtLap(s1);
            // (mitred at the corners: the walls' own line)
            Vec2 Side(double s, double lat)
            {
                int i = 0;
                while (i < T.Cum.Count - 2 && T.Cum[i + 1] < (s0 + s1) * 0.5)
                    i++;
                var l = T.Offset(T.Cum[i] - 1.0, T.Cum[i + 1] + 1.0, lat);
                return Vec2.Lerp(l[1], l[2], (float)((s - T.Cum[i]) / (T.Cum[i + 1] - T.Cum[i])));
            }
            bool roof = Dip.RoofedAt((s0 + s1) * 0.5);
            var f = new RockMesh();
            var v = new RockMesh();
            const int N = 8;
            for (int k = 0; k < N; k++)
            {
                double u0 = -hw + 2 * hw * k / N, u1 = -hw + 2 * hw * (k + 1) / N;
                double y0 = -Dip.DepthAt(s0) + 0.02, y1 = -Dip.DepthAt(s1) + 0.02;
                f.Quad(U(Side(s0, u0), y0), U(Side(s0, u1), y0), U(Side(s1, u1), y1), U(Side(s1, u0), y1), Vector3.up, 5f);
                if (!roof)
                    continue;
                double Arch(double u, double y) => Math.Min(-0.35, y + 5.0 + 2.2 * Math.Sqrt(Math.Max(0.0, 1.0 - u * u / (hw * hw))));
                v.Quad(U(Side(s0, u0), Arch(u0, y0)), U(Side(s0, u1), Arch(u1, y0)), U(Side(s1, u1), Arch(u1, y1)), U(Side(s1, u0), Arch(u0, y1)), Vector3.down, 5f);
            }
            f.Commit(Root, "crypt floor", slab, false);
            v.Commit(Root, "vault", vault, false);
        }

        /// <summary>The grass over and round the catacombs, in pieces of 8 m.</summary>
        void Surface()
        {
            var src = Dress.Surface("kart_grass_worn");
            var grass = src != null ? new Material(src) { name = "manor_grass" } : Mats.Lit(new Color(GroundC.R, GroundC.G, GroundC.B), "manor_grass");
            if (src != null)
                grass.SetColor("_BaseColor", GroundTint ?? Color.white);
            int nx = (int)_dig.Size.X, nz = (int)_dig.Size.Y;
            Elsewhere(() =>
            {
                for (int j0 = 0; j0 < nz; j0 += 8)
                    for (int i0 = 0; i0 < nx; i0 += 8)
                    {
                        var m = new RockMesh();
                        for (int j = j0; j < Math.Min(j0 + 8, nz); j++)
                            for (int i = i0; i < Math.Min(i0 + 8, nx); i++)
                            {
                                Vec2 a = _dig.Position + V(i, j), b = a + V(1, 0), c = a + V(1, 1), d = a + V(0, 1);
                                if (!Open(a) && !Open(b) && !Open(c) && !Open(d) && !(SurfaceY((a + c) * 0.5f) < -0.0001 && RoadDist((a + c) * 0.5f) < Dip.HalfW + 1.0))
                                    m.Quad(U(a, SurfaceY(a)), U(b, SurfaceY(b)), U(c, SurfaceY(c)), U(d, SurfaceY(d)), Vector3.up, 7f);
                            }
                        m.Commit(Root, "grass", grass, false);
                    }
            });
        }

        void Turned2(Vec2 p, double y, (float R, float Y)[] prof, Material m)
        {
            for (int k = 0; k < prof.Length; k++)
                prof[k].Y += (float)y;
            Turned(p, prof, m, 8, "crypt post");
        }

        void CandleAt(Vec2 p, double y)
        {
            Turned2(p, y, new[] { (0.35f, 0f), (0.3f, 1.1f), (0.05f, 1.15f) }, _marble);
            var f = new RockMesh();
            f.Spike(U(p, y + 1.1), 0.2f, 0.9f, 4, 5);
            _flames.Add((f.Commit(Root, "flame", _flame, false)!.GetComponent<Renderer>(), _flames.Count * 0.13f));
        }

        /// <summary>A round moulding standing `deep` out of a wall at c that looks along f.</summary>
        void Rim(Vector3 c, Vector3 f, float r0, float r1, float deep, Material m)
        {
            var q = Quaternion.LookRotation(f, Vector3.up);
            var ring = new RockMesh();
            const int N = 22;
            for (int i = 0; i < N; i++)
            {
                Vector3 P(int k, float r, float z) => c + q * new Vector3(Mathf.Cos(k * Mathf.PI * 2f / N) * r, Mathf.Sin(k * Mathf.PI * 2f / N) * r, z);
                var o = P(i, 1f, 0f) - c;
                ring.Quad(P(i, r0, deep), P(i + 1, r0, deep), P(i + 1, r1, deep * 0.7f), P(i, r1, deep * 0.7f), f, 3f);
                ring.Quad(P(i, r1, 0f), P(i + 1, r1, 0f), P(i + 1, r1, deep * 0.7f), P(i, r1, deep * 0.7f), o, 3f);
                ring.Quad(P(i, r0, 0f), P(i + 1, r0, 0f), P(i + 1, r0, deep), P(i, r0, deep), -o, 3f);
            }
            ring.Commit(Root, "rim", m, false);
        }

        /// <summary>A big cartoon skull looking along f, eyes that light up at the witching hour.</summary>
        Transform Skull(Vector3 at, Vector3 f, float r, Transform? parent = null)
        {
            var g = new GameObject("skull").transform;
            g.SetParent(parent != null ? parent : Root, false);
            g.localPosition = at;
            g.localRotation = Quaternion.LookRotation(f, Vector3.up);
            var ball = _skullBall ??= RockMesh.Ball(1, 0.03f, true, 12, 8);
            void Part(Vector3 p, Vector3 s, Material m, bool eye = false)
            {
                var o = RockMesh.Put(g, "bone", ball, m, false)!;
                o.transform.localPosition = p * r;
                o.transform.localScale = s * r;
                if (eye)
                    _skullEyes.Add(o.GetComponent<Renderer>());
            }
            Part(Vector3.zero, new Vector3(1f, 0.95f, 1.05f), _bone);
            Part(new Vector3(0, -0.75f, 0.35f), new Vector3(0.62f, 0.42f, 0.6f), _bone);
            Part(new Vector3(-0.38f, -0.05f, 0.84f), new Vector3(0.27f, 0.32f, 0.2f), _dark);
            Part(new Vector3(0.38f, -0.05f, 0.84f), new Vector3(0.27f, 0.32f, 0.2f), _dark);
            Part(new Vector3(-0.38f, -0.05f, 0.98f), Vector3.one * 0.12f, _eye, true);
            Part(new Vector3(0.38f, -0.05f, 0.98f), Vector3.one * 0.12f, _eye, true);
            Part(new Vector3(0, -0.42f, 0.95f), new Vector3(0.1f, 0.14f, 0.1f), _dark);
            return g;
        }

        Mesh? _skullBall;

        /// <summary>A wall of stacked skulls and bone ends, 4 m to a repeat: eight rows.</summary>
        static Texture2D SkullWall()
        {
            const int N = 512, C = 64;
            var sheet = new Pics.Sheet<Color32>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        int row = y / C, sx = (x + (row % 2) * C / 2) % N, col = sx / C;
                        float u = (sx % C + 0.5f) / C * 2f - 1f, v = (y % C + 0.5f) / C * 2f - 1f, g;
                        if (row % 4 == 3)
                        {   // a course of long bones, end on: rings
                            float uu = Mathf.Repeat((u + 1f) * 1.5f, 1f) * 2f - 1f, vv = Mathf.Repeat((v + 1f) * 1.5f, 1f) * 2f - 1f, d = Mathf.Sqrt(uu * uu + vv * vv);
                            g = d > 0.95f ? 0.1f : d < 0.35f ? 0.3f : 0.95f - 0.4f * d;
                        }
                        else
                        {
                            float k = 0.8f + 0.25f * RockMesh.Hash(col, row, 91);
                            float head = Mathf.Sqrt(u * u / 0.82f + (v - 0.12f) * (v - 0.12f) / 0.72f), jaw = Mathf.Max(Mathf.Abs(u) / 0.5f, Mathf.Abs(v + 0.62f) / 0.33f);
                            g = head < 1f ? k * (1f - 0.45f * head * head) : jaw < 1f ? k * 0.62f : 0.07f;
                            float ex = (Mathf.Abs(u) - 0.36f) / 0.2f, ey = (v - 0.02f) / 0.24f;
                            if (ex * ex + ey * ey < 1f || Mathf.Abs(u) < 0.08f && v < -0.2f && v > -0.4f || v < -0.58f && v > -0.9f && jaw < 1f && Mathf.Repeat(u * 5f, 1f) < 0.16f)
                                g = 0.08f;
                        }
                        byte c = (byte)(Mathf.Clamp01(g) * 255f);
                        px[y * N + x] = new Color32(c, c, c, 255);
                    }
                });
            });
            return Pics.Of("manor_skulls", sheet, () => new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 });
        }
    }
}
