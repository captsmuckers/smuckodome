using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.World
{
    /// <summary>
    /// scripts/build.gd: everything is built in code (2,455 Build.* calls). Same names, same arguments, same units and
    /// GODOT-space positions (converted with GdSpace inside). `parent` is the Transform to build under (Godot: the
    /// parent Node; in a mode that is <c>transform</c>, GDScript's <c>self</c>). Rotations in degrees as in GDScript
    /// (rot_deg is Godot euler degrees, converted inside). Returned GameObjects may be ignored.
    /// On a dedicated server the visual-only calls (Model, Label, Board, Paint, Hint, Surround's models) return null
    /// and build nothing (build.gd:285-286), but every collider is still built.
    /// Look (materials, painted surfaces, ink outlines, water) is phase 3 Claude work: the first version may draw flat
    /// colours (CONVENTIONS: no art changes during the port).
    /// </summary>
    public static class Build
    {
        /// <summary>(tests) build what's only seen all the same, to measure where it is.</summary>
        public static bool Forced;
        /// <summary>Something draws (not -batchmode / a null graphics device).</summary>
        public static bool Draws => Forced || !Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        /// <summary>A Godot rotation_degrees (YXZ) as a Unity rotation.</summary>
        public static Quaternion EulerDeg(Vec3 deg)
            => System.Numerics.Quaternion.CreateFromYawPitchRoll(deg.Y * Mathf.Deg2Rad, deg.X * Mathf.Deg2Rad, deg.Z * Mathf.Deg2Rad).ToUnity();

        /// <summary>A primitive in Godot space: solid (Godot layer 1 static) unless collide is false; drawn when something draws.</summary>
        static GameObject Prim(Transform parent, string name, PrimitiveType shape, Vector3 scale, Vec3 pos, Rgba color, Vec3 rotDeg, bool collide)
        {
            var g = SmuckoDome.Game.World.Mats.Prim(shape);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos.ToUnity();
            g.transform.localRotation = EulerDeg(rotDeg);
            g.transform.localScale = scale;
            var c = g.GetComponent<Collider>();
            if (!collide)
                UnityEngine.Object.DestroyImmediate(c);   // (a visual-only part never has a collider: Destroy would leave it for the rest of this frame)
            else if (shape == PrimitiveType.Cylinder)
            {
                UnityEngine.Object.DestroyImmediate(c);
                var mc = g.AddComponent<MeshCollider>();
                mc.sharedMesh = g.GetComponent<MeshFilter>().sharedMesh;
                mc.convex = true;
            }
            if (!Draws)
                UnityEngine.Object.Destroy(g.GetComponent<Renderer>());
            else if (shape == PrimitiveType.Cube && ArtLook.Bevel)
                g.GetComponent<MeshFilter>().sharedMesh = ArtMesh.Box(scale);   // (look C: chamfered boxes)
            if (Draws)
                g.GetComponent<Renderer>().sharedMaterial = Mats.Shared(new Color(color.R, color.G, color.B, color.A));   // (URP; renderer.material still makes a copy)
            return g;
        }

        /// <summary>build.gd:433 box: a coloured box, solid unless collide is false. Godot layer 1 static.</summary>
        public static GameObject Box(Transform parent, Vec3 size, Vec3 pos, Rgba color, Vec3 rotDeg = default, bool collide = true)
            => Prim(parent, "box", PrimitiveType.Cube, new Vector3(size.X, size.Y, size.Z), pos, color, rotDeg, collide);
        /// <summary>build.gd:462 cyl.</summary>
        public static GameObject Cyl(Transform parent, double radius, double height, Vec3 pos, Rgba color, Vec3 rotDeg = default, bool collide = true)
            => Prim(parent, "cyl", PrimitiveType.Cylinder, new Vector3((float)radius * 2f, (float)height * 0.5f, (float)radius * 2f), pos, color, rotDeg, collide);
        /// <summary>build.gd:291 collider: an invisible solid box (pairs with Model).</summary>
        public static GameObject Collider(Transform parent, Vec3 size, Vec3 pos, double yawDeg = 0.0)
        {
            var g = new GameObject("collider");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos.ToUnity();
            g.transform.localRotation = EulerDeg(new Vec3(0, (float)yawDeg, 0));
            g.AddComponent<BoxCollider>().size = new Vector3(size.X, size.Y, size.Z);
            return g;
        }
        /// <summary>build.gd:705 barrier: an invisible PLAYER-ONLY wall (Godot layer 2; balls, pies and junk pass).</summary>
        public static GameObject Barrier(Transform parent, Vec3 size, Vec3 pos)
        {
            var g = Collider(parent, size, pos);
            g.name = "barrier";
            g.layer = PhysicsLayers.Barrier;
            return g;
        }
        /// <summary>build.gd:284 model: a Kenney model ("kit/name", scripts/models.gd), scaled to fit (0 = natural size).</summary>
        /// <summary>build.gd:284 model: a real art model (<see cref="Models"/>, Assets/ThirdParty), or null when it isn't
        /// installed or nothing draws (callers pair it with Collider and draw a box or nothing without it).</summary>
        public static GameObject? Model(Transform parent, string name, Vec3 pos, Vec3 fit = default, double yawDeg = 0.0, bool stretch = false)
            => Draws ? Models.Place(parent, name, pos, fit, yawDeg, stretch) : null;

        /// <summary>Box, drawn as the art model <paramref name="model"/> when it is installed (Assets/ThirdParty; fitted
        /// uniformly into the box, bottom-centre on the box's floor). The box GameObject (collider, name) is always made
        /// and returned, so gameplay is the same with or without the packs; with a model it just doesn't draw.</summary>
        public static GameObject BoxOrModel(string model, Transform parent, Vec3 size, Vec3 pos, Rgba color, Vec3 rotDeg = default, bool collide = true, bool stretch = false)
        {
            var g = Box(parent, size, pos, color, rotDeg, collide);
            if (!Draws)
                return g;
            var t = g.transform;
            var m = Models.Place(parent, model, t.localPosition - t.localRotation * new Vector3(0, size.Y * 0.5f, 0), t.localRotation, new Vector3(size.X, size.Y, size.Z), stretch);
            if (m != null)
            {
                g.GetComponent<Renderer>().enabled = false;
                m.transform.SetParent(t, true);   // (goes with the box if the box moves or is destroyed)
            }
            return g;
        }
        /// <summary>build.gd:305 fence_line.</summary>
        public static void FenceLine(Transform parent, Vec3 a, Vec3 b, string kind = "suburban/fence", double seg = 1.75, double h = 1.0) => throw new NotImplementedException();
        /// <summary>build.gd:326 surround: neighbours' houses and trees outside the play area (seeded by seedN).</summary>
        public static void Surround(Transform parent, Vec3 center, Vec2 half, int seedN = 1, string sides = "nswe", double gap = 9.0)
        {
            // TODO-L2: the neighbourhood (houses, lawns, trees). Placeholder: a lawn picture round the level, no colliders
            // (build.gd's surround is scenery only).
            if (!Draws)
                return;
            Box(parent, new Vec3(half.X * 2f + (float)gap * 4f, 0.1f, half.Y * 2f + (float)gap * 4f), center + new Vec3(0, -1.05f, 0), new Rgba(0.33f, 0.55f, 0.3f), default, false);
        }
        /// <summary>build.gd:418 fence_wall.</summary>
        public static void FenceWall(Transform parent, Vec3 size, Vec3 pos, Rgba? color = null)
            => Box(parent, size, pos, color ?? new Rgba(0.95f, 0.95f, 0.9f));   // TODO-L2: fence models on top
        /// <summary>build.gd:514-517 wall: an axis-aligned wall between two XZ points.</summary>
        public static GameObject Wall(Transform parent, double x0, double z0, double x1, double z1, double baseY, double h, Rgba color, double thick = 0.3)
        {
            double sx = Math.Max(Math.Abs(x1 - x0), thick);
            double sz = Math.Max(Math.Abs(z1 - z0), thick);
            return Box(parent, new Vec3((float)sx, (float)h, (float)sz), new Vec3((float)((x0 + x1) * 0.5), (float)(baseY + h * 0.5), (float)((z0 + z1) * 0.5)), color);
        }
        /// <summary>build.gd:521-524 ramp: a slab that rises toward local -Z (rotate with yaw_deg); center is the middle of the slope.</summary>
        public static GameObject Ramp(Transform parent, double width, double length, double rise, Vec3 center, double yawDeg, Rgba color)
        {
            double slope = Math.Sqrt(length * length + rise * rise);
            double ang = Math.Atan2(rise, length) * 180.0 / Math.PI;
            return Box(parent, new Vec3((float)width, 0.2f, (float)slope), center, color, new Vec3((float)ang, (float)yawDeg, 0));
        }
        /// <summary>build.gd:527 label: floating text (Label3D: WorldText, pixel 0.01, outline 14). Owner rule: prefer
        /// Board (a real sign) to floating text. Visual only (null when nothing draws).</summary>
        public static GameObject? Label(Transform parent, string text, Vec3 pos, int size = 64, Rgba? color = null, bool billboard = true)
            => LabelText(parent, text, pos, size, color, billboard)?.gameObject;

        /// <summary>Label, returning the WorldText to restyle (outline, pixel size, glow, sides). Null when nothing draws.</summary>
        public static WorldText? LabelText(Transform parent, string text, Vec3 pos, int size = 64, Rgba? color = null, bool billboard = true,
            double px = WorldText.DefaultPx, int outline = 14, Rgba? outlineColor = null, double yawDeg = 0.0, bool doubleSided = true)
        {
            if (!Draws)
                return null;
            var w = WorldText.Make(parent, text, pos.ToUnity(), size, (color ?? new Rgba(1, 1, 1)).ToUnity(), billboard, px, outline,
                outlineColor?.ToUnity(), "label: " + text);
            if (yawDeg != 0.0)
                w.transform.localRotation = EulerDeg(new Vec3(0, (float)yawDeg, 0));
            if (!doubleSided)
                w.DoubleSided = false;
            return w;
        }

        /// <summary>build.gd:555 text_size: the text's size in metres at font size `size`, pixel size px.</summary>
        public static Vec2 TextSize(string text, int size, double px) => WorldText.Measure(text, size, px);
        /// <summary>build.gd:562 fit_font: the biggest font size (lo..hi, steps of 2) at which text fits box metres at px.</summary>
        public static int FitFont(string text, Vec2 box, double px, int lo = 16, int hi = 64) => WorldText.Fit(text, box, px, lo, hi);

        public static readonly Rgba SignFace = new Rgba(0.95f, 0.91f, 0.8f), SignInk = new Rgba(0.22f, 0.15f, 0.1f), SignWood = new Rgba(0.45f, 0.32f, 0.2f);
        public const double SignPx = 0.006;

        /// <summary>build.gd:574 board: a board on two posts at ground point pos, facing +Z turned by yaw, text on both
        /// faces. Visual only (no collider). Returns the sign's root.</summary>
        public static GameObject? Board(Transform parent, string text, Vec3 pos, double yawDeg = 0.0, int size = 40, Rgba? ink = null,
            Rgba? face = null, double h = 1.2, Rgba? post = null)
        {
            if (!Draws)
                return null;   // (visual only: build.gd:285-286)
            var root = new GameObject("board: " + text).transform;
            root.SetParent(parent, false);
            root.localPosition = pos.ToUnity();
            root.localRotation = EulerDeg(new Vec3(0, (float)yawDeg, 0));
            var ts = TextSize(text, size, SignPx);
            float w = ts.X * 1.1f + 0.3f, th = ts.Y + 0.16f, hh = (float)h, cy = hh + th * 0.5f;
            var fc = face ?? SignFace;
            var pc = post ?? SignWood;
            Box(root, new Vec3(w, th, 0.07f), new Vec3(0, cy, 0), fc, default, false);
            Box(root, new Vec3(w + 0.08f, 0.06f, 0.09f), new Vec3(0, hh + th + 0.03f, 0), pc, default, false);
            foreach (float sx in new[] { -1f, 1f })
                Box(root, new Vec3(0.09f, hh + th, 0.09f), new Vec3(sx * (w * 0.5f - 0.12f), (hh + th) * 0.5f, -0.07f), pc, default, false);
            foreach (bool back in new[] { false, true })
            {
                var l = LabelText(root, text, new Vec3(0, cy, back ? -0.04f : 0.04f), size, ink ?? SignInk, false, SignPx, 0, null, back ? 180.0 : 0.0, false);
                if (l != null)
                    l.name = back ? "text back" : "text";
            }
            return root.gameObject;
        }

        /// <summary>build.gd:600 banner: a team-coloured board on two tall poles (text in white).</summary>
        public static GameObject? Banner(Transform parent, string text, Vec3 pos, Rgba teamColor, double yawDeg = 0.0, int size = 72, double h = 2.4)
            => Board(parent, text, pos, yawDeg, size, new Rgba(1, 1, 1), Darkened(teamColor, 0.1f), h, new Rgba(0.75f, 0.75f, 0.78f));

        static Rgba Darkened(Rgba c, float k) => new Rgba(c.R * (1f - k), c.G * (1f - k), c.B * (1f - k), c.A);

        /// <summary>build.gd:605 paint: text painted flat on the ground at pos (readable from +Z, turned by yaw).</summary>
        public static GameObject? Paint(Transform parent, string text, Vec3 pos, int size = 96, Rgba? color = null, double yawDeg = 0.0)
        {
            var c = color ?? new Rgba(1, 1, 1);
            var l = LabelText(parent, text, pos + new Vec3(0, 0.015f, 0), size, new Rgba(c.R, c.G, c.B, c.A * 0.85f), false, WorldText.DefaultPx, 0, null, 0.0, false);
            if (l == null)
                return null;
            l.transform.localRotation = EulerDeg(new Vec3(-90f, (float)yawDeg, 0));
            l.name = "paint: " + text;
            return l.gameObject;
        }

        /// <summary>build.gd:616 hint: small floating help text that only shows within `near` metres of the camera.</summary>
        public static GameObject? Hint(Transform parent, string text, Vec3 pos, int size = 30, Rgba? color = null, double near = 12.0)
        {
            var l = LabelText(parent, text, pos, size, color ?? new Rgba(1, 1, 0.9f), true, 0.008, 10);
            if (l == null)
                return null;
            l.Near = near;
            l.name = "hint: " + text;
            return l.gameObject;
        }

        /// <summary>build.gd fade_near: show any world text only within near metres of the camera.</summary>
        public static void FadeNear(GameObject? g, double near)
        {
            var w = WorldText.Of(g);
            if (w != null)
                w.Near = near;
        }
        /// <summary>build.gd:633 add_parts: a prop's shapes from spawn data "parts" ([{shape, size/radius/height, offset, color, nocol}...]).</summary>
        public static List<GameObject> AddParts(Transform body, IReadOnlyList<GdDict<string, object?>> parts, bool visual = true) => throw new NotImplementedException();
        /// <summary>build.gd:688 parts_radius (pure: port in phase 1 as Core.World.PartsMath if needed).</summary>
        public static double PartsRadius(IReadOnlyList<GdDict<string, object?>> parts) => throw new NotImplementedException();
        /// <summary>build.gd:69 surface_of(color): the painted surface a colour gets ("grass", "asphalt", "siding"...). Pure.</summary>
        public static string SurfaceOf(Rgba c) => throw new NotImplementedException();
    }

    /// <summary>
    /// Godot physics layers (bit n-1 of collision_layer) to Unity layers. Unity reserves 0-5 for built-ins, so the
    /// mapping is a table, filled in phase 2 when the layers are named in ProjectSettings/TagManager:
    ///   Godot 1 (world/static, bit 1)  -&gt; Unity 0 "Default"
    ///   Godot 2 (player-only barriers) -&gt; Unity 6 "Barrier"
    ///   Godot 23 (button picking, 1 &lt;&lt; 22) -&gt; Unity 7 "ButtonPick"
    ///   (others: grep collision_layer / collision_mask in scripts/ and games/ and add rows here)
    /// </summary>
    public static class PhysicsLayers
    {
        public const int Barrier = 6;
        public const int ButtonPick = 7;

        /// <summary>The Unity layer of Godot layer <paramref name="godotLayer"/> (1-based), or -1 for one with no row
        /// yet (phase 2 step 4: the three rows above).</summary>
        public static int UnityLayerOf(int godotLayer)
        {
            switch (godotLayer)
            {
                case 1: return 0;
                case 2: return Barrier;
                case 23: return ButtonPick;
                default: return -1;
            }
        }

        /// <summary>A Godot mask (bits) as a Unity LayerMask value. Bits of Godot layers with no row are dropped.</summary>
        public static int UnityMaskOf(uint godotMask)
        {
            int m = 0;
            for (int bit = 0; bit < 32; bit++)
            {
                if ((godotMask & (1u << bit)) == 0)
                    continue;
                int l = UnityLayerOf(bit + 1);
                if (l >= 0)
                    m |= 1 << l;
            }
            return m;
        }
    }
}
