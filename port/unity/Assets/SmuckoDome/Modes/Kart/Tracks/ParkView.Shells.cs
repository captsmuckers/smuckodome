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
    /// <summary>What the road goes through: the hollow redwood, the bear's cave, the covered bridge (Core's shells). First what's solid of
    /// them, on every peer: walls where Core has them, a ceiling at its height or over it. Then their looks.</summary>
    public sealed partial class ParkView
    {
        KartShell Shell(string id) => T.Shells.Find(s => s.Id == id)!;

        /// <summary>A shell's middle and which way the road goes there.</summary>
        (Vec2 C, Vec2 D) Middle(KartShell sh)
        {
            double s = (sh.S0 + sh.S1) * 0.5;
            return (T.AtLap(s), Going(s));
        }

        static Matrix4x4 Frame(Vec2 c, double y, Vec2 d) => Matrix4x4.TRS(U(c, y), Along(d), Vector3.one);

        const float TrunkR = 15.2f, TrunkTop = 66f;

        void Shells()
        {
            // the redwood: each side of the trunk in slices that follow its round
            var sh = Shell("redwood");
            var (c, d) = Middle(sh);
            var r = new Vec2(-d.Y, d.X);
            double y0 = Lie(c), yaw = YawDeg(d);
            const int Slices = 7;
            for (int k = 0; k < Slices; k++)
            {
                double a = -12.0 + 24.0 * (k + 0.5) / Slices, outer = Math.Sqrt(TrunkR * TrunkR - a * a), wide = Math.Max(0.8, outer - sh.HalfW);
                foreach (double side in new[] { -1.0, 1.0 })
                    Collider(V3(wide, sh.High + 5.0, 24.0 / Slices + 0.05), W3(c + r * (float)(side * (sh.HalfW + wide * 0.5)) + d * (float)a, y0 + sh.High * 0.5 - 1.0), yaw);
            }
            Collider(V3(sh.HalfW * 2.0 + 1.0, 1.5, 23.0), W3(c, y0 + sh.High + 1.95), yaw);
            Claim(c, 19.5);
            // the cave
            sh = Shell("cave");
            var (left, right) = T.ShellWalls(sh);
            foreach (var (wall, side) in new[] { (left, -1f), (right, 1f) })
                for (int i = 0; i < wall.Count - 1; i++)
                {
                    Vec2 a = wall[i], b = wall[i + 1], w = Vec2.Normalize(b - a), o = new Vec2(-w.Y, w.X) * side;
                    int n = Math.Max(1, (int)Math.Ceiling(Vec2.Distance(a, b) / 7.0));
                    for (int k = 0; k < n; k++)
                    {
                        Vec2 p = Vec2.Lerp(a, b, (float)k / n), q = Vec2.Lerp(a, b, (k + 1f) / n), m = (p + q) * 0.5f;
                        double lo = Math.Min(Lie(p), Lie(q)) - 2.0, hi = Math.Max(Lie(p), Lie(q)) + sh.High + 2.2;
                        Collider(V3(2.0, hi - lo, Vec2.Distance(p, q) + 0.6), W3(m + o * 1.0f, (lo + hi) * 0.5), YawDeg(q - p));
                    }
                }
            for (double s = sh.S0; s < sh.S1; s += 5.0)
            {
                double e = Math.Min(sh.S1, s + 5.0);
                Vec2 p = T.AtLap(s), q = T.AtLap(e);
                Collider(V3(23.0, 1.2, Vec2.Distance(p, q) + 2.5), W3((p + q) * 0.5f, Math.Max(Lie(p), Lie(q)) + sh.High + 1.5), YawDeg(q - p));
            }
            for (double s = sh.S0; s <= sh.S1; s += 4.0)
                Claim(T.AtLap(s), 24.0);
            // the bridge
            sh = Shell("bridge");
            (c, d) = Middle(sh);
            r = new Vec2(-d.Y, d.X);
            y0 = Lie(c);
            yaw = YawDeg(d);
            double len = sh.S1 - sh.S0;
            foreach (double side in new[] { -1.0, 1.0 })
                Collider(V3(0.8, sh.High + 3.0, len), W3(c + r * (float)(side * (sh.HalfW + 0.4)), y0 + sh.High * 0.5 - 1.0), yaw);
            Collider(V3(sh.HalfW * 2.0 + 1.6, 0.8, len), W3(c, y0 + sh.High + 0.5), yaw);
            Claim(c, 15.0);
        }

        void ShellLooks()
        {
            Redwood();
            Cave();
            CoveredBridge();
        }

        // ------------------------------------------------------------------ the hollow redwood

        void Redwood()
        {
            var sh = Shell("redwood");
            var (c, d) = Middle(sh);
            double y0 = Lie(c);
            var at = Frame(c, y0, d);
            var m = new WildMesh { At = at };
            float half = (float)sh.HalfW, spring = 7f, high = (float)sh.High;
            float Arch(float x) => spring + (high - spring) * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (half * half)));
            // (its foot spreads, its bark is fluted, it narrows as it goes up)
            float R(float a, float y)
            {
                float foot = Mathf.Clamp01(1f - y / 9f), up = Mathf.Clamp01((y - 9f) / (TrunkTop - 9f));
                return TrunkR * (1f + 0.17f * foot * foot - 0.3f * up) * (1f + (0.02f + 0.028f * foot) * Mathf.Sin(a * 17f + 0.05f * y) + 0.014f * Mathf.Sin(a * 41f + 2f));
            }
            Vector3 P(float a, float y) => new Vector3(Mathf.Sin(a) * R(a, y), y, Mathf.Cos(a) * R(a, y));
            float Sh(float a, float y) => 0.16f + 0.6f * Mathf.Clamp01(y / 40f) + 0.2f * Mathf.Sin(a * 17f + 0.05f * y);
            // the two solid sides, from the ground up
            const int Na = 34, Ny = 16;
            float Row(int j) => j == 0 ? -4f : TrunkTop * Mathf.Pow((float)j / Ny, 1.35f);
            float Lip(float y) => Mathf.Asin(half / (TrunkR * (1f + 0.17f * Mathf.Pow(Mathf.Clamp01(1f - y / 9f), 2f) - 0.3f * Mathf.Clamp01((y - 9f) / (TrunkTop - 9f)))));
            foreach (float side in new[] { 0f, Mathf.PI })
                for (int j = 0; j < Ny; j++)
                    for (int i = 0; i < Na; i++)
                    {
                        Vector3 Q(int ii, int jj, out float s) { float y = Row(jj), l = Lip(Mathf.Max(0f, y)), a = side + Mathf.Lerp(l, Mathf.PI - l, (float)ii / Na); s = Sh(a, y); return P(a, y); }
                        Vector3 q0 = Q(i, j, out float s0), q1 = Q(i + 1, j, out float s1), q2 = Q(i + 1, j + 1, out float s2), q3 = Q(i, j + 1, out float s3);
                        Vector3 n0 = new Vector3(q0.x, 0, q0.z), n1 = new Vector3(q1.x, 0, q1.z);
                        int v = m.Vertex(q0, n0, S.Redwood, i, s0);
                        m.Vertex(q1, n1, S.Redwood, i + 1, s1); m.Vertex(q2, n1, S.Redwood, i + 1, s2); m.Vertex(q3, n0, S.Redwood, i, s3);
                        m.Index(v, v + 1, v + 2); m.Index(v, v + 2, v + 3);
                    }
            // over each mouth
            const int Nx = 18, Nu = 12;
            foreach (float z in new[] { 1f, -1f })
                for (int i = 0; i < Nx; i++)
                    for (int j = 0; j < Nu; j++)
                    {
                        Vector3 Q(int ii, int jj, out float s)
                        {
                            float x = half * Mathf.Sin((ii / (float)Nx - 0.5f) * Mathf.PI), y = Mathf.Lerp(Arch(x), TrunkTop, Mathf.Pow((float)jj / Nu, 1.35f));
                            float l = Lip(y), a = (z > 0 ? 0f : Mathf.PI) + z * Mathf.Asin(Mathf.Clamp(x / half * Mathf.Sin(l), -1f, 1f));
                            s = Sh(a, y);
                            return P(a, y);
                        }
                        Vector3 q0 = Q(i, j, out float s0), q1 = Q(i + 1, j, out float s1), q2 = Q(i + 1, j + 1, out float s2), q3 = Q(i, j + 1, out float s3);
                        Vector3 n0 = new Vector3(q0.x, 0, q0.z), n1 = new Vector3(q1.x, 0, q1.z);
                        int v = m.Vertex(q0, n0, S.Redwood, i, s0);
                        m.Vertex(q1, n1, S.Redwood, i + 1, s1); m.Vertex(q2, n1, S.Redwood, i + 1, s2); m.Vertex(q3, n0, S.Redwood, i, s3);
                        m.Index(v, v + 1, v + 2); m.Index(v, v + 2, v + 3);
                    }
            // the passage: heartwood, its grain running up and over
            var path = new List<Vector2> { new Vector2(-half - 0.05f, -1f), new Vector2(-half - 0.05f, spring * 0.5f) };
            for (int i = 0; i <= Nx; i++)
            {
                float x = half * Mathf.Sin((i / (float)Nx - 0.5f) * Mathf.PI);
                path.Add(new Vector2(x, Arch(x)));
            }
            path.Add(new Vector2(half + 0.05f, spring * 0.5f));
            path.Add(new Vector2(half + 0.05f, -1f));
            const int Nz = 9;
            for (int i = 0; i < path.Count - 1; i++)
                for (int k = 0; k < Nz; k++)
                {
                    Vector3 Q(Vector2 p, int kk)
                    {
                        float y = Mathf.Max(0f, p.y), z = Mathf.Sqrt(Mathf.Max(1f, Mathf.Pow(R(0.6f, y), 2f) - p.x * p.x)) + 0.25f, f = kk / (float)Nz * 2f - 1f;
                        float dent = 0.35f * RockMesh.Hash(i, kk, 9201) * (kk > 0 && kk < Nz ? 1f : 0f);
                        var o = new Vector2(p.x, Mathf.Max(0f, p.y - spring)).normalized;
                        return new Vector3(p.x + o.x * dent, p.y + o.y * dent, f * z);
                    }
                    var mid = new Vector3(0, spring, 0);
                    Vector3 a = Q(path[i], k), b = Q(path[i], k + 1), e = Q(path[i + 1], k + 1), g = Q(path[i + 1], k);
                    float tone = 0.4f + 0.12f * RockMesh.Hash(i, 0, 9202) - 0.01f * path[i].y;
                    m.Quad(a, g, e, b, new Vector3(-(path[i].x + path[i + 1].x), 0.01f + (path[i].y > spring + 0.1f ? -8f : 0f), 0), S.Plank, tone, tone + 0.03f, i, i + 1f);
                }
            // the lips of the two mouths: a thick roll of bark
            foreach (float z in new[] { 1f, -1f })
                for (int i = 0; i < path.Count - 1; i++)
                {
                    Vector3 Q(Vector2 p) { float y = Mathf.Max(0f, p.y); return new Vector3(p.x * 1.05f, p.y + 0.35f, z * (Mathf.Sqrt(Mathf.Max(1f, Mathf.Pow(R(0.6f, y), 2f) - p.x * p.x)) - 0.05f)); }
                    m.Limb(Q(path[i]), Q(path[i + 1]), 0.55f, 0.55f, S.Redwood, 7, i, 0.2f, false, 0.45f, 0.6f);
                }
            m.Commit(Root, "hollow redwood");
            // its crown, far up: boughs as big as trees
            var top = new WildMesh { At = at };
            top.Limb(new Vector3(0, TrunkTop - 1f, 0), new Vector3(2f, TrunkTop + 26f, 1f), TrunkR * 0.71f, 1.6f, S.Redwood, 14, 5, 0.12f, false, 0.6f, 0.9f);
            for (int k = 0; k < 26; k++)
            {
                float f = k / 25f, a = k * 2.4f, y = 35f + 58f * f, l = Mathf.Lerp(12.5f, 5f, f);
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float rr = TrunkR * (1f - 0.3f * Mathf.Clamp01((y - 9f) / (TrunkTop - 9f))) * (y > TrunkTop ? Mathf.Lerp(1f, 0.2f, (y - TrunkTop) / 26f) : 1f);
                top.Limb(new Vector3(0, y - 3f, 0) + o * rr * 0.8f, new Vector3(0, y + 1f, 0) + o * (rr + l * 0.7f), 1.5f - f, 0.5f, S.Redwood, 7, k, 0.1f, false, 0.3f, 0.6f);
                top.Blob(new Vector3(0, y + 1f, 0) + o * (rr + l * 0.55f), new Vector3(l, l * 0.55f, l), k % 5 == 4 ? S.Olive : S.Fir, 40 + k, 0.3f, 0f, 0.7f + 0.3f * f, new Vector3(0, y - 8f, 0), 10, 6);
            }
            top.Commit(Root, "redwood crown");
            // shelves of fungus up its sides, roots, lanterns inside
            var bits = new WildMesh { At = at };
            for (int k = 0; k < 26; k++)
            {
                float a = 0.72f + 1.7f * RockMesh.Hash(k, 1, 9203) + (k % 2) * Mathf.PI, y = 2f + 13f * RockMesh.Hash(k, 2, 9203), w = 0.7f + 0.9f * RockMesh.Hash(k, 3, 9203);
                bits.Blob(P(a, y), new Vector3(w, w * 0.24f, w), k % 3 == 0 ? S.Orange : S.Tan, k, 0.12f, 0.1f, 1f, null, 9, 4);
            }
            for (int k = 0; k < 14; k++)
            {
                float a = 0.75f + 1.65f * (k / 2 / 6f) + (k % 2) * Mathf.PI;
                var o = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                bits.Limb(o * 14.5f + Vector3.up * 3.2f, o * (20f + 2f * RockMesh.Hash(k, 4, 9203)) + Vector3.down * 0.8f, 1.5f, 0.45f, S.Redwood, 7, k, 0.25f, false, 0.45f, 0.3f);
            }
            bits.Commit(Root, "redwood bits");
            foreach (float x in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                    Lantern(c + new Vec2(-d.Y, d.X) * (x * (half - 0.45f)) + d * (-7f + 7f * k), y0 + 5.2, k == 1, 17.0, 30.0);
        }

        Material? _lampM;

        /// <summary>A ranger's lantern hung at height y (lit: with a light of its own).</summary>
        void Lantern(Vec2 p, double y, bool lit, double range = 14.0, double energy = 20.0)
        {
            _lampM ??= Mats.Glowing(new Color(1f, 0.72f, 0.35f), new Color(3.2f, 1.9f, 0.75f), "park_lamp");
            RockMesh.Put(Root, "lantern", _ball ??= RockMesh.Ball(1, 0f, true), _lampM, false)!.transform.localPosition = U(p, y);
            var g = Root.GetChild(Root.childCount - 1);
            g.localScale = new Vector3(0.17f, 0.24f, 0.17f);
            new ToyMesh { At = Matrix4x4.Translate(U(p, y)) }.Box(new Vector3(0, 0.29f, 0), new Vector3(0.36f, 0.08f, 0.36f), ToyMesh.C.Dark).Box(new Vector3(0, -0.27f, 0), new Vector3(0.34f, 0.08f, 0.34f), ToyMesh.C.Dark)
                .Rod(new Vector3(0, 0.3f, 0), new Vector3(0, 0.75f, 0), 0.02f, ToyMesh.C.Dark, 4).Put(Root, "lantern frame", false);
            if (lit)
                Light(W3(p, y - 0.5), Col(1.0, 0.68, 0.36), range, energy);
        }

        Mesh? _ball;

        // ------------------------------------------------------------------ the bear's cave

        void Cave()
        {
            var sh = Shell("cave");
            const int Nq = 16;
            int n = (int)Math.Ceiling((sh.S1 - sh.S0) / 2.6);
            Vec2 Dir_(double s) => Vec2.Normalize(T.AtLap(s + 8.0) - T.AtLap(s - 8.0));
            float Sq(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
            // a point of the inside (rock always outside Core's walls and over its height), and of the hill outside
            Vector3 In(int i, int q)
            {
                double s = sh.S0 + (sh.S1 - sh.S0) * i / n;
                var d = Dir_(s);
                float a = Mathf.PI * q / Nq, rough = RockMesh.Hash(i, q, 9211);
                float lat = -Sq(Mathf.Cos(a), 0.55f) * (float)(sh.HalfW + 0.5 + 1.5 * rough), y = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.62f) * (float)(sh.High + 0.6 + 2.2 * rough);
                var c = T.AtLap(s);
                var p = c + new Vec2(-d.Y, d.X) * lat;
                return U(p, (q == 0 || q == Nq ? Lie(p) - 1.0 : Lie(c)) + y);
            }
            Vector3 Out(int i, int q)
            {
                double s = sh.S0 + (sh.S1 - sh.S0) * i / n;
                var d = Dir_(s);
                float a = Mathf.PI * q / Nq, rough = RockMesh.Hash(i / 2, q, 9212), ends = Mathf.Min(1f, Mathf.Min(i, n - i) * 0.34f);
                float lat = -Sq(Mathf.Cos(a), 0.75f) * (15.5f + 4.5f * ends + 3.5f * rough), y = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.8f) * (20.5f + 4f * ends + 4.5f * rough);
                var c = T.AtLap(s) + d * ((RockMesh.Hash(i, q, 9213) - 0.5f) * 1.6f);
                var p = c + new Vec2(-d.Y, d.X) * lat;
                return U(p, (q == 0 || q == Nq ? High(p) - 2.0 : Lie(T.AtLap(s))) + y);
            }
            var inside = new WildMesh();
            var hill = new WildMesh();
            for (int i = 0; i < n; i++)
            {
                var core = L(T.AtLap(sh.S0 + (sh.S1 - sh.S0) * (i + 0.5) / n), 6.0);
                for (int q = 0; q < Nq; q++)
                {
                    Vector3 a = In(i, q), b = In(i + 1, q), e = In(i + 1, q + 1), g = In(i, q + 1);
                    float t = 0.16f + 0.3f * RockMesh.Hash(i, q, 9214);
                    inside.Quad(a, b, e, g, core - (a + e) * 0.5f, S.Rock, t, t + 0.2f, RockMesh.Hash(i, q, 1), RockMesh.Hash(i, q, 1) + 1.3f);
                    a = Out(i, q); b = Out(i + 1, q); e = Out(i + 1, q + 1); g = Out(i, q + 1);
                    bool top = q > 4 && q < Nq - 5;
                    t = top ? 0.5f : 0.2f + 0.04f * Mathf.Min(q, Nq - 1 - q);
                    hill.Quad(a, b, e, g, (a + e) * 0.5f - core, top && RockMesh.Hash(i, q, 9215) < 0.75f ? S.Straw : (i + q) % 5 == 0 ? S.Rock : S.Tan, t, t + 0.3f + 0.15f * RockMesh.Hash(i, q, 9216), RockMesh.Hash(i, q, 2), RockMesh.Hash(i, q, 2) + 1.7f);
                }
            }
            foreach (int i in new[] { 0, n })
            {   // the mouths: the rock's thickness, then crags leaning round it
                double s = i == 0 ? sh.S0 : sh.S1;
                var d = Dir_(s) * (i == 0 ? -1f : 1f);
                var o = U(d) - U(Vec2.Zero);
                for (int q = 0; q < Nq; q++)
                    hill.Quad(In(i, q), In(i, q + 1), Out(i, q + 1), Out(i, q), o, S.Tan, 0.25f, 0.6f, 0f, 2f);
                var c = T.AtLap(s);
                var r = new Vec2(-d.Y, d.X);
                foreach (float side in new[] { -1f, 1f })
                    for (int k = 0; k < 4; k++)
                    {
                        var p = c + r * (side * (12.4f + 3.3f * k)) + d * (1.0f - 0.8f * k);
                        hill.Crag(L(p), 2.6f, 2.3f, 13f - 2.6f * k + 3f * RockMesh.Hash(k, i, 9217), 30f * k, k + i + (int)side + 9220, S.Tan, 7, 0.55f, 0.1f, 0.8f);
                    }
                for (int q = 5; q <= 11; q++)   // (teeth hanging in the mouth)
                {
                    var p = In(i, q);
                    inside.Limb(p + Vector3.up * 0.8f - o * 1.2f, p + Vector3.down * (1.2f + 1.4f * RockMesh.Hash(q, i, 9218)) - o * 1.2f, 0.75f, 0.04f, S.Rock, 6, q, 0.2f, false, 0.4f, 0.8f);
                }
            }
            for (int k = 0; k < 40; k++)
            {   // stalactites all along
                int i = 1 + (int)(RockMesh.Hash(k, 1, 9219) * (n - 1.01f)), q = 5 + k % 7;
                var p = In(i, q);
                inside.Limb(p + Vector3.up * 0.6f, p + Vector3.down * (0.9f + 2.4f * RockMesh.Hash(k, 2, 9219)), 0.5f, 0.03f, S.Rock, 6, k, 0.2f, false, 0.25f, 0.7f);
            }
            for (int k = 0; k < 26; k++)
            {   // boulders and bones along the foot of the walls
                double s = sh.S0 + 2.0 + (sh.S1 - sh.S0 - 4.0) * RockMesh.Hash(k, 3, 9219);
                float side = k % 2 == 0 ? -1f : 1f;
                var d = Going(s);
                var p = T.AtLap(s) + new Vec2(-d.Y, d.X) * (side * (8.8f + 0.7f * RockMesh.Hash(k, 4, 9219)));
                if (RoadDist(p) < 8.2)
                    continue;
                inside.Crag(L(p), 0.7f, 0.8f, 0.7f + 1.3f * RockMesh.Hash(k, 5, 9219), k * 40f, k, S.Rock, 6, 0.6f, 0.15f, 0.55f);
            }
            inside.Commit(Root, "cave", false);
            hill.Commit(Root, "cave hill");
            // light: lanterns the rangers left, and glowing toadstools
            var glow = new RockMesh();
            var stems = new WildMesh();
            for (int k = 0; k < 46; k++)
            {
                double s = sh.S0 + 5.0 + (sh.S1 - sh.S0 - 10.0) * ((k / 5) + 0.25 * RockMesh.Hash(k, 6, 9219)) / 9.4;
                float side = k / 5 % 2 == 0 ? -1f : 1f, h = 0.35f + 0.75f * RockMesh.Hash(k, 7, 9219);
                var d = Going(s);
                var p = T.AtLap(s) + new Vec2(-d.Y, d.X) * (side * (8.1f + 1.1f * RockMesh.Hash(k, 8, 9219))) + d * ((k % 5 - 2) * 0.55f);
                if (RoadDist(p) < 7.9)
                    continue;
                stems.Limb(L(p), L(p, h), 0.07f, 0.05f, S.Birch, 5);
                glow.Blob(L(p, h), h * 0.42f);
                if (k % 5 == 2)
                    Light(W3(p, Lie(p) + 1.6), Col(0.2, 0.85, 0.8), 16.0, 22.0);
            }
            stems.Commit(Root, "toadstools", false);
            glow.Commit(Root, "toadstool caps", Mats.Glowing(new Color(0.1f, 0.5f, 0.5f), new Color(0.15f, 1.5f, 1.35f), "park_toadstool"), false);
            for (double s = sh.S0 + 6.0; s < sh.S1 - 3.0; s += 9.5)
            {
                var d = Going(s);
                Lantern(T.AtLap(s) + new Vec2(-d.Y, d.X) * 8.6f, Lie(T.AtLap(s)) + 4.8, true, 24.0, 60.0);
            }
        }

        // ------------------------------------------------------------------ the covered bridge

        void CoveredBridge()
        {
            var sh = Shell("bridge");
            var (c, d) = Middle(sh);
            double y0 = Lie(c);
            float len = (float)(sh.S1 - sh.S0), hl = len * 0.5f, w = (float)sh.HalfW, eave = 7.6f, ridge = 12.6f, over = 1.2f;
            var m = new WildMesh { At = Frame(c, y0, d) };
            const int Bays = 4;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (w + 0.4f);
                // red boards below, a long gap to look out of, red boards over it
                int n = (int)(len / 0.62f);
                for (int k = 0; k < n; k++)
                {
                    float z = -hl + (k + 0.5f) * len / n, tone = 0.42f + 0.3f * RockMesh.Hash(k, (int)side + 2, 9231), lo = -0.35f - 0.25f * RockMesh.Hash(k, (int)side + 4, 9231);
                    m.Box(new Vector3(x + side * 0.3f, (lo + 2.1f) * 0.5f, z), new Vector3(0.14f, 2.1f - lo, len / n - 0.05f), S.Paint, null, tone);
                    m.Box(new Vector3(x + side * 0.3f, (5.4f + eave) * 0.5f, z), new Vector3(0.14f, eave - 5.4f, len / n - 0.05f), S.Paint, null, tone);
                }
                foreach (float y in new[] { 2.1f, 5.4f, eave })
                    m.Box(new Vector3(x + side * 0.05f, y, 0), new Vector3(0.5f, 0.32f, len + 0.4f), y == eave ? S.Plank : S.Trim, null, 0.55f);
                for (int k = 0; k <= Bays; k++)
                    m.Box(new Vector3(x - side * 0.05f, eave * 0.5f, -hl + len * k / Bays), new Vector3(0.45f, eave, 0.45f), S.Plank, null, 0.5f);
                for (int k = 0; k < Bays; k++)
                {   // the trusses: a cross a bay
                    float z0 = -hl + len * k / Bays, z1 = -hl + len * (k + 1) / Bays;
                    m.Limb(new Vector3(x, 0.3f, z0), new Vector3(x, eave - 0.3f, z1), 0.17f, 0.17f, S.Plank, 4, 0, 0, false, 0.4f, 0.6f).Limb(new Vector3(x, 0.3f, z1), new Vector3(x, eave - 0.3f, z0), 0.17f, 0.17f, S.Plank, 4, 0, 0, false, 0.4f, 0.6f);
                }
                // the roof: shingles in courses, its boards from below
                float ex = side * (w + 1.9f), slope = ridge - eave + 0.75f;
                const int Rows = 12;
                for (int k = 0; k < Rows; k++)
                {
                    float f0 = (float)k / Rows, f1 = (k + 1.25f) / Rows, step = 0.09f;
                    Vector3 Q(float f, float z, float up) => new Vector3(Mathf.Lerp(ex, 0f, Mathf.Min(1f, f)), eave - 0.75f + slope * Mathf.Min(1f, f) + up, z);
                    int nz = 16;
                    for (int q = 0; q < nz; q++)
                    {
                        float z0 = -hl - over + (len + 2f * over) * q / nz, z1 = z0 + (len + 2f * over) / nz, tone = 0.3f + 0.4f * RockMesh.Hash(k * 2 + (side > 0 ? 1 : 0), q, 9232), ragged = 0.03f * RockMesh.Hash(k, q, 9233);
                        m.Quad(Q(f0 - ragged, z0, 0.16f + step), Q(f0 - ragged, z1, 0.16f + step), Q(f1, z1, 0.16f), Q(f1, z0, 0.16f), new Vector3(side * 0.5f, 1f, 0), RockMesh.Hash(k, q, 9234) < 0.12f ? S.Olive : S.Russet, tone * 0.8f, tone);
                    }
                    m.Quad(Q(f0, -hl - over, 0f), Q(f0, hl + over, 0f), Q(f1, hl + over, 0f), Q(f1, -hl - over, 0f), new Vector3(-side * 0.5f, -1f, 0), S.Plank, 0.18f, 0.34f, 0f, 6f);
                }
                foreach (float z in new[] { -1f, 1f })   // (barge boards)
                    m.Limb(new Vector3(ex, eave - 0.7f, z * (hl + over)), new Vector3(0, ridge + 0.1f, z * (hl + over)), 0.24f, 0.24f, S.Trim, 4, 0, 0, false, 0.5f, 0.8f);
                // the stone it stands on, hiding the bank behind it, and the arch the river goes through
                m.Box(new Vector3(side * (w + 0.6f), -2.0f, 0), new Vector3(1.3f, 3.6f, len + 1.6f), S.Rock, null, 0.45f);
                for (int k = 0; k < 44; k++)
                    m.Box(new Vector3(side * (w + 1.25f), -0.45f - 0.62f * (k % 4), -hl + len * ((k / 4) + 0.5f + 0.25f * (k % 2)) / 11f), new Vector3(0.18f, 0.52f, 1.5f), S.Rock, null, 0.4f + 0.4f * RockMesh.Hash(k, (int)side + 2, 9235));
            }
            // tie beams and king posts
            for (int k = 0; k <= Bays; k++)
            {
                float z = -hl + len * k / Bays;
                m.Box(new Vector3(0, 9.3f, z), new Vector3(w * 1.6f, 0.4f, 0.4f), S.Plank, null, 0.4f).Box(new Vector3(0, 10.9f, z), new Vector3(0.35f, 3.2f, 0.35f), S.Plank, null, 0.45f);
                foreach (float side in new[] { -1f, 1f })
                    m.Limb(new Vector3(side * (w + 0.2f), eave - 1.9f, z), new Vector3(side * w * 0.72f, 9.3f, z), 0.18f, 0.18f, S.Plank, 4, 0, 0, false, 0.4f, 0.5f);
            }
            // the gables: red boards over a white-edged opening, a bison's head on each
            foreach (float z in new[] { -1f, 1f })
            {
                const int N = 26;
                float zz = z * (hl + 0.35f);
                for (int k = 0; k < N; k++)
                {
                    float x0 = -w - 0.6f + (2f * w + 1.2f) * k / N, x1 = x0 + (2f * w + 1.2f) / N - 0.05f, xm = (x0 + x1) * 0.5f;
                    float Roof(float x) => eave - 0.75f + (ridge - eave + 0.75f) * (1f - Mathf.Abs(x) / (w + 1.9f));
                    float Door(float x) => Mathf.Abs(x) > w - 0.5f ? 0f : 5.2f + 4.2f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x) / (w - 0.5f), 2.4f)), 0.6f);
                    float b = Door(xm), tone = 0.45f + 0.3f * RockMesh.Hash(k, (int)z + 3, 9236);
                    if (Mathf.Abs(xm) > w - 0.5f)
                        b = -0.3f;
                    m.Quad(new Vector3(x0, b, zz), new Vector3(x1, b, zz), new Vector3(x1, Roof(x1), zz), new Vector3(x0, Roof(x0), zz), new Vector3(0, 0, z), S.Paint, tone - 0.15f, tone + 0.1f);
                    m.Quad(new Vector3(x0, b, zz - z * 0.12f), new Vector3(x1, b, zz - z * 0.12f), new Vector3(x1, Roof(x1), zz - z * 0.12f), new Vector3(x0, Roof(x0), zz - z * 0.12f), new Vector3(0, 0, -z), S.Plank, 0.2f, 0.35f);
                    if (Mathf.Abs(xm) < w - 0.6f)
                        m.Limb(new Vector3(x0, Door(x0), zz + z * 0.08f), new Vector3(x1 + 0.05f, Door(x1 + 0.05f), zz + z * 0.08f), 0.2f, 0.2f, S.Trim, 5, 0, 0, false, 0.6f, 0.8f);
                }
                foreach (float side in new[] { -1f, 1f })
                    m.Box(new Vector3(side * (w - 0.45f), 2.6f, zz + z * 0.08f), new Vector3(0.36f, 5.4f, 0.32f), S.Trim, null, 0.6f).Box(new Vector3(side * (w + 0.7f), 3.3f, zz + z * 0.08f), new Vector3(0.36f, 7f, 0.32f), S.Trim, null, 0.6f);
            }
            // the deck: planks across, over the road's tar
            int planks = (int)(len / 0.45f);
            for (int k = 0; k < planks; k++)
            {
                float z = -hl + (k + 0.5f) * len / planks, tone = 0.35f + 0.35f * RockMesh.Hash(k, 1, 9237);
                m.Quad(new Vector3(-w - 0.1f, 0.095f, z - 0.2f), new Vector3(w + 0.1f, 0.095f, z - 0.2f), new Vector3(w + 0.1f, 0.095f, z + 0.2f), new Vector3(-w - 0.1f, 0.095f, z + 0.2f), Vector3.up, S.Plank, tone, tone + 0.08f, 0f, 9f);
                m.Quad(new Vector3(-w - 0.1f, 0.086f, z + 0.19f), new Vector3(w + 0.1f, 0.086f, z + 0.19f), new Vector3(w + 0.1f, 0.086f, z + 0.27f), new Vector3(-w - 0.1f, 0.086f, z + 0.27f), Vector3.up, S.Dark, 0.3f, 0.3f);
            }
            m.Commit(Root, "covered bridge");
            // the river's way under it: a dark arch in the stone each side
            var hole = new RockMesh();
            var r = new Vec2(-d.Y, d.X);
            foreach (float side in new[] { -1f, 1f })
            {
                var o = r * side;
                // where the river's middle meets this side
                Vec2 at = c + o * (w + 1.38f);
                double best = 1e9;
                for (float s = -hl; s < hl; s += 0.25f)
                {
                    var p = c + d * s + o * (w + 1.38f);
                    double e = RiverDist(p);
                    if (e < best) { best = e; at = p; }
                }
                for (int k = 0; k < 14; k++)
                {
                    double a0 = Math.PI * k / 14, a1 = Math.PI * (k + 1) / 14;
                    hole.Tri(U(at, -1.6), U(at + d * (float)(Math.Cos(a0) * 3.2), -1.6 + 1.75 * Math.Sin(a0)), U(at + d * (float)(Math.Cos(a1) * 3.2), -1.6 + 1.75 * Math.Sin(a1)), U(o) - U(Vec2.Zero));
                }
            }
            hole.Commit(Root, "culvert", Plain("park_hole", new Color(0.03f, 0.05f, 0.05f), 0f), false);
            foreach (float s in new[] { -6.5f, 0f, 6.5f })
                Lantern(c + d * s, y0 + 8.4, true, 15.0, 22.0);
        }
    }
}
