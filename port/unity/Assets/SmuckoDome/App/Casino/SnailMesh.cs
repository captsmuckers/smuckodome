using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// A racing snail (2026-12-23), made in code: a wet body on a broad foot that crawls in waves, two eye stalks and two feelers, a coiled,
    /// ribbed shell in its lane's lacquer with a stripe. In its own space the head looks to -x, the shell's coil to +z (Unity), the foot
    /// lies on y = 0. <see cref="Crawl"/> bends the body: the wave goes with the way travelled, so the foot doesn't skate.
    /// </summary>
    public sealed class SnailMesh
    {
        const int Sect = 26, Ring = 16;
        /// <summary>How big it is drawn, and how far its nose is in front of its middle.</summary>
        public const float Size = 1.2f, Nose = 0.20f * Size;
        /// <summary>The shell's middle (its coil's centre), for the number: x, y, and the front of the coil's tip, z.</summary>
        public static readonly Vector3 Badge = new Vector3(0.035f, 0.135f, 0.092f) * Size;

        public readonly Transform Root, Head;
        readonly Transform _shell;
        readonly Mesh _body;
        readonly Vector3[] _v = new Vector3[Sect * Ring + 2];
        static readonly Mesh?[] _shellMesh = new Mesh?[1];
        static Material? _skin, _eye;

        static Material Skin
        {
            get
            {
                if (_skin != null)
                    return _skin;
                _skin = Mats.Lit(new Color(0.50f, 0.40f, 0.27f), "snail skin");
                _skin.SetFloat("_Smoothness", 0.78f);
                return _skin;
            }
        }

        public SnailMesh(Transform parent, Rgba col, string name)
        {
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            Root.localScale = Vector3.one * Size;
            _body = new Mesh { name = "snail body" };
            _body.MarkDynamic();
            Bend(0f, 0f, 1f);
            var tri = new List<int>();
            for (int i = 0; i + 1 < Sect; i++)
                for (int k = 0; k < Ring; k++)
                {
                    int a = i * Ring + k, b = i * Ring + (k + 1) % Ring, c = a + Ring, d = b + Ring;
                    tri.AddRange(new[] { a, b, d, a, d, c });
                }
            for (int k = 0; k < Ring; k++)
            {
                tri.AddRange(new[] { Sect * Ring, (k + 1) % Ring, k });
                tri.AddRange(new[] { Sect * Ring + 1, (Sect - 1) * Ring + k, (Sect - 1) * Ring + (k + 1) % Ring });
            }
            _body.vertices = _v;
            _body.SetTriangles(tri, 0);
            _body.RecalculateNormals();
            // (outside out: the top of the back must look up)
            if (_body.normals[Sect / 2 * Ring + Ring / 4].y < 0f)
            {
                for (int i = 0; i < tri.Count; i += 3)
                    (tri[i + 1], tri[i + 2]) = (tri[i + 2], tri[i + 1]);
                _body.SetTriangles(tri, 0);
                _body.RecalculateNormals();
            }
            _body.bounds = new Bounds(new Vector3(0, 0.08f, 0), new Vector3(0.6f, 0.4f, 0.3f));
            Part("body", Root, _body, Skin);

            _shell = new GameObject("shell").transform;
            _shell.SetParent(Root, false);
            _shell.localPosition = new Vector3(0.035f, 0.135f, 0f);
            var deep = new Rgba(col.R * col.R * 0.85f, col.G * col.G * 0.85f, col.B * col.B * 0.85f);
            Part("coil", _shell, Shell(), CasinoKit.Lacquer(deep), CasinoKit.Lacquer(new Rgba(deep.R * 0.28f + 0.02f, deep.G * 0.28f + 0.015f, deep.B * 0.28f + 0.01f)));

            // the head's stalks, on a pivot of their own at the neck: they draw in and sway
            Head = new GameObject("head").transform;
            Head.SetParent(Root, false);
            Head.localPosition = new Vector3(-0.165f, 0.085f, 0f);
            var hb = new KitBuilder(Head, default, default, "stalks");
            _eye ??= CasinoKit.Lacquer(new Rgba(0.02f, 0.02f, 0.025f));
            foreach (float s in new[] { -1f, 1f })
            {
                hb.Bar(Skin, new[] { V(0.012f, -0.02f, s * 0.014f), V(-0.008f, 0.025f, s * 0.022f), V(-0.022f, 0.065f, s * 0.033f), V(-0.040f, 0.098f, s * 0.040f) }, 0.0125f, 0.0125f, false, 10);
                hb.Ball(Skin, 0.0125f, V(-0.041f, 0.101f, s * 0.041f), 1f, 14);
                hb.Ball(_eye, 0.0085f, V(-0.048f, 0.105f, s * 0.043f), 1f, 12);
                hb.Bar(Skin, new[] { V(-0.012f, -0.035f, s * 0.014f), V(-0.034f, -0.040f, s * 0.022f), V(-0.047f, -0.052f, s * 0.025f) }, 0.009f, 0.009f, false, 8);
            }
            hb.Done();
        }

        static System.Numerics.Vector3 V(float x, float y, float z) => new System.Numerics.Vector3(x, y, z);

        static void Part(string name, Transform p, Mesh m, params Material[] mats)
        {
            var g = new GameObject(name);
            g.transform.SetParent(p, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        /// <summary>The coil: a tube that winds in and out to the side, its whorls lying on each other, fine ribs across it; a dark stripe
        /// round its keel (the second submesh).</summary>
        static Mesh Shell()
        {
            if (_shellMesh[0] is Mesh made && made != null)
                return made;
            const int steps = 190, ring = 18;
            const float turns = 3.1f, shrink = 2.15f, r0 = 0.060f;
            float b = Mathf.Log(shrink) / (2f * Mathf.PI);
            var v = new List<Vector3>();
            var plain = new List<int>();
            var dark = new List<int>();
            Vector3 Mid(float th)
            {
                float r = r0 * Mathf.Exp(-b * th), a = -0.75f * Mathf.PI + th;   // (the mouth ends down at the neck)
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0.062f * (1f - Mathf.Exp(-b * th)));
            }
            for (int i = 0; i <= steps; i++)
            {
                float th = turns * 2f * Mathf.PI * i / steps;
                var m = Mid(th);
                var t = (Mid(th + 0.01f) - Mid(th - 0.01f)).normalized;
                var outw = new Vector3(m.x, m.y, 0f).normalized;
                outw = (outw - t * Vector3.Dot(outw, t)).normalized;
                var side = Vector3.Cross(t, outw);
                float rho = 0.046f * Mathf.Exp(-b * th) * (1f + 0.035f * Mathf.Cos(th * 20f)) * (i == 0 ? 0.80f : i < 4 ? 1.08f : 1f);
                for (int k = 0; k < ring; k++)
                {
                    float a = k * 2f * Mathf.PI / ring;
                    v.Add(m + outw * (Mathf.Cos(a) * rho) + side * (Mathf.Sin(a) * rho * 1.08f));
                }
            }
            for (int i = 0; i < steps; i++)
                for (int k = 0; k < ring; k++)
                {
                    int a = i * ring + k, c = i * ring + (k + 1) % ring;
                    (k == 2 || k == 3 || k == 14 || k == 15 ? dark : plain).AddRange(new[] { a, c, c + ring, a, c + ring, a + ring });
                }
            foreach (int end in new[] { 0, steps })
            {
                int o = v.Count;
                v.Add(Mid(turns * 2f * Mathf.PI * end / steps));
                for (int k = 0; k < ring; k++)
                {
                    int a = end * ring + k, c = end * ring + (k + 1) % ring;
                    dark.AddRange(end == 0 ? new[] { o, c, a } : new[] { o, a, c });
                }
            }
            var mesh = new Mesh { name = "snail shell", subMeshCount = 2 };
            mesh.SetVertices(v);
            mesh.SetTriangles(plain, 0);
            mesh.SetTriangles(dark, 1);
            mesh.RecalculateNormals();
            if (Vector3.Dot(mesh.normals[0], v[0] - Mid(0f)) < 0f)
            {
                for (int s = 0; s < 2; s++)
                {
                    var t = mesh.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                        (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                    mesh.SetTriangles(t, s);
                }
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            return (_shellMesh[0] = mesh)!;
        }

        /// <summary>The body's rings. ph: the wave's phase (radians); amp 0..1: how hard it crawls; outY 1 = the neck up, 0 = drawn in.</summary>
        void Bend(float ph, float amp, float outY)
        {
            for (int i = 0; i < Sect; i++)
            {
                float s = i / (Sect - 1f);   // (0 the tail, 1 the nose)
                float x = Mathf.Lerp(0.205f, Mathf.Lerp(-0.125f, -0.195f, outY), s);
                float tail = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s / 0.45f)), nose = Mathf.Sqrt(Mathf.Clamp01((1f - s) / 0.10f));
                float neck = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.85f, s));
                float wave = Mathf.Sin(ph + s * 9f) * amp;
                float w = Mathf.Lerp(0.004f, Mathf.Lerp(0.064f, 0.040f, neck), tail) * Mathf.Lerp(0.35f, 1f, nose) * (1f - 0.05f * wave);
                float h = Mathf.Lerp(0.006f, Mathf.Lerp(0.066f, 0.060f, neck), tail) * Mathf.Lerp(0.35f, 1f, nose) * (1f + 0.11f * wave);
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.74f, 1f, s)) * 0.050f * outY;
                x += 0.010f * Mathf.Cos(ph + s * 9f) * amp;
                for (int k = 0; k < Ring; k++)
                {
                    float a = k * 2f * Mathf.PI / Ring, c = Mathf.Cos(a), n = Mathf.Sin(a);
                    float foot = 1f + 0.30f * Mathf.Exp(-n * n * 14f) * (1f - neck * 0.5f);   // (the foot's skirt)
                    _v[i * Ring + k] = new Vector3(x, Mathf.Max(0.001f, lift + (n > 0f ? n * h : n * 0.012f) + 0.010f), c * w * foot);
                }
            }
            _v[Sect * Ring] = new Vector3(0.215f, 0.008f, 0f);
            _v[Sect * Ring + 1] = _v[(Sect - 1) * Ring + Ring / 4] + new Vector3(-0.012f, -0.022f, 0f);
        }

        /// <summary>One picture. way: metres travelled; amp 0..1 crawling; outY 1 awake, 0 drawn into its shell; t: a clock for the slow sway.</summary>
        public void Crawl(float way, float amp, float outY, float t)
        {
            float ph = way * 2f * Mathf.PI / 0.26f;
            Bend(ph, amp, outY);
            _body.vertices = _v;
            _body.RecalculateNormals();
            _shell.localPosition = new Vector3(0.035f + 0.004f * Mathf.Cos(ph) * amp, 0.135f + 0.004f * Mathf.Sin(ph) * amp - 0.022f * (1f - outY), 0f);
            Head.localPosition = new Vector3(Mathf.Lerp(-0.095f, -0.165f, outY), Mathf.Lerp(0.045f, 0.085f, outY), 0f);
            Head.localScale = Vector3.one * Mathf.Lerp(0.25f, 1f, outY);
            Head.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * 6f, Mathf.Sin(t * 0.63f) * 9f, Mathf.Sin(t * 0.77f + 1f) * 6f);
        }
    }
}
