using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>FOUNDRY: a steel deck over a glow, chains, furnaces, a dark hall.</summary>
    public static class Foundry
    {
        public static readonly SetLight Heat = new SetLight
        {
            Sky = new Rgba(0.13f, 0.075f, 0.06f), Fog = new Rgba(0.15f, 0.08f, 0.055f), FogFrom = 28, FogTo = 120, Shade = new Rgba(0.66f, 0.56f, 0.54f),
            Sun = 2.0, SunColor = new Rgba(1f, 0.92f, 0.82f), SunRot = new Vector3(-58f, 30f, 0f), Exposure = 0.6f,
        };
        static readonly Color Steel = new Color(0.25f, 0.25f, 0.27f), Dark = new Color(0.12f, 0.11f, 0.115f), Yellow = new Color(0.85f, 0.62f, 0.08f), Hot = new Color(3.2f, 0.95f, 0.14f);

        static SetStage.Style Deck => new SetStage.Style { Ground = "set/plate", Tile = 1.6f, Tint = new Color(1.1f, 1.1f, 1.14f), Wall = Walls.Rail };

        static void Chain(SetStage s, Vector3 top, float len)
        {
            s.Solid.M = Matrix4x4.identity;
            int n = Mathf.RoundToInt(len / 0.24f);
            for (int i = 0; i < n; i++)
                s.Solid.Box(top + Vector3.down * (i * 0.24f), new Vector3(0.14f, 0.26f, 0.045f), Steel * 0.8f, 0.02f, Quaternion.Euler(0, i % 2 * 90f, 0));
        }

        /// <summary>The hall round a deck hx by hz: a moat of melt, columns, furnaces, a gallery.</summary>
        public static void Hall(SetStage s, float hx, float hz, float y = -0.6f)
        {
            s.Floor("set/rust", 5f, new Color(0.45f, 0.4f, 0.4f), y - 0.4f, 70f);
            // the melt: a glowing channel all round the deck
            foreach (float e in new[] { -1f, 1f })
            {
                s.Lamp(new Vector3(0, y - 0.3f, e * (hz + 2.6f)), new Vector3(hx * 2 + 8f, 0.05f, 2.4f), Hot);
                s.Lamp(new Vector3(e * (hx + 2.6f), y - 0.3f, 0), new Vector3(2.4f, 0.05f, hz * 2 + 8f), Hot);
                s.Solid.M = Matrix4x4.identity;
                foreach (float o in new[] { 1.2f, 4.0f })
                {
                    s.Solid.Box(new Vector3(0, y - 0.15f, e * (hz + o)), new Vector3(hx * 2 + o * 2 + 0.4f, 0.5f, 0.35f), Dark, 0.06f);
                    s.Solid.Box(new Vector3(e * (hx + o), y - 0.15f, 0), new Vector3(0.35f, 0.5f, hz * 2 + o * 2 + 0.4f), Dark, 0.06f);
                }
                s.Point(new Vector3(0, 0.4f, e * (hz + 2.6f)), new Color(1f, 0.42f, 0.12f), 13f, 4f);
                s.Point(new Vector3(e * (hx + 2.6f), 0.4f, 0), new Color(1f, 0.42f, 0.12f), 13f, 4f);
            }
            s.Ring(Vector3.zero, hx + 8f, hz + 8f, 5.5f, (p, yaw, i) =>
            {
                s.Solid.M = Matrix4x4.TRS(p + Vector3.up * (y - 0.4f), Quaternion.Euler(0, yaw, 0), Vector3.one);
                s.Glow.M = s.Solid.M;
                // a riveted column and the girder between it and the next
                foreach (float x in new[] { -0.28f, 0.28f })
                    s.Solid.Box(new Vector3(x - 2.75f, 6f, 0), new Vector3(0.12f, 12f, 0.7f), Steel, 0.02f);
                s.Solid.Box(new Vector3(-2.75f, 6f, 0), new Vector3(0.5f, 12f, 0.14f), Steel * 0.85f, 0.02f);
                s.Solid.Box(new Vector3(0, 11.2f, 0), new Vector3(5.6f, 0.9f, 0.4f), Steel * 0.9f, 0.04f);
                s.Solid.Box(new Vector3(0, 6.2f, -2f), new Vector3(5.8f, 14f, 0.3f), Dark, 0.03f);
                // the gallery at 5 m
                s.Solid.Box(new Vector3(0, 5f, -0.9f), new Vector3(5.6f, 0.14f, 1.6f), Steel, 0.02f);
                foreach (float h in new[] { 5.55f, 6.0f })
                    s.Solid.Bar(new Vector3(-2.8f, h, -0.12f), new Vector3(2.8f, h, -0.12f), 0.06f, h > 5.9f ? Yellow * 0.8f : Steel);
                if (i % 3 == 0)
                {
                    // a furnace: its door open a hand wide
                    s.Solid.Turn(new Vector3(0, 0, -0.8f), new[] { (1.7f, 0f, Dark * 1.4f), (1.75f, 3.1f, Dark * 1.4f), (1.2f, 4.0f, Dark * 1.2f), (0.55f, 4.4f, Dark), (0.55f, 9f, Dark), (0f, 9f, Dark) }, 18);
                    foreach (float h in new[] { 0.5f, 1.6f, 2.8f })
                        s.Solid.Turn(new Vector3(0, h, -0.8f), new[] { (1.76f, 0f, Steel), (1.82f, 0.03f, Steel), (1.82f, 0.17f, Steel), (1.76f, 0.2f, Steel) }, 18);
                    s.Solid.Box(new Vector3(0, 1.4f, 0.98f), new Vector3(1.5f, 1.5f, 0.2f), Steel, 0.05f);
                    s.Glow.Box(new Vector3(0, 1.3f, 1.09f), new Vector3(1.1f, 0.9f, 0.02f), Hot * 0.9f, 0f);
                    for (int k = 0; k < 5; k++)
                        s.Solid.Box(new Vector3((k - 2) * 0.24f, 1.3f, 1.12f), new Vector3(0.07f, 0.95f, 0.04f), Dark, 0.01f);
                }
                else if (i % 3 == 1)
                {
                    for (int k = 0; k < 3; k++)
                        s.Solid.Turn(new Vector3(-1.5f + k * 1.3f, 0, -0.5f), new[] { (0.16f, 0f, Steel * 0.8f), (0.16f, 11f, Steel * 0.8f) }, 10);
                    s.Glow.Box(new Vector3(0, 7.6f, -1.8f), new Vector3(3.2f, 0.9f, 0.04f), new Color(0.9f, 0.35f, 0.1f), 0f);   // (a window on the next hall)
                    for (int k = 0; k < 4; k++)
                        s.Solid.Box(new Vector3(-1.2f + k * 0.8f, 7.6f, -1.76f), new Vector3(0.08f, 1f, 0.08f), Dark, 0.01f);
                }
                else
                    s.Solid.Box(new Vector3(0, 1.2f, -0.6f), new Vector3(3f, 2.4f, 1.8f), Dark * 1.5f, 0.12f);
            });
            s.Wear(hx, hz, y < -0.2f ? 0f : y, false, new Color(0.03f, 0.025f, 0.025f, 0.55f));
            s.Edge(hx - 0.25f, hz - 0.25f, 0.02f, new Color(1.5f, 0.75f, 0.08f), 0.08f);
            s.Ceiling(14f, 60f, "set/rust", new Color(0.35f, 0.3f, 0.3f));
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                Chain(s, new Vector3(Mathf.Cos(a) * (hx + 4.6f), 13f, Mathf.Sin(a) * (hz + 4.6f)), s.Rand(4f, 9f));
            }
            // a ladle under the crane, just poured
            var l = new Vector3(hx + 4.4f, 6.8f, -(hz + 3.4f));
            s.Solid.M = Matrix4x4.identity;
            s.Solid.Turn(l, new[] { (0.8f, 0f, Dark * 1.5f), (1.25f, 1.9f, Dark * 1.5f), (1.3f, 2.0f, Steel), (1.1f, 2.0f, Steel), (1.05f, 1.75f, Dark), (0f, 1.75f, Dark) }, 18);
            s.Glow.M = Matrix4x4.identity;
            s.Glow.Turn(l + Vector3.up * 1.77f, new[] { (1.04f, 0f, Hot), (0f, 0.01f, Hot) }, 18);
            Chain(s, l + new Vector3(1.2f, 7f, 0), 5.2f);
            Chain(s, l + new Vector3(-1.2f, 7f, 0), 5.2f);
        }

        /// <summary>Inside the tower there is no sun: its own lamps and the melt.</summary>
        public static readonly SetLight Tower = new SetLight
        {
            Sky = new Rgba(0.10f, 0.07f, 0.075f), Fog = new Rgba(0.12f, 0.075f, 0.06f), FogFrom = 40, FogTo = 170, Shade = new Rgba(0.66f, 0.58f, 0.57f),
            Sun = 1.6, SunColor = new Rgba(1f, 0.86f, 0.72f), SunRot = new Vector3(-50f, 30f, 0f), Exposure = 0.75f,
        };

        /// <summary>The Floor Is Lava: its halls are LavaLooks' own; here only what is seen from the roof, a works district at night.</summary>
        public static void LavaTower(SetStage s)
        {
            foreach (var b in s.Boxes)
                if (b.At.y < -0.3f && b.Size.x > 20f)
                    SetStage.Skin(b, "set/asphalt", 4f, new Color(0.5f, 0.47f, 0.47f));
            s.Town(55f, 140f, 46, -1f, 18f, 46f, new Color(0.75f, 0.62f, 0.6f), 0.7f);
        }

        public static void Tug(SetStage s)
        {
            foreach (var b in s.Named("mud"))   // (the pit in the middle)
            {
                s.Taken.Add(b);
                SetStage.Skin(b, "set/rust", 3f, new Color(0.55f, 0.30f, 0.2f));
                foreach (float e in new[] { -1f, 1f })
                    s.Lamp(new Vector3(b.At.x + e * (b.Size.x * 0.5f + 0.06f), 0.055f, 0), new Vector3(0.12f, 0.03f, 20f), Hot * 0.8f);
            }
            s.Common(Deck);
            Hall(s, 20f, 10f);
        }

        public static void Bridge(SetStage s)
        {
            var dirt = new Color(0.45f, 0.35f, 0.25f);
            foreach (var b in s.Boxes)
                if (b.At.y < -1f && b.Size.x > 25f && b.Size.y < 6f && b.Size.z < 7f)
                {
                    s.Taken.Add(b);
                    if (b.Size.y < 1f)
                    {
                        SetStage.Paint(b, new Color(0.05f, 0.03f, 0.03f));   // (what they fall into: the melt)
                        s.Lamp(b.At + Vector3.up * (b.Size.y * 0.5f + 0.03f), new Vector3(b.Size.x, 0.04f, b.Size.z), Hot * 0.8f);
                    }
                    else
                        SetStage.Skin(b, "set/rust", 3f, new Color(0.8f, 0.72f, 0.7f));
                }
            s.Common(Deck);
            s.Point(new Vector3(-7f, -3f, 0), new Color(1f, 0.42f, 0.12f), 12f, 6f);
            s.Point(new Vector3(7f, -3f, 0), new Color(1f, 0.42f, 0.12f), 12f, 6f);
            Hall(s, 15f, 13f, -0.3f);
        }
    }
}
