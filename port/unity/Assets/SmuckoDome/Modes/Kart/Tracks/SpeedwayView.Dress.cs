using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>Round the course: the barriers and catch fences, tyre walls, marshals, camera towers, the tyre arch, the trees, the
    /// hills and the clouds. (The big screen, the balloons and the blimp move: .Live.)</summary>
    public sealed partial class SpeedwayView
    {
        /// <summary>The camera towers: where, and the television camera on each.</summary>
        static readonly Vec2[] Towers = { V(-14, -96), V(56, -146), V(142, -128), V(108, -64), V(112, 8), V(52, 42), V(-16, 66) };
        const float TowerTop = 7.6f;

        void Barriers()
        {
            // the straight's wall under the grandstand: concrete, a catch fence over it
            Collider(V3(0.4, 1.1, 128), V3(-9.35, 0.55, -26));
            PaintMesh? m = Draws ? new PaintMesh() : null;
            if (m != null)
            {
                m.At(U(V(-9.35, -26)), Vector3.right);
                m.Box(new Vector3(0f, 0.55f, 0f), new Vector3(128f, 1.1f, 0.4f), ConcreteC);
                m.Box(new Vector3(0f, 1.13f, 0f), new Vector3(128f, 0.08f, 0.5f), RedC);
                for (int k = 0; k < 20; k++)
                    Sponsor(U(V(-9.35, 34.8 - k * 6.4), 0.55) + Vector3.right * 0.22f, Vector3.right, 5.7f, k * 3 + k / 8);
                Fence(m, V(-9.35, 37.8), V(-9.35, -89.8), V(1, 0));
            }
            Rails(m);
            for (int k = 0; k < 3; k++)
                TyreWall(m, Spot("tyre wall", k));
            m?.Commit(Root, "barriers");
        }

        /// <summary>A catch fence from a to b on 1.1 m walls, its top leaning in toward the road.</summary>
        void Fence(PaintMesh m, Vec2 a, Vec2 b, Vec2 road)
        {
            float len = Vec2.Distance(a, b);
            var d = (b - a) / len;
            var lean = Dir(road);
            int n = Mathf.RoundToInt(len / 4f);
            m.At(Matrix4x4.identity);
            for (int k = 0; k <= n; k++)
            {
                var p = U(a + d * (len * k / n), 1.1);
                m.Bar(p, p + Vector3.up * 2.6f, 0.06f, Steel);
                m.Bar(p + Vector3.up * 2.6f, p + Vector3.up * 3.3f + lean * 0.6f, 0.05f, Steel);
            }
            Vector3 A = U(a, 1.1), B = U(b, 1.1);
            foreach (float y in new[] { 0.9f, 1.8f, 2.6f })
                m.Bar(A + Vector3.up * y, B + Vector3.up * y, 0.02f, Steel, 4);
            var mesh = new RockMesh();
            for (int k = 0; k < n; k++)
            {
                Vector3 p = U(a + d * (len * k / n), 1.1), q = U(a + d * (len * (k + 1) / n), 1.1), up = Vector3.up * 2.6f, tip = Vector3.up * 3.3f + lean * 0.6f;
                mesh.Quad(p, q, q + up, p + up, lean, 1f);
                mesh.Quad(p + up, q + up, q + tip, p + tip, lean, 1f);
            }
            mesh.Commit(Root, "fence", FenceMat(), false);
        }

        static Material? _fence;

        /// <summary>Chain link: a metre of it, thin wires, see-through (it greys out with distance instead of flickering).</summary>
        static Material FenceMat()
        {
            if (_fence != null)
                return _fence;
            _fence = Mats.Unlit(new Color(0.75f, 0.78f, 0.82f, 0.9f), "chain link", true);
            _fence.SetTexture("_BaseMap", Pic("chain link", 256, (x, y) =>
            {
                float u = x / 256f * 8f, v = y / 256f * 8f;
                float a = Mathf.Abs((((u + v) % 1f) + 1f) % 1f - 0.5f), b = Mathf.Abs((((u - v) % 1f) + 1f) % 1f - 0.5f);
                return new Color(1f, 1f, 1f, Mathf.Clamp01((0.075f - Mathf.Min(a, b)) * 30f));
            }));
            return _fence;
        }

        /// <summary>Red and white rails round the outside of the lap (the left: it runs clockwise), 5 m off the road, or behind the
        /// gravel; solid, broken where the tyre walls, the stands and the road itself need the room.</summary>
        void Rails(PaintMesh? m)
        {
            var pts = new List<(Vec2 P, bool Ok)>();
            int n = Wp.Count;
            float hw = (float)W * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = Wp[i], b = Wp[(i + 1) % n], c = Wp[(i + 2) % n];
                Vec2 d = Vec2.Normalize(b - a), e = Vec2.Normalize(c - b), o = -Right(d), o1 = -Right(e);
                float len = Vec2.Distance(a, b);
                for (float s = 1f; s < len - 0.5f; s += 2f)
                    Add(a + d * s, o);
                float turn = Turn(d, e);
                if (turn > 0f)   // (round the outside of a right-hander)
                    for (int k = 0; k < 4; k++)
                        Add(b, Vec2.Normalize(Vec2.Lerp(o, o1, k / 3f)));
            }
            void Add(Vec2 at, Vec2 o)
            {
                foreach (float off in new[] { 5f, 6.5f, 8f, 9.5f, 11f })
                {
                    var p = at + o * (hw + off);
                    bool gravel = false;
                    foreach (var (w, r) in CourtTrack.ScenerySpots)
                        gravel |= w == "gravel" && r.Grow(0.8f).HasPoint(p);
                    if (gravel)
                        continue;
                    bool ok = RoadDist(p) > hw + off - 0.6;
                    foreach (var (w, r) in CourtTrack.ScenerySpots)
                        ok &= w == "gravel" || !r.Grow(1f).HasPoint(p);
                    foreach (var q in CourtTrack.MarshalPosts)
                        ok &= Vec2.Distance(p, q) > 2.2f;
                    foreach (var q in Towers)
                        ok &= Vec2.Distance(p, q) > 3f;
                    ok &= !(p.X < -8f && p.Y > -92f && p.Y < 40f);   // (the grandstand straight has its wall)
                    pts.Add((p, ok));
                    return;
                }
            }
            int all = pts.Count;
            bool Joins(int i)
            {
                Vec2 a = pts[i % all].P, b = pts[(i + 1) % all].P;
                float len = Vec2.Distance(a, b);
                return pts[i % all].Ok && pts[(i + 1) % all].Ok && len >= 0.3f && len <= 6f && RoadDist((a + b) * 0.5f) >= hw + 3.4;
            }
            for (int i = 0; i < all; i++)
            {
                // (no odd bits of rail standing alone: at least four panels in a row)
                int run = 0;
                for (int k = 0; k < 4 && Joins(i + k); k++) run++;
                for (int k = 1; k < 4 && Joins(i - k + all); k++) run++;
                if (!Joins(i) || run < 4)
                    continue;
                Vec2 a = pts[i].P, b = pts[(i + 1) % all].P;
                float len = Vec2.Distance(a, b);
                var mid = (a + b) * 0.5f;
                var d = b - a;
                Collider(V3(0.3, 1.0, len + 0.1), W3(mid, 0.5), YawDeg(d));
                if (m == null)
                    continue;
                m.At(U(mid), Dir(d));
                var c = (i & 1) == 0 ? RedC : WhiteC;
                foreach (float y in new[] { 0.42f, 0.78f })
                    m.Box(new Vector3(0f, y, 0f), new Vector3(0.14f, 0.26f, len + 0.06f), c);
                m.Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.22f, 0.9f, 0.16f), Steel);
            }
        }

        /// <summary>Tyres stacked three high in a double row, painted, a belt along their front.</summary>
        void TyreWall(PaintMesh? m, Rect2 at)
        {
            Collider(V3(at.Size.X, 1.1, at.Size.Y), W3(at.GetCenter(), 0.55));
            if (m == null)
                return;
            m.At(Matrix4x4.identity);
            int n = Mathf.FloorToInt(at.Size.Y / 0.74f);
            for (int k = 0; k < n; k++)
                for (int r = 0; r < 2; r++)
                {
                    var p = U(at.Position + V(at.Size.X * (0.25 + 0.5 * r), at.Size.Y * (k + 0.5) / n));
                    var c = (k / 3 + r) % 3 == 0 ? RedC : (k / 3 + r) % 3 == 1 ? WhiteC : DarkC;
                    for (int t = 0; t < 2; t++)
                        m.Bar(p + Vector3.up * (0.03f + t * 0.36f), p + Vector3.up * (0.33f + t * 0.36f), 0.36f, t == 1 ? c : DarkC, 9);
                    m.Tyre(p + Vector3.up * 0.9f, 0.37f, 0.33f, c == DarkC ? DarkC * 1.3f : c, 9);
                }
        }

        // ------------------------------------------------------------------ people and towers by the road

        void Dressing()
        {
            var flags = Draws ? new CrowdMesh() : null;
            var m = Draws ? new PaintMesh() : null;
            Color[] waves = { GoldC, new Color(0.1f, 0.35f, 0.85f), new Color(0.1f, 0.65f, 0.25f) };
            for (int k = 0; k < CourtTrack.MarshalPosts.Length; k++)
            {
                var p = CourtTrack.MarshalPosts[k];
                var road = Vec2.Normalize(OnRoad(p) - p);
                Claim(p, 1.2);
                Collider(V3(1.4, 2.4, 1.4), W3(p, 1.2), YawDeg(road));
                if (m == null || flags == null)
                    continue;
                // an orange hut with a marshal on its step, waving
                m.At(U(p), Dir(road));
                m.Box(new Vector3(0f, 0.55f, 0f), new Vector3(1.5f, 1.1f, 1.4f), new Color(1f, 0.45f, 0.08f));
                foreach (float x in new[] { -0.65f, 0.65f })
                    foreach (float z in new[] { -0.6f, 0.6f })
                        m.Bar(new Vector3(x, 1.1f, z), new Vector3(x, 2.9f, z), 0.05f, Steel);
                m.Box(new Vector3(0f, 2.95f, 0f), new Vector3(1.9f, 0.12f, 1.8f), WhiteC, true);
                flags.Person(U(p, 1.1), Dir(road), 300 + k, false, new Color(1f, 0.5f, 0.1f), WhiteC, 0, true);
                flags.Flag(U(p, 1.7) + Dir(road) * 0.85f, 1.9f, Dir(Right(road)), 0.8f, waves[k % 3], waves[k % 3], 320 + k, 0.03f);
            }
            for (int k = 0; k < Towers.Length; k++)
                CameraTower(m, flags, Towers[k], k);
            TyreArch(m);
            Trees_();
            if (m == null || flags == null)
                return;
            m.Commit(Root, "trackside");
            flags.Commit(Root, "marshals");
            Later(Hills);
            Later(Live);
            Later(Tell);
        }

        void Tell()
        {
            long tris = 0;
            int draws = 0;
            foreach (var part in Scenery())
                foreach (var f in part.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh != null && f.GetComponent<Renderer>() is Renderer r && r.enabled)
                {
                    for (int k = 0; k < f.sharedMesh.subMeshCount; k++)
                        tris += f.sharedMesh.GetIndexCount(k) / 3;
                    draws += f.sharedMesh.subMeshCount;
                }
            Debug.Log("speedway: " + draws + " meshes, " + tris + " triangles, " + _people + " people");
        }

        /// <summary>A scaffold with a camera and its operator on top.</summary>
        void CameraTower(PaintMesh? m, CrowdMesh? crew, Vec2 p, int k)
        {
            Claim(p, 2.0);
            Collider(V3(2.4, TowerTop, 2.4), W3(p, TowerTop * 0.5));
            if (m == null || crew == null)
                return;
            var f = Dir(OnRoad(p) - p);
            m.At(U(p), f);
            float top = TowerTop - 1.6f;
            Vector3 C(int c, float y) => new Vector3(c == 0 || c == 3 ? -1.1f : 1.1f, y, c < 2 ? -1.1f : 1.1f);
            for (int c = 0; c < 4; c++)
            {
                m.Bar(C(c, 0f), C(c, top + 1f), 0.06f, Steel);
                for (int s = 0; s < 3; s++)
                {
                    m.Bar(C(c, top * s / 3f), C((c + 1) % 4, top * (s + 1) / 3f), 0.035f, Steel, 4);
                    m.Bar(C(c, top * (s + 1) / 3f), C((c + 1) % 4, top * (s + 1) / 3f), 0.045f, Steel, 4);
                }
                m.Bar(C(c, top + 1f), C((c + 1) % 4, top + 1f), 0.04f, GoldC, 4);
            }
            m.Box(new Vector3(0f, top, 0f), new Vector3(2.5f, 0.12f, 2.5f), DarkC, true);
            m.Bar(new Vector3(0f, top, 0.7f), new Vector3(0f, top + 1.2f, 0.7f), 0.05f, DarkC);
            m.Box(new Vector3(0f, top + 1.35f, 0.75f), new Vector3(0.36f, 0.4f, 0.8f), DarkC, true);
            m.Bar(new Vector3(0f, top + 1.35f, 1.1f), new Vector3(0f, top + 1.35f, 1.5f), 0.1f, 0.15f, DarkC, 8, true);
            crew.Person(U(p, top + 0.06) - f * 0.1f, f, 400 + k, false, Navy, DarkC, 0, true);
        }

        /// <summary>A giant tyre stuck in the ground, the road running through it, over the fast bit before the hairpin.</summary>
        void TyreArch(PaintMesh? m)
        {
            Vec2 a = Wp[9], b = Wp[10], c = Vec2.Lerp(a, b, 0.35f), d = Vec2.Normalize(b - a), r = Right(d);
            const float In = 9.4f, Out = 12f, Half = 1.7f;
            foreach (float s in new[] { -1f, 1f })
            {
                Collider(V3(Out - In, 5, Half * 2), W3(c + r * s * ((In + Out) * 0.5f), 2.5), YawDeg(d));
                Claim(c + r * s * 10.7f, 2.4);
            }
            if (m == null)
                return;
            m.At(U(c), Dir(d));
            const int N = 40;
            Color rubber = new Color(0.1f, 0.1f, 0.11f);
            Vector3 P(int k, float rad, float z) => new Vector3(Mathf.Cos(Mathf.PI * k / N) * rad, Mathf.Sin(Mathf.PI * k / N) * rad, z);
            for (int k = 0; k < N; k++)
            {
                var o = P(k, 1f, 0f) + P(k + 1, 1f, 0f);
                m.Quad(P(k, In, -Half), P(k + 1, In, -Half), P(k + 1, In, Half), P(k, In, Half), -o.normalized, rubber);
                float tread = (k & 1) == 0 ? 0.22f : 0f;
                m.Quad(P(k, Out + tread, -Half), P(k + 1, Out + tread, -Half), P(k + 1, Out + tread, Half), P(k, Out + tread, Half), o.normalized, rubber * 1.25f);
                foreach (float s in new[] { -1f, 1f })
                {
                    var n = Vector3.forward * s;
                    m.Quad(P(k, In, s * Half), P(k + 1, In, s * Half), P(k + 1, Out, s * Half), P(k, Out, s * Half), n, rubber);
                    // a yellow band, broken by red blocks
                    m.Quad(P(k, In + 0.7f, s * (Half + 0.03f)), P(k + 1, In + 0.7f, s * (Half + 0.03f)), P(k + 1, In + 1.8f, s * (Half + 0.03f)), P(k, In + 1.8f, s * (Half + 0.03f)), n, k % 8 < 5 ? GoldC : RedC);
                }
            }
        }

        // ------------------------------------------------------------------ green

        void Trees_()
        {
            var rng = new GodotRng(5151);
            var e = K.Extent().Grow(52f);
            int got = 0;
            for (int k = 0; k < 600 && got < 64; k++)
            {
                var p = new Vec2(rng.RandfRange(e.Position.X, e.End.X), rng.RandfRange(e.Position.Y, e.End.Y));
                bool fir = rng.Randf() < 0.3f;
                double h = rng.RandfRange(6f, 10f), yaw = rng.Randf() * 360.0;
                if (RoadDist(p) < W * 0.5 + 12.0 || p.Y > -90f && p.Y < 40f && p.X < -10f && p.X > -36f || p.Y < -86f && p.Y > -134f && p.X < 6f && p.X > -34f || !SpotOk(p, 2.6))
                    continue;
                Claim(p, 2.6);
                Trunk(W3(p), 0.7, 3.0);
                got++;
                if (Draws && Model(fir ? "nature/tree_pineRoundA" : Trees[k % 5], W3(p), V3(0, h, 0), yaw) == null)
                    _wood.Add((p, (float)h, fir));
            }
            Later(FarWoods);
        }

        void FarWoods()
        {
            // and woods on the way to the hills (made in code: far off, hundreds in one mesh)
            for (int k = 0; k < 1100; k++)
            {
                double a = RockMesh.Hash(k, 1, 71) * Math.PI * 2, r = 150 + 150 * RockMesh.Hash(k, 2, 71);
                var p = K.Extent().GetCenter() + V(Math.Cos(a) * r, Math.Sin(a) * r * 1.1);
                if (K.Extent().Grow(62f).HasPoint(p) || RockMesh.Hash((int)(a * 9), 3, 71) < 0.3f)
                    continue;
                _wood.Add((p, 8f + 6f * RockMesh.Hash(k, 4, 71), RockMesh.Hash(k, 5, 71) < 0.4f));
            }
            var m = new PaintMesh();
            for (int i = 0; i < _wood.Count; i++)
            {
                var (p, h, fir) = _wood[i];
                m.At(U(p), Quaternion.Euler(0f, i * 47f, 0f));
                float g = 0.85f + 0.3f * RockMesh.Hash(i, 6, 71);
                m.Bar(Vector3.zero, Vector3.up * h * 0.4f, h * 0.045f, h * 0.03f, new Color(0.36f, 0.24f, 0.15f), 5);
                if (fir)
                    for (int t = 0; t < 3; t++)
                        m.Bar(Vector3.up * h * (0.2f + t * 0.24f), Vector3.up * h * (0.55f + t * 0.24f), h * (0.24f - t * 0.05f), 0.02f, new Color(0.11f, 0.36f, 0.2f) * g, 7);
                else
                {
                    m.Ball(new Vector3(0f, h * 0.62f, 0f), new Vector3(h * 0.3f, h * 0.3f, h * 0.3f), new Color(0.22f, 0.52f, 0.16f) * g, 7, 4);
                    m.Ball(new Vector3(h * 0.17f, h * 0.5f, h * 0.06f), Vector3.one * h * 0.2f, new Color(0.18f, 0.45f, 0.14f) * g, 6, 4);
                }
                if (i % 200 == 199)
                {
                    m.Commit(Root, "woods", false);
                    m = new PaintMesh();
                }
            }
            m.Commit(Root, "woods", false);
        }

        readonly List<(Vec2 P, float H, bool Fir)> _wood = new List<(Vec2, float, bool)>();

        /// <summary>Round green hills beyond it all, a town's towers between two of them (the kit's), and fair-weather clouds.</summary>
        void Hills()
        {
            var c = K.Extent().GetCenter();
            var m = new PaintMesh().At(U(c), Vector3.forward);
            for (int k = 0; k < 26; k++)
            {
                float a = (k + 0.5f * RockMesh.Hash(k, 1, 81)) * Mathf.PI * 2f / 26f, r = 300f + 90f * (k & 1) + 30f * RockMesh.Hash(k, 2, 81);
                var g = Color.Lerp(new Color(0.24f, 0.5f, 0.2f), new Color(0.38f, 0.62f, 0.32f), RockMesh.Hash(k, 3, 81));
                float w = 80f + 50f * RockMesh.Hash(k, 4, 81), h = 26f + 34f * RockMesh.Hash(k, 5, 81);
                m.Ball(new Vector3(Mathf.Cos(a) * r, -6f, Mathf.Sin(a) * r), new Vector3(w, h, w * 0.8f), g, 18, 10);
            }
            m.Commit(Root, "hills", false);
            foreach (var (name, x, h) in new[] { ("skyline_a", 40.0, 42.0), ("skyline_low", 95.0, 26.0) })
                Model(name, V3(x, 0, -400), V3(0, h, 0));
            for (int k = 0; k < 11; k++)
            {
                float a = k * 2.4f, r = 240f + 120f * RockMesh.Hash(k, 1, 91);
                var at = U(c) + new Vector3(Mathf.Cos(a) * r, 95f + 45f * RockMesh.Hash(k, 2, 91), Mathf.Sin(a) * r);
                var g = RockMesh.Put(Root, "cloud", CloudMesh(k % 3), CloudMat(), false);
                if (g == null)
                    continue;
                g.transform.localPosition = at;
                g.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
                g.transform.localScale = Vector3.one * (0.8f + 0.7f * RockMesh.Hash(k, 3, 91));
            }
        }

        static readonly Mesh?[] _clouds = new Mesh?[3];
        static Material? _cloudMat;

        static Material CloudMat() => _cloudMat != null ? _cloudMat : _cloudMat = Mats.Glowing(new Color(0.8f, 0.82f, 0.86f), new Color(0.42f, 0.45f, 0.5f), "cloud");

        /// <summary>A flat-bottomed heap of balls.</summary>
        static Mesh CloudMesh(int k)
        {
            if (_clouds[k] is Mesh done && done != null)
                return done;
            var m = new RockMesh();
            for (int b = 0; b < 7; b++)
            {
                float u = (b - 3f) / 3f, r = 13f * (1f - 0.55f * u * u) * (0.8f + 0.4f * RockMesh.Hash(b, k, 92));
                var c = new Vector3(u * 34f, r * 0.55f, (RockMesh.Hash(b, k, 93) - 0.5f) * 14f);
                const int A = 12, B = 7;
                int i0 = -1;
                for (int j = 0; j <= B; j++)
                    for (int i = 0; i <= A; i++)
                    {
                        float t = i * Mathf.PI * 2f / A, p = j * Mathf.PI / B;
                        var n = new Vector3(Mathf.Sin(p) * Mathf.Cos(t), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(t));
                        var q = c + n * r;
                        q.y = Mathf.Max(q.y, 0f);
                        int id = m.Vertex(q, n, Vector2.zero, 1f);
                        if (i0 < 0) i0 = id;
                    }
                for (int j = 0; j < B; j++)
                    for (int i = 0; i < A; i++)
                    {
                        int p = i0 + j * (A + 1) + i;
                        m.Index(p, p + 1, p + A + 2);
                        m.Index(p, p + A + 2, p + A + 1);
                    }
            }
            return _clouds[k] = m.ToMesh("cloud");
        }
    }
}
