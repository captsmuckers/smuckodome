using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>PARKING GARAGE: a concrete deck at night, painted bays, strip lights, a wet floor, the town beyond the parapet.</summary>
    public static partial class ParkingGarage
    {
        public static readonly SetLight Strip = new SetLight
        {
            Sky = new Rgba(0.12f, 0.14f, 0.22f), Fog = new Rgba(0.09f, 0.10f, 0.13f), FogFrom = 35, FogTo = 170, Shade = new Rgba(0.72f, 0.76f, 0.80f),
            Sun = 2.1, SunColor = new Rgba(0.93f, 1f, 0.97f), SunRot = new Vector3(-72f, 20f, 0f), Exposure = 0.5f,
        };
        static readonly Color Conc = new Color(0.62f, 0.62f, 0.61f), Yellow = new Color(0.85f, 0.62f, 0.08f), Black = new Color(0.03f, 0.03f, 0.035f),
            Tube = new Color(2.6f, 3.0f, 2.8f), Paint = new Color(0.86f, 0.86f, 0.82f), Pipe = new Color(0.45f, 0.14f, 0.11f), Duct = new Color(0.45f, 0.46f, 0.47f);
        const float Roof = 7.2f;

        /// <summary>A pillar with a striped foot and a bolted head.</summary>
        static void Pillar(SetStage s, Vector3 foot, float high)
        {
            s.Solid.M = Matrix4x4.identity;
            s.Solid.Box(foot + Vector3.up * high * 0.5f, new Vector3(0.7f, high, 0.7f), Conc * 0.62f, 0.05f);
            for (int i = 0; i < 4; i++)
                s.Solid.Box(foot + Vector3.up * (0.2f + i * 0.3f), new Vector3(0.74f, 0.3f, 0.74f), i % 2 == 0 ? Black : Yellow * 0.85f, 0.05f);
            s.Solid.Box(foot + Vector3.up * (high - 0.35f), new Vector3(1.25f, 0.7f, 1.25f), Conc * 0.55f, 0.12f);
        }

        /// <summary>A strip light under the ceiling: its tray, two tubes, a little air under it.</summary>
        static void StripLight(SetStage s, Vector3 at, float len, bool alongX, bool dead)
        {
            var q = Quaternion.Euler(0, alongX ? 90f : 0f, 0);
            s.Solid.M = Matrix4x4.identity;
            s.Solid.Box(at, new Vector3(0.42f, 0.09f, len), Duct, 0.02f, q);
            foreach (float x in new[] { -0.1f, 0.1f })
                s.Lamp(at + q * new Vector3(x, -0.07f, 0), new Vector3(0.05f, 0.05f, len - 0.15f), dead ? Tube * 0.06f : Tube, q);
        }

        static void Car(SetStage s, Vector3 at, float yaw, bool near)
        {
            if (!near)   // (the far rows: one mesh together)
            {
                s.Solid.M = Matrix4x4.identity;
                s.Solid.Wreck(at, new Vector3(1.85f, 1.45f, 4.4f), yaw, Scrapyard.Paints[s.Rng.Next(Scrapyard.Paints.Length)], s.Rng, 0.008f, true);
                return;
            }
            var names = new[] { "sentai/car_a", "sentai/car_b", "sentai/car_c", "kart/car/sedan", "kart/car/suv", "kart/car/van", "kart/car/hatchback-sports" };
            if (s.Model(names[s.Rng.Next(names.Length)], at, yaw, new Vector3(2.1f, 0, 0)) is GameObject g)
            {
                // (as they come they're toys fresh from the box, louder than the game in front of them: dust, soot, no wax)
                float k = 0.24f + 0.1f * (Mathf.Abs(at.x * 7.3f + at.z * 3.1f) % 1f);
                Scrapyard.Dirty(g, new Color(k * 1.08f, k * 0.98f, k * 0.86f), 0.1f);
                return;
            }
            s.Solid.M = Matrix4x4.identity;
            s.Solid.Wreck(at, new Vector3(1.8f, 1.4f, 4.3f), yaw, Scrapyard.Paints[s.Rng.Next(Scrapyard.Paints.Length)], s.Rng, 0.01f, true);
        }

        // ---------------------------------------------------------------- Driveway Hockey: the rink is four rows of bays between two stair blocks

        public static void Hockey(SetStage s)
        {
            const float HX = 13f, HZ = 7.5f, GW = 5f, GH = 2.4f, Lane = 3.8f;
            var team = new Color[2];
            foreach (var b in s.Boxes)
            {
                float side = Mathf.Sign(b.At.x);
                switch (b.Name)
                {
                    case "grass": SetStage.Skin(b, "set/concrete", 4f, Conc * 1.7f); break;
                    case "driveway": SetStage.Skin(b, "set/concrete", 4f, Conc * 2f); break;
                    case "half0":
                    case "half1":
                    {
                        // (the team's half: old floor paint, quieter than the players and the can)
                        Color.RGBToHSV(b.Color, out float h, out float sat, out float v);
                        SetStage.Skin(b, "set/concrete", 4f, Color.HSVToRGB(h, 0.55f, 1f) * 1.35f);
                        team[b.At.x < 0 ? 0 : 1] = Color.HSVToRGB(h, 0.85f, 0.9f);
                        break;
                    }
                    case "goal_line0": case "goal_line1": case "centre_line": SetStage.Hide(b); break;
                    case "garys_drive": case "street": SetStage.Skin(b, "set/asphalt", 3f, new Color(0.45f, 0.45f, 0.48f)); break;
                    case "fence": Barrier(s, b); break;
                    case "house": case "garage_top": case "house_back": case "front": case "lintel": case "garage_side": case "garage_back": SetStage.Skin(b, "set/concrete", 3f, Conc * 2.3f); break;   // (the roller door and the bay's cheeks: HockeyLooks)
                    case "garys_house": SetStage.Skin(b, "set/concrete", 3f, Conc * 2f); break;
                }
            }
            for (int t = 0; t < 2; t++)
            {
                float sd = t == 0 ? -1f : 1f;
                var c = team[t];
                // the goal: its frame shines in the team's colour, a painted band runs along the block over it
                float x = sd * (HX - 0.03f);
                foreach (float z in new[] { -1f, 1f })
                    s.Lamp(new Vector3(x, GH * 0.5f, z * (GW * 0.5f + 0.06f)), new Vector3(0.07f, GH, 0.12f), c * 2.4f);
                s.Lamp(new Vector3(x, GH + 0.06f, 0), new Vector3(0.07f, 0.12f, GW + 0.24f), c * 2.4f);
                s.Solid.M = Matrix4x4.identity;
                s.Solid.Box(new Vector3(x, 3.5f, 0), new Vector3(0.04f, 0.8f, HZ * 2f), c * 0.55f, 0.01f);
                foreach (float z in new[] { -1f, 1f })
                    for (int i = 0; i < 9; i++)
                        s.Solid.Box(new Vector3(x, 0.24f, z * (GW * 0.5f + 0.72f + i * 0.52f)), new Vector3(0.05f, 0.3f, 0.52f), i % 2 == 0 ? Yellow * 0.8f : Black, 0.012f);
                s.Point(new Vector3(sd * (HX + 1.3f), 1.5f, 0), c, 7f, 2.5f);
            }
            // paint on the floor
            const float y = 0.057f;
            s.Line("white paint", Paint, new Vector3(0, y, -HZ), new Vector3(0, y, HZ), 0.18f);
            foreach (float sx in new[] { -1f, 1f })
            {
                s.Line("white paint", Paint, new Vector3(sx * (HX - 0.1f), y, -HZ), new Vector3(sx * (HX - 0.1f), y, HZ), 0.14f);
                foreach (float sz in new[] { -1f, 1f })   // (the edge along the barriers)
                    s.Line("yellow paint", Yellow, new Vector3(sx * (Lane * 0.5f), y, sz * (HZ - 0.12f)), new Vector3(sx * HX, y, sz * (HZ - 0.12f)), 0.12f);
                // the crease before the goal
                float cx = sx * (HX - 2.6f);
                s.Line("white paint", Paint, new Vector3(cx, y, -GW * 0.5f - 0.6f), new Vector3(cx, y, GW * 0.5f + 0.6f), 0.1f);
                foreach (float sz in new[] { -1f, 1f })
                    s.Line("white paint", Paint, new Vector3(cx, y, sz * (GW * 0.5f + 0.6f)), new Vector3(sx * HX, y, sz * (GW * 0.5f + 0.6f)), 0.1f);
            }
            for (int i = 0; i < 24; i++)   // (the face-off ring)
            {
                float a = i * 15f * Mathf.Deg2Rad, b = (i + 1) * 15f * Mathf.Deg2Rad;
                s.Line("white paint", Paint, new Vector3(Mathf.Cos(a) * 1.8f, y, Mathf.Sin(a) * 1.8f), new Vector3(Mathf.Cos(b) * 1.8f, y, Mathf.Sin(b) * 1.8f), 0.1f);
            }
            for (int i = 0; i < 9; i++)
                s.Stain("grime", new Color(0.05f, 0.05f, 0.055f, 0.35f), new Vector3(s.Rand(-12f, 12f), y + 0.002f, s.Rand(-6.5f, 6.5f)), s.Rand(1.5f, 4f), 0.35f);
            // (water lies outside the rink only: inside, a dark patch would pass for the oil)
            for (int i = 0; i < 16; i++)
            {
                float px = s.Rand(-34f, 34f), pz = (s.Rng.Next(2) * 2 - 1) * s.Rand(11f, 30f);
                s.Puddle(new Vector3(px, 0.034f, pz), s.Rand(2.5f, 6f));
            }
            // bays with parked cars on both long sides, a lane between
            foreach (float sz in new[] { -1f, 1f })
                foreach (float row in new[] { 17f, 29f })
                    for (int i = -12; i <= 12; i++)
                    {
                        float bx = i * 2.7f;
                        s.Line("white paint", Paint * 0.85f, new Vector3(bx, 0.036f, sz * row), new Vector3(bx, 0.036f, sz * (row + 5.2f)), 0.11f);
                        bool lane = Mathf.Abs(bx + 1.35f) < 7f && sz < 0f && row < 20f;   // (Gary's block stands there)
                        if (!lane && s.Rng.Next(100) < 52 && i < 12)
                            Car(s, new Vector3(bx + 1.35f, 0.03f, sz * (row + 2.6f)), s.Rng.Next(2) * 180f + s.Rand(-3f, 3f), row < 20f && Mathf.Abs(bx) < 20f && s.Rng.Next(2) == 0);
                    }
            // the deck over it: pillars, beams, the ceiling (seen from below only), strip lights, pipes
            foreach (float px in new[] { -32.4f, -21.6f, -10.8f, 0f, 10.8f, 21.6f, 32.4f })
            {
                foreach (float pz in new[] { -34f, -23f, -11.2f, 11.2f, 23f, 34f })
                    if (!(Mathf.Abs(px) < 1f && Mathf.Abs(pz) < 24f))   // (the car's lane)
                        Pillar(s, new Vector3(px, 0, pz), Roof);
                s.Solid.M = Matrix4x4.identity;
                s.Solid.Box(new Vector3(px, Roof - 0.05f, 0), new Vector3(0.6f, 0.7f, 80f), Conc * 0.8f, 0.04f);
            }
            var ceil = new SetMesh();
            ceil.Quad(new Vector3(-40, Roof + 0.3f, -40), new Vector3(40, Roof + 0.3f, -40), new Vector3(40, Roof + 0.3f, 40), new Vector3(-40, Roof + 0.3f, 40), Vector3.down, Color.white, Vector2.zero, new Vector2(20, 20));
            ceil.Done(s.Root, "set ceiling", Dress.Surface("set/concrete") is Material cm ? Tinted(cm, Conc * 1.3f) : Mats.Shared(Conc * 0.4f), false);
            foreach (float lz in new[] { -27f, -15f, -5f, 5f, 15f, 27f })
                foreach (float lx in new[] { -27f, -16.2f, -5.4f, 5.4f, 16.2f, 27f })
                    StripLight(s, new Vector3(lx, Roof - 0.42f, lz), 4.6f, true, s.Rng.Next(9) == 0 && Mathf.Abs(lz) > 10f);
            s.Solid.M = Matrix4x4.identity;
            foreach (float pz in new[] { -9.6f, 9.4f, 20f })
            {
                s.Solid.Bar(new Vector3(-40, Roof - 0.75f, pz), new Vector3(40, Roof - 0.75f, pz), 0.16f, Pipe, 0.05f);
                s.Solid.Bar(new Vector3(-40, Roof - 0.7f, pz + 0.35f), new Vector3(40, Roof - 0.7f, pz + 0.35f), 0.09f, Duct, 0.02f);
            }
            s.Solid.Box(new Vector3(0, Roof - 0.85f, -18.5f), new Vector3(80f, 0.6f, 0.9f), Duct * 0.9f, 0.05f);
            // the parapet at the deck's edge, open above it to the town
            foreach (float e in new[] { -1f, 1f })
            {
                s.Solid.Box(new Vector3(0, 0.55f, e * 39.6f), new Vector3(80f, 1.1f, 0.4f), Conc * 0.55f, 0.05f);
                s.Solid.Box(new Vector3(e * 39.6f, 0.55f, 0), new Vector3(0.4f, 1.1f, 80f), Conc * 0.55f, 0.05f);
                s.Solid.Bar(new Vector3(-40, 1.35f, e * 39.6f), new Vector3(40, 1.35f, e * 39.6f), 0.07f, Yellow * 0.7f);
                s.Solid.Bar(new Vector3(e * 39.6f, 1.35f, -40), new Vector3(e * 39.6f, 1.35f, 40), 0.07f, Yellow * 0.7f);
            }
            // Gary's block: the lift, its door lit
            s.Lamp(new Vector3(0, 1.3f, -16.48f), new Vector3(2.4f, 2.5f, 0.02f), new Color(0.9f, 0.78f, 0.5f));
            s.Solid.Box(new Vector3(0, 1.25f, -16.45f), new Vector3(0.1f, 2.5f, 0.08f), Duct, 0.01f);
            foreach (float dx in new[] { -1f, 1f })
                s.Solid.Box(new Vector3(dx * 1.35f, 1.35f, -16.4f), new Vector3(0.3f, 2.7f, 0.2f), Yellow * 0.7f, 0.03f);
            s.Town(70f, 140f, 50, -22f, 26f, 58f, new Color(1.1f, 1.12f, 1.3f));
        }

        static Material Tinted(Material m, Color c)
        {
            var n = new Material(m);
            n.SetColor("_BaseColor", c * m.GetColor("_BaseColor"));
            return n;
        }

        /// <summary>The rink's boards: a row of concrete barriers, a striped top, as high as the fence was.</summary>
        static void Barrier(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            int n = Mathf.Max(1, Mathf.RoundToInt(b.Size.x / 2.2f));
            float w = b.Size.x / n, inner = -Mathf.Sign(b.At.z);
            for (int i = 0; i < n; i++)
            {
                var at = b.Foot + new Vector3((i + 0.5f - n * 0.5f) * w, 0, 0);
                s.Solid.M = Matrix4x4.identity;
                s.Solid.Box(at + new Vector3(0, 0.55f, 0), new Vector3(w - 0.04f, 1.1f, 0.18f), Conc * s.Rand(0.72f, 0.86f), 0.04f);
                s.Solid.Box(at + new Vector3(0, 0.12f, -inner * 0.18f), new Vector3(w - 0.04f, 0.24f, 0.5f), Conc * 0.6f, 0.05f);
                for (int k = 0; k < 6; k++)
                    s.Solid.Box(at + new Vector3((k - 2.5f) * w / 6f, 1.12f, 0), new Vector3(w / 6f, 0.16f, 0.2f), (k + i * 6) % 2 == 0 ? Yellow : Black, 0.02f);
            }
        }
    }
}
