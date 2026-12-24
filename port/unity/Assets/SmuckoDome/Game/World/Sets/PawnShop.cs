using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>PAWN SHOP (the game's id is yard_sale): show cases in the middle of the store, a caged counter behind, the three balls over it.</summary>
    public static class PawnShop
    {
        static readonly Color Wood = new Color(0.30f, 0.18f, 0.10f), Brass = new Color(0.76f, 0.54f, 0.2f), Dark = new Color(0.09f, 0.085f, 0.09f), Velvet = new Color(0.33f, 0.035f, 0.06f), Gold = new Color(2.6f, 1.6f, 0.35f);

        public static void Shop(SetStage s)
        {
            foreach (var b in s.Boxes)
            {
                if (b.Is(new Color(0.92f, 0.9f, 0.84f)) && b.Size.x > 2f)
                    Case(s, b);
                else if (b.Name == "cyl" && b.Size.y > 0.5f && b.At.magnitude < 1f)   // (the stand in the middle, for the best piece)
                {
                    s.Taken.Add(b);
                    SetStage.Hide(b);
                    float r = b.Size.x * 0.5f, h = b.Size.y;
                    s.Solid.M = Matrix4x4.TRS(b.Foot, Quaternion.identity, Vector3.one);
                    s.Solid.Turn(Vector3.zero, new[] { (r, 0f, Brass), (r, 0.06f, Brass), (r * 0.93f, 0.08f, Velvet), (r * 0.93f, h - 0.1f, Velvet), (r, h - 0.08f, Brass), (r, h - 0.01f, Brass), (r * 0.92f, h, Velvet * 1.3f), (0f, h, Velvet * 1.3f) }, 26);
                }
                else if (b.Name == "cyl" && b.At.magnitude < 1f)   // (the rug round it: a ring of light)
                {
                    s.Taken.Add(b);
                    SetStage.Hide(b);
                    s.Glow.M = Matrix4x4.identity;
                    float r = b.Size.x * 0.5f;
                    s.Glow.Turn(b.Foot, new[] { (r, 0f, Gold * 0.7f), (r, 0.03f, Gold * 0.7f), (r - 0.05f, 0.03f, Gold * 0.7f) }, 28);
                }
            }
            s.Common(new SetStage.Style { Ground = "set/planks", Tile = 2.2f, Tint = new Color(1.05f, 0.95f, 0.9f), Wall = Counter });
            Warehouse.Hall(s, 12.5f, 12.5f);
            // the pawnbroker's three balls, hung over each side of the shop
            foreach (float e in new[] { -1f, 1f })
                for (int k = 0; k < 2; k++)
                {
                    var c = k == 0 ? new Vector3(0, 5.4f, e * 14.5f) : new Vector3(e * 14.5f, 5.4f, 0);
                    var q = Quaternion.Euler(0, k == 0 ? 0f : 90f, 0);
                    s.Solid.M = Matrix4x4.TRS(c, q, Vector3.one);
                    s.Solid.Bar(new Vector3(-1.3f, 1.0f, 0), new Vector3(1.3f, 1.0f, 0), 0.09f, Brass);
                    s.Solid.Bar(new Vector3(0, 1.0f, 0), new Vector3(0, 4f, 0), 0.06f, Dark);
                    for (int i = 0; i < 3; i++)
                    {
                        var p = new Vector3((i - 1) * 0.95f, i == 1 ? -0.35f : 0.25f, 0);
                        s.Solid.Bar(p + Vector3.up * 0.4f, new Vector3(p.x, 1f, 0), 0.05f, Brass);
                        s.Glow.M = s.Solid.M;
                        s.Glow.Turn(p - Vector3.up * 0.42f, new[] { (0f, 0f, Gold), (0.22f, 0.06f, Gold), (0.37f, 0.21f, Gold), (0.42f, 0.42f, Gold), (0.37f, 0.63f, Gold), (0.22f, 0.78f, Gold), (0f, 0.84f, Gold) }, 20);
                    }
                }
        }

        /// <summary>A show case: a wooden foot, glass in front, a glowing shelf, a brass-edged top the goods stand on.</summary>
        static void Case(SetStage s, SetStage.Box b)
        {
            s.Taken.Add(b);
            SetStage.Hide(b);
            float w = b.Size.x, h = b.Size.y, d = b.Size.z;
            s.Solid.M = Matrix4x4.TRS(b.Foot, b.Rot, Vector3.one);
            s.Glow.M = s.Solid.M;
            s.Solid.Box(new Vector3(0, 0.13f, 0), new Vector3(w, 0.26f, d), Wood, 0.02f);
            s.Solid.Box(new Vector3(0, 0.45f, 0), new Vector3(w - 0.1f, 0.4f, d - 0.12f), Dark, 0f);
            s.Solid.Box(new Vector3(0, h - 0.045f, 0), new Vector3(w, 0.09f, d), Wood * 1.3f, 0.015f);
            s.Solid.Box(new Vector3(0, h - 0.003f, 0), new Vector3(w - 0.08f, 0.012f, d - 0.08f), Velvet, 0f);
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
                s.Solid.Box(new Vector3(x * (w * 0.5f - 0.025f), h * 0.5f, z * (d * 0.5f - 0.025f)), new Vector3(0.05f, h, 0.05f), Brass, 0.008f);
            foreach (float z in new[] { -1f, 1f })
            {
                s.Solid.Box(new Vector3(0, h - 0.09f, z * (d * 0.5f - 0.01f)), new Vector3(w, 0.025f, 0.03f), Brass, 0.005f);
                s.Glow.Box(new Vector3(0, h - 0.115f, z * (d * 0.5f - 0.045f)), new Vector3(w - 0.14f, 0.02f, 0.02f), new Color(2.6f, 1.9f, 1.0f), 0f);
                for (int i = 0; i < 9; i++)   // (rings, watches, knives behind the glass)
                {
                    var p = new Vector3((i - 4) * (w - 0.3f) / 8.6f, 0.3f + s.Rand(0f, 0.18f), z * (d * 0.5f - 0.055f));
                    var c = s.Rng.Next(3) == 0 ? new Color(0.62f, 0.64f, 0.68f) : new Color(0.85f, 0.6f, 0.18f);
                    s.Solid.Box(p, new Vector3(s.Rand(0.03f, 0.11f), s.Rand(0.03f, 0.1f), 0.012f), c, 0.004f, Quaternion.Euler(0, 0, s.Rand(-40f, 40f)));
                }
            }
        }

        /// <summary>The shop's edge: a low counter with a brass rail.</summary>
        static void Counter(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            var (len, h, d) = s.Along(b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.25f));
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f - n * 0.5f) * len / n;
                s.Solid.Box(new Vector3(x, (h - 0.14f) * 0.5f, 0), new Vector3(len / n - 0.012f, h - 0.14f, d), Wood * s.Rand(0.95f, 1.15f), 0.015f);
                foreach (float z in new[] { -1f, 1f })
                    s.Solid.Box(new Vector3(x, h * 0.46f, z * d * 0.5f), new Vector3(len / n - 0.26f, h * 0.5f, 0.025f), Wood * 1.45f, 0.012f);
            }
            s.Solid.Box(new Vector3(0, h - 0.1f, 0), new Vector3(len, 0.08f, d + 0.12f), Wood * 1.6f, 0.02f);
            s.Solid.Box(new Vector3(0, h - 0.02f, 0), new Vector3(len, 0.045f, 0.045f), Brass, 0.012f);
        }
    }
}
