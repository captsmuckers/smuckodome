using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>CLUB: a night club's floor: dark walls with neon, booths, a long bar, light bars overhead.</summary>
    public static class Club
    {
        public static readonly SetLight Night = new SetLight
        {
            Sky = new Rgba(0.07f, 0.05f, 0.10f), Fog = new Rgba(0.07f, 0.05f, 0.10f), FogFrom = 30, FogTo = 120, Shade = new Rgba(0.60f, 0.54f, 0.72f),
            Sun = 1.9, SunColor = new Rgba(1f, 0.90f, 0.86f), SunRot = new Vector3(-66f, 25f, 0f), Exposure = 0.35f,
        };
        public static readonly Color[] Neon = { new Color(1f, 0.10f, 0.45f), new Color(0.10f, 0.75f, 1f), new Color(1f, 0.55f, 0.12f), new Color(0.55f, 0.2f, 1f) };
        static readonly Color Dark = new Color(0.10f, 0.08f, 0.12f), Brass = new Color(0.75f, 0.52f, 0.2f), Hide = new Color(0.36f, 0.05f, 0.08f);

        static SetStage.Style Floor => new SetStage.Style { Ground = "set/tiles", Tile = 4.8f, Tint = new Color(0.20f, 0.18f, 0.23f), Lift = 0.6f, Wall = Walls.Banquette, Green = (s, b) => Column(s, b) };

        /// <summary>Something solid that was a trunk or a bush: a dark column (or a stool, if low) with brass on it.</summary>
        static void Column(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            s.Taken.Add(b);
            s.Solid.M = Matrix4x4.TRS(b.Foot, b.Rot, Vector3.one);
            float r = Mathf.Min(b.Size.x, b.Size.z) * 0.5f, h = b.Size.y;
            var top = h < 1.3f ? Hide : Dark * 1.6f;
            s.Solid.Turn(Vector3.zero, new[] { (r, 0f, Brass), (r, 0.08f, Brass), (r * 0.94f, 0.1f, Dark * 1.6f), (r * 0.94f, h - 0.16f, Dark * 1.6f), (r, h - 0.14f, Brass), (r, h - 0.08f, Brass), (r, h - 0.06f, top), (r * 0.9f, h, top), (0f, h, top) }, 20);
        }

        /// <summary>The room round a floor hx by hz.</summary>
        public static void Room(SetStage s, float hx, float hz, float y = -0.05f)
        {
            s.Floor("set/tiles", 4.8f, new Color(0.14f, 0.12f, 0.16f), y, 70f);
            float wx = hx + 9f, wz = hz + 9f;
            const float high = 8.5f;
            s.Ring(Vector3.zero, wx, wz, 4f, (p, yaw, i) =>
            {
                var q = Quaternion.Euler(0, yaw, 0);
                s.Solid.M = Matrix4x4.TRS(p, q, Vector3.one);
                s.Solid.Box(new Vector3(0, high * 0.5f, -0.2f), new Vector3(4.6f, high, 0.3f), Dark, 0.04f);
                s.Solid.Box(new Vector3(0, 1.1f, 0), new Vector3(4.6f, 2.2f, 0.14f), Dark * 1.5f, 0.03f);
                s.Solid.Box(new Vector3(0, 2.25f, 0.03f), new Vector3(4.6f, 0.07f, 0.18f), Brass, 0.02f);
                s.Glow.M = s.Solid.M;
                var c = Neon[(i / 2) % 4] * 2.4f;
                switch (i % 4)
                {
                    case 0:   // a booth, a lamp over its table
                        s.Solid.Box(new Vector3(0, 0.45f, 0.9f), new Vector3(3.2f, 0.5f, 0.7f), Hide, 0.1f);
                        s.Solid.Box(new Vector3(0, 1.05f, 0.45f), new Vector3(3.2f, 0.9f, 0.28f), Hide * 1.1f, 0.1f);
                        s.Solid.Turn(new Vector3(0, 0, 2.0f), new[] { (0.3f, 0f, Dark), (0.06f, 0.06f, Brass), (0.06f, 0.72f, Brass), (0.6f, 0.74f, Dark * 1.6f), (0.62f, 0.8f, Dark * 1.6f), (0f, 0.8f, Dark * 1.6f) }, 14);
                        s.Glow.Box(new Vector3(0, 2.0f, 2.0f), new Vector3(0.3f, 0.16f, 0.3f), new Color(2.4f, 1.3f, 0.5f), 0f);
                        s.Solid.Bar(new Vector3(0, 2.1f, 2.0f), new Vector3(0, high, 2.0f), 0.025f, Dark);
                        break;
                    case 1:   // chevrons
                        for (int k = 0; k < 3; k++)
                            foreach (float sx in new[] { -1f, 1f })
                                s.Glow.Box(new Vector3(sx * 0.62f, 3.6f + k * 0.75f, 0.02f), new Vector3(1.4f, 0.07f, 0.07f), c, 0f, Quaternion.Euler(0, 0, sx * -32f));
                        break;
                    case 2:   // shelves of bottles, lit from under
                        for (int k = 0; k < 4; k++)
                        {
                            s.Solid.Box(new Vector3(0, 2.7f + k * 0.62f, 0.12f), new Vector3(3.4f, 0.05f, 0.34f), Dark * 1.8f, 0.01f);
                            s.Glow.Box(new Vector3(0, 2.735f + k * 0.62f, 0.02f), new Vector3(3.3f, 0.02f, 0.04f), new Color(2.2f, 1.2f, 0.45f), 0f);
                            for (int j = 0; j < 15; j++)
                            {
                                var g = new[] { new Color(0.12f, 0.35f, 0.16f), new Color(0.5f, 0.24f, 0.05f), new Color(0.45f, 0.5f, 0.52f), new Color(0.4f, 0.06f, 0.05f) }[s.Rng.Next(4)];
                                float r = s.Rand(0.035f, 0.055f), bh = s.Rand(0.26f, 0.4f);
                                s.Solid.Turn(new Vector3(-1.55f + j * 0.22f, 2.73f + k * 0.62f, 0.14f), new[] { (r, 0f, g), (r, bh * 0.62f, g), (r * 0.35f, bh * 0.78f, g), (r * 0.35f, bh, g * 0.6f), (0f, bh, g * 0.6f) }, 7);
                            }
                        }
                        break;
                    default:   // rings
                        for (int k = 0; k < 2; k++)
                        {
                            float r = 1.3f - k * 0.45f;
                            for (int j = 0; j < 20; j++)
                            {
                                float a = j * 18f;
                                s.Glow.Box(new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * r, 4.7f + Mathf.Sin(a * Mathf.Deg2Rad) * r, 0.02f), new Vector3(0.07f, r * 0.33f, 0.07f), k == 0 ? c : Neon[(i / 2 + 1) % 4] * 2.2f, 0f, Quaternion.Euler(0, 0, a));
                            }
                        }
                        break;
                }
            });
            s.Ceiling(high + 0.4f, 60f, "set/concrete", new Color(0.24f, 0.2f, 0.28f));
            // light bars on a truss over the room's edges, their beams on the walls: none over the play
            s.Ring(Vector3.zero, hx + 4f, hz + 4f, 6f, (p, yaw, i) =>
            {
                var c = Neon[i % 4];
                var at = p + Vector3.up * (high - 0.6f);
                s.Solid.M = Matrix4x4.identity;
                s.Solid.Box(at, new Vector3(0.36f, 0.42f, 0.36f), Dark, 0.06f);
                var to = Quaternion.Euler(0, yaw + 180f, 0) * new Vector3(s.Rand(-0.5f, 0.5f), -1.5f, 1f);
                s.Lamp(at + to.normalized * 0.24f, new Vector3(0.24f, 0.24f, 0.03f), c * 3f, Quaternion.LookRotation(to));
                s.Cone(at + to.normalized * 0.26f, to, 0.14f, 1.5f, 8f, c, 0.10f);
            });
            s.Solid.M = Matrix4x4.identity;
            foreach (float e in new[] { -1f, 1f })
                foreach (float o in new[] { -0.3f, 0.3f })
                {
                    s.Solid.Bar(new Vector3(-wx, high - 0.3f + o * 0.4f, e * (hz + 4f) + o), new Vector3(wx, high - 0.3f + o * 0.4f, e * (hz + 4f) + o), 0.07f, Dark * 2f);
                    s.Solid.Bar(new Vector3(e * (hx + 4f) + o, high - 0.3f + o * 0.4f, -wz), new Vector3(e * (hx + 4f) + o, high - 0.3f + o * 0.4f, wz), 0.07f, Dark * 2f);
                }
        }

        public static void LawnChairs(SetStage s)
        {
            foreach (var b in s.Of(new Color(0.6f, 0.55f, 0.5f)))   // (the patio: the dance floor)
            {
                s.Taken.Add(b);
                SetStage.Skin(b, "set/planks", 2f, new Color(2.0f, 1.7f, 1.5f));
            }
            s.Common(Floor);
            float y = 0.045f;
            foreach (float e in new[] { -1f, 1f })
            {
                s.Lamp(new Vector3(0, y, e * 6.05f), new Vector3(12.2f, 0.03f, 0.08f), Neon[1] * 2.6f);
                s.Lamp(new Vector3(e * 6.05f, y, 0), new Vector3(0.08f, 0.03f, 12.2f), Neon[1] * 2.6f);
            }
            Room(s, 9f, 9f);
        }

        public static void PatioPanic(SetStage s)
        {
            foreach (var b in s.Of(new Color(0.55f, 0.8f, 0.9f)))   // (the pool: a dark basin)
            {
                s.Taken.Add(b);
                SetStage.Skin(b, "set/tiles", 2.4f, new Color(0.10f, 0.16f, 0.22f));
            }
            foreach (var b in s.Of(new Color(0.85f, 0.82f, 0.75f)))   // (its rim)
            {
                s.Taken.Add(b);
                SetStage.Skin(b, "set/plate", 1f, new Color(0.8f, 0.8f, 0.85f));
            }
            foreach (var b in s.Boxes)   // (trunks and rocks round the pool)
                if (b.Name == "cyl" && !s.Taken.Contains(b) && b.Size.x > 0.3f && b.Color.a > 0.9f && b.Go.GetComponent<Collider>() != null)
                    Column(s, b);
            s.Common(Floor);
            foreach (float e in new[] { -1f, 1f })
            {
                s.Lamp(new Vector3(0, 0.035f, e * 9.72f), new Vector3(19.5f, 0.04f, 0.1f), Neon[0] * 2.8f);
                s.Lamp(new Vector3(e * 9.72f, 0.035f, 0), new Vector3(0.1f, 0.04f, 19.5f), Neon[0] * 2.8f);
            }
            Room(s, 16f, 16f, -0.02f);
        }

        public static void BucketBrigade(SetStage s)
        {
            s.Common(Floor);
            s.Edge(12.8f, 7.8f, 0.02f, Neon[1] * 2f);
            Room(s, 13f, 8f, -0.02f);
        }

        public static void CookoutLine(SetStage s)
        {
            s.Common(new SetStage.Style { Ground = "set/tiles", Tile = 2.4f, Tint = new Color(0.52f, 0.50f, 0.48f), Lift = 0.75f, Wall = Walls.Banquette });
            s.Edge(14.8f, 9.8f, 0.02f, Neon[2] * 2f);
            Room(s, 15f, 10f);
        }

        public static void BigRick(SetStage s)
        {
            s.Common(new SetStage.Style { Ground = "set/dirt", Tile = 4f, Tint = new Color(0.85f, 0.8f, 0.78f), Wall = Walls.Boards });
            s.Edge(21.7f, 16.7f, 0.03f, Neon[2] * 2f);
            s.Wear(20f, 15f, 0f, true, new Color(0.05f, 0.04f, 0.035f, 0.5f));
            for (int k = 0; k < 2; k++)   // (the ring people have fought in here before, sawdust thrown over what they left)
                for (int i = 0; i < 40; i++)
                {
                    float a0 = i * 9f * Mathf.Deg2Rad, a1 = (i + 1) * 9f * Mathf.Deg2Rad, r = k == 0 ? 7.5f : 7.1f;
                    s.Line("ring paint", new Color(0.75f, 0.7f, 0.6f), new Vector3(Mathf.Cos(a0) * r, 0.014f, -7f + Mathf.Sin(a0) * r), new Vector3(Mathf.Cos(a1) * r, 0.014f, -7f + Mathf.Sin(a1) * r), k == 0 ? 0.22f : 0.08f);
                }
            for (int i = 0; i < 12; i++)
                s.Stain("sawdust", new Color(0.55f, 0.42f, 0.25f, 0.55f), new Vector3(s.Rand(-9f, 9f), 0.011f, -7f + s.Rand(-7f, 7f)), s.Rand(1.6f, 3.6f), 0.1f);
            Room(s, 22f, 17f);
        }
    }
}
