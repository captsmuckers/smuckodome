using System;
using System.Collections.Generic;
using UnityEngine;
using static SmuckoDome.Modes.TowerWars.RatMesh;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>What flies out of a rig when it fires (TwShots draws it).</summary>
    public enum RatShot { None, Steam, Spud, Fire, Ice, Arc, Snap, Gas, Coin, Nail, Paint, Oil, Shrapnel, Water, Bag, Goo, Shove, Clang }

    /// <summary>One rig at one level: the part that stands, the part that turns to its target (its own origin at Pivot), where its shots come out.</summary>
    public sealed class RigLook
    {
        public Mesh Base = null!;
        public Mesh? Head;
        public Vector3 Pivot, Muzzle;
        public RatShot Shot;
        /// <summary>The head kicks back this far when it fires; Slam: it swings down instead (degrees).</summary>
        public float Kick = 0.08f, Slam;
        public float Top;
    }

    /// <summary>
    /// RAT RACE's rigs: five crews, five rigs each, three levels and two level-4 branches (<see cref="Get"/>: crew, slot, level 1..3, 4 / 5 =
    /// branch). A crew has one colour family (the SUPER copper and red, the EXTERMINATOR acid green and yellow, the MECHANIC orange and black,
    /// the COOK steel and fire, the RIOT SQUAD blue and white); inside a crew every rig has its own outline from above. A level more is bigger
    /// and has more of what it does; what it stands on tells the level: a pallet, a steel plate, a striped slab, a slab with a lit edge.
    /// Made once, shared by every rig of its kind.
    /// </summary>
    public static partial class RatRigs
    {
        static readonly Dictionary<int, RigLook> Made = new Dictionary<int, RigLook>();

        public static RigLook Get(int crew, int slot, int lv)
        {
            crew = Mathf.Clamp(crew, 0, 4); slot = Mathf.Clamp(slot, 0, 4); lv = Mathf.Clamp(lv, 1, 5);
            int key = crew * 100 + slot * 10 + lv;
            if (Made.TryGetValue(key, out var l) && l.Base != null)
                return l;
            return Made[key] = Make(crew, slot, lv);
        }

        // ---- colours
        static readonly Color Copper = C(0.72f, 0.34f, 0.16f), Rust = C(0.42f, 0.19f, 0.09f), Red = C(0.8f, 0.1f, 0.07f), Steel = C(0.55f, 0.58f, 0.62f), Chrome = C(0.8f, 0.83f, 0.88f),
            Iron = C(0.13f, 0.13f, 0.15f), Black = C(0.05f, 0.05f, 0.06f), Wood = C(0.5f, 0.32f, 0.17f), Pale = C(0.68f, 0.5f, 0.31f), Bone = C(0.88f, 0.84f, 0.74f), White = C(0.92f, 0.94f, 0.95f),
            Acid = C(0.3f, 0.55f, 0.12f), Yellow = C(0.95f, 0.75f, 0.08f), Orange = C(0.98f, 0.45f, 0.06f), Blue = C(0.1f, 0.3f, 0.85f), Navy = C(0.07f, 0.12f, 0.32f), Gold = C(1f, 0.72f, 0.15f),
            Slab = C(0.38f, 0.38f, 0.4f), Brown = C(0.33f, 0.2f, 0.1f), Pink = C(1f, 0.4f, 0.65f), Purple = C(0.55f, 0.15f, 0.8f), Ice = C(0.62f, 0.88f, 1f), Puddle = C(0.12f, 0.4f, 0.6f);
        static readonly Color Hot = C(1f, 0.42f, 0.06f, 0.95f), Flame = C(1f, 0.68f, 0.14f, 1f), Spark = C(0.35f, 0.68f, 0.95f, 0.75f), Toxic = C(0.36f, 0.8f, 0.16f, 0.6f), Frost = C(0.6f, 0.9f, 1f, 0.55f), Lamp = C(1f, 0.93f, 0.7f, 1f);
        static readonly Color[] Crew = { C(0.95f, 0.3f, 0.12f, 1f), C(0.38f, 0.66f, 0.14f, 1f), C(1f, 0.6f, 0.08f, 1f), C(1f, 0.25f, 0.12f, 1f), C(0.2f, 0.55f, 1f, 1f) };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Quaternion Q(float x, float y, float z) => Quaternion.Euler(x, y, z);

        /// <summary>What it stands on. Returns its top.</summary>
        static float Foot(RatMesh b, int crew, int lv)
        {
            if (lv == 1)
            {
                for (int i = -2; i <= 2; i++)
                    b.Box(V(i * 0.2f, 0.07f, 0), V(0.15f, 0.05f, 0.94f), i % 2 == 0 ? C(0.27f, 0.17f, 0.1f) : C(0.2f, 0.125f, 0.075f), 0.01f);
                b.Box(V(0, 0.025f, 0.36f), V(0.92f, 0.05f, 0.1f), Brown, 0f);
                b.Box(V(0, 0.025f, -0.36f), V(0.92f, 0.05f, 0.1f), Brown, 0f);
                return 0.1f;
            }
            if (lv == 2)
            {
                b.Box(V(0, 0.06f, 0), V(1.06f, 0.12f, 1.06f), Iron, 0.03f, null, C(0.25f, 0.27f, 0.31f));
                foreach (int x in new[] { -1, 1 })
                    foreach (int z in new[] { -1, 1 })
                        b.Up(x * 0.44f, 0.12f, z * 0.44f, 0.16f, 0.05f, 0.04f, Chrome, 6);
                return 0.12f;
            }
            float w = lv == 3 ? 1.16f : 1.22f, y = lv == 3 ? 0.16f : 0.2f;
            b.Box(V(0, y * 0.5f, 0), V(w, y, w), Iron, 0.03f, null, C(0.2f, 0.2f, 0.22f));
            var c = Crew[crew];
            if (lv == 3)
                for (int s = 0; s < 4; s++)
                    for (int i = 0; i < 5; i++)
                    {
                        var was = b.M;
                        b.M = Matrix4x4.Rotate(Q(0, s * 90f, 0));
                        b.Box(V((i - 2) * 0.22f, y + 0.004f, w * 0.5f - 0.075f), V(0.11f, 0.012f, 0.1f), C(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f, 0.12f), 0f);
                        b.M = was;
                    }
            else
                for (int s = 0; s < 4; s++)
                {
                    var was = b.M;
                    b.M = Matrix4x4.Rotate(Q(0, s * 90f, 0));
                    b.Box(V(0, y, w * 0.5f - 0.025f), V(w - 0.02f, 0.05f, 0.05f), C(c.r, c.g, c.b, 0.35f), 0f);
                    b.M = was;
                }
            return y;
        }

        /// <summary>A flame of three tongues.</summary>
        static void Fire(RatMesh b, Vector3 at, float r, float h)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f;
                var p = at + V(Mathf.Cos(a) * r * 0.45f, 0, Mathf.Sin(a) * r * 0.45f);
                b.Sway(at + V(0, 0, 0), 0.35f, i * 2f, 1f);
                b.Lathe(p, new[] { (r * 0.5f, 0f, Hot), (r * 0.62f, h * 0.22f, Hot), (r * 0.36f, h * (0.5f + 0.1f * i), Flame), (0f, h * (0.8f + 0.12f * i), Flame) }, 7);
            }
            b.Still();
        }

        static void Smoke(RatMesh b, Vector3 at, float r, Color c)
        {
            for (int i = 0; i < 3; i++)
            {
                b.Sway(at, 0.3f, i * 1.7f, 0.5f);
                b.Ball(at + V((i % 2 * 2 - 1) * r * 0.35f, i * r * 0.95f, i * r * 0.2f), r * (1f - i * 0.2f), c, 7);
            }
            b.Still();
        }

        static void Pool(RatMesh b, float r, float y, Color c, float gloss = 0.95f)
        {
            float g = b.Gloss;
            b.Gloss = gloss;
            b.Lathe(V(0, 0, 0), new[] { (r, 0.02f, c), (r * 0.97f, y, c), (r * 0.6f, y + 0.012f, Mix(c, Color.white, 0.1f)), (0f, y + 0.012f, c) }, 14);
            b.Gloss = g;
        }

        static void Bolt(RatMesh b, Vector3 a, Vector3 z, float r, Color c, int n = 5)
        {
            var p = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
                p[i] = Vector3.Lerp(a, z, (float)i / n) + (i == 0 || i == n ? Vector3.zero : V((i % 2 * 2 - 1) * 0.07f, (i % 3 - 1) * 0.04f, (i % 2 == 0 ? 1 : -1) * 0.05f));
            b.Tube(p, r, r, c, 5);
        }

        static RigLook Make(int crew, int slot, int lv)
        {
            var b = new RatMesh();
            var h = new RatMesh();
            var l = new RigLook();
            float y = Foot(b, crew, lv);
            float k = lv == 1 ? 0.98f : lv == 2 ? 1.08f : lv == 3 ? 1.18f : 1.26f;
            b.M = Matrix4x4.TRS(V(0, y, 0), Quaternion.identity, Vector3.one * k);
            h.M = Matrix4x4.Scale(Vector3.one * k);
            switch (crew)
            {
                case 0: Super(l, b, h, slot, lv); break;
                case 1: Exterminator(l, b, h, slot, lv); break;
                case 2: Mechanic(l, b, h, slot, lv); break;
                case 3: Cook(l, b, h, slot, lv); break;
                default: Riot(l, b, h, slot, lv); break;
            }
            string name = "rig" + crew + slot + "_" + lv;
            l.Pivot = V(l.Pivot.x * k, l.Pivot.y * k + y, l.Pivot.z * k);
            l.Muzzle *= k;
            l.Base = b.Done(name);
            if (h.Triangles > 0)
                l.Head = h.Done(name + "h");
            l.Top = Mathf.Max(l.Base.bounds.max.y, l.Head != null ? l.Pivot.y + l.Head.bounds.max.y : 0f) - 0.2f;
            return l;
        }

        // ================================================================== THE SUPER: copper pipe, red valves, whatever was in the basement

        static void Super(RigLook l, RatMesh b, RatMesh h, int slot, int lv)
        {
            switch (slot)
            {
                case 0:   // STEAM PIPE: a riser with a valve wheel and an elbow that points
                    l.Shot = RatShot.Steam; l.Kick = 0.05f;
                    if (lv == 4)   // PRESSURE WASHER: a yellow machine and its lance
                    {
                        b.Box(V(0, 0.3f, -0.06f), V(0.72f, 0.5f, 0.6f), Yellow, 0.08f);
                        b.Box(V(0, 0.32f, 0.25f), V(0.5f, 0.3f, 0.06f), Iron, 0.02f);
                        foreach (int s in new[] { -1, 1 }) { b.Cyl(V(s * 0.36f, 0.17f, -0.2f), V(s * 0.46f, 0.17f, -0.2f), 0.18f, 0.18f, Black, 12, Steel); }
                        b.Tube(new[] { V(0.2f, 0.5f, -0.2f), V(0.42f, 0.75f, -0.25f), V(0.1f, 0.85f, -0.1f) }, 0.04f, 0.04f, Black);
                        l.Pivot = V(0, 0.8f, 0); l.Muzzle = V(0, 0, 0.95f);
                        h.Cyl(V(0, 0, -0.35f), V(0, 0, 0.6f), 0.07f, 0.055f, Chrome, 10); h.Cyl(V(0, 0, 0.6f), V(0, 0, 0.95f), 0.09f, 0.13f, Red, 10, Black);
                        h.Box(V(0, -0.06f, -0.3f), V(0.14f, 0.26f, 0.3f), Iron, 0.03f);
                        return;
                    }
                    if (lv == 5)   // FREON LEAK: a fat white tank, frost growing out of it
                    {
                        l.Shot = RatShot.Ice;
                        b.Gloss = 0.6f;
                        b.Lathe(V(0, 0, -0.08f), new[] { (0.36f, 0f, White), (0.4f, 0.08f, White), (0.4f, 0.4f, Blue), (0.4f, 0.55f, White), (0.36f, 0.78f, White), (0.16f, 0.9f, Steel), (0f, 0.92f, Steel) }, 14);
                        for (int i = 0; i < 6; i++) { float a = i * 1.05f; b.Spike(V(Mathf.Cos(a) * 0.36f, 0.02f, Mathf.Sin(a) * 0.36f - 0.05f), V(Mathf.Cos(a) * 0.22f, 0.34f + i % 2 * 0.16f, Mathf.Sin(a) * 0.22f), 0.1f, Frost); }
                        l.Pivot = V(0, 1.0f, -0.08f); l.Muzzle = V(0, 0, 0.7f);
                        h.Ball(V(0, 0, 0), 0.13f, Copper); h.Cyl(V(0, 0, 0), V(0, 0, 0.5f), 0.08f, 0.08f, Copper, 10); h.Cyl(V(0, 0, 0.5f), V(0, 0, 0.7f), 0.1f, 0.2f, White, 10, Frost);
                        return;
                    }
                    float top = 0.45f + 0.09f * lv;
                    b.Gloss = 0.5f;
                    b.Up(0, 0, -0.05f, top, 0.15f, 0.15f, Copper, 12); b.Up(0, 0, -0.05f, 0.09f, 0.26f, 0.24f, Rust, 10); b.Up(0, top - 0.1f, -0.05f, top, 0.21f, 0.21f, Rust, 10);
                    b.Cyl(V(0, 0.3f, -0.05f), V(0.34f, 0.3f, -0.05f), 0.06f, 0.06f, Copper, 8);
                    b.Ring(V(0.36f, 0.3f, -0.05f), Vector3.right, 0.17f, 0.04f, Red, 14); b.Box(V(0.36f, 0.3f, -0.05f), V(0.04f, 0.3f, 0.05f), Red, 0f); b.Box(V(0.36f, 0.3f, -0.05f), V(0.04f, 0.05f, 0.3f), Red, 0f);
                    if (lv >= 2) { b.Cyl(V(0, 0.32f, -0.05f), V(-0.3f, 0.32f, -0.05f), 0.05f, 0.05f, Copper, 8); b.Cyl(V(-0.3f, 0.26f, -0.05f), V(-0.3f, 0.42f, -0.02f), 0.13f, 0.13f, Steel, 12, White); }
                    if (lv >= 3) { b.Up(-0.3f, 0, -0.34f, 0.5f, 0.09f, 0.09f, Copper, 8); b.Up(0.3f, 0, -0.34f, 0.5f, 0.09f, 0.09f, Copper, 8); b.Cyl(V(-0.3f, 0.5f, -0.34f), V(0.3f, 0.5f, -0.34f), 0.09f, 0.09f, Copper, 8); }
                    l.Pivot = V(0, top + 0.1f, -0.05f); l.Muzzle = V(0, 0.03f, 0.62f);
                    h.Gloss = 0.5f;
                    h.Ball(V(0, 0, 0), 0.19f, Copper, 10); h.Cyl(V(0, 0, 0), V(0, 0, 0.42f), 0.14f, 0.14f, Copper, 12); h.Cyl(V(0, 0, 0.38f), V(0, 0, 0.5f), 0.22f, 0.22f, Rust, 10); h.Cyl(V(0, 0, 0.5f), V(0, 0, 0.6f), 0.16f, 0.2f, Red, 10, C(0.9f, 0.95f, 1f, 0.7f));
                    return;

                case 1:   // SPUD GUN: a long white drainpipe on a tripod
                    l.Shot = RatShot.Spud; l.Kick = 0.16f;
                    foreach (var p in new[] { V(-0.38f, 0, 0.3f), V(0.38f, 0, 0.3f), V(0, 0, -0.42f) }) b.Cyl(p, V(0, 0.55f, 0), 0.05f, 0.05f, Iron, 6);
                    b.Up(0, 0.5f, 0, 0.62f, 0.12f, 0.12f, Red, 10);
                    b.Box(V(-0.3f, 0.1f, -0.22f), V(0.3f, 0.2f, 0.26f), Wood, 0.02f, Q(0, 20f, 0)); for (int i = 0; i < 4; i++) b.Ball(V(-0.36f + i % 2 * 0.12f, 0.23f, -0.27f + i / 2 * 0.11f), V(0.07f, 0.055f, 0.08f), Pale, 6);
                    l.Pivot = V(0, 0.72f, 0);
                    if (lv == 4)   // SPUD GATLING: six pipes in a drum
                    {
                        l.Kick = 0.06f; l.Muzzle = V(0, 0.12f, 1.05f);
                        h.M *= Matrix4x4.Rotate(Q(-8f, 0, 0));
                        h.Cyl(V(0, 0.05f, -0.45f), V(0, 0.05f, -0.05f), 0.28f, 0.28f, Red, 14, Iron);
                        h.Box(V(0, 0.38f, -0.25f), V(0.34f, 0.34f, 0.34f), Wood, 0.03f); h.Ball(V(0, 0.55f, -0.25f), V(0.16f, 0.08f, 0.16f), Pale);
                        for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; h.Cyl(V(Mathf.Cos(a) * 0.17f, 0.05f + Mathf.Sin(a) * 0.17f, -0.05f), V(Mathf.Cos(a) * 0.17f, 0.05f + Mathf.Sin(a) * 0.17f, 1.0f), 0.075f, 0.075f, White, 8, Black); }
                        h.Cyl(V(0, 0.05f, 0.55f), V(0, 0.05f, 0.63f), 0.28f, 0.28f, Iron, 12);
                        return;
                    }
                    if (lv == 5)   // SEWAGE CANNON: a toilet with a grudge
                    {
                        l.Shot = RatShot.Goo; l.Muzzle = V(0, 0.5f, 0.45f); l.Kick = 0.12f;
                        h.Gloss = 0.8f;
                        h.Box(V(0, 0.42f, -0.36f), V(0.62f, 0.6f, 0.24f), White, 0.06f); h.Box(V(0, 0.75f, -0.36f), V(0.68f, 0.09f, 0.3f), White, 0.03f);
                        h.M *= Matrix4x4.TRS(V(0, 0.05f, 0.08f), Q(38f, 0, 0), Vector3.one);
                        h.Lathe(V(0, 0, 0), new[] { (0.16f, -0.1f, White), (0.18f, 0.08f, White), (0.36f, 0.4f, White), (0.36f, 0.46f, White), (0.26f, 0.46f, White), (0.2f, 0.36f, Brown), (0f, 0.36f, C(0.35f, 0.24f, 0.07f, 0.2f)) }, 14);
                        h.Ring(V(0, 0.48f, 0), Vector3.up, 0.31f, 0.055f, C(0.9f, 0.5f, 0.2f), 16);
                        return;
                    }
                    float len = 0.75f + 0.12f * lv;
                    l.Muzzle = V(0, 0.16f, len + 0.05f);
                    h.M *= Matrix4x4.Rotate(Q(-12f, 0, 0));
                    h.Cyl(V(0, 0, -0.5f), V(0, 0, -0.02f), 0.2f, 0.2f, White, 12, Red); h.Cyl(V(0, 0, -0.04f), V(0, 0, 0.08f), 0.23f, 0.15f, Red, 12);
                    foreach (int s in lv == 3 ? new[] { -1, 1 } : new[] { 0 }) { h.Cyl(V(s * 0.12f, 0, 0.05f), V(s * 0.12f, 0, len), 0.11f, 0.11f, White, 10, Black); h.Cyl(V(s * 0.12f, 0, len - 0.12f), V(s * 0.12f, 0, len), 0.14f, 0.14f, Red, 10, Black); }
                    if (lv >= 2) h.Cyl(V(0, 0.2f, -0.4f), V(0, 0.2f, 0.1f), 0.06f, 0.06f, Copper, 8);
                    return;

                case 2:   // BURN BARREL
                    l.Shot = RatShot.Fire; l.Muzzle = V(0, 0.95f, 0);
                    if (lv == 4)   // TIRE FIRE
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            float a = i * 1.57f + 0.4f;
                            b.Ring(V(Mathf.Cos(a) * 0.26f, 0.11f, Mathf.Sin(a) * 0.26f), Vector3.up, 0.18f, 0.1f, Black, 14);
                        }
                        b.Ring(V(0, 0.3f, 0), Vector3.up, 0.24f, 0.12f, C(0.09f, 0.09f, 0.1f), 16); b.Ring(V(0.05f, 0.48f, 0.03f), V(0.15f, 1f, 0), 0.22f, 0.11f, Black, 16);
                        Fire(b, V(0, 0.4f, 0), 0.34f, 1.0f); Fire(b, V(0.34f, 0.15f, 0.2f), 0.14f, 0.4f); Fire(b, V(-0.36f, 0.15f, -0.1f), 0.14f, 0.45f);
                        Smoke(b, V(0.1f, 1.35f, -0.1f), 0.2f, C(0.1f, 0.1f, 0.11f));
                        return;
                    }
                    if (lv == 5)   // LIVE WIRE: a leaning pole, its cable down and spitting
                    {
                        l.Shot = RatShot.Arc; l.Muzzle = V(0, 1.5f, 0.35f);
                        b.M *= Matrix4x4.Rotate(Q(6f, 0, 5f));
                        b.Up(0, 0, -0.15f, 1.75f, 0.11f, 0.09f, Brown, 8); b.Box(V(0, 1.45f, -0.15f), V(1.05f, 0.1f, 0.1f), Wood, 0.02f);
                        foreach (int s in new[] { -1, 1 }) { b.Up(s * 0.42f, 1.5f, -0.15f, 1.68f, 0.07f, 0.045f, C(0.3f, 0.6f, 0.55f), 8); }
                        b.Up(0, 0.75f, 0.03f, 1.15f, 0.16f, 0.16f, Steel, 10);
                        b.Tube(new[] { V(-0.42f, 1.6f, -0.12f), V(-0.4f, 1.1f, 0.2f), V(-0.2f, 0.5f, 0.42f), V(0.12f, 0.35f, 0.45f) }, 0.035f, 0.035f, Black);
                        Bolt(b, V(0.42f, 1.62f, -0.1f), V(0.05f, 0.95f, 0.15f), 0.03f, Spark); b.Still();
                        b.Ball(V(0.14f, 0.35f, 0.46f), 0.09f, Spark); b.Ball(V(0.42f, 1.72f, -0.15f), 0.07f, Spark);
                        return;
                    }
                    void Barrel(float x, float z, float r, float t, float f)
                    {
                        b.Lathe(V(x, 0, z), new[] { (r * 0.96f, 0f, Rust), (r, 0.05f, Red), (r, t * 0.32f, C(0.55f, 0.13f, 0.08f)), (r * 1.06f, t * 0.36f, Red), (r, t * 0.4f, Rust), (r, t * 0.68f, C(0.6f, 0.14f, 0.08f)), (r * 1.06f, t * 0.72f, Red), (r, t * 0.76f, C(0.3f, 0.12f, 0.06f)), (r, t, C(0.2f, 0.09f, 0.05f)), (r * 0.86f, t, C(0.2f, 0.1f, 0.05f)), (r * 0.8f, t * 0.86f, Hot), (0f, t * 0.86f, Hot) }, 14);
                        for (int i = 0; i < 6; i++) { float a = i * 1.047f; b.Box(V(x + Mathf.Cos(a) * r, t * 0.2f, z + Mathf.Sin(a) * r), V(0.09f, 0.09f, 0.09f), Hot, 0f, Q(0, -a * Mathf.Rad2Deg, 0)); }
                        Fire(b, V(x, t * 0.85f, z), r * 0.85f, f);
                    }
                    if (lv == 1) Barrel(0, 0, 0.3f, 0.58f, 0.42f);
                    else if (lv == 2) Barrel(0, 0, 0.34f, 0.68f, 0.62f);
                    else { Barrel(-0.18f, -0.05f, 0.29f, 0.66f, 0.72f); Barrel(0.27f, 0.17f, 0.2f, 0.42f, 0.4f); b.Box(V(0.28f, 0.1f, -0.28f), V(0.34f, 0.14f, 0.1f), Wood, 0.02f, Q(0, 40f, 0)); }
                    return;

                case 3:   // OPEN HYDRANT
                    l.Shot = RatShot.Water; l.Muzzle = V(0, 0.4f, 0);
                    if (lv == 4)   // BURST MAIN: the street broken open, a column of water
                    {
                        Pool(b, 0.5f, 0.07f, Puddle);
                        for (int i = 0; i < 7; i++) { float a = i * 0.9f; b.Box(V(Mathf.Cos(a) * 0.42f, 0.09f, Mathf.Sin(a) * 0.42f), V(0.26f, 0.09f, 0.2f), i % 2 == 0 ? Iron : Slab, 0.02f, Q(-22f * Mathf.Sin(a), -a * 57.3f, 24f)); }
                        b.Cyl(V(-0.5f, 0.1f, 0.1f), V(-0.1f, 0.16f, 0), 0.13f, 0.13f, Rust, 10);
                        var w = C(0.7f, 0.9f, 1f, 0.35f);
                        b.Bob(0.05f, 0, 1f); b.Lathe(V(0, 0, 0), new[] { (0.13f, 0.05f, C(0.4f, 0.75f, 0.95f, 0.2f)), (0.11f, 0.7f, C(0.5f, 0.8f, 1f, 0.2f)), (0.2f, 1.05f, w), (0.36f, 1.2f, w), (0.3f, 1.3f, w), (0f, 1.36f, w) }, 12);
                        for (int i = 0; i < 6; i++) { float a = i * 1.05f; b.Bob(0.08f, i, 1f); b.Ball(V(Mathf.Cos(a) * 0.42f, 1.0f - i % 2 * 0.25f, Mathf.Sin(a) * 0.42f), 0.075f, w, 6); }
                        b.Still();
                        return;
                    }
                    if (lv == 5)   // BOILER LEAK: a riveted boiler, red-hot at the foot
                    {
                        l.Shot = RatShot.Steam;
                        Pool(b, 0.5f, 0.05f, C(0.5f, 0.25f, 0.12f, 0.25f));
                        b.Lathe(V(0, 0, 0), new[] { (0.34f, 0f, Hot), (0.36f, 0.16f, Hot), (0.4f, 0.18f, Iron), (0.4f, 0.24f, Copper), (0.38f, 0.6f, Iron), (0.41f, 0.63f, Copper), (0.38f, 0.68f, Copper), (0.36f, 0.95f, Copper), (0.2f, 1.1f, Iron), (0.09f, 1.12f, Iron), (0.09f, 1.3f, Rust), (0f, 1.3f, Black) }, 14);
                        b.Cyl(V(0, 0.45f, 0.3f), V(0, 0.45f, 0.45f), 0.16f, 0.16f, Steel, 12, C(1f, 0.8f, 0.5f, 0.6f));
                        foreach (int s in new[] { -1, 1 }) b.Cyl(V(s * 0.36f, 0.78f, 0), V(s * 0.62f, 0.9f, 0.1f * s), 0.04f, 0.17f, C(0.85f, 0.9f, 0.95f, 0.45f), 8);
                        Smoke(b, V(0, 1.42f, 0), 0.13f, C(0.8f, 0.85f, 0.9f, 0.25f));
                        return;
                    }
                    Pool(b, 0.38f + 0.05f * lv, 0.04f, Puddle);
                    b.Gloss = 0.55f;
                    b.Lathe(V(0, 0, 0), new[] { (0.26f, 0f, Red), (0.26f, 0.07f, Red), (0.17f, 0.09f, Red), (0.17f, 0.46f, Red), (0.23f, 0.48f, C(0.95f, 0.9f, 0.85f)), (0.23f, 0.53f, Red), (0.17f, 0.64f, Red), (0.07f, 0.7f, Red), (0.07f, 0.78f, Chrome), (0f, 0.78f, Chrome) }, 12);
                    for (int i = 0; i < (lv == 1 ? 2 : lv == 2 ? 3 : 4); i++)
                    {
                        var was = b.M;
                        b.M = was * Matrix4x4.Rotate(Q(0, 90f + i * (lv == 2 ? 120f : lv == 3 ? 90f : 180f), 0));
                        b.Cyl(V(0, 0.36f, 0.12f), V(0, 0.36f, 0.27f), 0.1f, 0.12f, Red, 10, Chrome);
                        var w = C(0.6f, 0.86f, 1f, 0.3f);
                        b.Sway(V(0, 0.36f, 0.2f), 0.12f, i, 1f);
                        b.Tube(new[] { V(0, 0.36f, 0.26f), V(0, 0.36f, 0.42f), V(0, 0.22f, 0.54f), V(0, 0.05f, 0.6f) }, 0.05f, 0.12f, w);
                        b.Still();
                        b.M = was;
                    }
                    return;

                default:   // OLD MATTRESS: springs, stains, and a tilt
                    l.Shot = RatShot.Shove; l.Kick = 0f; l.Slam = -38f; l.Muzzle = V(0, 0.4f, 0.2f);
                    var tick = C(0.86f, 0.83f, 0.74f); var stripe = C(0.35f, 0.5f, 0.68f);
                    void Mattress(RatMesh m, float w, float len2, float t, float yy)
                    {
                        m.Box(V(0, yy, 0), V(w, t, len2), tick, 0.06f);
                        for (int i = 0; i < 4; i++) m.Box(V((i - 1.5f) * w * 0.24f, yy + t * 0.5f, 0), V(w * 0.07f, 0.014f, len2 * 0.92f), stripe, 0f);
                        m.Lathe(V(w * 0.16f, yy + t * 0.5f, len2 * 0.12f), new[] { (w * 0.17f, 0.012f, C(0.58f, 0.42f, 0.18f)), (0f, 0.018f, C(0.5f, 0.35f, 0.14f)) }, 9);
                    }
                    void Spring(float x, float z, float t) { for (int i = 0; i < 4; i++) b.Ring(V(x, 0.03f + i * t / 4f, z), V(0.12f, 1f, 0), 0.085f, 0.02f, Chrome, 9, 4); }
                    if (lv == 5)   // MURPHY BED: a cabinet that throws its bed
                    {
                        b.Box(V(0, 0.62f, -0.4f), V(1.0f, 1.24f, 0.2f), Wood, 0.03f); b.Box(V(0, 1.27f, -0.36f), V(1.08f, 0.1f, 0.32f), Brown, 0.02f);
                        foreach (int s in new[] { -1, 1 }) b.Box(V(s * 0.48f, 0.55f, -0.24f), V(0.08f, 1.1f, 0.3f), Brown, 0.02f);
                        l.Pivot = V(0, 0.16f, -0.24f); l.Slam = -62f;
                        Mattress(h, 0.82f, 0.86f, 0.18f, 0.06f);
                        h.M *= Matrix4x4.Translate(V(0, 0, 0)); h.Box(V(0, 0.2f, -0.28f), V(0.5f, 0.12f, 0.2f), White, 0.05f);
                        Spring(-0.3f, 0.2f, 0.16f); Spring(0.3f, 0.2f, 0.16f);
                        return;
                    }
                    if (lv == 4)   // KING SIZE
                    {
                        foreach (int s in new[] { -1, 1 }) { Spring(s * 0.36f, 0.34f, 0.3f); Spring(s * 0.36f, -0.34f, 0.3f); Spring(s * 0.36f, 0, 0.3f); }
                        l.Pivot = V(0, 0.36f, -0.42f); l.Slam = -30f;
                        h.M *= Matrix4x4.Translate(V(0, 0, 0.42f)); Mattress(h, 1.0f, 1.0f, 0.24f, 0.04f);
                        foreach (int s in new[] { -1, 1 }) h.Box(V(s * 0.24f, 0.22f, -0.34f), V(0.4f, 0.14f, 0.24f), White, 0.06f);
                        h.Box(V(0, 0.32f, -0.52f), V(1.06f, 0.6f, 0.07f), C(0.5f, 0.08f, 0.12f), 0.03f);
                        return;
                    }
                    float up = 0.14f + 0.05f * lv;
                    foreach (int s in new[] { -1, 1 }) { Spring(s * 0.26f, 0.24f, up); Spring(s * 0.26f, -0.2f, up * 1.9f); }
                    l.Pivot = V(0, up * 0.9f, 0.4f); l.Slam = 34f;
                    h.M *= Matrix4x4.TRS(V(0, 0.02f, 0), Q(16f, 0, 0), Vector3.one) * Matrix4x4.Translate(V(0, 0.05f, -0.42f));
                    Mattress(h, 0.72f, 0.88f, 0.13f + 0.02f * lv, 0f);
                    if (lv >= 2) h.Box(V(0, 0.14f, -0.32f), V(0.42f, 0.11f, 0.18f), White, 0.05f);
                    if (lv >= 3) Mattress(h, 0.66f, 0.8f, 0.14f, -0.17f);
                    return;
            }
        }

        // ================================================================== THE EXTERMINATOR: acid green, warning yellow

        static void Exterminator(RigLook l, RatMesh b, RatMesh h, int slot, int lv)
        {
            switch (slot)
            {
                case 0:   // SNAP TRAP: a rat trap the size of a door, cocked
                    l.Shot = RatShot.Snap; l.Kick = 0f; l.Slam = 88f; l.Muzzle = V(0, 0.35f, 0.3f);
                    if (lv == 5)   // BEAR TRAP: two steel jaws
                    {
                        b.Gloss = 0.7f; h.Gloss = 0.7f;
                        b.Up(0, 0, 0, 0.09f, 0.46f, 0.44f, Iron, 16); b.Up(0, 0.09f, 0, 0.14f, 0.18f, 0.16f, Red, 12);
                        for (int i = 0; i < 9; i++) { float a = Mathf.PI * (i + 0.5f) / 9f; b.Spike(V(-Mathf.Cos(a) * 0.46f, 0.1f + Mathf.Sin(a) * 0.4f, -0.16f - Mathf.Sin(a) * 0.2f), V(0, 0.08f, 0.24f), 0.06f, Chrome); }
                        for (int i = 0; i < 9; i++) { float a = Mathf.PI * i / 9f, a2 = Mathf.PI * (i + 1) / 9f; b.Cyl(V(-Mathf.Cos(a) * 0.46f, 0.1f + Mathf.Sin(a) * 0.4f, -0.16f - Mathf.Sin(a) * 0.2f), V(-Mathf.Cos(a2) * 0.46f, 0.1f + Mathf.Sin(a2) * 0.4f, -0.16f - Mathf.Sin(a2) * 0.2f), 0.06f, 0.06f, Steel, 6); }
                        l.Pivot = V(0, 0.1f, 0.05f); l.Slam = -70f;
                        for (int i = 0; i < 9; i++) { float a = Mathf.PI * i / 9f, a2 = Mathf.PI * (i + 1) / 9f, am = (a + a2) * 0.5f; h.Cyl(V(-Mathf.Cos(a) * 0.46f, Mathf.Sin(a) * 0.4f, 0.05f + Mathf.Sin(a) * 0.3f), V(-Mathf.Cos(a2) * 0.46f, Mathf.Sin(a2) * 0.4f, 0.05f + Mathf.Sin(a2) * 0.3f), 0.06f, 0.06f, Steel, 6); h.Spike(V(-Mathf.Cos(am) * 0.46f, Mathf.Sin(am) * 0.4f, 0.05f + Mathf.Sin(am) * 0.3f), V(0, 0.08f, -0.24f), 0.06f, Chrome); }
                        return;
                    }
                    if (lv == 4)   // RUSTY JAWS: a saw-toothed press
                    {
                        b.Box(V(0, 0.09f, 0), V(0.86f, 0.18f, 0.9f), Wood, 0.03f);
                        l.Pivot = V(0, 0.2f, -0.36f); l.Slam = 58f;
                        for (int i = 0; i < 5; i++) { b.Spike(V((i - 2) * 0.17f, 0.17f, 0.36f), V(0, 0.3f, 0), 0.08f, Rust); b.Spike(V(-0.36f, 0.17f, (i - 2) * 0.15f), V(0, 0.26f, 0), 0.07f, Rust); b.Spike(V(0.36f, 0.17f, (i - 2) * 0.15f), V(0, 0.26f, 0), 0.07f, Rust); }
                        h.M *= Matrix4x4.Rotate(Q(-64f, 0, 0));
                        h.Box(V(0, 0, 0.36f), V(0.8f, 0.09f, 0.74f), Rust, 0.02f); for (int i = 0; i < 5; i++) h.Spike(V((i - 2) * 0.17f, 0, 0.7f), V(0, -0.32f, 0), 0.08f, Steel);
                        h.Box(V(0, 0.08f, 0.36f), V(0.16f, 0.09f, 0.8f), Iron, 0.02f);
                        return;
                    }
                    b.Box(V(0, 0.06f, 0), V(0.62f + 0.06f * lv, 0.12f, 0.96f), Pale, 0.02f); b.Box(V(0, 0.122f, 0.3f), V(0.3f, 0.02f, 0.24f), Yellow, 0f); b.Box(V(0, 0.17f, 0.3f), V(0.17f, 0.1f, 0.15f), C(1f, 0.8f, 0.15f), 0.02f);
                    b.Cyl(V(-0.3f, 0.17f, -0.02f), V(0.3f, 0.17f, -0.02f), 0.075f, 0.075f, Steel, 8);
                    for (int i = 0; i < 5; i++) b.Ring(V((i - 2) * 0.1f, 0.17f, -0.02f), Vector3.right, 0.085f, 0.018f, Iron, 8, 4);
                    l.Pivot = V(0, 0.17f, -0.02f);
                    h.Gloss = 0.7f;
                    h.M *= Matrix4x4.Rotate(Q(-84f, 0, 0));
                    float w = 0.24f + 0.03f * lv;
                    h.Cyl(V(-w, 0, 0), V(-w, 0, 0.5f), 0.04f, 0.04f, Chrome, 6); h.Cyl(V(w, 0, 0), V(w, 0, 0.5f), 0.04f, 0.04f, Chrome, 6); h.Cyl(V(-w - 0.03f, 0, 0.5f), V(w + 0.03f, 0, 0.5f), 0.05f, 0.05f, Red, 6);
                    if (lv >= 2) for (int i = 0; i < 4; i++) h.Spike(V((i - 1.5f) * 0.14f, 0, 0.5f), V(0, -0.16f, 0), 0.045f, Chrome);
                    if (lv >= 3) { h.Cyl(V(-w, 0, 0.27f), V(w, 0, 0.27f), 0.05f, 0.05f, Red, 6); foreach (int s in new[] { -1, 1 }) b.Box(V(s * 0.42f, 0.1f, 0), V(0.05f, 0.2f, 0.96f), Iron, 0.01f); }
                    return;

                case 1:   // FUMIGATOR: a sprayer tank and its horn
                    l.Shot = RatShot.Gas; l.Kick = 0.05f;
                    b.Gloss = 0.5f;
                    if (lv == 5)   // FOAM GUN: a white keg, foam everywhere
                    {
                        l.Shot = RatShot.Goo;
                        b.Up(0, 0, -0.08f, 0.7f, 0.33f, 0.33f, Acid, 14, White); b.Up(0, 0.2f, -0.08f, 0.42f, 0.34f, 0.34f, White, 14);
                        var foam = C(1f, 0.93f, 0.7f, 0.15f);
                        foreach (var p in new[] { V(0.35f, 0.1f, 0.25f), V(0.18f, 0.14f, 0.36f), V(-0.32f, 0.1f, 0.3f), V(0.42f, 0.09f, 0), V(-0.42f, 0.12f, 0.02f) }) b.Ball(p, 0.17f, foam, 7);
                        l.Pivot = V(0, 0.86f, -0.05f); l.Muzzle = V(0, 0, 0.68f);
                        h.Cyl(V(0, 0, -0.2f), V(0, 0, 0.35f), 0.1f, 0.1f, Iron, 10); h.Cyl(V(0, 0, 0.35f), V(0, 0, 0.62f), 0.11f, 0.25f, Yellow, 12, foam); h.Ball(V(0, 0, 0.64f), 0.17f, foam);
                        return;
                    }
                    float th = lv == 4 ? 0.8f : 0.5f + 0.08f * lv;
                    foreach (int s in lv >= 3 ? new[] { -1, 1 } : new[] { 0 })
                    {
                        b.Lathe(V(s * 0.22f, 0, -0.12f), new[] { (0.19f, 0f, Yellow), (0.22f, 0.05f, Yellow), (0.22f, th * 0.45f, Black), (0.22f, th * 0.6f, Yellow), (0.2f, th - 0.08f, Yellow), (0.08f, th, Iron), (0f, th + 0.04f, Iron) }, 12);
                        b.Tube(new[] { V(s * 0.22f, th, -0.12f), V(s * 0.3f + 0.1f, th + 0.16f, -0.05f), V(0, th + 0.12f, 0.02f) }, 0.035f, 0.035f, Black);
                    }
                    b.Up(0, 0, 0.14f, th + 0.1f, 0.05f, 0.05f, Iron, 6);
                    l.Pivot = V(0, th + 0.2f, 0.1f); l.Muzzle = V(0, 0, 0.6f);
                    foreach (int s in lv == 4 ? new[] { -1, 1 } : new[] { 0 })   // TWIN FOGGER: two horns
                    {
                        h.Cyl(V(s * 0.24f, 0, -0.25f), V(s * 0.24f, 0, 0.16f), 0.09f, 0.09f, Iron, 10); h.Cyl(V(s * 0.24f, 0, 0.16f), V(s * 0.24f, 0, 0.56f), 0.08f, lv == 4 ? 0.23f : 0.16f + 0.03f * lv, Acid, 12, Toxic);
                    }
                    h.Box(V(0, 0, -0.1f), V(lv == 4 ? 0.7f : 0.24f, 0.16f, 0.2f), Yellow, 0.03f);
                    return;

                case 2:   // BUG BOMB: fogger cans in a crate, a green cloud over them
                    l.Shot = RatShot.Gas; l.Muzzle = V(0, 0.7f, 0);
                    if (lv == 4)   // GAS RING
                    {
                        for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; b.Lathe(V(Mathf.Cos(a) * 0.38f, 0, Mathf.Sin(a) * 0.38f), new[] { (0.12f, 0f, Acid), (0.12f, 0.36f, Acid), (0.05f, 0.44f, Iron), (0.05f, 0.5f, Yellow), (0f, 0.5f, Yellow) }, 9); }
                        b.Ring(V(0, 0.46f, 0), Vector3.up, 0.38f, 0.035f, Yellow, 18); Pool(b, 0.27f, 0.1f, Toxic, 0.3f);
                        b.Bob(0.05f, 0, 1f); b.Ball(V(0, 0.55f, 0), V(0.3f, 0.3f, 0.3f), C(0.4f, 0.7f, 0.2f, 0.35f), 10); b.Ball(V(0.12f, 0.84f, 0.06f), 0.17f, C(0.45f, 0.75f, 0.25f, 0.3f)); b.Still();
                        return;
                    }
                    if (lv == 5)   // TOXIC DRUM: tipped, leaking
                    {
                        Pool(b, 0.55f, 0.05f, Toxic, 0.9f);
                        b.M *= Matrix4x4.TRS(V(0, 0.05f, -0.08f), Q(-14f, 0, 12f), Vector3.one);
                        b.Lathe(V(0, 0, 0), new[] { (0.34f, 0f, Yellow), (0.36f, 0.05f, Yellow), (0.34f, 0.28f, Black), (0.37f, 0.31f, Yellow), (0.34f, 0.35f, Yellow), (0.34f, 0.6f, Black), (0.37f, 0.63f, Yellow), (0.34f, 0.67f, Yellow), (0.35f, 0.92f, Yellow), (0.3f, 0.92f, Yellow), (0.28f, 0.84f, Toxic), (0f, 0.84f, Toxic) }, 14);
                        b.Box(V(0, 0.47f, 0.35f), V(0.3f, 0.24f, 0.03f), Black, 0f); b.Ball(V(0, 0.47f, 0.35f), V(0.08f, 0.09f, 0.04f), Yellow, 7);
                        b.Bob(0.04f, 0, 1f); b.Ball(V(0.06f, 0.95f, 0.05f), 0.13f, Toxic); b.Ball(V(-0.1f, 1.08f, 0), 0.09f, Toxic); b.Still();
                        return;
                    }
                    b.Box(V(0, 0.13f, 0), V(0.78f, 0.26f, 0.6f), Wood, 0.03f, null, Black);
                    for (int i = 0; i < 1 + lv * 2 - (lv == 1 ? 0 : 1); i++)
                    {
                        float x = (i % 3 - (lv == 1 ? 1f : 1f)) * 0.22f, z = lv == 1 ? 0 : (i / 3 - 0.5f) * 0.26f;
                        b.Lathe(V(x, 0.1f, z), new[] { (0.1f, 0f, Acid), (0.1f, 0.3f + 0.04f * lv, White), (0.1f, 0.38f + 0.04f * lv, Acid), (0.04f, 0.43f + 0.04f * lv, Red), (0.04f, 0.5f + 0.04f * lv, Red), (0f, 0.5f + 0.04f * lv, Red) }, 9);
                    }
                    var fog = C(0.4f, 0.68f, 0.24f, 0.3f);
                    b.Bob(0.04f, 0, 1f); b.Ball(V(0, 0.75f + 0.04f * lv, 0), V(0.2f + 0.05f * lv, 0.13f + 0.02f * lv, 0.16f + 0.04f * lv), fog, 9); b.Bob(0.04f, 1f, 1f); b.Ball(V(0.2f, 0.88f + 0.05f * lv, 0.05f), 0.1f + 0.03f * lv, fog); b.Still();
                    return;

                case 3:   // GLUE BOARD: a shining yellow sheet, something stuck on it
                    l.Shot = RatShot.None; l.Muzzle = V(0, 0.2f, 0);
                    var glue = C(0.95f, 0.72f, 0.1f, 0.18f);
                    if (lv == 4)   // FLYPAPER: a rack of hanging curls
                    {
                        foreach (int s in new[] { -1, 1 }) b.Up(s * 0.44f, 0, 0, 1.35f, 0.05f, 0.05f, Iron, 6);
                        b.Box(V(0, 1.35f, 0), V(1.0f, 0.08f, 0.08f), Iron, 0.01f);
                        b.Gloss = 0.9f;
                        for (int i = 0; i < 3; i++)
                        {
                            float x = (i - 1) * 0.3f;
                            b.Sway(V(x, 1.3f, 0), 0.5f, i * 1.4f, 0.6f);
                            for (int j = 0; j < 7; j++) b.Box(V(x, 1.22f - j * 0.15f, 0), V(0.2f, 0.15f, 0.025f), glue, 0f, Q(0, j * 34f, 12f));
                            b.Up(x, 0.1f, 0, 0.24f, 0.05f, 0.06f, Acid, 8);
                        }
                        b.Still(); b.Gloss = 0.25f; Pool(b, 0.44f, 0.05f, glue);
                        return;
                    }
                    if (lv == 5)   // LYE PIT
                    {
                        b.Box(V(0, 0.07f, 0), V(0.98f, 0.14f, 0.98f), Slab, 0.03f);
                        b.Lathe(V(0, 0, 0), new[] { (0.45f, 0.14f, Yellow), (0.45f, 0.24f, Yellow), (0.38f, 0.24f, Black), (0.37f, 0.17f, Toxic), (0f, 0.17f, Toxic) }, 14);
                        for (int i = 0; i < 4; i++) { b.Bob(0.07f, i * 1.3f, 1f); b.Ball(V(Mathf.Cos(i * 1.9f) * 0.2f, 0.18f, Mathf.Sin(i * 1.9f) * 0.2f), 0.08f + 0.02f * (i % 2), C(0.5f, 0.8f, 0.3f, 0.5f), 7); }
                        b.Still(); b.Box(V(0.36f, 0.34f, -0.36f), V(0.3f, 0.4f, 0.22f), White, 0.06f, Q(0, 35f, 6f)); b.Ball(V(-0.05f, 0.24f, 0.1f), V(0.09f, 0.08f, 0.1f), Bone, 7);
                        return;
                    }
                    b.Gloss = 0.95f;
                    b.Box(V(0, 0.04f, 0), V(0.86f, 0.08f, 0.86f), Acid, 0.02f); b.Box(V(0, 0.09f, 0), V(0.74f, 0.05f, 0.74f), glue, 0.02f);
                    b.Gloss = 0.3f;
                    if (lv >= 2) foreach (int s in new[] { -1, 1 }) b.Box(V(s * 0.42f, 0.16f, 0), V(0.05f, 0.2f, 0.86f), Acid, 0.01f, Q(0, 0, s * -20f));
                    if (lv >= 3) foreach (int s in new[] { -1, 1 }) b.Box(V(0, 0.18f, s * 0.42f), V(0.8f, 0.24f, 0.05f), Acid, 0.01f, Q(s * 20f, 0, 0));
                    for (int i = 0; i < lv; i++)   // (roaches that didn't make it)
                    {
                        var was = b.M;
                        b.M = was * Matrix4x4.TRS(V(-0.14f + i * 0.2f, 0.12f, 0.12f - i * 0.17f), Q(180f, i * 70f, 0), Vector3.one);
                        b.Ball(V(0, -0.05f, 0), V(0.08f, 0.05f, 0.13f), C(0.4f, 0.16f, 0.06f), 7);
                        for (int j = 0; j < 6; j++) b.Cyl(V((j % 2 * 2 - 1) * 0.04f, -0.06f, (j / 2 - 1) * 0.06f), V((j % 2 * 2 - 1) * 0.12f, -0.18f, (j / 2 - 1) * 0.09f), 0.012f, 0.008f, Black, 3);
                        b.M = was;
                    }
                    return;

                default:   // PARKING METER
                    l.Shot = RatShot.Coin; l.Kick = 0.05f;
                    void Meter(RatMesh m, Vector3 p, float s, Color c)
                    {
                        m.Gloss = 0.6f;
                        m.Box(p + V(0, 0.02f * s, 0), V(0.3f, 0.3f, 0.2f) * s, c, 0.04f);
                        m.Cyl(p + V(0, 0.17f * s, -0.1f * s), p + V(0, 0.17f * s, 0.1f * s), 0.15f * s, 0.15f * s, c, 14, C(0.85f, 0.95f, 1f, 0.45f));
                        m.Box(p + V(0, 0.2f * s, 0.105f * s), V(0.025f, 0.13f, 0.02f) * s, Red, 0f, Q(0, 0, -35f)); m.Box(p + V(0, -0.04f * s, 0.105f * s), V(0.05f, 0.09f, 0.02f) * s, Black, 0f);
                        m.Gloss = 0.25f;
                    }
                    if (lv == 4)   // METER ROW
                    {
                        for (int i = 0; i < 6; i++) { float x = (i % 3 - 1) * 0.36f, z = (i / 3 - 0.5f) * 0.5f, t = 0.5f + (i % 2) * 0.12f; b.Up(x, 0, z, t, 0.04f, 0.04f, Iron, 6); Meter(b, V(x, t + 0.12f, z), 0.95f, i % 2 == 0 ? Gold : Steel); }
                        l.Muzzle = V(0, 0.8f, 0.3f);
                        return;
                    }
                    if (lv == 5)   // ONE-ARMED BANDIT
                    {
                        b.Up(0, 0, 0, 0.2f, 0.34f, 0.3f, Iron, 12); l.Pivot = V(0, 0.2f, 0); l.Muzzle = V(0, 0.24f, 0.4f); l.Kick = 0.08f;
                        h.Gloss = 0.7f;
                        h.Box(V(0, 0.5f, 0), V(0.7f, 1.0f, 0.5f), Gold, 0.09f); h.Box(V(0, 0.62f, 0.25f), V(0.54f, 0.26f, 0.04f), White, 0.01f);
                        for (int i = 0; i < 3; i++) h.Box(V((i - 1) * 0.17f, 0.62f, 0.275f), V(0.11f, 0.16f, 0.02f), i == 1 ? C(0.2f, 0.7f, 0.2f, 0.4f) : C(0.95f, 0.1f, 0.1f, 0.5f), 0f);
                        h.Cyl(V(0, 1.0f, -0.2f), V(0, 1.0f, 0.24f), 0.3f, 0.3f, Red, 14, C(1f, 0.85f, 0.3f, 0.8f)); h.Box(V(0, 0.24f, 0.28f), V(0.44f, 0.14f, 0.14f), Iron, 0.02f);
                        h.Cyl(V(0.36f, 0.5f, 0), V(0.48f, 0.55f, 0), 0.05f, 0.05f, Steel, 6); h.Cyl(V(0.48f, 0.52f, 0), V(0.48f, 0.95f, 0.05f), 0.035f, 0.035f, Chrome, 6); h.Ball(V(0.48f, 1.0f, 0.05f), 0.1f, Red);
                        return;
                    }
                    float ph = 0.55f + 0.12f * lv;
                    b.Up(0, 0, 0, 0.1f, 0.22f, 0.16f, Slab, 10); b.Up(0, 0.08f, 0, ph, 0.055f, 0.055f, Iron, 8);
                    l.Pivot = V(0, ph + 0.14f, 0); l.Muzzle = V(0, 0.05f, 0.2f);
                    if (lv == 1) Meter(h, V(0, 0, 0), 1.25f, Steel);
                    else if (lv == 2) { h.Box(V(0, -0.14f, 0), V(0.5f, 0.06f, 0.1f), Iron, 0.01f); Meter(h, V(-0.22f, 0.04f, 0), 1.25f, Steel); Meter(h, V(0.22f, 0.04f, 0), 1.25f, Gold); }
                    else { h.Box(V(0, -0.14f, 0), V(0.7f, 0.06f, 0.1f), Iron, 0.01f); Meter(h, V(-0.32f, 0.02f, 0), 1.2f, Gold); Meter(h, V(0.32f, 0.02f, 0), 1.2f, Gold); Meter(h, V(0, 0.2f, 0), 1.45f, Gold); }
                    return;
            }
        }
    }
}
