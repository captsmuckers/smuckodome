using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using R = SmuckoDome.Core.Modes.CookoutLine.CookRules;

namespace SmuckoDome.Modes.CookoutLine
{
    /// <summary>
    /// DIRTY DINER: the food (2026-12-23). Seven things and three states of meat, told apart from the grill by shape before colour: a cut bun
    /// lies pale side up, a bun's top is a dark dome with seeds; meat is pink, brown with the grate's marks, or black with embers and ash;
    /// cheese is the only square one, lettuce the only ragged one, a tomato has its seeds, pickles are four little ones. The trays are their
    /// team's colour with a white plate. And the orders: a picture of the finished dish from the side, layer for layer as it's to be stacked.
    /// Drawing only, over the props' own colliders; a mesh each, made once. DinerLooks.Place.cs: the place.
    /// </summary>
    public static partial class DinerLooks
    {
        /// <summary>A call of the rules' as it's shown. A served dish ("RED: BACKYARD, perfect! (+2)  Bob"): who, how much and by whom ("RED +2  Bob"); its picture
        /// has just gone from the rail, nobody needs its name (the rules' names are Godot's: port/golden).</summary>
        public static string Say(string text)
        {
            foreach (var t in R.TeamNames)
            {
                if (text.StartsWith(t + " window: ", System.StringComparison.Ordinal))
                    return t + " hatch: " + text.Substring(t.Length + 9);
                if (!text.StartsWith(t + ": ", System.StringComparison.Ordinal))
                    continue;
                foreach (var how in new[] { "perfect", "sloppy" })
                {
                    string mark = ", " + how + "! (";
                    int at = text.IndexOf(mark, System.StringComparison.Ordinal), end = at < 0 ? -1 : text.IndexOf(')', at);
                    if (end > 0)
                        return t + " " + text.Substring(at + mark.Length, end - at - mark.Length) + (how == "sloppy" ? ", sloppy" : "") + text.Substring(end + 1);
                }
            }
            return text;
        }

        internal static readonly Color Black = new Color(0.03f, 0.03f, 0.034f), Dark = new Color(0.12f, 0.12f, 0.13f), Steel = new Color(0.4f, 0.41f, 0.43f), Chrome = new Color(0.72f, 0.74f, 0.78f),
            White = new Color(0.88f, 0.87f, 0.83f), Cream = new Color(0.93f, 0.83f, 0.62f), Paper = new Color(0.93f, 0.91f, 0.84f),
            Crust = new Color(0.86f, 0.55f, 0.22f), Toast = new Color(0.74f, 0.4f, 0.13f), Cheese = new Color(1f, 0.72f, 0.05f), Leaf = new Color(0.32f, 0.78f, 0.12f), Tomato = new Color(0.9f, 0.09f, 0.05f),
            Pickle = new Color(0.13f, 0.32f, 0.05f), Meat = new Color(0.36f, 0.17f, 0.07f), Raw = new Color(0.98f, 0.5f, 0.58f);
        internal static Color Team(int t, float k = 1f) { var c = SmuckoDome.Core.Teams.TeamPlanner.TeamColors[t].ToUnity() * k; c.a = 1f; return c; }
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        /// <summary>A number from 0 to 1, the same for the same i and k on every screen.</summary>
        static float H(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.55f, 1f);
        static readonly float[] Two = { -1f, 1f };

        // ------------------------------------------------------------------ the props

        static readonly Dictionary<string, Mesh> _made = new Dictionary<string, Mesh>();

        /// <summary>Every drawn frame: what has appeared since gets its looks.</summary>
        public static void Frame(IGame g, HashSet<int> seen)
        {
            if (!Build.Draws)
                return;
            foreach (var kv in g.Entities)
                if (kv.Value is PropBody p && p.Valid && seen.Add(kv.Key))
                    Dress(p);
            if (seen.Count > 400)
                seen.RemoveWhere(id => !g.Entities.TryGetValue(id, out _));
        }

