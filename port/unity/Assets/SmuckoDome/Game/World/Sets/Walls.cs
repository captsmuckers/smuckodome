using UnityEngine;

namespace SmuckoDome.Game.World.Sets
{
    /// <summary>What stands in a fence's place, each inside the fence's own box.</summary>
    public static class Walls
    {
        static readonly Color Yellow = new Color(0.85f, 0.62f, 0.08f), Black = new Color(0.03f, 0.03f, 0.035f), Steel = new Color(0.27f, 0.28f, 0.30f), Conc = new Color(0.60f, 0.60f, 0.58f);

        /// <summary>Rusty sheet with a pale rail on top.</summary>
        public static void Sheet(SetStage s, SetStage.Box b)
        {
            s.Sheets(b, Scrapyard.Rusty);
            var (w, h, _) = s.Along(b);
            s.Solid.Box(new Vector3(0, h - 0.03f, 0), new Vector3(w, 0.09f, 0.14f), Yellow * 0.8f, 0.02f);
        }

        /// <summary>Concrete barriers, striped on top.</summary>
        public static void Barrier(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            var (len, h, _) = s.Along(b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.2f));
            float w = len / n;
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f - n * 0.5f) * w;
                s.Solid.Box(new Vector3(x, (h - 0.1f) * 0.5f, 0), new Vector3(w - 0.04f, h - 0.1f, 0.18f), Conc * s.Rand(0.9f, 1.05f), 0.04f);
                s.Solid.Box(new Vector3(x, 0.1f, 0), new Vector3(w - 0.04f, 0.2f, 0.34f), Conc * 0.8f, 0.05f);
                for (int k = 0; k < 6; k++)
                    s.Solid.Box(new Vector3(x + (k - 2.5f) * w / 6f, h - 0.06f, 0), new Vector3(w / 6f, 0.14f, 0.2f), (k + i * 6) % 2 == 0 ? Yellow : Black, 0.02f);
            }
        }

        /// <summary>A steel handrail: posts, two bars, a striped kick plate.</summary>
        public static void Rail(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            var (len, h, _) = s.Along(b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.6f));
            for (int i = 0; i <= n; i++)
                s.Solid.Box(new Vector3((i - n * 0.5f) * len / n, h * 0.5f, 0), new Vector3(0.09f, h, 0.09f), Steel, 0.02f);
            foreach (float y in new[] { 0.62f, 1f })
                s.Solid.Box(new Vector3(0, h * y - 0.04f, 0), new Vector3(len, 0.08f, 0.1f), y == 1f ? Yellow : Steel, 0.03f);
            int k = Mathf.Max(2, Mathf.RoundToInt(len / 0.45f));
            for (int i = 0; i < k; i++)
                s.Solid.Box(new Vector3((i + 0.5f - k * 0.5f) * len / k, 0.14f, 0), new Vector3(len / k, 0.28f, 0.05f), i % 2 == 0 ? Yellow * 0.8f : Black, 0f);
        }

        /// <summary>A club's low wall: a tufted leather back, a brass foot, a neon tube along the top.</summary>
        public static void Banquette(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            var (len, h, _) = s.Along(b);
            var hide = new Color(0.36f, 0.05f, 0.08f);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.62f));
            for (int i = 0; i < n; i++)
                s.Solid.Box(new Vector3((i + 0.5f - n * 0.5f) * len / n, 0.2f + (h - 0.3f) * 0.5f, 0), new Vector3(len / n - 0.015f, h - 0.3f, 0.2f), hide * s.Rand(0.9f, 1.1f), 0.07f);
            s.Solid.Box(new Vector3(0, 0.1f, 0), new Vector3(len, 0.2f, 0.16f), new Color(0.06f, 0.05f, 0.06f), 0.02f);
            s.Solid.Box(new Vector3(0, 0.21f, 0), new Vector3(len, 0.03f, 0.22f), new Color(0.75f, 0.52f, 0.2f), 0.01f);
            s.Solid.Box(new Vector3(0, h - 0.06f, 0), new Vector3(len, 0.08f, 0.2f), new Color(0.05f, 0.045f, 0.05f), 0.02f);
            s.Glow.M = s.Solid.M;
            s.Glow.Box(new Vector3(0, h, 0), new Vector3(len - 0.1f, 0.05f, 0.05f), Club.Neon[s.Rng.Next(2)] * 2.6f, 0f);
        }

        /// <summary>Boards and steel posts.</summary>
        public static void Boards(SetStage s, SetStage.Box b)
        {
            SetStage.Skin(b, "set/planks", 1.6f, new Color(1.9f, 1.7f, 1.5f));
            var (len, h, _) = s.Along(b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
            for (int i = 0; i <= n; i++)
                s.Solid.Box(new Vector3((i - n * 0.5f) * len / n, h * 0.5f + 0.03f, 0), new Vector3(0.12f, h + 0.06f, 0.24f), Steel, 0.02f);
            s.Solid.Box(new Vector3(0, h, 0), new Vector3(len, 0.07f, 0.24f), Yellow * 0.75f, 0.02f);
        }

        /// <summary>Brick with a stone cap.</summary>
        public static void Brick(SetStage s, SetStage.Box b)
        {
            SetStage.Skin(b, "set/brick", 2f, new Color(0.95f, 0.9f, 0.9f));
            var (len, h, d) = s.Along(b);
            s.Solid.Box(new Vector3(0, h + 0.02f, 0), new Vector3(len + 0.06f, 0.12f, d + 0.1f), new Color(0.27f, 0.26f, 0.26f), 0.03f);
        }

        /// <summary>A palisade: split logs, sharpened, two iron bands.</summary>
        public static void Stakes(SetStage s, SetStage.Box b)
        {
            SetStage.Hide(b);
            var (len, h, _) = s.Along(b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.3f));
            for (int i = 0; i < n; i++)
            {
                var c = Color.Lerp(new Color(0.30f, 0.19f, 0.11f), new Color(0.42f, 0.30f, 0.19f), s.Rand(0, 1));
                float r = len / n * 0.5f, t = h * s.Rand(0.92f, 1.04f);
                s.Solid.Turn(new Vector3((i + 0.5f - n * 0.5f) * len / n, 0, 0), new[] { (r, 0f, c), (r, t - 0.16f, c), (0f, t + 0.05f, Color.Lerp(c, new Color(0.7f, 0.56f, 0.38f), 0.6f)) }, 7);
            }
            foreach (float y in new[] { 0.3f, 0.75f })
                s.Solid.Box(new Vector3(0, h * y, 0), new Vector3(len, 0.07f, len / n + 0.05f), new Color(0.12f, 0.12f, 0.13f), 0.01f);
        }
    }
}
