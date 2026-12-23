using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The fort on the clifftop and the low wall you look over the bay from; the gallows road's cutting; the smugglers' cave; the
    /// causeway's stones and chains; the harbour wall and the lighthouse.</summary>
    public sealed partial class HarbourView
    {
        // ------------------------------------------------------------------ the fort

        void Cliffs()
        {
            Fort();
            Parapet();
            Cutting();
            Crags();
            GallowsLooks();
        }

        /// <summary>A stretch of battered wall in courses of stone from a to b (its outside to the left going a to b if side &lt; 0), its
        /// foot at y0, merlons on top.</summary>
        void StoneWall(WildMesh m, Vec2 a, Vec2 b, float side, double y0, double y1, float batter, int seed, bool merlons = true, S stone = S.Plaster)
        {
            Vec2 d = Vec2.Normalize(b - a), o = new Vec2(-d.Y, d.X) * side;
            float len = Vec2.Distance(a, b);
            int rows = Math.Max(1, (int)((y1 - y0) / 1.05)), cols = Math.Max(1, (int)(len / 2.1f));
            for (int j = 0; j < rows; j++)
            {
                double ya = GdMath.Lerp(y0, y1, (double)j / rows), yb = GdMath.Lerp(y0, y1, (j + 0.96) / rows);
                float oa = batter * (1f - (float)j / rows), ob = batter * (1f - (j + 1f) / rows);
                for (int i = -1; i < cols; i++)
                {
                    float s0 = Mathf.Clamp((i + (j % 2) * 0.5f) * len / cols, 0f, len), s1 = Mathf.Clamp((i + 1f + (j % 2) * 0.5f) * len / cols - 0.07f, 0f, len);
                    if (s1 - s0 < 0.2f)
                        continue;
                    float jut = 0.07f * Hs(i, j, seed), t = 0.2f + 0.3f * Hs(i, j, seed + 1);
                    m.Quad(U(a + d * s0 + o * (oa + jut), ya), U(a + d * s1 + o * (oa + jut), ya), U(a + d * s1 + o * (ob + jut), yb), U(a + d * s0 + o * (ob + jut), yb), Way(o), Hs(i, j, seed + 2) < 0.08f ? S.Olive : stone, t - 0.08f, t + 0.08f, Hs(i, j, seed), Hs(i, j, seed) + 0.8f);
                }
            }
            m.Quad(U(a - o * 0.3f, y0), U(b - o * 0.3f, y0), U(b, y1), U(a, y1), Way(o), S.Dark, 0.4f, 0.6f);
            if (!merlons)
                return;
            int n = Math.Max(2, (int)(len / 2.3f));
            for (int k = 0; k < n; k++)
            {
                m.At = Matrix4x4.TRS(U(a + d * (len * (k + 0.5f) / n) - o * 0.35f, y1), Along(d), Vector3.one);
                m.Box(new Vector3(0, 0.62f, 0), new Vector3(1.0f, 1.3f, len / n * 0.58f), stone, null, 0.32f + 0.15f * Hs(k, 3, seed)).Box(new Vector3(0, 1.32f, 0), new Vector3(1.2f, 0.18f, len / n * 0.66f), stone, null, 0.42f).Box(new Vector3(0, -0.05f, 0), new Vector3(1.3f, 0.3f, len / n), stone, null, 0.36f);
            }
            m.At = Matrix4x4.identity;
        }

        /// <summary>A round tower: courses of stone, a ring of corbels, battlements, a cone of slates.</summary>
        void Tower(WildMesh m, RockMesh glow, Vec2 c, double y0, double y1, float r, bool roof, int seed)
        {
            const int N = 18;
            int rows = (int)((y1 - y0) / 1.05);
            Vector3 P(int i, float rr, double y) => U(c + V(Math.Cos(i * Math.PI * 2 / N), Math.Sin(i * Math.PI * 2 / N)) * rr, y);
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < N; i++)
                {
                    double ya = GdMath.Lerp(y0, y1, (double)j / rows), yb = GdMath.Lerp(y0, y1, (j + 0.96) / rows);
                    float ra = r * (1f + 0.1f * (1f - (float)j / rows)) + 0.08f * Hs(i, j, seed), t = 0.2f + 0.3f * Hs((i + j % 2) / 2, j, seed + 1);
                    m.Quad(P(i, ra, ya), P(i + 1, ra, ya), P(i + 1, ra, yb), P(i, ra, yb), P(i, 1f, 0) - U(c, 0), Hs(i, j, seed + 2) < 0.06f ? S.Olive : S.Plaster, t - 0.06f, t + 0.08f);
                }
            for (int i = 0; i < N; i++)
            {
                m.Quad(P(i, r, y1 - 0.9), P(i + 1, r, y1 - 0.9), P(i + 1, r + 0.7f, y1), P(i, r + 0.7f, y1), P(i, 1f, 0) - U(c, 0) + Vector3.down, S.Plaster, 0.25f, 0.5f);
                m.Quad(P(i, r + 0.7f, y1), P(i + 1, r + 0.7f, y1), P(i + 1, r + 0.7f, y1 + 0.7), P(i, r + 0.7f, y1 + 0.7), P(i, 1f, 0) - U(c, 0), S.Plaster, 0.3f, 0.42f);
                if (i % 2 == 0)
                    m.Quad(P(i, r + 0.7f, y1 + 0.7), P(i + 1, r + 0.7f, y1 + 0.7), P(i + 1, r + 0.7f, y1 + 1.6), P(i, r + 0.7f, y1 + 1.6), P(i, 1f, 0) - U(c, 0), S.Plaster, 0.34f, 0.46f).Quad(P(i, r + 0.1f, y1 + 0.7), P(i + 1, r + 0.1f, y1 + 0.7), P(i + 1, r + 0.1f, y1 + 1.6), P(i, r + 0.1f, y1 + 1.6), U(c, 0) - P(i, 1f, 0), S.Plaster, 0.3f, 0.45f).Quad(P(i, r + 0.7f, y1 + 1.6), P(i + 1, r + 0.7f, y1 + 1.6), P(i + 1, r + 0.1f, y1 + 1.6), P(i, r + 0.1f, y1 + 1.6), Vector3.up, S.Plaster, 0.5f, 0.5f);
                m.Tri(P(i, r + 0.7f, y1 + 0.4), P(i + 1, r + 0.7f, y1 + 0.4), U(c, y1 + 0.4), Vector3.up, S.Rock, 0.5f, 0.6f);
            }
            if (roof)
            {
                m.Limb(U(c, y1 + 0.4), U(c, y1 + 3.4), r * 0.62f, r * 0.62f, S.Plaster, 12, seed, 0f, false, 0.4f, 0.6f);
                for (int q = 0; q < 6; q++)
                    m.Limb(U(c, y1 + 3.0 + 0.85 * q), U(c, y1 + 4.0 + 0.85 * q), r * (1.0f - 0.155f * q), r * (0.86f - 0.155f * q), q % 2 == 0 ? S.Slate : S.Slate, 12, seed + q, 0.04f, false, 0.35f + 0.05f * q, 0.75f);
                m.Limb(U(c, y1 + 7.8), U(c, y1 + 10.5), 0.08f, 0.05f, S.Tar, 5);
            }
            for (int k = 0; k < 6; k++)
            {   // (slits, lit)
                float a = k * 1.05f + 0.4f;
                var o = V(Math.Cos(a), Math.Sin(a));
                var p = U(c + o * (r * 1.06f + 0.09f), y0 + (y1 - y0) * (0.55 + 0.25 * (k % 2)));
                var side = Vector3.Cross(Vector3.up, Way(o)).normalized;
                glow.Quad(p - side * 0.13f - Vector3.up * 0.7f, p + side * 0.13f - Vector3.up * 0.7f, p + side * 0.13f + Vector3.up * 0.7f, p - side * 0.13f + Vector3.up * 0.7f, Way(o));
            }
        }

        const double WallTop = 23.0;

        void Fort()
        {
            var y = HarbourTrack.FortYard;
            WildMesh m = new WildMesh(), m2 = new WildMesh();
            var glow = new RockMesh();
            Vec2 sw = V(y.Position.X, y.End.Y), se = y.End, nw = y.Position, ne = V(y.End.X, y.Position.Y);
            // the front, in two pieces, a gate with its portcullis in the middle, guns through the wall either side
            var mid = V((sw.X + se.X) * 0.5 - 6, sw.Y);
            StoneWall(m, sw, mid - V(3.2, 0), 1f, 9.0, WallTop, 0.8f, 9001);
            StoneWall(m, mid + V(3.2, 0), se, 1f, 9.0, WallTop, 0.8f, 9011);
            StoneWall(m, mid - V(3.4, 0), mid + V(3.4, 0), 1f, 18.0, WallTop + 1.4, 0.5f, 9021);
            StoneWall(m2, se, ne, 1f, 6.0, WallTop, 0.8f, 9031);
            StoneWall(m2, nw, sw, 1f, 8.0, WallTop, 0.8f, 9041);
            StoneWall(m2, ne, nw, 1f, 8.0, WallTop, 0.8f, 9051);
            for (int k = 0; k < 9; k++)
            {
                double a0 = Math.PI * k / 9, a1 = Math.PI * (k + 1) / 9;
                Vector3 P(double a) => U(mid + V(-Math.Cos(a) * 3.2, 0.95), 14.6 + 3.2 * Math.Sin(a));
                m.Limb(P(a0), P(a1), 0.55f, 0.55f, S.Plaster, 6, k, 0.1f, false, 0.35f, 0.5f);
            }
            foreach (float x in new[] { -3.2f, 3.2f })
                m.Limb(U(mid + V(x, 0.95), 9), U(mid + V(x, 0.95), 14.6), 0.6f, 0.55f, S.Plaster, 6, 1, 0.1f, false, 0.28f, 0.45f);
            m.Quad(U(mid + V(-3.2, -0.6), 9), U(mid + V(3.2, -0.6), 9), U(mid + V(3.2, -0.6), 18), U(mid + V(-3.2, -0.6), 18), Way(V(0, 1)), S.Dark, 0.2f, 0.4f);
            for (int k = -3; k <= 3; k++)
                m.Limb(U(mid + V(k * 0.85, 0.3), 10.5), U(mid + V(k * 0.85, 0.3), 18), 0.1f, 0.1f, S.Tar, 4, 0, 0, false, 0.8f, 0.9f);
            for (int k = 0; k < 7; k++)
                m.Limb(U(mid + V(-3.1, 0.3), 11.2 + k), U(mid + V(3.1, 0.3), 11.2 + k), 0.09f, 0.09f, S.Tar, 4, 0, 0, false, 0.8f, 0.9f);
            // rock under it all, heaped against its foot
            for (int k = 0; k < 30; k++)
            {
                var p = Vec2.Lerp(sw - V(4, 0), se + V(4, 0), k / 29f) + V(0, 0.8 * Hs(k, 1, 9061));
                if (Math.Abs(p.X - mid.X) < 4.4f || RoadDist(p) < 10.4)
                    continue;
                m.Crag(L(p, -1.2), 1.9f, 1.5f, 2.0f + 2.2f * Hs(k, 2, 9061), k * 40f, 9062 + k, S.Tan, 7, 0.6f, 0.15f, 0.7f);
            }
            foreach (float x in new[] { -15f, -9f, 10f, 16f, 22f })
            {   // the guns nobody has to fear
                var p = V(mid.X + x, y.End.Y + 0.9);
                if (Vec2.Distance(p, _gunP) < 5f || p.X > se.X - 3 || p.X < sw.X + 3)
                    continue;
                m.At = Matrix4x4.TRS(U(p, 17.2), Along(V(0, 1)), Vector3.one);
                m.Box(new Vector3(0, 0, -0.1f), new Vector3(1.7f, 1.5f, 0.5f), S.Dark, null, 0.2f).Limb(new Vector3(0, -0.1f, -0.5f), new Vector3(0, -0.05f, 1.7f), 0.3f, 0.22f, S.Tar, 10, 0, 0, true, 0.75f, 0.9f).Limb(new Vector3(0, -0.05f, 1.5f), new Vector3(0, -0.05f, 1.75f), 0.29f, 0.29f, S.Tar, 10, 0, 0, true, 0.75f, 0.9f);
                m.At = Matrix4x4.identity;
            }
            Tower(m2, glow, sw - V(0, 2.5), 7, WallTop + 3.0, 4.6f, true, 9071);
            Tower(m2, glow, se - V(0, 2.5), 7, WallTop + 3.0, 4.6f, true, 9081);
            Tower(m2, glow, V((nw.X + ne.X) * 0.5, nw.Y + 8), 8, WallTop + 13, 7.5f, false, 9091);   // (the keep, its flag over everything)
            m2.Limb(U(V((nw.X + ne.X) * 0.5, nw.Y + 8), WallTop + 13), U(V((nw.X + ne.X) * 0.5, nw.Y + 8), WallTop + 26), 0.2f, 0.12f, S.Bark, 7);
            Flag(Root, U(V((nw.X + ne.X) * 0.5, nw.Y + 8), WallTop + 25.8), 8f, 5f, true);
            // the bastion the road gun stands on
            var gm = new WildMesh { At = Frame(_gunP - _gunD * 0.4f, GroundH(_gunP), _gunD) };
            for (int j = 0; j < 4; j++)
                for (int k = 0; k < 7; k++)
                {
                    float a0 = Mathf.PI * k / 7f, a1 = Mathf.PI * (k + 0.96f) / 7f, r0 = 3.9f - 0.1f * j, r1 = 3.8f - 0.1f * j, ya = -2.2f + 0.85f * j, yb = ya + 0.81f, t = 0.22f + 0.26f * Hs(k, j, 9101);
                    Vector3 P(float a, float r, float yy) => new Vector3(-Mathf.Cos(a) * r, yy, Mathf.Sin(a) * r * 0.42f + 0.15f);
                    gm.Quad(P(a0, r0, ya), P(a1, r0, ya), P(a1, r1, yb), P(a0, r1, yb), new Vector3(-Mathf.Cos(a0), 0, 1), S.Plaster, t, t + 0.1f);
                }
            gm.Box(new Vector3(0, 0.55f, -0.8f), new Vector3(7.4f, 1.3f, 3.4f), S.Plaster, null, 0.26f);
            foreach (float x in new[] { -1f, 1f })
                gm.Box(new Vector3(x * 2.5f, 1.75f, 0.9f), new Vector3(2.4f, 1.2f, 1.1f), S.Plaster, null, 0.32f).Box(new Vector3(x * 2.5f, 2.42f, 0.9f), new Vector3(2.6f, 0.2f, 1.3f), S.Plaster, null, 0.42f);
            gm.Commit(Root, "bastion");
            _roadGun = Cannon(Root, Frame(_gunP - _gunD * 0.6f, GroundH(_gunP) + 1.2, _gunD).MultiplyPoint3x4(Vector3.zero), Along(_gunD), 1.05f);
            m.Commit(Root, "fort front");
            m2.Commit(Root, "fort");
            glow.Commit(Root, "fort slits", PaneM, false);
        }

        Transform _roadGun = null!;

        /// <summary>The low wall round the clifftop: what you look over the bay from.</summary>
        void Parapet()
        {
            var m = new WildMesh();
            for (double s = Sm(7, 0.88); s < Sm(12, 0.62) - 0.5; s += 1.5)
            {
                Vec2 a = Q(s, -9.2, 2.0), b = Q(s + 1.5, -9.2, 2.0), c = (a + b) * 0.5f;
                if (RoadDist(c) < 8.9)
                    continue;
                double g = Lie(Q(s + 0.75, -7.0, 2.0));
                int k = (int)(s * 2);
                m.At = Matrix4x4.TRS(U(c, g), Along(b - a), Vector3.one);
                float len = Vec2.Distance(a, b);
                m.Box(new Vector3(0, -1.6f, 0), new Vector3(1.0f, 4.0f, len + 0.02f), S.Plaster, null, 0.22f + 0.2f * Hs(k, 1, 9111));
                m.Box(new Vector3(0, 0.5f, 0), new Vector3(0.86f, 0.5f, len * 0.96f), S.Plaster, null, 0.26f + 0.2f * Hs(k, 2, 9111));
                if (k / 3 % 2 == 0)
                    m.Box(new Vector3(0, 1.0f, 0), new Vector3(0.86f, 0.6f, len + 0.02f), S.Plaster, null, 0.32f + 0.18f * Hs(k, 3, 9111)).Box(new Vector3(0, 1.34f, 0), new Vector3(1.04f, 0.14f, len + 0.04f), S.Plaster, null, 0.45f);
                if (k % 24 == 0 && RoadDist(c) > 8.4)
                {   // (an old gun between two teeth, looking out over the bay)
                    m.Limb(new Vector3(-1.1f, 1.35f, 0), new Vector3(0.6f, 1.2f, 0), 0.18f, 0.27f, S.Tar, 9, 0, 0, true, 0.75f, 0.9f);
                }
            }
            m.At = Matrix4x4.identity;
            m.Commit(Root, "parapet");
        }

        /// <summary>The gallows road's cutting: rock close on the right, lower on the left.</summary>
        void Cutting()
        {
            var end = Shell("cave").S0 - 3.0;
            // (the bluff between the fort's corner and the cutting)
            var bluff = new WildMesh();
            for (int k = 0; k < 90; k++)
            {
                var p = V(-122 - 34 * Hs(k, 1, 9119), -172 + 46 * Hs(k, 2, 9119));
                if (RoadDist(p) < 14.5 || HarbourTrack.FortYard.Grow(6.5f).HasPoint(p))
                    continue;
                if (k % 3 == 2)
                    bluff.Blob(L(p, 0.6), new Vector3(2.4f, 1.9f, 2.3f) * (0.7f + 0.6f * Hs(k, 3, 9119)), k % 2 == 0 ? S.Olive : S.Fir, k, 0.32f, 0.2f, 0.95f, null, 8, 5);
                else
                    bluff.Crag(L(p, -2.5), 2.4f, 2.1f, 5.0f + 4.5f * Hs(k, 4, 9119), 80f * k, 9120 + k, k % 4 == 0 ? S.Rock : S.Tan, 7, 0.65f, 0.2f, 0.8f);
            }
            bluff.Commit(Root, "bluff");
            for (int part = 0; part < 3; part++)
            {
                var m = new WildMesh();
                double a = GdMath.Lerp(Sm(11, 0.55), end, part / 3.0), b = GdMath.Lerp(Sm(11, 0.55), end, (part + 1) / 3.0);
                for (double s = a; s < b; s += 1.9)
                {
                    int k = (int)(s * 3);
                    float hs = Hs(k, 1, 9121);
                    for (int q = 0; q < 3; q++)
                    {   // (stepped back, higher each row)
                        var p = Q(s, 10.9 + 3.0 * q + 0.5 * hs, 2.0);
                        m.Crag(U(p, GroundH(T.AtLap(s)) - 1.5), 1.75f + 0.3f * q, 1.6f, 6.0f + 4.8f * q + 3.0f * Hs(k, q + 2, 9121), 90f * hs, 9122 + k + q, q == 2 && k % 3 == 0 ? S.Rock : S.Tan, 7, 0.72f, 0.1f, 0.75f);
                    }
                    foreach (float o in new[] { 20.5f, 25.5f, 31f })
                    {   // (and on up the slope over it)
                        var p = Q(s + 1.2 * hs, o, 4.0);
                        m.Crag(L(p, -3.0), 2.6f, 2.3f, 6.5f + 4.5f * Hs(k, (int)o, 9123), 90f * hs + o, 9322 + k + (int)o, k % 3 == 0 ? S.Rock : S.Tan, 7, 0.68f, 0.2f, 0.8f);
                    }
                    if (s > Sm(12, 0.62))
                        m.Crag(U(Q(s, -10.7 - 0.4 * hs, 2.0), GroundH(T.AtLap(s)) - 1.5), 1.6f, 1.6f, 4.6f + 1.2f * hs, 80f * hs, 9222 + k, S.Tan, 7, 0.65f, 0.1f, 0.75f);
                    if (k % 4 == 0)
                        m.Blob(U(Q(s, 13.6, 2.0), GroundH(T.AtLap(s)) + 5.2 + 1.5 * hs), new Vector3(1.9f, 1.7f, 1.8f), S.Olive, k, 0.35f, 0f, 0.9f, null, 7, 4);
                }
                m.Commit(Root, "cutting");
            }
        }

        /// <summary>The cliffs over the bay: under the fort, under the street's houses, under the tavern.</summary>
        void Crags()
        {
            var m = new WildMesh();
            for (int k = 0; k < 40; k++)
            {   // (the bay's north shore)
                var p = V(-110 + 76.0 * k / 39.0, -65.6 + 1.2 * Hs(k, 1, 9131));
                double top = Lie(p + V(0, -4));
                m.Crag(U(p, -3.2), 1.9f, 1.8f, (float)top + (p.X > -113 && p.X < -76 ? 2.9f : 2.6f + 1.2f * Hs(k, 2, 9131)), k * 37f, 9132 + k, k % 4 == 0 ? S.Rock : S.Tan, 7, 0.75f, 0.05f, 0.75f);
                if (k % 3 == 0)
                    m.Crag(U(p + V(1.5 * Hs(k, 3, 9131), 3.5 + 3.0 * Hs(k, 4, 9131)), -3.0), 1.1f, 1f, 2.6f + 1.4f * Hs(k, 5, 9131), k * 60f, 9172 + k, S.Rock, 6, 0.6f, 0.05f, 0.55f);
            }
            for (double s = Sm(7, 0.88); s < Sm(12, 0.55); s += 2.3)
            {   // (the cliff below the clifftop's wall)
                int k = (int)(s * 3);
                var p = Q(s, -11.6, 2.0);
                double lo = Math.Min(Lie(p), Lie(Q(s, -16.0, 2.0))), hi = GroundH(T.AtLap(s)) - 0.7;
                if (hi - lo < 1.5)
                    continue;
                m.Crag(U(p, lo - 2.0), 2.0f, 1.7f, (float)(hi - lo) + 2.0f, 80f * Hs(k, 1, 9141), 9142 + k, S.Tan, 7, 0.75f, 0.1f, 0.8f);
                var p2 = Q(s, -14.6, 2.0);
                m.Crag(U(p2, Lie(p2) - 1.0), 1.8f, 1.6f, (float)(hi - lo) * (0.35f + 0.35f * Hs(k, 2, 9141)) + 1f, 80f * Hs(k, 3, 9141), 9242 + k, S.Tan, 7, 0.65f, 0.1f, 0.7f);
            }
            m.Commit(Root, "sea cliffs");
        }

        /// <summary>The gallows: two posts and a long beam right out over the road, stayed like a crane's; stocks, a raven's perch.</summary>
        void GallowsLooks()
        {
            var cage = T.Hazards.Find(h => h.Id == "gibbet")!;
            var mid = (cage.A + cage.B) * 0.5f;
            var g = HarbourTrack.Gallows;
            var d = Vec2.Normalize(mid - g);
            float reach = Vec2.Distance(mid, g);
            double road = GroundH(mid);
            float up = (float)(road + 13.0 - Lie(g));
            var m = new WildMesh { At = Frame(g, Lie(g), d) };
            m.Box(new Vector3(0, 0.7f, 0), new Vector3(6f, 0.25f, 5f), S.Plank, null, 0.5f);
            foreach (float x in new[] { -2.7f, 2.7f })
                foreach (float z in new[] { -2.2f, 2.2f })
                    m.Limb(new Vector3(x, -1.5f, z), new Vector3(x, 0.7f, z), 0.2f, 0.2f, S.Bark, 6);
            m.Limb(new Vector3(0, -2f, 0), new Vector3(0, up + 2.2f, 0), 0.5f, 0.36f, S.Bark, 8, 1, 0.08f, true, 0.35f, 0.7f);
            m.Limb(new Vector3(0, up - 0.2f, -4.5f), new Vector3(0, up + 0.2f, reach + 0.8f), 0.36f, 0.24f, S.Bark, 7, 2, 0.08f, true, 0.45f, 0.7f);
            m.Limb(new Vector3(0, up - 5.5f, 0.2f), new Vector3(0, up, 5.2f), 0.24f, 0.24f, S.Bark, 6, 3, 0.05f, false, 0.4f, 0.6f);
            Rope(m, new Vector3(0, up + 2.1f, 0), new Vector3(0, up + 0.4f, reach), 0.06f);
            Rope(m, new Vector3(0, up + 2.1f, 0), new Vector3(0, up, -4.4f), 0.06f);
            m.Box(new Vector3(0, up - 1.6f, -4.3f), new Vector3(1.3f, 2.2f, 1.3f), S.Rock, null, 0.5f);
            // an empty noose, for the look of it, and steps
            Rope(m, new Vector3(0, up, 2.2f), new Vector3(0, up - 6f, 2.2f), 0.05f, 0f, S.Rope);
            for (int k = 0; k < 10; k++)
            {
                float a = k * 0.6283f, b = a + 0.6283f;
                m.Limb(new Vector3(Mathf.Sin(a) * 0.3f, up - 6.45f + Mathf.Cos(a) * 0.45f, 2.2f), new Vector3(Mathf.Sin(b) * 0.3f, up - 6.45f + Mathf.Cos(b) * 0.45f, 2.2f), 0.05f, 0.05f, S.Rope, 4);
            }
            for (int k = 0; k < 4; k++)
                m.Box(new Vector3(-3.4f - 0.4f * k, 0.55f - 0.22f * k, 0), new Vector3(0.45f, 0.12f, 1.6f), S.Plank, null, 0.55f);
            _cageTop = m.At.MultiplyPoint3x4(new Vector3(0, up, reach));
            m.At = Matrix4x4.identity;
            m.Commit(Root, "gallows");
        }

        /// <summary>Where the cage's chain hangs from.</summary>
        Vector3 _cageTop;

        // ------------------------------------------------------------------ the smugglers' cave

        void Cave()
        {
            var sh = Shell("cave");
            const int Nq = 18;
            int n = (int)Math.Ceiling((sh.S1 - sh.S0) / 2.6);
            Vec2 Dir_(double s) => Going(s, 8.0);
            float Sq(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
            Vector3 In(int i, int q)
            {
                double s = sh.S0 + (sh.S1 - sh.S0) * i / n;
                var d = Dir_(s);
                float a = Mathf.PI * q / Nq, rough = Hs(i, q, 9301);
                float lat = -Sq(Mathf.Cos(a), 0.55f) * (float)(sh.HalfW + 0.6 + 1.9 * rough), y = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.62f) * (float)(sh.High + 0.8 + 3.0 * rough);
                var c = T.AtLap(s);
                var p = c + new Vec2(-d.Y, d.X) * lat;
                return U(p, (q == 0 || q == Nq ? -4.0 : GroundH(c)) + y);
            }
            Vector3 Out(int i, int q)
            {
                double s = sh.S0 + (sh.S1 - sh.S0) * i / n;
                var d = Dir_(s);
                float a = Mathf.PI * q / Nq, rough = Hs(i / 2, q, 9302), ends = Mathf.Min(1f, Mathf.Min(i, n - i) * 0.34f);
                float lat = -Sq(Mathf.Cos(a), 0.75f) * (19.5f + 5.5f * ends + 4f * rough), y = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.8f) * (28f + 5f * ends + 6f * rough);
                var c = T.AtLap(s) + d * ((Hs(i, q, 9303) - 0.5f) * 1.6f);
                return U(c + new Vec2(-d.Y, d.X) * lat, (q == 0 || q == Nq ? -4.5 : GroundH(T.AtLap(s))) + y);
            }
            // (pieces along it: eight lamps an object)
            WildMesh inside = new WildMesh(), hill = new WildMesh();
            for (int i = 0; i < n; i++)
            {
                var core = U(T.AtLap(sh.S0 + (sh.S1 - sh.S0) * (i + 0.5) / n), 7.0);
                for (int q = 0; q < Nq; q++)
                {
                    Vector3 a = In(i, q), b = In(i + 1, q), e = In(i + 1, q + 1), g = In(i, q + 1);
                    float t = 0.22f + 0.36f * Hs(i, q, 9304), wet = Mathf.Min(a.y, g.y) < 3f ? -0.14f : 0f;
                    inside.Quad(a, b, e, g, core - (a + e) * 0.5f, (a.y + e.y) * 0.5f < 1.2f ? S.Pine : Hs(i, q, 9305) < 0.22f ? S.Slate : S.Rock, t + wet, t + wet + 0.24f, Hs(i, q, 1), Hs(i, q, 1) + 1.3f);
                    a = Out(i, q); b = Out(i + 1, q); e = Out(i + 1, q + 1); g = Out(i, q + 1);
                    bool top = q > 5 && q < Nq - 6;
                    t = top ? 0.45f : 0.2f + 0.04f * Mathf.Min(q, Nq - 1 - q);
                    hill.Quad(a, b, e, g, (a + e) * 0.5f - core, top && Hs(i, q, 9306) < 0.8f ? S.Olive : (i + q) % 5 == 0 ? S.Rock : S.Tan, t, t + 0.3f + 0.15f * Hs(i, q, 9307), Hs(i, q, 2), Hs(i, q, 2) + 1.7f);
                }
                if (i % 5 == 4 || i == n - 1)
                {
                    inside.Commit(Root, "cave", false);
                    inside = new WildMesh();
                }
            }
            foreach (int i in new[] { 0, n })
            {
                double s = i == 0 ? sh.S0 : sh.S1;
                var d = Dir_(s) * (i == 0 ? -1f : 1f);
                var o = Way(d);
                for (int q = 0; q < Nq; q++)
                    hill.Quad(In(i, q), In(i, q + 1), Out(i, q + 1), Out(i, q), o, S.Tan, 0.25f, 0.6f, 0f, 2f);
                var c = T.AtLap(s);
                var r = new Vec2(-d.Y, d.X);
                foreach (float side in new[] { -1f, 1f })
                    for (int k = 0; k < 5; k++)
                    {   // (crags leaning round the mouths; none in the way of the bay, seen from the fort)
                        if (i == 0 && side > 0f && k > 0)
                            continue;
                        var p = c + r * (side * (17.2f + 3.6f * k)) + d * (1.0f - 0.9f * k);
                        hill.Crag(U(p, Math.Min(High(p), GroundH(c)) - 2), 3.0f, 2.7f, 19f - 3f * k + 5f * Hs(k, i, 9308), 30f * k, k + i + (int)side + 9310, S.Tan, 8, 0.55f, 0.1f, 0.8f);
                    }
                for (int q = 5; q <= Nq - 5; q++)
                {
                    var p = In(i, q);
                    hill.Limb(p + Vector3.up * 1.2f - o * 1.4f, p + Vector3.down * (1.0f + 2.0f * Hs(q, i, 9309)) - o * 1.4f, 1.0f, 0.05f, S.Rock, 6, q, 0.2f, false, 0.4f, 0.8f);
                }
            }
            // a skull out of the rock over the way in, worn, two caves for eyes (a landmark seen from the gallows road)
            {
                var d = Dir_(sh.S0) * -1f;
                hill.At = Frame(T.AtLap(sh.S0) + d * 1.6f, GroundH(T.AtLap(sh.S0)) + 27.5, d);
                hill.Blob(new Vector3(0, 0.5f, -3f), new Vector3(7.4f, 6.4f, 5f), S.Tan, 77, 0.12f, 0.2f, 0.95f, null, 12, 8);
                foreach (float x in new[] { -1f, 1f })
                    hill.Blob(new Vector3(x * 2.7f, -0.2f, 1.35f), new Vector3(1.6f, 1.75f, 0.9f), S.Dark, 5, 0.12f, 0f, 0.3f, null, 9, 6).Blob(new Vector3(x * 4.8f, -2.6f, 0.3f), new Vector3(1.6f, 1.2f, 1.6f), S.Tan, 6, 0.15f, 0.2f, 0.8f);
                hill.Tri(new Vector3(-0.9f, -2.9f, 1.9f), new Vector3(0.9f, -2.9f, 1.9f), new Vector3(0, -1.2f, 2.15f), Vector3.forward, S.Dark, 0.1f, 0.2f);
                for (int k = 0; k < 8; k++)
                    hill.Limb(new Vector3(-3.9f + 1.12f * k, -3.7f, 0.9f), new Vector3(-3.9f + 1.12f * k, -5.9f - 0.8f * Hs(k, 1, 9311), 0.9f), 0.62f, 0.4f, S.Tan, 6, k, 0.15f, true, 0.6f, 0.9f);
                hill.At = Matrix4x4.identity;
            }
            hill.Commit(Root, "cave hill");
            var dress = new WildMesh();
            for (int k = 0; k < 60; k++)
            {   // stalactites all along
                int i = 1 + (int)(Hs(k, 1, 9312) * (n - 1.01f)), q = 5 + k % 9;
                var p = In(i, q);
                dress.Limb(p + Vector3.up * 1f, p + Vector3.down * (1.2f + 4.4f * Hs(k, 2, 9312) * Hs(k, 3, 9312)), 0.75f, 0.03f, S.Rock, 6, k, 0.2f, false, 0.25f, 0.7f);
            }
            dress.Commit(Root, "stalactites", false);
            Dock(sh);
        }

        /// <summary>The dock and what's on it: contraband up the right side, a jetty and boats on the left, lamps on posts, water that drips.</summary>
        void Dock(KartShell sh)
        {
            WildMesh a = new WildMesh(), b = new WildMesh();
            var lamp = new RockMesh();
            var gold = new WildMesh();
            // the dock's edge on the left: a baulk, piles, bollards
            for (double s = sh.S0 + 13.0; s < sh.S1 + 1.0; s += 1.6)
            {
                int k = (int)(s * 2);
                Vec2 p = Q(s, -8.9, 4.0), q = Q(s + 1.6, -8.9, 4.0);
                double y = GroundH(T.AtLap(s));
                a.Limb(U(p, y + 0.08), U(q, y + 0.08), 0.2f, 0.2f, S.Bark, 6, 0, 0, false, 0.4f, 0.6f);
                foreach (double o in new[] { 0.0, 0.8 })
                    a.Limb(U(Q(s + o, -9.2, 4.0), -3.5), U(Q(s + o, -9.2, 4.0), y - 0.02), 0.36f, 0.34f, S.Tar, 7, k, 0.12f, true, 0.2f, 0.6f);
                if (k % 7 == 3)
                    a.Limb(U(p, y), U(p, y + 0.85), 0.2f, 0.17f, S.Tar, 8, 0, 0, true, 0.4f, 0.7f);
            }
            // boats alongside, loaded
            for (int k = 0; k < 3; k++)
            {
                double s = sh.S0 + 21.0 + 11.0 * k;
                var g = Node("boat");
                var bm = new WildMesh();
                RowBoat(bm, Vector3.zero, Quaternion.identity, 5.2f, k == 1 ? S.Paint : S.Tar, false);
                for (int q = 0; q < 4; q++)
                    if ((q + k) % 2 == 0)
                        Barrel(bm, new Vector3(0.25f * (q % 2 == 0 ? 1 : -1), 0.3f, -1.2f + 0.8f * q), Quaternion.identity, 0.34f, 0.85f, q);
                    else
                        Crate(bm, new Vector3(0, 0.3f, -1.2f + 0.8f * q), 12f * q, 0.7f, q);
                bm.Commit(g, "boat", false);
                g.localPosition = U(Q(s, -11.0, 4.0), SeaY - 0.35);
                g.localRotation = Along(Going(s, 4.0));
                _boats.Add((g, 40 + k));
            }
            // the contraband: rum, powder (red bands), crates, a chest or two left open
            for (double s = sh.S0 + 9.0; s < sh.S1 - 4.0; s += 3.4)
            {
                int k = (int)(s * 3);
                var c = Q(s, 11.4, 4.0);
                var keg = T.Hazards.Find(h => h.Id == "powder_keg")!;
                b.At = Frame(c, GroundH(T.AtLap(s)), new Vec2(Going(s, 4.0).Y, -Going(s, 4.0).X));   // (its front to the road)
                switch (k % 3)
                {
                    case 0:
                        for (int row = 0; row < 3; row++)
                            for (int q = 0; q < 4 - row; q++)
                                Barrel(b, new Vector3(-1.45f + 0.96f * q + 0.48f * row, 0.47f + 0.83f * row, 0.9f), Quaternion.Euler(-90, 0, 0), 0.47f, 1.25f, k + q + row, row == 1 ? S.Bark : S.Plank);
                        break;
                    case 1:
                        Crate(b, new Vector3(-0.8f, 0, 0), 6, 1.4f, k); Crate(b, new Vector3(0.8f, 0, 0.2f), -9, 1.25f, k + 1); Crate(b, new Vector3(0.1f, 1.36f, 0), 25, 1.1f, k + 2); Sack(b, new Vector3(1.5f, 0, 1.2f), 0.45f, k);
                        break;
                    default:
                        for (int row = 0; row < 2; row++)
                            for (int q = 0; q < 5 - row; q++)
                            {
                                var p = new Vector3(-1.5f + 0.75f * q + 0.37f * row, 0.9f * row, 0.2f);
                                Barrel(b, p, Quaternion.identity, 0.36f, 0.9f, k + q, S.Tar);
                                b.Limb(p + Vector3.up * 0.38f, p + Vector3.up * 0.52f, 0.375f, 0.375f, S.Paint, 12, 0, 0, false, 0.7f, 0.8f);
                            }
                        // (an open chest)
                        b.Box(new Vector3(0, 0.35f, 1.5f), new Vector3(1.3f, 0.7f, 0.8f), S.Bark, null, 0.45f).Box(new Vector3(0, 0.95f, 1.05f), new Vector3(1.3f, 0.65f, 0.14f), S.Bark, Quaternion.Euler(-18, 0, 0), 0.45f);
                        foreach (float x in new[] { -0.5f, 0.5f })
                            b.Box(new Vector3(x, 0.36f, 1.5f), new Vector3(0.12f, 0.74f, 0.86f), S.Ochre, null, 0.5f);
                        b.Blob(new Vector3(0, 0.7f, 1.5f), new Vector3(0.55f, 0.22f, 0.32f), S.Ochre, k, 0.35f, 0.4f, 1f, null, 9, 5);
                        break;
                }
                b.At = Matrix4x4.identity;
            }
            // lamps: on the dock's edge, hung from chains down the middle, by the stacks
            for (int k = 0; k < 8; k++)
            {
                double s = sh.S0 + 5.0 + 6.0 * k;
                if (s > sh.S1 - 1.5)
                    break;
                bool left = k % 2 == 0;
                double y = GroundH(T.AtLap(s));
                Vec2 p = Q(s, left ? -9.0 : 9.2, 4.0);
                a.Limb(U(p, y - 0.2), U(p, y + 4.4), 0.13f, 0.1f, S.Bark, 6, k, 0.1f, false, 0.3f, 0.6f);
                var to = Way(Q(s, 0.0) - p).normalized;
                a.Limb(U(p, y + 4.3), U(p, y + 4.5) + to * 1.0f, 0.07f, 0.06f, S.Bark, 5);
                var at = U(p, y + 4.0) + to * 1.0f;
                Lantern(a, lamp, at, 0.32f);
                Light(W3(p + Vec2.Normalize(Q(s, 0.0) - p) * 1.3f, y + 3.9), Col(1.0, 0.66, 0.32), 26.0, 85.0);
                if (left)
                    _seaLamps.Add(new Vector4(at.x, at.y, at.z, 1f));
            }
            foreach (double f in new[] { 0.3, 0.72 })
            {   // cold daylight down a chimney in the roof, on the water
                double s = GdMath.Lerp(sh.S0, sh.S1, f);
                Light(W3(Q(s, -6.0, 4.0), 13.0), Col(0.4, 0.75, 0.85), 30.0, 150.0);
            }
            Shaft(U(Q(sh.S0 + 20.0, -10.0, 4.0), 22.5), U(Q(sh.S0 + 24.0, -9.0, 4.0), -0.6), 1.6f, 4.0f, new Color(0.3f, 0.55f, 0.6f, 0.35f));
            Shaft(U(Q(sh.S0 + 39.0, -9.0, 4.0), 22.5), U(Q(sh.S0 + 42.0, -10.5, 4.0), -0.6), 1.3f, 3.4f, new Color(0.3f, 0.55f, 0.6f, 0.35f));
            a.Commit(Root, "dock", false);
            b.Commit(Root, "contraband", false);
            lamp.Commit(Root, "cave lamps", LampM, false);
        }

        readonly Dictionary<Color, Material> _shaftMats = new Dictionary<Color, Material>();

        /// <summary>A shaft of light through dusty air: two soft additive sheets crossed, from a hole at `top` widening to `foot`.</summary>
        void Shaft(Vector3 top, Vector3 foot, float w0, float w1, Color c)
        {
            if (Pics.Find("cove_shaft") is not { } dust)
            {
                const int W_ = 32, H_ = 64;
                var sheet = new Pics.Sheet<Color>(W_ * H_, px =>
                {
                    Pics.Rows(H_, y =>
                    {
                        for (int x = 0; x < W_; x++)
                        {
                            float u = Mathf.Abs((x + 0.5f) / W_ * 2f - 1f), v = (y + 0.5f) / H_, k = Mathf.SmoothStep(1f, 0f, u) * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, v * 1.4f)) * Mathf.Min(1f, (1f - v) * 12f);
                            px[y * W_ + x] = new Color(k, k, k, k);
                        }
                    });
                });
                dust = Picture_("cove_shaft", W_, H_, sheet, true);
            }
            if (!_shaftMats.TryGetValue(c, out var m))
            {
                m = Mats.Unlit(c, "cove_shaft", true, true);
                m.SetTexture("_BaseMap", dust);
                _shaftMats[c] = m;
            }
            var way = (foot - top).normalized;
            var x0 = Vector3.Cross(way, Vector3.forward).normalized;
            var mesh = new Mesh { name = "shaft" };
            var v3 = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int k = 0; k < 3; k++)
            {
                var s = Quaternion.AngleAxis(60f * k, way) * x0;
                int i = v3.Count;
                v3.AddRange(new[] { foot - s * w1, foot + s * w1, top + s * w0, top - s * w0 });
                uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            mesh.SetVertices(v3);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            SmuckoDome.Game.World.MeshCheck.Heal(mesh);
            mesh.RecalculateBounds();
            RockMesh.Put(Root, "shaft", mesh, m, false);
        }

        // ------------------------------------------------------------------ the causeway

        void Causeway()
        {
            var m = new WildMesh();
            int parts = 0;
            for (double s = Sm(17, 0.05); s < Sm(23, 0.95); s += 1.5)
            {
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    if (!T.IsWater(Q(s, side * 13.0, 3.0)) || ShortcutDist(Q(s, side * 9.6, 3.0)) < 4.6 || RoadDist(Q(s, side * 9.6, 3.0)) < 9.0)
                        continue;
                    // big old blocks, stepped, weed on them where the sea reaches
                    Vec2 p = Q(s + 0.75, side * 9.55, 3.0), d = Going(s + 0.75, 3.0);
                    int k = (int)(s * 2) + (side > 0 ? 500 : 0);
                    m.At = Matrix4x4.TRS(U(p, 0.2), Along(d), Vector3.one);
                    float o = (float)side;
                    m.Box(new Vector3(-o * 0.2f, -0.22f, 0), new Vector3(1.9f, 0.6f, 1.52f), S.Rock, Quaternion.Euler(0, 3f * (Hs(k, 1, 9401) - 0.5f), 2f * (Hs(k, 2, 9401) - 0.5f)), 0.45f + 0.25f * Hs(k, 3, 9401));
                    for (int q = 0; q < 4; q++)
                        m.Box(new Vector3(o * (0.25f + 0.42f * q + 0.2f * Hs(k, q, 9402)), -0.85f - 0.7f * q, q % 2 == 0 ? 0.35f : -0.35f), new Vector3(1.9f, 0.74f, 1.5f), q == 0 && Hs(k, 9, 9402) < 0.5f ? S.Rock : S.Olive, Quaternion.Euler(0, 8f * (Hs(k, q + 4, 9402) - 0.5f), 0), 0.2f + 0.2f * Hs(k, q, 9403));
                    if (k % 5 == 0)
                        m.Crag(new Vector3(o * 2.6f, -3f, 0.3f), 0.9f, 0.9f, 2.4f + 0.9f * Hs(k, 5, 9401), k * 30f, k, S.Rock, 6, 0.6f, 0.1f, 0.6f);
                }
                if (++parts % 24 == 0)
                {
                    m.At = Matrix4x4.identity;
                    m.Commit(Root, "causeway");
                    m = new WildMesh();
                }
            }
            m.At = Matrix4x4.identity;
            m.Commit(Root, "causeway");
            // posts and chains; a lamp on every fourth
            var c = new WildMesh();
            var lamp = new RockMesh();
            int n = 0;
            foreach (var (a, b) in _chains)
            {
                Vector3 pa = U(a, 0.2), pb = U(b, 0.2);
                c.Limb(pa - Vector3.up * 0.3f, pa + Vector3.up * 0.95f, 0.26f, 0.2f, S.Rock, 7, n, 0.1f, true, 0.45f, 0.8f).Limb(pa + Vector3.up * 0.95f, pa + Vector3.up * 1.12f, 0.27f, 0.15f, S.Rock, 7, n, 0.1f, true, 0.6f, 0.85f);
                Chain(c, pa + Vector3.up * 0.8f, pb + Vector3.up * 0.8f, 0.28f, 9);
                if (n % 4 == 1)
                {
                    c.Limb(pa + Vector3.up, pa + Vector3.up * 3.4f, 0.07f, 0.06f, S.Tar, 6);
                    Lantern(c, lamp, pa + Vector3.up * 3.75f, 0.27f);
                }
                n++;
            }
            c.Commit(Root, "chains");
            lamp.Commit(Root, "causeway lamps", LampM, false);
        }

        /// <summary>A chain hanging from a to b: flat links, every other one turned.</summary>
        static void Chain(WildMesh m, Vector3 a, Vector3 b, float sag, int links, float r = 0.1f)
        {
            Vector3 P(float f) => Vector3.Lerp(a, b, f) + Vector3.down * (sag * 4f * f * (1f - f));
            for (int k = 0; k < links; k++)
            {
                Vector3 p = P((float)k / links), q = P((k + 1f) / links), w = (q - p).normalized;
                var s = Vector3.Cross(w, k % 2 == 0 ? Vector3.up : Vector3.Cross(w, Vector3.up).normalized).normalized * r;
                Vector3 e = w * (Vector3.Distance(p, q) * 0.12f);
                m.Limb(p - e + s, q + e + s, r * 0.36f, r * 0.36f, S.Tar, 4, 0, 0, false, 0.75f, 0.9f).Limb(p - e - s, q + e - s, r * 0.36f, r * 0.36f, S.Tar, 4, 0, 0, false, 0.75f, 0.9f)
                    .Limb(p - e + s, p - e - s, r * 0.36f, r * 0.36f, S.Tar, 4, 0, 0, false, 0.75f, 0.9f).Limb(q + e + s, q + e - s, r * 0.36f, r * 0.36f, S.Tar, 4, 0, 0, false, 0.75f, 0.9f);
            }
        }

        // ------------------------------------------------------------------ home: the harbour wall, the lighthouse

        Transform _beam = null!;

        void Home()
        {
            var m = new WildMesh();
            var glow = new RockMesh();
            // the harbour wall round the outside of the bends
            double s0 = Sm(22, 0.35), s1 = Sm(24, 0.1);
            for (double s = s0; s < s1; s += 3.0)
            {
                Vec2 a = Q(s, 9.0, 2.0), b = Q(Math.Min(s1, s + 3.0), 9.0, 2.0);
                if (Vec2.Distance((a + b) * 0.5f, HarbourTrack.Lighthouse) < 5.6f || Vec2.Distance(a, b) < 0.3f)
                    continue;
                StoneWall(m, a, b, -1f, -0.4, 3.6, 0.25f, 9501 + (int)s, false, S.Rock);
                Vec2 d = Vec2.Normalize(b - a), o = new Vec2(-d.Y, d.X);
                m.At = Matrix4x4.TRS(U((a + b) * 0.5f + o * 0.75f, 3.7), Along(d), Vector3.one);
                float len = Vec2.Distance(a, b);
                m.Box(Vector3.zero, new Vector3(2.0f, 0.34f, len + 0.05f), S.Rock, null, 0.7f).Box(new Vector3(0.4f, -2.8f, 0), new Vector3(1.2f, 5.6f, len + 0.05f), S.Rock, null, 0.3f);
                m.At = Matrix4x4.identity;
                if ((int)(s / 3.0) % 3 == 0)
                {   // (a ring and a hanging net on it)
                    var p = U((a + b) * 0.5f - o * 0.3f, 2.6);
                    for (int k = 0; k < 8; k++)
                        for (int q = 0; q < 5; q++)
                        {
                            Vector3 N_(int i, int j) => p + Way(d) * ((i - 4) * 0.3f) + Vector3.down * (0.35f * j + 0.1f * Mathf.Sin(i * 0.8f)) - Way(o) * 0.08f;
                            m.Limb(N_(k, q), N_(k + 1, q + 1), 0.018f, 0.018f, S.Rope, 3).Limb(N_(k + 1, q), N_(k, q + 1), 0.018f, 0.018f, S.Rope, 3);
                        }
                    for (int k = 0; k < 4; k++)
                        m.Blob(p + Way(d) * ((k - 1.5f) * 0.7f) - Way(o) * 0.12f, Vector3.one * 0.13f, k % 2 == 0 ? S.Orange : S.Trim, k, 0, 0.4f, 1f, null, 6, 5);
                }
            }
            // the lighthouse on its rock: bands of white and red, a gallery, the lamp (and one of the kraken's arms: .Kraken)
            var c = HarbourTrack.Lighthouse;
            for (int k = 0; k < 14; k++)
            {
                float a = k * 0.449f;
                m.Crag(U(c + V(Math.Cos(a), Math.Sin(a)) * (4.6f + 1.8f * Hs(k, 1, 9511)), -3.5), 2.3f, 2.1f, 4.4f + 2f * Hs(k, 2, 9511), k * 50f, 9512 + k, k % 3 == 0 ? S.Rock : S.Tan, 7, 0.6f, 0.05f, 0.75f);
            }
            for (int k = 0; k < 8; k++)
            {
                float r0 = 3.6f - 0.17f * k, r1 = 3.6f - 0.17f * (k + 1);
                m.Limb(U(c, 0.5 + 3.0 * k), U(c, 3.5 + 3.0 * k), r0, r1, k % 2 == 0 ? S.Trim : S.Paint, 20, 0, 0f, false, 0.45f, 0.75f);
                if (k % 2 == 1 && k < 7)
                    foreach (float a in new[] { 2.6f, 4.3f })
                    {
                        var o = V(Math.Cos(a + k), Math.Sin(a + k));
                        Pane(m, glow, U(c + o * (r0 - 0.02f), 2.0 + 3.0 * k), Way(o), 0.7f, 1.1f, S.Tar);
                    }
            }
            m.Limb(U(c, 24.0), U(c, 24.7), 2.3f, 3.3f, S.Tar, 20, 0, 0f, true, 0.4f, 0.6f);
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8f, b = a + Mathf.PI / 8f;
                Vector3 pa = U(c + V(Math.Cos(a), Math.Sin(a)) * 3.1f, 24.7), pb = U(c + V(Math.Cos(b), Math.Sin(b)) * 3.1f, 24.7);
                m.Limb(pa, pa + Vector3.up * 1f, 0.06f, 0.06f, S.Tar, 4).Limb(pa + Vector3.up, pb + Vector3.up, 0.07f, 0.07f, S.Tar, 4);
                if (k % 2 == 0)
                    m.Limb(U(c + V(Math.Cos(a), Math.Sin(a)) * 1.75f, 24.7), U(c + V(Math.Cos(a), Math.Sin(a)) * 1.75f, 28.2), 0.08f, 0.08f, S.Tar, 4);
            }
            m.Limb(U(c, 28.1), U(c, 30.6), 2.3f, 0.2f, S.Paint, 16, 0, 0f, false, 0.4f, 0.8f).Limb(U(c, 30.5), U(c, 32.5), 0.1f, 0.05f, S.Tar, 5);
            glow.Blob(U(c, 26.5), 1.05f);
            // its door and steps
            var dd = Vec2.Normalize(V(8, 99) - c);
            m.At = Frame(c, 0, dd);
            m.Box(new Vector3(0, 2.6f, 3.4f), new Vector3(1.5f, 2.7f, 0.5f), S.Canvas2, null, 0.5f).Box(new Vector3(0, 4.05f, 3.5f), new Vector3(2f, 0.3f, 0.7f), S.Rock, null, 0.7f);
            m.At = Matrix4x4.identity;
            m.Commit(Root, "harbour wall");
            glow.Commit(Root, "lighthouse lamp", LampM, false);
            // the beam, sweeping
            _beam = Node("beam");
            _beam.localPosition = U(c, 26.5);
            foreach (float s in new[] { -1f, 1f })
            {
                var keep = Root;
                var g = Node("arm", _beam);
                Root = g;
                Shaft(Vector3.zero, new Vector3(0, -1.5f * 0f, s * 46f), 0.7f, 5.5f, new Color(0.5f, 0.38f, 0.2f, 0.25f));
                Root = keep;
            }
            // boats up on blocks behind the market, nets on poles
            var b2 = new WildMesh();
            foreach (var (p, k) in new[] { (V(27, 92), 0), (V(33, 84), 1), (V(28, 72), 2), (V(38, 96), 3) })
            {
                double y = Lie(p);
                b2.At = Matrix4x4.TRS(U(p, y + 0.9), Quaternion.Euler(0, 40f + 70f * k, 0), Vector3.one);
                if (k % 2 == 0)
                    Smack(b2, 9f, k + 3);
                else
                    RowBoat(b2, Vector3.zero, Quaternion.Euler(0, 0, 160f), 5.5f, S.Canvas2, false);
                foreach (float z in new[] { -2f, 2f })
                    b2.Box(new Vector3(0, -0.45f, z), new Vector3(1.8f, 0.9f, 0.5f), S.Bark, null, 0.4f);
                b2.At = Matrix4x4.identity;
            }
            b2.Commit(Root, "boats on blocks");
        }
    }
}