        static void Dress(PropBody p)
        {
            string kind = p.Data.TryGetValue("kind", out var k) && k is string s ? s : "";
            int Num(string key) => p.Data.TryGetValue(key, out var v) ? (int)GdVar.Int(v) : 0;
            var old = p.GetComponentsInChildren<MeshRenderer>();
            if (p.Data.ContainsKey("board"))   // (the orders' own prop: the tickets are what's seen of it)
            {
                foreach (var r in old)
                    r.enabled = false;
                return;
            }
            string key = kind == "patty" ? "patty" + Num("stage") : kind == "tray" ? "tray" + Num("team") : kind;
            if (!Show(p.transform, key))
                return;
            foreach (var r in old)
                r.enabled = false;
        }

        /// <summary>One of the things, its middle at the object's own place.</summary>
        public static bool Show(Transform t, string key)
        {
            if (!_made.TryGetValue(key, out var mesh) || mesh == null)
            {
                var m = new SetMesh();
                if (!Make(key, m) || m.Done(null!, "diner " + key) is not { } keep)
                    return false;
                // (SetMesh gives its mesh on an object of its own, and the mesh goes with that: kept, switched off, for as long as the game runs)
                Object.DontDestroyOnLoad(keep);
                keep.SetActive(false);
                _made[key] = mesh = keep.GetComponent<MeshFilter>().sharedMesh;
            }
            var g = new GameObject("look " + key);
            g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = Mats.VertexLit();
            return true;
        }

        static bool Make(string key, SetMesh m)
        {
            switch (key)
            {
                case "bun_b": BunBottom(m); return true;
                case "bun_t": BunTop(m); return true;
                case "patty0": case "patty1": case "patty2": Patty(m, key[5] - '0'); return true;
                case "cheese": CheeseSlice(m); return true;
                case "lettuce": Lettuce(m); return true;
                case "tomato": TomatoSlice(m); return true;
                case "pickle": Pickles(m); return true;
                case "tray0": case "tray1": Tray(m, key[4] - '0'); return true;
                default: return false;
            }
        }

        /// <summary>A flat round spot lying on y.</summary>
        static void Spot(SetMesh m, Vector3 at, float rx, float rz, Color c, float turn = 0f, int n = 10)
        {
            var q = Quaternion.Euler(0, turn, 0);
            Vector3 P(int k) { float a = k * Mathf.PI * 2f / n; return at + q * V(Mathf.Cos(a) * rx, 0, Mathf.Sin(a) * rz); }
            for (int i = 0; i < n; i += 2)
                m.Quad(at, P(i), P(i + 1), P(i + 2), Vector3.up, c);
        }

        static void BunBottom(SetMesh m)
        {
            m.Turn(Vector3.zero, new[] { (0f, -0.05f, Toast), (0.25f, -0.05f, Toast), (0.305f, -0.034f, Crust), (0.322f, -0.004f, Crust), (0.316f, 0.03f, Crust), (0.3f, 0.049f, Toast), (0.268f, 0.05f, Cream), (0f, 0.052f, Cream) }, 24);
            for (int i = 0; i < 26; i++)   // (the crumb)
            {
                float a = i * 2.4f, r = 0.045f + 0.21f * Mathf.Sqrt(i / 26f);
                Spot(m, V(Mathf.Cos(a) * r, 0.0535, Mathf.Sin(a) * r), 0.012f + 0.012f * H(i, 1), 0.01f, i % 3 == 0 ? new Color(0.8f, 0.58f, 0.3f) : new Color(0.99f, 0.93f, 0.78f), i * 50f, 6);
            }
        }

