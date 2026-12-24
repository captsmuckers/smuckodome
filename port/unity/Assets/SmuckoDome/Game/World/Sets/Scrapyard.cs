using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>SCRAPYARD: night, floodlights, walls of flattened cars, rusty sheet, mud, a magnet crane.</summary>
    public static partial class Scrapyard
    {
        public static readonly SetLight Night = new SetLight
        {
            Sky = new Rgba(0.15f, 0.16f, 0.22f), Fog = new Rgba(0.13f, 0.14f, 0.19f), FogFrom = 45, FogTo = 210, Shade = new Rgba(0.60f, 0.64f, 0.76f),
            Sun = 2.9, SunColor = new Rgba(1f, 0.93f, 0.80f), SunRot = new Vector3(-48f, 28f, 0f), Exposure = 0.3f,
        };

        public static readonly Color Mud = new Color(0.72f, 0.70f, 0.70f), Tar = new Color(0.52f, 0.52f, 0.54f), Lamp = new Color(1f, 0.90f, 0.68f);
        /// <summary>Old car paints: faded, none of them a team's.</summary>
        public static readonly Color[] Paints =
        {
            new Color(0.42f, 0.22f, 0.18f), new Color(0.29f, 0.37f, 0.38f), new Color(0.50f, 0.42f, 0.27f), new Color(0.55f, 0.54f, 0.50f), new Color(0.27f, 0.31f, 0.38f),
            new Color(0.35f, 0.37f, 0.29f), new Color(0.22f, 0.22f, 0.23f), new Color(0.40f, 0.29f, 0.21f),
        };
        public static readonly Color[] Rusty = { new Color(0.50f, 0.29f, 0.18f), new Color(0.50f, 0.50f, 0.49f), new Color(0.56f, 0.37f, 0.23f), new Color(0.42f, 0.44f, 0.46f), new Color(0.34f, 0.44f, 0.44f) };
        static readonly Color White = new Color(0.80f, 0.78f, 0.72f);
        static readonly Color Steel = new Color(0.24f, 0.24f, 0.26f);
        static readonly Color Hazard = new Color(0.86f, 0.60f, 0.06f), Black = new Color(0.03f, 0.03f, 0.035f);

        /// <summary>A pile of flattened cars from y0 up to about `to`, nose along yaw.</summary>
        public static void Pile(SetStage s, Vector3 at, float to, float yaw, bool real = false)
        {
            s.Solid.M = Matrix4x4.identity;
            for (float y = at.y; y < to;)
            {
                if (real && y == at.y && Real(s, at, yaw) is float up)   // (the lowest: a real car, not yet pressed)
                {
                    y += up;
                    continue;
                }
                float h = s.Rand(0.78f, 1.2f);
                var paint = Paints[s.Rng.Next(Paints.Length)];
                float age = s.Rand(0f, 1f);
                paint = age < 0.2f ? new Color(0.13f, 0.12f, 0.12f) : Color.Lerp(paint, new Color(0.3f, 0.19f, 0.13f), age * 0.5f) * s.Rand(0.95f, 1.6f);   // (burnt out, or rusted some way)
                s.Solid.Wreck(new Vector3(at.x + s.Rand(-0.3f, 0.3f), y, at.z + s.Rand(-0.35f, 0.35f)), new Vector3(s.Rand(1.7f, 2.0f), h, s.Rand(3.7f, 4.6f)), yaw + s.Rand(-11f, 11f) + (s.Rng.Next(2) * 180f), paint, s.Rng, s.Rand(0.06f, 0.15f), s.Rng.Next(3) == 0);
                y += h * 0.97f;
            }
        }

        static readonly string[] Cars = { "sentai/car_a", "sentai/car_b", "sentai/car_c", "kart/car/sedan", "kart/car/van", "kart/car/hatchback-sports", "kart/car/suv", "kart/car/taxi" };
        static MaterialPropertyBlock? _dirt;

        /// <summary>One of the packs' cars, roof pressed in a little, faded and rusted: how high it stands; null without the pack.</summary>
        static float? Real(SetStage s, Vector3 at, float yaw)
        {
            float h = s.Rand(1.1f, 1.45f);
            var g = s.Model(Cars[s.Rng.Next(Cars.Length)], at, yaw + s.Rand(-9f, 9f) + s.Rng.Next(2) * 180f, new Vector3(1.95f, h, s.Rand(4.0f, 4.5f)), true);
            if (g == null)
                return null;
            Dirty(g, Color.Lerp(new Color(0.62f, 0.5f, 0.42f), new Color(0.4f, 0.38f, 0.37f), s.Rand(0f, 1f)));
            return h * 0.97f;
        }

        /// <summary>A whole wreck left standing where a game has a car to hide behind: as wide, high and long as its collider, tilted with the ground.
        /// False without the pack.</summary>
        static bool Parked(SetStage s, SetStage.Box b)
        {
            var g = s.Model("kart/car/sedan", b.Foot, 180f, b.Size, true);
            if (g == null)
                return false;
            g.transform.rotation = b.Rot * Quaternion.Euler(0f, 180f, 0f);
            Dirty(g, new Color(0.74f, 0.6f, 0.52f));
            return true;
        }

        /// <summary>The model's own colours times c (smooth: how much shine is left; below 0, its own).</summary>
        internal static void Dirty(GameObject g, Color c, float smooth = -1f)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                _dirt ??= new MaterialPropertyBlock();
                _dirt.Clear();
                var m = r.sharedMaterial;
                if (m == null)
                    continue;
                foreach (var k in new[] { "_BaseColor", "baseColorFactor" })
                    if (m.HasProperty(k))
                        _dirt.SetColor(k, m.GetColor(k) * c);
                if (smooth >= 0f)
                    foreach (var k in new[] { "_Smoothness", "_GlossMapScale" })
                        if (m.HasProperty(k))
                            _dirt.SetFloat(k, smooth);
                r.SetPropertyBlock(_dirt);
            }
        }

        /// <summary>A magnet crane: a lattice mast with a long arm, a car hanging from it.</summary>
        public static void Crane(SetStage s, Vector3 foot, float high, Vector3 over)
        {
            var c = new Color(0.62f, 0.42f, 0.08f);
            var m = s.Solid;
            m.M = Matrix4x4.identity;
            void Lattice(Vector3 a, Vector3 b, float w, float step)
            {
                var q = Quaternion.LookRotation((b - a).normalized, Mathf.Abs((b - a).normalized.y) > 0.95f ? Vector3.right : Vector3.up);
                float len = Vector3.Distance(a, b);
                Vector3 P(int i, float z) => a + q * new Vector3((i == 0 || i == 3 ? -1 : 1) * w, (i < 2 ? -1 : 1) * w, z);
                for (int i = 0; i < 4; i++)
                {
                    m.Bar(P(i, 0), P(i, len), 0.16f, c);
                    for (float z = 0; z < len - 0.01f; z += step)
                        m.Bar(P(i, z), P((i + 1) % 4, Mathf.Min(len, z + step)), 0.08f, c);
                }
            }
            var top = foot + Vector3.up * high;
            var flat = new Vector3(over.x - foot.x, 0, over.z - foot.z);
            var dir = flat.normalized;
            Lattice(foot, top, 0.7f, 1.8f);
            Lattice(top - dir * 6f, top + flat + dir * 4f, 0.5f, 1.6f);
            m.Box(top - dir * 5.4f + Vector3.down * 1.1f, new Vector3(2.2f, 2.0f, 2.2f), new Color(0.2f, 0.2f, 0.21f), 0.08f);
            m.Box(top + dir * 1.6f + Vector3.down * 1.4f, new Vector3(1.8f, 1.7f, 1.8f), c, 0.1f);
            s.Lamp(top + dir * 2.52f + Vector3.down * 1.2f, new Vector3(1.2f, 0.7f, 0.05f), Lamp * 1.1f, Quaternion.LookRotation(dir));
            var hook = new Vector3(over.x, over.y, over.z);
            m.Bar(new Vector3(over.x, top.y - 0.5f, over.z), hook + Vector3.up * 1.4f, 0.07f, Black);
            m.Turn(hook + Vector3.up * 1.0f, new[] { (0f, 0f, Black), (1.0f, 0f, Black), (1.05f, 0.1f, c), (1.05f, 0.3f, c), (0.3f, 0.45f, c), (0f, 0.45f, c) }, 18);
            m.Wreck(hook + Vector3.down * 0.1f, new Vector3(1.8f, 1.1f, 4.2f), 35f, Paints[2], s.Rng, 0.1f);
            s.Lamp(top + flat + dir * 4f + Vector3.up * 0.8f, Vector3.one * 0.35f, new Color(4f, 0.25f, 0.15f));
        }

        // ---------------------------------------------------------------- Driveway Avalanche: a haul road down a hill of scrap

        public static void Avalanche(SetStage s)
        {
            var grass = new Rgba(0.36f, 0.62f, 0.28f);
            float slope = Mathf.Atan2(9f, 30f) * Mathf.Rad2Deg;
            var tilt = Quaternion.identity;
            Vector3 frameAt = SetStage.G(0, 4.5f, 0);
            foreach (var b in s.Boxes)
            {
                bool road = b.Size.y < 0.2f, big = b.Size.x > 14f;
                if (b.Name == "box" && b.Size.y > 2.9f && b.Size.y < 3.1f && b.Size.z > 25f)
                {
                    tilt = b.Rot;   // (the hill itself)
                    SetStage.Skin(b, "set/dirt", 4f, Mud);
                }
                else if (road && b.Size.z > 25f)
                    SetStage.Skin(b, "set/asphalt", 3f, Tar);
                else if (road && b.Size.x < 0.2f)
                    SetStage.Hide(b);   // (the dashes: painted again, worn)
                else if (road && big && b.At.y > -0.5f)
                    SetStage.Skin(b, "set/asphalt", 3f, Tar * 0.8f);   // (the lane at the bottom)
                else if (road && big)
                    SetStage.Hide(b);   // (the neighbours' lawn)
                else if (road)
                    SetStage.Skin(b, "set/concrete", 3f, new Color(0.92f, 0.94f, 0.96f));
                else if (b.Size.y > 0.9f && b.Size.y < 1.1f && big)
                    SetStage.Skin(b, "set/dirt", 4f, Mud * 0.8f);
            }
            // what the slope's own things lie on: a point on the hill's face, x across, k along it (down is +)
            Vector3 On(float x, float k, float up = 0.045f) => frameAt + tilt * new Vector3(x, up, -k);

            foreach (var b in s.Boxes)
            {
                if (!b.R.enabled)
                    continue;
                float x = Mathf.Abs(b.At.x);
                bool onHill = Quaternion.Angle(b.Rot, tilt) < 1f;
                if (b.Name == "cyl")
                {
                    SetStage.Hide(b);
                    s.Solid.M = Matrix4x4.identity;
                    var foot = b.Foot;
                    if (b.Size.x > 0.9f)   // (the bushes)
                        s.Solid.Tyres(foot + Vector3.up * -0.05f, 0.47f, 0.23f, 5, s.Rng, White);
                    else if (b.Size.x > 0.5f)   // (the tree: the foot of a work lamp)
                    {
                        s.Solid.Turn(foot, new[] { (0.3f, 0f, Hazard), (0.3f, 0.9f, Hazard), (0.3f, 0.9f, Black), (0.3f, 1.4f, Black), (0.26f, 1.5f, Steel), (0.2f, 5.4f, Steel), (0f, 5.4f, Steel) }, 14);
                        WorkLamp(s, foot + Vector3.up * 5.3f, foot + new Vector3(5.5f, 0f, 2f));
                    }
                    else
                    {
                        s.Solid.Turn(foot, new[] { (0.08f, 0f, Steel), (0.08f, 5f, Steel), (0f, 5f, Steel) }, 10);
                        WorkLamp(s, foot + Vector3.up * 4.9f, foot + new Vector3(5f, 0f, 2f));
                    }
                }
                else if (onHill && b.Size.x < 0.3f && b.Size.y > 1f || b.Size.z < 0.3f && b.Size.x > 14f && b.Size.y < 2f)
                    s.Sheets(b, Rusty);   // (the fence runs)
                else if (onHill && b.Size.y > 1.2f && b.Size.z > 4f && b.Size.x < 2f)
                {
                    SetStage.Hide(b);
                    if (!Parked(s, b))
                    {
                        s.Solid.M = Matrix4x4.TRS(b.Foot, b.Rot, Vector3.one);
                        s.Solid.Wreck(Vector3.zero, b.Size, 180f, new Color(0.42f, 0.10f, 0.07f), s.Rng, 0.05f, true);
                    }
                }
                else if (onHill && b.Size.y > 1.2f && b.Size.z < 1f)   // (the hedge)
                {
                    SetStage.Hide(b);
                    s.Solid.M = Matrix4x4.TRS(b.Foot, b.Rot, Vector3.one);
                    int n = Mathf.Max(1, Mathf.RoundToInt(b.Size.x / 0.92f));
                    for (int i = 0; i < n; i++)
                        s.Solid.Tyres(new Vector3((i + 0.5f - n * 0.5f) * b.Size.x / n, 0, s.Rand(-0.05f, 0.05f)), 0.44f, 0.245f, 6, s.Rng, White);
                }
                else if (b.Size.x < 0.7f && b.Size.y > 0.95f && b.Size.y < 1.05f)   // (the bins)
                {
                    SetStage.Hide(b);
                    s.Solid.M = Matrix4x4.identity;
                    s.Solid.Drum(b.Foot, 0.32f, 1.0f, b.At.x < -5.1f ? new Color(0.45f, 0.3f, 0.06f) : new Color(0.13f, 0.27f, 0.27f), s.Rng);
                }
                else if (b.Size.x == 0.5f && x > 8f)   // (the stepped walls: sheet piling, a striped beam along the hill's edge below)
                    s.Sheets(b, new[] { Rusty[0], Rusty[2], Rusty[1] });
                else if (b.At.y > 9f && b.Size.x > 9f && b.Size.z > 1f)
                    Containers(s, b);
                else if (b.At.y > 9f && b.Size.x < 7f && b.Size.y > 6f)
                    Office(s, b);
                else if (b.At.y > 9f && b.Size.x > 14f)
                    s.Sheets(b, Rusty);
                else if (b.At.y > 9f && b.Size.z < 0.2f)
                    Mouth(s, b);
                else if (b.Size.y > 8f && b.Size.x > 14f)
                    SetStage.Skin(b, "set/concrete", 3f, new Color(0.92f, 0.94f, 0.96f));   // (the landing)
            }

            // the hill's edges: a beam in yellow and black all the way down, so nobody has to look for them
            s.Solid.M = Matrix4x4.TRS(frameAt, tilt, Vector3.one);
            float half = Mathf.Sqrt(30f * 30f + 9f * 9f) * 0.5f;
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < 40; i++)
                    s.Solid.Box(new Vector3(sx * 7.92f, 0.10f, -half + (i + 0.5f) * half * 2f / 40f), new Vector3(0.16f, 0.2f, half * 2f / 40f), i % 2 == 0 ? Hazard * 0.8f : Black, 0.02f);

            // the road: worn edge lines and dashes, tyre tracks of oil, mud run over it from the sides
            foreach (float sx in new[] { -1f, 1f })
                s.Line("edge paint", new Color(0.78f, 0.74f, 0.62f), On(sx * 3.42f, -half + 0.2f), On(sx * 3.42f, half - 0.2f), 0.14f, tilt);
            for (float k = -half + 1.0f; k < half - 1.0f; k += 2.6f)
                foreach (float lx in new[] { -1.2f, 1.2f })
                    s.Line("dashes", new Color(0.66f, 0.5f, 0.16f), On(lx, k - 0.6f), On(lx, k + 0.6f), 0.12f, tilt);
            for (int i = 0; i < 16; i++)
                s.Stain("oil", new Color(0.02f, 0.02f, 0.025f, 0.6f), On(s.Rand(-3f, 3f), s.Rand(-half, half), 0.055f), s.Rand(0.8f, 2.2f), 0.6f, tilt);
            for (int i = 0; i < 18; i++)
                s.Stain("mud", new Color(0.16f, 0.12f, 0.085f, 0.8f), On(s.Rng.Next(2) * 7f - 3.5f + s.Rand(-0.5f, 0.5f), s.Rand(-half, half), 0.05f), s.Rand(1.2f, 2.6f), 0.2f, tilt);
            for (int i = 0; i < 10; i++)
                s.Stain("mud", new Color(0.16f, 0.12f, 0.085f, 0.8f), On((s.Rng.Next(2) * 2 - 1) * s.Rand(4.6f, 7.2f), s.Rand(-half, half), 0.02f), s.Rand(1.5f, 3f), 0.2f, tilt);
            foreach (var p in new[] { new Vector3(-6f, 0, 17.2f), new Vector3(2.5f, 0, 18.9f), new Vector3(7f, 0, 19.6f), new Vector3(-2.2f, 0, 20.1f), new Vector3(12f, 0, 18.2f) })
                s.Puddle(SetStage.G(p.x, 0.062f, p.z), s.Rand(2.2f, 3.6f));

            // the yard round the hill
            s.Floor("set/dirt", 5f, Mud * 0.6f, -0.06f, 110f);
            for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < 2; row++)
                    for (float z = 24f; z > -34f; z -= 4.9f)
                    {
                        float ground = Mathf.Clamp((15f - z) / 30f, 0f, 1f) * 9f;
                        float up = row == 0 ? Mathf.Max(ground + s.Rand(0.2f, 1.6f), 2.4f) : ground + s.Rand(2.2f, 5f);
                        Pile(s, SetStage.G(side * (10.3f + row * 2.7f), 0f, z), Mathf.Min(up, 13f), 0f, row == 0 && z > 6f);
                    }
            for (float x = -8f; x <= 8f; x += 2.7f)   // (behind the lane at the bottom)
                Pile(s, SetStage.G(x, 0f, 29f), s.Rand(1.6f, 3.6f), 0f, true);
            Crane(s, SetStage.G(-15f, 0f, -22f), 27f, SetStage.G(4f, 19f, -30f));
            s.Flood(SetStage.G(-9.4f, 9f, -24f), 9.5f, SetStage.G(0, 4f, 0), Lamp, 30f, 48f);
            s.Flood(SetStage.G(9.4f, 9f, -24f), 9.5f, SetStage.G(0, 1f, 8f), Lamp, 30f, 48f);
            s.Flood(SetStage.G(-13.5f, 0f, 25f), 12f, SetStage.G(0, 6f, -6f), Lamp);
            s.Flood(SetStage.G(13.5f, 0f, 25f), 12f, SetStage.G(0, 6f, -6f), Lamp);
            s.Town(75f, 150f, 54, -2f, 14f, 34f, new Color(1.1f, 1.12f, 1.3f));
        }

        static void WorkLamp(SetStage s, Vector3 at, Vector3 to)
        {
            var q = Quaternion.LookRotation(to - at);
            s.Solid.Box(at, new Vector3(0.7f, 0.42f, 0.24f), Steel, 0.04f, q);
            s.Lamp(at + q * new Vector3(0, 0, 0.13f), new Vector3(0.6f, 0.34f, 0.02f), Lamp * 3f, q);
            s.Cone(at + q * new Vector3(0, 0, 0.15f), q * Vector3.forward, 0.3f, 2f, 5.5f, Lamp, 0.06f);
        }

        /// <summary>The garage's block: two rows of shipping containers.</summary>
        static void Containers(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            float h = b.Size.y * 0.5f, w = b.Size.x * 0.5f;
            var cols = new[] { new Color(0.13f, 0.27f, 0.30f), new Color(0.38f, 0.15f, 0.09f), new Color(0.40f, 0.29f, 0.10f), new Color(0.22f, 0.24f, 0.26f) };
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    var c = cols[j * 2 + i];
                    var foot = b.Foot + new Vector3((i - 0.5f) * w, j * h, 0);
                    s.Solid.M = Matrix4x4.identity;
                    s.Solid.Box(foot + new Vector3(0, h * 0.5f, 0), new Vector3(w - 0.12f, h - 0.1f, b.Size.z - 0.16f), c * 0.7f, 0.03f);
                    s.Solid.Corrugated(foot + new Vector3(0, 0.1f, -b.Size.z * 0.5f + 0.05f), w - 0.3f, h - 0.25f, 0.08f, new[] { c }, s.Rng, 0.22f);
                    foreach (float y in new[] { 0.06f, h - 0.06f })
                        s.Solid.Box(foot + new Vector3(0, y, -b.Size.z * 0.5f + 0.06f), new Vector3(w - 0.04f, 0.12f, 0.12f), c * 0.55f, 0.02f);
                    foreach (float x in new[] { -1f, 1f })
                        s.Solid.Box(foot + new Vector3(x * (w * 0.5f - 0.07f), h * 0.5f, -b.Size.z * 0.5f + 0.06f), new Vector3(0.12f, h, 0.12f), c * 0.55f, 0.02f);
                }
        }

        /// <summary>The house: the yard's office on stilts of block, a lit window, a stair rail.</summary>
        static void Office(SetStage s, SetStage.Box b)
        {
            SetStage.Skin(b, "concrete_b", 3f, new Color(0.42f, 0.42f, 0.42f));
            s.Solid.M = Matrix4x4.identity;
            float z = b.At.z - b.Size.z * 0.5f, y = b.Foot.y;
            s.Solid.Corrugated(new Vector3(b.At.x, y + 3.6f, z - 0.02f), b.Size.x, 3.4f, 0.06f, new[] { Rusty[1], Rusty[4] }, s.Rng);
            s.Solid.Box(new Vector3(b.At.x, y + 3.5f, z - 0.08f), new Vector3(b.Size.x + 0.1f, 0.18f, 0.2f), Hazard * 0.7f, 0.03f);
            s.Solid.Box(new Vector3(b.At.x, y + 5.2f, z - 0.1f), new Vector3(3.9f, 1.5f, 0.1f), Black, 0.02f);
            for (int i = 0; i < 3; i++)
                s.Lamp(new Vector3(b.At.x + (i - 1) * 1.25f, y + 5.2f, z - 0.16f), new Vector3(1.12f, 1.26f, 0.02f), new Color(1.5f, 1.0f, 0.42f) * (i == 1 ? 0.5f : 0.85f));
        }

        /// <summary>The garage's door: the shredder's mouth, slats half down, its fire behind them.</summary>
        static void Mouth(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            float z = b.At.z - 0.03f, y0 = b.Foot.y;
            s.Lamp(new Vector3(b.At.x, b.At.y, z + 0.04f), new Vector3(b.Size.x, b.Size.y, 0.02f), new Color(0.85f, 0.2f, 0.03f));
            s.Solid.M = Matrix4x4.identity;
            for (int i = 0; i < 7; i++)
                s.Solid.Box(new Vector3(b.At.x, y0 + b.Size.y - 0.12f - i * 0.21f, z - 0.02f), new Vector3(b.Size.x, 0.17f, 0.05f), Rusty[1] * 0.8f, 0.015f, Quaternion.Euler(24f, 0, 0));
            for (int i = 0; i < 9; i++)
                s.Solid.Turn(new Vector3(b.At.x - b.Size.x * 0.5f + (i + 0.5f) * b.Size.x / 9f, y0, z - 0.02f), new[] { (0.05f, 0f, Black), (0.05f, b.Size.y - 1.5f, Black) }, 8);
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < 7; i++)
                    s.Solid.Box(new Vector3(b.At.x + sx * (b.Size.x * 0.5f + 0.13f), y0 + (i + 0.5f) * 0.42f, z - 0.03f), new Vector3(0.24f, 0.42f, 0.16f), i % 2 == 0 ? Hazard : Black, 0.02f);
            s.Point(new Vector3(b.At.x, y0 + 1.4f, z - 1.6f), new Color(1f, 0.45f, 0.15f), 8f, 3f);
        }
    }
}
