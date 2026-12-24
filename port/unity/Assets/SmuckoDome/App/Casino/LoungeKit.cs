using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The small things on the lounge's games (2026-12-22, the owner's people: "looks like a computer menu in a gothic lounge"): lettering
    /// cut into brass or chalked on slate, a brass plate on dark wood with real push buttons, and the house's chips, laid down in stacks
    /// for a stake.
    /// </summary>
    public static class LoungeKit
    {
        static TMP_FontAsset? _serif;
        static bool _tried;

        /// <summary>The engraver's letters: Noto Serif Display (Resources/Lounge/LoungeSerif.ttf, OFL), made into a text font once here; the
        /// game's own font without it.</summary>
        static TMP_FontAsset? Serif()
        {
            if (_tried)
                return _serif;
            _tried = true;
            try
            {
                var f = Resources.Load<Font>("Lounge/LoungeSerif");
                _serif = f != null ? TMP_FontAsset.CreateFontAsset(f, 72, 8, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024) : null;
                if (_serif != null && WorldText.Font != null)
                    _serif.material.shader = WorldText.Font.material.shader;   // (the shader the build has)
            }
            catch (Exception e)
            {
                Debug.LogWarning("lounge letters: " + e.Message);
                _serif = null;
            }
            return _serif;
        }

        /// <summary>A line of letters h metres tall on a face (world point, its normal, its up; Godot space). align -1 left, 0 middle, 1 right.</summary>
        public static TextMeshPro? Letters(Transform parent, Vec3 at, Vec3 normal, Vec3 up, float h, Color col, int align = 0)
        {
            if (!Bld.Draws)
                return null;
            var g = new GameObject("letters");
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(at.ToUnity(), WorldText.Facing(normal.ToUnity(), up.ToUnity()));
            var t = g.AddComponent<TextMeshPro>();
            var f = Serif() ?? WorldText.Font;
            if (f != null)
                t.font = f;
            t.fontSize = h * 10f;
            t.color = col;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = align < 0 ? TextAlignmentOptions.MidlineLeft : align > 0 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Midline;
            t.rectTransform.sizeDelta = new Vector2(0.01f, 0.01f);
            t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        public static readonly Color Cut = new Color(0.02f, 0.008f, 0.004f), Chalk = new Color(0.86f, 0.83f, 0.75f), ChalkDim = new Color(0.6f, 0.58f, 0.52f);
        static readonly Rgba Brass = new Rgba(0.50f, 0.36f, 0.16f), Mahogany = new Rgba(0.13f, 0.045f, 0.028f);

        /// <summary>A slab on a face: size (right, up, thick), its front at `at` + off along the normal.</summary>
        static GameObject? Slab(Transform t, Vec3 at, Vec3 n, Vec3 up, Vec3 size, float off, Rgba col, float rough, float metal)
        {
            var g = CasinoRoom.VBox(t, size, default, col);
            if (g == null)
                return null;
            g.transform.SetPositionAndRotation((at + n * (off - size.Z * 0.5f)).ToUnity(), Quaternion.LookRotation(-n.ToUnity(), up.ToUnity()));
            CasinoRoom.Shade(g, rough, metal);
            return g;
        }

        /// <summary>The plate: worn brass on mahogany, a moulding round it, a screw in each corner.</summary>
        public static void Plate(Transform t, Vec3 at, Vec3 n, Vec3 right, float w, float h)
        {
            var up = Vec3.Cross(n, right);
            Slab(t, at, n, up, new Vec3(w + 0.05f, h + 0.05f, 0.02f), -0.006f, Mahogany, 0.32f, 0f);
            Slab(t, at, n, up, new Vec3(w + 0.028f, h + 0.028f, 0.014f), -0.003f, Mahogany.Darkened(0.25), 0.28f, 0f);
            Slab(t, at, n, up, new Vec3(w, h, 0.01f), 0f, new Rgba(0.58f, 0.47f, 0.30f), 0.42f, 0.4f);   // (polished pale: the letters have to read in red light)
            // a fine line cut round it
            foreach (float s in new[] { -1f, 1f })
            {
                Slab(t, at + up * (s * (h * 0.5f - 0.007f)), n, up, new Vec3(w - 0.014f, 0.0011f, 0.001f), 0.0004f, new Rgba(0.12f, 0.06f, 0.03f), 0.8f, 0f);
                Slab(t, at + right * (s * (w * 0.5f - 0.007f)), n, up, new Vec3(0.0011f, h - 0.014f, 0.001f), 0.0004f, new Rgba(0.12f, 0.06f, 0.03f), 0.8f, 0f);
                foreach (float r in new[] { -1f, 1f })
                {
                    var g = CasinoRoom.Ball(t, 0.0042f, default, Brass.Darkened(0.35), 0.45f);
                    if (g == null)
                        continue;
                    g.transform.SetPositionAndRotation((at + up * (s * (h * 0.5f - 0.014f)) + right * (r * (w * 0.5f - 0.014f))).ToUnity(), Quaternion.FromToRotation(Vector3.up, n.ToUnity()));
                    CasinoRoom.Shade(g, 0.3f, 0.9f);
                }
            }
        }

        static Mesh? _dome;

        /// <summary>A push button to press: a turned collar and a domed cap (the cap is what dips). Under the button's own root (+Y out).</summary>
        public static GameObject? Push(Transform root, float r, Rgba col, float metal)
        {
            if (!Bld.Draws)
                return null;
            var collar = CasinoRoom.VCyl(root, r * 1.32f, 0.006f, new Vec3(0, 0.001f, 0), Brass.Darkened(0.3));
            CasinoRoom.Shade(collar, 0.3f, 0.9f);
            var g = new GameObject("cap");
            g.transform.SetParent(root, false);
            g.transform.localScale = new Vector3(r, 0.012f, r);
            g.AddComponent<MeshFilter>().sharedMesh = _dome != null ? _dome : _dome = Dome();
            var m = Mats.Lit(new Color(col.R, col.G, col.B), "push");
            m.SetFloat("_Smoothness", metal > 0.5f ? 0.72f : 0.88f);
            m.SetFloat("_Metallic", metal);
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>A button's cap: a straight side and a shallow crown, radius 1, from -0.5 to 0.5 or so in y.</summary>
        static Mesh Dome()
        {
            const int N = 28;
            var ring = new (float R, float Y)[] { (1f, -0.5f), (1f, 0.12f), (0.97f, 0.24f), (0.86f, 0.36f), (0.62f, 0.45f), (0.3f, 0.49f), (0f, 0.5f) };
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int k = 0; k < ring.Length; k++)
                for (int i = 0; i <= N; i++)
                {
                    float a = Mathf.PI * 2f * i / N;
                    v.Add(new Vector3(Mathf.Cos(a) * ring[k].R, ring[k].Y, Mathf.Sin(a) * ring[k].R));
                    if (k + 1 < ring.Length && i < N)
                    {
                        int b = k * (N + 1) + i;
                        t.AddRange(new[] { b, b + N + 1, b + 1, b + 1, b + N + 1, b + N + 2 });
                    }
                }
            var m = new Mesh { name = "push" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            SmuckoDome.Game.World.MeshCheck.Heal(m);
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ chips

        static readonly (long V, Color C)[] Chips =
        {
            (500, new Color(0.23f, 0.07f, 0.30f)), (100, new Color(0.03f, 0.03f, 0.035f)), (25, new Color(0.04f, 0.22f, 0.11f)), (5, new Color(0.42f, 0.04f, 0.045f)),
        };
        const float ChipR = 0.0195f, ChipH = 0.0034f;

        /// <summary>A stake as chips, biggest at the bottom, not quite square on each other; replaces what was there.</summary>
        public static void Stack(Transform root, long chips)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(root.GetChild(i).gameObject);
            if (!Bld.Draws)
                return;
            int n = 0;
            foreach (var (v, c) in Chips)
                for (; chips >= v; chips -= v, n++)
                {
                    var g = new GameObject("chip" + v);
                    g.transform.SetParent(root, false);
                    g.transform.localPosition = new Vector3(Mathf.Sin(n * 2.4f) * 0.0014f, ChipH * (n + 0.5f), Mathf.Cos(n * 3.1f) * 0.0014f);
                    g.transform.localRotation = Quaternion.Euler(0, n * 37f, 0);
                    CasinoRoom.Shade(CasinoRoom.VCyl(g.transform, ChipR, ChipH * 0.96f, default, new Rgba(c.r, c.g, c.b)), 0.45f);
                    // the edge's ivory inserts and the face's ring
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * 60f;
                        var e = CasinoRoom.VBox(g.transform, new Vec3(0.0072f, ChipH * 0.99f, 0.0052f), default, new Rgba(0.78f, 0.72f, 0.58f));
                        if (e == null)
                            continue;
                        e.transform.localRotation = Quaternion.Euler(0, a, 0);
                        e.transform.localPosition = Quaternion.Euler(0, a, 0) * new Vector3(0, 0, ChipR - 0.0025f);
                        CasinoRoom.Shade(e, 0.5f);
                    }
                    CasinoRoom.Shade(CasinoRoom.VCyl(g.transform, ChipR * 0.56f, ChipH * 1.03f, default, new Rgba(0.70f, 0.62f, 0.46f)), 0.5f);
                }
        }
    }
}
