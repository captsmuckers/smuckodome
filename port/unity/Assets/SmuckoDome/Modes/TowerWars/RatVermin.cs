using System.Collections.Generic;
using UnityEngine;
using static SmuckoDome.Modes.TowerWars.RatMesh;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>How one kind of vermin looks and goes.</summary>
    public sealed class VerminLook
    {
        public Mesh Mesh = null!;
        /// <summary>Metres a stride (the legs go with the way walked, never with the clock).</summary>
        public float Stride = 0.6f;
        /// <summary>Beats a second without walking: wings, rotors, a tail at rest.</summary>
        public float Idle;
        /// <summary>The body rocks up and down this much while it goes (metres), and leans from side to side (degrees).</summary>
        public float Hop, Waddle;
        /// <summary>Over the ground (flyers).</summary>
        public float Air;
        public float Length, Top;
    }

    /// <summary>
    /// RAT RACE's vermin: a mesh a kind, told apart from above by outline and gait: roaches flat on six legs, rats long and low with a tail,
    /// raccoons broad with rings, mice in a swarm, squirrels hopping under their tails, geese upright, things on wheels rolling, flyers well
    /// off the ground over their own shadow.
    /// </summary>
    public static class RatVermin
    {
        /// <summary>By the games' own kinds (LtwTables.Creeps, TltwTables.Creeps).</summary>
        public static readonly string[] Ltw = { "roach", "rat", "can", "pigeon", "mouse", "taxi", "roachking", "panda", "scooter", "drone", "squirrel", "garbage", "roachzilla", "bear", "cart", "zeppelin", "goose", "monster" };
        public static readonly string[] Tltw = { "roach", "rat", "can", "pigeon", "boss", "roachking", "panda", "scooter", "drone", "don", "roachzilla", "bear", "cart", "zeppelin", "ratking" };

        static readonly Dictionary<string, VerminLook> Made = new Dictionary<string, VerminLook>();
        public static VerminLook Get(string id)
        {
            if (Made.TryGetValue(id, out var l) && l.Mesh != null)
                return l;
            l = new VerminLook();
            var m = new RatMesh();
            Make(id, m, l);
            l.Mesh = m.Done("vermin " + id);
            l.Top = l.Mesh.bounds.max.y - 0.2f;
            return Made[id] = l;
        }

        static readonly Color Fur = C(0.42f, 0.33f, 0.27f), Grey = C(0.5f, 0.5f, 0.53f), Skin = C(0.9f, 0.55f, 0.52f), Black = C(0.05f, 0.05f, 0.06f), White = C(0.92f, 0.92f, 0.9f), Eye = C(1f, 0.25f, 0.1f, 0.9f),
            Shell = C(0.5f, 0.19f, 0.06f), Gold = C(1f, 0.75f, 0.15f, 0.15f), Tin = C(0.7f, 0.73f, 0.77f), Red = C(0.82f, 0.1f, 0.07f), Iron = C(0.16f, 0.16f, 0.18f), Yellow = C(1f, 0.72f, 0.05f), Lamp = C(1f, 0.95f, 0.75f, 1f);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Quaternion Q(float x, float y, float z) => Quaternion.Euler(x, y, z);

        /// <summary>On wheels: the beat is the way itself in metres.</summary>
        const float Rolls = Mathf.PI * 2f;

        static void In(RatMesh m, Vector3 p, Quaternion r, float s, System.Action a)
        {
            var was = m.M;
            m.M = was * Matrix4x4.TRS(p, r, Vector3.one * s);
            a();
            m.M = was;
        }

        /// <summary>A crown round the head.</summary>
        static void Crown(RatMesh m, Vector3 at, float r)
        {
            m.Gloss = 0.8f;
            m.Up(at.x, at.y, at.z, at.y + r * 0.45f, r, r * 1.05f, Gold, 10);
            for (int i = 0; i < 5; i++) { float a = i * 1.2566f; m.Spike(at + V(Mathf.Cos(a) * r * 0.85f, r * 0.4f, Mathf.Sin(a) * r * 0.85f), V(0, r * 0.75f, 0), r * 0.3f, Gold, 4); }
            m.Gloss = 0.25f;
        }

        /// <summary>A four-legged animal about 1 long without its tail. back: along the spine; mask: a raccoon's.</summary>
        static void Beast(RatMesh m, Color fur, Color belly, float fat, float leg, float ear, Color earC, bool legs = true, bool mask = false, float snout = 1f)
        {
            var dark = Mix(fur, Color.black, 0.35f);
            m.Bob(0.025f, 0f, 1f);
            m.Loft(new[] { (-0.44f, leg + 0.17f, 0.05f * fat, 0.07f * fat, dark), (-0.34f, leg + 0.19f, 0.17f * fat, 0.17f * fat, dark), (-0.12f, leg + 0.2f, 0.21f * fat, 0.19f * fat, fur), (0.1f, leg + 0.18f, 0.165f * fat, 0.165f * fat, fur),
                (0.24f, leg + 0.2f, 0.135f, 0.14f, fur), (0.36f, leg + 0.2f, 0.12f, 0.115f, mask ? White : fur), (0.36f + 0.12f * snout, leg + 0.16f, 0.055f, 0.055f, mask ? White : Mix(fur, belly, 0.5f)), (0.36f + 0.17f * snout, leg + 0.155f, 0.03f, 0.03f, Skin) }, 9);
            if (mask)
                m.Box(V(0, leg + 0.24f, 0.36f), V(0.25f, 0.075f, 0.13f), Black, 0.02f);
            foreach (int s in new[] { -1, 1 })
            {
                m.Ball(V(s * 0.115f, leg + 0.33f, 0.24f), V(ear, ear, ear * 0.45f), earC, 7);
                m.Ball(V(s * 0.08f, leg + 0.255f, 0.4f), 0.026f, mask ? White : Eye, 5);
            }
            m.Still();
            if (!legs)
                return;
            foreach (int s in new[] { -1, 1 })
                foreach (int f in new[] { -1, 1 })
                {
                    var j = V(s * (f > 0 ? 0.12f : 0.15f) * Mathf.Min(1.25f, fat), leg + 0.1f, f > 0 ? 0.16f : -0.22f);
                    m.Leg(j, 0.75f, s * f > 0 ? 0f : Mathf.PI);
                    m.Cyl(j, j + V(s * 0.03f, -leg - 0.07f, 0.02f), 0.06f * fat, 0.035f * fat, dark, 6);
                    m.Ball(j + V(s * 0.03f, -leg - 0.07f, 0.05f), V(0.045f, 0.03f, 0.075f) * fat, mask ? Black : Skin, 5);
                }
            m.Still();
        }

        static void Tail(RatMesh m, float y, float len, float r, Color c)
        {
            m.Sway(V(0, y, -0.42f), 0.32f, 0f, 0.25f);
            m.Tube(new[] { V(0, y, -0.4f), V(0.04f, y - 0.03f, -0.4f - len * 0.35f), V(-0.04f, y - 0.05f, -0.4f - len * 0.7f), V(0.03f, y - 0.04f, -0.4f - len) }, r, r * 0.35f, c, 6);
            m.Still();
        }

        static void Rat(RatMesh m, Color fur) { Beast(m, fur, White, 1f, 0.09f, 0.095f, Skin); Tail(m, 0.24f, 0.55f, 0.04f, Skin); }

        static void Raccoon(RatMesh m, bool legs = true)
        {
            Beast(m, Grey, White, 1.3f, 0.1f, 0.075f, Black, legs, true, 0.8f);
            m.Sway(V(0, 0.32f, -0.45f), 0.3f, 0f, 0.5f);
            for (int i = 0; i < 6; i++) m.Ball(V(0, 0.33f + i * 0.02f, -0.5f - i * 0.085f), V(0.11f - 0.008f * i, 0.11f - 0.008f * i, 0.065f), i % 2 == 0 ? Grey : Black, 7);
            m.Still();
        }

        /// <summary>A rat sitting up, about 0.55 high, looking along +z.</summary>
        static void Sitter(RatMesh m, Color fur, bool raccoon = false)
        {
            m.Ball(V(0, 0.17f, 0), V(0.15f, 0.19f, 0.14f), fur, 8, null, null);
            m.Ball(V(0, 0.42f, 0.03f), V(0.12f, 0.11f, 0.12f), fur, 8);
            m.Cyl(V(0, 0.4f, 0.1f), V(0, 0.37f, 0.23f), 0.075f, 0.025f, raccoon ? White : Mix(fur, Color.white, 0.25f), 7);
            if (raccoon) m.Box(V(0, 0.44f, 0.12f), V(0.22f, 0.06f, 0.08f), Black, 0.01f);
            foreach (int s in new[] { -1, 1 })
            {
                m.Ball(V(s * 0.11f, 0.53f, 0), V(0.075f, 0.075f, 0.035f), raccoon ? Black : Skin, 6);
                m.Ball(V(s * 0.06f, 0.45f, 0.15f), 0.022f, Eye, 5);
                m.Cyl(V(s * 0.12f, 0.27f, 0.05f), V(s * 0.1f, 0.24f, 0.2f), 0.04f, 0.03f, fur, 5);
            }
        }

        static void Wheel(RatMesh m, Vector3 at, float r, float w, Color hub, float perMetre)
        {
            m.Roll(at, perMetre / r);
            m.Cyl(at + V(-w * 0.5f, 0, 0), at + V(w * 0.5f, 0, 0), r, r, Black, 12, hub);
            foreach (int s in new[] { -1, 1 }) m.Box(at + V(s * w * 0.52f, 0, 0), V(0.012f, r * 1.3f, r * 0.24f), Mix(hub, Color.black, 0.4f), 0f);
            m.Still();
        }

        static void Roach(RatMesh m, Color shell, bool big)
        {
            var edge = Mix(shell, Color.black, 0.45f);
            foreach (int s in new[] { -1, 1 })
                for (int i = 0; i < 3; i++)
                {
                    var j = V(s * 0.15f, 0.12f, 0.17f - i * 0.17f);
                    m.Leg(j, 0.5f, (i + (s > 0 ? 0 : 1)) % 2 == 0 ? 0f : Mathf.PI);
                    float back = 0.12f - i * 0.15f;
                    m.Tube(new[] { j, j + V(s * 0.17f, 0.07f, back * 0.5f), j + V(s * 0.3f, -0.115f, back) }, 0.032f, 0.016f, edge, 5);
                }
            m.Gloss = 0.9f;
            m.Bob(0.012f, 0f, 1f);
            m.Loft(new[] { (-0.42f, 0.13f, 0.08f, 0.035f, edge), (-0.3f, 0.145f, 0.2f, 0.08f, shell), (-0.05f, 0.155f, 0.24f, 0.105f, shell), (0.14f, 0.15f, 0.225f, 0.1f, shell), (0.17f, 0.15f, 0.2f, 0.09f, edge) }, 10);
            m.Ball(V(0, 0.16f, 0.24f), V(0.19f, 0.085f, 0.12f), Mix(shell, C(1f, 0.6f, 0.25f), 0.4f), 9);
            m.Box(V(0, 0.255f, -0.08f), V(0.018f, 0.02f, 0.5f), edge, 0f);
            m.Gloss = 0.25f;
            m.Ball(V(0, 0.13f, 0.37f), V(0.09f, 0.06f, 0.07f), edge, 7);
            foreach (int s in new[] { -1, 1 })
            {
                m.Ball(V(s * 0.065f, 0.16f, 0.41f), big ? 0.03f : 0.022f, Eye, 5);
                m.Still();
                m.Sway(V(s * 0.04f, 0.16f, 0.42f), 0.3f, s, 0.2f);
                m.Tube(new[] { V(s * 0.04f, 0.16f, 0.42f), V(s * 0.17f, 0.24f, 0.6f), V(s * 0.3f, 0.2f, 0.8f) }, 0.016f, 0.008f, edge, 4);
            }
            m.Still();
        }

        static void Make(string id, RatMesh m, VerminLook l)
        {
            void Scale(float s, float stride, float len) { m.M = Matrix4x4.Scale(Vector3.one * s); l.Stride = stride; l.Length = len; }
            switch (id)
            {
                case "roach": Scale(0.86f, 0.42f, 0.8f); Roach(m, Shell, false); return;
                case "roachking": Scale(1.3f, 0.6f, 1.2f); Roach(m, C(0.62f, 0.13f, 0.05f), false); Crown(m, V(0, 0.22f, 0.25f), 0.17f); return;
                case "roachzilla":
                    Scale(2.15f, 1f, 1.9f); Roach(m, C(0.3f, 0.09f, 0.04f), true);
                    for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) m.Spike(V(s * 0.11f, 0.22f, 0.12f - i * 0.13f), V(s * 0.06f, 0.15f, -0.04f), 0.035f, C(1f, 0.4f, 0.08f, 0.6f), 4);
                    foreach (int s in new[] { -1, 1 }) m.Tube(new[] { V(s * 0.07f, 0.12f, 0.42f), V(s * 0.13f, 0.12f, 0.53f), V(s * 0.03f, 0.12f, 0.6f) }, 0.035f, 0.012f, Black, 5);
                    return;

                case "rat": Scale(0.98f, 0.62f, 1.3f); Rat(m, Fur); return;
                case "mouse":
                    Scale(0.5f, 0.34f, 0.6f); Beast(m, C(0.72f, 0.7f, 0.68f), White, 1.1f, 0.06f, 0.16f, C(1f, 0.62f, 0.62f)); Tail(m, 0.2f, 0.7f, 0.035f, Skin); return;
                case "panda": Scale(1.12f, 0.72f, 1.5f); l.Waddle = 5f; Raccoon(m); return;
                case "bear":
                    Scale(1.85f, 1.25f, 2f); l.Waddle = 4f;
                    Beast(m, C(0.13f, 0.095f, 0.075f), C(0.4f, 0.28f, 0.2f), 1.55f, 0.14f, 0.075f, C(0.2f, 0.14f, 0.1f), true, false, 0.7f);
                    m.Ball(V(0, 0.42f, -0.02f), V(0.22f, 0.13f, 0.2f), C(0.17f, 0.12f, 0.09f), 8);
                    m.Up(0, 0.5f, 0.26f, 0.56f, 0.2f, 0.21f, Tin, 12); m.Up(0, 0.56f, 0.26f, 0.6f, 0.05f, 0.05f, Iron, 7);   // (a bin lid for a hat)
                    m.Box(V(0.16f, 0.5f, -0.15f), V(0.2f, 0.05f, 0.14f), Yellow, 0.01f, Q(0, 30f, -20f));
                    return;

                case "can":   // a rat that found armour
                    Scale(1.05f, 0.5f, 1.2f);
                    Beast(m, Fur, White, 0.85f, 0.09f, 0.095f, Skin); Tail(m, 0.24f, 0.45f, 0.04f, Skin);
                    m.Bob(0.025f, 0f, 1f); m.Gloss = 0.8f;
                    m.Cyl(V(0, 0.29f, -0.38f), V(0, 0.29f, 0.14f), 0.235f, 0.235f, Tin, 14); m.Cyl(V(0, 0.29f, -0.26f), V(0, 0.29f, 0.03f), 0.242f, 0.242f, Red, 14, Red); m.Cyl(V(0, 0.29f, -0.15f), V(0, 0.29f, -0.08f), 0.247f, 0.247f, White, 14, White);
                    m.Ring(V(0, 0.29f, -0.38f), Vector3.forward, 0.235f, 0.02f, Tin, 14, 4); m.Ring(V(0, 0.29f, 0.14f), Vector3.forward, 0.235f, 0.02f, Tin, 14, 4);
                    m.Still();
                    return;

                case "scooter":   // a possum who never signalled in its life
                    Scale(1.2f, Rolls, 1.5f);
                    Wheel(m, V(0, 0.16f, 0.46f), 0.16f, 0.09f, Tin, 1f / 1.2f); Wheel(m, V(0, 0.16f, -0.42f), 0.16f, 0.1f, Tin, 1f / 1.2f);
                    m.Gloss = 0.7f; m.Box(V(0, 0.17f, 0.02f), V(0.26f, 0.08f, 0.56f), Red, 0.03f); m.Box(V(0, 0.35f, -0.34f), V(0.27f, 0.26f, 0.42f), Red, 0.08f); m.Box(V(0, 0.36f, 0.32f), V(0.34f, 0.46f, 0.07f), Red, 0.03f, Q(-14f, 0, 0)); m.Box(V(0, 0.51f, -0.32f), V(0.22f, 0.07f, 0.4f), Black, 0.03f);
                    m.Cyl(V(0, 0.3f, 0.42f), V(0, 0.76f, 0.26f), 0.035f, 0.035f, Tin, 7); m.Cyl(V(-0.25f, 0.76f, 0.25f), V(0.25f, 0.76f, 0.25f), 0.03f, 0.03f, Black, 6); m.Cyl(V(0, 0.64f, 0.34f), V(0, 0.64f, 0.42f), 0.08f, 0.09f, Tin, 9, Lamp); m.Gloss = 0.25f;
                    In(m, V(0, 0.52f, -0.24f), Quaternion.identity, 1.15f, () => { Sitter(m, C(0.72f, 0.72f, 0.72f)); m.Ball(V(0, 0.42f, 0.08f), V(0.1f, 0.095f, 0.1f), White, 7); m.Ball(V(0, 0.5f, -0.01f), V(0.135f, 0.09f, 0.14f), Yellow, 8); });
                    m.Sway(V(0, 0.6f, -0.45f), 0.3f, 0, 0.3f); m.Tube(new[] { V(0, 0.58f, -0.42f), V(0.05f, 0.66f, -0.68f), V(-0.03f, 0.86f, -0.84f) }, 0.045f, 0.018f, Skin); m.Still();
                    return;

                case "cart":   // four raccoons and a shopping cart
                    Scale(1.5f, Rolls, 2f);
                    foreach (int s in new[] { -1, 1 }) { Wheel(m, V(s * 0.24f, 0.08f, 0.36f), 0.08f, 0.05f, Red, 1f / 1.5f); Wheel(m, V(s * 0.24f, 0.08f, -0.3f), 0.08f, 0.05f, Red, 1f / 1.5f); }
                    m.Gloss = 0.8f;
                    for (int i = 0; i < 4; i++) { float t = i / 3f, y = 0.24f + t * 0.4f, w = 0.24f + t * 0.07f, z0 = -0.36f - t * 0.05f, z1 = 0.38f + t * 0.12f; foreach (int s in new[] { -1, 1 }) m.Box(V(s * w, y, (z0 + z1) * 0.5f), V(0.03f, 0.03f, z1 - z0), Tin, 0f); m.Box(V(0, y, z1), V(w * 2f, 0.03f, 0.03f), Tin, 0f); m.Box(V(0, y, z0), V(w * 2f, 0.03f, 0.03f), Tin, 0f); }
                    for (int i = 0; i < 6; i++) foreach (int s in new[] { -1, 1 }) { float z = -0.34f + i * 0.15f; m.Cyl(V(s * 0.24f, 0.24f, z), V(s * 0.31f, 0.64f, z * 1.15f), 0.014f, 0.014f, Tin, 4); }
                    m.Box(V(0, 0.23f, 0), V(0.48f, 0.03f, 0.74f), Iron, 0f); m.Box(V(0, 0.14f, 0.02f), V(0.4f, 0.03f, 0.7f), Tin, 0f); m.Cyl(V(-0.32f, 0.76f, -0.5f), V(0.32f, 0.76f, -0.5f), 0.045f, 0.045f, Red, 8); foreach (int s in new[] { -1, 1 }) m.Cyl(V(s * 0.3f, 0.64f, -0.41f), V(s * 0.3f, 0.76f, -0.5f), 0.025f, 0.025f, Tin, 5);
                    m.Gloss = 0.25f;
                    m.Box(V(0.3f, 0.5f, 0.1f), V(0.05f, 0.34f, 0.5f), C(0.55f, 0.58f, 0.62f), 0.01f); m.Box(V(-0.3f, 0.5f, 0.1f), V(0.05f, 0.34f, 0.5f), C(0.75f, 0.2f, 0.1f), 0.01f); m.Box(V(0, 0.44f, 0.52f), V(0.52f, 0.36f, 0.05f), Yellow, 0.01f);   // (road signs for plates)
                    In(m, V(-0.12f, 0.26f, 0.2f), Quaternion.identity, 1.05f, () => Sitter(m, Grey, true)); In(m, V(0.13f, 0.26f, 0.05f), Q(0, 25f, 0), 1.0f, () => Sitter(m, Grey, true)); In(m, V(-0.06f, 0.26f, -0.22f), Q(0, -20f, 0), 1.15f, () => Sitter(m, Grey, true));
                    m.Cyl(V(0.2f, 0.5f, 0.1f), V(0.28f, 1.1f, 0.25f), 0.025f, 0.04f, C(0.6f, 0.4f, 0.2f), 6);
                    return;

                case "pigeon":   // it knows what the government is up to
                    Scale(1.0f, 1f, 0.9f); l.Air = 2.3f; l.Idle = 9f;
                    m.Loft(new[] { (-0.5f, 0.02f, 0.14f, 0.015f, C(0.35f, 0.37f, 0.42f)), (-0.32f, 0.03f, 0.1f, 0.05f, C(0.4f, 0.42f, 0.48f)), (-0.1f, 0.03f, 0.17f, 0.15f, C(0.55f, 0.57f, 0.63f)), (0.12f, 0.05f, 0.16f, 0.16f, C(0.5f, 0.52f, 0.58f)), (0.25f, 0.13f, 0.09f, 0.1f, C(0.15f, 0.5f, 0.38f)), (0.33f, 0.2f, 0.085f, 0.085f, C(0.4f, 0.25f, 0.5f)), (0.41f, 0.2f, 0.05f, 0.05f, C(0.45f, 0.47f, 0.52f)) }, 9);
                    m.Spike(V(0, 0.19f, 0.41f), V(0, -0.03f, 0.13f), 0.035f, Yellow, 5);
                    m.Gloss = 1f; m.Cyl(V(0, 0.25f, 0.31f), V(0, 0.52f, 0.24f), 0.13f, 0.005f, Tin, 7); m.Gloss = 0.25f;
                    foreach (int s in new[] { -1, 1 })
                    {
                        m.Ball(V(s * 0.075f, 0.22f, 0.36f), 0.022f, Eye, 5);
                        m.Flap(V(s * 0.12f, 0.1f, 0.05f), s * 0.6f, 0f);
                        m.Sheet(V(s * 0.12f, 0.1f, 0.2f), V(s * 0.45f, 0.13f, 0.2f), V(s * 0.45f, 0.13f, -0.1f), V(s * 0.12f, 0.1f, -0.16f), C(0.62f, 0.64f, 0.7f)); m.Sheet(V(s * 0.45f, 0.13f, 0.2f), V(s * 0.8f, 0.1f, 0.02f), V(s * 0.72f, 0.1f, -0.16f), V(s * 0.45f, 0.13f, -0.1f), C(0.2f, 0.21f, 0.25f));
                        m.Still();
                    }
                    return;

                case "drone":   // stolen, obviously
                    Scale(1.3f, 1f, 1.2f); l.Air = 2.3f; l.Idle = 16f;
                    m.Gloss = 0.5f; m.Box(V(0, 0.14f, 0), V(0.34f, 0.12f, 0.44f), Iron, 0.05f); m.Ball(V(0, 0.13f, 0.24f), 0.05f, C(1f, 0.2f, 0.1f, 1f), 6);
                    foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
                    {
                        var p = V(sx * 0.42f, 0.18f, sz * 0.38f);
                        m.Cyl(V(sx * 0.1f, 0.15f, sz * 0.12f), p, 0.035f, 0.03f, White, 6); m.Up(p.x, 0.14f, p.z, 0.25f, 0.055f, 0.05f, Iron, 8); m.Ring(p + V(0, 0.08f, 0), Vector3.up, 0.24f, 0.022f, C(1f, 0.5f, 0.08f, 0.3f), 14, 4);
                        m.Turn(p, 1f); m.Box(p + V(0, 0.09f, 0), V(0.42f, 0.014f, 0.05f), Tin, 0f); m.Still();
                    }
                    m.Gloss = 0.25f; m.Box(V(0, -0.1f, 0), V(0.36f, 0.3f, 0.34f), C(0.72f, 0.5f, 0.28f), 0.02f); m.Box(V(0, -0.1f, 0), V(0.38f, 0.31f, 0.07f), C(0.9f, 0.85f, 0.6f), 0f);
                    In(m, V(0, 0.18f, -0.02f), Quaternion.identity, 0.95f, () => { Sitter(m, Fur); m.Box(V(0, 0.46f, 0.1f), V(0.24f, 0.07f, 0.1f), C(0.2f, 0.5f, 0.7f, 0.3f), 0.02f); });
                    return;

                case "zeppelin":   // bin bags, hot air
                    Scale(1.6f, 1f, 2.6f); l.Air = 2.5f; l.Idle = 7f;
                    m.Gloss = 0.75f;
                    var bag = C(0.09f, 0.095f, 0.11f); var bag2 = C(0.16f, 0.17f, 0.2f);
                    m.Loft(new[] { (-0.85f, 0.8f, 0.05f, 0.05f, bag), (-0.68f, 0.8f, 0.25f, 0.24f, bag2), (-0.4f, 0.82f, 0.4f, 0.37f, bag), (-0.36f, 0.82f, 0.36f, 0.34f, Yellow), (-0.3f, 0.82f, 0.42f, 0.39f, bag2), (0.02f, 0.82f, 0.45f, 0.42f, bag), (0.06f, 0.82f, 0.41f, 0.38f, Yellow), (0.12f, 0.82f, 0.44f, 0.41f, bag2), (0.45f, 0.82f, 0.36f, 0.33f, bag), (0.7f, 0.8f, 0.18f, 0.17f, bag2), (0.8f, 0.8f, 0.04f, 0.04f, bag) }, 11);
                    m.Gloss = 0.25f;
                    foreach (int s in new[] { -1, 1 }) m.Box(V(s * 0.3f, 0.8f, -0.75f), V(0.4f, 0.03f, 0.3f), Red, 0.01f); m.Box(V(0, 1.05f, -0.75f), V(0.03f, 0.42f, 0.3f), Red, 0.01f);
                    m.Box(V(0, 0.12f, 0.02f), V(0.36f, 0.22f, 0.7f), C(0.55f, 0.36f, 0.18f), 0.04f); foreach (int s in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) m.Cyl(V(s * 0.16f, 0.2f, z * 0.28f), V(s * 0.26f, 0.55f, z * 0.34f), 0.014f, 0.014f, C(0.8f, 0.75f, 0.6f), 4);
                    In(m, V(0, 0.16f, 0.2f), Quaternion.identity, 0.75f, () => Sitter(m, Fur)); In(m, V(0.02f, 0.16f, -0.12f), Q(0, 160f, 0), 0.75f, () => Sitter(m, Grey));
                    m.Flap(V(0, 0.14f, -0.42f), 0f); m.Still(); m.Cyl(V(0, 0.14f, -0.33f), V(0, 0.14f, -0.45f), 0.05f, 0.05f, Iron, 7);
                    m.Box(V(0, 0.14f, -0.46f), V(0.36f, 0.06f, 0.02f), Tin, 0f, Q(0, 0, 40f)); m.Box(V(0, 0.14f, -0.46f), V(0.36f, 0.06f, 0.02f), Tin, 0f, Q(0, 0, 130f));
                    return;

                case "squirrel":
                    Scale(0.72f, 0.8f, 0.8f); l.Hop = 0.16f;
                    var sq = C(0.72f, 0.3f, 0.1f);
                    Beast(m, sq, White, 1f, 0.09f, 0.055f, sq);
                    m.Sway(V(0, 0.3f, -0.4f), 0.15f, 0, 0.5f); m.Ball(V(0, 0.4f, -0.5f), V(0.12f, 0.2f, 0.13f), sq, 8); m.Ball(V(0, 0.66f, -0.52f), V(0.17f, 0.23f, 0.16f), C(0.85f, 0.42f, 0.18f), 9); m.Ball(V(0, 0.84f, -0.38f), V(0.13f, 0.12f, 0.15f), C(0.92f, 0.55f, 0.28f), 8); m.Still();
                    return;

                case "goose":
                    Scale(1.12f, 0.62f, 1.1f); l.Waddle = 9f;
                    foreach (int s in new[] { -1, 1 }) { var j = V(s * 0.1f, 0.28f, -0.02f); m.Leg(j, 0.6f, s > 0 ? 0 : Mathf.PI); m.Cyl(j, V(s * 0.1f, 0.03f, 0), 0.03f, 0.025f, Yellow, 5); m.Box(V(s * 0.1f, 0.02f, 0.06f), V(0.13f, 0.03f, 0.18f), C(1f, 0.5f, 0.08f), 0.005f); }
                    m.Still();
                    m.Loft(new[] { (-0.52f, 0.46f, 0.03f, 0.02f, White), (-0.34f, 0.42f, 0.14f, 0.11f, White), (-0.05f, 0.38f, 0.21f, 0.18f, White), (0.18f, 0.4f, 0.15f, 0.16f, White), (0.29f, 0.45f, 0.06f, 0.09f, White) }, 9);
                    foreach (int s in new[] { -1, 1 }) m.Ball(V(s * 0.19f, 0.43f, -0.1f), V(0.06f, 0.12f, 0.27f), C(0.7f, 0.72f, 0.76f), 8);
                    m.Tube(new[] { V(0, 0.45f, 0.22f), V(0, 0.65f, 0.34f), V(0, 0.88f, 0.33f), V(0, 0.99f, 0.36f) }, 0.085f, 0.06f, White, 8); m.Ball(V(0, 1.0f, 0.39f), V(0.075f, 0.075f, 0.1f), White, 8); m.Cyl(V(0, 0.99f, 0.46f), V(0, 0.97f, 0.63f), 0.045f, 0.02f, C(1f, 0.48f, 0.05f), 7);
                    foreach (int s in new[] { -1, 1 }) m.Ball(V(s * 0.06f, 1.02f, 0.43f), 0.022f, Eye, 5);
                    return;

                case "taxi":
                    Scale(1.12f, Rolls, 1.9f);
                    foreach (int s in new[] { -1, 1 }) { Wheel(m, V(s * 0.36f, 0.16f, 0.5f), 0.16f, 0.12f, Tin, 1f / 1.12f); Wheel(m, V(s * 0.36f, 0.16f, -0.5f), 0.16f, 0.12f, Tin, 1f / 1.12f); }
                    m.Gloss = 0.8f; m.Box(V(0, 0.32f, 0), V(0.78f, 0.3f, 1.6f), Yellow, 0.08f); m.Box(V(0, 0.58f, -0.08f), V(0.66f, 0.28f, 0.8f), Yellow, 0.09f); m.Box(V(0, 0.58f, -0.08f), V(0.68f, 0.17f, 0.66f), C(0.06f, 0.08f, 0.1f), 0.02f); m.Box(V(0, 0.58f, -0.08f), V(0.56f, 0.17f, 0.82f), C(0.06f, 0.08f, 0.1f), 0.02f); m.Gloss = 0.25f;
                    for (int i = 0; i < 10; i++) foreach (int s in new[] { -1, 1 }) m.Box(V(s * 0.392f, 0.36f + i % 2 * 0.05f, -0.68f + i * 0.15f), V(0.012f, 0.05f, 0.15f), Black, 0f);
                    m.Box(V(0, 0.77f, 0.02f), V(0.34f, 0.12f, 0.13f), Lamp, 0.02f); foreach (int s in new[] { -1, 1 }) { m.Box(V(s * 0.27f, 0.35f, 0.8f), V(0.16f, 0.1f, 0.03f), Lamp, 0f); m.Box(V(s * 0.27f, 0.35f, -0.8f), V(0.16f, 0.08f, 0.03f), C(1f, 0.08f, 0.05f, 0.9f), 0f); } m.Box(V(0, 0.22f, 0.81f), V(0.74f, 0.07f, 0.06f), Tin, 0.01f);
                    In(m, V(0.33f, 0.36f, 0.1f), Q(0, 45f, -14f), 0.85f, () => Sitter(m, Fur)); In(m, V(-0.34f, 0.36f, -0.2f), Q(0, -50f, 14f), 0.85f, () => Sitter(m, Grey)); In(m, V(0.1f, 0.7f, -0.3f), Q(0, 10f, 0), 0.9f, () => Sitter(m, Fur));
                    return;

                case "garbage":
                    Scale(1.3f, Rolls, 2.4f);
                    foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { 0.62f, -0.3f, -0.62f }) Wheel(m, V(s * 0.36f, 0.17f, z), 0.17f, 0.13f, C(0.5f, 0.5f, 0.3f), 1f / 1.3f);
                    var gr = C(0.16f, 0.46f, 0.2f); m.Gloss = 0.5f; m.Box(V(0, 0.48f, 0.68f), V(0.76f, 0.6f, 0.42f), gr, 0.06f); m.Box(V(0, 0.58f, 0.86f), V(0.66f, 0.26f, 0.08f), C(0.06f, 0.08f, 0.1f), 0.02f); m.Box(V(0, 0.62f, -0.2f), V(0.86f, 0.84f, 1.24f), Mix(gr, Color.white, 0.12f), 0.08f); m.Gloss = 0.25f;
                    for (int i = 0; i < 4; i++) foreach (int s in new[] { -1, 1 }) m.Box(V(s * 0.44f, 0.62f, -0.65f + i * 0.3f), V(0.03f, 0.74f, 0.06f), Mix(gr, Color.black, 0.3f), 0f);
                    m.Box(V(0, 0.5f, -0.86f), V(0.8f, 0.6f, 0.14f), Black, 0.02f); m.Box(V(0, 0.98f, -0.86f), V(0.86f, 0.2f, 0.26f), gr, 0.04f); foreach (var p in new[] { V(-0.22f, 0.4f, -0.94f), V(0.2f, 0.34f, -0.97f), V(0.02f, 0.62f, -0.93f), V(0.2f, 1.1f, -0.3f), V(-0.12f, 1.1f, -0.1f) }) m.Ball(p, V(0.17f, 0.15f, 0.15f), C(0.12f, 0.12f, 0.15f), 7);
                    foreach (int s in new[] { -1, 1 }) { m.Box(V(s * 0.28f, 0.3f, 0.9f), V(0.13f, 0.1f, 0.03f), Lamp, 0f); m.Box(V(s * 0.3f, 1.09f, 0.25f), V(0.1f, 0.09f, 0.1f), C(1f, 0.55f, 0.08f, 0.9f), 0.01f); }
                    In(m, V(-0.05f, 1.02f, 0.28f), Quaternion.identity, 0.95f, () => Sitter(m, Fur)); In(m, V(0.42f, 0.4f, -0.8f), Q(0, 90f, 0), 0.8f, () => Sitter(m, Grey)); In(m, V(-0.4f, 0.55f, 0.72f), Q(0, -60f, 10f), 0.8f, () => Sitter(m, Fur));
                    return;

                case "monster":
                    Scale(1.4f, Rolls, 2.4f);
                    foreach (int s in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) { Wheel(m, V(s * 0.46f, 0.34f, z * 0.5f), 0.34f, 0.28f, Yellow, 1f / 1.4f); }
                    m.Box(V(0, 0.42f, 0), V(0.5f, 0.12f, 1.1f), Iron, 0.02f); foreach (int s in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) m.Cyl(V(s * 0.3f, 0.36f, z * 0.5f), V(s * 0.2f, 0.72f, z * 0.3f), 0.045f, 0.045f, Yellow, 6);
                    m.Gloss = 0.8f; m.Box(V(0, 0.8f, 0), V(0.72f, 0.26f, 1.5f), Red, 0.07f); m.Box(V(0, 0.95f, 0.45f), V(0.62f, 0.1f, 0.5f), Red, 0.04f); m.Box(V(0, 1.06f, 0.0f), V(0.6f, 0.32f, 0.5f), C(0.06f, 0.08f, 0.1f), 0.04f); m.Box(V(0, 1.24f, 0), V(0.64f, 0.06f, 0.5f), Red, 0.02f); m.Gloss = 0.25f;
                    for (int i = 0; i < 3; i++) foreach (int s in new[] { -1, 1 }) { m.Box(V(s * 0.365f, 0.8f, 0.5f - i * 0.17f), V(0.015f, 0.2f - i * 0.05f, 0.11f), Yellow, 0f, Q(25f, 0, 0)); }
                    m.Box(V(0, 1.31f, 0.1f), V(0.6f, 0.08f, 0.07f), Lamp, 0.01f); foreach (int s in new[] { -1, 1 }) { m.Box(V(s * 0.25f, 0.82f, 0.76f), V(0.15f, 0.12f, 0.03f), Lamp, 0f); m.Cyl(V(s * 0.28f, 0.9f, -0.35f), V(s * 0.3f, 1.4f, -0.45f), 0.05f, 0.06f, Tin, 8, Black); m.Spike(V(s * 0.24f, 0.68f, 0.76f), V(0, 0, 0.26f), 0.07f, Tin, 6); }
                    In(m, V(0, 1.26f, -0.08f), Quaternion.identity, 1.25f, () => Sitter(m, Grey, true)); In(m, V(-0.17f, 0.93f, -0.55f), Q(0, -160f, 0), 0.95f, () => Sitter(m, Fur)); In(m, V(0.18f, 0.93f, -0.55f), Q(0, 170f, 0), 0.95f, () => Sitter(m, Grey));
                    return;

                case "boss": Scale(1.25f, 0.7f, 1.1f); l.Waddle = 7f; Suit(m, C(0.2f, 0.22f, 0.34f), Fur, Red, 0); return;
                case "don": Scale(1.6f, 0.8f, 1.3f); l.Waddle = 6f; Suit(m, C(0.07f, 0.07f, 0.085f), C(0.33f, 0.31f, 0.33f), Yellow, 1); return;
                case "ratking":   // tails knotted, one mind, bad ideas
                    Scale(1.25f, 0.62f, 2.4f);
                    m.Ball(V(0, 0.3f, 0), V(0.26f, 0.22f, 0.26f), Skin, 9);
                    for (int i = 0; i < 6; i++)
                    {
                        int ii = i;
                        In(m, V(0, 0, 0), Q(0, i * 60f, 0), 1f, () => { m.Tube(new[] { V(0, 0.4f, 0.02f), V(0.1f, 0.42f, 0.16f), V(0, 0.26f, 0.3f) }, 0.05f, 0.05f, Skin, 6); In(m, V(0, 0, 0.72f), Quaternion.identity, 0.88f, () => Beast(m, ii % 2 == 0 ? C(0.27f, 0.22f, 0.2f) : C(0.45f, 0.42f, 0.42f), White, 1.05f, 0.1f, 0.1f, Skin)); });
                    }
                    In(m, V(0, 0.42f, 0), Quaternion.identity, 1.7f, () => { Sitter(m, C(0.86f, 0.84f, 0.82f)); m.Ball(V(0, 0.16f, -0.05f), V(0.19f, 0.2f, 0.16f), C(0.55f, 0.04f, 0.1f), 8); Crown(m, V(0, 0.5f, 0.02f), 0.13f); });
                    return;
            }
        }

        /// <summary>A rat on its hind legs, dressed for a meeting.</summary>
        static void Suit(RatMesh m, Color cloth, Color fur, Color tie, int hat)
        {
            foreach (int s in new[] { -1, 1 })
            {
                var j = V(s * 0.12f, 0.36f, 0);
                m.Leg(j, 0.5f, s > 0 ? 0f : Mathf.PI);
                m.Cyl(j, V(s * 0.13f, 0.06f, 0), 0.1f, 0.075f, cloth, 7); m.Box(V(s * 0.13f, 0.04f, 0.05f), V(0.12f, 0.08f, 0.24f), Black, 0.02f);
                m.Leg(V(s * 0.24f, 0.78f, 0), 0.45f, s > 0 ? Mathf.PI : 0f);
                m.Cyl(V(s * 0.23f, 0.78f, 0), V(s * 0.33f, 0.46f, 0.08f), 0.085f, 0.065f, cloth, 7); m.Ball(V(s * 0.33f, 0.43f, 0.09f), 0.06f, Skin, 6);
            }
            m.Still();
            m.Lathe(V(0, 0, 0), new[] { (0.2f, 0.3f, cloth), (0.3f, 0.42f, cloth), (0.31f, 0.6f, cloth), (0.25f, 0.8f, cloth), (0.12f, 0.9f, White), (0f, 0.92f, White) }, 11);
            m.Box(V(0, 0.66f, 0.27f), V(0.14f, 0.3f, 0.04f), White, 0.01f, Q(-14f, 0, 0)); m.Box(V(0, 0.64f, 0.3f), V(0.055f, 0.27f, 0.03f), tie, 0f, Q(-14f, 0, 0));
            m.Ball(V(0, 1.02f, 0.03f), V(0.165f, 0.15f, 0.16f), fur, 9); m.Cyl(V(0, 1.0f, 0.12f), V(0, 0.96f, 0.36f), 0.1f, 0.035f, Mix(fur, Color.white, 0.25f), 8); m.Ball(V(0, 0.96f, 0.37f), 0.035f, Skin, 6);
            foreach (int s in new[] { -1, 1 }) { m.Ball(V(s * 0.16f, 1.15f, -0.02f), V(0.11f, 0.11f, 0.045f), Skin, 8); m.Ball(V(s * 0.075f, 1.06f, 0.17f), 0.026f, Eye, 5); }
            m.Cyl(V(0.05f, 0.94f, 0.3f), V(0.14f, 0.93f, 0.48f), 0.026f, 0.026f, C(0.4f, 0.2f, 0.09f), 6); m.Ball(V(0.145f, 0.93f, 0.49f), 0.032f, C(1f, 0.45f, 0.1f, 1f), 5);
            if (hat == 1)
            {
                m.Up(0, 1.14f, 0.02f, 1.17f, 0.3f, 0.3f, Black, 14); m.Up(0, 1.17f, 0.02f, 1.21f, 0.18f, 0.175f, White, 12); m.Up(0, 1.21f, 0.02f, 1.32f, 0.17f, 0.14f, Black, 12);
                m.Lathe(V(0, 0, 0), new[] { (0.33f, 0.3f, C(0.1f, 0.1f, 0.12f)), (0.35f, 0.62f, C(0.1f, 0.1f, 0.12f)), (0.29f, 0.82f, C(0.1f, 0.1f, 0.12f)) }, 11);
                m.Box(V(0, 0.66f, 0.33f), V(0.16f, 0.32f, 0.04f), White, 0.01f, Q(-12f, 0, 0)); m.Box(V(0, 0.64f, 0.36f), V(0.06f, 0.28f, 0.03f), tie, 0f, Q(-12f, 0, 0)); m.Ring(V(0, 0.8f, 0.05f), V(0, 1f, 0.7f), 0.2f, 0.022f, Gold, 14, 4);
            }
            m.Sway(V(0, 0.35f, -0.25f), 0.3f, 0, 0.5f); m.Tube(new[] { V(0, 0.36f, -0.24f), V(0.06f, 0.2f, -0.45f), V(-0.04f, 0.1f, -0.7f), V(0.05f, 0.09f, -0.9f) }, 0.05f, 0.018f, Skin); m.Still();
        }
    }
}