        static void BunTop(SetMesh m)
        {
            var glaze = new Color(0.9f, 0.56f, 0.2f);
            m.Turn(Vector3.zero, new[] { (0f, -0.05f, Cream), (0.29f, -0.05f, Cream), (0.316f, -0.036f, Crust), (0.326f, -0.01f, Toast), (0.316f, 0.024f, Toast), (0.28f, 0.062f, Toast * 1.08f), (0.215f, 0.092f, Crust * 0.95f), (0.12f, 0.111f, Crust), (0f, 0.118f, glaze) }, 24);
            for (int i = 0; i < 19; i++)
            {
                float a = i * 2.4f + 0.3f, r = 0.03f + 0.235f * Mathf.Sqrt((i + 0.3f) / 19f), y = 0.119f - 0.62f * r * r - 6f * r * r * r * r;
                m.Box(V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), V(0.042, 0.014, 0.024), new Color(0.98f, 0.94f, 0.8f), 0.006f, Quaternion.Euler(0, i * 77f, 0));
            }
        }

        /// <summary>A lump pressed flat: r across, from y0 to y1, its rim uneven.</summary>
        static void Lump(SetMesh m, float r, float y0, float y1, float rough, Color side, Color top, int seed)
        {
            const int N = 22;
            float Rad(int k) => r * (1f - rough * H(k % N, seed));
            Vector3 P(int k, float f, float y) { float a = k * Mathf.PI * 2f / N; return V(Mathf.Cos(a) * Rad(k) * f, y, Mathf.Sin(a) * Rad(k) * f); }
            float ym = (y0 + y1) * 0.5f, b = (y1 - y0) * 0.24f;
            for (int k = 0; k < N; k++)
            {
                float am = (k + 0.5f) * Mathf.PI * 2f / N;
                var o = V(Mathf.Cos(am), 0, Mathf.Sin(am));
                m.Quad(P(k, 0.9f, y0), P(k + 1, 0.9f, y0), P(k + 1, 1f, ym - b), P(k, 1f, ym - b), o + Vector3.down, side);
                m.Quad(P(k, 1f, ym - b), P(k + 1, 1f, ym - b), P(k + 1, 1f, ym + b), P(k, 1f, ym + b), o, side);
                m.Quad(P(k, 1f, ym + b), P(k + 1, 1f, ym + b), P(k + 1, 0.9f, y1), P(k, 0.9f, y1), o + Vector3.up, Color.Lerp(side, top, 0.5f));
                if (k % 2 == 0)
                {
                    m.Quad(V(0, y1, 0), P(k, 0.9f, y1), P(k + 1, 0.9f, y1), P(k + 2, 0.9f, y1), Vector3.up, top);
                    m.Quad(V(0, y0, 0), P(k, 0.9f, y0), P(k + 1, 0.9f, y0), P(k + 2, 0.9f, y0), Vector3.down, side);
                }
            }
        }

