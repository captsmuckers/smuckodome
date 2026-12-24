using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>NEON CITY's two stars (stand-ins on Core's slots, made here): the hologram dancer, a cabaret star in tails and a top hat thirty
    /// metres tall, who puts one shoe and then the other down on the boulevard; and the parade dragon made of light, asleep round the
    /// plaza's fountain in loops till it comes down over the road nose first.</summary>
    public sealed partial class NeonView
    {
        // ------------------------------------------------------------------ the dancer

        const float Bone = 7.7f, HipY = 15.0f;
        KartHazard? _steps;
        Transform? _hips, _chest, _headT, _heart;
        readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _shoe = new Transform[2], _upper = new Transform[2], _fore = new Transform[2], _tread = new Transform[2];

        /// <summary>A round thing along +z: radius r at each z, squashed across y.</summary>
        static void Turned_(RockMesh m, (float R, float Z)[] prof, int sides, float flat = 1f, Vector3 off = default)
        {
            Vector3 P(int i, int k)
            {
                float a = k * Mathf.PI * 2f / sides;
                return off + new Vector3(Mathf.Cos(a) * prof[i].R, Mathf.Sin(a) * prof[i].R * flat, prof[i].Z);
            }
            for (int i = 0; i < prof.Length - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    var mid = (P(i, k) + P(i + 1, k + 1)) * 0.5f - off;
                    m.Quad(P(i, k), P(i, k + 1), P(i + 1, k + 1), P(i + 1, k), new Vector3(mid.x, mid.y, 0.001f), 1f);
                }
        }

        void DancerLook()
        {
            _steps = T.Hazards.Find(x => x.Id == "hologram");
            if (_steps == null || !Draws)
                return;
            // (light with scan lines in it: seen through, and through her the town)
            var lines = Pic("neon_scan", 32, (x, y) => new Color(1f, 1f, 1f, (y % 16 < 10 ? 1f : 0.35f) * (0.85f + 0.15f * RockMesh.Hash(x, y, 7701))));
            Material Holo(string n, Color c)
            {
                var m = Mats.Unlit(c, "holo_" + n, true, true);
                m.SetTexture("_BaseMap", lines);
                return m;
            }
            Material coat = Holo("coat", new Color(0.1f, 0.6f, 1f, 0.3f)), skin = Holo("skin", new Color(1f, 0.45f, 0.6f, 0.42f)), white = Holo("shirt", new Color(0.8f, 0.95f, 1f, 0.45f)), hair = Holo("hair", new Color(1f, 0.15f, 0.6f, 0.4f));
            Material edge = Glows("holo_edge", 0.3f, 1.7f, 2.4f), pink = Glows("holo_pink", 2.4f, 0.3f, 1.3f);
            Transform Part(string name, params (Material M, Action<RockMesh> Draw)[] bits)
            {
                var g = Node(name);
                foreach (var (m, draw) in bits)
                {
                    var r = new RockMesh();
                    draw(r);
                    r.Commit(g, name, m, false);
                }
                return g;
            }
            void Hoop(RockMesh m, float r, float z, float flat = 1f, float w = 0.1f, Vector3 off = default) => Turned_(m, new[] { (r, z - w), (r + w * 0.6f, z), (r, z + w) }, 28, flat, off);
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? 1f : -1f;
                _thigh[k] = Part("thigh", (coat, m => Turned_(m, new[] { (1.15f, 0f), (1.2f, 1.5f), (0.85f, 5.5f), (0.72f, Bone) }, 18)), (edge, m => m.Quad(new Vector3(s * 1.18f, -0.06f, 0.5f), new Vector3(s * 1.18f, 0.06f, 0.5f), new Vector3(s * 0.76f, 0.06f, Bone), new Vector3(s * 0.76f, -0.06f, Bone), Vector3.right * s)));
                _shin[k] = Part("shin", (coat, m => Turned_(m, new[] { (0.72f, 0f), (0.78f, 2f), (0.6f, 5f), (0.95f, Bone - 0.7f) }, 18)), (edge, m =>
                {
                    Hoop(m, 0.95f, Bone - 0.7f);
                    m.Quad(new Vector3(s * 0.76f, -0.06f, 0f), new Vector3(s * 0.76f, 0.06f, 0f), new Vector3(s * 0.96f, 0.06f, Bone - 0.7f), new Vector3(s * 0.96f, -0.06f, Bone - 0.7f), Vector3.right * s);
                }));
                // a shoe with a heel, its sole at y 0, toe along +z
                _shoe[k] = Part("shoe", (hair, m =>
                {
                    Turned_(m, new[] { (0.1f, -1.3f), (0.62f, -0.9f), (0.66f, 0f), (0.75f, 1.2f), (0.5f, 2.1f), (0.08f, 2.4f) }, 16, 0.62f, new Vector3(0, 0.5f, 0));
                    m.Quad(new Vector3(-0.2f, 0f, -1.1f), new Vector3(0.2f, 0f, -1.1f), new Vector3(0.3f, 0.8f, -1.0f), new Vector3(-0.3f, 0.8f, -1.0f), Vector3.back);
                }), (pink, m => Turned_(m, new[] { (0.72f, 0.7f), (0.8f, 1.15f), (0.6f, 1.95f) }, 16, 0.08f, new Vector3(0, 0.07f, 0))));
                // the pool of light she stands in
                _tread[k] = Part("tread", (pink, m => { Ring(m, Vector3.up * 0.1f, 2.05f, 2.25f, Vector3.up, 44); Ring(m, Vector3.up * 0.1f, 1.2f, 1.28f, Vector3.up, 36); }), (Holo("tread", new Color(1f, 0.2f, 0.75f, 0.5f)), m => Ring(m, Vector3.up * 0.09f, 0f, 2.25f, Vector3.up, 44)));
                _upper[k] = Part("arm", (coat, m => Turned_(m, new[] { (0.62f, 0f), (0.55f, 2f), (0.45f, 4.2f) }, 14)));
                _fore[k] = Part("forearm", (coat, m => Turned_(m, new[] { (0.45f, 0f), (0.42f, 3f), (0.55f, 3.4f) }, 14)), (white, m => { Turned_(m, new[] { (0.36f, 3.3f), (0.42f, 4.1f), (0.3f, 4.8f), (0.05f, 5.1f) }, 12, 0.6f); }), (edge, m => Hoop(m, 0.55f, 3.4f, 1f, 0.07f)));
            }
            // (drawn standing along +y: the lathe's z is up here)
            _hips = Node("dancer");
            _chest = Node("chest", _hips);
            _chest.localRotation = Quaternion.identity;
            void Up(Transform parent, Material m, (float R, float Y)[] prof, float flat, Vector3 off = default, int sides = 24)
            {
                var r = new RockMesh();
                Turned_(r, prof, sides, flat);
                var g = Node("part", parent);
                g.localRotation = Quaternion.Euler(-90f, 0, 0);
                g.localPosition = off;
                r.Commit(g, "part", m, false);
            }
            Up(_hips, coat, new[] { (0.9f, -0.9f), (2.3f, -0.2f), (2.35f, 0.7f), (1.65f, 2.6f) }, 0.66f);
            Up(_chest, coat, new[] { (1.65f, 2.6f), (1.75f, 3.4f), (2.3f, 5.6f), (2.45f, 6.8f), (1.7f, 7.7f), (0.6f, 8.1f) }, 0.6f);
            Up(_chest, white, new[] { (0.35f, 3.2f), (0.75f, 5.2f), (0.95f, 7.2f), (0.4f, 7.9f) }, 0.3f, new Vector3(0, 0, 1.15f), 14);
            Up(_chest, skin, new[] { (0.55f, 7.9f), (0.5f, 9.1f) }, 1f, default, 14);
            Up(_hips, edge, new[] { (1.68f, 2.5f), (1.76f, 2.62f), (1.68f, 2.74f) }, 0.64f);
            Up(_chest, pink, new[] { (0.56f, 7.95f), (0.66f, 8.05f), (0.56f, 8.15f) }, 1f, default, 18);
            // the tails of her coat
            foreach (float s in new[] { -1f, 1f })
            {
                var r = new RockMesh();
                r.Quad(new Vector3(s * 0.2f, 1.8f, -1.35f), new Vector3(s * 2.0f, 1.8f, -0.8f), new Vector3(s * 1.5f, -5.5f, -2.3f), new Vector3(s * 0.7f, -5.9f, -2.5f), Vector3.back, 1f);
                r.Commit(_hips, "tails", coat, false);
                var bow = new RockMesh();
                bow.Tri(new Vector3(0, 7.75f, 1.35f), new Vector3(s * 0.85f, 8.1f, 1.35f), new Vector3(s * 0.85f, 7.35f, 1.35f), Vector3.forward, 1f);
                bow.Commit(_chest, "bow tie", pink, false);
            }
            for (int k = 0; k < 3; k++)
                new Heap().Box(pink, new Vector3(0, 4.0f + 1.0f * k, 1.55f - 0.04f * k), Vector3.one * 0.2f).Put(_chest, "stud");
            _headT = Node("head", _chest);
            _headT.localPosition = new Vector3(0, 9.0f, 0);
            Up(_headT, skin, new[] { (0.35f, 0f), (0.95f, 0.6f), (1.15f, 1.5f), (1.0f, 2.3f), (0.4f, 2.7f) }, 0.95f);
            Up(_headT, hair, new[] { (1.0f, 0.1f), (1.35f, 0.7f), (1.38f, 1.8f), (1.1f, 2.6f) }, 0.9f, new Vector3(0, 0, -0.35f));
            Up(_headT, coat, new[] { (2.0f, 2.35f), (1.95f, 2.45f), (1.12f, 2.5f), (1.05f, 3.4f), (1.28f, 4.9f), (0.02f, 4.95f) }, 0.95f);
            Up(_headT, pink, new[] { (1.13f, 2.6f), (1.15f, 2.8f), (1.12f, 3.0f) }, 0.95f);
            Up(_headT, edge, new[] { (1.96f, 2.32f), (2.04f, 2.4f), (1.96f, 2.48f) }, 0.95f);
            Up(_headT, edge, new[] { (1.26f, 4.84f), (1.33f, 4.92f), (1.26f, 5.0f) }, 0.95f);
            var face = new Heap();
            var light = Glows("holo_white", 2.2f, 2.6f, 2.8f);
            foreach (float s in new[] { -1f, 1f })
            {   // (eyes with long lashes, lips: read from the ground, thirty metres down)
                face.Box(light, new Vector3(s * 0.45f, 1.5f, 1.12f), new Vector3(0.5f, 0.24f, 0.06f), Quaternion.Euler(0, 0, s * -5f)).Box(edge, new Vector3(s * 0.45f, 1.5f, 1.17f), new Vector3(0.18f, 0.24f, 0.04f));
                face.Box(edge, new Vector3(s * 0.5f, 1.95f, 1.05f), new Vector3(0.62f, 0.09f, 0.06f), Quaternion.Euler(0, 0, s * -10f)).Box(edge, new Vector3(s * 0.78f, 1.68f, 1.02f), new Vector3(0.3f, 0.07f, 0.05f), Quaternion.Euler(0, 0, s * -28f));
                face.Box(pink, new Vector3(s * 0.17f, 0.78f, 1.08f), new Vector3(0.4f, 0.17f, 0.08f), Quaternion.Euler(0, 0, s * 16f)).Box(pink, new Vector3(s * 0.15f, 0.6f, 1.06f), new Vector3(0.36f, 0.16f, 0.08f), Quaternion.Euler(0, 0, s * 12f));
                // (her hair, down over each shoulder)
                var lock_ = new RockMesh();
                lock_.Quad(new Vector3(s * 0.95f, 2.2f, 0.45f), new Vector3(s * 1.5f, 1.9f, -0.2f), new Vector3(s * 2.0f, -1.9f, 0.2f), new Vector3(s * 1.15f, -2.3f, 0.7f), Vector3.forward, 1f);
                lock_.Commit(_headT, "hair", hair, false);
            }
            face.Put(_headT, "face");
            _heart = PixelArt(Root, 6, 0.22f);
        }

        static void Limb(Transform t, Vector3 a, Vector3 b, Vector3 up)
        {
            t.localPosition = a;
            t.localRotation = Quaternion.LookRotation(b - a, up);
        }

        void DancerFrame(double t)
        {
            if (_steps == null || _hips == null || _chest == null || _headT == null || _heart == null)
                return;
            Vector3 south = Face(V(0, 1)), east = Vector3.right;
            float beat = (float)t * Mathf.PI, sway = Mathf.Sin(beat);
            var mid = U(_steps.Spots![0].Lerp(_steps.Spots[1], 0.5));
            var hips = new Vector3(0.7f * sway, HipY + 0.35f * Mathf.Abs(Mathf.Cos(beat)), mid.z);
            _hips.localPosition = hips;
            _hips.localRotation = Quaternion.LookRotation(south) * Quaternion.Euler(0, 0, 4f * sway);
            _chest.localRotation = Quaternion.Euler(3f * Mathf.Sin(beat * 2f), 9f * sway, -7f * sway);
            _headT.localRotation = Quaternion.Euler(12f, 10f * Mathf.Sin(beat * 0.5f), 8f * sway);
            var (st, uu) = _steps.At(t);
            for (int k = 0; k < 2; k++)
            {
                var (p, y) = NeonMotion.Foot(_steps, t, k);
                float s = k == 0 ? 1f : -1f, lift = (float)y;
                Vector3 sole = U(p, y), ankle = sole + Vector3.up * 0.95f - south * 0.4f, hip = hips + east * s * 1.2f;
                var d = ankle - hip;
                float len = Mathf.Min(d.magnitude, Bone * 1.99f);
                var knee = hip + d.normalized * (len * 0.5f) + Vector3.ProjectOnPlane(south + east * s * 0.25f, d.normalized).normalized * Mathf.Sqrt(Mathf.Max(0f, Bone * Bone - len * len * 0.25f));
                Limb(_thigh[k], hip, knee, south);
                Limb(_shin[k], knee, ankle, south);
                _shoe[k].localPosition = sole;
                _shoe[k].localRotation = Quaternion.LookRotation(south) * Quaternion.Euler(Mathf.Clamp(lift * 9f, 0f, 38f), 0, 0);
                bool lit = _steps.Cycle(t) % 2 == k && st == KartHazardState.Active;
                float there = Calm.Level(_tread[k], lit ? 1f : 0f);
                Shown(_tread[k], there > 0.02f);
                if (lit)
                    _tread[k].localPosition = U(p);
                _tread[k].localScale = new Vector3(there, 1f, there);
            }
            // the arms: one out along the beat, the other to her hat; on every other step, a kiss
            float cyc = Mathf.Repeat((float)(t / 8.0), 1f) * 8f;
            bool kiss = cyc > 5.2f && cyc < 7.6f;
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? 1f : -1f;
                var sh = _chest.TransformPoint(new Vector3(-s * 2.2f, 7.0f, 0));
                sh = Root.InverseTransformPoint(sh);
                Vector3 hand;
                if (k == 0 && kiss)
                {
                    float w = Mathf.SmoothStep(0f, 1f, (cyc - 6.2f) / 0.8f);
                    hand = Vector3.Lerp(Root.InverseTransformPoint(_headT.TransformPoint(new Vector3(0, 0.6f, 1.5f))), sh + south * 6.5f + Vector3.up * 1.6f + east * 1.5f, w);
                }
                else if (k == 1)
                    hand = Vector3.Lerp(Root.InverseTransformPoint(_headT.TransformPoint(new Vector3(1.9f, 2.4f, 0.4f))), sh - east * 5.5f + Vector3.up * 1.5f, Mathf.SmoothStep(0f, 1f, 0.5f + 0.9f * Mathf.Sin(beat * 0.25f)));
                else
                    hand = sh + east * 6.2f + Vector3.up * (0.8f + 1.6f * sway) + south * 1.5f;
                var d = hand - sh;
                float a = 4.2f, b = 4.6f, len = Mathf.Clamp(d.magnitude, 1.2f, a + b - 0.05f), x = (a * a - b * b + len * len) / (2f * len);
                var elbow = sh + d.normalized * x + Vector3.ProjectOnPlane(Vector3.down + east * s * 0.8f, d.normalized).normalized * Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
                Limb(_upper[k], sh, elbow, south);
                Limb(_fore[k], elbow, elbow + (sh + d.normalized * len - elbow).normalized * b, south);
            }
            float fly = (cyc - 6.6f) / 1.4f;
            Shown(_heart, fly > 0f && fly < 1f);
            _heart.localPosition = hips + Vector3.up * (10f - 3f * fly) + south * (6f + 22f * fly) + east * 2f * Mathf.Sin(fly * 9f);
            _heart.localRotation = Quaternion.LookRotation(south);
            _heart.localScale = Vector3.one * (Calm.On ? Mathf.Max(0.01f, 2f * Mathf.Sin(Mathf.Clamp01(fly) * Mathf.PI)) : 0.6f + 1.4f * Mathf.Clamp01(fly));
        }

        // ------------------------------------------------------------------ the dragon

        const int Ribs = 46;
        const float RibGap = 1.25f;
        KartHazard? _dragon;
        Transform? _dragonHead, _jaw;
        readonly Transform[] _ribs = new Transform[Ribs];
        readonly LineRenderer[] _cords = new LineRenderer[6];
        readonly Vector3[] _spine = new Vector3[Ribs + 1];
        readonly LineRenderer[] _whiskers = new LineRenderer[2];
        const int SkinSides = 11;
        readonly Vector3[] _skinAt = new Vector3[Ribs * SkinSides];
        Mesh? _skin;

        static float RibR(int k) => k < 4 ? 0.72f + 0.09f * k : Mathf.Lerp(1.08f, 0.22f, Mathf.Pow((k - 4f) / (Ribs - 5f), 1.6f));

        /// <summary>A smooth solid through these rings (x, y, z of the middle, half width, half height), in order; rings lie across the way it runs.</summary>
        static void Loft(Transform parent, Material mat, int sides, params (float X, float Y, float Z, float Rx, float Ry)[] rings)
        {
            int n = rings.Length, w = sides + 1;
            var at = new Vector3[n * w];
            var uv = new Vector2[n * w];
            float far = 0f;
            for (int k = 0; k < n; k++)
            {
                Vector3 C(int q) => new Vector3(rings[q].X, rings[q].Y, rings[q].Z);
                var way = (C(Mathf.Min(k + 1, n - 1)) - C(Mathf.Max(k - 1, 0))).normalized;
                var turn = Mathf.Abs(way.z) > 0.5f ? Quaternion.identity : Quaternion.FromToRotation(Vector3.forward, way);   // (what runs mostly ahead keeps its rings upright)
                far += k == 0 ? 0f : Vector3.Distance(C(k), C(k - 1));
                for (int q = 0; q < w; q++)
                {
                    float a = q * Mathf.PI * 2f / sides - Mathf.PI * 0.5f;
                    at[k * w + q] = C(k) + turn * new Vector3(Mathf.Cos(a) * rings[k].Rx, Mathf.Sin(a) * rings[k].Ry, 0);
                    uv[k * w + q] = new Vector2((float)q / sides, far * 0.55f);
                }
            }
            var tri = new List<int>();
            for (int k = 0; k < n - 1; k++)
                for (int q = 0; q < sides; q++)
                {
                    int i = k * w + q;
                    tri.AddRange(new[] { i, i + 1, i + w, i + 1, i + w + 1, i + w });
                }
            // (outward, whichever way the rings run)
            float vol = 0f;
            for (int k = 0; k < tri.Count; k += 3)
                vol += Vector3.Dot(at[tri[k]] - at[0], Vector3.Cross(at[tri[k + 1]] - at[0], at[tri[k + 2]] - at[0]));
            if (vol < 0f)
                tri.Reverse();
            var m = new Mesh { name = "loft", vertices = at, uv = uv };
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            RockMesh.Put(parent, "carved", m, mat, false);
        }

        void DragonLook()
        {
            _dragon = T.Hazards.Find(x => x.Id == "neon_dragon");
            if (_dragon == null || !Draws)
                return;
            Material gold = Glows("dragon_gold", 3.0f, 1.5f, 0.25f), red = Glows("dragon_red", 3.0f, 0.22f, 0.3f), jade = Glows("dragon_jade", 0.2f, 2.4f, 1.3f), white = Glows("dragon_white", 2.6f, 2.5f, 2.2f);
            for (int k = 0; k < Ribs; k++)
            {
                var g = _ribs[k] = Node("rib");
                float r = RibR(k);
                var hoop = new RockMesh();
                Turned_(hoop, new[] { (r - 0.03f, -0.07f), (r + 0.05f, 0f), (r - 0.03f, 0.07f) }, 14);
                hoop.Commit(g, "hoop", k % 3 == 0 ? jade : gold, false);
                var fin = new RockMesh();
                float f = r * (k % 2 == 0 ? 0.95f : 0.6f);
                fin.Tri(new Vector3(0, r, 0.4f), new Vector3(0, r, -0.45f), new Vector3(0, r + f, -0.6f), Vector3.right);
                fin.Tri(new Vector3(0, r, 0.4f), new Vector3(0, r, -0.45f), new Vector3(0, r + f, -0.6f), Vector3.left);
                fin.Commit(g, "fin", red, false);
            }
            for (int k = 0; k < _cords.Length; k++)
            {
                var l = _cords[k] = Line(Root, k % 2 == 0 ? red : gold, 0.11f, Ribs);
                l.widthCurve = new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1f, 0.3f));
                l.widthMultiplier = 0.13f;
            }
            // the head, nose along +z, about 3 m long, its middle at the hazard's
            _dragonHead = Node("dragon's head");
            _dragonHead.localScale = Vector3.one * 1.4f;
            // paper skin with scales, lit from inside, over the ribs
            var paper = Mats.Unlit(new Color(1f, 0.9f, 0.9f, 0.8f), "dragon_skin", true);
            paper.SetTexture("_BaseMap", Pic("dragon_scales", 64, (x, y) =>
            {   // rows of round scales, red with gold rims
                int row = y / 16;
                float u = Mathf.Repeat((x + (row % 2) * 8) / 16f, 1f) - 0.5f, v = (y % 16) / 16f, e = Mathf.Sqrt(u * u * 3.4f + (1f - v) * (1f - v) * 0.8f);
                return e > 0.82f ? new Color(1f, 0.72f, 0.2f, 0.95f) : Solid(Color.Lerp(new Color(0.95f, 0.16f, 0.1f), new Color(0.42f, 0.02f, 0.1f), e)) - new Color(0, 0, 0, 0.12f);
            }));
            _skin = new Mesh { name = "dragon's skin" };
            _skin.MarkDynamic();
            var uv = new Vector2[Ribs * SkinSides];
            var tri = new List<int>();
            for (int k = 0; k < Ribs; k++)
                for (int c = 0; c < SkinSides; c++)
                {
                    uv[k * SkinSides + c] = new Vector2(c * 3f / (SkinSides - 1), k * 0.55f);
                    if (k == Ribs - 1 || c == SkinSides - 1)
                        continue;
                    int q = k * SkinSides + c;
                    tri.AddRange(new[] { q, q + 1, q + SkinSides, q + 1, q + SkinSides + 1, q + SkinSides });
                }
            _skin.vertices = _skinAt;
            _skin.uv = uv;
            _skin.SetTriangles(tri, 0);
            RockMesh.Put(Root, "dragon's skin", _skin, paper, false);
            // one carved head, lit from inside like the body: skull, brow, a long snout with a lip, a jaw under it
            var hide = Mats.Unlit(Color.white, "dragon_hide");
            hide.SetTexture("_BaseMap", Pic("dragon_hide", 64, (x, y) =>
            {   // (x: from under the chin over the crown and down again; y: rows of scales)
                float up = Mathf.Sin((x + 0.5f) / 64f * Mathf.PI), u = Mathf.Repeat((x + (y / 8 % 2) * 4) / 8f, 1f) - 0.5f, v = (y % 8) / 8f, rim = Mathf.Sqrt(u * u * 3f + (1f - v) * (1f - v) * 0.7f);
                var c = Color.Lerp(new Color(0.34f, 0.02f, 0.07f), new Color(1f, 0.2f, 0.1f), up * up);
                return Solid(rim > 0.78f ? Color.Lerp(c, new Color(1f, 0.62f, 0.18f), 0.5f) : c);
            }));
            var ink = Mats.Unlit(new Color(0.03f, 0.005f, 0.02f), "dragon_ink");
            Loft(_dragonHead, hide, 20, (0f, 0.45f, -1.15f, 0.7f, 0.75f), (0f, 0.55f, -0.7f, 1.0f, 0.98f), (0f, 0.55f, -0.1f, 1.0f, 0.9f), (0f, 0.5f, 0.4f, 0.8f, 0.66f), (0f, 0.38f, 0.85f, 0.6f, 0.42f),
                (0f, 0.36f, 1.4f, 0.6f, 0.4f), (0f, 0.42f, 1.85f, 0.68f, 0.44f), (0f, 0.4f, 2.15f, 0.52f, 0.34f), (0f, 0.34f, 2.32f, 0.04f, 0.04f));
            _jaw = Node("jaw", _dragonHead);
            _jaw.localPosition = new Vector3(0, -0.12f, -0.2f);
            Loft(_jaw, hide, 16, (0f, -0.2f, -0.3f, 0.7f, 0.3f), (0f, -0.24f, 0.5f, 0.62f, 0.24f), (0f, -0.2f, 1.4f, 0.5f, 0.18f), (0f, -0.14f, 1.95f, 0.38f, 0.16f), (0f, -0.1f, 2.15f, 0.03f, 0.03f));
            Loft(_jaw, red, 8, (0f, 0.0f, 0.2f, 0.3f, 0.07f), (0f, 0.06f, 1.2f, 0.26f, 0.06f), (0f, 0.16f, 2.0f, 0.03f, 0.03f));   // (its tongue)
            Loft(_jaw, gold, 6, (0f, -0.3f, 1.8f, 0.2f, 0.16f), (0f, -0.75f, 1.75f, 0.13f, 0.1f), (0f, -1.2f, 1.45f, 0.01f, 0.01f));   // (its beard)
            foreach (float s in new[] { -1f, 1f })
            {   // eyes that burn, slit; a heavy brow; nostrils; a lip of gold; horns; teeth
                Loft(_dragonHead, gold, 14, (s * 0.7f, 0.92f, 0.06f, 0.02f, 0.02f), (s * 0.7f, 0.92f, 0.2f, 0.28f, 0.27f), (s * 0.7f, 0.92f, 0.42f, 0.36f, 0.34f), (s * 0.7f, 0.92f, 0.64f, 0.27f, 0.26f), (s * 0.7f, 0.92f, 0.77f, 0.02f, 0.02f));
                Loft(_dragonHead, ink, 8, (s * 0.8f, 0.92f, 0.45f, 0.03f, 0.03f), (s * 0.8f, 0.92f, 0.6f, 0.17f, 0.27f), (s * 0.78f, 0.92f, 0.76f, 0.07f, 0.24f), (s * 0.77f, 0.92f, 0.8f, 0.01f, 0.01f));
                Loft(_dragonHead, red, 8, (s * 0.26f, 1.02f, 0.95f, 0.03f, 0.03f), (s * 0.55f, 1.26f, 0.55f, 0.2f, 0.12f), (s * 0.95f, 1.42f, 0.05f, 0.22f, 0.14f), (s * 1.35f, 1.8f, -0.55f, 0.02f, 0.02f));
                Loft(_dragonHead, ink, 10, (s * 0.3f, 0.7f, 1.95f, 0.02f, 0.02f), (s * 0.3f, 0.68f, 2.05f, 0.15f, 0.12f), (s * 0.3f, 0.62f, 2.16f, 0.02f, 0.02f));
                Loft(_dragonHead, gold, 6, (s * 0.86f, 0.12f, -0.1f, 0.05f, 0.06f), (s * 0.63f, 0.05f, 0.8f, 0.07f, 0.08f), (s * 0.63f, 0.05f, 1.6f, 0.07f, 0.08f), (s * 0.4f, 0.1f, 2.2f, 0.05f, 0.06f));
                Loft(_dragonHead, gold, 8, (s * 0.5f, 1.2f, -0.35f, 0.2f, 0.2f), (s * 0.75f, 1.8f, -0.9f, 0.16f, 0.16f), (s * 0.95f, 2.2f, -1.6f, 0.1f, 0.1f), (s * 0.9f, 2.7f, -2.2f, 0.01f, 0.01f));
                for (int k = 0; k < 6; k++)
                {
                    float z = 0.5f + 0.29f * k, l = k == 4 ? 0.55f : 0.28f, x = s * (k == 5 ? 0.42f : 0.56f);
                    Loft(_dragonHead, white, 5, (x, 0.06f, z, 0.08f, 0.09f), (x, 0.06f - l, z + 0.03f, 0.005f, 0.005f));
                    if (k < 5)
                        Loft(_jaw, white, 5, (s * 0.42f, -0.06f, z + 0.12f, 0.07f, 0.08f), (s * 0.42f, 0.2f, z + 0.14f, 0.005f, 0.005f));
                }
            }
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 16; k++)
                {   // the mane: two rows of flames all round the back of the skull, close enough to be one ruff
                    float a = (k + row * 0.5f) * Mathf.PI / 8f, l = (row == 0 ? 0.75f : 1.15f) * (1f + 0.25f * Mathf.Cos(a));
                    var o = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                    Vector3 b = new Vector3(0, 0.5f, -0.55f - 0.3f * row) + o * 0.78f, m = b + o * l * 0.55f + Vector3.back * l * 0.25f, e = b + o * l + Vector3.back * l * 0.95f;
                    Loft(_dragonHead, row == 0 ? gold : red, 6, (b.x, b.y, b.z, 0.24f, 0.24f), (m.x, m.y, m.z, 0.17f, 0.17f), (e.x, e.y, e.z, 0.01f, 0.01f));
                }
            for (int k = 0; k < 2; k++)
                _whiskers[k] = Line(_dragonHead, gold, 0.07f, 9);
            if (Lights.Omni(_dragonHead, new Vec3(0, 0.5f, -1.5f), Col(1.0, 0.45, 0.2), 16.0, 60.0) is Light glow)
                glow.name = "dragon light";
        }

        void DragonFrame(double t)
        {
            if (_dragon == null || _dragonHead == null || _jaw == null)
                return;
            float now = (float)t;
            var (p, y) = NeonMotion.Dragon(_dragon, t);
            var way = Vec2.Normalize(_dragon.B - _dragon.A);
            float low = 1f - (float)((y - NeonMotion.DragonLow) / (NeonMotion.DragonHigh - NeonMotion.DragonLow));
            Vector3 head = U(p, y), dir = Face(way), mid = U(NeonTrack.RingC), side = Vector3.Cross(Vector3.up, dir);
            // the spine: up and back from the head, over the road, into its coils round the fountain's light
            float a0 = Mathf.Atan2(head.z - mid.z, head.x - mid.x) + 0.9f;
            Vector3 Coil(float s)
            {   // (s metres down it from where it begins)
                float a = a0 + s / 6.5f + now * 0.12f;
                return mid + new Vector3(Mathf.Cos(a) * 6.2f, 15.5f - s * 0.17f + 0.6f * Mathf.Sin(now * 1.1f + s * 0.25f), Mathf.Sin(a) * 6.2f);
            }
            var nose = Vector3.Slerp(dir + Vector3.down * 0.05f, side * 0.5f + dir * 0.8f, 0.6f * (1f - low));
            Vector3 b0 = head - nose * 1.1f, b1 = b0 - nose * 3.5f + Vector3.up * (6f + 5f * low), b3 = Coil(0f), b2 = b3 + Vector3.up * 6f - (b3 - mid).normalized * 2f + side * 3f;
            float len = 0f;
            var was = b0;
            const int Fine = 40;
            for (int k = 1; k <= Fine; k++)
            {
                var q = Bez(b0, b1, b2, b3, k / (float)Fine);
                len += (q - was).magnitude;
                was = q;
            }
            // (ribs at even steps along it: on the curve first, then round the coils)
            _spine[0] = b0;
            int at = 0;
            float run = 0f, next = RibGap;
            was = b0;
            for (int k = 1; at < Ribs && k <= Fine * 3; k++)
            {
                var q = Bez(b0, b1, b2, b3, k / (Fine * 3f));
                float step = (q - was).magnitude;
                while (at < Ribs && run + step >= next)
                {
                    _spine[++at] = Vector3.Lerp(was, q, (next - run) / Mathf.Max(1e-4f, step));
                    next += RibGap;
                }
                run += step;
                was = q;
            }
            for (float s = next - run; at < Ribs; s += RibGap)
                _spine[++at] = Coil(Mathf.Max(0f, s));
            for (int k = 0; k <= Ribs; k++)   // (it ripples, not where it's at the head)
                _spine[k] += Vector3.up * (0.45f * Mathf.Sin(now * 2.6f - k * 0.55f) * Mathf.Clamp01((k - 3f) / 8f));
            for (int k = 0; k < Ribs; k++)
            {
                var f = _spine[Mathf.Max(0, k - 1)] - _spine[k + 1];
                var g = _ribs[k];
                g.localPosition = _spine[k];
                g.localRotation = Quaternion.LookRotation(f, Mathf.Abs(f.normalized.y) > 0.95f ? -dir : Vector3.up);
                for (int c = 0; c < SkinSides; c++)
                {
                    float a = c * Mathf.PI * 2f / (SkinSides - 1) - Mathf.PI * 0.5f, r = RibR(k) * 0.95f;
                    _skinAt[k * SkinSides + c] = _spine[k] + g.localRotation * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0);
                }
                for (int c = 0; c < _cords.Length; c++)
                {
                    float a = c * Mathf.PI / 3f + 0.52f, r = RibR(k);
                    _cords[c].SetPosition(k, _spine[k] + g.localRotation * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0));
                }
            }
            if (_skin != null)
            {
                _skin.vertices = _skinAt;
                _skin.RecalculateBounds();
            }
            _dragonHead.localPosition = head - Vector3.up * 0.3f;
            _dragonHead.localRotation = Quaternion.LookRotation(nose) * Quaternion.Euler(3f * Mathf.Sin(now * 3f), 0, 5f * Mathf.Sin(now * 2.1f));
            _jaw.localRotation = Quaternion.Euler(10f + 22f * low + 5f * Mathf.Sin(now * 6f), 0, 0);
            for (int k = 0; k < 2; k++)
                for (int j = 0; j < 9; j++)
                {
                    float u = j / 8f, s = k == 0 ? -1f : 1f;
                    _whiskers[k].SetPosition(j, new Vector3(s * (0.4f + 1.1f * u), 0.55f + 0.5f * Mathf.Sin(now * 4f - u * 4f + k) * u, 1.6f - 2.6f * u * u));
                }
        }

        static Vector3 Bez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u)
        {
            float v = 1f - u;
            return a * (v * v * v) + b * (3f * v * v * u) + c * (3f * v * u * u) + d * (u * u * u);
        }
    }
}
