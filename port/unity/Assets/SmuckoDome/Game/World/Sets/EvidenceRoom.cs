using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>EVIDENCE ROOM (the game's id is prop_hunt): a police store in the warehouse: caged rooms, an office, a lab, the bay for impounded
    /// cars. What stands fast here must not look like anything one can hide as (Modes/PropHunt/EvidenceProps.cs): big, bolted down.</summary>
    public static class EvidenceRoom
    {
        static readonly Color Steel = new Color(0.40f, 0.42f, 0.44f), Dark = new Color(0.10f, 0.105f, 0.115f), Yellow = new Color(0.85f, 0.62f, 0.08f), Board = new Color(0.42f, 0.30f, 0.19f);

        /// <summary>The store itself, once: floors outside, the fixtures, the hall round it.</summary>
        public static void Store(SetStage s)
        {
            foreach (var b in s.Boxes)
            {
                var z = b.Size;
                if (b.Color.a < 0.9f)
                    continue;
                if (Near(z, 5f, 2f, 0.5f))
                    Shelving(s, b);
                else if (Near(z, 5f, 0.06f, 0.55f))
                    Gone(s, b);
                else if (Near(z, 2.2f, 0.8f, 1.05f))
                    Slab(s, b);
                else if (Near(z, 0.6f, 2f, 1f))
                    Cabinet(s, b);
                else if (z.y > 0.85f && z.y < 0.95f && z.z > 0.7f && z.z < 0.95f && z.x > 1.5f)
                    Bench(s, b);
                else if (Near(z, 5.6f, 0.08f, 4.4f))   // (the garden: a marked square for what came in today)
                {
                    s.Taken.Add(b);
                    SetStage.Skin(b, "set/concrete", 3f, new Color(1.2f, 1.17f, 1.1f));
                    Hatch(s, b);
                }
                else if (Near(z, 3f, 6f, 3f))
                    Gone(s, b);
                else if (b.Name == "cyl" && z.x > 0.6f && z.y > 1.4f)   // (the tree: a pillar)
                {
                    s.Taken.Add(b);
                    SetStage.Hide(b);
                    s.Solid.M = Matrix4x4.TRS(b.Foot, Quaternion.identity, Vector3.one);
                    s.Solid.Box(new Vector3(0, 5.3f, 0), new Vector3(0.62f, 10.6f, 0.62f), Steel * 0.8f, 0.05f);
                    for (int i = 0; i < 4; i++)
                        s.Solid.Box(new Vector3(0, 0.2f + i * 0.3f, 0), new Vector3(0.67f, 0.3f, 0.67f), i % 2 == 0 ? Yellow : Dark, 0.02f);
                }
            }
            Warehouse.Lamp(s);
        }

        /// <summary>This round's rooms: floors, walls, the furniture that stands fast. Built again whenever the plan changes, all of it under
        /// the round's own object.</summary>
        public static void Rooms(SetStage s)
        {
            foreach (var b in s.Boxes)
            {
                var z = b.Size;
                s.Taken.Add(b);
                Color.RGBToHSV(b.Color, out float h, out float sat, out float v);
                if (b.Name == "cyl")   // (the parasol: a lamp over the sorting table)
                {
                    SetStage.Hide(b);
                    s.Solid.M = Matrix4x4.TRS(b.At, Quaternion.identity, Vector3.one);
                    if (z.x > 1f)
                    {
                        s.Solid.Turn(new Vector3(0, -0.05f, 0), new[] { (0.75f, 0f, new Color(0.16f, 0.27f, 0.22f)), (0.72f, 0.03f, new Color(0.16f, 0.27f, 0.22f)), (0.16f, 0.34f, new Color(0.16f, 0.27f, 0.22f)), (0.1f, 0.42f, Dark), (0f, 0.42f, Dark) }, 24);
                        s.Lamp(b.At + new Vector3(0, -0.03f, 0), new Vector3(0.5f, 0.03f, 0.5f), new Color(3f, 2.4f, 1.5f));
                        s.Solid.Bar(new Vector3(0, 0.4f, 0), new Vector3(0, 6.6f, 0), 0.03f, Dark);
                        s.Cone(b.At + new Vector3(0, -0.05f, 0), Vector3.down, 0.5f, 1.3f, 1.6f, new Color(1f, 0.85f, 0.6f), 0.07f);
                    }
                }
                else if (z.y > 2.2f)   // the walls: block painted to shoulder height, a line, a steel cap
                {
                    SetStage.Skin(b, "set/concrete", 2.4f, Color.HSVToRGB(h, sat * 0.8f, 1f) * 1.55f);
                    var (len, hi, d) = s.Along(b);
                    s.Solid.Box(new Vector3(0, 0.6f, 0), new Vector3(len + 0.012f, 1.2f, d + 0.012f), Color.HSVToRGB(0.42f + h * 0.3f, 0.22f, 0.36f), 0f);
                    s.Solid.Box(new Vector3(0, 1.22f, 0), new Vector3(len + 0.02f, 0.05f, d + 0.02f), Yellow * 0.8f, 0f);
                    s.Solid.Box(new Vector3(0, hi, 0), new Vector3(len + 0.04f, 0.07f, d + 0.05f), Dark * 1.8f, 0.015f);
                }
                else if (z.y < 0.13f && z.x > 3.9f)   // floors
                {
                    bool tiles = z.x < 4.5f || z.x < 11f && b.At.x > -7f;
                    bool bay = z.x > 12f;
                    SetStage.Skin(b, bay ? "set/concrete" : tiles ? "set/tiles" : "set/planks", bay ? 4f : tiles ? 2.4f : 2f,
                        bay ? new Color(1.05f, 1.05f, 1.05f) : tiles ? Color.HSVToRGB(h, sat * 0.7f, 0.55f) : Color.HSVToRGB(h, sat * 0.6f, 1f) * 1.5f);
                }
                else if (z.y < 0.02f)   // (the rug: a grid painted for sorting)
                {
                    SetStage.Hide(b);
                    Hatch(s, b);
                }
                else if (z.x > 2.9f && z.x < 3.1f)
                    Couch(s, b);
                else if (z.z > 4f)
                    Impounded(s, b);
                else
                    Table(s, b);
            }
            for (int i = 0; i < 5; i++)   // (the bay's floor has seen cars)
                s.Stain("bay oil", new Color(0.03f, 0.03f, 0.035f, 0.5f), new Vector3(s.Rand(4f, 16f), 0.012f, s.Rand(2f, 12f)), s.Rand(0.8f, 2.2f), 0.6f);
        }

        static bool Near(Vector3 a, float x, float y, float z) => Mathf.Abs(a.x - x) < 0.03f && Mathf.Abs(a.y - y) < 0.03f && Mathf.Abs(a.z - z) < 0.03f;

        static void Gone(SetStage s, SetStage.Box b)
        {
            s.Taken.Add(b);
            SetStage.Hide(b);
        }

        static void At(SetStage s, SetStage.Box b)
        {
            Gone(s, b);
            s.Solid.M = Matrix4x4.TRS(b.Foot, b.Rot, Vector3.one);
        }

        static void Hatch(SetStage s, SetStage.Box b)
        {
            float x = b.Size.x * 0.5f - 0.1f, z = b.Size.z * 0.5f - 0.1f, y = b.At.y + b.Size.y * 0.5f + 0.008f;
            Vector3 P(float px, float pz) => new Vector3(b.At.x, y, b.At.z) + b.Rot * new Vector3(px, 0, pz);
            var c = new Color(0.85f, 0.62f, 0.08f);
            foreach (float e in new[] { -1f, 1f })
            {
                s.Line("lane paint", c, P(-x, e * z), P(x, e * z), 0.1f);
                s.Line("lane paint", c, P(e * x, -z), P(e * x, z), 0.1f);
            }
            s.Line("lane paint", c, P(-x, -z), P(x, z), 0.07f);
            s.Line("lane paint", c, P(-x, z), P(x, -z), 0.07f);
        }

        /// <summary>The long rack at the back wall: bags, binders and flat boxes, small things only, a mesh of steel before them.</summary>
        static void Shelving(SetStage s, SetStage.Box b)
        {
            At(s, b);
            float w = b.Size.x, h = b.Size.y, d = b.Size.z;
            for (int i = 0; i <= 5; i++)
                s.Solid.Box(new Vector3((i / 5f - 0.5f) * (w - 0.06f), h * 0.5f, 0), new Vector3(0.05f, h, d), Steel * 0.7f, 0.008f);
            for (int k = 0; k < 5; k++)
            {
                float y = 0.06f + k * (h - 0.1f) / 4f;
                s.Solid.Box(new Vector3(0, y, 0), new Vector3(w, 0.035f, d), Steel, 0.006f);
                if (k == 4)
                    break;
                for (float x = -w * 0.5f + 0.08f; x < w * 0.5f - 0.2f;)
                {
                    float bw = s.Rand(0.05f, 0.26f), bh = s.Rand(0.14f, 0.36f);
                    if (s.Rng.Next(6) > 0)
                    {
                        var c = bw < 0.1f ? Color.HSVToRGB(s.Rand(0f, 1f), 0.4f, 0.3f) : s.Rng.Next(2) == 0 ? Board * s.Rand(0.8f, 1.3f) : new Color(0.5f, 0.5f, 0.46f) * s.Rand(0.7f, 1.1f);
                        s.Solid.Box(new Vector3(x + bw * 0.5f, y + 0.02f + bh * 0.5f, 0), new Vector3(bw - 0.012f, bh, d * 0.75f), c, 0.008f);
                    }
                    x += bw;
                }
            }
        }

        /// <summary>The bath: a steel table with a drain and a lamp arm.</summary>
        static void Slab(SetStage s, SetStage.Box b)
        {
            At(s, b);
            float w = b.Size.x, h = b.Size.y, d = b.Size.z;
            s.Solid.Box(new Vector3(0, h - 0.04f, 0), new Vector3(w, 0.08f, d), Steel * 1.4f, 0.02f);
            s.Solid.Box(new Vector3(0, h + 0.002f, 0), new Vector3(w - 0.16f, 0.006f, d - 0.16f), Steel * 0.9f, 0f);
            foreach (float x in new[] { -0.3f, 0.3f })
                s.Solid.Box(new Vector3(x * w, (h - 0.08f) * 0.5f, 0), new Vector3(0.34f, h - 0.08f, d * 0.6f), Steel * 0.8f, 0.03f);
            s.Solid.Box(new Vector3(w * 0.4f, h + 0.01f, 0), new Vector3(0.1f, 0.01f, 0.1f), Dark, 0f);
        }

        /// <summary>The cupboard: a fuse cabinet, bolted to the wall.</summary>
        static void Cabinet(SetStage s, SetStage.Box b)
        {
            At(s, b);
            float w = b.Size.x, h = b.Size.y, d = b.Size.z;
            s.Solid.Box(new Vector3(0, h * 0.5f, 0), new Vector3(w, h, d), new Color(0.46f, 0.45f, 0.38f), 0.02f);
            foreach (float e in new[] { -1f, 1f })   // (whichever long face looks into the room)
            {
                s.Solid.Box(new Vector3(e * (w * 0.5f), h * 0.52f, 0), new Vector3(0.02f, h * 0.88f, d * 0.9f), new Color(0.52f, 0.51f, 0.44f), 0.004f);
                s.Solid.Box(new Vector3(e * (w * 0.5f + 0.008f), h * 0.74f, 0), new Vector3(0.01f, 0.26f, 0.3f), Yellow, 0f, Quaternion.Euler(45f, 0, 0));
                s.Solid.Box(new Vector3(e * (w * 0.5f + 0.012f), h * 0.74f, 0), new Vector3(0.01f, 0.18f, 0.035f), Dark, 0f, Quaternion.Euler(14f, 0, 0));
            }
            s.Solid.Bar(new Vector3(0, h, 0.2f), new Vector3(0, h + 2.4f, 0.2f), 0.06f, Steel);
            s.Solid.Bar(new Vector3(0, h, -0.2f), new Vector3(0, h + 2.4f, -0.2f), 0.06f, Steel);
        }

        /// <summary>A counter: drawers under a steel top.</summary>
        static void Bench(SetStage s, SetStage.Box b)
        {
            At(s, b);
            float w = b.Size.x, h = b.Size.y, d = b.Size.z;
            s.Solid.Box(new Vector3(0, (h - 0.05f) * 0.5f, 0.02f), new Vector3(w - 0.04f, h - 0.05f, d - 0.06f), new Color(0.24f, 0.29f, 0.30f), 0.01f);
            s.Solid.Box(new Vector3(0, h - 0.025f, 0), new Vector3(w, 0.05f, d), Steel * 1.3f, 0.012f);
            int n = Mathf.Max(2, Mathf.RoundToInt(w / 0.55f));
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 3; k++)
                {
                    var c = new Vector3((i + 0.5f - n * 0.5f) * (w - 0.06f) / n, 0.18f + k * 0.26f, -d * 0.5f + 0.045f);
                    s.Solid.Box(c, new Vector3((w - 0.06f) / n - 0.025f, 0.235f, 0.02f), new Color(0.30f, 0.36f, 0.37f), 0.005f);
                    s.Solid.Box(c + new Vector3(0, 0.05f, -0.018f), new Vector3(0.14f, 0.018f, 0.018f), Steel * 1.4f, 0f);
                }
        }

        /// <summary>A steel table with a shelf under it.</summary>
        static void Table(SetStage s, SetStage.Box b)
        {
            At(s, b);
            float w = b.Size.x, h = b.Size.y, d = b.Size.z;
            s.Solid.Box(new Vector3(0, h - 0.03f, 0), new Vector3(w, 0.06f, d), Board * 1.3f, 0.012f);
            s.Solid.Box(new Vector3(0, h - 0.075f, 0), new Vector3(w - 0.04f, 0.04f, d - 0.04f), Steel * 0.8f, 0f);
            s.Solid.Box(new Vector3(0, h * 0.24f, 0), new Vector3(w - 0.08f, 0.03f, d - 0.08f), Steel * 0.7f, 0f);
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
                s.Solid.Box(new Vector3(x * (w * 0.5f - 0.05f), (h - 0.05f) * 0.5f, z * (d * 0.5f - 0.05f)), new Vector3(0.06f, h - 0.05f, 0.06f), Steel * 0.8f, 0.008f);
        }

        /// <summary>The sofa: a long bench of the custody room, three leather seats.</summary>
        static void Couch(SetStage s, SetStage.Box b)
        {
            At(s, b);
            float w = b.Size.x, h = b.Size.y, d = b.Size.z;
            var hide = new Color(0.12f, 0.17f, 0.20f);
            s.Solid.Box(new Vector3(0, 0.22f, 0), new Vector3(w, 0.28f, d), Dark * 1.5f, 0.03f);
            for (int i = 0; i < 3; i++)
            {
                s.Solid.Box(new Vector3((i - 1) * (w - 0.3f) / 3f, 0.44f, 0.08f), new Vector3((w - 0.36f) / 3f, 0.18f, d - 0.26f), hide * 1.4f, 0.05f);
                s.Solid.Box(new Vector3((i - 1) * (w - 0.3f) / 3f, 0.68f, -d * 0.5f + 0.17f), new Vector3((w - 0.36f) / 3f, h - 0.46f, 0.22f), hide * 1.25f, 0.06f, Quaternion.Euler(-7f, 0, 0));
            }
            foreach (float e in new[] { -1f, 1f })
                s.Solid.Box(new Vector3(e * (w * 0.5f - 0.08f), 0.42f, 0), new Vector3(0.16f, 0.56f, d), hide, 0.05f);
        }

        /// <summary>The impounded car, a clamp on its wheel.</summary>
        static void Impounded(SetStage s, SetStage.Box b)
        {
            At(s, b);
            var g = s.Model("kart/car/sedan", b.Foot, b.Rot.eulerAngles.y, b.Size, true);
            if (g == null)
                s.Solid.Wreck(Vector3.zero, b.Size, 0f, new Color(0.35f, 0.08f, 0.07f), s.Rng, 0.004f, true);
            foreach (float e in new[] { -1f, 1f })
                s.Solid.Box(new Vector3(b.Size.x * 0.5f - 0.02f, 0.3f, b.Size.z * 0.3f), new Vector3(0.09f, 0.5f, 0.11f), Yellow, 0.02f, Quaternion.Euler(e * 45f, 0, 0));
        }
    }
}
