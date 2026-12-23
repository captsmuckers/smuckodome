using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// GANG SIEGE (2026-12-23): two gangs in a scrapyard and what they have welded together. Drawing only: every collider, mass and place is the
    /// game's own as before, the plain shapes stay where nothing draws. What you carry, load and duck from has a shape and a colour of its own;
    /// what a gang has built has its colour and its emblem (a skull for red, crossed wrenches for blue), no words. A mesh a kind, made once.
    /// </summary>
    public static class SiegeLooks
    {
        /// <summary>The shop's and the upgrades' names here (the rules' own are Godot's).</summary>
        static readonly (string Was, string Now)[] Words =
        {
            ("WATERMELON", "TAR BOMB"), ("BOWLING BALL", "WRECKER"), ("WIND-UP ROBOT", "SAW BOT"), ("BRICK PATCH", "STEEL PATCH"), ("SPIKED JUNK", "SPIKED SCRAP"), ("NEIGHBOR SIEGE", "GANG SIEGE"),
        };
        /// <summary>A sign's or a card's text with the new names.</summary>
        public static string Say(string s)
        {
            foreach (var (was, now) in Words)
                if (s.Contains(was))
                    s = s.Replace(was, now);
            return s;
        }

        static readonly Color Black = new Color(0.03f, 0.03f, 0.034f), Dark = new Color(0.12f, 0.12f, 0.13f), Steel = new Color(0.4f, 0.41f, 0.43f), Bright = new Color(0.68f, 0.69f, 0.72f), Rust = new Color(0.38f, 0.19f, 0.1f),
            Wood = new Color(0.52f, 0.34f, 0.17f), OldWood = new Color(0.36f, 0.24f, 0.14f), Bone = new Color(0.8f, 0.77f, 0.68f), Yellow = new Color(0.95f, 0.64f, 0.05f), Red = new Color(0.78f, 0.07f, 0.04f), Khaki = new Color(0.5f, 0.42f, 0.25f);
        static readonly float[] Two = { -1f, 1f };
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        static float H(int i, int k) => Mathf.Repeat(Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.55f, 1f);

        // ------------------------------------------------------------------ a kind's mesh, once

        static readonly Dictionary<string, (Mesh Body, Mesh? Lit)> _made = new Dictionary<string, (Mesh, Mesh?)>();
        static readonly Dictionary<string, Material> _glow = new Dictionary<string, Material>();

        static Mesh? Take(SetMesh m, string name)
        {
            if (m.Done(null!, "siege " + name) is not { } g)
                return null;
            Object.DontDestroyOnLoad(g);   // (the mesh goes with its object: kept, switched off)
            g.SetActive(false);
            return g.GetComponent<MeshFilter>().sharedMesh;
        }

        static GameObject Show(Transform t, string name, Mesh mesh, Material mat, bool shadow = true)
        {
            var g = new GameObject(name);
            g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        static Material Light(string name, Color c, Color light) => _glow.TryGetValue(name, out var m) && m != null ? m : _glow[name] = Mats.Glowing(c, light, "siege " + name);
        static Material LitFor(string kind) => kind == "flamingo" ? Light("neon", new Color(1f, 0.35f, 0.65f), new Color(5f, 0.9f, 2.6f)) : kind == "melon" ? Light("fuse", new Color(1f, 0.7f, 0.2f), new Color(6f, 2.6f, 0.5f)) : Light("eyes", new Color(1f, 0.15f, 0.08f), new Color(6f, 0.5f, 0.2f));

        /// <summary>The kind's looks under t; false when it has none (the plain shape stays).</summary>
        public static bool Draw(Transform t, string kind)
        {
            if (!Build.Draws)
                return false;
            if (!_made.TryGetValue(kind, out var m) || m.Body == null)
            {
                var body = new SetMesh();
                var lit = new SetMesh();
                if (!Make(kind, body, lit) || Take(body, kind) is not { } b)
                    return false;
                _made[kind] = m = (b, lit.Triangles > 0 ? Take(lit, kind + " light") : null);
            }
            Show(t, "look", m.Body, Mats.VertexLit());
            if (m.Lit != null)
                Show(t, "look light", m.Lit, LitFor(kind), false);
            return true;
        }

        static void Hide(IEnumerable<Renderer> old)
        {
            foreach (var r in old)
                r.enabled = false;
        }

        static void Swap(EntityBase e, string kind)
        {
            var old = e.GetComponentsInChildren<MeshRenderer>();
            if (Draw(e.transform, kind))
                Hide(old);
        }

        /// <summary>What has been spawned since, every drawn frame (Data "look": NeighborSiegeMode.Fort.cs).</summary>
        public static void Frame(IGame g, HashSet<int> seen)
        {
            if (!Build.Draws)
                return;
            foreach (var kv in g.Entities)
                if (kv.Value is PropBody p && p.Valid && seen.Add(kv.Key) && p.Data.TryGetValue("look", out var v) && v is string kind)
                    Swap(p, kind);
            if (seen.Count > 400)
                seen.RemoveWhere(id => !g.Entities.TryGetValue(id, out _));
        }

        /// <summary>The catapult, once this screen has found its two bodies.</summary>
        public static void Catapult(KinematicBody? body, int team, bool arm)
        {
            if (body != null && Build.Draws && body.transform.Find("look") == null)
                Swap(body, (arm ? "arm" : "base") + team);
        }

        // ------------------------------------------------------------------ the kinds (Unity space, the thing's own axes)

        static bool Make(string kind, SetMesh m, SetMesh lit)
        {
            switch (kind)
            {
                case "box": Crate(m); return true;
                case "sandbag": Sandbag(m, Vector3.zero, V(0.75, 0.32, 0.45), 0f); return true;
                case "plank": Board(m); return true;
                case "door": Door(m); return true;
                case "bin": m.Drum(V(0, -0.45, 0), 0.35f, 0.9f, new Color(0.09f, 0.3f, 0.32f), new System.Random(5)); return true;
                case "lid": Lid(m); return true;
                case "mattress": Mattress(m); return true;
                case "block": Cinder(m); return true;
                case "tire": Tyre(m); return true;
                case "flamingo": Flamingo(m, lit); return true;
                case "recliner": Seat(m); return true;
                case "melon": TarBomb(m, lit); return true;
                case "bowling": Wrecker(m); return true;
                case "robot": SawBot(m, lit); return true;
                case "toilet": Toilet(m, lit); return true;
                case "arm0": Arm(m, 0); return true;
                case "arm1": Arm(m, 1); return true;
                case "base0": Turntable(m, 0); return true;
                case "base1": Turntable(m, 1); return true;
            }
            return false;
        }

        static void Crate(SetMesh m)
        {
            m.Box(Vector3.zero, Vector3.one * 0.84f, OldWood * 0.7f, 0.01f);
            for (int f = 0; f < 6; f++)
            {
                var q = f < 4 ? Quaternion.Euler(0, f * 90f, 0) : Quaternion.Euler(f == 4 ? 90f : -90f, 0, 0);
                m.M = Matrix4x4.Rotate(q);
                for (int i = 0; i < 5; i++)
                    m.Box(V(0, -0.34 + i * 0.17, 0.425), V(0.88, 0.155, 0.03), Color.Lerp(Wood, OldWood, H(f, i) * 0.7f), 0.008f);
                foreach (float s in Two)
                    m.Box(V(s * 0.385, 0, 0.44), V(0.12, 0.9, 0.025), OldWood, 0.008f);
                m.Box(V(0, 0, 0.441), V(0.09, 1.0, 0.02), OldWood, 0.006f, Quaternion.Euler(0, 0, f % 2 == 0 ? 42f : -42f));
            }
            m.M = Matrix4x4.identity;
            foreach (float x in Two)
                foreach (float y in Two)
                    foreach (float z in Two)
                        m.Box(V(x * 0.41, y * 0.41, z * 0.41), V(0.1, 0.1, 0.1), Steel, 0.015f);
        }

        static void Sandbag(SetMesh m, Vector3 at, Vector3 s, float yaw)
        {
            var was = m.M;
            m.M = was * Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, 0), Vector3.one);
            m.Box(Vector3.zero, V(s.x * 0.9, s.y, s.z), Khaki, s.y * 0.34f);
            m.Box(Vector3.zero, V(s.x, s.y * 0.6, s.z * 0.7), Khaki * 0.92f, s.y * 0.2f);
            m.Box(V(0, 0, 0), V(0.03, s.y * 1.02, s.z * 1.01), OldWood, 0.004f);
            m.M = was;
        }

        static void Board(SetMesh m)
        {
            for (int i = 0; i < 2; i++)
                m.Box(V(0, 0, -0.1 + i * 0.2), V(2.36, 0.09, 0.19), i == 0 ? Wood : Wood * 0.86f, 0.012f);
            foreach (float s in Two)
            {
                for (int i = 0; i < 4; i++)
                    m.Box(V(s * (1.16 - i * 0.075), 0, 0), V(0.074, 0.115, 0.405), i % 2 == 0 ? Yellow : Black, 0.006f);
                m.Box(V(s * 0.45, 0, 0), V(0.07, 0.12, 0.4), Steel, 0.008f);
            }
        }

        /// <summary>A steel door off something that was locked: rivets, a slot to look through, holes where somebody knocked.</summary>
        static void Door(SetMesh m)
        {
            var c = new Color(0.24f, 0.33f, 0.36f);
            m.Box(Vector3.zero, V(1.98, 0.05, 0.88), c, 0.01f);
            foreach (float y in Two)
            {
                foreach (float z in Two)
                    m.Box(V(0, y * 0.028, z * 0.4), V(2.0, 0.026, 0.09), c * 1.35f, 0.006f);
                foreach (float x in new[] { -0.955f, -0.2f, 0.955f })
                    m.Box(V(x, y * 0.028, 0), V(0.09, 0.026, 0.88), c * 1.35f, 0.006f);
                for (int i = 0; i < 9; i++)
                    foreach (float z in Two)
                        m.Box(V(-0.9 + i * 0.225, y * 0.043, z * 0.4), V(0.028, 0.012, 0.028), Bright, 0.004f);
                m.Box(V(0.55, y * 0.03, 0), V(0.12, 0.024, 0.34), Black, 0.004f);
                foreach (var (x, z) in new[] { (0.15f, 0.12f), (0.32f, -0.2f), (-0.5f, 0.17f), (-0.62f, -0.06f) })
                {
                    m.Box(V(x, y * 0.0275, z), V(0.085, 0.006, 0.085), Bright, 0.002f, Quaternion.Euler(0, 30f + 80f * x, 0));
                    m.Box(V(x, y * 0.0285, z), V(0.045, 0.007, 0.045), Black, 0.002f, Quaternion.Euler(0, 75f, 0));
                }
                m.Bar(V(-0.32, y * 0.07, -0.26), V(-0.32, y * 0.07, 0.0), 0.03f, Yellow, 0.006f);
            }
        }

        /// <summary>A dustbin's lid with nails through the rim: thin along z.</summary>
        static void Lid(SetMesh m)
        {
            m.M = Matrix4x4.Rotate(Quaternion.Euler(90f, 0, 0));   // (its top along +z)
            m.Turn(V(0, -0.025, 0), new[] { (0.36f, 0.0f, Steel), (0.42f, 0f, Bright), (0.425f, 0.03f, Bright), (0.4f, 0.04f, Steel), (0.33f, 0.035f, Bright), (0.3f, 0.05f, Steel), (0.17f, 0.055f, Bright), (0.15f, 0.07f, Steel), (0f, 0.075f, Bright) }, 22);
            m.Turn(V(0, -0.026, 0), new[] { (0.40f, 0.004f, Steel), (0.2f, 0.01f, Steel * 0.8f), (0f, 0.012f, Steel) }, 22);
            for (int i = 0; i < 10; i++)
            {
                var q = Quaternion.Euler(0, i * 36f, 0);
                m.Turn(q * V(0.375, 0.012, 0), new[] { (0.018f, 0f, Bright), (0f, 0.09f, Bright) }, 6);
            }
            m.M = Matrix4x4.identity;
            m.Bar(V(-0.1, 0, -0.03), V(-0.1, 0, -0.085), 0.03f, Dark);
            m.Bar(V(0.1, 0, -0.03), V(0.1, 0, -0.085), 0.03f, Dark);
            m.Bar(V(-0.12, 0, -0.085), V(0.12, 0, -0.085), 0.035f, Dark, 0.008f);
        }

        static void Mattress(SetMesh m)
        {
            var tick = new Color(0.66f, 0.62f, 0.54f);
            var stripe = new Color(0.24f, 0.32f, 0.46f);
            m.Box(Vector3.zero, V(0.98, 0.27, 1.98), tick, 0.07f);
            for (int i = 0; i < 7; i++)
                m.Box(V(-0.42 + i * 0.14, 0, 0), V(0.035, 0.278, 1.985), stripe, 0.06f);
            foreach (float y in Two)
            {
                m.Box(V(0, y * 0.115, 0), V(1.0, 0.035, 2.0), stripe * 0.8f, 0.012f);
                for (int i = 0; i < 6; i++)
                    m.Box(V(i % 2 == 0 ? -0.25 : 0.25, y * 0.138, -0.8 + i * 0.32), V(0.05, 0.014, 0.05), Black, 0.005f);
                m.Box(V(0.16, y * 0.1392, 0.34), V(0.5, 0.004, 0.62), new Color(0.42f, 0.32f, 0.2f), 0.001f, Quaternion.Euler(0, 24f, 0));
                m.Box(V(-0.2, y * 0.1394, -0.5), V(0.34, 0.004, 0.3), new Color(0.5f, 0.4f, 0.26f), 0.001f, Quaternion.Euler(0, 50f, 0));
            }
            for (int k = 0; k < 2; k++)   // a spring that got out
                for (int i = 0; i < 10; i++)
                {
                    float a = i * 1.1f, b = (i + 1) * 1.1f;
                    var o = V(k == 0 ? 0.3 : -0.36, 0.13, k == 0 ? -0.2 : 0.62);
                    m.Bar(o + V(Mathf.Cos(a) * 0.045, i * 0.011, Mathf.Sin(a) * 0.045), o + V(Mathf.Cos(b) * 0.045, (i + 1) * 0.011, Mathf.Sin(b) * 0.045), 0.012f, Bright);
                }
        }

        static void Cinder(SetMesh m)
        {
            var c = new Color(0.58f, 0.57f, 0.55f);
            foreach (float z in Two)
                m.Box(V(0, 0, z * 0.09), V(0.45, 0.22, 0.04), c, 0.008f);
            for (int i = 0; i < 4; i++)
                m.Box(V(-0.205 + i * 0.1367, 0, 0), V(0.038, 0.22, 0.16), c * 0.94f, 0.004f);
            m.Box(Vector3.zero, V(0.42, 0.05, 0.16), Black, 0f);
            m.Box(V(0.12, 0, 0.111), V(0.12, 0.1, 0.004), Red, 0.001f);
        }

        static void Tyre(SetMesh m)
        {
            m.M = Matrix4x4.Rotate(Quaternion.Euler(90f, 0, 0));
            var rubber = new Color(0.055f, 0.055f, 0.06f);
            m.Turn(V(0, -0.125, 0), new[]
            {
                (0.18f, 0.07f, Black), (0.185f, 0.02f, rubber), (0.21f, 0f, Bone), (0.28f, 0.003f, Bone), (0.3f, 0.01f, rubber), (0.33f, 0.035f, rubber), (0.337f, 0.07f, rubber), (0.337f, 0.18f, rubber),
                (0.33f, 0.215f, rubber), (0.3f, 0.24f, rubber), (0.28f, 0.247f, Bone), (0.21f, 0.25f, Bone), (0.185f, 0.23f, rubber), (0.18f, 0.18f, Black), (0.18f, 0.07f, Black),
            }, 22);
            for (int i = 0; i < 16; i++)
            {
                var q = Quaternion.Euler(0, i * 22.5f, 0);
                m.Box(q * V(0.34, i % 2 == 0 ? 0.045 : -0.045, 0), V(0.026, 0.12, 0.06), i % 4 == 0 ? Bone : rubber * 1.6f, 0.006f, q);
            }
        }

        /// <summary>The flamingo off the bar's roof sign, still lit: a bird bent from neon tube on a rod.</summary>
        static void Flamingo(SetMesh m, SetMesh lit)
        {
            m.Bar(V(0, -0.3, 0), V(0, 0.34, 0), 0.04f, Dark, 0.008f);
            m.Box(V(0, -0.27, 0), V(0.16, 0.05, 0.12), Dark, 0.01f);
            m.Bar(V(-0.2, 0.36, -0.045), V(0.15, 0.36, -0.045), 0.025f, Dark);
            m.Bar(V(0.15, 0.4, -0.04), V(0.15, 0.72, -0.04), 0.03f, Dark);
            void Tube(params Vector3[] p)
            {
                for (int i = 0; i + 1 < p.Length; i++)
                    lit.Bar(p[i], p[i + 1], 0.034f, Color.white, 0.008f);
            }
            Tube(V(-0.24, 0.42, 0), V(-0.12, 0.47, 0), V(0.02, 0.46, 0), V(0.13, 0.4, 0), V(0.14, 0.31, 0), V(0.04, 0.26, 0), V(-0.1, 0.28, 0), V(-0.2, 0.35, 0), V(-0.24, 0.42, 0));   // the body
            Tube(V(0.12, 0.42, 0), V(0.21, 0.5, 0), V(0.2, 0.6, 0), V(0.11, 0.66, 0), V(0.12, 0.74, 0), V(0.21, 0.76, 0), V(0.27, 0.7, 0), V(0.25, 0.64, 0));                              // the neck, the beak
            Tube(V(-0.02, 0.26, 0), V(-0.05, 0.06, 0), V(0.03, -0.02, 0), V(-0.02, -0.22, 0));                                                                                        // a leg
            Tube(V(0.06, 0.27, 0), V(0.14, 0.14, 0), V(0.0, 0.08, 0));                                                                                                               // the other
        }

        /// <summary>A front seat torn out of something fast.</summary>
        static void Seat(SetMesh m)
        {
            var hide = new Color(0.46f, 0.05f, 0.05f);
            m.Box(V(0, -0.39, 0), V(0.8, 0.1, 0.84), Dark, 0.02f);
            foreach (float s in Two)
                m.Box(V(s * 0.3, -0.42, 0), V(0.06, 0.06, 0.9), Bright, 0.01f);
            m.Box(V(0, -0.2, 0.06), V(0.6, 0.24, 0.72), hide, 0.07f);
            m.Box(V(0, 0.1, -0.33), V(0.58, 0.6, 0.2), hide, 0.06f, Quaternion.Euler(-8f, 0, 0));
            m.Box(V(0, 0.4, -0.35), V(0.34, 0.12, 0.14), Black, 0.04f);
            foreach (float s in Two)
            {
                m.Box(V(s * 0.36, -0.17, 0.05), V(0.16, 0.32, 0.76), Black, 0.06f);
                m.Box(V(s * 0.34, 0.08, -0.3), V(0.16, 0.56, 0.28), Black, 0.06f, Quaternion.Euler(-8f, 0, 0));
                m.Box(V(s * 0.12, -0.078, 0.08), V(0.03, 0.012, 0.6), Bone, 0.003f);
                m.Box(V(s * 0.12, 0.12, -0.226), V(0.03, 0.5, 0.012), Bone, 0.003f, Quaternion.Euler(-8f, 0, 0));
            }
            m.Box(V(-0.1, -0.07, 0.24), V(0.24, 0.03, 0.18), Yellow * 0.9f, 0.012f, Quaternion.Euler(0, 24f, 0));   // (foam, where it's ripped)
            m.Box(V(0.2, 0.25, -0.245), V(0.13, 0.2, 0.02), Yellow * 0.9f, 0.008f, Quaternion.Euler(-8f, 0, 28f));
            m.Bar(V(0.4, -0.1, -0.2), V(0.44, 0.28, 0.1), 0.05f, Dark);   // (its belt)
        }

        static List<(float, float, Color)> Round(float r, int n, System.Func<float, Color> at)
        {
            var p = new List<(float, float, Color)>();
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI * i / n - Mathf.PI * 0.5f;
                p.Add((Mathf.Max(0f, r * Mathf.Cos(a)), r * Mathf.Sin(a), at(a * Mathf.Rad2Deg)));
            }
            return p;
        }

        /// <summary>A round bomb of tar and worse: the green band says don't catch it.</summary>
        static void TarBomb(SetMesh m, SetMesh lit)
        {
            var green = new Color(0.2f, 0.78f, 0.12f);
            m.Turn(Vector3.zero, Round(0.255f, 14, a => Mathf.Abs(a) < 20f ? green : Black), 18);
            for (int i = 0; i < 6; i++)
                m.Box(Quaternion.Euler(0, i * 60f, 0) * V(0.253, -0.02, 0), V(0.012, 0.09, 0.08), Black, 0.002f, Quaternion.Euler(0, i * 60f, 0) * Quaternion.Euler(40f, 0, 0));
            m.Turn(V(0, 0.24, 0), new[] { (0.07f, 0f, Bright), (0.07f, 0.04f, Bright), (0f, 0.04f, Dark) }, 12);
            m.Bar(V(0, 0.27, 0), V(0.03, 0.33, 0.01), 0.025f, Khaki);
            m.Bar(V(0.03, 0.33, 0.01), V(0.09, 0.36, 0.02), 0.025f, Khaki);
            lit.Turn(V(0.1, 0.34, 0.02), new[] { (0f, 0f, Color.white), (0.04f, 0.03f, Color.white), (0f, 0.09f, Color.white) }, 8);
        }

        /// <summary>A crane's ball, small enough to throw: bare steel, bolts, its eye and three links.</summary>
        static void Wrecker(SetMesh m)
        {
            m.Turn(Vector3.zero, Round(0.195f, 14, a => Mathf.Abs(a) < 7f ? Dark : Bright), 18);
            for (int i = 0; i < 14; i++)
            {
                var q = Quaternion.Euler(0, i * 137.5f, 0) * Quaternion.Euler(0, 0, -60f + i * 9f);
                m.Turn(q * V(0.18, 0, 0), new[] { (0.026f, 0f, Yellow), (0.02f, 0.012f, Yellow), (0f, 0.012f, Yellow) }, 6);
                m.Box(q * V(0.2, 0, 0), V(0.05, 0.05, 0.05), Yellow, 0.012f, q);
            }
            for (int k = 0; k < 3; k++)
            {
                var o = V(0, 0.21 + k * 0.055, 0);
                foreach (float s in Two)
                    m.Bar(o + (k % 2 == 0 ? V(s * 0.03, -0.03, 0) : V(0, -0.03, s * 0.03)), o + (k % 2 == 0 ? V(s * 0.03, 0.04, 0) : V(0, 0.04, s * 0.03)), 0.02f, Dark);
            }
        }

        /// <summary>It walks to their tower and saws at it. Forward is +z.</summary>
        static void SawBot(SetMesh m, SetMesh lit)
        {
            m.Box(V(0, 0.12, 0), V(0.4, 0.38, 0.3), Yellow, 0.03f);
            m.Box(V(0, 0.12, 0), V(0.41, 0.09, 0.31), Black, 0.01f);
            m.Box(V(0, 0.45, 0), V(0.3, 0.2, 0.25), Steel, 0.03f);
            m.Box(V(0, 0.46, 0.12), V(0.27, 0.1, 0.03), Black, 0.01f);
            foreach (float s in Two)
            {
                lit.Box(V(s * 0.07, 0.465, 0.138), V(0.07, 0.05, 0.02), Color.white, 0.006f);
                m.Box(V(s * 0.12, -0.1, 0.02), V(0.1, 0.12, 0.2), Dark, 0.02f);
                m.Bar(V(s * 0.23, 0.2, 0), V(s * 0.23, 0.12, 0.2), 0.05f, Steel, 0.01f);
                m.Bar(V(s * 0.1, 0.55, -0.05), V(s * 0.15, 0.68, -0.08), 0.016f, Dark);
            }
            m.Turn(V(-0.12, 0.3, -0.17), new[] { (0.03f, 0f, Rust), (0.03f, 0.2f, Rust), (0.02f, 0.2f, Black), (0f, 0.18f, Black) }, 8);
            // the blade
            var was = m.M;
            m.M = Matrix4x4.TRS(V(0, 0.12, 0.24), Quaternion.Euler(0, 0, 90f), Vector3.one);
            m.Turn(V(0, -0.008, 0), new[] { (0f, 0f, Dark), (0.06f, 0f, Dark), (0.06f, 0f, Bright), (0.15f, 0f, Bright), (0.15f, 0.016f, Bright), (0.06f, 0.016f, Bright), (0.06f, 0.016f, Dark), (0f, 0.016f, Dark) }, 18);
            for (int i = 0; i < 12; i++)
                m.Box(Quaternion.Euler(0, i * 30f, 0) * V(0.155, 0, 0), V(0.036, 0.016, 0.036), Bright, 0.002f, Quaternion.Euler(0, i * 30f + 45f, 0));
            m.M = was;
        }

        /// <summary>THE TOILET, from the worst bar in town, and what's taped to it. 0.7 x 0.8 x 0.9.</summary>
        static void Toilet(SetMesh m, SetMesh lit)
        {
            var china = new Color(0.84f, 0.83f, 0.76f);
            var grime = new Color(0.44f, 0.36f, 0.2f);
            m.Turn(V(0, -0.4, 0.06), new[] { (0.2f, 0f, grime), (0.21f, 0.04f, china), (0.15f, 0.12f, china), (0.16f, 0.2f, china), (0.29f, 0.34f, china), (0.31f, 0.4f, china), (0.31f, 0.42f, china), (0.23f, 0.42f, china), (0.18f, 0.34f, grime), (0f, 0.28f, new Color(0.1f, 0.2f, 0.2f)) }, 20);
            m.Turn(V(0, 0.025, 0.06), new[] { (0.22f, 0f, Black), (0.32f, 0f, Black), (0.325f, 0.02f, Black), (0.31f, 0.035f, Black), (0.22f, 0.035f, Black), (0.21f, 0.0f, Black) }, 20);
            m.Box(V(0, 0.16, -0.33), V(0.6, 0.42, 0.22), china, 0.04f);
            m.Box(V(0, 0.385, -0.33), V(0.64, 0.05, 0.25), china, 0.02f);
            m.Box(V(0.2, 0.31, -0.21), V(0.12, 0.03, 0.03), Bright, 0.008f);
            m.Box(V(0, 0.22, -0.19), V(0.46, 0.42, 0.035), Black, 0.02f, Quaternion.Euler(-10f, 0, 0));   // (the lid, up)
            m.Box(V(-0.15, 0.05, -0.216), V(0.16, 0.26, 0.004), grime, 0.001f);
            foreach (float s in Two)   // three sticks a side, and a clock
            {
                for (int i = 0; i < 3; i++)
                {
                    var o = V(s * 0.31, -0.02 + i * 0.075, -0.02);
                    m.M = Matrix4x4.TRS(o, Quaternion.Euler(90f, 0, 0), Vector3.one);
                    m.Turn(V(0, -0.17, 0), new[] { (0f, 0f, Bone), (0.036f, 0f, Bone), (0.036f, 0.01f, Red), (0.036f, 0.33f, Red), (0.036f, 0.34f, Bone), (0f, 0.34f, Bone) }, 9);
                }
                m.M = Matrix4x4.identity;
                foreach (float z in Two)
                    m.Box(V(s * 0.315, 0.055, -0.02 + z * 0.09), V(0.09, 0.25, 0.035), Dark, 0.01f);
                lit.Box(V(s * 0.355, 0.06, -0.02), V(0.012, 0.05, 0.08), Color.white, 0.003f);
            }
        }

        // ------------------------------------------------------------------ the catapult

        static Color Team(int t, float k = 1f) { var c = NeighborSiegeMode.TeamCol[t].ToUnity() * k; c.a = 1f; return c; }

        /// <summary>The arm: two girders, a digger's bucket behind, scrap iron in front to throw it. x runs along it (the bucket at -2.2).</summary>
        static void Arm(SetMesh m, int t)
        {
            float a = (float)R.ArmPad, b = (float)R.ArmBucket, mid = (a - b) * 0.5f, len = a + b;
            foreach (float s in Two)
            {
                m.Box(V(mid, 0.05, s * 0.19), V(len, 0.03, 0.12), Steel, 0.006f);
                m.Box(V(mid, -0.05, s * 0.19), V(len, 0.03, 0.12), Steel, 0.006f);
                m.Box(V(mid, 0, s * 0.19), V(len, 0.1, 0.035), Team(t, 0.8f), 0.004f);
            }
            for (float x = -b + 0.75f; x < a - 0.9f; x += 0.42f)
                m.Bar(V(x, 0, -0.19), V(x + 0.3f, 0, 0.19), 0.05f, Rust);
            m.Turn(V(0, -0.1, 0), new[] { (0.13f, 0f, Dark), (0.13f, 0.2f, Dark), (0f, 0.2f, Dark) }, 12);
            // the weight in front: slabs in the gang's colour, chained down
            m.Box(V(a - 0.45, 0.105, 0), V(0.9, 0.07, 1.0), Team(t), 0.015f);
            m.Box(V(a - 0.45, -0.13, 0), V(0.72, 0.12, 0.74), Dark, 0.02f);
            m.Box(V(a - 0.45, -0.25, 0), V(0.6, 0.12, 0.62), Rust, 0.02f);
            foreach (float s in Two)
                m.Box(V(a - 0.45 + s * 0.26, -0.05, 0), V(0.06, 0.42, 1.02), Steel * 0.7f, 0.01f);
            // the bucket: yellow, scratched, its teeth to the back
            var y = Yellow;
            m.Box(V(-b, 0.1, 0), V(1.1, 0.1, 1.2), y * 0.8f, 0.02f);
            m.Box(V(-b, 0.153, 0), V(0.98, 0.01, 1.06), Steel, 0.002f);
            m.Box(V(-b - 0.55, 0.32, 0), V(0.1, 0.45, 1.2), y, 0.02f);
            m.Box(V(-b + 0.55, 0.22, 0), V(0.1, 0.25, 1.2), y, 0.02f);
            foreach (float s in Two)
            {
                m.Box(V(-b, 0.27, s * 0.6), V(1.1, 0.35, 0.1), y, 0.02f);
                for (int i = 0; i < 4; i++)
                    m.Box(V(-b - 0.36 + i * 0.24, 0.27, s * 0.652), V(0.1, 0.36, 0.006), Black, 0.001f, Quaternion.Euler(0, 0, 28f));
            }
            for (int i = 0; i < 5; i++)
                m.Box(V(-b - 0.55, 0.6, -0.48 + i * 0.24), V(0.07, 0.16, 0.1), Bright, 0.02f);
        }

        /// <summary>What it stands on: a lorry's wheel lying down, two frames of girder, the axle through them.</summary>
        static void Turntable(SetMesh m, int t)
        {
            m.Turn(Vector3.zero, new[] { (0.86f, 0f, Black), (0.92f, 0.03f, Black), (0.92f, 0.14f, Black), (0.86f, 0.18f, Black), (0.6f, 0.18f, Dark), (0.56f, 0.12f, Steel), (0.2f, 0.12f, Steel), (0.18f, 0.2f, Bright), (0f, 0.2f, Bright) }, 26);
            for (int i = 0; i < 8; i++)
                m.Turn(Quaternion.Euler(0, i * 45f, 0) * V(0.4, 0.12, 0), new[] { (0.035f, 0f, Bright), (0.035f, 0.03f, Bright), (0f, 0.03f, Bright) }, 6);
            float h = (float)R.PivotY;
            foreach (float s in Two)
            {
                foreach (float x in Two)
                    m.Bar(V(x * 0.5, 0.14, s * 0.75), V(x * 0.06, h + 0.06f, s * 0.75), 0.13f, Steel, 0.02f);
                m.Bar(V(-0.3, 0.45, s * 0.75), V(0.3, 0.45, s * 0.75), 0.08f, Team(t, 0.85f), 0.01f);
                m.Box(V(0, 0.16, s * 0.75), V(1.2, 0.07, 0.2), Steel * 0.8f, 0.015f);
            }
            m.M = Matrix4x4.TRS(V(0, h, 0), Quaternion.Euler(90f, 0, 0), Vector3.one);
            m.Turn(V(0, -0.88, 0), new[] { (0f, 0f, Bright), (0.12f, 0f, Bright), (0.12f, 0.06f, Dark), (0.065f, 0.06f, Bright), (0.065f, 1.7f, Bright), (0.12f, 1.7f, Dark), (0.12f, 1.76f, Bright), (0f, 1.76f, Bright) }, 14);
            m.M = Matrix4x4.identity;
        }

        // ------------------------------------------------------------------ a gang's yard: tower, bunker posts, flag, posts with buttons

        /// <summary>The gang's emblem on a flat face: o its middle, right and up along it (their length is half its size), out of the face.</summary>
        static void Emblem(SetMesh m, int t, Vector3 o, Vector3 right, Vector3 up, Vector3 outward, Color ink, Color hole)
        {
            Vector3 P(float x, float y, float z = 0f) => o + right * x + up * y + outward.normalized * (0.004f + z);
            void Blob(float x, float y, float rx, float ry, Color c, float z)
            {
                const int N = 14;
                for (int i = 0; i < N; i += 2)
                {
                    Vector3 Q(int k) { float a = k * Mathf.PI * 2f / N; return P(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry, z); }
                    m.Quad(P(x, y, z), Q(i), Q(i + 1), Q(i + 2), outward, c);
                }
            }
            void Stroke(float x0, float y0, float x1, float y1, float w, Color c, float z)
            {
                var d = new Vector2(x1 - x0, y1 - y0).normalized * w * 0.5f;
                m.Quad(P(x0 - d.y, y0 + d.x, z), P(x1 - d.y, y1 + d.x, z), P(x1 + d.y, y1 - d.x, z), P(x0 + d.y, y0 - d.x, z), outward, c);
            }
            if (t == 0)
            {
                Blob(0, 0.2f, 0.72f, 0.66f, ink, 0f);
                m.Quad(P(-0.42f, -0.25f), P(0.42f, -0.25f), P(0.36f, -0.85f), P(-0.36f, -0.85f), outward, ink);
                foreach (float s in Two)
                    Blob(s * 0.3f, 0.12f, 0.2f, 0.22f, hole, 0.003f);
                m.Quad(P(0, -0.1f, 0.003f), P(0.1f, -0.32f, 0.003f), P(0, -0.27f, 0.003f), P(-0.1f, -0.32f, 0.003f), outward, hole);
                for (int i = -1; i <= 1; i++)
                    Stroke(i * 0.19f, -0.5f, i * 0.19f, -0.86f, 0.05f, hole, 0.003f);
            }
            else
                foreach (float s in Two)
                {
                    Stroke(-s * 0.55f, -0.6f, s * 0.5f, 0.55f, 0.24f, ink, s > 0 ? 0f : 0.002f);
                    Blob(s * 0.58f, 0.62f, 0.3f, 0.3f, ink, 0.003f);
                    Stroke(s * 0.6f, 0.64f, s * 0.95f, 1.0f, 0.24f, hole, 0.005f);
                    Blob(-s * 0.6f, -0.65f, 0.22f, 0.22f, ink, 0.003f);
                    Blob(-s * 0.6f, -0.65f, 0.1f, 0.1f, hole, 0.005f);
                }
        }

        static readonly Color Lamp = new Color(3.2f, 2.7f, 1.8f);

        /// <summary>The tower: plates off whatever was lying about, bolted to four posts. Its own height and width; the flag above it.</summary>
        public static void Tower(Transform under, int t)
        {
            var m = new SetMesh();
            var lit = new SetMesh();
            var o = R.TowerPos(t).ToUnity();
            m.M = Matrix4x4.Translate(o);
            float w = (float)R.TowerW, h = (float)R.TowerH, e = w * 0.5f;
            m.Box(V(0, h * 0.5, 0), V(w - 0.1, h - 0.02, w - 0.1), Dark, 0.01f);
            foreach (float x in Two)
                foreach (float z in Two)
                    m.Box(V(x * (e - 0.05), h * 0.5, z * (e - 0.05)), V(0.13, h, 0.13), Steel, 0.02f);
            var plates = new[] { Rust, new Color(0.3f, 0.32f, 0.34f), new Color(0.42f, 0.3f, 0.18f), new Color(0.24f, 0.3f, 0.3f), new Color(0.36f, 0.35f, 0.33f) };
            for (int f = 0; f < 4; f++)
            {
                var q = Quaternion.Euler(0, f * 90f, 0);
                m.M = Matrix4x4.TRS(o, q, Vector3.one);
                for (int j = 0; j < 4; j++)
                {   // lapped, none quite straight
                    if (j == 2)
                        continue;   // (the gang's own plate goes there)
                    float cut = 0.28f + 0.44f * H(f * 7 + t * 31, j);
                    float y = h * (j + 0.5f) / 4f;
                    foreach (var (x, wd, k) in new[] { (-e + 0.06f + (w - 0.12f) * cut * 0.5f, (w - 0.12f) * cut, 0), (e - 0.06f - (w - 0.12f) * (1f - cut) * 0.5f, (w - 0.12f) * (1f - cut), 1) })
                    {
                        var c = plates[(int)(H(f + j * 5 + k * 11, t + 3) * 4.99f)];
                        m.Box(V(x, y, e - 0.045 + 0.012 * k), V(wd + 0.03, h / 4f + 0.03, 0.03), c, 0.006f, Quaternion.Euler(0, 0, (H(j, f + k) - 0.5f) * 3f));
                        foreach (float bx in Two)
                            foreach (float by in Two)
                                m.Box(V(x + bx * wd * 0.42f, y + by * h * 0.095f, e - 0.02), V(0.035, 0.035, 0.02), Bright, 0.006f);
                    }
                }
                // the gang's plate, all round it
                m.Box(V(0, h * 0.625, e - 0.01), V(w + 0.06, h * 0.27, 0.05), Team(t), 0.012f);
                Emblem(m, t, V(0, h * 0.625, e + 0.0155), V(0.22, 0, 0), V(0, 0.22, 0), Vector3.forward, Bone, Black);
                foreach (float s in Two)
                    Sandbag(m, V(s * 0.31, h + 0.09, e - 0.12), V(0.6, 0.2, 0.3), s * 4f);
            }
            m.M = Matrix4x4.Translate(o);
            Vector3 front = V(R.F(t), 0, 0);   // (toward the enemy)
            // a slot to look out of, lit from inside; a ladder up the back
            m.Box(front * (e - 0.01f) + V(0, h * 0.4, 0), V(0.06, 0.16, 0.6), Black, 0.01f);
            lit.M = m.M;
            lit.Box(front * (e + 0.021f) + V(0, h * 0.4, 0), V(0.01, 0.05, 0.5), new Color(2.2f, 1.2f, 0.4f), 0f);
            foreach (float s in Two)
                m.Bar(-front * (e + 0.07f) + V(0, 0, s * 0.19), -front * (e + 0.07f) + V(0, h + 0.25f, s * 0.19), 0.045f, Yellow);
            for (int i = 0; i < 8; i++)
                m.Bar(-front * (e + 0.07f) + V(0, 0.2 + i * 0.29, -0.19), -front * (e + 0.07f) + V(0, 0.2 + i * 0.29, 0.19), 0.035f, Yellow);
            // the searchlight at the enemy
            var at = front * 0.28f + V(0, h + 0.42, -0.36);
            var aim = Quaternion.LookRotation(front + V(0, -0.12, 0));
            m.Bar(V(at.x, h, at.z), at, 0.05f, Dark);
            m.Box(at, V(0.24, 0.24, 0.22), Dark, 0.05f, aim);
            lit.Box(at + aim * V(0, 0, 0.115), V(0.19, 0.19, 0.01), Lamp, 0.03f, aim);
            // the pole and the flag, caught by the wind
            m.Turn(V(0, h, 0.1), new[] { (0.035f, 0f, Bright), (0.03f, 2.35f, Bright), (0.05f, 2.36f, Yellow), (0f, 2.42f, Yellow) }, 8);
            Flag(m, t, V(0, h + 1.88, 0.1), V(0, 0, -1.15), 0.72f);
            m.Done(under, "scrap tower");
            lit.Done(under, "tower lights", Mats.VertexUnlit(Color.white, "siege lights"), false, true);
        }

        /// <summary>Cloth from `at` along `fly`, high; the emblem on both sides.</summary>
        static void Flag(SetMesh m, int t, Vector3 at, Vector3 fly, float high)
        {
            const int N = 8;
            var side = Vector3.Cross(Vector3.up, fly).normalized;
            Vector3 P(float u, float y, float o) => at + fly * u + Vector3.up * (y * high * 0.5f - 0.05f * u) + side * (0.07f * u * Mathf.Sin(u * 7f + 0.6f) + o);
            for (int i = 0; i < N; i++)
                foreach (float s in Two)
                {
                    float a = i / (float)N, b = (i + 1f) / N, torn = i == N - 1 ? 0.12f : 0f;
                    m.Quad(P(a, -1f, s * 0.004f), P(b, -1f + torn, s * 0.004f), P(b, 1f - torn, s * 0.004f), P(a, 1f, s * 0.004f), side * s, Team(t, i % 2 == 0 ? 1f : 0.88f));
                }
            foreach (float s in Two)
                Emblem(m, t, P(0.46f, 0f, s * 0.03f), fly.normalized * (high * 0.33f), Vector3.up * (high * 0.33f), side * s, Bone, Black);
        }

        /// <summary>What's left of it.</summary>
        public static void Rubble(Transform under, int t)
        {
            var m = new SetMesh();
            m.M = Matrix4x4.Translate(R.TowerPos(t).ToUnity());
            for (int i = 0; i < 16; i++)
            {
                float a = i * 2.4f, r = 0.15f + i * 0.062f;
                m.Box(V(Mathf.Cos(a) * r, 0.1 + 0.28f * (1f - i / 16f) * H(i, t), Mathf.Sin(a) * r), V(0.25 + 0.4 * H(i, 2), 0.035, 0.25 + 0.3 * H(i, 3)), i % 5 == 0 ? Team(t, 0.8f) : i % 2 == 0 ? Rust : Steel, 0.008f, Quaternion.Euler(50f * (H(i, 4) - 0.5f), i * 37f, 50f * (H(i, 5) - 0.5f)));
            }
            m.Bar(V(-0.7, 0.05, 0.3), V(0.6, 0.55, -0.2), 0.12f, Steel, 0.02f);
            m.Bar(V(-0.2, 0.05, -0.8), V(0.15, 0.7, 0.4), 0.12f, Steel, 0.02f);
            m.Done(under, "rubble");
        }

        /// <summary>The bunker's place: a tarpaulin, six pipes for the pieces to be snapped to.</summary>
        public static void Bunker(Transform under, int t)
        {
            var m = new SetMesh();
            float f = (float)R.F(t);
            m.M = Matrix4x4.Translate(R.TowerPos(t).ToUnity());
            m.Box(V(f * 0.7, 0.012, 0), V(4.6, 0.016, 3.2), Team(t, 0.3f), 0.004f);
            foreach (float s in Two)
            {
                m.Box(V(f * 0.7, 0.022, s * 1.52), V(4.6, 0.006, 0.09), Team(t, 0.75f), 0.001f);
                m.Box(V(f * 0.7 + s * 2.22, 0.022, 0), V(0.09, 0.006, 3.2), Team(t, 0.75f), 0.001f);
            }
            foreach (float cx in new[] { -1.25f, 1.25f, 1.95f })
                foreach (float cz in new[] { -1.25f, 1.25f })
                    m.Turn(V(f * cx, 0, cz), new[] { (0.12f, 0f, Dark), (0.12f, 0.03f, Dark), (0.045f, 0.04f, Steel), (0.045f, (float)R.RoofY - 0.3f, Steel), (0.055f, (float)R.RoofY - 0.29f, Yellow), (0.055f, (float)R.RoofY, Yellow), (0f, (float)R.RoofY, Yellow) }, 10);
            m.Done(under, "bunker posts");
        }

        /// <summary>The gang's colours at the back of its side: a sheet between two lamp posts.</summary>
        public static void Colours(Transform under, int t, Vector3 at)
        {
            var m = new SetMesh();
            m.M = Matrix4x4.Translate(at);
            foreach (float s in Two)
                m.Turn(V(s * 1.55, 0, 0), new[] { (0.16f, 0f, Dark), (0.16f, 0.06f, Dark), (0.06f, 0.08f, Steel), (0.055f, 3.3f, Steel), (0f, 3.34f, Steel) }, 10);
            m.Bar(V(-1.6, 3.2, 0), V(1.6, 3.2, 0), 0.05f, Steel);
            for (int i = 0; i < 6; i++)
            {
                float a = -1.45f + i * 0.4833f, b = a + 0.4833f, za = 0.05f * Mathf.Sin(i * 1.7f), zb = 0.05f * Mathf.Sin((i + 1) * 1.7f), ya = 1.35f + 0.06f * Mathf.Sin(i * 2.1f), yb = 1.35f + 0.06f * Mathf.Sin((i + 1) * 2.1f);
                foreach (float s in Two)
                    m.Quad(V(a, ya, za + s * 0.004), V(b, yb, zb + s * 0.004), V(b, 3.15, s * 0.004), V(a, 3.15, s * 0.004), Vector3.forward * s, Team(t, i % 2 == 0 ? 1f : 0.9f));
            }
            foreach (float s in Two)
                Emblem(m, t, V(0, 2.25, s * 0.07), V(0.62 * -s, 0, 0), V(0, 0.62, 0), Vector3.forward * s, Bone, Black);
            m.Done(under, "gang's colours");
        }

        /// <summary>The gunner's post: a pipe with a lorry's steering wheel on it, round the button.</summary>
        public static void Gunner(Transform under, int t, Vector3 seat)
        {
            var m = new SetMesh();
            m.M = Matrix4x4.Translate(seat);
            m.Turn(V(0, 0, 0.6), new[] { (0.22f, 0f, Dark), (0.22f, 0.05f, Dark), (0.08f, 0.07f, Steel), (0.07f, 1.06f, Steel), (0.1f, 1.1f, Yellow), (0f, 1.12f, Yellow) }, 12);
            m.Bar(V(0, 1.1, 0.64), V(0, 1.86, 0.64), 0.06f, Steel, 0.01f);
            const int N = 22;
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N, b = (i + 1) * Mathf.PI * 2f / N;
                m.Bar(V(Mathf.Cos(a) * 0.38, 1.15 + Mathf.Sin(a) * 0.38, 0.58), V(Mathf.Cos(b) * 0.38, 1.15 + Mathf.Sin(b) * 0.38, 0.58), 0.055f, i % 4 < 2 ? Team(t) : Black, 0.012f);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + Mathf.PI * 0.5f;
                m.Bar(V(Mathf.Cos(a) * 0.14, 1.15 + Mathf.Sin(a) * 0.14, 0.59), V(Mathf.Cos(a) * 0.37, 1.15 + Mathf.Sin(a) * 0.37, 0.59), 0.05f, Bright, 0.01f);
            }
            m.Done(under, "gunner's wheel");
        }

        /// <summary>One of the shop's things on its counter.</summary>
        public static bool Ware(Transform under, string kind, Vector3 foot, float size, float up, float yaw)
        {
            var g = new GameObject("ware " + kind);
            g.transform.SetParent(under, false);
            g.transform.localPosition = foot + Vector3.up * (up * size);
            g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            g.transform.localScale = Vector3.one * size;
            if (Draw(g.transform, kind))
                return true;
            Object.Destroy(g);
            return false;
        }

        /// <summary>A free place on your bunker: see-through, its edges lit, so nobody takes it for a piece that's there.</summary>
        public static GameObject Ghost(Transform under, Vector3 at, Vector3 size, int t)
        {
            var g = new GameObject("free place");
            g.transform.SetParent(under, false);
            g.transform.localPosition = at;
            var pane = Mats.Prim(PrimitiveType.Cube);
            foreach (var c in pane.GetComponents<Collider>())
                Object.DestroyImmediate(c);
            pane.transform.SetParent(g.transform, false);
            pane.transform.localScale = size * 0.98f;
            var col = Team(t);
            var r = pane.GetComponent<MeshRenderer>();
            r.sharedMaterial = Mats.Unlit(new Color(col.r, col.g, col.b, 0.13f), "siege free place", true);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var m = new SetMesh();
            var e = size * 0.5f;
            var lit = Color.Lerp(col, Color.white, 0.35f) * 1.6f;
            for (int ax = 0; ax < 3; ax++)
                foreach (float a in Two)
                    foreach (float b in Two)
                    {
                        Vector3 p = Vector3.zero, q = Vector3.zero;
                        p[ax] = -e[ax]; q[ax] = e[ax];
                        p[(ax + 1) % 3] = q[(ax + 1) % 3] = a * e[(ax + 1) % 3];
                        p[(ax + 2) % 3] = q[(ax + 2) % 3] = b * e[(ax + 2) % 3];
                        m.Bar(p, q, 0.022f, lit);
                    }
            m.Done(g.transform, "edges", Mats.VertexUnlit(Color.white, "siege edges"), false, true);
            return g;
        }

        /// <summary>Where the shot will land: a ring with four marks, lit in the gang's colour.</summary>
        public static GameObject Ring(Transform under, int t)
        {
            var m = new SetMesh();
            var c = Color.Lerp(Team(t), Color.white, 0.12f) * 1.5f;
            const int N = 32;
            for (int i = 0; i < N; i++)
            {
                float a = i * Mathf.PI * 2f / N, b = (i + 1) * Mathf.PI * 2f / N;
                Vector3 P(float r, float w) => V(Mathf.Cos(w) * r, 0, Mathf.Sin(w) * r);
                m.Quad(P(0.74f, a), P(0.74f, b), P(0.86f, b), P(0.86f, a), Vector3.up, c);
                if (i % 8 == 0)
                    m.Bar(P(0.42f, a), P(1.02f, a), 0.06f, c);
            }
            var g = new GameObject("landing ring");
            g.transform.SetParent(under, false);
            m.Done(g.transform, "ring", Mats.VertexUnlit(Color.white, "siege ring"), false, true);
            return g;
        }
    }
}
