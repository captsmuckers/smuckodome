using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.World;
using UnityEngine;
using static SmuckoDome.Modes.Kart.Tracks.ParkView;
using S = SmuckoDome.Modes.Kart.Tracks.WildMesh.S;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>The pyramid: eight great steps with the forest growing on them, a gatehouse with the road through it, and inside one
    /// enormous closed chamber: painted walls, columns like trees, shafts of light from slots in the roof, gold, and the idol.</summary>
    public sealed partial class JungleView
    {
        const float TierIn = 4f, TierH = 7f;
        const int Tiers = 8;
        /// <summary>The gatehouse: how far it stands out of the pyramid's side, how high; where the road's hole is (z).</summary>
        const float GateOut = 38f, GateHigh = 21f, GateN = -171f, GateS = -135f;

        /// <summary>The chamber's columns (solid) and its shafts of light (where each falls on the floor).</summary>
        static readonly (Vec2 P, float R)[] Columns =
        {
            (V(-50, -174), 2.6f), (V(-32, -174), 2.6f), (V(-14, -174), 2.6f), (V(4, -174), 2.6f), (V(-15, -120.5f), 2.0f), (V(8, -120.5f), 2.0f), (V(-57, -153), 2.2f), (V(-57, -130), 2.0f),
        };
        static readonly (Vec2 At, float W)[] Shafts = { (V(-3, -139), 6.5f), (V(-26, -164), 4.6f), (V(-46, -146), 5f), (V(9, -167), 3.6f), (V(-20, -127), 3.4f) };
        static readonly Vec2 Slant_ = V(9, -13);   // (from the floor back to its slot in the roof)

        /// <summary>A strip of the carved bands along a wall: a to b, `row` 0..3 of the picture.</summary>
        static void Band(RockMesh m, Vec2 a, Vec2 b, double y0, double y1, int row, Vector3 face, double y0b = double.NaN)
        {
            float len = Vec2.Distance(a, b), u = Mathf.Max(1f, Mathf.Round(len / (float)(y1 - y0))) * 0.25f;
            Vector3 A = U(a, y0), B = U(b, y0), c = U(b, y1), d = U(a, y1);
            int v = m.Vertex(A, face, new Vector2(0, row * 0.25f + 0.005f), 1f);
            m.Vertex(B, face, new Vector2(u, row * 0.25f + 0.005f), 1f);
            m.Vertex(c, face, new Vector2(u, row * 0.25f + 0.245f), 1f);
            m.Vertex(d, face, new Vector2(0, row * 0.25f + 0.245f), 1f);
            if (Vector3.Dot(Vector3.Cross(B - A, c - A), face) > 0f) { m.Index(v, v + 1, v + 2); m.Index(v, v + 2, v + 3); }
            else { m.Index(v, v + 2, v + 1); m.Index(v, v + 3, v + 2); }
        }

        static Vector3 Dir3(double x, double z) => (U(V(x, z)) - U(Vec2.Zero)).normalized;

        void Brick(RockMesh m, double x0, double x1, double y0, double y1, double z0, double z1, float tile = 11f, bool bottom = false)
        {
            Vector3 P(double x, double y, double z) => U(V(x, z), y);
            m.Quad(P(x0, y0, z0), P(x1, y0, z0), P(x1, y1, z0), P(x0, y1, z0), Dir3(0, -1), tile);
            m.Quad(P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1), Dir3(0, 1), tile);
            m.Quad(P(x0, y0, z0), P(x0, y0, z1), P(x0, y1, z1), P(x0, y1, z0), Dir3(-1, 0), tile);
            m.Quad(P(x1, y0, z0), P(x1, y0, z1), P(x1, y1, z1), P(x1, y1, z0), Dir3(1, 0), tile);
            m.Quad(P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1), Vector3.up, tile);
            if (bottom)
                m.Quad(P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1), Vector3.down, tile);
        }

        void TempleLooks()
        {
            Later(Outside);
            Later(Passage);
            Later(Chamber);
            Later(IdolLooks);
        }

        // ------------------------------------------------------------------ outside

        void Outside()
        {
            var o = JungleTrack.Pyramid;
            var m = new RockMesh();
            var g = new RockMesh();
            var green = new WildMesh();
            float x0 = o.Position.X, x1 = o.End.X, z0 = o.Position.Y, z1 = o.End.Y, dn = -163f, ds = -143f;
            for (int k = 0; k < Tiers; k++)
            {
                float a = k * TierIn, y0 = k * TierH - (k == 0 ? 1f : 0f), y1 = (k + 1) * TierH, top = y1 - 1.5f;
                float ax = x0 + a, bx = x1 - a, az = z0 + a, bz = z1 - a;
                void Face4(Vec2 p, Vec2 q, Vector3 n)
                {
                    m.Quad(U(p, y0), U(q, y0), U(q, top), U(p, top), n, 11f);
                    Band(g, p, q, top, y1, k % 4, n);
                }
                Face4(V(ax, az), V(bx, az), Dir3(0, -1));
                Face4(V(ax, bz), V(bx, bz), Dir3(0, 1));
                Face4(V(ax, az), V(ax, bz), Dir3(-1, 0));
                if (y0 < DoorHigh - 0.5)
                {   // (the way in goes through these)
                    Face4(V(bx, az), V(bx, dn), Dir3(1, 0));
                    Face4(V(bx, ds), V(bx, bz), Dir3(1, 0));
                }
                else
                    Face4(V(bx, az), V(bx, bz), Dir3(1, 0));
                float n = a + TierIn;   // the ledge
                void Ledge(float px, float pz, float qx, float qz) => m.Quad(U(V(px, pz), y1), U(V(qx, pz), y1), U(V(qx, qz), y1), U(V(px, qz), y1), Vector3.up, 11f);
                if (k == Tiers - 1)
                    Ledge(ax, az, bx, bz);
                else
                {
                    Ledge(ax, az, bx, z0 + n);
                    Ledge(ax, z1 - n, bx, bz);
                    Ledge(ax, z0 + n, x0 + n, z1 - n);
                    Ledge(x1 - n, z0 + n, bx, z1 - n);
                }
                // what grows on it, and hangs over
                for (int q = 0; q < 64 - 4 * k; q++)
                {
                    float f = Hs(q, k, 7301), side = Hs(q, k + 20, 7301);
                    var p = side < 0.3f ? V(bx - 1.6f, Mathf.Lerp(az, bz, f)) : side < 0.62f ? V(Mathf.Lerp(ax, bx, f), bz - 1.6f) : side < 0.8f ? V(Mathf.Lerp(ax, bx, f), az + 1.6f) : V(ax + 1.6f, Mathf.Lerp(az, bz, f));
                    if (p.X > 14 && p.Y > GateN - 1 && p.Y < GateS + 1 && k < 3 || Math.Abs(p.Y + 153) < 8.5 && p.X > -24)
                        continue;
                    float r = Hs(q, k + 40, 7301);
                    var n2 = side < 0.3f ? V(1, 0) : side < 0.62f ? V(0, 1) : side < 0.8f ? V(0, -1) : V(-1, 0);
                    if (r < 0.4f) Vine(green, U(p + n2 * 1.75f, y1 + 0.1), 2.5f + 6f * Hs(q, k + 60, 7301), q + k * 70);
                    else if (r < 0.7f) Fern(green, U(p, y1), 1.0f + 1.4f * Hs(q, k + 60, 7301), q);
                    else if (r < 0.86f) green.Blob(U(p, y1 + 0.5), new Vector3(1.7f, 1.0f, 1.7f) * (0.7f + r), q % 2 == 0 ? S.Jungle : S.Lime, q, 0.32f, 0.1f, 0.95f, null, 8, 4);
                    else green.Add(Palm(q % 5, 6f), Matrix4x4.TRS(U(p, y1), Quaternion.Euler(0, q * 47f, 0), Vector3.one * (0.7f + 0.4f * Hs(q, k + 80, 7301))));
                }
            }
            // the house at the top: a dark door each side, a comb of stone on its roof
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, ty = Tiers * TierH;
            Brick(m, cx - 17, cx + 17, ty, ty + 7.5, cz - 13, cz + 13);
            Brick(m, cx - 19, cx + 19, ty + 7.5, ty + 9, cz - 15, cz + 15, 11f, true);
            for (int k = -3; k <= 3; k++)
                Brick(m, cx + k * 4.4 - 1.5, cx + k * 4.4 + 1.5, ty + 9, ty + 12 + 2.4 * (3 - Math.Abs(k)), cz - 1.4, cz + 1.4);
            // the great stair up its east side, over the gatehouse
            for (int k = 0; k < 40; k++)
            {
                float f = k / 40f, y = 14f + f * (ty - 14f), x = Mathf.Lerp(33.5f, x1 - Tiers * TierIn + 1f, f);
                Brick(m, x - 3.2, x, y - 2.5, y + 1.0, -160, -146);
            }
            foreach (float s in new[] { -161.6f, -144.4f })
                for (int k = 0; k < 8; k++)
                {
                    float f = k / 8f, y = 14f + f * (ty - 14f), x = Mathf.Lerp(33.5f, x1 - Tiers * TierIn + 1f, f);
                    Brick(m, x - 4.6, x + 0.4, y - 3, y + 3.4, s - 1.7, s + 1.7);
                }
            // the gatehouse: a frame round the way in; over it a serpent's open jaws, the road is its tongue
            Brick(m, 30, GateOut, -1, GateHigh, GateN, dn);
            Brick(m, 30, GateOut, -1, GateHigh, ds, GateS);
            Brick(m, 30, GateOut, DoorHigh, GateHigh, dn, ds, 11f, true);
            Brick(m, 29, GateOut + 1, GateHigh, GateHigh + 1.4, GateN - 1, GateS + 1, 11f, true);
            Band(g, V(GateOut + 0.06f, GateN), V(GateOut + 0.06f, GateS), DoorHigh + 2.2, DoorHigh + 6.2, 3, Dir3(1, 0));
            foreach (float s in new[] { GateN + 0.5f, ds + 0.5f })
                for (int k = 0; k < 2; k++)
                    Band(g, V(GateOut + 0.06f, s), V(GateOut + 0.06f, s + 7f), 0.6 + 7 * k, 7.6 + 7 * k, k == 0 ? 2 : 1, Dir3(1, 0));
            var jaws = new WildMesh();
            for (int k = 0; k < 9; k++)
            {   // its teeth
                float z = Mathf.Lerp(dn + 1.2f, ds - 1.2f, k / 8f), l = k == 1 || k == 7 ? 3.4f : 1.5f;
                jaws.Limb(U(V(GateOut + 0.5f, z), DoorHigh + 0.4), U(V(GateOut + 0.9f, z), DoorHigh - l), 0.62f, 0.06f, S.Snow, 6, k, 0f, false, 0.6f, 0.95f);
            }
            foreach (float s in new[] { -1f, 1f })
            {   // its eyes, gold, under stone brows
                var e = V(GateOut + 0.4f, -153 + s * 7.5f);
                jaws.Blob(U(e, DoorHigh + 4.4), new Vector3(1.5f, 2.0f, 2.0f), S.Ruin, 5, 0f, 0.2f, 0.6f, null, 12, 7);
                jaws.Limb(U(e + V(0.6, s * 3.0), DoorHigh + 7.6), U(e + V(1.2, -s * 2.6), DoorHigh + 5.6), 1.0f, 0.7f, S.Mossy, 7, 3, 0.1f, true, 0.3f, 0.8f);
                var ball = RockMesh.Put(Root, "gate eye", RockMesh.Ball(1, 0f, true, 14, 9), Mats.Glowing(new Color(1f, 0.7f, 0.1f), new Color(1.6f, 0.9f, 0.1f), "jungle_gate_eye"), false)!.transform;
                ball.localPosition = U(e + V(1.0, 0), DoorHigh + 4.4);
                ball.localScale = new Vector3(0.8f, 1.15f, 0.95f);
                jaws.Box(U(e + V(1.82, 0), DoorHigh + 4.4), new Vector3(0.1f, 1.7f, 0.34f), S.Dark, null, 0.1f);
            }
            jaws.Commit(Root, "gate jaws");
            for (int k = 0; k < 40; k++)
            {
                float z = Mathf.Lerp(GateN, GateS, Hs(k, 1, 7302));
                bool over = z > dn - 0.5f && z < ds + 0.5f;
                Vine(green, U(V(GateOut + 1.1f, z), GateHigh + 0.6), over ? 3f + 3f * Hs(k, 2, 7302) : 5f + 12f * Hs(k, 2, 7302), 400 + k);
            }
            for (int k = 0; k < 22; k++)
                Fern(green, U(V(33 + 5 * Hs(k, 3, 7302), Mathf.Lerp(GateN, GateS, Hs(k, 4, 7302))), GateHigh + 1.4), 1f + 1.2f * Hs(k, 5, 7302), k);
            m.Commit(Root, "pyramid", _blocks);
            g.Commit(Root, "pyramid carvings", _glyphs);
            green.Commit(Root, "pyramid green");
        }

        // ------------------------------------------------------------------ inside

        void Passage()
        {
            var m = new RockMesh();
            var g = new RockMesh();
            float x0 = 14f, x1 = 30.05f, dn = -163f, ds = -143f, h = (float)DoorHigh;
            foreach (var (z, s) in new[] { (dn, 1f), (ds, -1f) })
            {
                m.Quad(U(V(x0, z), 0), U(V(x1, z), 0), U(V(x1, z), 4), U(V(x0, z), 4), Dir3(0, s), 11f);
                Band(g, V(x0, z), V(x1, z), 4, 8, 3, Dir3(0, s));
                Band(g, V(x0, z), V(x1, z), 8, 11, 0, Dir3(0, s));
                m.Quad(U(V(x0, z), 11), U(V(x1, z), 11), U(V(x1, z + s * 3f), h), U(V(x0, z + s * 3f), h), Dir3(0, s) + Vector3.down, 11f);
            }
            m.Quad(U(V(x0, dn), h), U(V(x1, dn), h), U(V(x1, ds), h), U(V(x0, ds), h), Vector3.down, 11f);
            m.Quad(U(V(x0, dn), 0.02), U(V(38, dn), 0.02), U(V(38, ds), 0.02), U(V(x0, ds), 0.02), Vector3.up, 9f);
            m.Commit(Root, "passage", _blocks);
            g.Commit(Root, "passage carvings", _glyphs);
            foreach (float x in new[] { 18f, 28f })
                foreach (float s in new[] { -1f, 1f })
                    Torch(V(x, -153 + s * 9.4f), 4.6, V(0, -s), x > 20 == s > 0);
        }

        sealed class Fire
        {
            public Vector3 At;
            public float Size, Seed;
            public Renderer A = null!, B = null!;
        }

        readonly List<Fire> _fires = new List<Fire>();

        void Flame(Vector3 at, float size)
        {
            Renderer Q() => RockMesh.Put(Root, "flame", SoftPuff.Quad, _flame, false)!.GetComponent<Renderer>();
            _fires.Add(new Fire { At = at, Size = size, Seed = _fires.Count * 1.7f, A = Q(), B = Q() });
        }

        WildMesh? _irons;

        /// <summary>A torch in a bracket on a wall (o: out from it).</summary>
        void Torch(Vec2 p, double y, Vec2 o, bool light, double range = 17.0)
        {
            _irons ??= new WildMesh();
            var a = p + o * 0.75f;
            _irons.Limb(U(p, y - 0.4), U(a, y), 0.08f, 0.08f, S.Dark, 5).Limb(U(a, y - 0.7), U(a, y + 0.35), 0.1f, 0.24f, S.Bark, 7, 1, 0f, true, 0.2f, 0.5f).Limb(U(a, y + 0.2), U(a, y + 0.42), 0.29f, 0.32f, S.Dark, 8, 1, 0f, true);
            Flame(U(a, y + 0.85), 1.15f);
            if (light)
                Light(W3(a + o * 0.6f, y + 1.0), Col(1.0, 0.58, 0.2), range, 16.0);
        }

        void Chamber()
        {
            var r = Room.Floor;
            float x0 = r.Position.X, x1 = r.End.X, z0 = r.Position.Y, z1 = r.End.Y, top = (float)Room.High;
            var m = new RockMesh();
            var g = new RockMesh();
            var fl = new RockMesh();
            var stair = T.Openings.Find(q => q.Id == "stair")!;
            // the floor: four metres at a time, one round the pit
            void Floor(float ax, float az, float s) => fl.Quad(U(V(ax, az), 0.02), U(V(ax + s, az), 0.02), U(V(ax + s, az + s), 0.02), U(V(ax, az + s), 0.02), Vector3.up, 16f);
            var dig = _cut.Dig;
            for (float x = x0; x < x1; x += 4)
                for (float z = z0; z < z1; z += 4)
                {
                    if (!dig.Intersects(new Rect2(V(x, z), V(4, 4))))
                    {
                        Floor(x, z, Math.Min(4f, Math.Min(x1 - x, z1 - z)) < 4f ? 4f : 4f);
                        continue;
                    }
                    for (int j = 0; j < 4; j++)
                        for (int i = 0; i < 4; i++)
                        {
                            var mid = V(x + i + 0.5, z + j + 0.5);
                            bool hole = RoadDist(mid) < 12.6 && FloorY(mid) < -0.0001;
                            if (!hole && z + j < z1)
                                Floor(x + i, z + j, 1f);
                        }
                }
            fl.Commit(Root, "chamber floor", _slab, false);
            // the walls: blocks, three carved bands, the last courses stepping in under the roof
            void Wall(Vec2 a, Vec2 b, Vector3 n, float from)
            {
                void Course(float y0, float y1)
                {
                    if (y1 > from)
                        m.Quad(U(a, Math.Max(from, y0)), U(b, Math.Max(from, y0)), U(b, y1), U(a, y1), n, 11f);
                }
                Course(0, 5);
                if (from < 5f) Band(g, a, b, 5, 10, 2, n); else Course(5, from < 14f ? 14 : 10);
                if (from < 10f) { Course(10, 14); }
                else if (from < 14.5f && from > 10f) { }
                Band(g, a, b, 14, 19, 3, n);
                Course(19, 23);
                Band(g, a, b, 23, 26, 0, n);
                Course(26, top);
            }
            Wall(V(x0, z0), V(x1, z0), Dir3(0, 1), 0);
            Wall(V(x0, z0), V(x0, z1), Dir3(1, 0), 0);
            Wall(V(x1, z0), V(x1, -163), Dir3(-1, 0), 0);
            Wall(V(x1, -143), V(x1, z1), Dir3(-1, 0), 0);
            Wall(V(x1, -163), V(x1, -143), Dir3(-1, 0), 14);
            Wall(V(x0, z1), V(stair.A.X, z1), Dir3(0, -1), 0);
            Wall(V(stair.B.X, z1), V(x1, z1), Dir3(0, -1), 0);
            {   // over the stair
                Vec2 a = V(stair.A.X, z1), b = V(stair.B.X, z1);
                var n = Dir3(0, -1);
                m.Quad(U(a, StairHigh), U(b, StairHigh), U(b, 14), U(a, 14), n, 11f);
                Band(g, a + V(0, -0.04), b + V(0, -0.04), StairHigh + 0.5, StairHigh + 4.5, 2, n);
                Band(g, a, b, 14, 19, 3, n);
                m.Quad(U(a, 19), U(b, 19), U(b, top), U(a, top), n, 11f);
                Band(g, a + V(0, -0.04), b + V(0, -0.04), 23, 26, 0, n);
                m.Quad(U(a, StairHigh), U(b, StairHigh), U(b + V(0, 8), StairHigh), U(a + V(0, 8), StairHigh), Vector3.down, 11f);   // the arch's underside
                foreach (var (q, s) in new[] { (a, 1.0), (b, -1.0) })
                    m.Quad(U(q, -8), U(q + V(0, 8), -8), U(q + V(0, 8), StairHigh), U(q, StairHigh), Dir3(s, 0), 11f);
                m.Quad(U(a + V(0, 8), -2), U(b + V(0, 8), -2), U(b + V(0, 8), StairHigh), U(a + V(0, 8), StairHigh), n, 11f);
            }
            // corbels, the roof and its beams, the slots the light falls through
            for (int k = 0; k < 4; k++)
            {
                float i = 1.3f * (k + 1), y0 = top - 6f + 1.5f * k, y1 = y0 + 1.5f, o2 = 1.3f * k;
                Brick(m, x0, x1, y0, y1, z0, z0 + i, 11f, true);
                Brick(m, x0, x1, y0, y1, z1 - i, z1, 11f, true);
                Brick(m, x0, x0 + i, y0, y1, z0 + o2, z1 - o2, 11f, true);
                Brick(m, x1 - i, x1, y0, y1, z0 + o2, z1 - o2, 11f, true);
            }
            m.Quad(U(V(x0, z0), top), U(V(x1, z0), top), U(V(x1, z1), top), U(V(x0, z1), top), Vector3.down, 11f);
            for (float x = x0 + 9.5f; x < x1; x += 19f)
                Brick(m, x - 1.2, x + 1.2, top - 2.2, top, z0, z1, 11f, true);
            var sky = Mats.Unlit(new Color(1.5f, 1.45f, 1.0f), "jungle_slot");
            var pool = SoftPuff.Mat(new Color(1f, 0.92f, 0.6f, 0.75f), "jungle_sunpool");
            var green = new WildMesh();
            var slots = new RockMesh();
            int id = 0;
            foreach (var (p, w) in Shafts)
            {
                var up = p + Slant_ * (w > 5f ? 1f : 0.9f);
                float lx = w * 0.62f, lz = w * 0.5f;
                slots.Quad(U(up + V(-lx, -lz), top - 0.06), U(up + V(lx, -lz), top - 0.06), U(up + V(lx, lz), top - 0.06), U(up + V(-lx, lz), top - 0.06), Vector3.down);
                foreach (var (dx, dz, sx, sz) in new[] { (0f, -lz - 0.5f, lx + 1f, 0.5f), (0f, lz + 0.5f, lx + 1f, 0.5f), (-lx - 0.5f, 0f, 0.5f, lz), (lx + 0.5f, 0f, 0.5f, lz) })
                    Brick(m, up.X + dx - sx, up.X + dx + sx, top - 1.0, top, up.Y + dz - sz, up.Y + dz + sz, 11f, true);
                Beam(U(p, 0.05), U(up, top - 0.1), w);
                var disc = RockMesh.Put(Root, "sun on the floor", RockMesh.Ring(0f), pool, false)!.transform;
                disc.localPosition = U(p, 0.09);
                disc.localScale = new Vector3(w * 0.8f, 1, w * 0.65f);
                Light(W3(p + Slant_ * 0.12f, 5.5), Col(1.0, 0.88, 0.55), w > 5f ? 30 : 22, w > 5f ? 60 : 32);
                for (int k = 0; k < 9; k++)
                {
                    float a = k * 0.7f + id;
                    Vine(green, U(up + V(Math.Cos(a) * (lx + 0.6), Math.Sin(a) * (lz + 0.6)), top - 0.8), 3f + 9f * Hs(k, id, 7311), 500 + id * 20 + k);
                }
                for (int k = 0; k < 9; k++)   // (what grows where the light falls)
                {
                    var q = p + V(Math.Cos(k * 2.4), Math.Sin(k * 2.4)) * (w * (0.35f + 0.5f * Hs(k, id, 7312)));
                    if (RoadDist(q) > W * 0.5 + 1.2 && T.DipAt(q).Dip == null && Vec2.Distance(q, JungleTrack.Idol) > 13f)
                        Fern(green, U(q), 0.6f + 0.8f * Hs(k, id, 7313), k);
                }
                id++;
            }
            slots.Commit(Root, "roof slots", sky, false);
            // columns: a carved drum over a foot, creepers up them, a stepped head
            foreach (var (p, r0) in Columns)
            {
                Brick(m, p.X - r0 * 1.25, p.X + r0 * 1.25, 0, 1.6, p.Y - r0 * 1.25, p.Y + r0 * 1.25);
                Brick(m, p.X - r0, p.X + r0, 1.6, top - 5, p.Y - r0, p.Y + r0);
                for (int k = 0; k < 4; k++)
                    foreach (var (n, t) in new[] { (V(1, 0), V(0, 1)), (V(-1, 0), V(0, 1)), (V(0, 1), V(1, 0)), (V(0, -1), V(1, 0)) })
                        Band(g, p + n * (r0 + 0.03f) - t * r0, p + n * (r0 + 0.03f) + t * r0, 3 + 6.4 * k, 3 + 6.4 * k + 2 * r0, k % 4, Dir3(n.X, n.Y));
                for (int k = 0; k < 3; k++)
                    Brick(m, p.X - r0 * (1.15 + 0.3 * k), p.X + r0 * (1.15 + 0.3 * k), top - 5 + 1.7 * k, top - 3.3 + 1.7 * k, p.Y - r0 * (1.15 + 0.3 * k), p.Y + r0 * (1.15 + 0.3 * k), 11f, true);
                for (int k = 0; k < 5; k++)
                    Vine(green, U(p + V(Math.Cos(k * 1.3) * r0 * 1.2, Math.Sin(k * 1.3) * r0 * 1.2), top - 5), 5f + 12f * Hs(k, (int)p.X, 7314), 700 + k);
            }
            // roots come in through the walls
            for (int k = 0; k < 16; k++)
            {
                bool w = k % 2 == 0;
                float f = Hs(k, 1, 7315);
                var p = w ? V(x0 + 0.3f, Mathf.Lerp(z0, z1, f)) : V(Mathf.Lerp(x0, x1, f), z0 + 0.3f);
                float y = 26f - 5f * Hs(k, 2, 7315), l = 9f + 12f * Hs(k, 3, 7315);
                for (int q = 0; q < 5; q++)
                {
                    double a = q * 0.35 - 0.7;
                    Vec2 At(double d) => p + (w ? V(0.12 * d, Math.Sin(a) * d * 0.5 + 0.4 * Math.Sin(d)) : V(Math.Sin(a) * d * 0.5 + 0.4 * Math.Sin(d), 0.12 * d)) * 0.8f;
                    for (int e = 0; e < 4; e++)
                        green.Limb(U(At(l * e / 4.0), y - l * e / 4.0), U(At(l * (e + 1) / 4.0), y - l * (e + 1) / 4.0), 0.34f - 0.07f * e, 0.27f - 0.07f * e, S.Bark, 5, q, 0.1f, false, 0.3f, 0.6f);
                }
            }
            // gold heaped along the walls and round the idol's foot
            foreach (var (p, s) in new[] { (V(-23, -182), 1.4f), (V(-41, -181), 1.1f), (V(-5, -181), 1.5f), (V(10, -181), 1.0f), (V(-58, -166), 1.2f), (V(-58, -142), 1.0f), (V(-2, -118.5f), 1.1f), (V(-14, -139), 0.7f), (V(10.5f, -125), 0.9f), (V(11, -138), 0.7f) })
                Heap(p, 0.0, s * 2.4f, (int)(p.X * 7 + p.Y));
            m.Commit(Root, "chamber", _blocks);
            g.Commit(Root, "chamber carvings", _glyphs);
            green.Commit(Root, "chamber green");
            foreach (var (p, o, l) in new[] { (V(-62, -178), V(1, 0), true), (V(-62, -160), V(1, 0), false), (V(-62, -138), V(1, 0), true), (V(-41, -186), V(0, 1), true), (V(-23, -186), V(0, 1), false), (V(-5, -186), V(0, 1), true), (V(14, -176), V(-1, 0), false), (V(14, -133), V(-1, 0), true), (V(-18, -116), V(0, -1), false), (V(-55, -116), V(0, -1), true), (V(-21, -116), V(0, -1), true) })
                Torch(p, 6.4, o, l, 26.0);
            foreach (var p in new[] { V(-18, -166), V(8, -142), V(-48, -164), V(-21, -141) })
                Brazier(p);
            _irons?.Commit(Root, "torches");
            _irons = null;
        }

        /// <summary>A standing bowl of fire.</summary>
        void Brazier(Vec2 p)
        {
            _irons ??= new WildMesh();
            for (int k = 0; k < 3; k++)
                _irons.Limb(U(p + V(Math.Cos(k * 2.1), Math.Sin(k * 2.1)) * 0.8f), U(p, 1.5), 0.1f, 0.08f, S.Dark, 5);
            _irons.Limb(U(p, 1.3), U(p, 1.9), 0.4f, 1.0f, S.Dark, 10, 1, 0f, true, 0.3f, 0.6f);
            Flame(U(p, 2.7), 2.2f);
            Light(W3(p, 3.4), Col(1.0, 0.55, 0.18), 20, 22);
        }

        /// <summary>A shaft of light, w wide, from the floor up to its slot: four sheets of it crossed.</summary>
        void Beam(Vector3 foot, Vector3 top, float w, Material? mat = null)
        {
            var m = new RockMesh();
            var d = (top - foot).normalized;
            Vector3 a = Vector3.Cross(d, Vector3.forward).normalized, b = Vector3.Cross(d, a).normalized;
            for (int k = 0; k < 4; k++)
            {
                float t = k * Mathf.PI / 4f;
                var s = (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * (w * 0.62f);
                int v = m.Vertex(foot - s * 1.25f, Vector3.up, new Vector2(0, 0), 1f);
                m.Vertex(foot + s * 1.25f, Vector3.up, new Vector2(1, 0), 1f);
                m.Vertex(top + s, Vector3.up, new Vector2(1, 1), 1f);
                m.Vertex(top - s, Vector3.up, new Vector2(0, 1), 1f);
                m.Index(v, v + 1, v + 2);
                m.Index(v, v + 2, v + 3);
            }
            m.Commit(Root, "shaft of light", mat ?? _beam, false);
        }

        /// <summary>A heap of gold: coins to its foot, cups, plates and chests sunk in it.</summary>
        void Heap(Vec2 p, double y, float r, int seed)
        {
            var m = new RockMesh();
            var top = U(p, y);
            const int A = 20, B = 7;
            Vector3 P(int i, int j)
            {
                float f = (float)j / B, a = i % A * Mathf.PI * 2f / A, rr = r * f * (0.86f + 0.28f * Hs(i % A, 1, seed));
                return top + new Vector3(Mathf.Cos(a) * rr, r * 0.52f * Mathf.Pow(1f - f, 1.25f) + (j < B ? 0.07f * r * (Hs(i % A, j, seed) - 0.5f) : -0.05f), Mathf.Sin(a) * rr);
            }
            for (int j = 0; j < B; j++)
                for (int i = 0; i < A; i++)
                    m.Quad(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1), Vector3.up, 2f);
            for (int k = 0; k < (int)(r * 34); k++)
            {   // loose coins
                float f = Mathf.Sqrt(Hs(k, 2, seed)) * 1.22f, a = Hs(k, 3, seed) * 6.28f, c = 0.13f + 0.05f * Hs(k, 4, seed);
                var q = top + new Vector3(Mathf.Cos(a) * r * f, r * 0.52f * Mathf.Pow(Mathf.Max(0f, 1f - f), 1.25f) + 0.07f, Mathf.Sin(a) * r * f);
                var t = Quaternion.Euler(50f * (Hs(k, 5, seed) - 0.5f), k * 40f, 50f * (Hs(k, 6, seed) - 0.5f));
                for (int e = 0; e < 6; e++)
                    m.Tri(q, q + t * new Vector3(Mathf.Cos(e * 1.047f) * c, 0, Mathf.Sin(e * 1.047f) * c), q + t * new Vector3(Mathf.Cos(e * 1.047f + 1.047f) * c, 0, Mathf.Sin(e * 1.047f + 1.047f) * c), Vector3.up, 2f);
            }
            void Turned(Vector3 at, Quaternion t, params (float R, float Y)[] prof)
            {
                for (int j = 0; j < prof.Length - 1; j++)
                    for (int e = 0; e < 10; e++)
                    {
                        float a = e * 0.6283f, b = a + 0.6283f;
                        Vector3 V3_(float ang, (float R, float Y) q) => at + t * new Vector3(Mathf.Cos(ang) * q.R, q.Y, Mathf.Sin(ang) * q.R);
                        m.Quad(V3_(a, prof[j]), V3_(b, prof[j]), V3_(b, prof[j + 1]), V3_(a, prof[j + 1]), t * new Vector3(Mathf.Cos(a + 0.3f), 0.1f, Mathf.Sin(a + 0.3f)), 2f);
                    }
            }
            for (int k = 0; k < 2 + (int)(r * 1.6f); k++)
            {
                float f = 0.2f + 0.7f * Hs(k, 7, seed), a = k * 2.4f + seed, s = 0.8f + 0.5f * Hs(k, 8, seed);
                var at = top + new Vector3(Mathf.Cos(a) * r * f, r * 0.52f * Mathf.Pow(1f - f, 1.25f) - 0.05f, Mathf.Sin(a) * r * f);
                var t = Quaternion.Euler(40f * (Hs(k, 9, seed) - 0.5f), k * 70f, 60f * (Hs(k, 10, seed) - 0.5f));
                if (k % 3 == 0) Turned(at, t, (0.2f * s, 0f), (0.06f * s, 0.12f * s), (0.06f * s, 0.3f * s), (0.26f * s, 0.45f * s), (0.24f * s, 0.75f * s));
                else if (k % 3 == 1) Turned(at, t, (0.16f * s, 0f), (0.42f * s, 0.3f * s), (0.44f * s, 0.55f * s), (0.17f * s, 0.85f * s), (0.24f * s, 1.0f * s));
                else Turned(at + Vector3.up * 0.2f, t * Quaternion.Euler(60, 0, 0), (0f, 0.05f), (0.3f * s, 0.05f), (0.5f * s, 0.12f), (0.52f * s, 0f));
            }
            m.Commit(Root, "gold", _gold);
        }

        // ------------------------------------------------------------------ the idol

        /// <summary>The idol: a squatting guardian 24 m high, all shoulders, brow and teeth, a bowl of fire in its lap; jade eyes.</summary>
        void IdolLooks()
        {
            var c = JungleTrack.Idol;
            var m = new RockMesh();
            var g = new RockMesh();
            var gold = new RockMesh();
            void B(RockMesh q, double x, double y, double z, double sx, double sy, double sz, float tile = 11f)   // (it faces north, the road)
                => Brick(q, c.X + x - sx * 0.5, c.X + x + sx * 0.5, y, y + sy, c.Y + z - sz * 0.5, c.Y + z + sz * 0.5, tile, true);
            B(m, 0, 0, 0, 17, 1.6, 17); B(m, 0, 1.6, 0, 14, 1.6, 14);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                B(m, s * 3.9, 3.2, -1.6, 2.8, 5.0, 6.4);        // legs folded, knees up
                B(m, s * 3.9, 3.2, -4.2, 3.2, 1.3, 2.6);
                B(m, s * 5.1, 9.6, 1.2, 2.4, 6.4, 3.4);         // upper arms
                B(m, s * 4.3, 8.2, -2.4, 2.0, 2.0, 5.4);        // forearms on the knees
                B(gold, s * 5.1, 12.0, 1.2, 2.7, 0.9, 3.7, 2f);
                B(gold, s * 4.3, 8.0, -4.2, 2.3, 2.4, 0.8, 2f);
                B(m, s * 3.6, 17.2, 0.3, 1.0, 3.6, 2.4);        // ears, and the gold in them
                B(gold, s * 4.3, 16.6, 0.0, 0.7, 1.7, 1.7, 2f);
                B(m, s * 1.7, 20.0, -3.4, 2.8, 0.9, 1.4);       // brows
            }
            B(m, 0, 3.2, 1.4, 7.4, 12.4, 5.6);
            B(m, 0, 15.6, -0.2, 6.6, 6.0, 5.6);                  // the head
            B(m, 0, 17.6, -3.4, 1.4, 2.5, 1.2);                  // nose
            B(m, 0, 15.2, -3.2, 5.2, 0.7, 1.0); B(m, 0, 17.1, -3.2, 5.2, 0.5, 0.9);
            for (int k = 0; k < 6; k++)
                B(gold, -2.0 + 0.8 * k, 15.9, -3.1, 0.62, 1.2, 0.6, 2f);
            B(gold, 0, 21.6, -0.2, 7.4, 1.1, 6.4, 2f);          // the crown, a fan of plates on it
            for (int k = -3; k <= 3; k++)
                B(k % 2 == 0 ? gold : m, k * 1.25, 22.7, -0.6, 1.05, 4.4 - 0.75 * Math.Abs(k), 0.8, 2f);
            B(gold, 0, 11.0, -1.6, 4.8, 3.2, 0.5, 2f);          // the plate on its chest
            Band(g, c + V(-3.7, -1.46), c + V(3.7, -1.46), 5.2, 8.9, 1, Dir3(0, -1));
            foreach (var (n, t) in new[] { (V(1, 0), V(0, 1)), (V(-1, 0), V(0, 1)), (V(0, 1), V(1, 0)), (V(0, -1), V(1, 0)) })
                Band(g, c + n * 8.54f - t * 8.5f, c + n * 8.54f + t * 8.5f, 0.05, 1.55, 0, Dir3(n.X, n.Y));
            m.Commit(Root, "idol", _blocks);
            g.Commit(Root, "idol carvings", _glyphs);
            gold.Commit(Root, "idol gold", _goldPlate);
            var jade = Mats.Glowing(new Color(0.1f, 0.9f, 0.5f), new Color(0.3f, 3.0f, 1.5f), "jungle_jade");
            foreach (float s in new[] { -1f, 1f })
            {
                var e = RockMesh.Put(Root, "idol eye", RockMesh.Ball(1, 0f, true, 12, 8), jade, false)!.transform;
                e.localPosition = U(c + V(s * 1.65, -3.0), 19.2);
                e.localScale = new Vector3(0.95f, 0.62f, 0.4f);
            }
            Light(W3(c + V(0, -7), 18.5), Col(0.35, 1.0, 0.65), 15, 14);
            var bowl = new WildMesh();
            bowl.Limb(U(c + V(0, -4.6), 7.6), U(c + V(0, -4.6), 9.0), 0.8f, 2.0f, S.Dark, 12, 1, 0f, true, 0.4f, 0.7f);
            bowl.Commit(Root, "idol bowl");
            Flame(U(c + V(0, -4.6), 10.6), 3.6f);
            Light(W3(c + V(0, -8.5), 11), Col(1.0, 0.55, 0.18), 26, 40);
        }
    }
}
