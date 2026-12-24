using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>CITY STREETS: brick houses with fire escapes and lit windows, wet asphalt, street lamps, a night after rain.</summary>
    public static class CityStreets
    {
        public static readonly SetLight Rain = new SetLight
        {
            Sky = new Rgba(0.15f, 0.15f, 0.22f), Fog = new Rgba(0.14f, 0.14f, 0.19f), FogFrom = 40, FogTo = 190, Shade = new Rgba(0.62f, 0.65f, 0.78f),
            Sun = 2.3, SunColor = new Rgba(1f, 0.90f, 0.74f), SunRot = new Vector3(-54f, 32f, 0f), Exposure = 0.35f,
        };
        static readonly Color Iron = new Color(0.13f, 0.13f, 0.14f), Stone = new Color(0.45f, 0.43f, 0.40f), Sodium = new Color(1f, 0.72f, 0.36f), Kerb = new Color(0.5f, 0.49f, 0.47f);

        static SetStage.Style Street => new SetStage.Style { Ground = "set/asphalt", Tile = 3f, Tint = new Color(0.55f, 0.55f, 0.58f), Wall = Walls.Brick, Green = (s, b) => Hedge(s, b) };

        /// <summary>A hedge: a brick wall of the same size; a tree's crown: nothing.</summary>
        static void Hedge(SetStage s, SetStage.Box b)
        {
            if (b.Name == "cyl")
                SetStage.Hide(b);
            else
                Walls.Brick(s, b);
        }

        /// <summary>A house front w wide and h high at p, looking along +z of its turn: windows, a door, a cornice, perhaps a fire escape.</summary>
        static void House(SetStage s, SetMesh brick, Vector3 p, float yaw, float w, float h, int i)
        {
            var m = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
            brick.M = s.Solid.M = s.Glow.M = m;
            const float dp = 6f;
            void Face(Vector3 a, Vector3 b, Vector3 o, float ww)
                => brick.Quad(a, b, b + Vector3.up * h, a + Vector3.up * h, o, Color.white, Vector2.zero, new Vector2(ww / 2.6f, h / 2.6f));
            Face(new Vector3(-w / 2, 0, 0), new Vector3(w / 2, 0, 0), Vector3.forward, w);
            Face(new Vector3(-w / 2, 0, 0), new Vector3(-w / 2, 0, -dp), Vector3.left, dp);
            Face(new Vector3(w / 2, 0, 0), new Vector3(w / 2, 0, -dp), Vector3.right, dp);
            s.Solid.Box(new Vector3(0, h + 0.15f, -0.1f), new Vector3(w + 0.5f, 0.5f, 0.7f), Stone, 0.08f);
            s.Solid.Box(new Vector3(0, 3.5f, 0.05f), new Vector3(w + 0.1f, 0.25f, 0.22f), Stone, 0.04f);
            s.Solid.Box(new Vector3(0, 0.3f, 0.04f), new Vector3(w + 0.1f, 0.6f, 0.14f), Stone * 0.8f, 0.03f);
            int cols = Mathf.Max(2, Mathf.RoundToInt(w / 2.3f)), floors = Mathf.Max(1, Mathf.FloorToInt((h - 4f) / 3f));
            for (int f = 0; f <= floors; f++)
                for (int c = 0; c < cols; c++)
                {
                    float x = (c + 0.5f - cols * 0.5f) * w / cols, y = f == 0 ? 1.9f : 2.4f + f * 3f, wh = f == 0 ? 1.9f : 1.6f;
                    bool lit = s.Rng.Next(100) < (f == 0 ? 25 : 30);
                    s.Solid.Box(new Vector3(x, y - wh * 0.5f - 0.08f, 0.1f), new Vector3(1.4f, 0.14f, 0.24f), Stone, 0.02f);
                    s.Solid.Box(new Vector3(x, y + wh * 0.5f + 0.1f, 0.06f), new Vector3(1.4f, 0.22f, 0.14f), Stone, 0.02f);
                    if (f == 0 && c == i % cols)
                    {
                        s.Solid.Box(new Vector3(x, 1.25f, 0.05f), new Vector3(1.2f, 2.5f, 0.1f), new Color(0.12f, 0.16f, 0.13f), 0.03f);
                        s.Glow.Box(new Vector3(x, 2.85f, 0.18f), new Vector3(0.5f, 0.12f, 0.14f), new Color(2.4f, 1.7f, 0.8f), 0f);
                        continue;
                    }
                    if (lit)
                        s.Glow.Box(new Vector3(x, y, 0.03f), new Vector3(1.1f, wh, 0.02f), (s.Rng.Next(4) == 0 ? new Color(0.35f, 0.5f, 0.75f) : new Color(1.0f, 0.62f, 0.26f)) * s.Rand(0.55f, 1.1f), 0f);
                    else
                        s.Solid.Box(new Vector3(x, y, 0.03f), new Vector3(1.1f, wh, 0.02f), new Color(0.05f, 0.055f, 0.075f), 0f);
                    s.Solid.Box(new Vector3(x, y, 0.06f), new Vector3(0.06f, wh, 0.05f), Iron, 0f);
                    s.Solid.Box(new Vector3(x, y, 0.06f), new Vector3(1.1f, 0.06f, 0.05f), Iron, 0f);
                }
            if (i % 3 == 0 && floors >= 2)   // the fire escape
                for (int f = 1; f <= floors; f++)
                {
                    float y = 1.45f + f * 3f, x0 = -w * 0.5f + 0.4f, x1 = Mathf.Min(x0 + 4.4f, w * 0.5f - 0.3f);
                    s.Solid.Box(new Vector3((x0 + x1) * 0.5f, y, 0.62f), new Vector3(x1 - x0, 0.07f, 1.1f), Iron, 0.01f);
                    foreach (float ry in new[] { 0.5f, 1.0f })
                        s.Solid.Bar(new Vector3(x0, y + ry, 1.15f), new Vector3(x1, y + ry, 1.15f), 0.045f, Iron);
                    for (float x = x0; x <= x1 + 0.01f; x += (x1 - x0) / 6f)
                        s.Solid.Bar(new Vector3(x, y, 1.15f), new Vector3(x, y + 1f, 1.15f), 0.03f, Iron);
                    if (f < floors)
                        foreach (float z in new[] { 0.5f, 0.95f })
                            s.Solid.Bar(new Vector3(f % 2 == 0 ? x0 + 0.3f : x1 - 0.3f, y, z), new Vector3(f % 2 == 0 ? x1 - 0.8f : x0 + 0.8f, y + 3f, z), 0.06f, Iron);
                }
        }

        static void StreetLamp(SetStage s, Vector3 p, float yaw, bool real)
        {
            s.Solid.M = s.Glow.M = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), Vector3.one);
            s.Solid.Turn(Vector3.zero, new[] { (0.17f, 0f, Iron), (0.17f, 0.5f, Iron), (0.08f, 0.6f, Iron), (0.06f, 5.6f, Iron), (0f, 5.6f, Iron) }, 10);
            s.Solid.Bar(new Vector3(0, 5.5f, 0), new Vector3(0, 5.8f, 1.5f), 0.08f, Iron);
            s.Solid.Box(new Vector3(0, 5.78f, 1.7f), new Vector3(0.34f, 0.14f, 0.7f), Iron, 0.04f);
            s.Glow.Box(new Vector3(0, 5.7f, 1.7f), new Vector3(0.26f, 0.04f, 0.56f), Sodium * 3.2f, 0f);
            var at = s.Solid.M.MultiplyPoint3x4(new Vector3(0, 5.66f, 1.7f));
            s.Cone(at, Vector3.down, 0.2f, 2.4f, 5.5f, Sodium, 0.07f);
            if (real)
                s.Point(at + Vector3.down * 0.4f, Sodium, 11f, 6f);
        }

        /// <summary>The block round a field hx by hz.</summary>
        public static void Block(SetStage s, float hx, float hz, float y = -0.05f, float back = 8f)
        {
            s.Floor("set/asphalt", 3f, new Color(0.46f, 0.46f, 0.49f), y, 90f);
            var brick = new SetMesh();
            float wx = hx + back, wz = hz + back;
            s.Ring(Vector3.zero, wx, wz, 9.4f, (p, yaw, i) =>
            {
                House(s, brick, p + Vector3.up * y, yaw, 9.3f, s.Rand(10f, 17f), i);
                // the pavement before it
                s.Solid.M = Matrix4x4.TRS(p + Vector3.up * y, Quaternion.Euler(0, yaw, 0), Vector3.one);
                s.Solid.Box(new Vector3(0, 0.07f, 1.4f), new Vector3(9.5f, 0.16f, 2.8f), Kerb, 0.03f);
                switch (i % 4)
                {
                    case 0:   // bins and bags
                        for (int k = 0; k < 3; k++)
                            s.Solid.Turn(new Vector3(-3.4f + k * 0.8f, 0.15f, 0.8f), new[] { (0.28f, 0f, Iron * 2.4f), (0.33f, 0.85f, Iron * 2.4f), (0.35f, 0.88f, Iron * 2.8f), (0.35f, 0.95f, Iron * 2.8f), (0f, 1.04f, Iron * 2.8f) }, 12);
                        break;
                    case 2:   // a container for rubbish
                        s.Solid.Box(new Vector3(2.4f, 0.85f, 1.0f), new Vector3(2.4f, 1.3f, 1.2f), new Color(0.13f, 0.25f, 0.2f), 0.06f);
                        s.Solid.Box(new Vector3(2.4f, 1.56f, 0.95f), new Vector3(2.5f, 0.1f, 1.35f), new Color(0.08f, 0.09f, 0.09f), 0.03f, Quaternion.Euler(-6f, 0, 0));
                        break;
                }
            });
            brick.Done(s.Root, "set brick", Dress.Surface("set/brick") ?? Mats.Shared(new Color(0.4f, 0.22f, 0.17f)));
            int lamps = 0;
            s.Ring(Vector3.zero, wx - 2.9f, wz - 2.9f, 13f, (p, yaw, i) => StreetLamp(s, p + Vector3.up * y, yaw, lamps++ % 3 == 0 && lamps < 16));
            for (int i = 0; i < 16; i++)
            {
                bool ns = s.Rng.Next(2) == 0;
                float e = s.Rng.Next(2) * 2 - 1;
                s.Puddle(new Vector3(ns ? s.Rand(-hx, hx) : e * s.Rand(hx + 1f, hx + 4.5f), y + 0.012f, ns ? e * s.Rand(hz + 1f, hz + 4.5f) : s.Rand(-hz, hz)), s.Rand(1.4f, 3.4f));
            }
            s.Town(Mathf.Max(wx, wz) + 30f, Mathf.Max(wx, wz) + 90f, 46, -2f, 22f, 46f, new Color(1.1f, 1.12f, 1.3f));
        }

        public static void Mow(SetStage s)
        {
            s.Common(Street);
            Block(s, 17f, 13f);
        }

        public static void Lunch(SetStage s)
        {
            foreach (var b in s.Of(new Color(0.93f, 0.83f, 0.55f)))
            {
                s.Taken.Add(b);
                SetStage.Skin(b, "set/sand", 2f, new Color(0.9f, 0.88f, 0.85f));
            }
            s.Common(Street);
            Block(s, 56f, 20f, -0.06f, 7f);
        }

        public static void TeamRats(SetStage s)
        {
            Checks(s, new Color(0.4f, 0.68f, 0.3f), new Color(0.34f, 0.6f, 0.26f));
            Rats(s);
            Block(s, 118f, 24f, -0.06f, 9f);
        }

        static void Rats(SetStage s)
        {
            var st = Street;
            st.Tint = new Color(0.62f, 0.62f, 0.66f);
            s.Common(st);
        }

        public static void LineRats(SetStage s) => Rats(s);

        /// <summary>Line Tower Wars' lanes, built when the players are known.</summary>
        public static void LineRatsLanes(SetStage s)
        {
            float hx = 10f, hz = 10f;
            foreach (var b in s.Boxes)
            {
                if (b.Size.x > 20f && b.Size.y > 1f)
                    hz = Mathf.Max(hz, Mathf.Abs(b.At.z));
                if (b.Size.z > 20f && b.Size.y > 1f)
                    hx = Mathf.Max(hx, Mathf.Abs(b.At.x));
            }
            Checks(s, new Color(0.42f, 0.68f, 0.3f), new Color(0.36f, 0.6f, 0.26f));
            Rats(s);
            Block(s, hx, hz, -0.06f, 9f);
        }

        /// <summary>A lane's tiles, light and dark: paving, so that a cell can still be counted.</summary>
        static void Checks(SetStage s, Color light, Color dark)
        {
            s.Merge(s.Of(light), "set/concrete", 2.4f, new Color(0.62f, 0.62f, 0.64f));
            s.Merge(s.Of(dark), "set/concrete", 2.4f, new Color(0.5f, 0.5f, 0.525f));
        }
    }
}
