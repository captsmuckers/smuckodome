using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using C = SmuckoDome.Modes.Kart.Tracks.ToyMesh.C;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The production line's machines: the foundry's cupola, tap holes and casting pit, the three presses' frames, the furnace with the way
    /// through it, the paint shop's vats and tanks, the robots' stands. What moves of them is .Hazards'.</summary>
    public sealed partial class FactoryView
    {
        void LineThings()
        {
            Foundry();
            PressFrames();
            Furnace();
            PaintShop();
            RobotStands();
            _fab.Commit(Root, "line");
        }

        /// <summary>A flat stream of molten steel laid through points on the floor or down a wall, w wide.</summary>
        void Stream(Material mat, float w, Vector3 side, params Vector3[] p)
        {
            var m = new RockMesh();
            float len = 0f;
            for (int i = 1; i < p.Length; i++) len += Vector3.Distance(p[i - 1], p[i]);
            int nv = Math.Max(2, (int)len + 1);
            Vector3 At(float s)
            {
                int i = 1;
                while (i < p.Length - 1 && s > Vector3.Distance(p[i - 1], p[i])) { s -= Vector3.Distance(p[i - 1], p[i]); i++; }
                return Vector3.Lerp(p[i - 1], p[i], s / Mathf.Max(0.01f, Vector3.Distance(p[i - 1], p[i])));
            }
            m.Sheet(5, nv, w, len, (u, v) => At(v * len) + side * ((u - 0.5f) * w), (u, v) => 1f);
            m.Commit(Root, "molten", mat, false);
        }

        // ------------------------------------------------------------------ the foundry

        void Foundry()
        {
            // the cupola in the corner: an iron tower with a hot belly
            var c = Q(-8.5, 0, -62);
            _fab.Lathe(_brick, c, new[] { (3.9f, 0f), (3.9f, 3f), (3.4f, 3.6f) }, 18);
            _fab.Lathe(_iron, c, new[] { (3.4f, 3.6f), (3.5f, 14f), (2.6f, 18f), (2.2f, 30f) }, 18);
            foreach (float y in new[] { 5f, 8f, 11f, 14f })
                _fab.Lathe(_steel, c, new[] { (3.62f, y), (3.62f, y + 0.5f) }, 18);
            for (int k = 0; k < 9; k++)
            {
                float a = k * Mathf.PI * 2f / 9f;
                _fab.Box(_hot, c + new Vector3(Mathf.Cos(a) * 3.46f, 6.8f, Mathf.Sin(a) * 3.46f), new Vector3(0.7f, 0.9f, 0.3f), Quaternion.Euler(0, 90f - a * Mathf.Rad2Deg, 0));
            }
            // the tap wall behind the bend: three mouths, steel falling out of them into a trough
            _fab.Box(_brick, Q(15, 1.0, -68.4), new Vector3(30f, 2f, 3f));
            _fab.Box(_iron, Q(15, 13.2, -68.6), new Vector3(30f, 1.6f, 2.6f));
            for (int k = 0; k < 7; k++)
                _fab.Beam(_iron, Q(0.6 + k * 4.8, 0, -67.3), Q(0.6 + k * 4.8, 14, -67.3), 0.9f, 0.9f);
            foreach (double x in new[] { 5.4, 15.0, 24.6 })
            {
                _fab.Lathe(_iron, Q(x, 10.5, -69.4), new[] { (1.7f, 0f), (1.9f, 1.6f), (1.5f, 1.6f), (1.4f, 0.4f), (0f, 0.4f) }, 14, Quaternion.Euler(-90, 0, 0));
                _fab.Lathe(_hot, Q(x, 10.5, -68.95), new[] { (1.38f, 0f), (0f, 0.01f) }, 14, Quaternion.Euler(-90, 0, 0));
                Stream(_pour, 1.5f, Vector3.right, Q(x, 10.2, -67.9), Q(x, 9.4, -67.5), Q(x, 2.15, -67.35));
                Stream(_pour, 1.2f, Vector3.right, Q(x, 10.2, -67.8), Q(x, 9.3, -67.3), Q(x, 2.15, -67.15));
                Fire(x, 6.5, -64.5, 30, 230);
            }
            Stream(_molten, 1.7f, Vector3.forward, Q(0.4, 2.12, -67.7), Q(29.6, 2.12, -67.7));
            // the casting pit on the island: a tank of it, moulds of bombs cooling, a crane's hook
            _fab.Box(_iron, Q(13.85, 0.6, -41.2), new Vector3(6.7f, 1.2f, 8.4f));
            _fab.Box(_stripe, Q(13.85, 1.25, -41.2), new Vector3(6.75f, 0.12f, 8.45f), null, 1.6f);
            Stream(_molten, 2.2f, Vector3.right, Q(12.2, 1.34, -44.8), Q(12.2, 1.34, -37.6));
            for (int k = 0; k < 8; k++)
                _fab.Lathe(k % 3 == 2 ? _coal : _hot, Q(14.7 + (k % 2) * 1.6, 1.3, -44.2 + (k / 2) * 2.0), new[] { (0.62f, 0f), (0.68f, 0.7f), (0.4f, 1.35f), (0f, 1.6f) }, 12);
            Fire(13.5, 4, -42.5, 26, 150);
            // the ladles' gantry: two rails over the bend on portal legs outside it
            foreach (var (a, b) in new[] { (Q(-13, 15, -51.03), Q(33, 15, -51.03)), (Q(-4, 15, -59.21), Q(33, 15, -59.21)) })
                _fab.Truss(_yellow, a, b, 2.0f, 1.4f, 0.2f, 2.4f);
            foreach (var (x, z) in new[] { (-13.0, -51.03), (33.5, -51.03), (33.5, -59.21), (-4.0, -59.21) })
                _fab.Beam(_yellow, Q(x, 0, z), Q(x, 15.2, z), 0.8f, 0.8f);
            Fire(9, 8, -52, 30, 200);
        }

        // ------------------------------------------------------------------ the press line

        void PressFrames()
        {
            foreach (var h in T.Hazards)
            {
                if (h.Id != "press")
                    continue;
                double z = h.A.Y;
                foreach (double s in new[] { -1.0, 1.0 })
                {
                    double x = PressX + s * PressLeg;
                    _fab.Box(_green, Q(x, 11.5, z), new Vector3(1.6f, 23f, 3f));
                    _fab.Box(_stripe, Q(x - s * 0.05, 1.3, z), new Vector3(1.66f, 2.6f, 3.06f), null, 1.6f);
                    _fab.Box(_brass, Q(x - s * 0.86, 6.5, z + 0.7), new Vector3(0.1f, 1.6f, 1f));
                    _fab.Tube(_oxide, Q(x - s * 0.95, 3, z - 0.9), Q(x - s * 0.95, 17, z - 0.9), 0.16f, 8);
                }
                // the crown, as deep as a house, and the flywheel on it
                _fab.Box(_green, Q(PressX, 18.8, z), new Vector3(20.9f, 6.4f, 4.2f));
                _fab.Box(_iron, Q(PressX, 15.4, z), new Vector3(17.6f, 0.7f, 4.5f));
                _fab.Box(_yellow, Q(PressX, 21.9, z), new Vector3(21.2f, 0.5f, 4.5f));
                _fab.Box(_cream, Q(PressX - 7, 18.6, z + 2.15), new Vector3(3.4f, 3.4f, 0.12f));
                _fab.Tube(_steel, Q(h.A.X, 15.6, z), Q(h.A.X, 11.8, z), 1.5f, 16);
                // the lamp that tells you which one's next hangs on the ram's side
                // the operators' boxes: a step on the leg
                _fab.Box(_steel, Q(PressX - PressLeg - 0.1, 2.9, z + 2.1), new Vector3(1.6f, 0.15f, 1.3f));
                Lit(PressX, 10, z + 5, Bulb, 22, 90);
            }
        }

        // ------------------------------------------------------------------ the furnace

        /// <summary>Is z behind a press's leg?</summary>
        bool ByPress(double z, double room) => T.Hazards.Exists(h => h.Id == "press" && Math.Abs(z - h.A.Y) < room);

        void Furnace()
        {
            double xm = (FurX0 + FurX1) * 0.5;
            float w = (float)(FurX1 - FurX0);
            // the body: a riveted block to the roof, ribs, pipes, rows of peepholes; its waist glows
            void Block(double z0, double z1, double y0, double y1)
                => _fab.Box(_iron, Q(xm, (y0 + y1) * 0.5, (z0 + z1) * 0.5), new Vector3(w, (float)(y1 - y0), (float)(z1 - z0)));
            Block(FurZ0, WayZ0, 0, 22);
            Block(WayZ1, FurZ1, 0, 22);
            Block(WayZ0, WayZ1, WayHigh, 22);
            _fab.Box(_brick, Q(xm, 26, (FurZ0 + FurZ1) * 0.5), new Vector3(w - 2.4f, 8f, 33f));
            foreach (double y in new[] { 7.6, 14.0, 21.6 })
                foreach (double s in new[] { -1.0, 1.0 })
                    _fab.Beam(_steel, Q(xm + s * w * 0.5, y, FurZ0), Q(xm + s * w * 0.5, y, FurZ1), 0.5f, 0.7f);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                double x = xm + s * (w * 0.5 + 0.02);
                var o = Vector3.right * (float)s;
                for (double z = -37.6; z < -16; z += 3.6)
                {
                    if (s < 0 && ByPress(z, 3.1))
                        continue;
                    // a fire door, its grate, its frame
                    _fab.Box(_steel, Q(x, 3.1, z), new Vector3(0.35f, 2.9f, 2.7f));
                    // LARGE: eight a second go by, orange-red
                    _fab.Box((Calm.On ? _ember : _hot), Q(x + s * 0.1, 3.1, z), new Vector3(0.3f, 2.1f, 1.9f));
                    for (int k = -2; k <= 2; k++)
                        _fab.Beam(_iron, Q(x + s * 0.3, 2.0, z + k * 0.38), Q(x + s * 0.3, 4.2, z + k * 0.38), 0.12f);
                }
                for (double z = -38; z < -4; z += 2.4)
                    _fab.Box((Calm.On ? _ember : _hot), Q(x, 10.6, z), new Vector3(0.12f, 1.1f, 0.5f));
                for (int k = 0; k < 4; k++)
                    _fab.Tube(k % 2 == 0 ? _oxide : _steel, Q(xm + s * (w * 0.5 + 0.5), 12.2 + k * 0.62 + (k > 1 ? 3 : 0), FurZ0), Q(xm + s * (w * 0.5 + 0.5), 12.2 + k * 0.62 + (k > 1 ? 3 : 0), FurZ1), 0.24f, 8);
                // the seams where it's coming through, down its flanks (they run in the meltdown: .Hazards makes them brighter)
                foreach (double z in new[] { -30.5, -23.3 })
                    Stream(_crust, 0.9f, Vector3.forward, Q(x + s * 0.12, 21, z), Q(x + s * 0.12, 11.5, z + 0.5), Q(x + s * 0.12, 5.0, z));
                // the doorway of the way through: a brick arch, striped jambs
                foreach (double z in new[] { WayZ0 - 0.5, WayZ1 + 0.5 })
                    _fab.Box(_stripe, Q(x + s * 0.1, WayHigh * 0.5, z), new Vector3(0.6f, (float)WayHigh, 1.0f), null, 1.6f);
                _fab.Box(_stripe, Q(x + s * 0.1, WayHigh + 0.45, (WayZ0 + WayZ1) * 0.5), new Vector3(0.7f, 0.9f, (float)(WayZ1 - WayZ0) + 2f), null, 1.6f);
                Fire(xm + s * (w * 0.5 + 3.2), 5, -30, 26, 110);
                Fire(xm + s * (w * 0.5 + 3.0), 4.5, -10.4, 22, 90);
            }
            // inside: brick, and steel running down behind the bars on both sides
            foreach (var (z, s) in new[] { (WayZ0, 1.0), (WayZ1, -1.0) })
            {
                _fab.Box(_brick, Q(xm, WayHigh * 0.5, z - s * 0.02), new Vector3(w, (float)WayHigh, 0.1f), null, 3f);
                for (double x = FurX0 + 1.2; x < FurX1 - 0.6; x += 2.1)
                {
                    Stream(_pour, 1.1f, Vector3.right, Q(x + 0.5, WayHigh - 0.3, z + s * 0.12), Q(x + 0.5, 0.1, z + s * 0.14));
                    _fab.Beam(_iron, Q(x - 0.35, 0, z + s * 0.3), Q(x - 0.35, WayHigh, z + s * 0.3), 0.35f);
                }
            }
            _fab.Box(_brick, Q(xm, WayHigh - 0.05, (WayZ0 + WayZ1) * 0.5), new Vector3(w, 0.12f, (float)(WayZ1 - WayZ0)), null, 3f);
            Fire(xm, 5.2, -10.4, 20, 60);
            // the flue out through the roof
            _fab.Tube(_steel, Q(xm, 22, -34), Q(xm, 31, -34), 2.0f, 16);
            // a catwalk along each flank
            foreach (double s in new[] { -1.0, 1.0 })
            {
                double x = xm + s * (w * 0.5 + 0.75);
                if (s < 0)
                    continue;
                _fab.Box(_steel, Q(x, 8.3, -21.5), new Vector3(1.5f, 0.14f, 36f));
                _fab.Beam(_yellow, Q(x + 0.7, 9.4, -39.5), Q(x + 0.7, 9.4, -3.5), 0.09f);
                _fab.Beam(_yellow, Q(x + 0.7, 8.9, -39.5), Q(x + 0.7, 8.9, -3.5), 0.07f);
                for (double z = -39; z < -3; z += 3)
                    _fab.Beam(_yellow, Q(x + 0.7, 8.3, z), Q(x + 0.7, 9.4, z), 0.08f);
            }
        }

        // ------------------------------------------------------------------ the paint shop

        static readonly Color[] Paints = { new Color(0.92f, 0.12f, 0.3f), new Color(0.08f, 0.68f, 0.75f), new Color(1f, 0.72f, 0.05f), new Color(0.45f, 0.75f, 0.12f), new Color(0.55f, 0.22f, 0.75f) };
        Material[] _wet = Array.Empty<Material>(), _dry = Array.Empty<Material>();

        void PaintShop()
        {
            _wet = Array.ConvertAll(Paints, c => Plain("wet", c, 0.88f));
            _dry = Array.ConvertAll(Paints, c => Plain("dry", Color.Lerp(c, new Color(0.4f, 0.39f, 0.38f), 0.35f), 0.2f));
            // along the south wall: five tanks as tall as a house, run over on every side
            for (int k = 0; k < 5; k++)
            {
                var p = Q(26 + k * 8, 0, 31.7);
                Tank(p, 2.25f, 11.5f, k);
            }
            Tank(Q(63, 0, 27), 4.3f, 13.5f, 1);
            foreach (var (x, z, k) in new[] { (39.4, 1.0, 2), (44.6, 1.0, 4) })
            {
                _fab.Lathe(_steel, Q(x, 0, z), new[] { (2.45f, 0f), (2.45f, 4.6f), (2.6f, 4.7f), (2.6f, 5f), (2.3f, 5f) }, 18);
                _fab.Lathe(_wet[k], Q(x, 0, z), new[] { (2.3f, 4.7f), (0f, 4.75f) }, 18);
                Drips(Q(x, 0, z), 2.5f, 5.0f, k, 9, 0.8f);
            }
            // the mixer: a drum on a stand with a chute that has never once hit the vat
            _fab.Box(_iron, Q(42, 3, 7.2), new Vector3(3f, 6f, 3.4f));
            _fab.Lathe(_oxide, Q(42, 8.4, 9.2), new[] { (1f, 0f), (2f, 1f), (2.1f, 3f), (1.2f, 4.4f), (0.9f, 4.4f) }, 16, Quaternion.Euler(-78, 0, 0));
            foreach (var (k, x) in new[] { (0, -0.9f), (3, 0.1f), (2, 1.0f) })
                _fab.Box(_dry[k], Q(42 + x, 3.4, 8.95), new Vector3(0.7f, 5f + k * 0.3f, 0.12f));
            // the sprayers' rails over the bend
            foreach (var h in T.Hazards)
                if (h.Id == "paint")
                    foreach (var s in h.Spots!)
                    {
                        _fab.Beam(_steel, Q(s.X, 9.4, 28.8), Q(s.X, 9.4, 6), 0.35f, 0.5f);
                        _fab.Beam(_iron, Q(s.X, 9.4, 16.5), Q(s.X, 26, 16.5), 0.14f);
                    }
            // years of it on the floor: splats of every colour, off the road and on it (dull: the wet ones shine)
            var by = new RockMesh[Paints.Length];
            for (int k = 0; k < by.Length; k++) by[k] = new RockMesh();
            for (int i = 0; i < 210; i++)
            {
                Vec2 p = V(20 + 48 * RockMesh.Hash(i, 1, 9301), -4 + 33 * RockMesh.Hash(i, 2, 9301));
                double d = RoadDist(p);
                if (Math.Abs(d - W * 0.5) < 0.9 || p.X > 34.5 && p.X < 49 && p.Y < 6 || d < W * 0.5 && i % 4 != 0)
                    continue;
                Splat(by[i % by.Length], p, 0.35f + 1.1f * Mathf.Pow(RockMesh.Hash(i, 3, 9301), 2f), i, d < W * 0.5 ? 0.062 : 0.03);
            }
            for (int k = 0; k < by.Length; k++)
                by[k].Commit(Root, "old paint", _dry[k], false);
        }

        /// <summary>A splat on the floor: a blob with arms.</summary>
        void Splat(RockMesh m, Vec2 c, float r, int seed, double lift)
        {
            const int N = 18;
            Vector3 P(int k)
            {
                k %= N;
                float q = r * (k % 2 == 0 ? 0.62f + 0.75f * Mathf.Pow(RockMesh.Hash(k, seed, 9302), 2f) : 0.56f), a = k * Mathf.PI * 2f / N;
                return L(c + V(Math.Cos(a), Math.Sin(a)) * q, lift);
            }
            for (int k = 0; k < N; k++)
                m.Tri(L(c, lift), P(k), P(k + 1), Vector3.up, 2f);
        }

        void Tank(Vector3 p, float r, float h, int k)
        {
            _fab.Lathe(_cream, p, new[] { (r, 0f), (r, h), (r * 0.8f, h + 0.8f), (r * 0.25f, h + 1.2f), (0f, h + 1.2f) }, 18);
            foreach (float y in new[] { 0.3f, h * 0.36f, h * 0.7f, h - 0.3f })
                _fab.Lathe(_steel, p, new[] { (r * 1.03f, y), (r * 1.03f, y + 0.3f) }, 18);
            _fab.Lathe(_dry[k], p, new[] { (r * 1.015f, h * 0.42f), (r * 1.015f, h * 0.64f) }, 18);
            Drips(p, r * 1.0f, h, k, 13, 1.1f);
            Drips(p, r * 1.0f, h * 0.99f, (k + 2) % Paints.Length, 5, 0.6f);
        }

        /// <summary>Paint run down a round side from its rim, each run ending in a drop.</summary>
        void Drips(Vector3 p, float r, float top, int k, int n, float wide)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (i + 0.7f * RockMesh.Hash(i, k, 9310)) * Mathf.PI * 2f / n, len = top * (0.18f + 0.7f * RockMesh.Hash(i, k + 9, 9310)), w = wide * (0.35f + 0.5f * RockMesh.Hash(i, k + 18, 9310));
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var q = Quaternion.Euler(0, 90f - a * Mathf.Rad2Deg, 0);
                _fab.Box(_wet[k], p + o * (r + 0.03f) + Vector3.up * (top - len * 0.5f), new Vector3(w, len, 0.14f), q);
                _fab.Lathe(_wet[k], p + o * (r + 0.03f) + Vector3.up * (top - len - w * 0.3f), new[] { (0f, 0f), (w * 0.5f, w * 0.35f), (w * 0.45f, w * 0.8f) }, 8);
            }
        }

        // ------------------------------------------------------------------ the robot hall

        void RobotStands()
        {
            foreach (var h in T.Hazards)
            {
                if (h.Id != "robot_arm")
                    continue;
                bool west = h.A.X < 56;
                // (the stand is outside the runoff; the shoulder reaches over it to the hinge at the kerb: .Hazards hangs the arm there)
                double x = west ? 46.6 : 65.6, z = h.A.Y;
                if (!west)
                    _fab.Lathe(_iron, Q(x, 0, z), new[] { (0.9f, 0f), (0.9f, 1.2f), (0.75f, 1.4f) }, 14);
                _fab.Box(_yellow, Q(x, west ? 7.2 : 4.6, z), new Vector3(1.5f, west ? 2.4f : 7.4f, 1.5f));
                _fab.Box(_stripe, Q(x, west ? 6.0 : 1.9, z), new Vector3(1.56f, 0.8f, 1.56f), null, 1.6f);
                _fab.Tube(_iron, Q(x - 1, 8.0, z), Q(x + 1, 8.0, z), 0.95f, 14);
                _fab.Beam(_yellow, Q(x, 8.0, z), Q(h.A.X, 6.4, z), 1.05f, 1.2f);
                _fab.Tube(_black, Q(x, 8.9, z + 0.3), Q(h.A.X, 7.3, z + 0.3), 0.14f, 7);
                _fab.Tube(_oxide, Q(x, 8.9, z - 0.3), Q(h.A.X, 7.3, z - 0.3), 0.1f, 7);
                _fab.Tube(_iron, Q(h.A.X, 5.4, z), Q(h.A.X, 7.0, z), 0.62f, 14);
            }
        }
    }
}
