using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The funhouse: a clown's face as big as a church, painted in 1958 and not since, with last night's stubble and a cigar; the road goes in at his mouth, down a
    /// hall of mirrors and out at his ear. A mirror here is a hole in the wall with the same hall built again behind it; the karts in it are the karts, drawn
    /// again the other way round, too tall, too fat, on their heads, and half a second late. No camera, no second picture. The staff's way in is by
    /// their own door.</summary>
    public sealed partial class BeachView
    {
        const float FaceX = 89.7f, FaceZ = -15f, FaceW = 17.2f, FaceH = 28.5f, LipW = 9.75f, LipH = 10.4f;

        Transform _face = null!;
        readonly List<Transform> _pupils = new List<Transform>();
        readonly List<Transform> _lids = new List<Transform>();
        Renderer? _nose;
        Vector3 _cigar;

        /// <summary>The face, x across (his left +), y up, z out from the wall.</summary>
        static float FaceDepth(float x, float y)
        {
            float G(float cx, float cy, float rx, float ry) { float a = (x - cx) / rx, b = (y - cy) / ry; return Mathf.Exp(-(a * a + b * b)); }
            float q = Mathf.Clamp01(1f - (x / FaceW) * (x / FaceW) - Mathf.Pow(y / FaceH, 4f)), z = 4.6f * Mathf.Sqrt(q);
            foreach (float s in new[] { -1f, 1f })
                z += 2.1f * G(s * 11.2f, 11.4f, 3.6f, 3.2f) + 1.2f * G(s * 5.4f, 22.6f, 4.4f, 1.3f) - 1.5f * G(s * 5.4f, 18.6f, 3.4f, 2.6f) + 0.8f * G(s * 5.6f, 15.4f, 3.6f, 1.1f);
            return z + 1.2f * G(0, 12.6f, 5f, 2.2f);
        }

        static Vector3 MouthEdge(float a) => new Vector3(Mathf.Cos(a) * LipW, Mathf.Pow(Mathf.Sin(a), 0.62f) * LipH, 0);

        static Texture2D ClownPic() => Paint("clown", 1024, 1024, (px, py) =>
        {
            float x = (px / 1023f - 0.5f) * 2f * FaceW, y = py / 1023f * FaceH, ax = Mathf.Abs(x), n = Wn(px, py, 1024, 60, 201) - 0.5f, wob = 0.5f * (Wn(px, py, 1024, 9, 202) - 0.5f);
            var c = new Color(0.86f, 0.73f, 0.62f);
            // the painted mouth: a great pale muzzle with a red rim, stubble all round it
            float mx = x / 14.2f, my = (y - 1.5f) / 11.9f, muz = mx * mx + my * my;
            float stub = Step(1.5f, 0.95f, muz * 0.8f);
            if (Hs(px / 5, py / 5, 203) < 0.3f * stub) c = Color.Lerp(c, new Color(0.4f, 0.38f, 0.45f), 0.65f);
            c = Color.Lerp(c, new Color(0.72f, 0.7f, 0.72f), 0.25f * stub);
            if (muz + wob * 0.12f < 1f) c = new Color(0.9f, 0.82f, 0.74f);
            if (Mathf.Abs(muz + wob * 0.1f - 1f) < 0.055f) c = new Color(0.72f, 0.13f, 0.12f);
            // cheeks like two suns
            float chx = ax - 11.2f, chy = y - 11.4f, ch = Mathf.Sqrt(chx * chx + chy * chy) + wob * 0.4f;
            if (ch < 2.9f) c = new Color(0.88f, 0.3f, 0.26f);
            else if (ch < 4.3f && Mathf.Repeat(Mathf.Atan2(chy, chx) * 12f / (Mathf.PI * 2f), 1f) < 0.45f) c = new Color(0.9f, 0.42f, 0.3f);
            // blue diamonds over his eyes, bags under them, one teardrop
            float ex = ax - 5.4f, ey = y - 18.8f;
            if (Mathf.Abs(ex) / 2.3f + Mathf.Abs(ey - 0.4f) / 6.4f < 1f + wob * 0.1f) c = new Color(0.13f, 0.36f, 0.56f);
            if (Mathf.Abs(ey + 2.9f + ex * ex * 0.09f) < 0.24f && Mathf.Abs(ex) < 2.9f || Mathf.Abs(ey + 3.6f + ex * ex * 0.11f) < 0.17f && Mathf.Abs(ex) < 2.3f) c = Color.Lerp(c, new Color(0.42f, 0.25f, 0.36f), 0.8f);
            float tx = x - 5.4f, ty = y - 12.9f;
            if (tx * tx + ty * ty * 0.6f < 0.5f || ty > 0f && ty < 1.6f && Mathf.Abs(tx) < 0.62f * (1f - ty / 1.6f)) c = new Color(0.25f, 0.6f, 0.8f);
            // brows, two different ones
            float bx = x < 0 ? x + 5.4f : x - 5.4f, by = y - (x < 0 ? 24.6f - 0.05f * bx * bx : 23.6f + 0.35f * bx - 0.04f * bx * bx);
            if (Mathf.Abs(bx) < 3.1f && Mathf.Abs(by) < 0.62f * (1f - Mathf.Abs(bx) / 3.6f) + 0.1f) c = new Color(0.16f, 0.1f, 0.12f);
            // sixty summers: the paint has crazed, and let go in places
            c *= 0.97f + 0.1f * n + 0.08f * (Wn(px, py, 1024, 14, 204) - 0.5f);
            float craze = Mathf.Abs(Wn(px, py, 1024, 40, 205) - 0.5f);
            if (craze < 0.016f && Wn(px, py, 1024, 7, 206) > 0.46f) c *= 0.7f;
            float off = Wn(px, py, 1024, 17, 207) * 0.6f + Wn(px, py, 1024, 67, 208) * 0.4f;
            if (off > 0.72f) c = new Color(0.55f, 0.47f, 0.42f) * (0.85f + 0.3f * Hs(px / 40, py / 4, 209));
            else if (off > 0.705f) c *= 0.8f;
            return Color.Lerp(c, new Color(0.6f, 0.42f, 0.3f), 0.35f * Step(0.72f, 0.95f, Wn(px, py, 1024, 70, 210, 3)));   // (rust, from the nails)
        }, true);

        void Funhouse()
        {
            Later(FunWalls);
            Later(Clown);
            Later(Ear);
            Later(Mirrors);
            Later(StaffWay);
            Later(() => _fab.Commit(Root, "funhouse"));
        }

        // ------------------------------------------------------------------ the building

        void FunWalls()
        {
            var room = T.Rooms[0];
            float high = (float)room.High;
            Color[] cs = { Coral, Cream, Teal, Cream, Butter, Cream };
            int n = 0;
            void Wall(Vec2 a, Vec2 b, double y0, double y1)
            {
                float len = Vec2.Distance(a, b);
                var o = Vec2.Normalize((a + b) * 0.5f - room.Floor.GetCenter());
                o = Math.Abs(b.X - a.X) > Math.Abs(b.Y - a.Y) ? V(0, Math.Sign(o.Y)) : V(Math.Sign(o.X), 0);
                int k = Math.Max(1, (int)Math.Round(len / 2.6));
                for (int i = 0; i < k; i++)
                {
                    Vec2 p = Vec2.Lerp(a, b, (float)i / k), q = Vec2.Lerp(a, b, (i + 1f) / k), m = (p + q) * 0.5f;
                    // (planks of different heights along the top)
                    double top = y1 + (y1 > high - 0.1 ? 1.2 * Math.Sin(n * 1.7) + 1.0 : 0.0);
                    var col = cs[n++ % cs.Length];
                    double foot = y0 < 0.1 ? 2.6 + 0.9 * Hs(n, 1, 215) : y0;
                    _fab.Box(Painted(col), U(m, (foot + top) * 0.5), new Vector3(1.02f, (float)(top - foot), Vec2.Distance(p, q)), Along(b - a));
                    if (foot > y0 + 0.1)
                        _fab.Box(Worn(col), U(m, (y0 + foot) * 0.5), new Vector3(1.02f, (float)(foot - y0), Vec2.Distance(p, q)), Along(b - a));
                }
                if (y1 > high - 0.1)
                    for (double s = 0.5; s < len; s += 1.1)
                        Bulb(U(Vec2.Lerp(a, b, (float)(s / len)) + o * 0.7f, high - 0.6), 0.17f, Party[(int)(s / 1.1) % Party.Length], (int)(s / 1.1) % 3);
            }
            foreach (var (a, b, _) in T.Walls())
                Wall(a, b, 0, high);
            foreach (var g in T.Openings)
                Wall(g.A, g.B, g.Shortcut >= 0 ? PassDoor : g.Id == "mouth" ? LipH - 0.3 : DoorHigh + 0.9, high);
            // on the roof: three crooked cones of canvas, flags on them
            var m = new PaintMesh();
            m.At(Matrix4x4.identity);
            foreach (var (x, z, r, h, tilt, c) in new[] { (78.0, -55.0, 11f, 15f, 0.12f, Coral), (104.0, -44.0, 13f, 19f, -0.1f, Teal), (80.0, -31.0, 8f, 10f, -0.16f, Butter) })
            {
                Vector3 foot = P(x, high + 0.6, z), tip = foot + new Vector3(tilt * h, h, 0.06f * h);
                const int N = 20;
                for (int k = 0; k < N; k++)
                {
                    Vector3 D(int i, float f) { float a = i * Mathf.PI * 2f / N; return Vector3.Lerp(foot + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r, tip, f) + Vector3.down * (0.14f * h * Mathf.Sin(f * Mathf.PI)); }
                    var q = k % 2 == 0 ? c : WhiteP;
                    for (int j = 0; j < 3; j++)
                    {
                        Vector3 a = D(k, j / 3f), b = D(k + 1, j / 3f), e = D(k + 1, (j + 1) / 3f), f = D(k, (j + 1) / 3f), nn = Vector3.Cross(b - a, f - a).normalized;
                        if (nn.y < 0f) nn = -nn;
                        m.Quad(a, b, e, f, nn, q);
                    }
                    Bulb(D(k, 0f), 0.2f, Warm, k % 3);
                }
                m.Bar(tip, tip + Vector3.up * 3f, 0.09f, Navy);
                m.Sheet(tip + Vector3.up * 3f, tip + Vector3.up * 1.8f, tip + new Vector3(2.4f, 2.1f, 0.5f), tip + new Vector3(2.4f, 2.7f, 0.5f), c);
            }
            m.Commit(Root, "roof cones");
            _fab.Box(_slate, P(room.Floor.GetCenter().X, high + 0.4, room.Floor.GetCenter().Y), new Vector3(room.Floor.Size.X, 0.5f, room.Floor.Size.Y));
            // pictures in lights on the side the coaster comes down by, and the slide out of the first floor
            Drawing("lips", P(62.3, 15.5, -53), Way(V(-1, 0)), 9f, 0.38f, 0.16f);
            Drawing("legs", P(62.3, 13.6, -40), Way(V(-1, 0)), 12f, 0.4f, 0.17f);
            Drawing("dice", P(62.3, 14.0, -26.5), Way(V(-1, 0)), 8.5f, 0.38f, 0.16f);
            Drawing("fishtop", P(121.7, 13.5, -36), Way(V(1, 0)), 10f, 0.4f, 0.17f);
            Drawing("sunshades", P(121.7, 13.5, -58), Way(V(1, 0)), 8f, 0.4f, 0.17f);
            var slide = Painted(Butter);
            for (int k = 0; k < 40; k++)
            {
                Vector3 S(int i) { float a = i * 0.33f; return P(60.0, 17.5 - i * 0.42, -63) + new Vector3(Mathf.Cos(a) * -2.4f, 0, Mathf.Sin(a) * 2.6f); }
                Vector3 a0 = S(k), b0 = S(k + 1), d = (b0 - a0).normalized, side = Vector3.Cross(Vector3.up, d);
                _fab.Beam(slide, a0, b0, 1.5f, 0.12f);
                foreach (float s in new[] { -0.75f, 0.75f })
                    _fab.Beam(Painted(Coral), a0 + side * s + Vector3.up * 0.25f, b0 + side * s + Vector3.up * 0.25f, 0.1f, 0.5f);
            }
            _fab.Tube(_steel, P(60, 0, -63), P(60, 18, -63), 0.22f);
        }

        // ------------------------------------------------------------------ the clown

        void Clown()
        {
            _face = Node("clown");
            _face.localPosition = P(FaceX, 0, FaceZ + 0.55);
            _face.localRotation = Quaternion.LookRotation(Way(V(0, 1)), Vector3.up);
            var skin = Skin("clown", ClownPic(), 0.16f);
            const int Nu = 72, Nv = 22;
            // the face: from his lips out to his outline, both feet of it on the ground
            Vector3 At(int i, int j)
            {
                float a = Mathf.PI * i / Nu, t = (float)j / Nv;
                Vector3 e = MouthEdge(a), o = new Vector3(Mathf.Cos(a) * FaceW * Mathf.Lerp(0.86f, 1f, Mathf.Sin(a)), Mathf.Pow(Mathf.Sin(a), 0.8f) * FaceH, 0);
                if (i == 0 || i == Nu) { e.y = 0; o.y = 0; }
                var p = Vector3.Lerp(e, o, t);
                p.z = FaceDepth(p.x, p.y) * Soft(1.0, 0.86, t) + 0.05f;
                return p;
            }
            // (in pieces, for the lamps)
            for (int part = 0; part < 4; part++)
            {
                int i0 = part * Nu / 4, i1 = (part + 1) * Nu / 4;
                var m = new RockMesh();
                for (int j = 0; j <= Nv; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        Vector3 p = At(i, j), du = At(Math.Min(Nu, i + 1), j) - At(Math.Max(0, i - 1), j), dv = At(i, Math.Min(Nv, j + 1)) - At(i, Math.Max(0, j - 1)), n = Vector3.Cross(du, dv).normalized;
                        if (n.z < 0f) n = -n;
                        m.Vertex(p, n, new Vector2(p.x / (2f * FaceW) + 0.5f, p.y / FaceH), 1f);
                    }
                int w = i1 - i0 + 1;
                for (int j = 0; j < Nv; j++)
                    for (int i = 0; i < w - 1; i++)
                    {
                        int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
                        m.Index(a, d, b); m.Index(a, c, d);
                    }
                m.Commit(_face, "face", skin);
            }
            var x = new PaintMesh();
            x.At(Matrix4x4.identity);
            // lips: a fat red roll round the way in, cracked where he smiles; teeth, a gold one, a gap
            Color red = C3(0.78, 0.1, 0.12), wet = C3(0.9, 0.2, 0.2);
            const int L0 = 40;
            Vector3 Lip(int k) { var e = MouthEdge(Mathf.PI * k / L0); if (k == 0 || k == L0) e.y = -0.4f; e.z = FaceDepth(e.x, e.y) + 0.25f; return e * 1f; }
            x.Skin(12, L0 + 1, (i, j) =>
            {
                Vector3 c = Lip(j), t = (Lip(Math.Min(L0, j + 1)) - Lip(Math.Max(0, j - 1))).normalized, o = Vector3.Cross(t, Vector3.forward).normalized;
                float a = i * Mathf.PI * 2f / 12, r = 1.0f + 0.25f * Mathf.Sin(Mathf.PI * j / L0);
                return c + o * (Mathf.Cos(a) * r * 0.9f) + Vector3.forward * (Mathf.Sin(a) * r);
            }, (i, j) => i >= 1 && i <= 3 && j % 7 != 3 ? wet : red, Lip);
            for (int k = 0; k < 11; k++)
            {
                if (k == 7)
                    continue;
                float a = Mathf.PI * (0.2f + 0.06f * k);
                var e = MouthEdge(a);
                float tall = 1.5f + 0.3f * Hs(k, 1, 211);
                x.Box(new Vector3(e.x * 0.93f, Mathf.Max(DoorTeeth + tall * 0.5f, e.y - 0.75f), FaceDepth(e.x, e.y) - 0.35f), new Vector3(1.22f, tall, 0.55f), k == 3 ? C3(1.0, 0.76, 0.2) : C3(0.93, 0.87, 0.7) * (0.85f + 0.15f * Hs(k, 2, 211)), true);
            }
            // tongue-red inside his cheeks, back to the wall
            for (int k = 0; k < L0; k++)
            {
                Vector3 a = Lip(k), b = Lip(k + 1), a1 = new Vector3(a.x * 1.02f, a.y, -1.2f), b1 = new Vector3(b.x * 1.02f, b.y, -1.2f);
                x.Quad(a, b, b1, a1, -((a + b) * 0.5f - new Vector3(0, 3, 0)).normalized, C3(0.46, 0.07, 0.1));
            }
            // eyes: tired ones
            foreach (float s in new[] { -1f, 1f })
            {
                var c = new Vector3(s * 5.4f, 18.6f, FaceDepth(s * 5.4f, 18.6f) - 0.55f);
                x.Ball(c, new Vector3(2.6f, 2.35f, 1.6f), C3(0.97, 0.93, 0.84), 20, 12, (i, j) => (i * 7 + j * 3) % 11 == 0 ? C3(0.92, 0.62, 0.55) : C3(0.97, 0.93, 0.84));
                var pupil = Node("pupil", _face);
                pupil.localPosition = c;
                var pm = new PaintMesh();
                pm.At(Matrix4x4.identity);
                pm.Ball(new Vector3(0, 0, 1.2f), new Vector3(1.05f, 1.05f, 0.5f), C3(0.22, 0.5, 0.42), 16, 8);
                pm.Ball(new Vector3(0, 0, 1.45f), new Vector3(0.56f, 0.56f, 0.32f), C3(0.03, 0.02, 0.03), 14, 8);
                pm.Ball(new Vector3(0.36f, 0.4f, 1.72f), new Vector3(0.16f, 0.16f, 0.08f), Color.white, 8, 5);
                pm.Commit(pupil, "pupil", false);
                _pupils.Add(pupil);
                // the lid, half down (his left further)
                var lid = Node("lid", _face);
                lid.localPosition = c;
                var lm = new PaintMesh();
                lm.At(Matrix4x4.identity);
                lm.Skin(18, 9, (i, j) =>
                {
                    float a = Mathf.PI * (i / 17f), b = Mathf.PI * 0.5f * j / 8f;   // (a quarter ball: from its edge in front up over the top)
                    return new Vector3(Mathf.Cos(a) * 2.78f * Mathf.Cos(b * 0.02f), Mathf.Sin(b) * 2.55f * Mathf.Sin(a), Mathf.Cos(b) * 1.9f * Mathf.Sin(a));
                }, (i, j) => j < 1 ? C3(0.2, 0.1, 0.16) : C3(0.6, 0.42, 0.62), j => Vector3.zero, false);
                lm.Commit(lid, "lid");
                _lids.Add(lid);
            }
            // hair: what's left of it
            for (int k = 0; k < 26; k++)
            {
                float s = k % 2 == 0 ? -1f : 1f, u = Hs(k, 3, 211), v = Hs(k, 4, 211), r = 1.7f + 1.3f * Hs(k, 5, 211);
                x.Ball(new Vector3(s * (15.2f + 3.4f * u), 15.5f + 8.5f * v, 0.4f + 1.4f * Hs(k, 6, 211)), new Vector3(r, r, r * 0.9f), Color.Lerp(C3(0.86, 0.3, 0.08), C3(1.0, 0.56, 0.16), Hs(k, 7, 211)), 9, 6);
            }
            // a hat two sizes too small, a dead daisy in it
            x.At(Matrix4x4.TRS(new Vector3(-4.4f, 25.2f, 1.6f), Quaternion.Euler(-9f, 0, 15f), Vector3.one * 1.12f));
            x.Bar(new Vector3(0, 0.2f, 0), new Vector3(0, 0.65f, 0), 5.2f, 5.2f, Navy, 22, true);
            x.Disc(new Vector3(0, 0.2f, 0), Vector3.down, 5.2f, Navy * 0.7f, 22);
            x.Bar(new Vector3(0, 0.6f, 0), new Vector3(0, 4.9f, 0), 3.3f, 3.0f, Navy, 22);
            x.Ball(new Vector3(0, 4.9f, 0), new Vector3(3.0f, 0.95f, 3.0f), Navy, 22, 8);
            x.Bar(new Vector3(0, 0.9f, 0), new Vector3(0, 1.9f, 0), 3.42f, 3.36f, Coral, 22);
            x.Bar(new Vector3(2.4f, 1.2f, 2.6f), new Vector3(3.2f, 4.6f, 3.4f), 0.13f, C3(0.3, 0.42, 0.2));
            for (int k = 0; k < 9; k++)
            {
                float a = k * 0.698f;
                x.Ball(new Vector3(3.4f + Mathf.Cos(a) * 0.95f, 4.5f + Mathf.Sin(a) * 0.95f, 3.9f), new Vector3(0.5f, 0.5f, 0.2f), WhiteP, 8, 5);
            }
            x.Ball(new Vector3(3.4f, 4.5f, 4.05f), new Vector3(0.6f, 0.6f, 0.3f), C3(0.95, 0.66, 0.16), 10, 6);
            x.At(Matrix4x4.identity);
            // the cigar: the boiler's chimney, really
            Vector3 c0 = new Vector3(-9.8f, 6.2f, FaceDepth(-9.8f, 6.2f) + 0.4f), c1 = c0 + new Vector3(-5.4f, 3.0f, 6.0f);
            x.Bar(c0, c1, 0.8f, 0.95f, C3(0.4, 0.24, 0.13), 14, true);
            x.Bar(Vector3.Lerp(c0, c1, 0.3f), Vector3.Lerp(c0, c1, 0.42f), 0.9f, 0.92f, C3(0.95, 0.68, 0.22), 14);
            x.Bar(c1, c1 + (c1 - c0).normalized * 0.55f, 0.93f, 0.8f, C3(0.72, 0.7, 0.68), 14, true);
            x.Commit(_face, "clown");
            var ash = new PaintMesh();
            ash.At(Matrix4x4.identity);
            ash.Bar(c1 - (c1 - c0).normalized * 0.12f, c1 + (c1 - c0).normalized * 0.16f, 0.985f, 0.97f, C3(1.0, 0.35, 0.08), 14);
            ash.Commit(_face, "ember", false, _bulbM[3]);
            _cigar = _face.localPosition + _face.localRotation * (c1 + (c1 - c0).normalized * 0.7f);
            // the nose lights up
            var nm = new PaintMesh();
            nm.At(Matrix4x4.identity);
            nm.Ball(new Vector3(0, 14.2f, FaceDepth(0, 14.2f) + 1.2f), new Vector3(2.35f, 2.2f, 2.1f), C3(0.95, 0.12, 0.08), 22, 14);
            _nose = nm.Commit(_face, "nose", true, Mats.Glowing(new Color(0.5f, 0.008f, 0.014f), new Color(0.5f, 0f, 0.004f), "beach_nose"))!.GetComponent<Renderer>();
            _nose.sharedMaterial.SetFloat("_Smoothness", 0.55f);
            // bulbs round his outline, round his mouth
            Vector3 World(Vector3 p) => _face.localPosition + _face.localRotation * p;
            for (int k = 1; k < 88; k++)
            {
                float a = Mathf.PI * k / 88f;
                var o = new Vector3(Mathf.Cos(a) * (FaceW + 0.3f) * Mathf.Lerp(0.86f, 1f, Mathf.Sin(a)), Mathf.Pow(Mathf.Sin(a), 0.8f) * (FaceH + 0.3f), 0.6f);
                Bulb(World(o), 0.25f, k % 2 == 0 ? Warm : RedB, k % 3, 0.2f);
            }
            for (int k = 2; k < 39; k++)
            {
                Vector3 e = Lip(k), o = (e - new Vector3(0, 2, e.z)).normalized;
                Bulb(World(e + o * 1.35f + Vector3.forward * 0.5f), 0.2f, Warm, k % 3, 0.12f);
            }
            Lit(World(new Vector3(0, 6.0f, 7.5f)), new Color(1f, 0.6f, 0.34f), 20, 34);
        }

        const float DoorTeeth = (float)DoorHigh + 0.1f;

        void ClownFrame(float now, double t)
        {
            var cam = Camera.main;
            if (cam == null || _face == null)
                return;
            // he watches you come in; every so often a slow wink
            for (int k = 0; k < 2; k++)
            {
                var to = _face.InverseTransformPoint(cam.transform.position) - _pupils[k].localPosition;
                to.z = Mathf.Max(to.z, 4f);
                var e = Quaternion.LookRotation(to).eulerAngles;
                float yaw = Mathf.Clamp(Mathf.DeltaAngle(0, e.y), -32f, 32f), pitch = Mathf.Clamp(Mathf.DeltaAngle(0, e.x), -10f, 26f);
                _pupils[k].localRotation = Quaternion.Euler(pitch, yaw, 0);
                float w = Mathf.Repeat(now + k * 0.03f, 6.5f), wink = k == 0 && w < 1.1f ? Mathf.Sin(w / 1.1f * Mathf.PI) : w > 3.5f && w < (Calm.On ? 4.6f : 3.75f) ? Mathf.Sin((w - 3.5f) / (Calm.On ? 1.1f : 0.25f) * Mathf.PI) : 0f;
                _lids[k].localRotation = Quaternion.Euler(Mathf.Lerp(k == 0 ? 12f : 27f, 74f, wink), 0, 0);
            }
            float beat = (Calm.On ? 0.6f : 0.55f) + (Calm.On ? 0.15f : 0.45f) * Mathf.Sin(now * (Calm.On ? 0.9f : 2.1f));
            _nose!.sharedMaterial.SetColor(EmitId, new Color(1f, 0f, 0.01f) * (0.12f + 0.5f * beat));
        }

        /// <summary>The way out: his ear, a gold ring in it.</summary>
        void Ear()
        {
            var c = (T.Openings.Find(o => o.Id == "ear")!.A + T.Openings.Find(o => o.Id == "ear")!.B) * 0.5f + V(0.5, 0);
            var n = Node("ear");
            n.localPosition = U(c, 0) + Way(V(0, -1)) * 0.6f;
            n.localRotation = Quaternion.LookRotation(Way(V(0, -1)), Vector3.up);
            var m = new PaintMesh();
            m.At(Matrix4x4.identity);
            Color skin = C3(0.93, 0.76, 0.62), deep = C3(0.78, 0.46, 0.4);
            foreach (var (r0, wide, z, col) in new[] { (1f, 2.3f, 2.4f, skin), (0.62f, 1.1f, 1.3f, deep) })
            {
                const int N = 34;
                Vector3 Mid(int j)
                {
                    float a = Mathf.Lerp(-0.08f, 1.0f, (float)j / N) * Mathf.PI, k = Mathf.Lerp(1f, 0.86f, r0 < 1f ? 1f : 0f);
                    return new Vector3(Mathf.Cos(a) * (12.8f * k + (j < 6 ? 0.8f : 0f)), Mathf.Max(-0.5f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.75f) * 19f * k), z * 0.5f);
                }
                m.Skin(10, N + 1, (i, j) =>
                {
                    Vector3 p = Mid(j), t = (Mid(Math.Min(N, j + 1)) - Mid(Math.Max(0, j - 1))).normalized, o = Vector3.Cross(t, Vector3.forward).normalized;
                    float a = i * Mathf.PI * 2f / 10, w = wide * (0.75f + 0.5f * Mathf.Sin(Mathf.PI * j / N));
                    return p + o * (Mathf.Cos(a) * w) + Vector3.forward * (Mathf.Sin(a) * z);
                }, (i, j) => col, Mid);
            }
            for (int k = 0; k < 20; k++)
            {   // the ring
                float a = k * Mathf.PI / 10f, b = (k + 1) * Mathf.PI / 10f;
                Vector3 R(float q) => new Vector3(13.6f + Mathf.Cos(q) * 2.1f, 4.4f + Mathf.Sin(q) * 2.1f, 2.6f);
                m.Bar(R(a), R(b), 0.3f, C3(1.0, 0.74, 0.22), 8);
            }
            m.Commit(n, "ear");
        }

        // ------------------------------------------------------------------ the hall of mirrors

        /// <summary>How deep the hall behind the glass goes.</summary>
        const double Beyond = 13.0;

        /// <summary>A mirror you see through (there's room behind it), or old blind glass (the staff's passage is behind it, or a clown stands in front).</summary>
        bool SeeThrough(double s, float side) => ShortcutDist(LineAt(s, side * (LaneLat + 3.0))) > PassW + 4.6 && Vec2.Distance(LineAt(s, side * LaneLat), GloveWall) > 3.6 && InFun(LineAt(s, side * (LaneLat + Beyond + 0.6)), -0.5);

        /// <summary>Where the glove's clown stands against the mirrors.</summary>
        Vec2 GloveWall { get { var h = Haz("boxing_glove"); return h.A + h.Dir * (float)(T.RoadDist(h.A).D - LaneLat); } }

        void Mirrors()
        {
            var gold = Painted(new Color(0.95f, 0.68f, 0.26f));
            var tarn = Plain("tarnish", new Color(0.42f, 0.45f, 0.5f), 0.92f, 0.7f);
            var glass = new RockMesh();
            const float Low_ = 0.25f, Top = 5.3f, Lid = 11.6f;
            int n = 0;
            foreach (var (a0, b0, side, s) in _lane)
            {
                n++;
                Vector3 a = U(a0, 0), b = U(b0, 0), d = (b - a).normalized, o = Vector3.Cross(Vector3.up, d) * side;   // (o: into the wall)
                if (Vector3.Dot(o, U(LineAt(s, side * 12), 0) - (a + b) * 0.5f) < 0f) o = -o;
                bool seen = SeeThrough(s, side), clown = Vec2.Distance((a0 + b0) * 0.5f, GloveWall) < 2.4f;
                float len = Vector3.Distance(a, b);
                // the frame: turned posts, a scalloped head with bulbs
                _fab.Tube(gold, a, a + Vector3.up * Top, 0.17f, 8);
                foreach (float y in new[] { 0.5f, 2.6f, 4.7f })
                    _fab.Lathe(gold, a + Vector3.up * y, new[] { (0.17f, 0f), (0.28f, 0.12f), (0.28f, 0.2f), (0.17f, 0.32f) }, 8);
                _fab.Beam(gold, a + Vector3.up * Low_ * 0.5f, b + Vector3.up * Low_ * 0.5f, 0.3f, Low_);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 H(float u) => Vector3.Lerp(a, b, u) + Vector3.up * (Top - 0.55f + 0.5f * Mathf.Sin(u * Mathf.PI));
                    _fab.Beam(gold, H(k / 6f), H((k + 1) / 6f), 0.24f, 0.2f);
                    Bulb(H((k + 0.5f) / 6f) - o * 0.2f, 0.085f, Warm, (n + k) % 3, 0.1f);
                }
                for (int k = 0; k < 5; k++)
                    Bulb(a + Vector3.up * (0.9f + 0.9f * k) - o * 0.24f, 0.085f, k % 2 == 0 ? RedB : Warm, k % 3, 0.1f);
                // over it: striped boards up to the canvas
                for (int k = 0; k < 2; k++)
                    _fab.Box(Painted((n * 2 + k) % 4 == 0 ? Teal : (n * 2 + k) % 4 == 2 ? Coral : Cream), Vector3.Lerp(a, b, (k + 0.5f) / 2f) + Vector3.up * (Top - 0.6f + Lid) * 0.5f + o * 0.2f, new Vector3(0.2f, Lid - Top + 0.6f, len / 2f), Quaternion.LookRotation(d));
                if (clown)
                    continue;
                if (seen)
                    glass.Quad(a + Vector3.up * Low_, b + Vector3.up * Low_, b + Vector3.up * Top, a + Vector3.up * Top, -o, 5f);
                else
                    _fab.Box(tarn, (a + b) * 0.5f + Vector3.up * (Low_ + Top) * 0.5f + o * 0.06f, new Vector3(0.06f, Top - Low_, len), Quaternion.LookRotation(d));
            }
            var shine = Mats.Unlit(new Color(0.7f, 0.86f, 1f, 0.62f), "beach_mirror", true, true);
            shine.SetTexture("_BaseMap", GlassPic());
            glass.Commit(Root, "mirror glass", shine, false);
            // the same hall again behind the glass
            foreach (float side in new[] { -1f, 1f })
                for (double s = DoorIn + 0.5; s < DoorOut - 0.5; s += 3.0)
                {
                    if (!SeeThrough(s + 1.5, side))
                        continue;
                    double e = Math.Min(DoorOut - 0.4, s + 3.0);
                    Ribbon("floor beyond", _crooked, s, e, side > 0 ? LaneLat : -LaneLat - Beyond, side > 0 ? LaneLat + Beyond : -LaneLat, 0.05, 9.6f, 9.6f, null, 3.0, _ => 0.0, 1);
                    _fab.Tube(gold, U(LineAt(s, side * (LaneLat + 0.7)), 0), U(LineAt(s, side * (LaneLat + 0.7)), Top), 0.1f, 6);
                    Vec2 a = LineAt(s, side * (LaneLat + Beyond)), b = LineAt(e, side * (LaneLat + Beyond));
                    for (int k = 0; k < 2; k++)
                        // LARGE: red and cream canvas, close beside and overhead
                        _fab.Box(Painted((int)(s / 1.5 + k) % 2 == 0 ? Coral : (Calm.On ? Color.Lerp(Coral, Cream, 0.15f) : Cream)), U(Vec2.Lerp(a, b, (k + 0.5f) / 2f), 4), new Vector3(0.2f, 8.6f, Vec2.Distance(a, b) / 2f + 0.02f), Along(b - a));
                    for (int k = 0; k < 4; k++)
                        Bulb(U(Vec2.Lerp(a, b, (k + 0.5f) / 4f), 4.4) - Way(Vec2.Normalize(LineAt(s, side * 20) - LineAt(s, side * 10))) * 0.3f, 0.12f, Warm, 3, 0.1f);
                }
            var under = new RockMesh();
            for (double z = Fun.Position.Y + 1; z < Fun.End.Y - 1; z += 11)
                for (double x = Fun.Position.X + 1; x < Fun.End.X - 1; x += 11.2)
                    under.Quad(P(x, 0.01, z), P(x + 11.2, 0.01, z), P(x + 11.2, 0.01, z + 11), P(x, 0.01, z + 11), Vector3.up, 6f);
            under.Commit(Root, "under the funhouse", _black, false);
            // the canvas overhead, swagged in stripes, and the lamps under it
            var m = new PaintMesh();
            m.At(Matrix4x4.identity);
            int q = 0;
            for (double s = DoorIn; s < DoorOut - 0.1; s += 2.0, q++)
            {
                double e = Math.Min(DoorOut, s + 2.0);
                const int N = 8;
                for (int k = 0; k < N; k++)
                {
                    double l0 = GdMath.Lerp(-10.2, 10.2, (double)k / N), l1 = GdMath.Lerp(-10.2, 10.2, (k + 1.0) / N);
                    float Y(double l) => Lid - 0.2f + 1.6f * (1f - (float)(l * l / 104.0));
                    Vector3 a = U(LineAt(s, l0), Y(l0)), b = U(LineAt(s, l1), Y(l1)), c = U(LineAt(e, l1), Y(l1)), d = U(LineAt(e, l0), Y(l0));
                    m.Quad(a, b, c, d, Vector3.down, q % 2 == 0 ? Coral : (Calm.On ? Color.Lerp(Coral, Cream, 0.15f) : Cream));   // (stripes only just to be seen: they go by overhead)
                }
            }
            m.Commit(Root, "canvas", false);
            int lamps = 0;
            for (double s = DoorIn + 5; s < DoorOut - 2; s += 9.5, lamps++)
            {
                var at = U(LineAt(s, 0), 9.6);
                _fab.Beam(_wire, at + Vector3.up * 3f, at + Vector3.up * 0.4f, 0.05f);
                _fab.Lathe(_brass, at, new[] { (0.95f, 0f), (0.7f, 0.35f), (0.15f, 0.6f), (0f, 0.8f) }, 12);
                Bulb(at - Vector3.up * 0.1f, 0.42f, Warm, 3, 0f);
                Lit(at - Vector3.up * 1.4f, lamps % 2 == 0 ? new Color(1f, 0.72f, 0.42f) : new Color(1f, 0.5f, 0.42f), 24, 62);
            }
            foreach (double s in new[] { DoorIn + 14, DoorIn + 36 })
                Lit(U(LineAt(s, LaneLat + 7), 5), new Color(1f, 0.66f, 0.4f), 20, 40);
        }

        static Texture2D GlassPic() => Paint("glass", 256, 256, (x, y) =>
        {
            float u = x / 256f, v = y / 256f, a = 0.17f + 0.4f * Step(0.06f, 0f, Mathf.Abs(Mathf.Repeat(u + v * 0.7f, 1f) - 0.4f)) + 0.2f * Step(0.02f, 0f, Mathf.Abs(Mathf.Repeat(u + v * 0.7f, 1f) - 0.52f));
            a += 0.25f * Step(0.7f, 0.95f, Wn(x, y, 256, 9, 221)) + 0.03f * Hs(x, y, 222);
            return new Color(a, a, a, a);
        });

        // ------------------------------------------------------------------ who's in them

        sealed class Twin
        {
            public VehicleBody V = null!;
            public Renderer[] R = Array.Empty<Renderer>();
            public Mesh?[] Baked = Array.Empty<Mesh?>();
            public float Age = 99f;
            public readonly Queue<(float T, Vector3 P, Quaternion Q)> Trail = new Queue<(float, Vector3, Quaternion)>();
        }

        readonly Dictionary<VehicleBody, Twin> _twins = new Dictionary<VehicleBody, Twin>();
        readonly List<Twin> _near = new List<Twin>();
        MaterialPropertyBlock? _twinB;
        /// <summary>(tests, notes) karts drawn in the mirrors last frame.</summary>
        public int MirrorKarts { get; private set; }
        const int MirrorMost = 6, MirrorRiders = 2;
        const float Late = 0.45f;

        int _twinsWarm;
        readonly List<Mesh> _warmMeshes = new List<Mesh>();

        /// <summary>On the grid every kart and driver is drawn once the way the glass does it (turned over, no shadows), a few millimetres big in front of the lens:
        /// the driver's own preparing for that took 65 ms in the funhouse, the first time on a PC.</summary>
        void WarmTwins(Camera cam)
        {
            bool last = ++_twinsWarm == 6, first = _twinsWarm == 1;
            int n = 0;
            // (turned over, and turned over twice: one of the glasses stands you on your head)
            var at = Matrix4x4.TRS(cam.transform.position + cam.transform.forward * 1.5f, Quaternion.identity, new Vector3(0.002f, 0.002f, _twinsWarm % 2 == 0 ? 0.002f : -0.002f));
            _twinB ??= new MaterialPropertyBlock();
            foreach (var x in M.Game.Vehicles())
            {
                if (!(x is VehicleBody v))
                    continue;
                var l = new List<Renderer>(v.GetComponentsInChildren<Renderer>());
                foreach (var d in v.Riders)
                    if (d is Component c)
                        l.AddRange(c.GetComponentsInChildren<Renderer>());
                var small = at * Matrix4x4.Translate(-v.transform.position);
                foreach (var r in l)
                {
                    if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled || r.sharedMaterial == null || r.sharedMaterial.shader.name.Contains("TextMeshPro"))
                        continue;
                    Mesh? mesh = null;
                    if (r is SkinnedMeshRenderer sk)
                    {
                        if (first)
                        {
                            var b = new Mesh { name = "twin, warming up" };
                            sk.BakeMesh(b, true);
                            _warmMeshes.Add(b);
                        }
                        mesh = n < _warmMeshes.Count ? _warmMeshes[n++] : null;
                    }
                    else if (r.TryGetComponent<MeshFilter>(out var mf))
                        mesh = mf.sharedMesh;
                    if (mesh != null)
                        DrawTwin(r, mesh, small * r.localToWorldMatrix, new Bounds(cam.transform.position, Vector3.one * 4f));
                }
            }
            if (!last)
                return;
            foreach (var b in _warmMeshes)
                UnityEngine.Object.Destroy(b);
            _warmMeshes.Clear();
        }

        void DrawTwin(Renderer r, Mesh mesh, Matrix4x4 at, Bounds bounds)
        {
            r.GetPropertyBlock(_twinB);
            var mats = r.sharedMaterials;
            for (int j = 0; j < mats.Length && j < mesh.subMeshCount; j++)
            {
                if (mats[j] == null)
                    continue;
                var rp = new RenderParams(mats[j]) { matProps = _twinB, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = Root.gameObject.layer, worldBounds = bounds };
                Graphics.RenderMesh(rp, mesh, j, at);
            }
        }

        /// <summary>The karts in the mirrors: at most six of them, only while you're in there. Each is drawn again from its own pieces, turned over in the plane of the glass
        /// it's nearest, pulled about the way that glass does it, where it was half a second ago.</summary>
        void MirrorFrame(float now)
        {
            MirrorKarts = 0;
            var cam = Camera.main;
            if (cam == null)
                return;
            if (_twinsWarm < 6 && M.Race is { State: "grid" })
                WarmTwins(cam);
            var eye = Root.InverseTransformPoint(cam.transform.position);
            if (!InFun(V(eye.x, -eye.z), 9.0))
            {
                if (_twins.Count > 0)
                {
                    foreach (var w in _twins.Values)
                        foreach (var b in w.Baked)
                            if (b != null) UnityEngine.Object.Destroy(b);
                    _twins.Clear();
                }
                return;
            }
            _near.Clear();
            foreach (var x in M.Game.Vehicles())
            {
                if (!(x is VehicleBody v))
                    continue;
                var p = Root.InverseTransformPoint(v.transform.position);
                if (!InFun(V(p.x, -p.z), 3.0))
                    continue;
                if (!_twins.TryGetValue(v, out var w))
                    _twins[v] = w = new Twin { V = v };
                w.Trail.Enqueue((now, v.transform.position, v.transform.rotation));
                while (w.Trail.Count > 1 && now - w.Trail.Peek().T > Late)
                    w.Trail.Dequeue();
                _near.Add(w);
            }
            _near.Sort((a, b) => (a.V.transform.position - cam.transform.position).sqrMagnitude.CompareTo((b.V.transform.position - cam.transform.position).sqrMagnitude));
            _twinB ??= new MaterialPropertyBlock();
            for (int k = 0; k < _near.Count && k < MirrorMost; k++)
            {
                var w = _near[k];
                w.Age += Time.deltaTime;
                if (w.Age > 1.5f)
                {
                    w.Age = 0f;
                    var l = new List<Renderer>(w.V.GetComponentsInChildren<Renderer>());
                    if (k < MirrorRiders)
                        foreach (var r in w.V.Riders)
                            if (r is Component c)
                                l.AddRange(c.GetComponentsInChildren<Renderer>());
                    l.RemoveAll(r => !(r is MeshRenderer || r is SkinnedMeshRenderer) || r.sharedMaterial == null || r.sharedMaterial.shader.name.Contains("TextMeshPro"));
                    w.R = l.ToArray();
                    foreach (var b in w.Baked)
                        if (b != null) UnityEngine.Object.Destroy(b);
                    w.Baked = new Mesh?[w.R.Length];
                }
                var (_, op, oq) = w.Trail.Peek();
                var back = Matrix4x4.TRS(op, oq, Vector3.one) * Matrix4x4.TRS(w.V.transform.position, w.V.transform.rotation, Vector3.one).inverse;
                var lp = Root.InverseTransformPoint(op);
                var g = V(lp.x, -lp.z);
                double s = LapNear(g);
                bool drew = false;
                foreach (float side in new[] { -1f, 1f })
                {
                    if (!SeeThrough(s, side))
                        continue;
                    // the glass's plane there, in the world
                    Vector3 on = Root.TransformPoint(U(LineAt(s, side * LaneLat), 0)), nrm = Root.TransformVector(Way(Vec2.Normalize(LineAt(s, side * 11) - LineAt(s, side * 9)))).normalized;
                    var flip = Matrix4x4.identity;
                    float off = Vector3.Dot(on, nrm);
                    for (int i = 0; i < 3; i++)
                    {
                        for (int j = 0; j < 3; j++)
                            flip[i, j] = (i == j ? 1f : 0f) - 2f * nrm[i] * nrm[j];
                        flip[i, 3] = 2f * off * nrm[i];
                    }
                    var foot = flip.MultiplyPoint3x4(op);
                    foot.y = on.y;
                    // what this glass does to you
                    int kind = (int)Math.Floor(s / 5.8) + (side > 0 ? 1 : 0);
                    var along = Root.TransformVector(Way(Going(s, 2.0))).normalized;
                    var face = Quaternion.LookRotation(along);
                    Vector3 size = (kind % 4) switch { 0 => new Vector3(0.62f, 2.3f, 0.72f), 1 => new Vector3(1.5f, 0.62f, 1.75f), 2 => new Vector3(1.05f, -1.25f, 1.05f), _ => new Vector3(1f, 1.45f + 0.35f * Mathf.Sin(now * 3f), 1.2f) };
                    var warp = Matrix4x4.TRS(foot + Vector3.up * (size.y < 0f ? 2.9f : 0f), face, size) * Matrix4x4.TRS(foot, face, Vector3.one).inverse;
                    var all = warp * flip * back;
                    for (int i = 0; i < w.R.Length; i++)
                    {
                        var r = w.R[i];
                        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                            continue;
                        Mesh? mesh = null;
                        var at = r.localToWorldMatrix;
                        if (r is SkinnedMeshRenderer sk)
                        {
                            if (w.Baked[i] == null || (Time.frameCount + i) % 3 == 0 && !drew)
                            {
                                w.Baked[i] ??= new Mesh { name = "twin" };
                                sk.BakeMesh(w.Baked[i], true);
                            }
                            mesh = w.Baked[i];
                        }
                        else if (r.TryGetComponent<MeshFilter>(out var mf))
                            mesh = mf.sharedMesh;
                        if (mesh == null)
                            continue;
                        DrawTwin(r, mesh, all * at, new Bounds(foot + Vector3.up, Vector3.one * 7f));
                    }
                    drew = true;
                }
                if (drew)
                    MirrorKarts++;
            }
        }

        // ------------------------------------------------------------------ the staff's way

        void StaffWay()
        {
            var green = Painted(new Color(0.42f, 0.56f, 0.46f));
            var cream = Painted(new Color(0.84f, 0.78f, 0.6f));
            var sc = T.Shortcuts[0];
            foreach (var (a0, b0) in _pass)
            {
                Vector3 a = L(a0, -0.05), b = L(b0, -0.05), up = Vector3.up;
                float len = Vector3.Distance(a, b);
                var q = Quaternion.LookRotation(b - a);
                _fab.Box(green, (a + b) * 0.5f + up * 0.9f, new Vector3(0.3f, 1.8f, len + 0.05f), q);
                _fab.Box(cream, (a + b) * 0.5f + up * (1.8f + PassHigh2 * 0.5f), new Vector3(0.3f, PassHigh2, len + 0.05f), q);
                _fab.Box(_black, (a + b) * 0.5f + up * 1.84f, new Vector3(0.36f, 0.1f, len + 0.05f), q);
            }
            // its ceiling, with a pipe and a strip of tired lamps
            var pts = new List<Vec2>(sc.Pts) { Wp[BeachTrack.StaffOut] };
            var things = new PaintMesh();
            int n = 0;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vec2 d = Vec2.Normalize(pts[i + 1] - pts[i]), r = new Vec2(-d.Y, d.X);
                float len = Vec2.Distance(pts[i], pts[i + 1]);
                for (float s = 0.75f; s < len; s += 1.5f, n++)
                {
                    Vec2 p = pts[i] + d * s;
                    if (!InFun(p, -0.3) || RoadDist(p) < LaneLat + 0.8)
                        continue;
                    _fab.Box(cream, L(p, PassHigh + 0.15), new Vector3((float)PassW * 2f + 0.8f, 0.2f, 1.9f), Along(d));
                    _fab.Beam(Painted(Coral), U(p + r * 2.9f - d * 0.8f, Lie(p) + PassHigh - 0.35), U(p + r * 2.9f + d * 0.8f, Lie(p) + PassHigh - 0.35), 0.22f);
                    if (n % 4 == 1)
                    {
                        Bulb(L(p, PassHigh - 0.25), 0.3f, Warm, n % 8 == 5 ? 4 : 3, 0f);
                        Lit(L(p, PassHigh - 0.9), new Color(1f, 0.86f, 0.6f), 11, 16);
                    }
                    // along the walls: fuse boxes with their doors open, and the spare clowns, waiting
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var w = p + r * (side * (float)(PassW - 0.2));
                        if (RoadDist(w) < LaneLat + 1.0 || !InFun(w, -0.6))
                            continue;
                        things.At(L(w), Way(r * -side));
                        if ((n + (side > 0 ? 1 : 0)) % 3 == 0)
                        {
                            things.Box(new Vector3(0, 2.2f, 0.06f), new Vector3(1.0f, 1.3f, 0.2f), C3(0.35, 0.37, 0.4));
                            things.Box(new Vector3(-0.72f, 2.2f, 0.3f), new Vector3(0.06f, 1.3f, 0.5f), C3(0.42, 0.44, 0.47), true);
                            for (int k = 0; k < 6; k++)
                                things.Box(new Vector3(-0.28f + 0.28f * (k % 3), 2.5f - 0.5f * (k / 3), 0.18f), new Vector3(0.14f, 0.3f, 0.08f), k == 4 ? C3(1.0, 0.3, 0.15) : C3(0.9, 0.86, 0.76));
                            things.Bar(new Vector3(0, 2.85f, 0.05f), new Vector3(0, (float)PassHigh, 0.05f), 0.06f, C3(0.2, 0.2, 0.22));
                        }
                        else if ((n + (side > 0 ? 1 : 0)) % 3 == 1)
                        {
                            things.Box(new Vector3(0, 2.45f, 0.16f), new Vector3(1.4f, 0.07f, 0.44f), C3(0.5, 0.36, 0.26), true);
                            for (int k = 0; k < 2; k++)
                            {
                                float x = -0.36f + 0.72f * k;
                                things.Ball(new Vector3(x, 2.82f, 0.18f), new Vector3(0.28f, 0.34f, 0.24f), C3(0.95, 0.88, 0.78), 12, 8);
                                things.Ball(new Vector3(x, 2.82f, 0.43f), new Vector3(0.09f, 0.09f, 0.08f), C3(0.9, 0.12, 0.1), 8, 6);
                                things.Ball(new Vector3(x, 2.67f, 0.36f), new Vector3(0.15f, 0.045f, 0.05f), C3(0.72, 0.1, 0.1), 8, 5);
                                foreach (float e in new[] { -0.1f, 0.1f })
                                {
                                    things.Ball(new Vector3(x + e, 2.92f, 0.39f), new Vector3(0.045f, 0.07f, 0.03f), C3(0.1, 0.1, 0.16), 6, 5);
                                    things.Ball(new Vector3(x + e * 2.8f, 2.95f, 0.14f), new Vector3(0.13f, 0.16f, 0.14f), C3(0.95, 0.42, 0.1), 7, 5);
                                }
                            }
                        }
                        else
                        {
                            things.Bar(new Vector3(0.2f, 0.05f, 0.5f), new Vector3(0.35f, 1.7f, 0.12f), 0.025f, C3(0.6, 0.45, 0.3));
                            things.Bar(new Vector3(0, 0, 0.35f), new Vector3(0, 0.36f, 0.35f), 0.2f, 0.25f, C3(0.6, 0.62, 0.66), 10);
                            things.Box(new Vector3(-0.35f, 2.2f, 0.14f), new Vector3(0.6f, 0.8f, 0.03f), WhiteP);
                            things.Box(new Vector3(-0.35f, 2.36f, 0.16f), new Vector3(0.5f, 0.4f, 0.02f), Rose);
                        }
                    }
                }
            }
            things.Commit(Root, "staff things");
            // the door itself: a frame in the wall, the plate over it, a lamp that's on when it isn't safe
            var g = T.Openings.Find(o => o.Shortcut == 0)!;
            Vec2 c = (g.A + g.B) * 0.5f, face = V(-1, 0);
            _fab.Beam(Painted(Navy), U(g.A + face * 0.6f, 0), U(g.A + face * 0.6f, PassDoor + 0.3), 0.5f);
            _fab.Beam(Painted(Navy), U(g.B + face * 0.6f, 0), U(g.B + face * 0.6f, PassDoor + 0.3), 0.5f);
            _fab.Beam(Painted(Navy), U(g.A + face * 0.6f, PassDoor + 0.3), U(g.B + face * 0.6f, PassDoor + 0.3), 0.5f, 0.6f);
            var plate = new PaintMesh();
            plate.At(U(c + face * 0.75f, PassDoor + 1.35), Way(face));
            plate.Box(Vector3.zero, new Vector3(4.6f, 1.25f, 0.14f), C3(0.94, 0.9, 0.8), true);
            plate.Box(new Vector3(0, 0, 0.03f), new Vector3(4.4f, 1.05f, 0.14f), C3(0.6, 0.1, 0.1), true);
            plate.Commit(Root, "staff plate");
            Text("STAFF ONLY", W3(c + face * 0.9f, PassDoor + 1.35), 60, Col(0.96, 0.92, 0.82), 0.0098, 0, YawDeg(face) + 180.0, null, false);
            foreach (double z in new[] { -1.0, 1.0 })
                LampPost(c + face * 2.2f + V(0, z * 5.6), V(0, 1), 0.0, 4.6f, Navy);
        }

        const float PassHigh2 = (float)PassHigh - 1.8f;
    }
}
