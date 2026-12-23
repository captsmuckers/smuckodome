using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Mats = SmuckoDome.Game.World.Mats;
using V2 = UnityEngine.Vector2;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// BLOWOUT's looks (2026-12-23): a brass pump whose handle works while it fills, a gauge whose needle climbs, and on its nozzle a glossy rubber balloon. The balloon
    /// is a skin worked out anew while it grows: slack and pear-shaped at first, rounder, paler and tighter the more gas is in it, always
    /// exactly as wide as the multiplier says (<see cref="BalloonTable.Radius"/>). It bursts into shreds that fly from where the skin was.
    /// Everything it does before the bang comes from the multiplier alone, which everybody reads: it can't give the pop away.
    /// Unity space, the origin on the floor under the balloon, +Z toward the players.
    /// </summary>
    internal sealed class BalloonLook
    {
        const int Rings = 30, Segs = 40;
        /// <summary>The nozzle's mouth over the floor.</summary>
        public const float Mouth = 1.32f;
        static readonly Color Slack = new Color(0.62f, 0.02f, 0.07f), Taut = new Color(1.0f, 0.16f, 0.20f);

        readonly Transform _root;
        public readonly GameObject Go;
        readonly Transform _needle, _plunger;
        float _stroke, _beat;
        readonly Mesh _skin, _shine;
        readonly Material _rubber;
        readonly Vector3[] _v = new Vector3[(Rings + 1) * (Segs + 1)], _n = new Vector3[(Rings + 1) * (Segs + 1)];
        readonly V2[] _prof = new V2[Rings + 1], _pn = new V2[Rings + 1];
        const int Su = 9, Sv = 9;
        readonly Vector3[] _sv = new Vector3[2 * Su * Sv];
        readonly GameObject _rag;
        readonly (Transform T, Vector3 V, Vector3 Axis, float Spin, float Size)[] _shred = new (Transform, Vector3, Vector3, float, float)[18];
        readonly ParticleSystem _bits;
        float _shredT = -1f, _fresh = 1f, _clock, _press;
        bool _was;

        public BalloonLook(Transform parent, Vector3 floor)
        {
            _root = new GameObject("balloon look").transform;
            _root.SetParent(parent, false);
            _root.localPosition = floor;
            _needle = Tank();
            _plunger = Pump();

            Go = new GameObject("balloon skin");
            Go.transform.SetParent(_root, false);
            Go.transform.localPosition = new Vector3(0, Mouth - 0.03f, 0);
            _rubber = Mats.Glowing(Slack, Slack * 0.12f, "balloon rubber");
            _rubber.mainTexture = Shade();
            _rubber.SetFloat("_Smoothness", 0.93f);
            _skin = Grid("balloon skin", Rings + 1, Segs + 1, null);
            Go.AddComponent<MeshFilter>().sharedMesh = _skin;
            var r = Go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _rubber;
            r.shadowCastingMode = ShadowCastingMode.On;
            // the two windows of light on it
            var sc = new Color[2 * Su * Sv];
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < Sv; i++)
                    for (int j = 0; j < Su; j++)
                    {
                        float a = Edge(i / (Sv - 1f)) * Edge(j / (Su - 1f));
                        sc[k * Su * Sv + i * Su + j] = k == 0 ? new Color(1f, 0.93f, 0.9f, 0.55f * a) : new Color(1f, 0.55f, 0.4f, 0.16f * a);
                    }
            _shine = Grid("balloon shine", Sv, Su, sc, 2);
            var sg = new GameObject("balloon shine");
            sg.transform.SetParent(Go.transform, false);
            sg.AddComponent<MeshFilter>().sharedMesh = _shine;
            var sr = sg.AddComponent<MeshRenderer>();
            sr.sharedMaterial = WingMats.Glow;
            sr.shadowCastingMode = ShadowCastingMode.Off;

            // the torn end left on the nozzle, and the shreds
            var rag = new WingPile();
            int f0 = rag.Count;
            rag.Lathe(_rubber, new[] { new V2(0.052f, 0f), new V2(0.05f, 0.05f), new V2(0.075f, 0.09f), new V2(0.10f, 0.07f), new V2(0.115f, 0.03f), new V2(0.105f, 0.03f), new V2(0.07f, 0.08f), new V2(0.045f, 0.05f) }, Vector3.zero, Color.white, null, 18);
            rag.Bend(f0, p => { float a = Mathf.Atan2(p.z, p.x), d = new V2(p.x, p.z).magnitude; return p + Vector3.up * ((d - 0.05f) * (0.9f * Mathf.Sin(a * 3f) + 0.7f * Mathf.Sin(a * 7f + 1f))); });
            _rag = rag.Put(_root, "balloon rag");
            _rag.transform.localPosition = new Vector3(0, Mouth - 0.03f, 0);
            _rag.SetActive(false);
            var sm = ShredMesh();
            for (int i = 0; i < _shred.Length; i++)
            {
                var g = new GameObject("balloon shred");
                g.transform.SetParent(_root, false);
                g.AddComponent<MeshFilter>().sharedMesh = sm;
                var mr = g.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _rubber;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                g.SetActive(false);
                _shred[i].T = g.transform;
            }
            _bits = WingMats.Bits(_root, "balloon bits", 90, new Color(0.75f, 0.45f, 0.12f), new Color(0.6f, 0.05f, 0.08f), 4.6f, 0.05f, 2.4f, 0.45f, 0.35f);
            Shape((float)BalloonTable.Radius(1.0));
        }

        static float Edge(float u) => Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 5f);

        /// <summary>The tank: a turned foot, an oxblood enamel body in brass bands, a shoulder, the valve and its wheel, a gauge. Returns the needle.</summary>
        Transform Tank()
        {
            var p = new WingPile();
            var brass = WingMats.Brass;
            var body = WingMats.Lacquer(new Color(0.20f, 0.018f, 0.03f), "balloon tank");
            p.Lathe(WingMats.Wood, new[] { new V2(0, 0), new V2(0.52f, 0), new V2(0.52f, 0), new V2(0.52f, 0.06f), new V2(0.49f, 0.09f), new V2(0.49f, 0.09f), new V2(0, 0.09f) }, Vector3.zero, Color.white, null, 40);
            p.Lathe(brass, new[] { new V2(0.455f, 0.09f), new V2(0.47f, 0.12f), new V2(0.455f, 0.155f), new V2(0.43f, 0.165f) }, Vector3.zero, Color.white, null, 40);
            p.Lathe(body, new[] { new V2(0.425f, 0.14f), new V2(0.425f, 0.80f), new V2(0.415f, 0.88f), new V2(0.38f, 0.96f), new V2(0.31f, 1.03f), new V2(0.22f, 1.075f), new V2(0.13f, 1.10f) }, Vector3.zero, Color.white, null, 40);
            foreach (float y in new[] { 0.30f, 0.78f })
            {
                p.Lathe(brass, new[] { new V2(0.42f, -0.035f), new V2(0.437f, -0.028f), new V2(0.441f, 0f), new V2(0.437f, 0.028f), new V2(0.42f, 0.035f) }, new Vector3(0, y, 0), Color.white, null, 40);
                for (int i = 0; i < 20; i++)
                {
                    float a = i * Mathf.PI / 10f;
                    p.Ball(brass, 0.011f, new Vector3(Mathf.Cos(a) * 0.441f, y, Mathf.Sin(a) * 0.441f), Color.white, null, 8);
                }
            }
            // the neck, the valve body, the nozzle
            p.Lathe(brass, new[] { new V2(0.17f, 1.075f), new V2(0.175f, 1.10f), new V2(0.12f, 1.115f), new V2(0.085f, 1.12f), new V2(0.085f, 1.12f), new V2(0.085f, 1.20f), new V2(0.095f, 1.205f), new V2(0.095f, 1.225f), new V2(0.05f, 1.24f),
                new V2(0.04f, 1.27f), new V2(0.04f, 1.30f), new V2(0.05f, 1.31f), new V2(0.05f, Mouth), new V2(0.03f, Mouth) }, Vector3.zero, Color.white, null, 24);
            p.Rod(brass, new Vector3(-0.08f, 1.16f, 0), new Vector3(-0.20f, 1.16f, 0), 0.022f, 0.016f, Color.white, 12);
            var wheel = new List<Vector3>();
            for (int i = 0; i <= 24; i++)
                wheel.Add(new Vector3(-0.19f, 1.16f + Mathf.Sin(i * Mathf.PI / 12f) * 0.075f, Mathf.Cos(i * Mathf.PI / 12f) * 0.075f));
            var red = WingMats.Lacquer(new Color(0.45f, 0.02f, 0.02f), "balloon wheel");
            p.Tube(red, wheel, 0.011f, Color.white);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 4f;
                var d = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a)) * 0.075f;
                p.Rod(red, new Vector3(-0.19f, 1.16f, 0) - d, new Vector3(-0.19f, 1.16f, 0) + d, 0.006f, 0.006f, Color.white, 6);
            }
            // the gauge on the shoulder, tipped up to the players
            var at = new Vector3(0, 1.10f, 0.30f);
            var tilt = Quaternion.Euler(62f, 0, 0);
            p.Rod(brass, new Vector3(0, 0.96f, 0.26f), at, 0.03f, 0.03f, Color.white, 12);
            p.Lathe(brass, new[] { new V2(0, -0.03f), new V2(0.10f, -0.03f), new V2(0.125f, -0.01f), new V2(0.125f, 0.02f), new V2(0.112f, 0.028f), new V2(0.106f, 0.016f) }, at, Color.white, tilt, 32);
            p.At = Matrix4x4.TRS(at, tilt, Vector3.one);
            p.Lathe(WingMats.Lum, new[] { new V2(0.107f, 0.014f), new V2(0, 0.014f) }, Vector3.zero, new Color(0.42f, 0.37f, 0.27f), Quaternion.identity, 32);
            for (int i = 0; i <= 10; i++)
            {
                float a = (-130f + 26f * i) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
                var s = Vector3.Cross(Vector3.up, d);
                var c = i >= 8 ? new Color(0.5f, 0.02f, 0.02f) : new Color(0.03f, 0.02f, 0.02f);
                float w = i % 5 == 0 ? 0.004f : 0.002f, y = 0.0155f;
                p.Quad(WingMats.Lum, d * 0.078f - s * w + Vector3.up * y, d * 0.078f + s * w + Vector3.up * y, d * 0.1f + s * w + Vector3.up * y, d * 0.1f - s * w + Vector3.up * y, Vector3.up, c);
            }
            p.Put(_root, "balloon tank", true);
            var nd = new GameObject("balloon needle").transform;
            nd.SetParent(_root, false);
            nd.localPosition = at;
            nd.localRotation = tilt;
            var np = new WingPile();
            np.Quad(WingMats.Lum, new Vector3(-0.005f, 0.019f, 0.02f), new Vector3(0.005f, 0.019f, 0.02f), new Vector3(0.0012f, 0.019f, -0.088f), new Vector3(-0.0012f, 0.019f, -0.088f), Vector3.up, new Color(0.35f, 0.02f, 0.02f));
            np.Lathe(WingMats.Brass, new[] { new V2(0.012f, 0.015f), new V2(0.011f, 0.024f), new V2(0, 0.027f) }, Vector3.zero, Color.white, null, 12);
            var hand = np.Put(nd, "balloon needle hand").transform;
            return hand;
        }

        /// <summary>The pump beside the tank: a brass barrel, a pipe into the shoulder, a rod with a turned wooden handle that goes up and
        /// down while the balloon fills. Returns the rod.</summary>
        Transform Pump()
        {
            var brass = WingMats.Brass;
            var at = new Vector3(0.40f, 0, 0.22f);
            var p = new WingPile();
            p.Lathe(brass, new[] { new V2(0, 0.09f), new V2(0.085f, 0.09f), new V2(0.085f, 0.11f), new V2(0.062f, 0.125f), new V2(0.062f, 0.125f), new V2(0.062f, 0.92f), new V2(0.070f, 0.925f), new V2(0.070f, 0.955f), new V2(0.045f, 0.975f), new V2(0.022f, 0.985f), new V2(0.022f, 1.0f), new V2(0, 1.0f) }, at, Color.white, null, 24);
            foreach (float y in new[] { 0.34f, 0.66f })
                p.Lathe(brass, new[] { new V2(0.062f, -0.016f), new V2(0.069f, 0f), new V2(0.062f, 0.016f) }, at + Vector3.up * y, Color.white, null, 24);
            p.Tube(brass, new[] { at + new Vector3(0, 0.16f, 0.06f), at + new Vector3(0.05f, 0.18f, 0.09f), at + new Vector3(0.09f, 0.30f, 0.07f), at + new Vector3(0.09f, 0.70f, 0.02f), at + new Vector3(0.05f, 0.93f, -0.05f), at + new Vector3(-0.07f, 1.02f, -0.10f), at + new Vector3(-0.24f, 1.06f, -0.17f) }, 0.014f, Color.white, 10);
            p.Put(_root, "balloon pump");
            var rod = new WingPile();
            rod.Rod(WingMats.Steel, new Vector3(0, -0.30f, 0), new Vector3(0, 0.085f, 0), 0.0105f, 0.0105f, Color.white, 12);
            rod.Lathe(brass, new[] { new V2(0.0105f, 0.055f), new V2(0.022f, 0.065f), new V2(0.022f, 0.105f), new V2(0, 0.112f) }, Vector3.zero, Color.white, null, 14);
            rod.Lathe(WingMats.Wood, new[] { new V2(0, -0.13f), new V2(0.014f, -0.128f), new V2(0.022f, -0.10f), new V2(0.017f, -0.03f), new V2(0.017f, 0.03f), new V2(0.022f, 0.10f), new V2(0.014f, 0.128f), new V2(0, 0.13f) }, new Vector3(0, 0.088f, 0), Color.white, Quaternion.Euler(0, 0, 90f), 16);
            var t = rod.Put(_root, "balloon plunger").transform;
            t.localPosition = at + Vector3.up * 1.0f;
            return t;
        }

        /// <summary>The rubber's shade from the neck (thick, dark) to the crown.</summary>
        static Texture2D Shade()
        {
            var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { name = "balloon shade", wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++)
            {
                float k = Mathf.Lerp(0.42f, 1f, Mathf.SmoothStep(0f, 1f, i / 63f * 1.7f));
                t.SetPixel(0, i, new Color(k, k, k));
            }
            t.Apply(false, true);
            return t;
        }

        static Mesh Grid(string name, int rows, int cols, Color[]? c, int n = 1)
        {
            var m = new Mesh { name = name };
            m.MarkDynamic();
            var v = new Vector3[rows * cols * n];
            var uv = new V2[v.Length];
            var t = new List<int>();
            for (int k = 0; k < n; k++)
                for (int i = 0; i < rows; i++)
                    for (int j = 0; j < cols; j++)
                    {
                        int a = k * rows * cols + i * cols + j;
                        uv[a] = new V2((float)j / (cols - 1), (float)i / (rows - 1));
                        if (i + 1 < rows && j + 1 < cols)
                            t.AddRange(new[] { a, a + cols, a + cols + 1, a, a + cols + 1, a + 1 });
                    }
            m.vertices = v;
            m.uv = uv;
            if (c != null)
                m.colors = c;
            m.SetTriangles(t, 0);
            return m;
        }

        static Mesh ShredMesh()
        {
            const int N = 6;
            var v = new List<Vector3>();
            var uv = new List<V2>();
            var t = new List<int>();
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < N; i++)
                    for (int j = 0; j < N; j++)
                    {
                        float x = i / (N - 1f) - 0.5f, y = j / (N - 1f) - 0.5f;
                        x *= 0.45f + 0.75f * (y + 0.5f) + 0.12f * Mathf.Sin(j * 2.3f);
                        y += 0.09f * Mathf.Sin(i * 2.9f + 1f);
                        int a = v.Count;
                        v.Add(new Vector3(x, y, -0.55f * (x * x + y * y)));
                        uv.Add(new V2(0.5f, 0.8f));
                        if (i + 1 < N && j + 1 < N)
                            t.AddRange(side == 0 ? new[] { a, a + N, a + N + 1, a, a + N + 1, a + 1 } : new[] { a, a + N + 1, a + N, a, a + 1, a + N + 1 });
                    }
            var m = new Mesh { name = "balloon shred" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The skin at radius r: 2 r wide, 2.2 r tall from the nozzle's mouth.</summary>
        void Shape(float r)
        {
            float tight = Mathf.Clamp01((r - 0.45f) / 0.9f), h = r * 2.2f, neck = 0.052f + 0.012f * Mathf.Max(0f, r - 0.45f);
            float mid = h * Mathf.Lerp(0.61f, 0.555f, tight), pinch = Mathf.Lerp(0.26f, 0.08f, tight);
            for (int i = 0; i <= Rings; i++)
            {
                float a = Mathf.PI * (1f - (float)i / Rings), c = Mathf.Cos(a), s = Mathf.Sin(a);   // (from the neck up)
                float x, y;
                if (c < 0f)
                {
                    x = r * s * (1f - pinch * c * c);
                    x = Mathf.Sqrt(x * x + neck * neck * c * c);
                    y = 0.03f + (mid - 0.03f) * (1f + c);
                }
                else
                {
                    x = r * s;
                    y = mid + (h - mid) * c;
                }
                _prof[i] = new V2(x, y);
            }
            for (int i = 0; i <= Rings; i++)
            {
                var d = _prof[Mathf.Min(i + 1, Rings)] - _prof[Mathf.Max(i - 1, 0)];
                _pn[i] = i == Rings ? V2.up : new V2(d.y, -d.x).normalized;
            }
            for (int i = 0; i <= Rings; i++)
                for (int j = 0; j <= Segs; j++)
                {
                    float a = j * Mathf.PI * 2f / Segs, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    int k = i * (Segs + 1) + j;
                    _v[k] = new Vector3(_prof[i].x * c, _prof[i].y, _prof[i].x * s);
                    _n[k] = new Vector3(_pn[i].x * c, _pn[i].y, _pn[i].x * s);
                }
            _skin.vertices = _v;
            _skin.normals = _n;
            _skin.RecalculateBounds();
            // the lights on it: a tall window up on the left, a warm one low on the right
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < Sv; i++)
                    for (int j = 0; j < Su; j++)
                    {
                        float u = j / (Su - 1f), w = i / (Sv - 1f);
                        float row = (k == 0 ? Mathf.Lerp(0.66f, 0.84f, w) : Mathf.Lerp(0.26f, 0.44f, w)) * Rings;
                        float az = (k == 0 ? Mathf.Lerp(138f, 114f, u) : Mathf.Lerp(62f, 24f, u)) * Mathf.Deg2Rad;
                        int q = Mathf.Min((int)row, Rings - 1);
                        var pr = V2.Lerp(_prof[q], _prof[q + 1], row - q);
                        var pn = V2.Lerp(_pn[q], _pn[q + 1], row - q);
                        pr += pn * (0.004f + r * 0.003f);
                        _sv[k * Su * Sv + i * Su + j] = new Vector3(pr.x * Mathf.Cos(az), pr.y, pr.x * Mathf.Sin(az));
                    }
            _shine.vertices = _sv;
            _shine.RecalculateBounds();
        }

        /// <summary>One drawn frame: the multiplier as it stands (not rounded, so it swells evenly), whether it's rising, gone, and at what it went.</summary>
        public void Tick(double dt, double m, bool rising, bool popped, double poppedAt)
        {
            float d = Mathf.Min((float)dt, 0.1f);
            _clock += d;
            if (popped && !_was)
                Burst((float)BalloonTable.Radius(Math.Max(1.0, poppedAt)), poppedAt >= 1.0);
            if (!popped && _was)
                _fresh = 0f;
            _was = popped;
            Go.SetActive(!popped);
            _rag.SetActive(popped);
            float full = Mathf.Clamp01((float)(Math.Log(Math.Max(1.0, m)) / Math.Log(20.0)));
            // the gauge follows the multiplier; it falls back when the gas is gone
            float want = popped ? 0f : full;
            _press = rising ? want : Mathf.Lerp(_press, want, 1f - Mathf.Exp(-4f * d));
            _needle.localRotation = Quaternion.Euler(0, 0f - 130f + 260f * _press, 0);
            // the pump: one easy stroke a second and a bit while the gas goes in
            _beat = rising ? _beat + d : 0f;
            _stroke = Mathf.Lerp(_stroke, rising ? 0.5f - 0.5f * Mathf.Cos(_beat * 5.2f) : 0f, rising ? 1f : 1f - Mathf.Exp(-5f * d));
            _plunger.localPosition = new Vector3(0.40f, 1.0f + 0.20f * _stroke, 0.22f);
            if (!popped)
            {
                float r = (float)BalloonTable.Radius(m), size = 1f;
                if (_fresh < 1f)
                {
                    _fresh = Mathf.Min(1f, _fresh + d / 0.8f);   // (a new one is pulled over the nozzle and filled)
                    size = Mathf.Lerp(0.12f, 1f, 1f - Mathf.Pow(1f - _fresh, 3f));
                }
                float tight = Mathf.Clamp01((r - 0.45f) / 0.9f);
                Shape(r * size);
                // it stirs a little on its nozzle, less the tighter it is
                float sway = Mathf.Lerp(1.6f, 0.7f, tight);
                Go.transform.localRotation = Quaternion.Euler(Mathf.Sin(_clock * 1.1f) * sway, 0, Mathf.Sin(_clock * 0.83f + 1f) * sway);
                var col = Color.Lerp(Slack, Taut, tight);
                _rubber.color = col;
                _rubber.SetColor("_EmissionColor", col * Mathf.Lerp(0.10f, 0.42f, tight));
            }
            if (_shredT >= 0f)
                Fly(d);
        }

        void Burst(float r, bool show)
        {
            if (!show)
                return;   // (walked in on it: it's gone already)
            var rnd = new System.Random((int)(_clock * 1000f));
            float R() => (float)rnd.NextDouble();
            var mid = new Vector3(0, Mouth + r * 1.2f, 0);
            for (int i = 0; i < _shred.Length; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / _shred.Length, a = i * 2.39996f, q = Mathf.Sqrt(1f - y * y);
                var dir = new Vector3(q * Mathf.Cos(a), y, q * Mathf.Sin(a));
                var t = _shred[i].T;
                t.localPosition = mid + dir * r;
                t.localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, R() * 360f);
                _shred[i].V = dir * (2.6f + 2.2f * R()) + Vector3.up * 0.8f;
                _shred[i].Axis = new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized;
                _shred[i].Spin = 120f + 160f * R();
                _shred[i].Size = r * (0.75f + 0.45f * R());
                t.gameObject.SetActive(true);
            }
            _shredT = 0f;
            _bits.transform.localPosition = mid;
            var sh = _bits.shape;
            sh.radius = r * 0.8f;
            _bits.Clear();
            _bits.Play();
            Fly(0f);
        }

        void Fly(float dt)
        {
            _shredT += dt;
            bool over = _shredT > 1.9f;
            float snap = Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(_shredT / 0.09f)), fade = Mathf.Clamp01((1.9f - _shredT) / 0.5f);
            for (int i = 0; i < _shred.Length; i++)
            {
                var t = _shred[i].T;
                if (over)
                {
                    t.gameObject.SetActive(false);
                    continue;
                }
                var v = _shred[i].V;
                v *= Mathf.Exp(-2.4f * dt);
                v += Vector3.down * (4.2f * dt);
                _shred[i].V = v;
                var p = t.localPosition + v * dt;
                if (p.y < 0.03f)
                {
                    p.y = 0.03f;
                    _shred[i].V = Vector3.zero;
                }
                else
                    t.localRotation = Quaternion.AngleAxis(_shred[i].Spin * dt, _shred[i].Axis) * t.localRotation;
                t.localPosition = p;
                float s = _shred[i].Size * snap * fade;
                t.localScale = new Vector3(s * 0.7f, s, s);
            }
            if (over)
                _shredT = -1f;
        }
    }
}
