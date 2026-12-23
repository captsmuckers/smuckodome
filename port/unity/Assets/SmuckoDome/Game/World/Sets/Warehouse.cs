using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>WAREHOUSE: tall racks of crates, strip lights, alarm lamps, a bonded store after hours.</summary>
    public static class Warehouse
    {
        public static readonly SetLight Strip = new SetLight
        {
            Sky = new Rgba(0.09f, 0.10f, 0.12f), Fog = new Rgba(0.09f, 0.10f, 0.12f), FogFrom = 30, FogTo = 130, Shade = new Rgba(0.70f, 0.71f, 0.72f),
            Sun = 2.0, SunColor = new Rgba(1f, 0.97f, 0.88f), SunRot = new Vector3(-68f, 24f, 0f), Exposure = 0.4f,
        };
        static readonly Color Rack = new Color(0.60f, 0.27f, 0.07f), Up = new Color(0.12f, 0.2f, 0.34f), Card = new Color(0.45f, 0.32f, 0.2f), Dark = new Color(0.13f, 0.135f, 0.15f), Tube = new Color(3.0f, 2.8f, 2.4f);

        static SetStage.Style Floor => new SetStage.Style { Ground = "set/concrete", Tile = 4f, Tint = new Color(1.15f, 1.13f, 1.08f), Wall = Walls.Boards, Green = (s, b) => Crates(s, b) };

        /// <summary>A hedge or bush: crates piled in the same space.</summary>
        static void Crates(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            var (len, h, d) = s.Along(b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / Mathf.Max(0.7f, d)));
            int up = Mathf.Max(1, Mathf.RoundToInt(h / 0.8f));
            for (int j = 0; j < up; j++)
                for (int i = 0; i < n; i++)
                    Crate(s, new Vector3((i + 0.5f - n * 0.5f) * len / n, (j + 0.5f) * h / up, 0), new Vector3(len / n - 0.04f, h / up - 0.02f, d - 0.04f), s.Rng.Next(3));
        }

        /// <summary>One crate (kind 0), carton (1) or steel case (2) in the current frame.</summary>
        public static void Crate(SetStage s, Vector3 at, Vector3 size, int kind)
        {
            var c = (kind == 0 ? new Color(0.46f, 0.34f, 0.2f) : kind == 1 ? Card : new Color(0.24f, 0.29f, 0.25f)) * s.Rand(0.8f, 1.15f);
            s.Solid.Box(at, size, c, 0.02f);
            float f = size.z * 0.5f;
            if (kind == 0)
                foreach (float e in new[] { -1f, 1f })
                {
                    s.Solid.Box(at + new Vector3(0, e * (size.y * 0.5f - 0.06f), f), new Vector3(size.x, 0.11f, 0.03f), c * 1.25f, 0.005f);
                    s.Solid.Box(at + new Vector3(e * (size.x * 0.5f - 0.06f), 0, f), new Vector3(0.11f, size.y, 0.03f), c * 1.25f, 0.005f);
                }
            else if (kind == 1)
                s.Solid.Box(at + new Vector3(0, 0, f), new Vector3(0.09f, size.y, 0.006f), new Color(0.62f, 0.53f, 0.38f), 0f);
            else
                foreach (float e in new[] { -0.25f, 0.25f })
                    s.Solid.Box(at + new Vector3(e * size.x, size.y * 0.3f, f), new Vector3(0.08f, 0.14f, 0.03f), new Color(0.6f, 0.6f, 0.58f), 0.01f);
        }

        /// <summary>The hall round a floor hx by hz; high: a game seen from far above, its lights hang outside the field only and over the camera.</summary>
        public static void Hall(SetStage s, float hx, float hz, float y = -0.05f, bool high = false)
        {
            s.Floor("set/concrete", 4f, new Color(0.85f, 0.84f, 0.82f), y, 70f);
            s.Ring(Vector3.zero, hx + 7.5f, hz + 7.5f, 3.6f, (p, yaw, i) =>
            {
                s.Solid.M = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
                const float w = 3.4f, d = 1.3f;
                foreach (float x in new[] { -w * 0.5f, w * 0.5f })
                {
                    foreach (float z in new[] { -d * 0.5f, d * 0.5f })
                        s.Solid.Box(new Vector3(x, 3.6f, z), new Vector3(0.1f, 7.2f, 0.1f), Up, 0.01f);
                    for (int k = 0; k < 5; k++)
                        s.Solid.Bar(new Vector3(x, k * 1.4f, k % 2 == 0 ? -d * 0.5f : d * 0.5f), new Vector3(x, k * 1.4f + 1.4f, k % 2 == 0 ? d * 0.5f : -d * 0.5f), 0.05f, Up);
                }
                for (int k = 0; k < 4; k++)
                {
                    float h = 0.12f + k * 1.8f;
                    foreach (float z in new[] { -d * 0.5f, d * 0.5f })
                        s.Solid.Box(new Vector3(0, h, z), new Vector3(w, 0.13f, 0.07f), Rack, 0.015f);
                    s.Solid.Box(new Vector3(0, h + 0.05f, 0), new Vector3(w - 0.1f, 0.04f, d), new Color(0.35f, 0.27f, 0.18f), 0f);
                    for (float x = -w * 0.5f + 0.15f; x < w * 0.5f - 0.55f;)
                    {
                        float cw = s.Rand(0.55f, 1.15f), ch = s.Rand(0.5f, 1.35f);
                        if (x + cw > w * 0.5f - 0.1f)
                            break;
                        if (s.Rng.Next(100) < 82)
                            Crate(s, new Vector3(x + cw * 0.5f, h + 0.07f + ch * 0.5f, s.Rand(-0.08f, 0.08f)), new Vector3(cw - 0.06f, ch, d * s.Rand(0.7f, 0.95f)), s.Rng.Next(5) < 3 ? 1 : s.Rng.Next(2) * 2);
                        x += cw;
                    }
                }
            });
            s.Wear(hx, hz, y < 0f && y > -0.1f ? 0f : y, true, new Color(0.10f, 0.09f, 0.08f, 0.4f));
            // painted lanes for the fork lifts, a striped box, crates and a pallet left at the edge
            var paint = new Color(0.85f, 0.62f, 0.08f);
            foreach (float e in new[] { -1f, 1f })
                foreach (float o in new[] { 1.0f, 4.6f })
                {
                    s.Line("lane paint", paint, new Vector3(-hx - o, y + 0.012f, e * (hz + o)), new Vector3(hx + o, y + 0.012f, e * (hz + o)), 0.12f);
                    s.Line("lane paint", paint, new Vector3(e * (hx + o), y + 0.012f, -hz - o), new Vector3(e * (hx + o), y + 0.012f, hz + o), 0.12f);
                }
            s.Ring(Vector3.zero, hx + 5.3f, hz + 5.3f, 6.5f, (p, yaw, i) =>
            {
                if (s.Rng.Next(100) < 35)
                    return;
                s.Solid.M = Matrix4x4.TRS(p + Vector3.up * y, Quaternion.Euler(0, yaw + s.Rand(-14f, 14f), 0), Vector3.one);
                for (int k = 0; k < 5; k++)   // (the pallet)
                    s.Solid.Box(new Vector3(0, 0.12f, (k - 2) * 0.24f), new Vector3(1.3f, 0.03f, 0.17f), Card * 1.1f, 0f);
                foreach (float x in new[] { -0.55f, 0f, 0.55f })
                    s.Solid.Box(new Vector3(x, 0.05f, 0), new Vector3(0.1f, 0.1f, 1.15f), Card * 0.8f, 0f);
                int n = 1 + s.Rng.Next(3);
                for (int k = 0; k < n; k++)
                    Crate(s, new Vector3(n > 1 ? (k % 2 - 0.5f) * 0.62f : 0f, 0.14f + (k / 2) * 0.62f + 0.3f, 0), new Vector3(n > 1 ? 0.58f : 1.1f, 0.6f, 0.95f), s.Rng.Next(3));
            });
            s.Ring(Vector3.zero, hx + 11f, hz + 11f, 5f, (p, yaw, i) =>
            {
                s.Solid.M = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
                s.Solid.Corrugated(new Vector3(0, -0.05f, 0), 5.1f, high ? 20.5f : 11f, 0.1f, new[] { Dark * 1.6f, Dark * 1.4f }, s.Rng, 0.5f);
                s.Solid.Box(new Vector3(-2.5f, high ? 10.2f : 5.5f, 0.3f), new Vector3(0.35f, high ? 20.5f : 11f, 0.5f), Dark * 1.8f, 0.03f);
                if (i % 5 == 2)   // (an alarm lamp)
                {
                    s.Glow.M = s.Solid.M;
                    s.Glow.Box(new Vector3(0, 8.2f, 0.3f), new Vector3(0.3f, 0.36f, 0.3f), new Color(3f, 0.14f, 0.06f), 0f);
                    s.Solid.Box(new Vector3(0, 7.95f, 0.25f), new Vector3(0.5f, 0.12f, 0.5f), Dark * 2f, 0.02f);
                }
            });
            float roof = high ? 19f : 9.4f;
            s.Ceiling(roof + 1.2f, 60f, "set/concrete", new Color(0.4f, 0.41f, 0.45f));
            // strip lights on a grid of trusses, above the camera
            for (float z = -hz - 4f; z <= hz + 4f; z += 6f)
            {
                s.Solid.M = Matrix4x4.identity;
                foreach (float o in new[] { 0f, 0.7f })
                    s.Solid.Bar(new Vector3(-hx - 11f, roof + o, z), new Vector3(hx + 11f, roof + o, z), 0.1f, Dark * 1.8f);
                for (float x = -hx - 6f; x <= hx + 6f; x += 7f)
                {
                    s.Solid.M = Matrix4x4.identity;
                    s.Solid.Bar(new Vector3(x - 1.2f, roof, z), new Vector3(x, roof + 0.7f, z), 0.05f, Dark * 1.8f);
                    s.Solid.Box(new Vector3(x, roof - 0.3f, z), new Vector3(3f, 0.1f, 0.4f), Dark * 2f, 0.02f);
                    s.Lamp(new Vector3(x, roof - 0.38f, z), new Vector3(2.8f, 0.05f, 0.24f), Tube);
                }
            }
        }

        public static void YardSale(SetStage s)
        {
            foreach (var b in s.Of(new Color(0.92f, 0.9f, 0.84f)))   // (the tables)
            {
                s.Taken.Add(b);
                SetStage.Skin(b, "set/planks", 1.4f, new Color(2.1f, 1.8f, 1.5f));
            }
            s.Common(Floor);
            Hall(s, 12.5f, 12.5f);
        }

        public static void Lamp(SetStage s)
        {
            s.Common(Floor);
            Hall(s, 20f, 16f, -0.05f, true);
        }

        public static void Nap(SetStage s)
        {
            s.Common(Floor);
            Hall(s, 24f, 17f, -0.12f, true);
        }
    }
}