        static void Patty(SetMesh m, int stage)
        {
            const float Y = 0.0455f;
            if (stage == 0)
            {
                Lump(m, 0.3f, -0.045f, 0.044f, 0.07f, Raw * 0.85f, Raw, 3);
                for (int i = 0; i < 24; i++)   // (fat, and the mincer's worms)
                {
                    float a = i * 2.4f, r = 0.03f + 0.21f * Mathf.Sqrt(i / 24f);
                    Spot(m, V(Mathf.Cos(a) * r, Y, Mathf.Sin(a) * r), 0.03f, 0.009f, i % 3 == 0 ? new Color(1f, 0.74f, 0.76f) : new Color(0.84f, 0.32f, 0.42f), i * 67f, 8);
                }
                return;
            }
            if (stage == 1)
            {
                Lump(m, 0.3f, -0.045f, 0.044f, 0.09f, Meat * 0.8f, Meat * 1.15f, 5);
                for (int i = 0; i < 18; i++)
                {
                    float a = i * 2.4f, r = 0.24f * Mathf.Sqrt(i / 18f);
                    Spot(m, V(Mathf.Cos(a) * r, Y, Mathf.Sin(a) * r), 0.022f, 0.012f, i % 2 == 0 ? new Color(0.56f, 0.3f, 0.13f) : Meat * 0.8f, i * 40f, 8);
                }
                for (int i = 0; i < 4; i++)   // (the grate was here)
                {
                    float x = -0.18f + i * 0.12f, half = Mathf.Sqrt(0.25f * 0.25f - x * x);
                    m.Box(V(x, Y, 0), V(0.034, 0.005, half * 2f), Black * 2f, 0.002f);
                }
                return;
            }
            var ash = new Color(0.34f, 0.33f, 0.32f);
            var ember = new Color(1f, 0.3f, 0.03f);
            Lump(m, 0.3f, -0.045f, 0.044f, 0.2f, ash * 0.9f, Black, 9);
            for (int i = 0; i < 9; i++)   // (a crack that still glows)
            {
                float a = i * 0.7f, b = a + 0.55f * (H(i, 4) - 0.5f), r0 = 0.03f + 0.05f * H(i, 1), r1 = 0.19f + 0.05f * H(i, 2);
                var p = V(Mathf.Cos(a) * r0, Y, Mathf.Sin(a) * r0);
                var q = V(Mathf.Cos(b) * r1, Y, Mathf.Sin(b) * r1);
                var mid = (p + q) * 0.5f + V(H(i, 5) - 0.5, 0, H(i, 6) - 0.5) * 0.05f;
                m.Bar(p, mid, 0.013f, ember);
                m.Bar(mid, q, 0.01f, ember);
            }
            for (int i = 0; i < 16; i++)
            {
                float a = i * 2.4f + 1f, r = 0.07f + 0.18f * Mathf.Sqrt(i / 16f);
                m.Box(V(Mathf.Cos(a) * r, 0.044, Mathf.Sin(a) * r), V(0.05, 0.016, 0.04), i % 3 == 0 ? ash : Black * 1.8f, 0.006f, Quaternion.Euler(0, i * 50f, 0));
            }
        }

        static void CheeseSlice(SetMesh m)
        {
            m.M = Matrix4x4.Rotate(Quaternion.Euler(0, 45f, 0));
            m.Box(Vector3.zero, V(0.58, 0.05, 0.58), Cheese, 0.012f);
            var hole = new Color(0.8f, 0.45f, 0.01f);
            foreach (var (x, z, r) in new[] { (-0.14f, 0.13f, 0.062f), (0.12f, 0.16f, 0.04f), (0.15f, -0.08f, 0.07f), (-0.06f, -0.04f, 0.036f), (-0.17f, -0.17f, 0.05f), (0.03f, -0.2f, 0.032f) })
            {
                Spot(m, V(x, 0.0256, z), r, r, hole, 0f, 12);
                Spot(m, V(x + r * 0.16f, 0.0262, z - r * 0.16f), r * 0.78f, r * 0.78f, hole * 0.82f, 0f, 12);
            }
            m.M = Matrix4x4.identity;
        }

        static void Lettuce(SetMesh m)
        {
            const int N = 42;
            var pale = new Color(0.72f, 0.92f, 0.42f);
            for (int layer = 0; layer < 2; layer++)
            {
                float turn = layer * 0.35f, y = -0.012f + layer * 0.016f;
                Vector3 P(int k, int ring)
                {
                    float a = k * Mathf.PI * 2f / N + turn, wave = Mathf.Sin(k * Mathf.PI * 2f * 7f / N + layer * 2f), rag = H(k % N, layer + 11);
                    float r = ring == 0 ? 0.07f : ring == 1 ? 0.2f : ring == 2 ? 0.3f : 0.345f + 0.04f * rag - layer * 0.02f;
                    float up = ring < 2 ? 0f : ring == 2 ? wave * 0.012f : wave * 0.022f;
                    return V(Mathf.Cos(a) * r, y + up, Mathf.Sin(a) * r);
                }
                for (int k = 0; k < N; k++)
                {
                    if (k % 2 == 0)
                        m.Quad(V(0, y, 0), P(k, 0), P(k + 1, 0), P(k + 2, 0), Vector3.up, pale);
                    m.Quad(P(k, 0), P(k + 1, 0), P(k + 1, 1), P(k, 1), Vector3.up, k % 6 == 0 ? pale : Color.Lerp(Leaf, pale, 0.3f));
                    m.Quad(P(k, 1), P(k + 1, 1), P(k + 1, 2), P(k, 2), Vector3.up, k % 6 == 0 ? Color.Lerp(Leaf, pale, 0.5f) : Leaf);
                    m.Quad(P(k, 2), P(k + 1, 2), P(k + 1, 3), P(k, 3), Vector3.up, k % 2 == 0 ? Leaf * 0.72f : Leaf * 0.9f);
                }
            }
        }

