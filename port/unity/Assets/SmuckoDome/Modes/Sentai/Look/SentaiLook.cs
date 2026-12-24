using System;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Sentai.Look
{
    /// <summary>
    /// games/sentai/look.gd:1-227, 481-500 (card P4-SEN-18; client side only): the shared part builders (Godot-space
    /// positions, rotations in degrees, primitive sizes: box size / sphere radius / cylinder radii + height), the
    /// rubber-suit kaiju (2.6 m at scale 1, feet at y 0, facing -Z), its pose, the FINAL FORM, its glow and breath beam, the
    /// hero helmet / belt / aura. Pivots are always built (named like Godot's nodes); the meshes only where something
    /// draws (<see cref="Looks.Draws"/>), so the rigs pose the same headless.
    /// TODO-L2: Godot's tapered cylinders and torus are plain Unity cylinders; the wreckage tween; the omni light is a
    /// Unity point light.
    /// </summary>
    public static class SentaiLook
    {
        public enum Shape { Box, Sphere, Cyl }

        /// <summary>look.gd:59-64 pivot.</summary>
        public static Transform Pivot(Transform parent, Vec3 pos, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos.ToUnity();
            return g.transform;
        }

        /// <summary>Godot rotation (radians, YXZ) on a Unity transform.</summary>
        public static void SetRot(Transform t, double x, double y, double z) =>
            t.localRotation = GdSpace.EulerDegToUnity(new Vec3((float)GdMath.RadToDeg(x), (float)GdMath.RadToDeg(y), (float)GdMath.RadToDeg(z)));

        public static Vec3 Pos(Transform t) => t.localPosition.ToGd();
        public static void SetPos(Transform t, Vec3 p) => t.localPosition = p.ToUnity();
        /// <summary>A point's world position in Godot space.</summary>
        public static Vec3 World(Transform t) => t.position.ToGd();

        /// <summary>look.gd:25-33 part: a mesh of a shape (size: box size, sphere (r, -, -), cylinder (r0, r1, h)), a colour,
        /// a scale, a rotation in degrees and an optional glow.</summary>
        public static Transform Part(Transform parent, Shape shape, Vec3 size, Vec3 pos, Rgba c, Vec3? scl = null, Vec3 rotDeg = default, double glow = 0.0,
            string name = "part")
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos.ToUnity();
            g.transform.localRotation = GdSpace.EulerDegToUnity(rotDeg);
            var s = scl ?? Vec3.One;
            g.transform.localScale = new Vector3(s.X, s.Y, s.Z);
            if (Looks.Draws)
            {
                var prim = shape == Shape.Box ? PrimitiveType.Cube : shape == Shape.Sphere ? PrimitiveType.Sphere : PrimitiveType.Cylinder;
                Vector3 ms = shape == Shape.Box ? new Vector3(size.X, size.Y, size.Z)
                    : shape == Shape.Sphere ? Vector3.one * size.X * 2f
                    : new Vector3(size.X + size.Y, size.Z * 0.5f, size.X + size.Y);   // (mean diameter, Unity's cylinder is 2 tall)
                var m = Looks.Part(g.transform, prim, Vector3.zero, ms, c);
                if (m != null && glow > 0.0 && m.TryGetComponent<Renderer>(out var r))
                {
                    r.material.EnableKeyword("_EMISSION");
                    r.material.SetColor("_EmissionColor", new Color(c.R, c.G, c.B) * (float)glow);
                }
            }
            return g.transform;
        }

        public static Transform Box(Transform p, Vec3 s, Vec3 pos, Rgba c, Vec3? scl = null, Vec3 rot = default, double glow = 0.0, string name = "box") =>
            Part(p, Shape.Box, s, pos, c, scl, rot, glow, name);
        public static Transform Sph(Transform p, double r, Vec3 pos, Rgba c, Vec3? scl = null, Vec3 rot = default, double glow = 0.0, string name = "sph") =>
            Part(p, Shape.Sphere, new Vec3((float)r, 0, 0), pos, c, scl, rot, glow, name);
        public static Transform Cyl(Transform p, double r0, double r1, double h, Vec3 pos, Rgba c, Vec3? scl = null, Vec3 rot = default, double glow = 0.0, string name = "cyl") =>
            Part(p, Shape.Cyl, new Vec3((float)r0, (float)r1, (float)h), pos, c, scl, rot, glow, name);

        public static Rgba Dark(Rgba c, float k) => new Rgba(c.R * (1 - k), c.G * (1 - k), c.B * (1 - k), c.A);
        public static Rgba Light(Rgba c, float k) => new Rgba(c.R + (1 - c.R) * k, c.G + (1 - c.G) * k, c.B + (1 - c.B) * k, c.A);
        public static Rgba Mix(Rgba a, Rgba b, float k) => new Rgba(a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k, a.A + (b.A - a.A) * k);

        static readonly Rgba Claw = new Rgba(0.95f, 0.92f, 0.8f);

        // ================================================================== the kaiju (look.gd:69-124)

        /// <summary>look.gd:69-124 kaiju: big feet, belly plate, back spikes, a tail, a snout, tiny arms, a back zipper.</summary>
        public static Transform Kaiju(Transform parent, Rgba skin, Rgba belly, Rgba spikes)
        {
            var root = Pivot(parent, Vec3.Zero, "Kaiju");
            var body = Pivot(root, Vec3.Zero, "Body");
            foreach (int side in new[] { -1, 1 })
            {
                var leg = Pivot(body, new Vec3(0.36f * side, 0.95f, 0), side < 0 ? "LegL" : "LegR");
                Cyl(leg, 0.26, 0.32, 0.9, new Vec3(0, -0.45f, 0), skin);
                Box(leg, new Vec3(0.5f, 0.22f, 0.75f), new Vec3(0, -0.85f, -0.12f), Dark(skin, 0.15f), name: "Foot");
                for (int t = 0; t < 3; t++)
                    Box(leg, new Vec3(0.1f, 0.1f, 0.18f), new Vec3(-0.15f + 0.15f * t, -0.9f, -0.52f), Claw);
            }
            Sph(body, 0.7, new Vec3(0, 1.35f, 0), skin, new Vec3(1.0f, 1.15f, 0.9f));
            Sph(body, 0.55, new Vec3(0, 1.3f, -0.25f), belly, new Vec3(0.95f, 1.1f, 0.6f));
            for (int i = 0; i < 5; i++)
                Box(body, new Vec3(0.62f - Math.Abs(i - 2) * 0.06f, 0.06f, 0.05f), new Vec3(0, 0.95f + i * 0.16f, -0.58f), Dark(belly, 0.15f));
            Box(body, new Vec3(0.04f, 0.9f, 0.04f), new Vec3(0, 1.45f, 0.66f), new Rgba(0.25f, 0.25f, 0.25f), name: "Zipper");
            var head = Pivot(body, new Vec3(0, 2.05f, -0.1f), "Head");
            Sph(head, 0.42, new Vec3(0, 0.05f, 0), skin, new Vec3(1.0f, 0.9f, 1.1f));
            Box(head, new Vec3(0.5f, 0.28f, 0.5f), new Vec3(0, -0.02f, -0.42f), skin, name: "Snout");
            var jaw = Pivot(head, new Vec3(0, -0.16f, -0.2f), "Jaw");
            Box(jaw, new Vec3(0.46f, 0.12f, 0.62f), new Vec3(0, -0.04f, -0.22f), Dark(skin, 0.2f));
            for (int t = 0; t < 4; t++)
                Box(head, new Vec3(0.06f, 0.08f, 0.06f), new Vec3(-0.18f + 0.12f * t, -0.18f, -0.64f), new Rgba(1, 1, 0.95f));
            foreach (int side in new[] { -1, 1 })
            {
                Sph(head, 0.1, new Vec3(0.24f * side, 0.18f, -0.3f), new Rgba(1.0f, 0.85f, 0.1f), null, default, 1.5, "Eye");
                Sph(head, 0.045, new Vec3(0.25f * side, 0.18f, -0.39f), new Rgba(0.05f, 0.05f, 0.05f));
                var arm = Pivot(body, new Vec3(0.62f * side, 1.65f, -0.2f), side < 0 ? "ArmL" : "ArmR");
                Cyl(arm, 0.12, 0.15, 0.6, new Vec3(0, -0.2f, -0.15f), skin, null, new Vec3(50, 0, 0));
                for (int t = 0; t < 3; t++)
                    Box(arm, new Vec3(0.05f, 0.05f, 0.16f), new Vec3(-0.07f + 0.07f * t, -0.42f, -0.42f), Claw, name: t == 1 ? "Claw" : "claw");
            }
            var tail = Pivot(body, new Vec3(0, 1.0f, 0.55f), "Tail");
            double r = 0.34;
            var at = Vec3.Zero;
            for (int i = 0; i < 6; i++)
            {
                Sph(tail, r, at, skin);
                if (i % 2 == 0)
                    Box(tail, new Vec3(0.06f, (float)(r * 1.1), (float)(r * 1.1)), at + new Vec3(0, (float)(r * 0.8), 0), spikes, null, new Vec3(45, 0, 0));
                at += new Vec3(0, -0.12f, 0.36f);
                r *= 0.82;
            }
            for (int i = 0; i < 5; i++)
            {
                float h = 0.42f - Math.Abs(i - 1.5f) * 0.06f;
                Box(body, new Vec3(0.07f, h, h), new Vec3(0, 1.25f + i * 0.22f, 0.62f - i * 0.04f), spikes, null, new Vec3(45, 0, 0));
            }
            return root;
        }

        /// <summary>look.gd:130-147 pose_kaiju: walk 0..1, the clock, raise (claw cocked up over the head) and follow (it came
        /// down and swings through) 0..1, breath, down (doubled over).</summary>
        public static void PoseKaiju(Transform k, double walk, double t, double raise, double follow, double breath, double down)
        {
            double swipe = Math.Max(raise, follow);
            var body = k.Find("Body");
            double stride = Math.Sin(t * 7.0) * 0.45 * walk;
            SetRot(body.Find("LegL"), stride, 0, 0);
            SetRot(body.Find("LegR"), -stride, 0, 0);
            SetRot(body.Find("Tail"), 0, Math.Sin(t * 2.3) * 0.35, 0);
            SetRot(body.Find("ArmL"), raise * 1.5 - follow * 0.5 + Math.Sin(t * 3.0) * 0.1, 0, 0);
            SetRot(body.Find("ArmR"), raise * 2.3 - follow * 0.7 + Math.Sin(t * 3.0 + 1.0) * 0.1, -raise * 0.5 + follow * 0.6, 0);
            var head = body.Find("Head");
            SetRot(head, -breath * 0.5 + down * 0.5, 0, 0);
            SetRot(head.Find("Jaw"), breath * 0.6 + swipe * 0.2, 0, 0);
            SetRot(body, down * 0.55, -raise * 0.25 + follow * 0.3, Math.Sin(t * 7.0) * 0.06 * walk);
            SetPos(body, new Vec3(0, (float)(Math.Abs(Math.Sin(t * 7.0)) * 0.06 * walk - down * 0.5), 0));
        }

        /// <summary>look.gd:153-185 kaiju_final: the same suit, darker and magenta, wreckage stuck on, a crown of horns, glowing
        /// spikes / eyes / a chest core, its own red light. (Godot's rng seed 99 places the wreckage; here System.Random(99).)</summary>
        public static Transform KaijuFinal(Transform parent, Rgba skin, Rgba belly, Rgba spikes)
        {
            var sk = Dark(Mix(skin, new Rgba(0.4f, 0.05f, 0.22f), 0.5f), 0.25f);
            var root = Kaiju(parent, sk, Mix(belly, new Rgba(1.0f, 0.35f, 0.2f), 0.5f), Mix(spikes, new Rgba(1.0f, 0.15f, 0.4f), 0.7f));
            root.name = "KaijuFinal";
            var body = root.Find("Body");
            var head = body.Find("Head");
            var hot = new Rgba(1.0f, 0.25f, 0.55f);
            foreach (int side in new[] { -1, 1 })
            {
                Box(head, new Vec3(0.1f, 0.55f, 0.1f), new Vec3(0.22f * side, 0.45f, 0.05f), hot, null, new Vec3(-20, 0, -25 * side), 1.6, "Horn");
                Box(head, new Vec3(0.08f, 0.35f, 0.08f), new Vec3(0.12f * side, 0.4f, -0.2f), hot, null, new Vec3(-35, 0, -10 * side), 1.6, "Horn");
                Sph(head, 0.11, new Vec3(0.24f * side, 0.18f, -0.3f), new Rgba(1.0f, 0.1f, 0.2f), null, default, 4.0, "Eye");
                Box(body, new Vec3(0.14f, 0.6f, 0.14f), new Vec3(0.75f * side, 1.95f, 0.05f), hot, null, new Vec3(0, 0, -50 * side), 1.4, "Horn");
                Box(body, new Vec3(0.5f, 0.35f, 0.45f), new Vec3(0.62f * side, 1.7f, 0.0f), Dark(sk, 0.2f), name: "ShoulderPlate");
            }
            Sph(body, 0.24, new Vec3(0, 1.45f, -0.6f), new Rgba(1.0f, 0.35f, 0.6f), new Vec3(1, 1, 0.5f), default, 4.0, "Core");
            var rng = new System.Random(99);
            double R(double a, double b) => a + rng.NextDouble() * (b - a);
            var tints = new[] { new Rgba(0.78f, 0.62f, 0.42f), new Rgba(0.82f, 0.78f, 0.7f), new Rgba(0.72f, 0.74f, 0.78f), new Rgba(0.85f, 0.7f, 0.55f) };
            for (int i = 0; i < 11; i++)
            {
                var s = new Vec3((float)R(0.18, 0.38), (float)R(0.3, 0.6), (float)R(0.18, 0.32));
                var at = new Vec3((float)R(-0.6, 0.6), (float)R(0.9, 2.0), (float)R(0.25, 0.7));
                Box(body, s, at, tints[i % tints.Length], null, new Vec3((float)R(-40, 40), (float)R(-40, 40), (float)R(-40, 40)), 0.0, "Wreck");
            }
            var tail = body.Find("Tail");
            for (int i = 0; i < 3; i++)
                Box(tail, new Vec3(0.3f, 0.4f, 0.3f), new Vec3(0, 0.3f - i * 0.12f, 0.2f + i * 0.6f), tints[i], null, new Vec3(30, i * 40, 10), 0.0, "Wreck");
            var glow = Pivot(body, new Vec3(0, 1.6f, -1.2f), "Glow");
            if (Looks.Draws)
            {
                var l = glow.gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.3f, 0.5f);
                l.intensity = 2.0f;
                l.range = 9.0f;
            }
            return root;
        }

        /// <summary>look.gd:189-197 glow_kaiju: the core and the light swell as it charges the breath beam.</summary>
        public static void GlowKaiju(Transform k, double charge, double t)
        {
            var core = k.Find("Body/Core");
            if (core == null)
                return;
            float s = (float)(1.0 + 1.6 * charge);
            core.localScale = new Vector3(s, s, 0.5f * s);
            var l = k.Find("Body/Glow");
            if (l != null && l.TryGetComponent<Light>(out var light))
                light.intensity = Mathf.MoveTowards(light.intensity, (float)(1.6 + 1.6 * charge), Time.deltaTime * 2f);   // (steady; a charge swells it once, slowly)
        }

        /// <summary>look.gd:201-214 breath_beam: a hot core inside a wide glow, along -Z, length r.</summary>
        public static Transform BreathBeam(Transform parent, double r)
        {
            var n = Pivot(parent, Vec3.Zero, "BreathBeam");
            Box(n, new Vec3(1.0f, 1.0f, (float)r), new Vec3(0, 0, (float)(-r * 0.5)), new Rgba(1.0f, 0.6f, 0.82f, 0.7f), name: "BeamCore");
            Box(n, new Vec3(2.6f, 2.6f, (float)r), new Vec3(0, 0, (float)(-r * 0.5)), new Rgba(1.0f, 0.25f, 0.65f, 0.3f), name: "BeamGlow");
            return n;
        }

        // ================================================================== hero suit (look.gd:481-500)

        /// <summary>look.gd:481-489 helmet: a black T visor and a white crest.</summary>
        public static Transform Helmet(Transform parent, Rgba c)
        {
            var h = Pivot(parent, Vec3.Zero, "SentaiHelmet");
            Sph(h, 0.24, Vec3.Zero, c, new Vec3(1.0f, 1.05f, 1.05f));
            Box(h, new Vec3(0.34f, 0.12f, 0.12f), new Vec3(0, 0.0f, -0.2f), new Rgba(0.06f, 0.06f, 0.08f), name: "Visor");
            Box(h, new Vec3(0.06f, 0.2f, 0.08f), new Vec3(0, -0.1f, -0.21f), new Rgba(0.06f, 0.06f, 0.08f));
            Box(h, new Vec3(0.05f, 0.12f, 0.28f), new Vec3(0, 0.22f, 0.0f), new Rgba(0.95f, 0.95f, 0.95f), name: "Crest");
            return h;
        }

        /// <summary>look.gd:492-497 belt.</summary>
        public static Transform Belt(Transform parent)
        {
            var b = Pivot(parent, Vec3.Zero, "SentaiBelt");
            Cyl(b, 0.205, 0.205, 0.07, Vec3.Zero, new Rgba(0.97f, 0.97f, 0.97f));
            Box(b, new Vec3(0.12f, 0.09f, 0.04f), new Vec3(0, 0, -0.21f), new Rgba(1.0f, 0.82f, 0.2f), null, default, 0.8, "Buckle");
            return b;
        }

        /// <summary>look.gd:631-644 aura: a spinning ring at a hero's feet (SPECIAL armed); hidden until shown.</summary>
        public static Transform Aura(Transform parent, Rgba c)
        {
            var n = Pivot(parent, Vec3.Zero, "SentaiAura");
            Cyl(n, 0.62, 0.62, 0.04, Vec3.Zero, c, null, default, 2.5, "Ring");
            for (int k = 0; k < 3; k++)
            {
                double a = k * Math.PI * 2.0 / 3.0;
                Box(n, new Vec3(0.08f, 0.5f, 0.08f), new Vec3((float)(Math.Cos(a) * 0.56), 0.25f, (float)(Math.Sin(a) * 0.56)), Light(c, 0.3f), null, default, 2.0);
            }
            n.gameObject.SetActive(false);
            return n;
        }
    }
}
