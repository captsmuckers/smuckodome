using UnityEngine;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>Sunny Boardwalk's rail: an arch of the old pier's ironwork, white paint and bulbs, a scallop at its crown; every weapon hangs on a brass fish hook as long as
    /// your arm, on a tarred line with a float on it.</summary>
    public sealed partial class KartRailTheme
    {
        static readonly Color PierWhite = new Color(0.95f, 0.92f, 0.85f), PierTeal = new Color(0.1f, 0.42f, 0.44f), PierRed = new Color(0.86f, 0.3f, 0.22f), BulbWarm = new Color(1f, 0.8f, 0.42f);

        public static readonly KartRailTheme PierArch = new KartRailTheme { Post = PierPost, Beam = PierBeam, Head = Float, Line = TarredPost, Holder = FishHook, Height = 4.8f };

        static void PierPost(KartKit k, Vector3 foot, float h, Vector3 road)
        {
            // a cast-iron column on a barber's pole of a foot
            k.Turn(foot, Vector3.up, PierTeal, 12, new Vector2(0.42f, 0f), new Vector2(0.42f, 0.22f), new Vector2(0.3f, 0.34f));
            for (int i = 0; i < 6; i++)
                k.Rod(foot + Vector3.up * (0.34f + 0.24f * i), foot + Vector3.up * (0.58f + 0.24f * i), 0.19f, i % 2 == 0 ? PierRed : PierWhite, -1f, 12);
            k.Turn(foot + Vector3.up * 1.76f, Vector3.up, Brass, 12, new Vector2(0.19f, 0f), new Vector2(0.28f, 0.07f), new Vector2(0.19f, 0.16f));
            k.Rod(foot + Vector3.up * 1.85f, foot + Vector3.up * (h + 0.3f), 0.12f, PierWhite, 0.1f, 10);
            // a scroll in the corner, a globe on its head
            Vector3 was = foot + Vector3.up * (h - 1.1f) + road * 0.12f;
            for (int i = 1; i <= 8; i++)
            {
                float a = i / 8f * Mathf.PI * 0.5f;
                var p = foot + Vector3.up * (h - 1.1f + 1.05f * Mathf.Sin(a)) + road * (0.12f + 1.05f * (1f - Mathf.Cos(a)));
                k.Rod(was, p, 0.055f, PierTeal, -1f, 6);
                was = p;
            }
            k.Turn(foot + Vector3.up * (h + 0.3f), Vector3.up, Brass, 12, new Vector2(0.1f, 0f), new Vector2(0.22f, 0.08f), new Vector2(0.12f, 0.16f));
            k.Add(KartKit.Ball, Matrix4x4.TRS(foot + Vector3.up * (h + 0.7f), Quaternion.identity, Vector3.one * 0.5f), BulbWarm);
        }

        static void PierBeam(KartKit k, Vector3 a, Vector3 b)
        {
            var d = (b - a).normalized;
            float len = (b - a).magnitude;
            k.Rod(a, b, 0.09f, PierWhite, -1f, 8);
            // the arch over it, struts between, a bulb wherever they meet
            Vector3 Arc(float u) => Vector3.Lerp(a, b, u) + Vector3.up * (0.35f + 1.15f * Mathf.Sin(u * Mathf.PI));
            int n = Mathf.Max(8, Mathf.RoundToInt(len / 0.8f));
            for (int i = 0; i < n; i++)
            {
                float u0 = i / (float)n, u1 = (i + 1) / (float)n;
                k.Rod(Arc(u0), Arc(u1), 0.075f, PierTeal, -1f, 7);
                k.Rod(Vector3.Lerp(a, b, u0), Arc(i % 2 == 0 ? u1 : u0), 0.035f, PierWhite, -1f, 5);
                k.Add(KartKit.Ball, Matrix4x4.TRS(Arc(u0) + Vector3.up * 0.14f, Quaternion.identity, Vector3.one * 0.2f), i % 3 == 1 ? new Color(1f, 0.35f, 0.22f) : i % 7 == 5 ? new Color(0.45f, 0.4f, 0.36f) : BulbWarm);
            }
            // the scallop on its crown, both ways
            var top = Arc(0.5f) + Vector3.up * 0.1f;
            for (int i = 0; i < 9; i++)
            {
                float t = Mathf.Lerp(-1.15f, 1.15f, i / 8f);
                var o = d * Mathf.Sin(t) + Vector3.up * Mathf.Cos(t);
                k.Rod(top, top + o * (0.75f - 0.1f * Mathf.Abs(t)), 0.05f, i % 2 == 0 ? new Color(0.95f, 0.62f, 0.52f) : PierWhite, 0.12f, 6);
            }
        }

        static void Float(KartKit k, Vector3 at, Vector3 along)
        {
            k.Turn(at - along * 0.09f, along, Brass, 12, new Vector2(0.2f, 0f), new Vector2(0.2f, 0.18f));
            k.Turn(at + Vector3.down * 0.42f, Vector3.up, PierWhite, 12, new Vector2(0f, 0f), new Vector2(0.13f, 0.08f), new Vector2(0.16f, 0.16f));
            k.Turn(at + Vector3.down * 0.26f, Vector3.up, PierRed, 12, new Vector2(0.16f, 0f), new Vector2(0.13f, 0.08f), new Vector2(0.03f, 0.18f));
        }

        static void TarredPost(KartKit k, float len)
        {
            k.Rod(Vector3.zero, Vector3.down * len, 0.035f, new Color(0.24f, 0.18f, 0.14f), -1f, 6);
            for (int i = 0; i < 3; i++)
                k.Rod(Vector3.down * (len * (0.45f + 0.05f * i)), Vector3.down * (len * (0.47f + 0.05f * i)), 0.07f, Rope, -1f, 8);
        }

        /// <summary>A big brass hook: an eye, a long shank, round under the weapon, a barbed point up in front.</summary>
        static void FishHook(KartKit k)
        {
            k.Link(V(0f, 1.02f, 0.24f), Quaternion.Euler(0f, 90f, 0f), 0.24f, 0.24f, 0.045f, Brass);
            k.Rod(V(0f, 0.92f, 0.24f), V(0f, -0.35f, 0.3f), 0.055f, Brass, -1f, 8);
            Vector3 was = V(0f, -0.35f, 0.3f);
            for (int i = 1; i <= 12; i++)
            {
                float a = i / 12f * 200f * Mathf.Deg2Rad;
                var p = V(0f, -0.35f - 0.5f * Mathf.Sin(a), -0.12f + 0.42f * Mathf.Cos(a));
                k.Rod(was, p, 0.055f, Brass, -1f, 8);
                was = p;
            }
            k.Rod(was, was + V(0f, 0.32f, -0.03f), 0.055f, Brass, 0.004f, 8);
            k.Rod(was + V(0f, 0.12f, 0f), was + V(0f, -0.02f, 0.16f), 0.035f, Brass, 0.004f, 6);
        }
    }
}
