using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>SCRAPYARD for the flat games.</summary>
    public static partial class Scrapyard
    {
        static SetStage.Style Ground => new SetStage.Style { Ground = "set/dirt", Tile = 4f, Tint = Mud * 0.95f, Wall = Walls.Sheet, Green = (s, b) => Post(s, b) };

        /// <summary>Something solid that was green: drums stacked in its place.</summary>
        static void Post(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            s.Solid.M = Matrix4x4.TRS(b.Foot, b.Rot, Vector3.one);
            int n = Mathf.Max(1, Mathf.RoundToInt(b.Size.y / 0.95f));
            for (int i = 0; i < n; i++)
                s.Solid.Drum(new Vector3(0, i * b.Size.y / n, 0), Mathf.Min(b.Size.x, b.Size.z) * 0.5f, b.Size.y / n, Paints[s.Rng.Next(Paints.Length)], s.Rng);
        }

        /// <summary>The yard round a field hx by hz, its middle at c.</summary>
        static void Yard(SetStage s, Vector3 c, float hx, float hz, bool main, float y = -0.05f, bool town = true)
        {
            if (main)
                s.Floor("set/dirt", 5f, Mud * 0.6f, y, 110f);
            for (int row = 0; row < 2; row++)
                s.Ring(c + Vector3.up * y, hx + 7f + row * 3.4f, hz + 7f + row * 3.4f, 4.9f, (p, yaw, i) => Pile(s, p, s.Rand(1.6f, 3.4f) + row * 2.6f, yaw + 90f, main && row == 0 && i % 3 == 0));
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    s.Flood(c + new Vector3(sx * (hx + 4.5f), y, sz * (hz + 4.5f)), 9.5f, c, Lamp, main && sx == sz ? 16f : 0f, 40f);
            if (!main)
                return;
            Crane(s, c + new Vector3(-hx - 13f, y, hz + 14f), 24f, c + new Vector3(2f, 15f, hz + 15f));
            for (int i = 0; i < 9; i++)
            {
                float a = s.Rand(0, Mathf.PI * 2f);
                s.Puddle(c + new Vector3(Mathf.Cos(a) * (hx + 3f), y + 0.012f, Mathf.Sin(a) * (hz + 3f)), s.Rand(1.5f, 3f));
            }
            if (town)
                s.Town(75f, 150f, 54, -2f, 14f, 34f, new Color(1.1f, 1.12f, 1.3f));
        }

        public static void Sprinkler(SetStage s)
        {
            foreach (var b in s.Boxes)
            {
                switch (b.Name)
                {
                    case "hub":   // (the machine the arm turns on)
                        SetStage.Hide(b);
                        s.Solid.M = Matrix4x4.identity;
                        float r = b.Size.x * 0.5f, h = b.Size.y * (b.Size.y < 1f ? 2f : 1f);
                        s.Solid.Turn(b.At - Vector3.up * 0.8f, new[] { (r, 0f, Hazard), (r, 0.3f, Hazard), (r, 0.3f, Black), (r, 0.5f, Black), (r * 0.94f, 0.55f, Rusty[2]), (r * 0.94f, 1.25f, Rusty[2]), (r, 1.3f, Steel), (r, 1.6f, Steel), (0f, 1.6f, Steel) }, 18);
                        s.Taken.Add(b);
                        break;
                    case "hub_base": SetStage.Paint(b, Steel); s.Taken.Add(b); break;
                    case "hub_head": SetStage.Paint(b, new Color(0.75f, 0.2f, 0.06f)); s.Taken.Add(b); break;
                    case "puddle":   // (slippery: oil, its rim painted so that it's seen in time)
                        SetStage.Hide(b);
                        s.Taken.Add(b);
                        var at = new Vector3(b.At.x, 0.05f, b.At.z);
                        float pr = b.Size.x * 0.5f;
                        s.Solid.M = Matrix4x4.identity;
                        s.Glow.M = Matrix4x4.identity;
                        var oil = s.Disc("oil pool", new Color(0.035f, 0.03f, 0.05f), 0.95f);
                        oil.M = Matrix4x4.identity;
                        oil.Turn(at, new[] { (pr, -0.03f, Color.white), (pr, 0f, Color.white), (0f, 0f, Color.white) }, 26);
                        s.Solid.Turn(at, new[] { (pr, 0f, Hazard), (pr, 0.012f, Hazard), (pr - 0.09f, 0.012f, Hazard) }, 26);
                        break;
                    case "porch": SetStage.Skin(b, "set/plate", 1.2f, new Color(0.7f, 0.68f, 0.66f)); s.Taken.Add(b); break;
                }
                if (b.Name.StartsWith("Cube", System.StringComparison.Ordinal) && b.Size.z < 0.2f && b.Size.y < 1f && b.Go.transform.parent.name.StartsWith("fence", System.StringComparison.Ordinal))
                {
                    s.Taken.Add(b);
                    Walls.Sheet(s, b);
                }
            }
            s.Common(Ground);
            for (int i = 0; i < 10; i++)
                s.Stain("mud", new Color(0.12f, 0.09f, 0.065f, 0.7f), new Vector3(s.Rand(-7f, 7f), 0.012f, s.Rand(-7f, 7f)), s.Rand(1.2f, 2.8f), 0.2f);
            Yard(s, Vector3.zero, 13f, 13f, true, -0.06f);
        }

        public static void Bumper(SetStage s)
        {
            s.Common(Ground);
            foreach (float x in new[] { 0f, 160f, -160f })
            {
                Yard(s, new Vector3(x, 0, 0), 15f, 15f, x == 0f, -0.06f, false);
                // (a town each, close: the first arena's alone had its houses standing in the other two, 160 m off)
                s.Town(52f, 68f, 40, -2f, 10f, 23f, new Color(1.1f, 1.12f, 1.3f), 0.8f, new Vector3(x, 0, 0));
            }
        }

        public static void Siege(SetStage s)
        {
            foreach (var b in s.Of(new Color(0.7f, 0.55f, 0.38f)))   // (the fence between the two)
            {
                s.Taken.Add(b);
                Walls.Sheet(s, b);
            }
            s.Common(Ground);
            Yard(s, Vector3.zero, 21f, 12f, true);
        }
    }
}
