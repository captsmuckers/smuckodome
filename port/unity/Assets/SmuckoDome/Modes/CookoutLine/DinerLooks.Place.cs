using System.Collections.Generic;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using UnityEngine;
using R = SmuckoDome.Core.Modes.CookoutLine.CookRules;

namespace SmuckoDome.Modes.CookoutLine
{
    /// <summary>The diner itself: the grill in the middle, and for each crew a cold store, a belt, a steel table and the hatch with the hungry
    /// behind it, all in its colour. Over the level's own colliders, box for box: nothing here is solid and nothing sticks out where one walks.</summary>
    public static partial class DinerLooks
    {
        static readonly Color Lamp = new Color(3.0f, 2.1f, 1.1f);

        static void Finish(Transform under, SetMesh m, SetMesh lit, string name)
        {
            m.Done(under, name);
            lit.Done(under, name + " lights", Mats.VertexUnlit(Color.white, "diner lights"), false, true);
        }

        /// <summary>A front of ribbed chrome, w wide and h high, looking toward -z.</summary>
        static void Ribs(SetMesh m, Vector3 foot, float w, float h, Color c)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt(w / 0.1f));
            for (int i = 0; i < n; i++)
                m.Box(foot + V((i + 0.5f - n * 0.5f) * w / n, h * 0.5f, 0), V(w / n * 0.72f, h, 0.02f), c, 0.008f);
        }

        // ------------------------------------------------------------------ what both crews share

        /// <summary>The grill: 3.2 by 1.6, its grate at 0.95. Steel, so that burnt meat still shows on it.</summary>
        public static void Grill(Transform under)
        {
            var m = new SetMesh();
            var lit = new SetMesh();
            var iron = new Color(0.27f, 0.27f, 0.29f);
            m.Box(V(0, 0.09, 0), V(3.0, 0.18, 1.4), Black, 0.02f);
            m.Box(V(0, 0.5, 0), V(3.2, 0.66, 1.6), Steel, 0.03f);
            m.Box(V(0, 0.865, 0), V(3.2, 0.07, 1.6), Chrome, 0.012f);
            foreach (float s in Two)   // (the grate's frame)
            {
                m.Box(V(0, 0.92, s * 0.755), V(3.2, 0.06, 0.09), Chrome, 0.012f);
                m.Box(V(s * 1.555, 0.92, 0), V(0.09, 0.06, 1.6), Chrome, 0.012f);
            }
            lit.Quad(V(-1.5, 0.902, -0.7), V(1.5, 0.902, -0.7), V(1.5, 0.902, 0.7), V(-1.5, 0.902, 0.7), Vector3.up, new Color(0.3f, 0.035f, 0.005f));
            for (int i = 0; i < 4; i++)   // (four burners)
                lit.Box(V(0, 0.905, -0.51 + i * 0.34), V(2.9, 0.01, 0.07), new Color(1.5f, 0.3f, 0.03f), 0f);
            for (int i = 0; i < 23; i++)
                m.Box(V(-1.43 + i * 0.13, 0.932, 0), V(0.062, 0.034, 1.42), iron, 0.008f);
            foreach (float z in new[] { -0.36f, 0f, 0.36f })
                m.Box(V(0, 0.925, z), V(3.02, 0.02, 0.03), iron * 0.8f, 0f);
            foreach (float f in Two)   // (both long sides: doors, knobs, a rail, the drip tray)
            {
                m.M = Matrix4x4.Rotate(Quaternion.Euler(0, f > 0 ? 0f : 180f, 0));
                for (int i = 0; i < 4; i++)
                {
                    float x = -1.17f + i * 0.78f;
                    m.Box(V(x, 0.43, -0.806), V(0.7, 0.42, 0.02), Steel * 1.25f, 0.008f);
                    m.Box(V(x, 0.58, -0.83), V(0.42, 0.03, 0.03), Chrome, 0.008f);
                    for (int k = 0; k < 3; k++)
                        m.Box(V(x, 0.3 + k * 0.06, -0.819), V(0.4, 0.02, 0.006), Black, 0f);
                    m.M *= Matrix4x4.TRS(V(x, 0.74, -0.8), Quaternion.Euler(-90f, 0, 0), Vector3.one);
                    m.Turn(Vector3.zero, new[] { (0.075f, 0f, Chrome), (0.075f, 0.012f, Chrome), (0.05f, 0.016f, new Color(0.7f, 0.06f, 0.03f)), (0.045f, 0.05f, new Color(0.7f, 0.06f, 0.03f)), (0f, 0.052f, new Color(0.7f, 0.06f, 0.03f)) }, 12);
                    m.M = Matrix4x4.Rotate(Quaternion.Euler(0, f > 0 ? 0f : 180f, 0));
                }
                for (int i = 0; i < 5; i++)   // (years of fat)
                    m.Box(V(-1.4 + i * 0.66 + 0.2 * H(i, f > 0 ? 1 : 2), 0.62 - 0.1 * H(i, 3), -0.8175), V(0.03, 0.3 + 0.2 * H(i, 4), 0.004), new Color(0.24f, 0.15f, 0.06f), 0f);
            }
            m.M = Matrix4x4.identity;
            // the flue at the back corner: nobody looks through it at the meat
            m.Box(V(1.3, 1.25, 1.05), V(0.36, 1.1, 0.3), Steel, 0.03f);
            m.Turn(V(1.3, 1.8, 1.05), new[] { (0.2f, 0f, Chrome), (0.2f, 0.05f, Chrome), (0.13f, 0.08f, Steel), (0.13f, 0.58f, Steel) }, 14);
            // the mat round it: black rubber with holes, a worn yellow edge
            m.Box(V(0, 0.02, 0), V(6.0, 0.044, 4.0), new Color(0.085f, 0.085f, 0.09f), 0.012f);
            foreach (float s in Two)
            {
                m.Box(V(0, 0.0435, s * 1.94), V(6.0, 0.004, 0.09), new Color(0.75f, 0.5f, 0.06f), 0f);
                m.Box(V(s * 2.94, 0.0435, 0), V(0.09, 0.004, 4.0), new Color(0.75f, 0.5f, 0.06f), 0f);
            }
            for (int i = 0; i < 22; i++)
                for (int k = 0; k < 14; k++)
                {
                    float x = -2.75f + i * 0.262f, z = -1.75f + k * 0.27f;
                    if (Mathf.Abs(x) > 1.65f || Mathf.Abs(z) > 0.85f)
                        m.Box(V(x, 0.0425, z), V(0.15, 0.003, 0.15), new Color(0.025f, 0.025f, 0.028f), 0f);
                }
            Finish(under, m, lit, "grill");
        }

        /// <summary>The rail's picture: a third bigger than the board that's solid in the middle of it, outward and upward (over everybody's heads), so
        /// that an order is read from the grill.</summary>
        public const float RailFoot = 1.8f, RailTop = 4.38f, RailWide = 5.5f;
        /// <summary>A crew's orders hang twice: in the middle, for whoever's at the grill, and over its own cold store, for whoever's at the belt or the table
        /// (from there the middle one is at the picture's edge).</summary>
        public const int Rails = 2;
        /// <summary>The foot of the frame's middle.</summary>
        public static Vector3 RailAt(int t, int k) => k == 0 ? V(R.Side(t) * (RailWide * 0.5f + 0.06f), RailFoot, 5.1) : V(R.Side(t) * R.BeltX, 2.85, 9.6);

        static void Frame(SetMesh m, SetMesh lit, int t, Vector3 foot)
        {
            float w = RailWide, h = RailTop - RailFoot;
            m.Box(foot + V(0, h * 0.5f, 0), V(w, h, 0.12), new Color(0.13f, 0.14f, 0.15f), 0.02f);
            m.Box(foot + V(0, h, 0), V(w + 0.1f, 0.14, 0.2), Team(t), 0.03f);
            m.Box(foot, V(w + 0.1f, 0.08, 0.16), Team(t), 0.02f);
            foreach (float s in Two)   // (the bar with its clips; a lamp's strip over it, front and back)
            {
                m.Box(foot + V(0, h - 0.11f, s * 0.1), V(w, 0.06, 0.06), Chrome, 0.012f);
                for (int i = 0; i < 3; i++)   // (tubes: one on each side has been dead for years, grey glass and nothing else)
                {
                    bool dead = i == (t == 0 ? 0 : 2);
                    (dead ? m : lit).Box(foot + V((i - 1) * w / 3f, h + 0.05f, s * 0.115), V(w / 3f - 0.14f, 0.035, 0.03), dead ? new Color(0.3f, 0.3f, 0.29f) : Lamp, 0f);
                }
            }
        }

        /// <summary>The rail the orders hang from, a crew's half on either side of the middle post.</summary>
        public static void Rail(Transform under)
        {
            var m = new SetMesh();
            var lit = new SetMesh();
            foreach (float x in new[] { -R.BoardDx * 2.0, 0.0, R.BoardDx * 2.0 })
                m.Turn(V(x, 0, 5.1), new[] { (0.17f, 0f, Dark), (0.17f, 0.04f, Dark), (0.075f, 0.07f, Chrome), (0.075f, RailTop + 0.1f, Chrome), (0.11f, RailTop + 0.12f, Chrome), (0.11f, RailTop + 0.18f, Chrome), (0f, RailTop + 0.23f, Chrome) }, 14);
            for (int t = 0; t < 2; t++)
                for (int k = 0; k < Rails; k++)
                    Frame(m, lit, t, RailAt(t, k));
            for (int t = 0; t < 2; t++)   // (the second one's posts stand on the cold store)
                foreach (float e in Two)
                    m.Bar(V(R.Side(t) * R.BeltX + e * 0.8, 2.3, 9.6), V(R.Side(t) * R.BeltX + e * 0.8, 2.9, 9.6), 0.09f, Chrome, 0.015f);
            Finish(under, m, lit, "order rail");
        }

        /// <summary>Two booths' backs at the front, two lamps on poles at the back.</summary>
        public static void Room(Transform under)
        {
            var m = new SetMesh();
            var lit = new SetMesh();
            var vinyl = new Color(0.05f, 0.36f, 0.34f);
            foreach (float x in new[] { -4.5f, 4.5f })
            {
                m.M = Matrix4x4.Translate(V(x, 0, -8.4));
                m.Box(V(0, 0.07, 0), V(1.9, 0.14, 0.86), Black, 0.02f);
                m.Box(V(0, 0.28, 0), V(2.0, 0.3, 1.0), vinyl * 0.8f, 0.05f);
                for (int i = 0; i < 5; i++)
                {
                    m.Box(V(-0.8 + i * 0.4, 0.6, 0), V(0.385, 0.4, 0.3), vinyl, 0.06f);
                    foreach (float s in Two)
                        m.Box(V(-0.8 + i * 0.4, 0.46, s * 0.325), V(0.385, 0.12, 0.34), i % 2 == 0 ? vinyl * 1.15f : Cream, 0.04f);
                }
                m.Box(V(0, 0.785, 0), V(2.0, 0.03, 0.32), Chrome, 0.01f);
            }
            m.M = Matrix4x4.identity;
            foreach (float x in new[] { -6.5f, 6.5f })
            {
                m.Turn(V(x, 0, 9.6), new[] { (0.16f, 0f, Dark), (0.16f, 0.04f, Dark), (0.045f, 0.06f, Chrome), (0.045f, 2.5f, Chrome), (0.12f, 2.52f, Chrome), (0.12f, 2.58f, Chrome) }, 12);
                lit.Turn(V(x, 2.58, 9.6), new[] { (0.1f, 0f, Lamp), (0.17f, 0.08f, Lamp), (0.19f, 0.17f, Lamp), (0.17f, 0.26f, Lamp), (0.1f, 0.34f, Lamp), (0f, 0.37f, Lamp) }, 14);
            }
            Finish(under, m, lit, "diner");
        }

        // ------------------------------------------------------------------ a crew's side

        public static void Station(Transform under, int t)
        {
            var m = new SetMesh();
            var lit = new SetMesh();
            float s = (float)R.Side(t);
            Floor(m, t, s);
            Belt(m, t, s);
            Table(m, t, s);
            Hatch(m, lit, t, s);
            Finish(under, m, lit, "station " + t);
        }

        /// <summary>The floor of its half: chequered in its colour, quiet enough for a slice of tomato to be found on it.</summary>
        static void Floor(SetMesh m, int t, float s)
        {
            const int NX = 12, NZ = 21;
            const float W = 7.5f, L = 13f, Y = 0.032f;
            Color a = Color.Lerp(Team(t, 0.42f), new Color(0.2f, 0.19f, 0.2f), 0.35f), b = new Color(0.42f, 0.39f, 0.33f);
            for (int i = 0; i < NX; i++)
                for (int k = 0; k < NZ; k++)
                {
                    float x0 = s * 10.6f - W * 0.5f + i * W / NX, z0 = 1.5f - L * 0.5f + k * L / NZ, x1 = x0 + W / NX, z1 = z0 + L / NZ, j = 0.9f + 0.16f * H(i * 31 + k, t);
                    m.Quad(V(x0, Y, z0), V(x1, Y, z0), V(x1, Y, z1), V(x0, Y, z1), Vector3.up, ((i + k) % 2 == 0 ? a : b) * j);
                }
            foreach (float e in Two)
            {
                m.Box(V(s * 10.6f, 0.03, 1.5 + e * (L * 0.5f - 0.05f)), V(W, 0.016, 0.1), Team(t, 0.85f), 0.004f);
                m.Box(V(s * 10.6f + e * (W * 0.5f - 0.05f), 0.03, 1.5), V(0.1, 0.016, L), Team(t, 0.85f), 0.004f);
            }
        }

        static void Belt(SetMesh m, int t, float s)
        {
            float bx = s * (float)R.BeltX;
            m.Box(V(bx, 0.76, 6), V(1.0, 0.25, 6), Steel, 0.02f);
            foreach (float e in Two)
            {
                m.Box(V(bx + e * 0.503f, 0.76, 6), V(0.012, 0.13, 5.9), Team(t), 0f);
                m.Box(V(bx + e * 0.54f, 0.94, 6), V(0.08, 0.08, 6), Chrome, 0.02f);
                for (int i = 0; i < 4; i++)
                    m.Box(V(bx + e * 0.44f, 0.32, 3.2 + i * 1.8), V(0.1, 0.64, 0.1), Steel * 0.8f, 0.012f);
                m.Box(V(bx + e * 0.44f, 0.22, 6), V(0.05, 0.05, 5.6), Steel * 0.8f, 0.01f);
            }
            m.Box(V(bx, 0.34, 6), V(0.9, 0.62, 5.8), Black, 0f);   // (dark under it: nobody crawls through)
            // the end: a roller, a lip in its colour (that high and no higher)
            m.M = Matrix4x4.TRS(V(bx - 0.46f, 0.83, 3.02), Quaternion.Euler(0, 0, -90f), Vector3.one);
            m.Turn(Vector3.zero, new[] { (0f, 0f, Chrome), (0.07f, 0f, Chrome), (0.07f, 0.92f, Dark), (0f, 0.92f, Chrome) }, 12);
            m.M = Matrix4x4.identity;
            m.Box(V(bx, 0.96, 2.95), V(1.0, 0.12, 0.1), Team(t), 0.02f);
            // the cold store it comes out of: white tiles, a dark mouth with strips of plastic, a fan on the roof
            const float Zf = 9.0f;
            m.Box(V(bx, 1.1, 9.6), V(2.0, 2.2, 1.2), new Color(0.3f, 0.31f, 0.31f), 0.01f);
            for (int side = 0; side < 3; side++)
            {
                bool front = side == 0;
                int nx = front ? 8 : 5;
                float len = front ? 2.0f : 1.2f;
                for (int i = 0; i < nx; i++)
                    for (int k = 0; k < 9; k++)
                    {
                        float a = (i + 0.5f - nx * 0.5f) * len / nx, y = 0.12f + k * 0.244f, tile = len / nx - 0.02f;
                        if (front && Mathf.Abs(a) < 0.5f && y > 0.8f && y < 1.7f)
                            continue;
                        var c = k == 7 ? Team(t) : Color.Lerp(new Color(0.5f, 0.44f, 0.33f), new Color(0.74f, 0.71f, 0.62f), Mathf.Clamp01(k / 5f + 0.5f * H(i + k * 9, side) - 0.2f));
                        if (front)
                            m.Box(V(bx + a, y, Zf - 0.004f), V(tile, 0.224, 0.016), c, 0.005f);
                        else
                            m.Box(V(bx + (side == 1 ? -1.004f : 1.004f), y, 9.6 + a), V(0.016, 0.224, tile), c, 0.005f);
                    }
            }
            m.Box(V(bx, 1.25, Zf - 0.003f), V(1.0, 0.7, 0.012), Black * 0.6f, 0f);
            foreach (float e in Two)
                m.Box(V(bx + e * 0.52f, 1.27, Zf - 0.02f), V(0.05, 0.78, 0.05), Chrome, 0.012f);
            m.Box(V(bx, 1.64, Zf - 0.02f), V(1.09, 0.06, 0.06), Chrome, 0.012f);
            for (int i = 0; i < 7; i++)
                m.Box(V(bx - 0.42f + i * 0.14f, 1.42, Zf - 0.016f), V(0.125, 0.38, 0.008), new Color(0.55f, 0.62f, 0.62f) * (0.8f + 0.25f * H(i, t)), 0f, Quaternion.Euler(3f + 4f * H(i, 7), 0, 0));
            m.Box(V(bx, 2.25, 9.6), V(2.2, 0.15, 1.4), Steel, 0.03f);
            m.Box(V(bx, 2.25, 8.905), V(2.2, 0.1, 0.02), Team(t), 0f);
            m.Turn(V(bx, 2.32, 9.6), new[] { (0.42f, 0f, Dark), (0.42f, 0.16f, Chrome), (0.38f, 0.18f, Dark), (0.34f, 0.12f, Black), (0f, 0.12f, Black) }, 18);
            for (int i = 0; i < 4; i++)
                m.Box(V(bx, 2.49, 9.6), V(0.76, 0.02, 0.03), Chrome, 0f, Quaternion.Euler(0, i * 45f, 0));
        }

        /// <summary>The steel table the trays stand on: its top at 0.90, where they do.</summary>
        static void Table(SetMesh m, int t, float s)
        {
            m.M = Matrix4x4.Translate(V(s * (float)R.TableX, 0, -(float)R.TableZ));
            m.Box(V(0, 0.07, 0), V(2.6, 0.14, 1.0), Black, 0.02f);
            m.Box(V(0, 0.48, 0), V(2.76, 0.7, 1.16), Steel, 0.02f);
            m.Box(V(0, 0.862, 0), V(2.8, 0.076, 1.2), Chrome, 0.018f);
            m.Box(V(0, 0.8955, 0), V(2.66, 0.013, 1.06), new Color(0.6f, 0.6f, 0.6f), 0.004f);
            for (int side = 0; side < 2; side++)
            {
                var face = Matrix4x4.Translate(V(s * (float)R.TableX, 0, -(float)R.TableZ)) * Matrix4x4.Rotate(Quaternion.Euler(0, side * 180f, 0));
                m.M = face;
                m.Box(V(0, 0.7, -0.586), V(2.76, 0.16, 0.02), Team(t), 0.006f);
                Ribs(m, V(0, 0.17, -0.586), 2.7f, 0.43f, Chrome * 0.85f);
                m.M = face * Matrix4x4.Rotate(Quaternion.Euler(0, 90f, 0));
                m.Box(V(0, 0.7, -1.386), V(1.16, 0.16, 0.02), Team(t), 0.006f);
                Ribs(m, V(0, 0.17, -1.386), 1.1f, 0.43f, Chrome * 0.85f);
            }
            m.M = Matrix4x4.identity;
        }

        /// <summary>The hatch: a steel sill, posts, a beam in the team's colour with the dish on a plate over it (serve here), a bell, and three
        /// people who have waited since midnight. The awning is over them, not over the sill: a tray on it is seen from above.</summary>
        static void Hatch(SetMesh m, SetMesh lit, int t, float s)
        {
            float wx = s * (float)R.WinX, wz = -(float)R.WinZ;
            // everything below as seen from inside: x along the wall, -z toward the kitchen
            var to = Matrix4x4.TRS(V(wx, 0, wz), Quaternion.Euler(0, s > 0 ? 90f : -90f, 0), Vector3.one);
            m.M = lit.M = to;
            m.Box(V(0, 0.07, 0), V(1.7, 0.14, 0.9), Black, 0.02f);
            m.Box(V(0, 0.52, 0), V(1.76, 0.78, 0.96), Steel, 0.02f);
            m.Box(V(0, 0.96, 0), V(1.8, 0.08, 1.0), Chrome, 0.02f);
            m.Box(V(0, 0.996, 0), V(1.7, 0.012, 0.9), Team(t, 0.8f), 0.003f);
            m.Box(V(0, 0.82, -0.49), V(1.76, 0.14, 0.02), Team(t), 0.006f);
            Ribs(m, V(0, 0.17, -0.49), 1.7f, 0.56f, Chrome * 0.85f);
            foreach (float e in Two)
            {
                m.Box(V(e, 1.2, 0.05), V(0.12, 2.4, 0.12), Chrome, 0.02f);
                lit.Box(V(e, 1.65, -0.02), V(0.035, 1.2, 0.03), Team(t) * 2.4f, 0f);
            }
            m.Box(V(0, 2.2, 0.1), V(2.2, 0.4, 0.3), Dark, 0.03f);
            m.Box(V(0, 2.2, -0.06), V(2.1, 0.3, 0.02), Team(t), 0.01f);
            lit.Box(V(0, 2.03, -0.07), V(2.06, 0.03, 0.03), Team(t) * 2.4f, 0f);
            // the picture over it: a round plate with a double on it, a knife and a fork
            var disc = to * Matrix4x4.TRS(V(0, 2.86, 0.1), Quaternion.Euler(-90f, 0, 0), Vector3.one);
            m.M = disc;
            m.Turn(V(0, -0.03, 0), new[] { (0.5f, 0f, Team(t)), (0.5f, 0.05f, Team(t)), (0.44f, 0.055f, White), (0f, 0.055f, White) }, 28);
            m.M = to * Matrix4x4.Translate(V(0, 2.62, 0.06));
            Dish(m, new[] { "bun_b", "patty", "cheese", "lettuce", "bun_t" }, 0.56f, 0.5f);
            m.M = to;
            foreach (float e in Two)
            {
                m.Box(V(e * 0.72f, 2.72, 0.1), V(0.06, 0.5, 0.03), Chrome, 0.01f);
                m.Box(V(e * 0.72f, 3.1, 0.1), V(e > 0 ? 0.1 : 0.16, 0.34, 0.03), Chrome, 0.02f);
                if (e < 0)
                    foreach (float k in Two)
                        m.Box(V(e * 0.72f + k * 0.026f, 3.16, 0.1), V(0.018, 0.26, 0.04), Dark, 0f);
            }
            // the bell, on the guests' side of the sill
            m.Turn(V(0.7, 1.0, 0.34), new[] { (0.11f, 0f, Dark), (0.11f, 0.025f, Dark), (0.1f, 0.03f, new Color(0.9f, 0.66f, 0.2f)), (0.085f, 0.075f, new Color(0.9f, 0.66f, 0.2f)), (0.045f, 0.105f, new Color(1f, 0.8f, 0.35f)), (0.014f, 0.112f, Chrome), (0.014f, 0.135f, Chrome), (0.022f, 0.14f, Chrome), (0f, 0.15f, Chrome) }, 14);
            // stripes over the guests' heads
            for (int i = 0; i < 8; i++)
                m.Box(V(-1.05 + i * 0.3, 2.33, 1.15), V(0.3, 0.03, 1.5), i % 2 == 0 ? Team(t) : White, 0f, Quaternion.Euler(14f, 0, 0));
            var hats = new[] { 0, 1, 2 };
            for (int i = 0; i < 3; i++)
            {
                m.M = to * Matrix4x4.TRS(V(-0.72 + i * 0.72, 0, 1.55 + (i % 2) * 0.35), Quaternion.Euler(0, 180f + (H(i, t) - 0.5f) * 30f, 0), Vector3.one * (0.95f + 0.1f * H(i, t + 3)));
                Guest(m, (hats[i] + t) % 3, i + t * 3);
            }
            m.M = lit.M = Matrix4x4.identity;
        }

        /// <summary>Somebody hungry, looking toward +z: broad, tired, a hat on.</summary>
        static void Guest(SetMesh m, int hat, int i)
        {
            var skin = new[] { new Color(0.78f, 0.52f, 0.38f), new Color(0.46f, 0.28f, 0.18f), new Color(0.86f, 0.62f, 0.48f) }[i % 3];
            var coat = new[] { new Color(0.24f, 0.26f, 0.2f), new Color(0.3f, 0.2f, 0.13f), new Color(0.22f, 0.22f, 0.26f), new Color(0.42f, 0.34f, 0.2f) }[i % 4];
            foreach (float s in Two)
                m.Box(V(s * 0.12, 0.42, 0), V(0.19, 0.84, 0.21), new Color(0.12f, 0.14f, 0.2f), 0.05f);
            m.Box(V(0, 1.1, 0), V(0.52, 0.62, 0.32), coat, 0.1f);
            m.Box(V(0, 1.36, 0), V(0.6, 0.16, 0.3), coat * 1.1f, 0.07f);
            m.Box(V(0, 1.12, 0.155), V(0.16, 0.5, 0.03), White * 0.7f, 0.01f);
            foreach (float s in Two)
            {
                m.Bar(V(s * 0.3, 1.36, 0), V(s * 0.35, 1.08, 0.06), 0.15f, coat, 0.04f);
                m.Bar(V(s * 0.35, 1.08, 0.04), V(s * 0.2, 1.06, 0.4), 0.13f, coat, 0.04f);
                m.Box(V(s * 0.19, 1.06, 0.46), V(0.11, 0.09, 0.12), skin, 0.03f);
            }
            m.Turn(V(0, 1.42, 0), new[] { (0.08f, 0f, skin), (0.08f, 0.06f, skin), (0.125f, 0.1f, skin), (0.15f, 0.2f, skin), (0.145f, 0.3f, skin), (0.1f, 0.38f, skin), (0f, 0.4f, skin) }, 12);
            m.Box(V(0, 1.62, 0.15), V(0.05, 0.08, 0.05), skin * 0.9f, 0.015f);
            m.Box(V(0, 1.55, 0.135), V(0.17, 0.05, 0.03), i % 2 == 0 ? new Color(0.2f, 0.12f, 0.07f) : skin * 0.7f, 0.012f);   // (a moustache, or a mouth)
            foreach (float s in Two)
            {
                m.Box(V(s * 0.055, 1.665, 0.138), V(0.05, 0.03, 0.02), White, 0.006f);
                m.Box(V(s * 0.055, 1.662, 0.148), V(0.02, 0.022, 0.008), Black, 0f);
                m.Box(V(s * 0.058, 1.692, 0.142), V(0.07, 0.022, 0.025), new Color(0.16f, 0.1f, 0.06f), 0.004f);
            }
            switch (hat)
            {
                case 0:   // a trucker's cap
                    m.Turn(V(0, 1.71, 0), new[] { (0.158f, 0f, Cream), (0.155f, 0.06f, Cream), (0.12f, 0.12f, Cream), (0f, 0.14f, Cream) }, 12);
                    m.Box(V(0, 1.725, 0.2), V(0.24, 0.02, 0.18), new Color(0.05f, 0.3f, 0.28f), 0.008f);
                    break;
                case 1:   // a wide hat
                    m.Turn(V(0, 1.72, 0), new[] { (0.3f, 0.02f, new Color(0.4f, 0.27f, 0.14f)), (0.3f, 0.035f, new Color(0.4f, 0.27f, 0.14f)), (0.16f, 0.02f, Black), (0.158f, 0.05f, Black), (0.155f, 0.052f, new Color(0.4f, 0.27f, 0.14f)), (0.13f, 0.17f, new Color(0.4f, 0.27f, 0.14f)), (0f, 0.15f, new Color(0.4f, 0.27f, 0.14f)) }, 16);
                    break;
                default:   // a woollen one
                    m.Turn(V(0, 1.69, 0), new[] { (0.165f, 0f, new Color(0.5f, 0.42f, 0.12f)), (0.17f, 0.05f, new Color(0.5f, 0.42f, 0.12f)), (0.155f, 0.055f, new Color(0.38f, 0.32f, 0.1f)), (0.13f, 0.14f, new Color(0.38f, 0.32f, 0.1f)), (0f, 0.18f, new Color(0.38f, 0.32f, 0.1f)) }, 12);
                    break;
            }
        }

        // ------------------------------------------------------------------ the belt runs

        static Material? _belt;
        /// <summary>Metres of belt in one height of its picture.</summary>
        const float Period = 1f;

        /// <summary>The rubber: it moves as fast as what lies on it.</summary>
        public static void Rubber(Transform under, int t)
        {
            if (_belt == null)
            {
                const int N = 128;
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float d = Mathf.Abs(y - N / 2) / (float)N;   // (a cleat across, once a metre, hardly lighter than the rest: one passes every 0.8 s and must not beat; a fine weave between)
                        float v = d < 0.045f ? 0.2f : d < 0.06f ? 0.05f : 0.085f + 0.02f * (((x / 4) + (y / 4)) % 2);
                        byte b = (byte)(v * 255f);
                        px[y * N + x] = new Color32(b, b, (byte)Mathf.Min(255, b * 1.05f), 255);
                    }
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "diner belt", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                tex.SetPixels32(px);
                tex.Apply(true, true);
                _belt = Mats.Lit(Color.white, "diner belt");
                _belt.SetTexture("_BaseMap", tex);
                _belt.SetFloat("_Smoothness", 0.25f);
            }
            var m = new SetMesh();
            float bx = (float)(R.Side(t) * R.BeltX);
            m.Quad(V(bx - 0.5f, 0.9025, 3), V(bx + 0.5f, 0.9025, 3), V(bx + 0.5f, 0.9025, 9), V(bx - 0.5f, 0.9025, 9), Vector3.up, Color.white, Vector2.zero, new Vector2(1f, 6f / Period));
            m.Done(under, "rubber", _belt, false);
        }

        /// <summary>Where the rubber is at this time (both belts, every screen by its own clock: nothing hangs on it).</summary>
        public static void Run(double time)
        {
            if (_belt != null)
                _belt.mainTextureOffset = new Vector2(0f, (float)(time * R.BeltV / Period % 1.0));
        }
    }
}
