using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>FIGHTING PIT: sand, a palisade, torches, stands full of people, cages.</summary>
    public static class FightingPit
    {
        public static readonly SetLight Torch = new SetLight
        {
            Sky = new Rgba(0.13f, 0.10f, 0.13f), Fog = new Rgba(0.13f, 0.09f, 0.08f), FogFrom = 35, FogTo = 150, Shade = new Rgba(0.64f, 0.57f, 0.60f),
            Sun = 2.3, SunColor = new Rgba(1f, 0.86f, 0.66f), SunRot = new Vector3(-52f, 30f, 0f), Exposure = 0.35f,
        };
        static readonly Color Wood = new Color(0.33f, 0.22f, 0.13f), Iron = new Color(0.12f, 0.12f, 0.13f), Flame = new Color(3.4f, 1.5f, 0.35f);

        static void Torchlight(SetStage s, Vector3 p, bool real)
        {
            s.Solid.M = s.Glow.M = Matrix4x4.TRS(p, Quaternion.identity, Vector3.one);
            s.Solid.Turn(Vector3.zero, new[] { (0.12f, 0f, Wood), (0.09f, 3.2f, Wood), (0.1f, 3.2f, Iron), (0.3f, 3.6f, Iron), (0.24f, 3.62f, Iron), (0f, 3.4f, Iron) }, 9);
            for (int k = 0; k < 3; k++)
                s.Glow.Turn(new Vector3(s.Rand(-0.08f, 0.08f), 3.5f, s.Rand(-0.08f, 0.08f)), new[] { (0.1f, 0f, Flame), (0.17f, 0.18f, Flame), (0.08f, 0.5f, Flame * 0.8f), (0f, s.Rand(0.7f, 1f), Flame * 0.6f) }, 7);
            if (real)
                s.Point(p + Vector3.up * 4f, new Color(1f, 0.6f, 0.25f), 13f, 6f);
        }

        /// <summary>The stands round a floor hx by hz: five rows of planks, people on them.</summary>
        public static void Stands(SetStage s, Vector3 c, float hx, float hz, float y = -0.05f)
        {
            s.Floor("set/dirt", 4f, new Color(0.6f, 0.55f, 0.5f), y, 80f);
            s.Ring(c, hx + 4f, hz + 4f, 5f, (p, yaw, i) =>
            {
                s.Solid.M = Matrix4x4.TRS(p + Vector3.up * y, Quaternion.Euler(0, yaw, 0), Vector3.one);
                for (int r = 0; r < 5; r++)
                {
                    float h = 1.3f + r * 0.75f, z = -r * 1.0f;
                    s.Solid.Box(new Vector3(0, h, z), new Vector3(5.4f, 0.12f, 0.9f), Wood * s.Rand(0.9f, 1.25f), 0.02f);
                    s.Solid.Box(new Vector3(0, h - 0.38f, z + 0.42f), new Vector3(5.4f, 0.7f, 0.06f), Wood * 0.7f, 0.01f);
                    for (int k = 0; k < 7; k++)
                    {
                        if (s.Rng.Next(100) < 30)
                            continue;
                        // somebody: a coat, a head
                        var coat = Color.HSVToRGB(s.Rand(0f, 1f), s.Rand(0.1f, 0.45f), s.Rand(0.12f, 0.4f));
                        var skin = Color.Lerp(new Color(0.24f, 0.14f, 0.09f), new Color(0.72f, 0.5f, 0.38f), s.Rand(0f, 1f));
                        float t = s.Rand(0.9f, 1.15f);
                        var q = new Vector3(-2.3f + k * 0.76f + s.Rand(-0.12f, 0.12f), h + 0.06f, z - 0.05f);
                        s.Solid.Turn(q, new[] { (0.2f, 0f, coat * 0.7f), (0.27f, 0.45f * t, coat), (0.24f, 0.7f * t, coat), (0.07f, 0.82f * t, skin), (0.13f, 0.92f * t, skin), (0.13f, 1.06f * t, skin * 0.5f), (0f, 1.16f * t, skin * 0.35f) }, 7);
                    }
                }
                s.Solid.Box(new Vector3(0, 0.62f, 0.5f), new Vector3(5.4f, 1.3f, 0.14f), Wood * 0.8f, 0.02f);
                if (i % 2 == 0)
                    Torchlight(s, p + Vector3.up * y + Quaternion.Euler(0, yaw, 0) * new Vector3(2.5f, 0, 0.9f), i % 6 == 0);
                if (i % 5 == 1)   // a cage hung from a beam
                {
                    s.Solid.M = Matrix4x4.TRS(p + Vector3.up * (y + 7.2f), Quaternion.Euler(0, yaw + 20f, 0), Vector3.one);
                    s.Solid.Bar(new Vector3(0, 1.8f, 0), new Vector3(0, 6f, 0), 0.05f, Iron);
                    s.Solid.Turn(Vector3.zero, new[] { (0f, 0f, Iron), (0.8f, 0f, Iron), (0.8f, 0.1f, Iron), (0f, 0.1f, Iron) }, 12);
                    for (int k = 0; k < 12; k++)
                    {
                        float a = k * 30f * Mathf.Deg2Rad;
                        s.Solid.Bar(new Vector3(Mathf.Cos(a) * 0.76f, 0, Mathf.Sin(a) * 0.76f), new Vector3(Mathf.Cos(a) * 0.6f, 1.5f, Mathf.Sin(a) * 0.6f), 0.04f, Iron);
                        s.Solid.Bar(new Vector3(Mathf.Cos(a) * 0.6f, 1.5f, Mathf.Sin(a) * 0.6f), new Vector3(0, 1.85f, 0), 0.04f, Iron);
                    }
                }
            });
            s.Town(75f, 140f, 40, -2f, 12f, 26f, new Color(0.8f, 0.75f, 0.85f), 0.7f);
        }

        public static void Critters(SetStage s)
        {
            s.Common(new SetStage.Style { Ground = "set/sand", Tile = 4f, Tint = new Color(0.62f, 0.54f, 0.45f), Lift = 1.25f, Wall = Walls.Stakes, Green = (x, b) => x.Own(b, Walls.Stakes) });
            Stands(s, new Vector3(0, 0, 6f), 21f, 21f);
            for (int i = 0; i < 26; i++)   // (raked, trodden and bled on)
            {
                var p = new Vector3(s.Rand(-19f, 19f), 0.010f, 6f + s.Rand(-19f, 19f));
                if (i % 3 == 0)
                    s.Stain("dark sand", new Color(0.17f, 0.06f, 0.035f, 0.55f), p, s.Rand(0.8f, 2.2f), 0.2f);
                else
                    s.Stain("wet sand", new Color(0.19f, 0.14f, 0.10f, 0.5f), p, s.Rand(2f, 5f), 0.15f);
            }
            foreach (float e in new[] { -1f, 1f })   // (straw and barrels under the stands)
                for (int i = 0; i < 5; i++)
                {
                    s.Solid.M = Matrix4x4.TRS(new Vector3(e * (22.4f + s.Rand(-0.6f, 0.6f)), 0, -9f + i * 7f), Quaternion.Euler(0, s.Rand(0, 90), 0), Vector3.one);
                    if (i % 2 == 0)
                        s.Solid.Turn(Vector3.zero, new[] { (0.34f, 0f, Wood), (0.42f, 0.3f, Wood * 1.2f), (0.43f, 0.5f, Iron), (0.43f, 0.58f, Iron), (0.42f, 0.7f, Wood * 1.2f), (0.34f, 1f, Wood), (0f, 0.98f, Wood * 0.8f) }, 12);
                    else
                        s.Solid.Box(new Vector3(0, 0.35f, 0), new Vector3(1.3f, 0.7f, 0.8f), new Color(0.55f, 0.43f, 0.2f), 0.08f);
                }
        }
    }
}
