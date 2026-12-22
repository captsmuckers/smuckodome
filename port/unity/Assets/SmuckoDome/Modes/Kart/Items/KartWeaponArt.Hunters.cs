using UnityEngine;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>The code-made weapons of wave 2 (some have a pack's model instead: ThirdPartySetup.KartItems.cs).</summary>
    public static partial class KartWeaponArt
    {
        static void Revolver(KartKit k)
        {
            k.Rod(V(0, 0.08f, 0.02f), V(0, 0.08f, 0.6f), 0.05f, Steel);
            k.Box(V(0, 0.15f, 0.3f), V(0.04f, 0.04f, 0.56f), Steel);
            k.Box(V(0, 0.19f, 0.56f), V(0.03f, 0.05f, 0.05f), Red);
            k.Turn(V(0, 0.06f, -0.2f), Vector3.forward, Dark, 12, P(0.11f, 0f), P(0.13f, 0.02f), P(0.13f, 0.2f), P(0.11f, 0.22f));
            k.Box(V(0, 0.04f, -0.22f), V(0.09f, 0.2f, 0.12f), Steel);
            k.Box(V(0, -0.2f, -0.32f), V(0.1f, 0.4f, 0.16f), Wood, Quaternion.Euler(20, 0, 0));
            k.Link(V(0, -0.09f, -0.08f), Quaternion.Euler(0, 90, 0), 0.2f, 0.18f, 0.018f, Steel);
        }

        /// <summary>Two gas bottles strapped together, a fat nozzle out the back with its pilot light burning.</summary>
        static void Flamer(KartKit k)
        {
            foreach (float s in new[] { -0.17f, 0.17f })
            {
                k.Turn(V(s, -0.5f, 0.05f), Vector3.up, Red, 12, P(0.13f, 0f), P(0.16f, 0.04f), P(0.16f, 0.62f), P(0.09f, 0.76f), P(0.05f, 0.8f));
                k.Turn(V(s, -0.3f, 0.05f), Vector3.up, Brass, 12, P(0.166f, 0f), P(0.166f, 0.09f));
            }
            k.Rod(V(-0.17f, 0.34f, 0.05f), V(0.17f, 0.34f, 0.05f), 0.035f, Dark);
            k.Rod(V(0, 0.34f, 0.05f), V(0, 0.12f, -0.22f), 0.045f, Dark);
            k.Rod(V(0, 0.12f, -0.2f), V(0, 0.12f, -0.62f), 0.075f, Steel, 0.1f);
            k.Rod(V(0, 0.12f, -0.62f), V(0, 0.12f, -0.72f), 0.16f, Dark, 0.18f);
            k.Add(KartKit.Flame, Matrix4x4.TRS(V(0, 0.12f, -0.7f), Quaternion.Euler(-90, 0, 0), V(0.55f, 0.34f, 0.55f)), new Color(0.2f, 0.6f, 1f));
        }

        /// <summary>CLINGY, nose to +Z: a fat little missile that can't wait to meet you.</summary>
        public static void Clingy(KartKit k)
        {
            var pink = new Color(1f, 0.33f, 0.42f);
            k.Turn(V(0, 0, -0.42f), Vector3.forward, pink, 16, P(0.12f, 0f), P(0.22f, 0.1f), P(0.27f, 0.34f), P(0.27f, 0.58f), P(0.2f, 0.78f), P(0.08f, 0.9f), P(0f, 0.92f));
            k.Turn(V(0, 0, -0.24f), Vector3.forward, Bone, 16, P(0.262f, 0f), P(0.275f, 0.07f));
            for (int i = 0; i < 4; i++)
                k.Box(Quaternion.Euler(0, 0, i * 90 + 45) * V(0.3f, 0, -0.36f), V(0.26f, 0.05f, 0.26f), Red, Quaternion.Euler(0, 0, i * 90 + 45) * Quaternion.Euler(0, 24, 0), 0.015f);
            k.Rod(V(0, 0, -0.42f), V(0, 0, -0.5f), 0.1f, Dark, 0.15f);
            // eyes: big, white, too close together, and brows
            foreach (float s in new[] { -1f, 1f })
            {
                k.Add(KartKit.Ball, Matrix4x4.TRS(V(0.105f * s, 0.18f, 0.24f), Quaternion.identity, V(0.2f, 0.22f, 0.2f)), Bone);
                k.Add(KartKit.Ball, Matrix4x4.TRS(V(0.085f * s, 0.2f, 0.325f), Quaternion.identity, V(0.09f, 0.11f, 0.07f)), Black);
                k.Box(V(0.12f * s, 0.31f, 0.27f), V(0.19f, 0.045f, 0.06f), Dark, Quaternion.Euler(0, 0, -20f * s), 0.01f);
            }
            // a grin full of teeth, right round the front
            for (int i = -4; i <= 4; i++)
            {
                float a = i * 14f;
                var r = Quaternion.Euler(0, 0, 180f + a);
                k.Box(r * V(0, 0.225f, 0) + V(0, 0, 0.27f), V(0.075f, 0.04f, 0.12f), Black, r, 0.005f);
                k.Rod(r * V(0, 0.235f, 0) + V(0, 0, 0.31f), r * V(0, 0.25f, 0) + V(0, 0, 0.2f), 0.032f, Bone, 0.004f, 4);
            }
        }

        /// <summary>A gunship, nose to +Z (the stand-in; and small on a kart, for whoever has it on call).</summary>
        static void Heli(KartKit k)
        {
            var olive = new Color(0.34f, 0.42f, 0.24f);
            k.Turn(V(0, 0, -0.22f), Vector3.forward, olive, 12, P(0.05f, 0f), P(0.12f, 0.12f), P(0.13f, 0.4f), P(0.09f, 0.58f), P(0f, 0.66f));
            k.Rod(V(0, 0.03f, -0.15f), V(0, 0.06f, -0.56f), 0.05f, olive, 0.02f);
            k.Box(V(0, 0.13f, -0.55f), V(0.02f, 0.18f, 0.1f), olive);
            k.Turn(V(0, 0.045f, 0.2f), Vector3.forward, new Color(0.3f, 0.75f, 0.95f), 10, P(0.09f, 0f), P(0.075f, 0.12f), P(0f, 0.2f));
            k.Rod(V(0, 0.1f, 0f), V(0, 0.22f, 0f), 0.03f, Dark);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Box(V(0.17f * s, -0.02f, 0f), V(0.14f, 0.02f, 0.12f), olive);
                k.Rod(V(0.23f * s, -0.04f, -0.09f), V(0.23f * s, -0.04f, 0.14f), 0.035f, Red);
                k.Rod(V(0.09f * s, -0.17f, -0.18f), V(0.09f * s, -0.17f, 0.24f), 0.012f, Dark);
            }
        }

        /// <summary>Its blades, 1 across.</summary>
        public static void Rotor(KartKit k)
        {
            for (int i = 0; i < 4; i++)
                k.Box(Quaternion.Euler(0, i * 90, 0) * V(0, 0, 0.26f), V(0.045f, 0.008f, 0.48f), Dark, Quaternion.Euler(0, i * 90, 0), 0f);
            k.Rod(V(0, -0.02f, 0), V(0, 0.02f, 0), 0.04f, Steel);
        }

        /// <summary>What it drops, nose to +Z.</summary>
        public static void Bomb(KartKit k)
        {
            k.Turn(V(0, 0, -0.35f), Vector3.forward, Dark, 12, P(0.06f, 0f), P(0.2f, 0.2f), P(0.22f, 0.45f), P(0.12f, 0.68f), P(0f, 0.75f));
            k.Turn(V(0, 0, 0.02f), Vector3.forward, Brass, 12, P(0.224f, 0f), P(0.224f, 0.07f));
            for (int i = 0; i < 4; i++)
                k.Box(Quaternion.Euler(0, 0, i * 90) * V(0.14f, 0, -0.4f), V(0.2f, 0.03f, 0.2f), Red, Quaternion.Euler(0, 0, i * 90), 0.01f);
        }

        static void Safe(KartKit k)
        {
            var steel = new Color(0.36f, 0.44f, 0.56f);
            k.Box(V(0, 0, 0), V(0.9f, 1f, 0.85f), steel, null, 0.06f);
            foreach (float s in new[] { -1f, 1f })   // a door each side: it's seen from both
            {
                k.Box(V(0, 0, 0.43f * s), V(0.72f, 0.82f, 0.05f), new Color(0.5f, 0.58f, 0.7f));
                k.Turn(V(0.02f, 0.06f, 0.45f * s), V(0, 0, s), Brass, 14, P(0.17f, 0f), P(0.17f, 0.04f), P(0.05f, 0.05f), P(0.05f, 0.1f));
                for (int i = 0; i < 3; i++)
                    k.Rod(V(0.02f, 0.06f, 0.54f * s), V(0.02f, 0.06f, 0.54f * s) + Quaternion.Euler(0, 0, i * 120) * V(0, 0.22f, 0), 0.025f, Brass);
                foreach (float y in new[] { -0.28f, 0.28f })
                    k.Rod(V(-0.4f, y - 0.07f, 0.44f * s), V(-0.4f, y + 0.07f, 0.44f * s), 0.05f, Dark);
            }
            foreach (float x in new[] { -0.34f, 0.34f })
                foreach (float z in new[] { -0.3f, 0.3f })
                    k.Rod(V(x, -0.56f, z), V(x, -0.48f, z), 0.07f, Dark);
        }

        /// <summary>Three grenades taped round a clock.</summary>
        static void Sticky(KartKit k)
        {
            for (int i = 0; i < 3; i++)
            {
                var o = Quaternion.Euler(0, i * 120, 0) * V(0, 0, 0.2f);
                k.Turn(o + V(0, -0.36f, 0), Vector3.up, new Color(0.35f, 0.55f, 0.2f), 12, P(0.08f, 0f), P(0.18f, 0.1f), P(0.2f, 0.28f), P(0.16f, 0.46f), P(0.07f, 0.54f));
                k.Rod(o + V(0, 0.18f, 0), o + V(0, 0.32f, 0), 0.05f, Steel);
                k.Box(o * 1.35f + V(0, 0.2f, 0), V(0.05f, 0.26f, 0.05f), Brass, Quaternion.Euler(0, i * 120, 0) * Quaternion.Euler(12, 0, 0));
            }
            foreach (float y in new[] { -0.16f, 0.02f })
                k.Turn(V(0, y, 0), Vector3.up, new Color(0.75f, 0.75f, 0.78f), 14, P(0.39f, 0f), P(0.395f, 0.04f), P(0.39f, 0.08f));
            k.Rod(V(0, 0.2f, 0), V(0, 0.4f, 0), 0.13f, Bone, -1f, 14);
            k.Rod(V(0, 0.4f, 0), V(0, 0.42f, 0), 0.11f, Red, -1f, 14);
        }

        static void SmokeCan(KartKit k)
        {
            var c = new Color(0.55f, 0.6f, 0.66f);
            k.Turn(V(0, -0.5f, 0), Vector3.up, c, 14, P(0.2f, 0f), P(0.22f, 0.03f), P(0.22f, 0.7f), P(0.16f, 0.76f));
            k.Turn(V(0, -0.2f, 0), Vector3.up, new Color(0.7f, 0.35f, 0.85f), 14, P(0.226f, 0f), P(0.226f, 0.18f));
            k.Rod(V(0, 0.24f, 0), V(0, 0.42f, 0), 0.08f, Dark);
            k.Box(V(0.13f, 0.28f, 0), V(0.05f, 0.36f, 0.07f), Steel, Quaternion.Euler(0, 0, 12));
            k.Link(V(-0.14f, 0.4f, 0), Quaternion.identity, 0.16f, 0.16f, 0.018f, Brass);
        }
    }
}