        static void TomatoSlice(SetMesh m)
        {
            var flesh = new Color(0.98f, 0.36f, 0.24f);
            m.Turn(Vector3.zero, new[] { (0f, -0.025f, Tomato), (0.245f, -0.025f, Tomato), (0.26f, -0.008f, Tomato), (0.26f, 0.008f, Tomato), (0.248f, 0.0235f, Tomato), (0.225f, 0.025f, flesh), (0f, 0.025f, flesh) }, 24);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f;
                var q = Quaternion.Euler(0, a, 0);
                Spot(m, q * V(0.142, 0, 0) + V(0, 0.0262, 0), 0.062f, 0.05f, Tomato * 0.72f, a, 10);
                foreach (float s in Two)
                    foreach (float x in new[] { 0.115f, 0.165f })
                        Spot(m, q * V(x, 0, s * 0.02f) + V(0, 0.0272, 0), 0.013f, 0.007f, new Color(1f, 0.85f, 0.45f), a, 6);
            }
        }

        static void Pickles(SetMesh m)
        {
            var face = new Color(0.62f, 0.72f, 0.2f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.5f, y = i % 2 == 0 ? -0.0245f : -0.006f;
                var o = V(Mathf.Cos(a) * 0.112f, y, Mathf.Sin(a) * 0.112f);
                const int N = 20;
                Vector3 P(int k, float f, float h) { float w = k * Mathf.PI * 2f / N, r = 0.108f * (k % 2 == 0 ? 1f : 0.9f) * f; return o + V(Mathf.Cos(w) * r, h, Mathf.Sin(w) * r); }
                for (int k = 0; k < N; k++)
                {
                    float w = (k + 0.5f) * Mathf.PI * 2f / N;
                    m.Quad(P(k, 1f, 0f), P(k + 1, 1f, 0f), P(k + 1, 1f, 0.03f), P(k, 1f, 0.03f), V(Mathf.Cos(w), 0, Mathf.Sin(w)), Pickle);
                    m.Quad(P(k, 1f, 0.03f), P(k + 1, 1f, 0.03f), P(k + 1, 0.82f, 0.031f), P(k, 0.82f, 0.031f), Vector3.up, Pickle * 1.25f);
                    if (k % 2 == 0)
                        m.Quad(o + V(0, 0.031, 0), P(k, 0.82f, 0.031f), P(k + 1, 0.82f, 0.031f), P(k + 2, 0.82f, 0.031f), Vector3.up, face);
                }
                for (int k = 0; k < 6; k++)
                {
                    float w = k * Mathf.PI / 3f;
                    Spot(m, o + V(Mathf.Cos(w) * 0.045f, 0.0322, Mathf.Sin(w) * 0.045f), 0.013f, 0.006f, new Color(0.9f, 0.9f, 0.55f), -k * 60f, 6);
                }
            }
        }

        /// <summary>A tray in the team's colour, a plate on it. The first layer stands on y 0.03.</summary>
        static void Tray(SetMesh m, int t)
        {
            m.Box(V(0, -0.012, 0), V(0.95, 0.036, 0.95), Team(t, 0.62f), 0.012f);
            foreach (float s in Two)
            {
                m.Box(V(0, 0.022, s * 0.452), V(0.95, 0.1, 0.046), Team(t), 0.016f);
                m.Box(V(s * 0.452, 0.022, 0), V(0.046, 0.1, 0.95), Team(t), 0.016f);
            }
            m.Turn(Vector3.zero, new[] { (0.24f, 0.004f, White), (0.36f, 0.018f, White), (0.41f, 0.036f, White), (0.405f, 0.04f, White), (0.385f, 0.036f, Team(t)), (0.36f, 0.03f, White), (0.345f, 0.028f, White), (0f, 0.028f, White) }, 28);
        }

        // ------------------------------------------------------------------ the orders

        /// <summary>A piece of the picture: its top and bottom edge over -1..1, front toward -z, with a dark rim round it.</summary>
        static void Piece(SetMesh m, float wide, float x0, float x1, int n, System.Func<float, float> bottom, System.Func<float, float> top, float z, Color c)
        {
            var ink = new Color(0.13f, 0.08f, 0.05f);
            const float Rim = 0.014f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(x0, x1, i / (float)n), b = Mathf.Lerp(x0, x1, (i + 1f) / n);
                    float g = pass == 0 ? Rim : 0f, zz = pass == 0 ? z + 0.006f : z;
                    float xa = a * wide * 0.5f - (i == 0 ? g : 0f), xb = b * wide * 0.5f + (i == n - 1 ? g : 0f);
                    m.Quad(V(xa, bottom(a) - g, zz), V(xb, bottom(b) - g, zz), V(xb, top(b) + g, zz), V(xa, top(a) + g, zz), Vector3.back, pass == 0 ? ink : c);
                }
        }

        static float High(string k) => k switch { "bun_b" => 0.2f, "bun_t" => 0.32f, "patty" => 0.2f, "cheese" => 0.11f, "lettuce" => 0.15f, "tomato" => 0.14f, _ => 0.13f };

        /// <summary>The dish from the side, wide by at most high, standing on y 0, looking toward -z.</summary>
        public static void Dish(SetMesh m, IReadOnlyList<string> kinds, float wide, float high)
        {
            float sum = 0f;
            foreach (var k in kinds)
                sum += High(k);
            if (sum <= 0f)
                return;
            float s = Mathf.Min(high / sum, wide * 1.6f), y = 0f;
            for (int i = 0; i < kinds.Count; i++)
            {
                string k = kinds[i];
                float h = High(k) * s, y0 = y, z = -0.012f * i;
                float Round(float x, float p) => Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x), p)), 1f / p);
                switch (k)
                {
                    case "bun_b":
                        Piece(m, wide * 0.94f, -1f, 1f, 16, x => y0 + h * 0.75f * (1f - Round(x, 5f)), x => y0 + h * (0.75f + 0.25f * Round(x, 8f)), z, Crust);
                        Piece(m, wide * 0.9f, -0.98f, 0.98f, 1, _ => y0 + h * 0.8f, _ => y0 + h * 0.98f, z - 0.007f, new Color(0.97f, 0.72f, 0.36f));
                        break;
                    case "bun_t":
                        Piece(m, wide * 0.96f, -1f, 1f, 24, x => y0 + h * 0.14f * (1f - Round(x, 4f)), x => y0 + h * (0.12f + 0.88f * Round(x, 2.4f)), z, Toast);
                        for (int j = 0; j < 9; j++)
                        {
                            float x = -0.68f + j * 0.17f, yy = y0 + h * (0.12f + 0.88f * Round(x, 2.4f)) * (j % 2 == 0 ? 0.78f : 0.55f);
                            m.Box(V(x * wide * 0.48f, yy, z - 0.008f), V(0.055 * wide, 0.028 * wide, 0.004), new Color(0.99f, 0.95f, 0.8f), 0f, Quaternion.Euler(0, 0, (H(j, 2) - 0.5f) * 90f));
                        }
                        break;
                    case "patty":
                        Piece(m, wide * 0.97f, -1f, 1f, 22, x => y0 + h * (0.04f + 0.4f * (1f - Round(x, 6f)) + 0.05f * Mathf.Sin(x * 19f)), x => y0 + h * (0.98f - 0.4f * (1f - Round(x, 6f)) - 0.05f * Mathf.Sin(x * 23f)), z, Meat);
                        for (int j = 0; j < 8; j++)
                            m.Box(V((-0.8f + j * 0.23f) * wide * 0.47f, y0 + h * (0.3f + 0.4f * H(j, 3)), z - 0.007f), V(0.07 * wide, 0.022 * wide, 0.003), j % 2 == 0 ? new Color(0.58f, 0.32f, 0.14f) : Meat * 0.55f, 0f);
                        break;
                    case "cheese":   // (it runs down over what's under it)
                        Piece(m, wide * 1.04f, -1f, 1f, 28, x => y0 - h * 0.95f * Mathf.Max(0f, Mathf.Cos(x * 9.4f) - 0.25f), _ => y0 + h * 0.95f, z - 0.01f, Cheese);
                        break;
                    case "lettuce":
                        Piece(m, wide * 1.14f, -1f, 1f, 40, x => y0 + h * (0.1f - 0.32f * Mathf.Sin(x * 21f)), x => y0 + h * (0.82f + 0.2f * Mathf.Sin(x * 26f + 1f)), z - 0.006f, Leaf);
                        for (int j = 0; j < 7; j++)
                            m.Box(V((-0.84f + j * 0.28f) * wide * 0.52f, y0 + h * 0.45f, z - 0.014f), V(0.014 * wide, h * 0.55f, 0.003), new Color(0.74f, 0.94f, 0.42f), 0f, Quaternion.Euler(0, 0, j % 2 == 0 ? 18f : -18f));
                        break;
                    case "tomato":
                        foreach (float side in Two)
                        {
                            Piece(m, wide, side > 0 ? 0.03f : -0.97f, side > 0 ? 0.97f : -0.03f, 10, x => y0 + h * (0.05f + 0.3f * Mathf.Pow(Mathf.Abs(Mathf.Abs(x) * 2f - 1f), 6f)), x => y0 + h * (0.95f - 0.3f * Mathf.Pow(Mathf.Abs(Mathf.Abs(x) * 2f - 1f), 6f)), z, Tomato);
                            m.Box(V(side * wide * 0.25f, y0 + h * 0.5f, z - 0.007f), V(wide * 0.36f, h * 0.2f, 0.003), new Color(1f, 0.45f, 0.32f), 0f);
                        }
                        break;
                    default:   // pickles: four short ones with gaps between
                        for (int j = 0; j < 4; j++)
                        {
                            float c = -0.72f + j * 0.48f;
                            Piece(m, wide, c - 0.2f, c + 0.2f, 6, x => y0 + h * (0.06f + 0.3f * Mathf.Pow(Mathf.Abs(x - c) / 0.2f, 4f)), x => y0 + h * (0.94f - 0.3f * Mathf.Pow(Mathf.Abs(x - c) / 0.2f, 4f)), z, Pickle * 1.3f);
                            m.Box(V(c * wide * 0.5f, y0 + h * 0.5f, z - 0.007f), V(wide * 0.13f, h * 0.26f, 0.003), new Color(0.72f, 0.8f, 0.3f), 0f);
                        }
                        break;
                }
                y += h;
            }
        }

        /// <summary>The paper: yellow toward its rim, its foot torn, an old thumb or two of fat on it. The dish is drawn over all that.</summary>
        static void Sheet(SetMesh m, float wide, float high, int i)
        {
            const int N = 14;
            const float Z = -0.084f, Rim = 0.07f;
            Color old = new Color(0.74f, 0.6f, 0.36f), mid = new Color(0.86f, 0.78f, 0.6f), fat = new Color(0.8f, 0.68f, 0.43f);
            float x0 = -wide * 0.5f, x1 = wide * 0.5f;
            float Torn(int k) => -high + 0.055f * H(k, i) * (k % 3 == 1 ? 1.4f : 0.6f);
            for (int k = 0; k < N; k++)
            {
                float a = Mathf.Lerp(x0, x1, k / (float)N), b = Mathf.Lerp(x0, x1, (k + 1f) / N);
                m.Quad(V(a, Torn(k), Z), V(b, Torn(k + 1), Z), V(b, 0, Z), V(a, 0, Z), Vector3.back, k == 0 || k == N - 1 ? mid : Paper);
                m.Quad(V(a, Torn(k), Z - 0.001f), V(b, Torn(k + 1), Z - 0.001f), V(b, Torn(k + 1) + Rim * (0.7f + 0.6f * H(k + 1, i + 3)), Z - 0.001f), V(a, Torn(k) + Rim * (0.7f + 0.6f * H(k, i + 3)), Z - 0.001f), Vector3.back, old);
            }
            const int R2 = 12;
            foreach (float s in Two)   // (the sides, unevenly)
                for (int k = 0; k < R2; k++)
                {
                    float y0 = -high + 0.05f + k * (high - 0.05f) / R2, y1 = y0 + (high - 0.05f) / R2, w0 = 0.016f + 0.03f * H(k, i + 9), w1 = 0.016f + 0.03f * H(k + 1, i + 9), e = s * wide * 0.5f;
                    m.Quad(V(e, y0, Z - 0.001f), V(e - s * w0, y0, Z - 0.001f), V(e - s * w1, y1, Z - 0.001f), V(e, y1, Z - 0.001f), Vector3.back, old);
                }
            for (int j = 0; j < 7; j++)   // (fat: round, see-through paper; mostly over and beside the dish)
            {
                float r = 0.04f + 0.1f * H(j, i + 12), cx = (H(j, i + 13) - 0.5f) * (wide - 0.3f), cy = -0.2f - (j < 4 ? 0.35f : high - 0.45f) * H(j, i + 14);
                const int K = 10;
                Vector3 P(int k) { float a = k * Mathf.PI * 2f / K; return V(cx + Mathf.Cos(a) * r * (0.8f + 0.35f * H(k % K, j + i)), cy + Mathf.Sin(a) * r * (0.8f + 0.35f * H(k % K, j + i)), Z - 0.0015f); }
                for (int k = 0; k < K; k += 2)
                    m.Quad(V(cx, cy, Z - 0.0015f), P(k), P(k + 1), P(k + 2), Vector3.back, j % 3 == 0 ? mid : fat);
            }
        }

        /// <summary>An order's ticket, hung by its top edge at the object's own place: paper, the team's stripe, the dish. The same from behind.</summary>
        public static GameObject? Ticket(Transform under, int t, IReadOnlyList<string> kinds, float wide, float high)
        {
            var m = new SetMesh();
            for (int side = 0; side < 2; side++)
            {
                var face = Matrix4x4.Rotate(Quaternion.Euler(0, side * 180f, 0));
                m.M = face;
                Sheet(m, wide, high, t * 31 + kinds.Count * 7 + side);
                m.Quad(V(-wide * 0.5f, -0.13, -0.087), V(wide * 0.5f, -0.13, -0.087), V(wide * 0.5f, 0, -0.087), V(-wide * 0.5f, 0, -0.087), Vector3.back, Team(t));
                float w = wide * 0.8f;
                m.M = face * Matrix4x4.Translate(V(0, -high + 0.09f, -0.1));
                Dish(m, kinds, w, high - 0.3f);
            }
            m.M = Matrix4x4.identity;
            foreach (float s in Two)
                m.Box(V(0, 0, s * 0.1), V(0.2, 0.1, 0.06), Chrome, 0.015f);   // (the clips)
            return m.Done(under, "ticket");
        }
    }
}
