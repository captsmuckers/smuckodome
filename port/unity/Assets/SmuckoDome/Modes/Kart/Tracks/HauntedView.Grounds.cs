using System;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>GHOUL MANOR's big pieces outdoors: the family crypts among the graves, and the start's grandstands as old
    /// church pews of dark stone with the dead for a crowd (the same spots as the kit's).</summary>
    public sealed partial class HauntedView
    {
        const double CryptW = 7.0, CryptH = 6.0;

        /// <summary>Up to six crypts beside the graveyard's road, 26 m apart, their doors to the road. Solid on every peer; the
        /// looks are the cemetery kit's, or a plain gabled one of stone.</summary>
        void Crypts()
        {
            var r = HauntedTrack.Graves;
            int n = 0;
            var put = new Vec2[6];
            for (double x = 6.0; x < r.Size.X - 5.0 && n < put.Length; x += 2.0)
                for (double y = 6.0; y < r.Size.Y - 5.0 && n < put.Length; y += 2.0)
                {
                    var p = r.Position + V(x, y);
                    double far = RoadDist(p) - W * 0.5;
                    if (far < 8.0 || far > 14.0 || !Outdoors(p, 5.5) || !SpotOk(p, 5.5))
                        continue;
                    bool near = false;
                    for (int k = 0; k < n; k++)
                        near |= Vec2.Distance(put[k], p) < 26f;
                    if (near)
                        continue;
                    put[n++] = p;
                    Claim(p, 5.5);
                    // the way to the road: downhill in the distance to it
                    var face = V(RoadDist(p - V(0.5, 0)) - RoadDist(p + V(0.5, 0)), RoadDist(p - V(0, 0.5)) - RoadDist(p + V(0, 0.5)));
                    face = face.LengthSquared() > 1e-6f ? Vec2.Normalize(face) : V(0, 1);
                    Crypt(p, face, n);
                }
        }

        void Crypt(Vec2 p, Vec2 face, int n)
        {
            double yaw = Math.Atan2(face.X, face.Y) * 180.0 / Math.PI;
            var body = Box(V3(CryptW, CryptH, CryptW), W3(p, CryptH * 0.5), Col(0.3, 0.3, 0.36), V3(0, yaw, 0));
            if (!Draws)
                return;
            Hide(body);
            if (Model(n % 2 == 0 ? "crypt" : "crypt_small", W3(p), V3(CryptW + 0.6, 0, 0), yaw) == null)
            {
                var side = new Vec2(face.Y, -face.X);
                Vector3 P(double s, double f, double y) => U(p + side * (float)s + face * (float)f, y);
                double h = CryptW * 0.5 + 0.1, e = CryptH - 1.6;
                var m = new RockMesh();
                var c = P(0, 0, e * 0.5);
                void F(Vector3 a, Vector3 b, Vector3 d, Vector3 g) => m.Quad(a, b, d, g, (a + d) * 0.5f - c, 5f);
                foreach (double k in new[] { -1.0, 1.0 })
                {
                    F(P(k * h, -h, 0), P(k * h, h, 0), P(k * h, h, e), P(k * h, -h, e));
                    F(P(-h, k * h, 0), P(h, k * h, 0), P(h, k * h, e), P(-h, k * h, e));
                    m.Tri(P(-h, k * h, e), P(h, k * h, e), P(0, k * h, e + 2.6), P(0, k, 0) - P(0, 0, 0), 5f);
                    F(P(k * (h + 0.5), -h - 0.4, e - 0.3), P(k * (h + 0.5), h + 0.4, e - 0.3), P(0, h + 0.4, e + 2.7), P(0, -h - 0.4, e + 2.7));
                }
                m.Commit(Root, "crypt", Rock(new Color(0.6f, 0.58f, 0.7f), "manor_crypt"));
                var door = new RockMesh();
                door.Quad(P(-1.1, h + 0.04, 0), P(1.1, h + 0.04, 0), P(1.1, h + 0.04, 3.2), P(-1.1, h + 0.04, 3.2), P(0, 1, 0) - P(0, 0, 0), 4f);
                door.Commit(Root, "crypt door", Mats.Glowing(new Color(0.05f, 0.08f, 0.06f), new Color(0.06f, 0.2f, 0.1f), "manor_crypt_door"), false);
            }
            Light(W3(p + face * (float)(CryptW * 0.5 + 2.0), 2.6), Ghost, 13.0, 14.0);
            Crow(p + face * 3.2f, 5.0, yaw + 60.0 * n);
        }

        /// <summary>A ruined chapel by the lane home: a broken gable with an empty window, two stumps of wall, a buttress.
        /// Its walls are solid.</summary>
        void Chapel()
        {
            double s0 = T.Cum[HauntedTrack.ClimbTop] + 14.0;
            for (double s = s0; s < T.LapLen - 30.0; s += 3.0)
                foreach (float side in new[] { 1f, -1f })
                {
                    var on = T.AtLap(s);
                    var d = Vec2.Normalize(T.AtLap(s + 0.5) - T.AtLap(s - 0.5));
                    var r = new Vec2(-d.Y, d.X) * side;
                    var p = on + r * (float)(W * 0.5 + 15.0);
                    if (RoadDist(p) < W * 0.5 + 13.0 || !Outdoors(p, 10.0) || !SpotOk(p, 9.0))
                        continue;
                    Claim(p, 9.0);
                    double yaw = Math.Atan2(-r.X, -r.Y) * 180.0 / Math.PI;
                    // a: along the lane, b: away from it
                    Vec2 At(double a, double b) => p + d * (float)a + r * (float)b;
                    var walls = new[] { (A: 0.0, B: 5.0, L: 13.0, D: 1.0, H: 8.0), (A: -6.0, B: 0.5, L: 1.0, D: 8.0, H: 4.0), (A: 6.0, B: 2.0, L: 1.0, D: 5.0, H: 3.0) };
                    foreach (var w in walls)
                        Hide(Box(V3(w.L, w.H, w.D), W3(At(w.A, w.B), w.H * 0.5), Col(0.3, 0.3, 0.36), V3(0, yaw, 0)));
                    if (!Draws)
                        return;
                    var m = new RockMesh();
                    void Slab(double a0, double a1, double b0, double b1, double y0, double yl, double yr)
                    {
                        Vector3 P(double a, double b, double y) => U(At(a, b), y);
                        var mid = P((a0 + a1) * 0.5, (b0 + b1) * 0.5, (y0 + Math.Min(yl, yr)) * 0.5);
                        void F(Vector3 q, Vector3 t, Vector3 u, Vector3 v) => m.Quad(q, t, u, v, (q + u) * 0.5f - mid, 5f);
                        F(P(a0, b0, y0), P(a1, b0, y0), P(a1, b0, yr), P(a0, b0, yl));
                        F(P(a0, b1, y0), P(a1, b1, y0), P(a1, b1, yr), P(a0, b1, yl));
                        F(P(a0, b0, y0), P(a0, b1, y0), P(a0, b1, yl), P(a0, b0, yl));
                        F(P(a1, b0, y0), P(a1, b1, y0), P(a1, b1, yr), P(a1, b0, yr));
                        F(P(a0, b0, yl), P(a1, b0, yr), P(a1, b1, yr), P(a0, b1, yl));
                        if (y0 > 0.1)
                            F(P(a0, b0, y0), P(a1, b0, y0), P(a1, b1, y0), P(a0, b1, y0));
                    }
                    // the gable: up to its peak and broken off on the far side, a pointed window left open in it
                    Slab(-6.5, -4.2, 4.5, 5.5, 0, 6.2, 8.4);
                    Slab(-4.2, -1.8, 4.5, 5.5, 0, 8.4, 10.8);
                    Slab(-1.8, 1.8, 4.5, 5.5, 0, 2.6, 2.6);
                    Slab(-1.8, 0.0, 4.5, 5.5, 7.4, 10.8, 12.6);
                    Slab(0.0, 1.8, 4.5, 5.5, 8.6, 12.6, 11.2);
                    Slab(1.8, 3.2, 4.5, 5.5, 0, 11.2, 7.6);
                    Slab(3.2, 5.0, 4.5, 5.5, 0, 7.0, 5.4);
                    Slab(5.0, 6.5, 4.5, 5.5, 0, 4.6, 3.6);
                    Slab(-0.14, 0.14, 4.8, 5.2, 2.6, 8.6, 8.6);
                    Slab(-1.8, 1.8, 4.8, 5.2, 5.2, 5.5, 5.5);
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 P(double a, double b, double y) => U(At(a, b), y);
                        double y1 = 5.4 - i * 0.9 - RockMesh.Hash(i, 1, 7871) * 0.8, z = 4.5 - i * 2.0;
                        foreach (double a in new[] { -6.5, 5.5 })
                            if (a < 0 || i < 2)
                            {
                                double top = a < 0 ? y1 : y1 - 1.6;
                                var mid = P(a + 0.5, z - 1.0, top * 0.5);
                                void F(Vector3 q, Vector3 t, Vector3 u, Vector3 v) => m.Quad(q, t, u, v, (q + u) * 0.5f - mid, 5f);
                                F(P(a, z, 0), P(a, z - 2, 0), P(a, z - 2, top), P(a, z, top));
                                F(P(a + 1, z, 0), P(a + 1, z - 2, 0), P(a + 1, z - 2, top), P(a + 1, z, top));
                                F(P(a, z, top), P(a, z - 2, top), P(a + 1, z - 2, top), P(a + 1, z, top));
                                F(P(a, z - 2, 0), P(a + 1, z - 2, 0), P(a + 1, z - 2, top), P(a, z - 2, top));
                            }
                    }
                    for (int i = 0; i < 12; i++)
                        m.Butte(U(At(-5.0 + 10.0 * RockMesh.Hash(i, 2, 7872), -2.0 + 6.0 * RockMesh.Hash(i, 3, 7872)), 0), 0.4f + 0.5f * RockMesh.Hash(i, 4, 7872), 0.4f, 0.3f + 0.6f * RockMesh.Hash(i, 5, 7872), i * 40f, 7880 + i, 6, 0.8f);
                    m.Commit(Root, "chapel", Rock(new Color(0.62f, 0.6f, 0.74f), "manor_chapel"));
                    Crow(At(0.0, 5.0), 12.5, yaw + 30.0);
                    Crow(At(-6.0, 1.5), 4.2, yaw - 50.0);
                    Light(W3(At(0, 1.0), 3.0), Ghost, 18.0, 34.0);
                    Light(W3(At(0, 9.0), 6.0), Moon, 20.0, 50.0);
                    Fx("mist", W3(At(0, 8), 0.1), 0.8f);
                    return;
                }
        }

        /// <summary>Hooded mourners of stone on plinths, by the graveyard's road and the lane home (their plinths are solid).</summary>
        void Statues()
        {
            int k = 0;
            AlongRoad(W * 0.5 + Clear + 3.4, 31.0, (p, face, f) =>
            {
                k++;
                if (!Outdoors(p, 1.8) || !SpotOk(p, 1.8) || RoadDist(p) < W * 0.5 + 3.2)
                    return;
                Claim(p, 1.8);
                double yaw = Math.Atan2(face.X, face.Y) * 180.0 / Math.PI;
                Hide(Box(V3(2.2, 5.0, 2.2), W3(p, 2.5), Col(0.4, 0.4, 0.45), V3(0, yaw, 0)));
                if (!Draws)
                    return;
                var m = Rock(new Color(0.66f, 0.68f, 0.78f), "manor_statue");
                Block(p, 0.35, V3(2.4, 0.7, 2.4), m, -yaw);
                Block(p, 1.2, V3(1.8, 1.0, 1.8), m, -yaw);
                Turned2(p, 1.7, new[] { (0.95f, 0f), (0.72f, 0.9f), (0.55f, 1.9f), (0.74f, 2.5f), (0.4f, 2.9f), (0.5f, 3.2f), (0.42f, 3.7f), (0.06f, 4.1f) }, m);
                var g = new RockMesh();
                g.Blob(U(p + face * 0.3f, 1.7 + 3.35), 0.3f);
                g.Commit(Root, "hood", _dark, false);
                var side = new Vec2(face.Y, -face.X);
                var hands = new RockMesh();
                hands.Blob(U(p + face * 0.72f, 1.7 + 2.05), 0.26f);
                foreach (float s in new[] { -1f, 1f })
                    for (int i = 0; i < 4; i++)
                        hands.Blob(U(p + side * (s * (0.62f - 0.15f * i)) + face * (0.1f + 0.18f * i), 1.7 + 2.45 - 0.1 * i), 0.24f);
                hands.Commit(Root, "arms", m, false);
                if (k % 2 == 0)
                    Crow(p, 5.7, yaw + 90.0);
            }, 0.5);
        }

        /// <summary>Freshly dug graves among the old ones: a dark hole, its heap of earth, a spade (looks only, past the verge).</summary>
        void OpenGraves()
        {
            var earth = Rock(new Color(0.3f, 0.22f, 0.17f), "manor_earth");
            int n = 0;
            AlongRoad(W * 0.5 + Clear + 6.0, 14.0, (p, face, f) =>
            {
                if (++n % 2 == 0 || !HauntedTrack.Graves.Grow(8f).HasPoint(p) || !Outdoors(p, 2.2) || !DressOk(p, 1.9))
                    return;
                double yaw = Math.Atan2(face.X, face.Y) * 180.0 / Math.PI;
                Block(p, 0.03, V3(1.5, 0.08, 2.8), _dark, -yaw);
                var side = new Vec2(face.Y, -face.X);
                var m = new RockMesh();
                for (int i = 0; i < 4; i++)
                    m.Butte(U(p + side * 1.5f + face * (-1.2f + 0.8f * i), 0), 0.7f, 0.6f, 0.45f + 0.3f * RockMesh.Hash(i, n, 7891), i * 50f, 7890 + i + n, 7, 0.35f);
                m.Commit(Root, "earth", earth, false);
                Block(p + side * 1.5f, 1.2, V3(0.09, 1.7, 0.09), _panel, 0.0);
                Block(p + side * 1.5f, 2.05, V3(0.5, 0.09, 0.09), _panel, -yaw);
            }, 0.5);
        }

        /// <summary>A hunched crow, beak along yaw.</summary>
        void Crow(Vec2 p, double y, double yaw)
        {
            if (!Draws)
                return;
            var q = Quaternion.LookRotation(U(V(Math.Sin(yaw * Math.PI / 180.0), Math.Cos(yaw * Math.PI / 180.0))) - U(Vec2.Zero), Vector3.up);
            var o = U(p, y);
            Vector3 P(float a, float b, float c) => o + q * new Vector3(a, b, c);
            var m = new RockMesh();
            m.Blob(P(0, 0.34f, 0), 0.3f);
            m.Blob(P(0, 0.3f, -0.22f), 0.22f);
            m.Blob(P(0, 0.68f, 0.18f), 0.2f);
            foreach (float s in new[] { -1f, 1f })
                m.Quad(P(s * 0.3f, 0.5f, 0.1f), P(s * 0.34f, 0.2f, 0.05f), P(s * 0.12f, 0.12f, -0.85f), P(s * 0.1f, 0.3f, -0.7f), q * new Vector3(s, 0.6f, 0), 1f);
            m.Commit(Root, "crow", _crowMat ??= Mats.Lit(new Color(0.05f, 0.05f, 0.08f), "manor_crow"), false);
            var b = new RockMesh();
            b.Tri(P(-0.07f, 0.7f, 0.34f), P(0.07f, 0.7f, 0.34f), P(0, 0.6f, 0.66f), Vector3.up);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Tri(P(s * 0.07f, 0.7f, 0.34f), P(0, 0.58f, 0.34f), P(0, 0.6f, 0.66f), q * new Vector3(s, -0.5f, 0));
                b.Blob(P(s * 0.15f, 0.74f, 0.29f), 0.045f);
            }
            b.Commit(Root, "beak", _beakMat ??= Mats.Glowing(new Color(0.8f, 0.5f, 0.12f), new Color(0.35f, 0.2f, 0.03f), "manor_beak"), false);
        }

        Material? _crowMat, _beakMat;

        /// <summary>Two ranges of round hills past the ground's edge with a dead forest on the near one, so the grounds never end in a
        /// straight line.</summary>
        void Horizon()
        {
            var e = K.Extent().Grow((float)K.Margin);
            var c = e.GetCenter();
            const int N = 96;
            Vector3 At(int k, float a, int row)
            {
                float t = a / N * Mathf.PI * 2f, ct = Mathf.Cos(t), st = Mathf.Sin(t);
                float q = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(ct), 4f) + Mathf.Pow(Mathf.Abs(st), 4f), 0.25f);
                var dir = new Vec2(ct * q * e.Size.X * 0.5f, st * q * e.Size.Y * 0.5f);
                float h = (k == 0 ? 9f : 30f) * (0.62f + 0.24f * Mathf.Sin(t * (4 + k) + 1.3f * k) + 0.2f * Mathf.Sin(t * (9 + 2 * k) + 0.7f));
                float f = row / 4f;
                return U(c + dir * (k == 0 ? 0.94f : 1.35f) + Vec2.Normalize(dir) * ((k == 0 ? 26f : 60f) * f), row == 0 ? -6f : h * Mathf.Sin(f * Mathf.PI * 0.5f));
            }
            var cols = new[] { new Color(0.2f, 0.22f, 0.28f), new Color(0.12f, 0.14f, 0.2f) };
            var haze = new[] { new Color(0.005f, 0.008f, 0.014f), new Color(0.014f, 0.022f, 0.036f) };
            var wood = Mats.Glowing(new Color(0.05f, 0.05f, 0.08f), new Color(0.003f, 0.004f, 0.009f), "manor_far_wood");
            for (int k = 0; k < 2; k++)
            {
                var mat = Rock(cols[k], "manor_hill_" + k, 0f);
                Mats.Glow(mat, haze[k]);
                for (int i0 = 0; i0 < N; i0 += 12)
                {
                    RockMesh m = new RockMesh(), trees = new RockMesh();
                    for (int i = i0; i < i0 + 12; i++)
                    {
                        for (int j = 0; j < 4; j++)
                        {
                            var p = At(k, i, j);
                            m.Quad(p, At(k, i + 1, j), At(k, i + 1, j + 1), At(k, i, j + 1), U(c, 60f) - p, 20f);
                        }
                        for (int j = 0; k == 0 && j < 3; j++)
                        {
                            int id = i * 3 + j;
                            var foot = At(k, i + (j + RockMesh.Hash(id, 1, 7901)) / 3f, 2 + (int)(RockMesh.Hash(id, 2, 7901) * 2.9f)) + Vector3.down * 0.6f;
                            float h = 7f + 8f * RockMesh.Hash(id, 3, 7901);
                            trees.Spike(foot, 0.55f, h, 7902 + id, 5);
                            for (int b = 0; b < 5; b++)
                            {
                                float yb = h * (0.38f + 0.1f * b), a = b * 2.4f + id, len = h * (0.34f - 0.045f * b);
                                var r0 = foot + Vector3.up * yb;
                                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                                var tip = r0 + o * len + Vector3.up * len * 0.75f;
                                var across = Vector3.Cross(o, Vector3.up) * 0.16f;
                                trees.Tri(r0 - across, r0 + across, tip, Vector3.up);
                                trees.Tri(r0 - across, r0 + across, tip, Vector3.down);
                                trees.Tri(r0 + Vector3.up * 0.22f, r0 - Vector3.up * 0.22f, tip, across);
                                trees.Tri(r0 + Vector3.up * 0.22f, r0 - Vector3.up * 0.22f, tip, -across);
                            }
                        }
                    }
                    m.Commit(Root, "hill", mat, false);
                    trees.Commit(Root, "far wood", wood, false);
                }
            }
        }

        protected override void Stands()
        {
            if (!Draws)
                return;
            var stone = Rock(new Color(0.42f, 0.38f, 0.5f), "manor_stand");
            var iron = Mats.Lit(new Color(0.07f, 0.06f, 0.09f), "manor_stand_iron");
            foreach (int side in new[] { -1, 1 })
            {
                var c = V(side * (W * 0.5 + 9.0 + 6.0), 24.0);
                if (!SpotOk(c, 5.0))
                    continue;
                // back: how far from the road's side of the stand; along: up the track
                Vec2 At(double back, double along) => c + V(side * (back - 3.6), along);
                void Block(RockMesh m, double b0, double b1, double a0, double a1, double y0, double y1)
                {
                    Vector3 P(double b, double a, double y) => U(At(b, a), y);
                    var mid = P((b0 + b1) * 0.5, (a0 + a1) * 0.5, (y0 + y1) * 0.5);
                    void F(Vector3 a, Vector3 b, Vector3 d, Vector3 e) => m.Quad(a, b, d, e, (a + d) * 0.5f - mid, 4f);
                    F(P(b0, a0, y1), P(b1, a0, y1), P(b1, a1, y1), P(b0, a1, y1));
                    F(P(b0, a0, y0), P(b0, a1, y0), P(b0, a1, y1), P(b0, a0, y1));
                    F(P(b1, a0, y0), P(b1, a1, y0), P(b1, a1, y1), P(b1, a0, y1));
                    F(P(b0, a0, y0), P(b1, a0, y0), P(b1, a0, y1), P(b0, a0, y1));
                    F(P(b0, a1, y0), P(b1, a1, y0), P(b1, a1, y1), P(b0, a1, y1));
                }
                const int Rows = 4;
                RockMesh steps = new RockMesh(), frame = new RockMesh();
                for (int k = 0; k < Rows; k++)
                    Block(steps, k * 1.7, Rows * 1.7 + 0.6, -10.0, 10.0, k == 0 ? 0.0 : 0.7 * k, 0.7 * (k + 1));
                // the back wall, its teeth, and a spired post at each end
                Block(steps, Rows * 1.7 + 0.6, Rows * 1.7 + 1.2, -10.4, 10.4, 0.0, 5.6);
                for (int k = 0; k < 7; k++)
                    Block(steps, Rows * 1.7 + 0.6, Rows * 1.7 + 1.2, -10.4 + k * 3.2, -8.8 + k * 3.2, 5.6, 6.5);
                foreach (double a in new[] { -10.9, 10.9 })
                {
                    Block(steps, Rows * 1.7 + 0.3, Rows * 1.7 + 1.5, a - 0.6, a + 0.6, 0.0, 7.2);
                    frame.Spike(U(At(Rows * 1.7 + 0.9, a), 7.2), 1.0f, 3.4f, 7860, 4);
                    Block(steps, -0.4, 0.6, a - 0.5, a + 0.5, 0.0, 1.7);
                    if (Model(Pumpkins[(side + 1 + (a > 0 ? 1 : 0)) % Pumpkins.Length], W3(At(0.1, a), 1.7), V3(0, 1.1, 0), side * -90.0) != null)
                        Lights.Omni(Root, W3(At(-0.9, a), 2.4), Col(1.0, 0.55, 0.2), 11.0, 9.0);
                }
                StandBack((o, a, y) => U(At(Rows * 1.7 + 1.2 + o, a), y), U(V(side, 0)) - U(Vec2.Zero), steps, frame);
                steps.Commit(Root, "stand", stone);
                frame.Commit(Root, "stand iron", iron);
                int n = 0;
                for (int k = 0; k < Rows; k++)
                    for (double a = -9.0 + 0.7 * (k % 2); a < 9.4; a += 1.9)
                    {
                        n++;
                        if (RockMesh.Hash(n, side + 2, 7861) < 0.25f)
                            continue;
                        string fan = Fans[(int)(RockMesh.Hash(n, side + 5, 7862) * 0.999f * Fans.Length)];
                        double h = fan.StartsWith("fan_ghost") ? 1.3 : fan == "fan_cat" ? 0.9 : 1.7;
                        Model(fan, W3(At(k * 1.7 + 0.9, a), 0.7 * (k + 1)), V3(0, h, 0), side * -90.0 + (RockMesh.Hash(n, 3, 7863) - 0.5) * 40.0);
                    }
                Lights.Omni(Root, W3(At(1.0, 0), 5.0), Col(0.55, 1.0, 0.7), 16.0, 12.0);
            }
        }
    }
}
