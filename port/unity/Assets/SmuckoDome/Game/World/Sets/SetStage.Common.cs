using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>What most games have in common: a green lawn, white fences round it, trees, wooden things, grey pads, the neighbours' lawn. A set
    /// says with what each of them is drawn (<see cref="Style"/>); what is special to one game its own row does first.</summary>
    public sealed partial class SetStage
    {
        public sealed class Style
        {
            public string Ground = "set/dirt";
            public float Tile = 4f;
            public Color Tint = Color.white;
            /// <summary>How much a colour is lifted to show through the ground's own grey (a team's mat or court).</summary>
            public float Lift = 1.8f;
            /// <summary>A fence (long, thin, upright, pale).</summary>
            public Action<SetStage, Box>? Wall;
            /// <summary>Something green standing about (a hedge, a tree's crown).</summary>
            public Action<SetStage, Box>? Green;
            /// <summary>Wooden things (tables, porches): a surface and its tint; null: their plain colour, darker.</summary>
            public string? Wood = "set/planks";
            public Color WoodTint = new Color(1.5f, 1.4f, 1.3f);
        }

        static readonly Color Lawn = new Color(0.36f, 0.62f, 0.28f), FarLawn = new Color(0.33f, 0.55f, 0.3f);
        /// <summary>Boxes a game's row has seen to already.</summary>
        public readonly HashSet<Box> Taken = new HashSet<Box>();

        public void Common(Style st)
        {
            Words();
            foreach (var b in Boxes)
            {
                if (Taken.Contains(b) || !b.R.enabled || b.Color.a < 0.9f)
                    continue;
                Color.RGBToHSV(b.Color, out float h, out float sat, out float v);
                float lo = Mathf.Min(b.Size.x, b.Size.z), hi = Mathf.Max(b.Size.x, b.Size.z);
                bool flat = b.Size.y <= 1.1f && lo > 1.4f && b.Size.y < lo * 0.5f, green = h > 0.2f && h < 0.45f && sat > 0.3f;
                bool cube = b.Name != "cyl" && b.Go.GetComponent<MeshFilter>().sharedMesh is Mesh m && !m.name.StartsWith("Cylinder", StringComparison.Ordinal);
                if (b.Is(FarLawn) && flat)
                    Hide(b);
                else if (flat && green)
                {
                    // (a lawn tinted toward a team, or in stripes: the ground, tinted the same way)
                    var k = new Color(Mathf.Clamp(b.Color.r / Lawn.r, 0.8f, 1.2f), Mathf.Clamp(b.Color.g / Lawn.g, 0.75f, 1.15f), Mathf.Clamp(b.Color.b / Lawn.b, 0.8f, 1.2f));
                    Skin(b, st.Ground, st.Tile, new Color(st.Tint.r * k.r, st.Tint.g * k.g, st.Tint.b * k.b));
                }
                else if (cube && lo < 0.35f && hi > 1.2f && b.Size.y > 0.7f && b.Size.y < 1.8f && sat < 0.25f && v > 0.55f)
                    (st.Wall ?? ((s, x) => Skin(x, "set/concrete", 3f, new Color(1.3f, 1.3f, 1.25f))))(this, b);
                else if (green && b.Size.y > 0.3f)
                {
                    if (b.Go.GetComponent<Collider>() == null && !cube)
                        Hide(b);   // (a crown: nothing to bump into)
                    else if (st.Green != null)
                        st.Green(this, b);
                    else
                        Hide(b);
                }
                else if (h > 0.03f && h < 0.12f && sat > 0.35f && v < 0.75f && Mathf.Max(hi, b.Size.y) > 0.5f)
                {
                    if (st.Wood != null && cube)
                        Skin(b, st.Wood, 1.6f, st.WoodTint);
                    else
                        Paint(b, new Color(b.Color.r * 0.5f, b.Color.g * 0.45f, b.Color.b * 0.42f));
                }
                else if (flat && sat < 0.2f && v > 0.35f)
                    Skin(b, "set/concrete", 3f, new Color(v * 1.9f, v * 1.88f, v * 1.8f));
                else if (flat && sat < 0.25f)
                    Skin(b, "set/asphalt", 3f, new Color(0.5f, 0.5f, 0.53f));
                else if (flat && lo > 2f && b.Size.y < 0.15f)   // (a mat, a court: the ground itself, painted)
                    Skin(b, st.Ground, st.Tile, Color.HSVToRGB(h, sat * 0.8f, v * 0.75f) * st.Lift);
            }
        }

        /// <summary>The box's frame with its long side along x, its foot at zero: for a wall made of other pieces.</summary>
        public (float Long, float High, float Thick) Along(Box b)
        {
            bool x = b.Size.x >= b.Size.z;
            Solid.M = Matrix4x4.TRS(b.Foot, b.Rot * Quaternion.Euler(0, x ? 0f : 90f, 0), Vector3.one);
            return (x ? b.Size.x : b.Size.z, b.Size.y, x ? b.Size.z : b.Size.x);
        }

        /// <summary>Places round a field hx by hz (half sizes, middle at c), about `step` metres apart, each looking inward.</summary>
        public void Ring(Vector3 c, float hx, float hz, float step, Action<Vector3, float, int> put)
        {
            int k = 0;
            for (int side = 0; side < 4; side++)
            {
                bool ns = side < 2;
                float half = ns ? hx : hz, s = side % 2 == 0 ? 1f : -1f;
                int n = Mathf.Max(1, Mathf.RoundToInt(half * 2f / step));
                for (int i = 0; i < n; i++)
                {
                    float a = -half + (i + 0.5f) * half * 2f / n;
                    put(c + (ns ? new Vector3(a, 0, s * hz) : new Vector3(s * hx, 0, a)), ns ? (s > 0 ? 180f : 0f) : (s > 0 ? 270f : 90f), k++);
                }
            }
        }

        /// <summary>What `draw` puts in the box's place goes with the box: for one its game hides or moves.</summary>
        public void Own(Box b, Action<SetStage, Box> draw)
        {
            var keep = (Solid, Glow, Air);
            (Solid, Glow, Air) = (new SetMesh(), new SetMesh(), new SetMesh());
            draw(this, b);
            var h = new GameObject("set piece").transform;
            h.SetParent(Mode, false);
            Solid.Done(h, "set solid");
            Glow.Done(h, "set lamps", LampMat(), false, true);
            (Solid, Glow, Air) = keep;
            bool on = b.Go.activeSelf;
            h.SetParent(b.Go.transform, true);
            if (!on)
                b.Go.SetActive(false);
        }

        /// <summary>Many flat tiles of one look become one mesh with a surface laid across them (none of them may move).</summary>
        public void Merge(IEnumerable<Box> tiles, string surface, float tile, Color tint)
        {
            var m = new SetMesh();
            foreach (var b in tiles)
            {
                Hide(b);
                Taken.Add(b);
                var h = b.Size * 0.5f;
                float y = b.At.y + h.y;
                m.Quad(new Vector3(b.At.x - h.x, y, b.At.z - h.z), new Vector3(b.At.x + h.x, y, b.At.z - h.z), new Vector3(b.At.x + h.x, y, b.At.z + h.z), new Vector3(b.At.x - h.x, y, b.At.z + h.z), Vector3.up, Color.white,
                    new Vector2(b.At.x - h.x, b.At.z - h.z) / tile, new Vector2(b.At.x + h.x, b.At.z + h.z) / tile);
            }
            var mat = Dress.Surface(surface) is Material src ? new Material(src) { name = "set tiles" } : Mats.Lit(tint, "set tiles");
            if (Dress.Surface(surface) is Material s2)
                mat.SetColor("_BaseColor", tint * s2.GetColor("_BaseColor"));
            m.Done(Root, "set tiles", mat, false);
        }

        /// <summary>A ceiling at y, seen from below only: a camera over it looks through.</summary>
        public void Ceiling(float y, float half, string surface, Color tint)
        {
            var m = new SetMesh();
            m.Quad(new Vector3(-half, y, -half), new Vector3(half, y, -half), new Vector3(half, y, half), new Vector3(-half, y, half), Vector3.down, Color.white, Vector2.zero, Vector2.one * (half / 2.5f));
            var src = Dress.Surface(surface);
            var mat = src != null ? new Material(src) : Mats.Lit(tint);
            mat.name = "set ceiling";
            if (src != null)
                mat.SetColor("_BaseColor", tint);
            m.Done(Root, "set ceiling", mat, false);
        }

        /// <summary>A floor people have worked on: tyre marks, stains, drains; in: some of it (the flat kind) inside the field too.</summary>
        public void Wear(float hx, float hz, float y, bool inside, Color stain)
        {
            Vector3 Out(float a, float b)   // somewhere in the strip between a and b metres outside the field
            {
                bool ns = Rng.Next(2) == 0;
                float e = Rng.Next(2) * 2 - 1;
                return new Vector3(ns ? Rand(-hx, hx) : e * (hx + Rand(a, b)), y, ns ? e * (hz + Rand(a, b)) : Rand(-hz, hz));
            }
            for (int i = 0; i < 14; i++)
                Stain("floor stain", stain, Out(0.8f, 5f) + Vector3.up * 0.010f, Rand(1.2f, 3.4f), 0.45f);
            if (inside)
                for (int i = 0; i < 9; i++)
                    Stain("floor stain", stain, new Vector3(Rand(-hx, hx) * 0.9f, y + 0.010f, Rand(-hz, hz) * 0.9f), Rand(1.4f, 3.8f), 0.45f);
            var rubber = new Color(0.03f, 0.03f, 0.035f, 0.5f);
            for (int i = 0; i < 9; i++)   // (tyre marks: two arcs side by side)
            {
                var c = inside && i % 2 == 0 ? new Vector3(Rand(-hx, hx) * 0.7f, y, Rand(-hz, hz) * 0.7f) : Out(1f, 4.5f);
                float a = Rand(0f, 6.28f), bend = Rand(-0.09f, 0.09f), len = Rand(5, 9);
                foreach (float o in new[] { -0.55f, 0.55f })
                {
                    float d = a;
                    var p = c + new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * o + Vector3.up * 0.013f;
                    for (int k = 0; k < len; k++, d += bend)
                    {
                        var q = p + new Vector3(Mathf.Cos(d), 0, Mathf.Sin(d)) * 0.62f;
                        Line("tyre marks", rubber, p, q, 0.17f);
                        p = q;
                    }
                }
            }
            for (int i = 0; i < 6; i++)   // (drains)
            {
                var p = inside && i < 2 ? new Vector3((i * 2 - 1) * hx * 0.5f, y, 0) : Out(1.5f, 3.5f);
                Solid.M = Matrix4x4.TRS(p, Quaternion.Euler(0, Rng.Next(2) * 90f, 0), Vector3.one);
                Solid.Box(new Vector3(0, 0.004f, 0), new Vector3(1.0f, 0.012f, 0.5f), new Color(0.03f, 0.03f, 0.03f), 0f);
                for (int k = 0; k < 7; k++)
                    Solid.Box(new Vector3((k - 3) * 0.14f, 0.009f, 0), new Vector3(0.05f, 0.012f, 0.5f), new Color(0.27f, 0.27f, 0.28f), 0f);
            }
        }

        /// <summary>A line of light or paint all round a field, just inside or outside it: where it ends.</summary>
        public void Edge(float hx, float hz, float y, Color c, float wide = 0.1f)
        {
            foreach (float e in new[] { -1f, 1f })
            {
                Lamp(new Vector3(0, y, e * hz), new Vector3(hx * 2f + wide, 0.03f, wide), c);
                Lamp(new Vector3(e * hx, y, 0), new Vector3(wide, 0.03f, hz * 2f), c);
            }
        }

        /// <summary>Words on the ground, on little boards and in the air (the owner: "I don't like these big text designs"): gone. Where one
        /// said whose place it is, a team's banner on a pole says it in its colour.</summary>
        void Words()
        {
            foreach (var t in Mode.GetComponentsInChildren<Transform>(true))
            {
                bool board = t.name.StartsWith("board: ", StringComparison.Ordinal);
                if (!board && !t.name.StartsWith("paint: ", StringComparison.Ordinal) && !t.name.StartsWith("hint: ", StringComparison.Ordinal))
                    continue;
                if (t.IsChildOf(Root))
                    continue;
                var face = board ? Boxes.Find(b => b.Go.transform.parent == t) : null;
                foreach (var b in Boxes)
                    if (b.Go.transform.IsChildOf(t))
                        Taken.Add(b);
                t.gameObject.SetActive(false);
                if (face == null)
                    continue;
                Color.RGBToHSV(face.Color, out _, out float sat, out _);
                if (sat < 0.5f)
                    continue;
                // (a cloth hung from a crossbar, two folds in it)
                Solid.M = Matrix4x4.TRS(Mode.InverseTransformPoint(t.position), Quaternion.Inverse(Mode.rotation) * t.rotation, Vector3.one);
                var pole = new Color(0.16f, 0.16f, 0.18f);
                Solid.Turn(Vector3.zero, new[] { (0.16f, 0f, pole), (0.16f, 0.1f, pole), (0.05f, 0.14f, pole), (0.05f, 4.2f, pole), (0f, 4.28f, pole) }, 10);
                Solid.Bar(new Vector3(-0.75f, 4.05f, 0), new Vector3(0.75f, 4.05f, 0), 0.06f, pole);
                for (int i = 0; i < 6; i++)
                {
                    float x0 = -0.7f + i * 1.4f / 6f, x1 = x0 + 1.4f / 6f, z0 = i % 2 == 0 ? 0f : 0.07f, z1 = 0.07f - z0;
                    float low0 = 1.75f + Mathf.Abs(i - 3) * 0.12f, low1 = 1.75f + Mathf.Abs(i - 2) * 0.12f;
                    foreach (float f in new[] { 1f, -1f })
                        Solid.Quad(new Vector3(x0, low0, z0 + f * 0.012f), new Vector3(x1, low1, z1 + f * 0.012f), new Vector3(x1, 4.0f, z1 + f * 0.012f), new Vector3(x0, 4.0f, z0 + f * 0.012f), new Vector3(0, 0, f), face.Color);
                }
            }
        }
    }
}
