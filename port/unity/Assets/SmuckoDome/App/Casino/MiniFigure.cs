using System;
using UnityEngine;
using V2 = UnityEngine.Vector2;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// A hand-tall painted figure on the Rec Room's machines (2026-12-23): a grown man with joints, one mesh on twelve bones, posed by code.
    /// 1 unit tall, standing on the origin, facing +Z. <see cref="Kind.Walker"/>: a trench coat, a hat, his tie pulled loose, a bottle: on his way home from the bar.
    /// <see cref="Kind.Climber"/>: a work jacket, boots, a pack with a rope, a helmet with its lamp lit (Climb).
    /// </summary>
    internal sealed class MiniFigure
    {
        public enum Kind { Walker, Climber }

        /// <summary>A pose: degrees; arms and legs swing forward for plus; Out: away from the body; Sink: the hips down (units).</summary>
        public struct Pose
        {
            public float Lean, Twist, Nod, ArmL, ArmR, OutL, OutR, ElbowL, ElbowR, LegL, LegR, KneeL, KneeR, Sink;

            public static Pose Mix(Pose a, Pose b, float k)
            {
                float M(float x, float y) => x + (y - x) * k;
                return new Pose
                {
                    Lean = M(a.Lean, b.Lean), Twist = M(a.Twist, b.Twist), Nod = M(a.Nod, b.Nod), ArmL = M(a.ArmL, b.ArmL), ArmR = M(a.ArmR, b.ArmR),
                    OutL = M(a.OutL, b.OutL), OutR = M(a.OutR, b.OutR), ElbowL = M(a.ElbowL, b.ElbowL), ElbowR = M(a.ElbowR, b.ElbowR), LegL = M(a.LegL, b.LegL),
                    LegR = M(a.LegR, b.LegR), KneeL = M(a.KneeL, b.KneeL), KneeR = M(a.KneeR, b.KneeR), Sink = M(a.Sink, b.Sink),
                };
            }
        }

        /// <summary>Standing easy, breathing (t: seconds).</summary>
        public static Pose Stand(float t) => new Pose
        {
            Lean = 1.5f + Mathf.Sin(t * 1.7f), Twist = Mathf.Sin(t * 0.6f) * 5f, Nod = Mathf.Sin(t * 0.9f) * 4f, ArmL = 4f + Mathf.Sin(t * 1.7f) * 2f, ArmR = 3f, OutL = 9f, OutR = 9f,
            ElbowL = 14f, ElbowR = 10f, LegL = 3f, LegR = -3f, KneeL = 2f, KneeR = 3f,
        };

        /// <summary>Standing after a long evening: a slow roll from the ankles, his chin down (t: seconds).</summary>
        public static Pose Tipsy(float t)
        {
            var q = Stand(t);
            q.Lean = 5f + Mathf.Sin(t * 0.8f) * 5f;
            q.Nod = 14f + Mathf.Sin(t * 0.55f) * 7f;
            q.Twist = Mathf.Sin(t * 0.45f) * 9f;
            q.ArmL = 14f + Mathf.Sin(t * 0.8f) * 10f;
            q.OutL = 20f + Mathf.Sin(t * 0.7f) * 8f;
            q.LegL = 7f;
            q.LegR = -6f;
            return q;
        }

        /// <summary>A stride: phase in whole steps' pairs (1 = left and right once).</summary>
        public static Pose Walk(float phase)
        {
            float a = phase * Mathf.PI * 2f, s = Mathf.Sin(a), c = Mathf.Cos(a);
            return new Pose
            {
                Lean = 7f, Twist = s * 7f, ArmL = -s * 34f, ArmR = s * 26f, OutL = 8f, OutR = 9f, ElbowL = 32f, ElbowR = 16f,
                LegL = s * 34f, LegR = -s * 34f, KneeL = Mathf.Max(0f, c) * 52f + 4f, KneeR = Mathf.Max(0f, -c) * 52f + 4f, Sink = 0.012f + 0.016f * Mathf.Abs(s),
            };
        }

        public static readonly Pose Reach = new Pose { Lean = -4f, Nod = -18f, ArmL = 168f, ArmR = 150f, OutL = 10f, OutR = 12f, ElbowL = 14f, ElbowR = 30f, LegL = 74f, LegR = -6f, KneeL = 88f, KneeR = 12f };
        public static readonly Pose Pull = new Pose { Lean = 24f, Nod = -12f, ArmL = 62f, ArmR = 58f, OutL = 22f, OutR = 22f, ElbowL = 70f, ElbowR = 70f, LegL = 88f, LegR = 30f, KneeL = 100f, KneeR = 62f, Sink = 0.10f };
        public static readonly Pose Falling = new Pose { Lean = -10f, Nod = 12f, ArmL = 128f, ArmR = 112f, OutL = 44f, OutR = 52f, ElbowL = 26f, ElbowR = 34f, LegL = 46f, LegR = 18f, KneeL = 42f, KneeR = 30f };
        public static readonly Pose Flat = new Pose { Lean = 2f, Nod = -4f, Twist = 6f, ArmL = 40f, ArmR = 8f, OutL = 62f, OutR = 48f, ElbowL = 40f, ElbowR = 22f, LegL = 10f, LegR = 2f, KneeL = 24f, KneeR = 6f };
        public static readonly Pose Rope = new Pose { Lean = -14f, Nod = 16f, ArmL = 150f, ArmR = 62f, OutL = 6f, OutR = 10f, ElbowL = 24f, ElbowR = 40f, LegL = 58f, LegR = 66f, KneeL = 30f, KneeR = 44f };
        public static readonly Pose Cheer = new Pose { Lean = -4f, Nod = -10f, ArmL = 160f, ArmR = 158f, OutL = 26f, OutR = 26f, ElbowL = 18f, ElbowR = 18f, LegL = 6f, LegR = -6f, KneeL = 4f, KneeR = 4f };

        const float HipY = 0.485f;
        public readonly Transform T;
        readonly Transform _hips, _torso, _head;
        readonly Transform[] _arm = new Transform[2], _fore = new Transform[2], _leg = new Transform[2], _shin = new Transform[2];

        public MiniFigure(Transform parent, string name, Kind kind, float tall)
        {
            T = new GameObject(name).transform;
            T.SetParent(parent, false);
            Transform B(string n, Transform p, Vector3 at)
            {
                var b = new GameObject(n).transform;
                b.SetParent(p, false);
                b.position = at;
                return b;
            }
            // (built standing at the world's origin, unit tall, then put in its place)
            T.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var ps = parent.lossyScale;
            T.localScale = new Vector3(1f / ps.x, 1f / ps.y, 1f / ps.z);
            _hips = B("hips", T, new Vector3(0, HipY, 0));
            _torso = B("torso", _hips, new Vector3(0, HipY + 0.02f, 0));
            _head = B("head", _torso, new Vector3(0, 0.80f, 0.004f));
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                _arm[i] = B("arm", _torso, new Vector3(s * 0.128f, 0.745f, 0));
                _fore[i] = B("fore", _arm[i], new Vector3(s * 0.140f, 0.595f, 0));
                _leg[i] = B("leg", _hips, new Vector3(s * 0.058f, 0.475f, 0));
                _shin[i] = B("shin", _leg[i], new Vector3(s * 0.060f, 0.255f, 0));
            }
            var bones = new[] { _hips, _torso, _head, _arm[0], _arm[1], _fore[0], _fore[1], _leg[0], _leg[1], _shin[0], _shin[1] };
            var p = new WingPile();
            Dress(p, kind);
            p.Tint(0, (v, n, c) => new Color(c.r, c.g, c.b, 1f));
            p.PutOn(T, bones, name + " skin");
            T.SetParent(parent, false);
            T.localPosition = Vector3.zero;
            T.localRotation = Quaternion.identity;
            T.localScale = Vector3.one * tall;
        }

        static void Dress(WingPile p, Kind kind)
        {
            bool walker = kind == Kind.Walker;
            var m = WingMats.Paint;
            Color skin = new Color(0.72f, 0.46f, 0.33f), coat = walker ? new Color(0.66f, 0.50f, 0.30f) : new Color(0.62f, 0.13f, 0.06f), dark = coat * 0.55f,
                pants = walker ? new Color(0.10f, 0.11f, 0.15f) : new Color(0.17f, 0.20f, 0.27f), shoe = walker ? new Color(0.05f, 0.03f, 0.025f) : new Color(0.25f, 0.14f, 0.07f),
                hair = new Color(0.09f, 0.05f, 0.03f), strap = new Color(0.12f, 0.07f, 0.04f);
            dark.a = 1f;
            // hips: the coat's skirt, or the trousers' seat with a harness
            p.Bone = 0;
            if (walker)
                p.Lathe(m, new[] { new V2(0.128f, 0.275f), new V2(0.150f, 0.262f), new V2(0.152f, 0.275f), new V2(0.128f, 0.38f), new V2(0.108f, 0.47f), new V2(0.102f, 0.515f) }, Vector3.zero, coat, null, 18, i => i < 2 ? dark : coat, 0.78f);
            else
            {
                p.Ball(m, 0.105f, new Vector3(0, 0.485f, 0), pants, new Vector3(1.02f, 0.72f, 0.78f), 16);
                p.Lathe(m, new[] { new V2(0.108f, 0.505f), new V2(0.114f, 0.512f), new V2(0.114f, 0.532f), new V2(0.108f, 0.54f) }, Vector3.zero, strap, null, 18, null, 0.80f);
            }
            // torso: broad at the shoulders
            p.Bone = 1;
            p.Lathe(m, new[] { new V2(0.100f, 0.49f), new V2(0.103f, 0.52f), new V2(0.108f, 0.58f), new V2(0.128f, 0.67f), new V2(0.137f, 0.725f), new V2(0.122f, 0.768f), new V2(0.078f, 0.797f), new V2(0.045f, 0.806f) }, Vector3.zero, coat, null, 20, null, 0.72f);
            if (walker)
            {
                p.Lathe(m, new[] { new V2(0.106f, 0.508f), new V2(0.111f, 0.514f), new V2(0.111f, 0.534f), new V2(0.106f, 0.54f) }, Vector3.zero, strap, null, 18, null, 0.76f);
                p.Box(m, new Vector3(0.034f, 0.034f, 0.012f), new Vector3(0, 0.524f, 0.086f), new Color(0.75f, 0.55f, 0.2f), null, 0.003f);
                // the shirt's V, a tie, the turned-up collar
                p.Quad(m, new Vector3(-0.034f, 0.782f, 0.074f), new Vector3(0.034f, 0.782f, 0.074f), new Vector3(0.004f, 0.62f, 0.092f), new Vector3(-0.004f, 0.62f, 0.092f), new Vector3(0, 0.1f, 1f), new Color(0.85f, 0.82f, 0.75f));
                p.Quad(m, new Vector3(-0.010f, 0.775f, 0.081f), new Vector3(0.010f, 0.775f, 0.081f), new Vector3(0.020f, 0.640f, 0.097f), new Vector3(0.006f, 0.636f, 0.097f), new Vector3(0, 0.1f, 1f), new Color(0.45f, 0.03f, 0.05f));
                foreach (float s in new[] { -1f, 1f })
                    p.Box(m, new Vector3(0.040f, 0.150f, 0.016f), new Vector3(s * 0.044f, 0.70f, 0.090f), dark, Quaternion.Euler(-6f, 0, s * -17f), 0.005f);
                p.Lathe(m, new[] { new V2(0.066f, 0.782f), new V2(0.074f, 0.832f), new V2(0.066f, 0.834f), new V2(0.058f, 0.79f) }, new Vector3(0, 0, -0.006f), dark, null, 16);
            }
            else
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    p.Tube(m, new[] { new Vector3(s * 0.075f, 0.79f, -0.05f), new Vector3(s * 0.082f, 0.80f, 0.02f), new Vector3(s * 0.082f, 0.74f, 0.085f), new Vector3(s * 0.078f, 0.62f, 0.085f), new Vector3(s * 0.082f, 0.52f, 0.06f) }, 0.012f, strap, 6);
                    p.Box(m, new Vector3(0.055f, 0.05f, 0.014f), new Vector3(s * 0.058f, 0.655f, 0.084f), dark, null, 0.004f);
                }
                p.Box(m, new Vector3(0.17f, 0.21f, 0.085f), new Vector3(0, 0.67f, -0.128f), new Color(0.13f, 0.20f, 0.11f), null, 0.022f);
                p.Rod(m, new Vector3(-0.105f, 0.80f, -0.125f), new Vector3(0.105f, 0.80f, -0.125f), 0.030f, 0.030f, new Color(0.42f, 0.30f, 0.16f), 12, true);
                var loop = new Vector3[17];
                for (int i = 0; i < loop.Length; i++)
                    loop[i] = new Vector3(Mathf.Cos(i * Mathf.PI / 8f) * 0.052f, 0.655f + Mathf.Sin(i * Mathf.PI / 8f) * 0.070f, -0.178f);
                p.Tube(m, loop, 0.012f, new Color(0.82f, 0.66f, 0.30f), 6);
                p.Lathe(m, new[] { new V2(0.060f, 0.782f), new V2(0.064f, 0.815f), new V2(0.054f, 0.82f) }, Vector3.zero, dark, null, 14);
            }
            // the head
            p.Bone = 2;
            p.Rod(m, new Vector3(0, 0.79f, 0), new Vector3(0, 0.84f, 0.004f), 0.034f, 0.034f, skin, 12);
            p.Ball(m, 0.068f, new Vector3(0, 0.885f, 0.006f), skin, new Vector3(0.92f, 1.10f, 1.0f), 18);
            p.Ball(m, 0.050f, new Vector3(0, 0.852f, 0.022f), skin, new Vector3(0.95f, 0.72f, 0.92f), 14);
            p.Ball(m, 0.013f, new Vector3(0, 0.880f, 0.077f), skin * 0.94f, new Vector3(0.8f, 1.2f, 1f), 8);
            foreach (float s in new[] { -1f, 1f })
            {
                p.Ball(m, 0.015f, new Vector3(s * 0.065f, 0.882f, 0.004f), skin * 0.9f, new Vector3(0.5f, 1.2f, 0.9f), 8);
                p.Ball(m, 0.0085f, new Vector3(s * 0.026f, 0.892f, 0.066f), new Color(0.02f, 0.02f, 0.02f), null, 8);
                p.Box(m, new Vector3(0.026f, 0.007f, 0.010f), new Vector3(s * 0.026f, 0.908f, 0.067f), hair, Quaternion.Euler(0, s * 14f, s * -6f), 0.002f);
            }
            if (walker)
            {
                p.Box(m, new Vector3(0.036f, 0.009f, 0.014f), new Vector3(0, 0.862f, 0.069f), hair, null, 0.003f);   // (a moustache)
                p.Ball(m, 0.069f, new Vector3(0, 0.89f, -0.010f), hair, new Vector3(0.94f, 1.0f, 0.95f), 16);
                var hat = new Color(0.17f, 0.11f, 0.075f);
                var tip = Quaternion.Euler(4f, 0, 5f);
                p.Lathe(m, new[] { new V2(0.066f, 0.0f), new V2(0.118f, -0.008f), new V2(0.126f, 0.0f), new V2(0.118f, 0.006f), new V2(0.073f, 0.010f), new V2(0.073f, 0.010f), new V2(0.071f, 0.034f), new V2(0.071f, 0.034f), new V2(0.066f, 0.075f), new V2(0.050f, 0.088f), new V2(0.022f, 0.080f), new V2(0, 0.076f) },
                    new Vector3(0, 0.922f, 0), hat, tip, 22, i => i == 5 || i == 6 ? new Color(0.03f, 0.02f, 0.02f) : hat, 1.12f);
            }
            else
            {
                p.Ball(m, 0.055f, new Vector3(0, 0.850f, 0.020f), hair, new Vector3(1.0f, 0.82f, 0.90f), 14);   // (a full beard)
                p.Ball(m, 0.020f, new Vector3(0, 0.868f, 0.066f), skin * 0.8f, new Vector3(1.1f, 0.3f, 0.5f), 8);
                var hel = new Color(0.92f, 0.70f, 0.10f);
                p.Lathe(m, new[] { new V2(0.074f, 0f), new V2(0.084f, -0.004f), new V2(0.086f, 0.004f), new V2(0.077f, 0.010f), new V2(0.072f, 0.042f), new V2(0.052f, 0.068f), new V2(0.024f, 0.080f), new V2(0, 0.082f) }, new Vector3(0, 0.918f, 0), hel, null, 20, null, 1.08f);
                p.Rod(m, new Vector3(0, 0.944f, 0.070f), new Vector3(0, 0.944f, 0.098f), 0.020f, 0.023f, new Color(0.05f, 0.05f, 0.05f), 12);
                p.Ball(WingMats.Lum, 0.020f, new Vector3(0, 0.944f, 0.096f), new Color(2.2f, 1.9f, 1.3f), new Vector3(1f, 1f, 0.4f), 10);
            }
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                p.Bone = 3 + i;
                p.Rod(m, new Vector3(s * 0.126f, 0.742f, 0), new Vector3(s * 0.140f, 0.595f, 0), 0.045f, 0.034f, coat, 12, true);
                p.Bone = 5 + i;
                p.Rod(m, new Vector3(s * 0.140f, 0.595f, 0), new Vector3(s * 0.146f, 0.475f, 0), 0.034f, 0.031f, coat, 12, true);
                p.Rod(m, new Vector3(s * 0.146f, 0.492f, 0), new Vector3(s * 0.1465f, 0.470f, 0), 0.036f, 0.036f, dark, 12);
                p.Ball(m, 0.028f, new Vector3(s * 0.147f, 0.442f, 0.004f), walker ? skin : strap, new Vector3(0.75f, 1.15f, 0.95f), 10);
                if (walker && i == 1)
                {
                    // a bottle by its neck
                    p.Lathe(m, new[] { new V2(0, 0), new V2(0.027f, 0), new V2(0.029f, 0.006f), new V2(0.029f, 0.075f), new V2(0.012f, 0.105f), new V2(0.011f, 0.140f), new V2(0.014f, 0.142f), new V2(0.013f, 0.150f), new V2(0, 0.150f) }, new Vector3(0.150f, 0.462f, 0.012f), new Color(0.06f, 0.20f, 0.08f), Quaternion.Euler(172f, 0, 0), 14);
                    p.Lathe(m, new[] { new V2(0.0296f, 0.022f), new V2(0.0296f, 0.060f) }, new Vector3(0.150f, 0.462f, 0.012f), new Color(0.75f, 0.66f, 0.45f), Quaternion.Euler(172f, 0, 0), 14);
                }
                p.Bone = 7 + i;
                p.Rod(m, new Vector3(s * 0.058f, 0.475f, 0), new Vector3(s * 0.060f, 0.255f, 0), 0.054f, 0.042f, pants, 12, true);
                p.Bone = 9 + i;
                p.Rod(m, new Vector3(s * 0.060f, 0.255f, 0), new Vector3(s * 0.061f, 0.060f, 0), 0.041f, walker ? 0.034f : 0.036f, pants, 12, true);
                p.Ball(m, 0.042f, new Vector3(s * 0.061f, 0.028f, 0.030f), shoe, new Vector3(0.92f, 0.72f, 1.85f), 12);
                p.Box(m, new Vector3(0.074f, 0.014f, 0.150f), new Vector3(s * 0.061f, 0.007f, 0.028f), shoe * 0.6f, null, 0.005f);
                if (!walker)
                    p.Rod(m, new Vector3(s * 0.061f, 0.045f, 0), new Vector3(s * 0.0605f, 0.125f, 0), 0.043f, 0.045f, shoe, 12);
            }
        }

        public void Set(in Pose q)
        {
            _hips.localPosition = new Vector3(0, HipY - q.Sink, 0);
            _torso.localRotation = Quaternion.Euler(q.Lean, q.Twist, 0);
            _head.localRotation = Quaternion.Euler(q.Nod - q.Lean * 0.5f, -q.Twist * 0.5f, 0);
            _arm[0].localRotation = Quaternion.Euler(-q.ArmL, 0, 0) * Quaternion.Euler(0, 0, -q.OutL);
            _arm[1].localRotation = Quaternion.Euler(-q.ArmR, 0, 0) * Quaternion.Euler(0, 0, q.OutR);
            _fore[0].localRotation = Quaternion.Euler(-q.ElbowL, 0, 0);
            _fore[1].localRotation = Quaternion.Euler(-q.ElbowR, 0, 0);
            _leg[0].localRotation = Quaternion.Euler(-q.LegL, 0, 0);
            _leg[1].localRotation = Quaternion.Euler(-q.LegR, 0, 0);
            _shin[0].localRotation = Quaternion.Euler(q.KneeL, 0, 0);
            _shin[1].localRotation = Quaternion.Euler(q.KneeR, 0, 0);
        }
    }
}
