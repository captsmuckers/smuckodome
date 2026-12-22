using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>GHOUL MANOR's ancestors: giant cartoon portraits in gilt frames, made here (no pack), whose eyes follow whoever is
    /// watching.</summary>
    public sealed partial class HauntedView
    {
        /// <summary>A pupil, its place at rest, and how far it can roll (all in its portrait's own space).</summary>
        readonly List<(Transform Pupil, Vector3 At, float Roll)> _pupils = new List<(Transform, Vector3, float)>();

        static readonly Color[] Skins = { new Color(0.45f, 0.72f, 0.42f), new Color(0.62f, 0.55f, 0.85f), new Color(0.82f, 0.78f, 0.62f), new Color(0.42f, 0.66f, 0.74f) };
        static readonly Color[] Coats = { new Color(0.32f, 0.08f, 0.12f), new Color(0.1f, 0.3f, 0.26f), new Color(0.14f, 0.14f, 0.3f), new Color(0.36f, 0.2f, 0.06f) };
        static readonly Color[] Backs = { new Color(0.2f, 0.26f, 0.2f), new Color(0.34f, 0.16f, 0.24f), new Color(0.3f, 0.2f, 0.12f), new Color(0.16f, 0.18f, 0.32f) };

        /// <summary>Paint: flat and a little bright of itself, so a portrait reads from the far end of a room.</summary>
        static Material Paint(Color c, string name)
        {
            var m = Mats.Glowing(c, c * 0.1f, name);
            m.SetFloat("_Smoothness", 0.05f);
            return m;
        }

        /// <summary>An ancestor on the wall at `wall` looking along `face`: 0 a lord in a top hat, 1 a lady with her hair up, 2 a bald
        /// butler, 3 a count with a moustache.</summary>
        void Portrait(Vec2 wall, Vec2 face, double y, double w, double h, int kind)
        {
            kind %= Skins.Length;
            double yaw = YawDeg(new Vec2(-face.Y, face.X));
            var back = Paint(Backs[kind], "manor_paint_back_" + kind);
            Block(wall + face * 0.2f, y, V3(0.4, h + 1.4, w + 1.4), _gold, yaw);
            Block(wall + face * 0.42f, y, V3(0.1, h, w), back, yaw);
            var g = new GameObject("portrait").transform;
            g.SetParent(Root, false);
            g.localPosition = U(wall + face * 0.48f, y - h * 0.5);
            g.localRotation = Quaternion.LookRotation(U(face) - U(Vec2.Zero), Vector3.up);
            float s = Mathf.Min((float)w / 7.6f, (float)h / 11.3f);
            var ball = _skullBall ??= RockMesh.Ball(1, 0.03f, true, 12, 8);
            Transform Dab(float x, float yy, float z, float rx, float ry, Material m, float tilt = 0f)
            {
                var o = RockMesh.Put(g, "paint", ball, m, false)!.transform;
                o.localPosition = new Vector3(x, yy, z) * s;
                o.localRotation = Quaternion.Euler(0, 0, tilt);
                o.localScale = new Vector3(rx, ry, 0.12f) * s;
                return o;
            }
            var skin = Paint(Skins[kind], "manor_paint_skin_" + kind);
            var shade = Paint(Skins[kind] * 0.55f, "manor_paint_shade_" + kind);
            var coat = Paint(Coats[kind], "manor_paint_coat_" + kind);
            var ink = Paint(new Color(0.05f, 0.04f, 0.07f), "manor_paint_ink");
            var white = Paint(new Color(0.95f, 0.92f, 0.8f), "manor_paint_white");
            // shoulders (cut off by the frame's foot), neck, collar
            var bust = new RockMesh();
            const int N = 16;
            for (int i = 0; i < N; i++)
            {
                Vector3 P(int k) { float a = k * Mathf.PI / N; return new Vector3(Mathf.Cos(a) * 3.7f, Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.7f) * 3.6f, 0.05f) * s; }
                bust.Tri(new Vector3(0, 0, 0.05f) * s, P(i), P(i + 1), Vector3.forward);
            }
            bust.Commit(g, "coat", coat, false);
            Dab(0, 3.6f, 0.08f, 0.85f, 1.1f, shade);
            foreach (float k in new[] { -1f, 1f })
                Dab(k * 0.75f, 3.1f, 0.16f, 0.85f, 0.42f, white, k * 35f);
            Dab(0, 2.6f, 0.24f, 0.32f, 0.45f, kind == 1 ? _brass : ink);
            // the head: long for the lord, round for the lady, an egg for the butler
            float hw = kind == 0 ? 1.55f : kind == 1 ? 1.7f : kind == 2 ? 1.75f : 1.6f, hh = kind == 1 ? 1.9f : 2.25f;
            const float Y = 6.1f;
            if (kind == 1)
            {   // (her hair, piled high, a streak in it)
                Dab(0, Y + 0.5f, 0.1f, 2.35f, 2.5f, ink);
                Dab(0.1f, Y + 2.9f, 0.1f, 1.75f, 2.0f, ink);
                Dab(0.55f, Y + 2.9f, 0.2f, 0.28f, 1.6f, white, -12f);
            }
            foreach (float k in new[] { -1f, 1f })
                Dab(k * hw, Y, 0.12f, 0.42f, 0.62f, shade, k * -18f);
            Dab(0, Y, 0.2f, hw, hh, skin);
            Dab(0, Y - 0.35f, 0.34f, 0.3f, 0.62f, shade);
            foreach (float k in new[] { -1f, 1f })
            {
                Dab(k * 0.68f, Y + 0.35f, 0.3f, 0.62f, 0.62f, shade);
                Dab(k * 0.68f, Y + 0.35f, 0.36f, 0.48f, 0.5f, white);
                var pupil = Dab(k * 0.68f, Y + 0.35f, 0.47f, 0.2f, 0.22f, ink);
                _pupils.Add((pupil, pupil.localPosition, 0.24f * s));
                Dab(k * 0.72f, Y + 1.08f, 0.42f, 0.62f, 0.15f, ink, k * (kind == 1 ? 14f : -16f));
            }
            // a crooked mouth and one tooth
            Dab(0.1f, Y - 1.3f, 0.36f, 0.75f, 0.13f, ink, 7f);
            Dab(0.42f, Y - 1.42f, 0.42f, 0.13f, 0.2f, white);
            switch (kind)
            {
                case 0:   // a top hat and a monocle
                    Block3(g, new Vector3(0, Y + 1.75f, 0.42f) * s, new Vector3(4.6f, 0.34f, 0.12f) * s, ink);
                    Block3(g, new Vector3(0, Y + 3.15f, 0.38f) * s, new Vector3(2.9f, 2.6f, 0.12f) * s, ink);
                    Block3(g, new Vector3(0, Y + 2.15f, 0.46f) * s, new Vector3(2.92f, 0.45f, 0.12f) * s, coat);
                    var ring = RockMesh.Put(g, "monocle", RockMesh.Ring(0.8f), _brass, false)!.transform;
                    ring.localPosition = new Vector3(0.68f, Y + 0.35f, 0.52f) * s;
                    ring.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.forward);
                    ring.localScale = Vector3.one * (0.72f * s);
                    break;
                case 1:   // pearls
                    for (int i = -4; i <= 4; i++)
                        Dab(i * 0.3f, 3.15f + i * i * 0.05f, 0.34f, 0.18f, 0.18f, white);
                    break;
                case 2:   // tufts over his ears, a bow tie
                    foreach (float k in new[] { -1f, 1f })
                    {
                        Dab(k * 1.75f, Y + 0.8f, 0.24f, 0.4f, 0.7f, white, k * -20f);
                        Dab(k * 0.42f, 2.7f, 0.36f, 0.46f, 0.3f, ink, k * 18f);
                    }
                    break;
                default:  // hair to a point, a moustache out past his cheeks
                    foreach (float k in new[] { -1f, 1f })
                    {
                        Dab(k * 0.85f, Y + 1.75f, 0.34f, 1.0f, 0.6f, ink, k * -32f);
                        Dab(k * 0.72f, Y - 0.98f, 0.46f, 0.85f, 0.2f, ink, k * 14f);
                        Dab(k * 1.55f, Y - 0.62f, 0.46f, 0.32f, 0.12f, ink, k * 55f);
                    }
                    break;
            }
        }

        static void Block3(Transform parent, Vector3 c, Vector3 size, Material m)
        {
            var b = new RockMesh();
            Vector3 C(float x, float y, float z) => c + Vector3.Scale(size, new Vector3(x, y, z)) * 0.5f;
            b.Quad(C(-1, -1, 1), C(1, -1, 1), C(1, 1, 1), C(-1, 1, 1), Vector3.forward);
            b.Quad(C(-1, 1, -1), C(1, 1, -1), C(1, 1, 1), C(-1, 1, 1), Vector3.up);
            b.Quad(C(-1, -1, -1), C(1, -1, -1), C(1, -1, 1), C(-1, -1, 1), Vector3.down);
            b.Quad(C(-1, -1, -1), C(-1, 1, -1), C(-1, 1, 1), C(-1, -1, 1), Vector3.left);
            b.Quad(C(1, -1, -1), C(1, 1, -1), C(1, 1, 1), C(1, -1, 1), Vector3.right);
            b.Commit(parent, "paint", m, false);
        }

        /// <summary>Every painted eye on the camera.</summary>
        void Watch(Camera? cam)
        {
            if (cam == null)
                return;
            foreach (var (p, rest, roll) in _pupils)
            {
                var to = p.parent.InverseTransformPoint(cam.transform.position) - rest;
                p.localPosition = rest + Vector3.ClampMagnitude(new Vector3(to.x, to.y, 0f) / (Mathf.Abs(to.z) + 4f), 1f) * roll;
            }
        }
    }
}
