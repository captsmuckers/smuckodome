using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using UnityEngine.Rendering;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// The three snakes (Core's slots great_snake, temple_snake, hanging_snake). Each is a tube along a line, scaled all over, breathing;
    /// its neck is made again every frame from where the body ends to where the head is, and the head (skull, jaw, tongue) goes by
    /// <see cref="JungleMotion.Strike"/>: exactly on its hazard while that's on. A real model would replace <see cref="Serpent"/>.
    /// </summary>
    public sealed partial class JungleView
    {
        /// <summary>A round body along a line of points: rings kept so it can breathe.</summary>
        sealed class Tube
        {
            public readonly List<Vector3> At = new List<Vector3>(), Up = new List<Vector3>(), Side = new List<Vector3>();
            public readonly List<float> R = new List<float>(), S = new List<float>();
            readonly int _sides;
            Vector3[] _v = Array.Empty<Vector3>(), _n = Array.Empty<Vector3>();
            Vector2[] _uv = Array.Empty<Vector2>();
            public readonly Mesh Mesh = new Mesh { name = "snake" };

            public Tube(int sides) { _sides = sides; Mesh.MarkDynamic(); }

            /// <summary>Its frames along the points, carried on from `up` without twisting; r(s): how thick, s metres on from s0.</summary>
            public void Lay(IReadOnlyList<Vector3> p, Vector3 up, Func<float, float> r, float s0 = 0f)
            {
                At.Clear(); Up.Clear(); Side.Clear(); R.Clear(); S.Clear();
                float s = s0;
                for (int i = 0; i < p.Count; i++)
                {
                    var d = (p[Math.Min(p.Count - 1, i + 1)] - p[Math.Max(0, i - 1)]).normalized;
                    up = Vector3.ProjectOnPlane(up, d).normalized;
                    if (up.sqrMagnitude < 0.5f)
                        up = Vector3.Cross(d, Vector3.right).normalized;
                    if (i > 0)
                        s += Vector3.Distance(p[i], p[i - 1]);
                    At.Add(p[i]); Up.Add(up); Side.Add(Vector3.Cross(up, d)); R.Add(r(s)); S.Add(s);
                }
            }

            /// <summary>Its skin: swell(i) times each ring's thickness, lift(i) up.</summary>
            public void Skin(Func<int, float> swell, Func<int, float>? lift = null)
            {
                int n = At.Count, w = _sides + 1;
                bool fresh = _v.Length != n * w;
                if (fresh)
                {
                    _v = new Vector3[n * w];
                    _n = new Vector3[n * w];
                    _uv = new Vector2[n * w];
                }
                for (int i = 0; i < n; i++)
                {
                    float r = R[i] * swell(i);
                    var c = At[i];
                    if (lift != null)
                        c.y += lift(i);
                    for (int k = 0; k <= _sides; k++)
                    {
                        // (u = 0.5 on its back, 0 and 1 down its belly, which is a little flat)
                        float u = (float)k / _sides, a = (u - 0.5f) * Mathf.PI * 2f, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        var o = Up[i] * (ca < 0f ? ca * 0.86f : ca) + Side[i] * sa;
                        int q = i * w + k;
                        _v[q] = c + o * r;
                        _n[q] = o;
                        _uv[q] = new Vector2(u, S[i] / SkinTile);
                    }
                }
                if (fresh)
                {
                    Mesh.Clear();
                    Mesh.indexFormat = n * w > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                }
                Mesh.SetVertices(_v);
                Mesh.SetNormals(_n);
                Mesh.SetUVs(0, _uv);
                if (fresh)
                {
                    var t = new int[(n - 1) * _sides * 6];
                    int j = 0;
                    for (int i = 0; i < n - 1; i++)
                        for (int k = 0; k < _sides; k++)
                        {
                            int a = i * w + k, b = a + 1, c = a + w, d = c + 1;
                            t[j++] = a; t[j++] = c; t[j++] = b;
                            t[j++] = b; t[j++] = c; t[j++] = d;
                        }
                    Mesh.SetTriangles(t, 0);
                }
                Mesh.RecalculateBounds();
            }
        }

        const float SkinTile = 7f;

        sealed class Serpent
        {
            public KartHazard H = null!;
            public string Slot = "";
            public Tube Body = null!, Neck = null!;
            public Renderer? BodyR, NeckR;
            public Transform Head = null!, Jaw = null!, Tongue = null!;
            /// <summary>Its neck's thickness; its head's size (metres long).</summary>
            public float R, HeadL;
            /// <summary>How high over the road it strikes; where the head rests against A: back along its way, up; how it rears.</summary>
            public float Low = 1.2f, RestBack = 1.5f, RestUp = 4.5f, RearBack = 5f, RearUp = 9f;
            /// <summary>The rings of the body that are arches (they lift in the flood): 0..1 each.</summary>
            public float[] Arch = Array.Empty<float>();
            public float Seed;
        }

        readonly List<Serpent> _snakes = new List<Serpent>();
        /// <summary>The great snake's line on the ground (trees keep off it).</summary>
        readonly List<Vec2> _lair = new List<Vec2>();
        List<Vector3> _great = new List<Vector3>();
        readonly List<float> _greatArch = new List<float>();

        /// <summary>A smooth line through the points, a ring every `step` metres or so.</summary>
        static List<Vector3> Smooth(IReadOnlyList<Vector3> p, float step)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < p.Count - 1; i++)
            {
                Vector3 a = p[Math.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Math.Min(p.Count - 1, i + 2)];
                // (centripetal: no loops where the points crowd)
                float t0 = 0f, t1 = t0 + Mathf.Sqrt(Mathf.Max(0.01f, Vector3.Distance(a, b))), t2 = t1 + Mathf.Sqrt(Mathf.Max(0.01f, Vector3.Distance(b, c))), t3 = t2 + Mathf.Sqrt(Mathf.Max(0.01f, Vector3.Distance(c, d)));
                int n = Math.Max(1, Mathf.RoundToInt(Vector3.Distance(b, c) / step));
                for (int k = 0; k < n; k++)
                {
                    float t = Mathf.Lerp(t1, t2, (float)k / n);
                    var a1 = Vector3.LerpUnclamped(a, b, (t - t0) / (t1 - t0));
                    var a2 = Vector3.LerpUnclamped(b, c, (t - t1) / (t2 - t1));
                    var a3 = Vector3.LerpUnclamped(c, d, (t - t2) / (t3 - t2));
                    var b1 = Vector3.LerpUnclamped(a1, a2, (t - t0) / (t2 - t0));
                    var b2 = Vector3.LerpUnclamped(a2, a3, (t - t1) / (t3 - t1));
                    o.Add(Vector3.LerpUnclamped(b1, b2, (t - t1) / (t2 - t1)));
                }
            }
            o.Add(p[p.Count - 1]);
            return o;
        }

        const float GreatR = 1.75f;

        /// <summary>The great snake's way: out of the trees on the left, three times up and over the road, and down into the grass on the
        /// right with its neck free.</summary>
        void SnakeSolid()
        {
            var sh = Shell("great_snake");
            Vector3 P(double s, double lat, double y) => U(By(sh.S0 + s, lat), y);
            var p = new List<Vector3> { P(-19, -25, 0.3), P(-15, -20, 0.5), P(-9, -21, 0.9), P(-5, -27, 1.2), P(0, -30, 1.4), P(5, -26, 1.45), P(5, -20.5, 1.45) };
            for (int k = 0; k < 3; k++)
            {
                float side = k % 2 == 0 ? -1f : 1f;
                double s = 2.6 + 8.6 * k;
                foreach (var (ds, lat, y) in new[] { (-0.4, 16.2, 1.5), (0.2, 13.2, 2.6), (0.6, 12.0, 6.0), (1.0, 10.6, 10.2), (1.5, 6.6, 13.4), (2.0, 0.0, 14.6) })
                    p.Add(P(s + ds, side * lat, y));
                foreach (var (ds, lat, y) in new[] { (2.5, 6.6, 13.4), (3.0, 10.6, 10.2), (3.4, 12.0, 6.0), (3.8, 13.2, 2.6), (4.4, 16.2, 1.5) })
                    p.Add(P(s + ds, -side * lat, y));
                if (k < 2)
                    p.Add(P(s + 6.3, -side * 18.4, 1.45));
                foreach (double ds in new[] { 0.4, 3.6 })
                {   // (what stands on the ground is solid)
                    var q = By(sh.S0 + s + ds, (ds < 2.0 ? side : -side) * 13.0);
                    Collider(V3(4.4, 9, 3.6), W3(q, 4.0), YawDeg(Going(sh.S0 + s)) + 90.0);
                }
                for (int e = -1; e <= 1; e += 2)
                    Claim(By(sh.S0 + s + 2.0, e * 15.0), 4.6);
            }
            // off the last arch, a turn in the grass, up to where the neck begins
            var h = T.Hazards.Find(x => x.Id == "great_snake")!;
            var n = new Vec2(-h.Dir.Y, h.Dir.X);   // (across its way)
            var b0 = h.A - h.Dir * 4.5f;
            p.Add(U(b0 - h.Dir * 7f - n * 5.0f, 1.5));
            p.Add(U(b0 - h.Dir * 11.5f - n * 0.5f, 1.6));
            p.Add(U(b0 - h.Dir * 9.5f + n * 3.2f, 2.0));
            _great = Smooth(p, 0.8f);
            foreach (var q in _great)
            {
                _greatArch.Add(Mathf.SmoothStep(0f, 1f, (q.y - 2f) / 11f));
                if (q.y < 5f)
                    _lair.Add(V(q.x, q.z * Mathf.Sign(U(V(0, 1)).z)));
            }
            Claim(b0 - h.Dir * 7f, 8.0);
        }

        void SnakeLooks()
        {
            var emerald = SkinMat("great", new Color(0.05f, 0.3f, 0.13f), new Color(0.16f, 0.52f, 0.15f), new Color(0.98f, 0.74f, 0.12f), new Color(0.02f, 0.07f, 0.05f), new Color(0.95f, 0.88f, 0.56f));
            var ruby = SkinMat("temple", new Color(0.32f, 0.03f, 0.05f), new Color(0.62f, 0.07f, 0.06f), new Color(0.05f, 0.04f, 0.06f), new Color(0.98f, 0.62f, 0.12f), new Color(0.95f, 0.82f, 0.6f));
            var lime = SkinMat("python", new Color(0.5f, 0.56f, 0.05f), new Color(0.82f, 0.8f, 0.14f), new Color(0.28f, 0.16f, 0.05f), new Color(0.98f, 0.95f, 0.55f), new Color(0.96f, 0.94f, 0.75f));
            foreach (var h in T.Hazards)
            {
                switch (h.Id)
                {
                    case "great_snake":
                    {
                        float tail = 34f;
                        var s = Make(h, emerald, _great, x => GreatR * Mathf.Pow(Mathf.Clamp01((x + 0.6f) / tail), 0.7f), 20, 1.62f, 5.8f);
                        s.Arch = _greatArch.ToArray();
                        s.Low = 1.35f; s.RestBack = 2.2f; s.RestUp = 5.2f; s.RearBack = 6.5f; s.RearUp = 10f;
                        break;
                    }
                    case "temple_snake":
                    {
                        // round the idol from its foot to its shoulder, closing in as it goes up, and off toward the road
                        var p = new List<Vector3>();
                        var c = JungleTrack.Idol;
                        double a1 = Math.Atan2(h.A.Y - c.Y, h.A.X - c.X) - 0.55;
                        const int N = 26;
                        for (int k = 0; k <= N; k++)
                        {
                            float f = (float)k / N;
                            double a = a1 - (1.0 - f) * Math.PI * 2.0 * 2.35, r = Mathf.Lerp(11.2f, 7.4f, Mathf.Pow(f, 0.8f));
                            p.Add(U(c + V(Math.Cos(a), Math.Sin(a)) * (float)r, 1.0 + 12.5 * Math.Pow(f, 1.35)));
                        }
                        var s = Make(h, ruby, Smooth(p, 0.7f), x => 1.3f * Mathf.Pow(Mathf.Clamp01((x + 0.5f) / 24f), 0.65f), 18, 1.2f, 3.9f);
                        s.Low = 1.25f; s.RestBack = 2.5f; s.RestUp = 8.5f; s.RearBack = 5.0f; s.RearUp = 11f;
                        break;
                    }
                    case "hanging_snake":
                    {
                        // wound along its branch; the neck is the part that swings
                        var mid = Vec2.Lerp(h.A, h.B, 0.5f);
                        var d = Vec2.Normalize(h.B - h.A);
                        var n = new Vec2(-d.Y, d.X);
                        var p = new List<Vector3>();
                        for (int k = 0; k <= 22; k++)
                        {
                            float f = k / 22f, a = f * Mathf.PI * 2f * 3.2f;
                            p.Add(U(mid + d * (5.2f - 5.2f * f) + n * (0.82f * Mathf.Sin(a)), PythonY + 0.82 * Math.Cos(a)));
                        }
                        var s = Make(h, lime, Smooth(p, 0.4f), x => 0.5f * Mathf.Pow(Mathf.Clamp01((x + 0.3f) / 9f), 0.6f), 14, 0.48f, 1.9f);
                        s.Low = 1.3f;
                        break;
                    }
                }
            }
        }

        /// <summary>How high the python's branch is.</summary>
        const double PythonY = 11.5;

        Serpent Make(KartHazard h, Material skin, List<Vector3> line, Func<float, float> thick, int sides, float neckR, float headL)
        {
            var o = new Serpent { H = h, Slot = h.Id, R = neckR, HeadL = headL, Body = new Tube(sides), Neck = new Tube(sides), Seed = _snakes.Count * 2.1f };
            o.Body.Lay(line, Vector3.up, thick);
            o.Body.Skin(_ => 1f);
            o.BodyR = RockMesh.Put(Root, h.Id + " body", o.Body.Mesh, skin, true)!.GetComponent<Renderer>();
            o.NeckR = RockMesh.Put(Root, h.Id + " neck", o.Neck.Mesh, skin, true)!.GetComponent<Renderer>();
            o.Head = Node(h.Id + " head");
            Skull(o, skin);
            _snakes.Add(o);
            return o;
        }

        // ------------------------------------------------------------------ the head

        /// <summary>A shape drawn along z through sections (z, half width, top, bottom), squarish by `sq`.</summary>
        static Mesh Loft((float Z, float W, float T, float B)[] sec, float u0, float u1, float vAt, bool inside, int sides = 20, float sq = 0.8f)
        {
            var m = new RockMesh();
            float Pw(float x) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), sq);
            Vector3 P(int j, float a)
            {
                var (z, w, t, b) = sec[Mathf.Clamp(j, 0, sec.Length - 1)];
                float c = Pw(Mathf.Cos(a)), mid = (t + b) * 0.5f, h = (t - b) * 0.5f;
                return new Vector3(Pw(Mathf.Sin(a)) * w, mid + c * h, z);
            }
            int first = -1;
            for (int j = 0; j < sec.Length; j++)
                for (int k = 0; k <= sides; k++)
                {
                    float u = (float)k / sides, a = (u - 0.5f) * Mathf.PI * 2f;
                    var n = Vector3.Cross(P(j, a + 0.05f) - P(j, a - 0.05f), P(Math.Min(sec.Length - 1, j + 1), a) - P(Math.Max(0, j - 1), a)).normalized;
                    var p = P(j, a);
                    if (Vector3.Dot(n, p - new Vector3(0, (sec[j].T + sec[j].B) * 0.5f, p.z)) < 0f)
                        n = -n;
                    int v = m.Vertex(p, inside ? -n : n, new Vector2(Mathf.Lerp(u0, u1, u), vAt + sec[j].Z / SkinTile), 1f);
                    if (first < 0) first = v;
                }
            int w0 = sides + 1;
            for (int j = 0; j < sec.Length - 1; j++)
                for (int k = 0; k < sides; k++)
                {
                    int a = first + j * w0 + k, b = a + 1, c = a + w0, d = c + 1;
                    m.Index(a, c, b); m.Index(b, c, d);
                }
            return m.ToMesh("snake head");
        }

        /// <summary>Head on: a broad skull with heavy brows, slit eyes that burn, a hinged jaw, fangs, a forked tongue. Made 1 long
        /// (its neck's end at the origin, nose at z = 1) and scaled.</summary>
        void Skull(Serpent o, Material skin)
        {
            var g = Node("skull", o.Head);
            g.localScale = Vector3.one * o.HeadL;
            float n = o.R / o.HeadL;   // (the neck's thickness at this scale)
            // the skull: neck, cheeks, brow, snout
            RockMesh.Put(g, "upper", Loft(new[] { (-0.06f, n * 0.97f, n, -n * 0.8f), (0.08f, n * 1.04f, n * 1.02f, -n * 0.55f), (0.24f, 0.36f, 0.33f, -0.1f), (0.38f, 0.385f, 0.345f, -0.075f), (0.54f, 0.31f, 0.3f, -0.07f), (0.7f, 0.245f, 0.215f, -0.075f), (0.86f, 0.215f, 0.165f, -0.085f), (0.96f, 0.15f, 0.11f, -0.075f), (1.0f, 0.03f, 0.03f, -0.03f) }, 0f, 1f, 0.12f, false), skin, true);
            var mouth = Plain("jungle_mouth", new Color(0.78f, 0.16f, 0.2f), 0.55f);
            var ivory = Plain("jungle_fang", new Color(0.98f, 0.94f, 0.8f), 0.5f);
            var dark = Plain("jungle_dark", new Color(0.02f, 0.02f, 0.02f), 0.6f);
            var eye = Mats.Glowing(new Color(1f, 0.72f, 0.05f), new Color(2.6f, 1.35f, 0.05f), "jungle_eye");
            // the roof of its mouth
            RockMesh.Put(g, "palate", Loft(new[] { (0.12f, 0.2f, -0.05f, -0.09f), (0.38f, 0.33f, -0.05f, -0.09f), (0.7f, 0.21f, -0.05f, -0.092f), (0.92f, 0.15f, -0.05f, -0.1f), (0.97f, 0.03f, -0.06f, -0.08f) }, 0f, 1f, 0f, false), mouth, false);
            var ball = RockMesh.Ball(1, 0f, true, 14, 9);
            foreach (float s in new[] { -1f, 1f })
            {
                var e = RockMesh.Put(g, "eye", ball, eye, false)!.transform;
                e.localPosition = new Vector3(s * 0.285f, 0.155f, 0.56f);
                e.localScale = Vector3.one * 0.078f;
                var p = RockMesh.Put(g, "pupil", ball, dark, false)!.transform;
                p.localPosition = new Vector3(s * 0.336f, 0.16f, 0.592f);
                p.localScale = new Vector3(0.03f, 0.07f, 0.016f);
                p.localRotation = Quaternion.Euler(0, s * 58f, s * -8f);
                // the brow, low and angry over it
                RockMesh.Put(g, "brow", Limb_(new Vector3(s * 0.33f, 0.25f, 0.4f), new Vector3(s * 0.215f, 0.215f, 0.74f), 0.072f, 0.032f), skin, true);
                RockMesh.Put(g, "horn", Limb_(new Vector3(s * 0.31f, 0.25f, 0.38f), new Vector3(s * 0.4f, 0.4f, 0.2f), 0.06f, 0.008f), ivory, true);
                var nose = RockMesh.Put(g, "nostril", ball, dark, false)!.transform;
                nose.localPosition = new Vector3(s * 0.1f, 0.105f, 0.925f);
                nose.localScale = new Vector3(0.026f, 0.017f, 0.026f);
                // fangs: two great ones, small ones behind
                RockMesh.Put(g, "fang", Limb_(new Vector3(s * 0.135f, -0.07f, 0.86f), new Vector3(s * 0.125f, -0.33f, 0.81f), 0.035f, 0.003f), ivory, true);
                for (int k = 0; k < 4; k++)
                    RockMesh.Put(g, "tooth", Limb_(new Vector3(s * (0.2f + 0.03f * k), -0.075f, 0.72f - 0.1f * k), new Vector3(s * (0.2f + 0.03f * k), -0.145f, 0.7f - 0.1f * k), 0.018f, 0.002f), ivory, false);
            }
            // the jaw, on its hinge
            o.Jaw = Node("jaw", g);
            o.Jaw.localPosition = new Vector3(0, -0.09f, 0.14f);
            RockMesh.Put(o.Jaw, "lower", Loft(new[] { (-0.12f, n * 0.86f, 0.05f, 0.09f - n * 0.98f), (0.06f, 0.31f, 0.01f, -0.17f), (0.24f, 0.335f, 0.0f, -0.165f), (0.42f, 0.27f, 0.0f, -0.135f), (0.6f, 0.2f, 0.0f, -0.11f), (0.74f, 0.16f, 0.005f, -0.085f), (0.81f, 0.04f, 0f, -0.04f) }, 0.14f, -0.14f, 0f, false), skin, true);
            RockMesh.Put(o.Jaw, "tongue bed", Loft(new[] { (-0.02f, 0.2f, 0.012f, -0.04f), (0.24f, 0.28f, 0.014f, -0.04f), (0.55f, 0.18f, 0.014f, -0.04f), (0.73f, 0.12f, 0.014f, -0.03f), (0.76f, 0.02f, 0.01f, -0.01f) }, 0f, 1f, 0f, false), mouth, false);
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < 4; k++)
                    RockMesh.Put(o.Jaw, "tooth", Limb_(new Vector3(s * (0.125f + 0.035f * k), 0f, 0.7f - 0.1f * k), new Vector3(s * (0.125f + 0.035f * k), k == 0 ? 0.15f : 0.07f, 0.71f - 0.1f * k), k == 0 ? 0.024f : 0.017f, 0.002f), ivory, false);
            o.Tongue = Node("tongue", o.Jaw);
            o.Tongue.localPosition = new Vector3(0, 0.025f, 0.35f);
            var red = Plain("jungle_tongue", new Color(0.62f, 0.02f, 0.08f), 0.6f);
            RockMesh.Put(o.Tongue, "tongue", Limb_(Vector3.zero, new Vector3(0, 0.02f, 0.6f), 0.03f, 0.018f), red, false);
            foreach (float s in new[] { -1f, 1f })
                RockMesh.Put(o.Tongue, "fork", Limb_(new Vector3(0, 0.02f, 0.59f), new Vector3(s * 0.09f, 0.06f, 0.8f), 0.017f, 0.002f), red, false);
        }

        static Mesh Limb_(Vector3 a, Vector3 b, float ra, float rb)
        {
            var m = new RockMesh();
            var d = (b - a).normalized;
            var x = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var y = Vector3.Cross(d, x);
            const int N = 9;
            for (int k = 0; k <= N; k++)
            {
                float t = k * Mathf.PI * 2f / N;
                var o = x * Mathf.Cos(t) + y * Mathf.Sin(t);
                m.Vertex(a + o * ra, o, new Vector2(0.5f, 0f), 1f);
                m.Vertex(b + o * rb, o, new Vector2(0.5f, 0.1f), 1f);
            }
            for (int k = 0; k < N; k++)
            {
                m.Index(k * 2, k * 2 + 1, k * 2 + 3);
                m.Index(k * 2, k * 2 + 3, k * 2 + 2);
            }
            return m.ToMesh("limb");
        }

        // ------------------------------------------------------------------ the skin

        /// <summary>Rows of overlapping scales, each lit at its tip; a chain of diamonds down the back, spots along the sides, broad plates
        /// under the belly. u = round it (0.5 its back), v = along.</summary>
        static Material SkinMat(string name, Color low, Color side, Color mark, Color edge, Color belly)
        {
            const int N = 1024, Across = 40, Along_ = 32;
            var sheet = new Pics.Sheet<Color>(N * N, px =>
            {
                Pics.Rows(N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N, v = (y + 0.5f) / N, d = Mathf.Abs(u - 0.5f) * 2f;
                        Color c;
                        if (d > 0.77f)
                        {   // (plates)
                            float f = Mathf.Repeat(v * 22f, 1f);
                            c = belly * (0.66f + 0.38f * f) * (f < 0.1f ? 0.62f : 1f) * (1f - 0.3f * Mathf.Clamp01((0.82f - d) / 0.05f));
                        }
                        else
                        {
                            // which scale: staggered rows of pointed ovals, the next row lying over the last
                            float fy = v * Along_, best = -1f, su = 0f, sv = 0f, lit = 0f;
                            for (int r = 1; r >= -1 && best < 0f; r--)
                            {
                                int row = Mathf.FloorToInt(fy) + r;
                                float oy = fy - row, ox = u * Across - (((row % 2) + 2) % 2) * 0.5f, cx = Mathf.Round(ox), dx = ox - cx;
                                float half = 0.56f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(oy - 0.35f) / 1.0f, 2.2f)));
                                if (oy < -0.35f || oy > 1.32f || Mathf.Abs(dx) > half)
                                    continue;
                                best = 1f;
                                su = (cx + (((row % 2) + 2) % 2) * 0.5f) / Across;
                                sv = (row + 0.5f) / Along_;
                                float rim = Mathf.Min((half - Mathf.Abs(dx)) * 5f, (1.32f - oy) * 3f);
                                lit = Mathf.Clamp01(0.35f + 0.65f * Mathf.Clamp01(rim)) * (0.72f + 0.42f * Mathf.Clamp01(oy)) + (Mathf.Abs(dx) < 0.07f ? 0.12f : 0f);
                            }
                            if (best < 0f) { su = u; sv = v; lit = 0.3f; }
                            float sd = Mathf.Abs(su - 0.5f) * 2f, w = Mathf.Abs(Mathf.Repeat(sv * 2f, 1f) - 0.5f) * 2f;   // (two diamonds to the picture)
                            float k = sd / 0.4f + w * 0.92f, spot = Mathf.Sqrt(Mathf.Pow((sd - 0.58f) / 0.1f, 2f) + Mathf.Pow((Mathf.Abs(Mathf.Repeat(sv * 2f + 0.5f, 1f) - 0.5f)) / 0.17f, 2f));
                            c = Color.Lerp(side, low, Mathf.Clamp01(1f - sd * 1.1f));
                            if (k < 0.42f) c = Color.Lerp(mark, side, 0.45f);
                            else if (k < 0.86f) c = mark;
                            else if (k < 1.08f) c = edge;
                            else if (spot < 0.62f) c = mark;
                            else if (spot < 1.05f) c = edge;
                            c *= lit * (0.9f + 0.2f * Hs((int)(su * 97f), (int)(sv * 61f), 7181));
                        }
                        c.a = 1f;
                        px[y * N + x] = c;
                    }
                });
            });
            var m = Plain("snake_" + name, Color.white, 0.52f);
            m.SetTexture("_BaseMap", Picture_("snake_" + name, N, N, sheet));
            return m;
        }

        // ------------------------------------------------------------------ every frame

        readonly List<Vector3> _line = new List<Vector3>();

        void SnakeFrame(double t, float now)
        {
            foreach (var o in _snakes)
            {
                bool seen = o.BodyR!.isVisible || o.NeckR!.isVisible;
                float lift = o.Arch.Length > 0 ? 2.4f * _flood : 0f;
                if (o.BodyR.isVisible)
                    o.Body.Skin(i => 1f + 0.028f * Mathf.Sin(now * 1.5f - o.Body.S[i] * 0.16f), lift > 0.01f ? i => o.Arch[i] * lift * (1f + 0.12f * Mathf.Sin(now * 5f + i * 0.05f)) : (Func<int, float>?)null);
                Vector3 e = o.Body.At[o.Body.At.Count - 1], before = o.Body.At[o.Body.At.Count - 3], up = o.Body.Up[o.Body.Up.Count - 1];
                Vector3 at, way;
                float gape, flick;
                var d = o.H.A == o.H.B ? o.H.Dir : Vec2.Normalize(o.H.B - o.H.A);
                if (o.H.Strike)
                {
                    var k = JungleMotion.Strike(o.H, t);
                    float idle = (float)(1.0 - k.Low) * (1f - (float)k.Rear);
                    // its nose, against the hazard's box; then up and back while it isn't striking
                    var nose = o.H.Pos(t) + o.H.Dir * (float)o.H.HalfL;
                    float back = Mathf.Lerp(Mathf.Lerp(o.RestBack, o.RearBack, (float)k.Rear), 0f, (float)k.Low), high = Mathf.Lerp(Mathf.Lerp(o.RestUp, o.RearUp, (float)k.Rear), o.Low, (float)k.Low);
                    var n = new Vec2(-d.Y, d.X);
                    var p = nose - d * back + n * (idle * 1.3f * Mathf.Sin(now * 0.55f + o.Seed));
                    float pitch = Mathf.Lerp(Mathf.Lerp(16f + 5f * Mathf.Sin(now * 0.8f), -6f, (float)k.Rear), 4f, (float)k.Low), yaw = idle * 24f * Mathf.Sin(now * 0.4f + 1f + o.Seed);
                    var q = Along(d) * Quaternion.Euler(pitch, yaw, 0);
                    way = q * Vector3.forward;
                    at = U(p, high + idle * 0.4 * Math.Sin(now * 0.9)) - way * o.HeadL;
                    o.Head.localRotation = q * Quaternion.Euler(0, 0, (float)k.Rear * 5f * Mathf.Sin(now * (Calm.On ? 3f : 23f)));
                    gape = Mathf.Max((float)k.Gape, 0.5f * _flood);
                    flick = idle;
                }
                else
                {   // it swings from its branch
                    var mid = Vec2.Lerp(o.H.A, o.H.B, 0.5f);
                    double f = ManorMotion.Out(o.H, t, 1.1, 1.0);
                    var p = o.H.Pos(t);
                    var rest = Vec2.Lerp(mid, o.H.A, 0.75f);
                    var head = Vector3.Lerp(U(rest, 7.2 + 0.4 * Math.Sin(now * 0.7)), U(p, o.Low), (float)f);
                    double v = Vec2.Dot(o.H.Pos(t + 0.02) - o.H.Pos(t - 0.02), d);
                    float lean = Mathf.Clamp((float)v * 260f, -46f, 46f);
                    var q = Along(new Vec2(-d.Y, d.X)) * Quaternion.Euler(Mathf.Lerp(38f, 22f, (float)f), 0, 0);
                    q = Quaternion.AngleAxis(lean * (float)f, U(new Vec2(-d.Y, d.X)) - U(Vec2.Zero)) * q;
                    way = q * Vector3.forward;
                    at = head - way * o.HeadL * 0.5f;
                    o.Head.localRotation = q;
                    gape = (float)f;
                    flick = 1f - gape;
                }
                o.Head.localPosition = at;
                o.Jaw.localRotation = Quaternion.Euler(4f + 46f * gape, 0, 0);
                float lick = Mathf.Clamp01(Mathf.Sin(now * 1.1f + o.Seed * 3f) * 4f - 2.4f) * flick;
                o.Tongue.localScale = new Vector3(1f, 1f, Mathf.Max(0.05f, Mathf.Max(lick, 0.7f * gape)));
                o.Tongue.localRotation = Quaternion.Euler(12f * Mathf.Sin(now * (Calm.On ? 9f : 31f)) * lick - 10f * gape, 0, 0);
                if (!seen)
                    continue;
                // the neck: from the body's end round to the head's, thick all the way
                Vector3 t0 = (e - before).normalized, t1 = way;
                float len = Vector3.Distance(e, at) * (o.H.Strike ? 1.15f : 0.9f);
                _line.Clear();
                const int Rings = 30;
                for (int i = 0; i <= Rings; i++)
                {
                    float u = (float)i / Rings, u2 = u * u, u3 = u2 * u;
                    _line.Add(e * (2f * u3 - 3f * u2 + 1f) + t0 * (len * (u3 - 2f * u2 + u)) + at * (-2f * u3 + 3f * u2) + t1 * (len * (u3 - u2)));
                }
                float r0 = o.Body.R[o.Body.R.Count - 1], s0 = o.Body.S[o.Body.S.Count - 1], total = 0f;
                for (int i = 0; i < Rings; i++)
                    total += Vector3.Distance(_line[i], _line[i + 1]);
                o.Neck.Lay(_line, up, s => Mathf.Lerp(r0, o.R * 0.97f, Mathf.Clamp01((s - s0) / Mathf.Max(0.1f, total))), s0);
                o.Neck.Skin(i => 1f + 0.028f * Mathf.Sin(now * 1.5f - o.Neck.S[i] * 0.16f));
            }
        }
    }
}
