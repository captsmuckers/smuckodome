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
    /// <summary>What's out of the hall: the inside of the cooling tower with its ledge and its black pit, the pipe bridge, the slag heap, the scrap
    /// yard, the proving ground, the barriers along the road, the rest of the works in the haze.</summary>
    public sealed partial class FactoryView
    {
        // ------------------------------------------------------------------ the cooling tower

        /// <summary>The tower's wall from inside: (radius, height).</summary>
        static readonly (float R, float Y)[] Shell = { (35f, -9f), (35f, 4f), (35f, 16f), (34.4f, 24f), (32.4f, 32f), (29.8f, 42f), (27.4f, 52f), (26.4f, 60f), (26.8f, 68f), (28f, 75f) };

        static (float R, float Y)[] ShellFrom(float y0, float grow, float y1 = 75f)
        {
            var o = new List<(float, float)>();
            float At(float y)
            {
                for (int k = 1; k < Shell.Length; k++)
                    if (y <= Shell[k].Y)
                        return Mathf.Lerp(Shell[k - 1].R, Shell[k].R, Mathf.InverseLerp(Shell[k - 1].Y, Shell[k].Y, y));
                return Shell[Shell.Length - 1].R;
            }
            o.Add((At(y0) + grow, y0));
            foreach (var (r, y) in Shell)
                if (y > y0 + 0.1f && y < y1 - 0.1f)
                    o.Add((r + grow, y));
            o.Add((At(y1) + grow, y1));
            return o.ToArray();
        }

        void TowerLook()
        {
            var foot = Q(Tower.X, 0, Tower.Y);
            void Arc(double a0, double a1, float y0)
            {
                float b0 = (float)(-a1 * 180.0 / Math.PI), b1 = (float)(-a0 * 180.0 / Math.PI);
                int n = Math.Max(1, Mathf.CeilToInt((b1 - b0) / 6f));
                _fab.Lathe(_conc, foot, ShellFrom(y0, 0f), n, null, 8f, true, b0, b1);
                _fab.Lathe(_conc, foot, ShellFrom(y0, 1.2f), n, null, 8f, false, b0, b1);
            }
            foreach (var (a0, a1) in _arcs)
                Arc(a0, a1, -9f);
            foreach (var (a0, a1, y) in _doors)
            {
                Arc(a0, a1, (float)(y + TowerDoor));
                // its frame: a ring of striped steel you drive through
                int n = Math.Max(2, (int)((a1 - a0) * 35 / 2.5));
                for (int i = 0; i < n; i++)
                {
                    Vec2 p = OnTower(a0 + (a1 - a0) * i / n, 35.6), q = OnTower(a0 + (a1 - a0) * (i + 1) / n, 35.6);
                    _fab.Beam(_stripe, U(p, y + TowerDoor), U(q, y + TowerDoor), 2.0f, 1.2f, 1.6f);
                }
                foreach (double a in new[] { a0, a1 })
                    _fab.Beam(_yellow, U(OnTower(a, 35.6), y - 4), U(OnTower(a, 35.6), y + TowerDoor + 0.6), 1.9f, 1.1f);
            }
            _fab.Lathe(_conc, foot, new[] { (28f, 75f), (28f, 75.8f), (29.4f, 75.8f), (29.4f, 74.6f) }, 60, null, 8f);
            // ribs up the inside, two walkways, stays; patches nailed over the worst of the cracks
            for (int k = 0; k < 24; k++)
            {
                double a = k * Math.PI / 12.0 + 0.04;
                bool door = _doors.Exists(d => { double m = (d.A0 + d.A1) * 0.5, h = (d.A1 - d.A0) * 0.5 + 0.05; double q = GdMath.FPosMod(a - m + Math.PI, Math.PI * 2) - Math.PI; return Math.Abs(q) < h; });
                float y0 = door ? 26f : -7f;
                var pr = ShellFrom(y0, -0.35f, 74f);
                for (int i = 0; i < pr.Length - 1; i++)
                    _fab.Beam(_conc, U(OnTower(a, pr[i].R), pr[i].Y), U(OnTower(a, pr[i + 1].R), pr[i + 1].Y), 0.8f, 0.8f, 8f);
            }
            foreach (float y in new[] { 27f, 44f })
            {
                float r = ShellFrom(y, 0f)[0].R;
                _fab.Lathe(_steel, foot, new[] { (r - 1.7f, y), (r + 0.2f, y), (r + 0.2f, y + 0.15f), (r - 1.7f, y + 0.15f), (r - 1.7f, y) }, 60);
                foreach (float h in new[] { 0.6f, 1.2f })
                    _fab.Lathe(_yellow, foot, new[] { (r - 1.72f, y + h), (r - 1.62f, y + h), (r - 1.62f, y + h + 0.09f), (r - 1.72f, y + h + 0.09f), (r - 1.72f, y + h) }, 60);
            }
            for (int k = 0; k < 22; k++)
            {
                double a = Math.PI * 2 * RockMesh.Hash(k, 1, 9401), y = 9 + 30 * RockMesh.Hash(k, 2, 9401);
                if (_doors.Exists(d => a > d.A0 - 0.12 && a < d.A1 + 0.12) && y < 27)
                    continue;
                float r = ShellFrom((float)y, 0f)[0].R - 0.12f;
                var o = OnTower(a, r);
                var q = Quaternion.LookRotation(U(OnTower(a, 1)) - U(OnTower(a, 0)));
                if (k % 3 == 0)
                    for (int i = 0; i < 3; i++)
                        _fab.Box(_wood, U(o, y + (i - 1) * 0.75), new Vector3(4.2f + i % 2, 0.62f, 0.14f), q * Quaternion.Euler(0, 0, 9f * (RockMesh.Hash(k, i, 9402) - 0.5f)), 2f);
                else
                    _fab.Box(k % 3 == 1 ? _rust : _tin, U(o, y), new Vector3(3.4f, 2.6f, 0.12f), q * Quaternion.Euler(0, 0, 24f * (RockMesh.Hash(k, 4, 9402) - 0.5f)));
            }
            // the big pipes that feed it, in through the wall and down into the pit
            foreach (double a in new[] { 2.05, 2.35, 2.65 })
            {
                _fab.Tube(_rust, U(OnTower(a, 35.4), 3.5), U(OnTower(a, 27.5), 3.5), 1.35f, 14);
                _fab.Tube(_rust, U(OnTower(a, 27.5), 4.6), U(OnTower(a, 27.5), PitY - 1), 1.35f, 14);
                foreach (double r in new[] { 28.6, 32.5 })
                    _fab.Tube(_steel, U(OnTower(a, r), 3.5), U(OnTower(a, r + 0.5), 3.5), 1.6f, 14);
            }
            // the pit: black water, a mast out of it for the sweeper
            var pool = RockMesh.Put(Root, "pit water", RockMesh.Ring(0f), _oil, false)!.transform;
            pool.localPosition = Q(Tower.X, PitY, Tower.Y);
            pool.localScale = new Vector3(35.5f, 1f, 35.5f);
            _fab.Truss(_yellow, Q(Tower.X - 0.8, PitY - 1, Tower.Y), Q(Tower.X - 0.8, 24, Tower.Y), 1.6f, 1.6f, 0.22f, 2.0f);
            _fab.Lathe(_iron, Q(Tower.X, PitY, Tower.Y), new[] { (3.6f, -1f), (3.6f, 0.7f), (2.2f, 1.6f), (1.6f, 1.6f) }, 16);
            _fab.Commit(Root, "tower");
            for (int k = 0; k < 9; k++)
            {
                double s = _sTower0 + (_sTower1 - _sTower0) * (k + 0.5) / 9;
                var p = Vec2.Lerp(T.AtLap(s), Tower, 0.25f);
                Lit(p.X, Ln.ProfAt(s) + 9.5, p.Y, Noon, 34, 200);
            }
            Lit(Tower.X - 7, 6, Tower.Y + 4, Noon, 40, 260);
            Lit(Tower.X + 6, 34, Tower.Y + 5, Noon, 60, 600);
            // daylight straight down the middle
            var beam = new RockMesh();
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 4f;
                var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                int i = beam.Vertex(foot + o * -17f + Vector3.up * 2f, Vector3.up, new Vector2(0, 0), 1f);
                beam.Vertex(foot + o * 17f + Vector3.up * 2f, Vector3.up, new Vector2(1, 0), 1f);
                beam.Vertex(foot + o * 25f + Vector3.up * 73f, Vector3.up, new Vector2(1, 1), 1f);
                beam.Vertex(foot + o * -25f + Vector3.up * 73f, Vector3.up, new Vector2(0, 1), 1f);
                beam.Index(i, i + 1, i + 2);
                beam.Index(i, i + 2, i + 3);
            }
            beam.Commit(Root, "daylight", _shaft, false);
            // the covered way from the hall's north door to the tower
            var g = T.Openings.Find(x => x.Id == "north")!;
            double yd = GroundH((g.A + g.B) * 0.5f) + DoorHigh;
            _fab.Box(_tin, Q(60.2, yd + 0.6, -73), new Vector3(22f, 0.5f, 7.5f));
            foreach (var (x0, x1) in new[] { (49.2, 49.6), (71.0, 72.0) })
                _fab.Beam(_brick, Q(x0, yd * 0.5, -69.8), Q(x1, yd * 0.5, -76.4), 0.8f, (float)yd + 1f);
            _fab.Commit(Root, "covered way");
        }

        // ------------------------------------------------------------------ the barriers

        void BarrierLooks()
        {
            double bridge = Lap(27, 0.5), foot = Lap(FactoryTrack.HeapFoot, 0.3), scrap = Lap(32, 0.15), test = Lap(34, 0.75);
            var bags = new ToyMesh();
            int id = 0;
            foreach (var (a, b, y0, y1, s, side) in _walls)
            {
                id++;
                var d = Vec2.Normalize(b - a);
                var o = new Vec2(-d.Y, d.X) * side;   // (away from the road)
                Vector3 A(double up, float off = 0f) => U(a + o * off, y0 + up);
                Vector3 B(double up, float off = 0f) => U(b + o * off, y1 + up);
                if (s < _sTower1 + 1)
                {   // the tower's parapet
                    _fab.Beam(_conc, A(0.3), B(0.3), 0.8f, 2.2f, 8f);
                    _fab.Beam(_stripe, A(1.45), B(1.45), 0.86f, 0.24f, 1.6f);
                }
                else if (s < bridge)
                {   // the bridge's pipes: a fat one and two thin ones, on saddles
                    _fab.Tube(_rust, A(0.75, 0.35f), B(0.75, 0.35f), 0.78f, 12, false);
                    _fab.Tube(id % 5 == 0 ? _steel : _oxide, A(1.9, 0.5f), B(1.9, 0.5f), 0.34f, 9, false);
                    _fab.Box(_steel, A(0.75, 0.35f), new Vector3(0.5f, 2.0f, 1.9f), Along(d) * Quaternion.Euler(0, 90, 0));
                    _fab.Beam(_iron, A(-1.4, 1.2f), B(-1.4, 1.2f), 0.6f, 2.2f);
                }
                else if (s < foot)
                {   // armour plate that failed its test, propped along the hill
                    float h = 1.7f + 0.9f * RockMesh.Hash(id, 1, 9410), lean = 9f * (RockMesh.Hash(id, 2, 9410) - 0.5f);
                    _fab.Box(id % 3 == 0 ? _green : id % 3 == 1 ? _rust : _iron, (A(0) + B(0)) * 0.5f + Vector3.up * (h * 0.5f - 0.3f), new Vector3(0.24f, h, Vec2.Distance(a, b) + 0.3f), Quaternion.LookRotation(B(0) - A(0)) * Quaternion.Euler(lean, 0, 0));
                    for (int k = 0; k < 3; k++)
                        _fab.Tube(_black, Vector3.Lerp(A(0.5 + 0.5 * RockMesh.Hash(id, k, 9411), -0.14f), B(0.5 + 0.5 * RockMesh.Hash(id, k, 9411), -0.14f), 0.2f + 0.3f * k), Vector3.Lerp(A(0.5 + 0.5 * RockMesh.Hash(id, k, 9411), 0.14f), B(0.5 + 0.5 * RockMesh.Hash(id, k, 9411), 0.14f), 0.2f + 0.3f * k), 0.2f, 8);
                    _fab.Beam(_iron, A(-0.4, 0.3f), A(1.6, 0.3f), 0.26f);
                }
                else if (s < scrap)
                    for (int k = 0; k < 2; k++)
                    {   // cars, crushed
                        var p = Vector3.Lerp(A(0.65, 0.45f), B(0.65, 0.45f), 0.25f + 0.5f * k);
                        Cube(p, 1.9f, 1.3f, id * 2 + k, Along(d));
                        if (RockMesh.Hash(id, k, 9412) < 0.45f)
                            Cube(p + Vector3.up * 1.25f, 1.7f, 1.2f, id * 5 + k, Along(d) * Quaternion.Euler(0, 25, 0));
                    }
                else if (s < test)
                {   // sandbags
                    float len = Vec2.Distance(a, b);
                    int n = Math.Max(1, (int)(len / 1.0f));
                    for (int row = 0; row < 3; row++)
                        for (int k = 0; k < n; k++)
                        {
                            var p = Vector3.Lerp(A(0.22 + 0.4 * row, 0.12f * row), B(0.22 + 0.4 * row, 0.12f * row), (k + (row % 2 == 0 ? 0.25f : 0.75f)) / n);
                            bags.At = Matrix4x4.TRS(p, Along(d) * Quaternion.Euler(0, 8f * (RockMesh.Hash(id * 9 + k, row, 9413) - 0.5f), 0), new Vector3(0.62f, 0.27f, 0.6f));
                            bags.Ball(Vector3.zero, 1f, RockMesh.Hash(id * 9 + k, row, 9414) < 0.4f ? C.Beige : C.Tan);
                        }
                }
                else
                {   // concrete blocks, striped
                    _fab.Beam(_conc, A(0.35), B(0.35), 0.9f, 1.5f, 8f);
                    if (id % 2 == 0)
                        _fab.Beam(_stripe, A(0.75, -0.02f), B(0.75, -0.02f), 0.92f, 0.45f, 1.6f);
                }
            }
            bags.Put(Root, "sandbags");
        }

        /// <summary>A car after the crusher: a lump of colour, chrome and one sad headlamp.</summary>
        void Cube(Vector3 p, float w, float h, int seed, Quaternion q)
        {
            var paint = new[] { _oxide, _blue, _yellow, _green, _cream, _rust }[(int)(RockMesh.Hash(seed, 1, 9420) * 5.99f)];
            _fab.Box(paint, p, new Vector3(w * 0.95f, h, w), q, 2.4f);
            for (int k = 0; k < 5; k++)
            {
                var o = q * new Vector3(w * 0.5f * (k % 2 == 0 ? 1 : -1), h * (RockMesh.Hash(seed, k, 9421) - 0.5f) * 0.7f, w * (RockMesh.Hash(seed, k, 9422) - 0.5f) * 0.6f);
                _fab.Box(k % 3 == 0 ? _black : k % 3 == 1 ? _steel : paint, p + o, new Vector3(0.22f, 0.32f, 0.5f + 0.5f * RockMesh.Hash(seed, k, 9423)), q * Quaternion.Euler(40f * RockMesh.Hash(seed, k, 9424), 0, 0));
            }
        }

        // ------------------------------------------------------------------ out of doors

        void YardThings()
        {
            Later(BarrierLooks);
            Later(Trestles);
            Later(SlagHeap);
            Later(ScrapYard);
            Later(Proving);
            Later(Surroundings);
            Later(() => _fab.Commit(Root, "yard"));
        }

        /// <summary>Under the pipe bridge: legs, cross stays, more pipes, down the bank.</summary>
        void Trestles()
        {
            double s1 = Lap(27, 0.6);
            for (double s = _sTower1 + 4; s < s1; s += 8.0)
            {
                Vec2 p = T.AtLap(s), d = Going(s), r = new Vec2(-d.Y, d.X);
                double y = Ln.ProfAt(s);
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 top = U(p + r * side * 10.6f, y - 0.5), foot = U(p + r * side * 13.2f, -1.0);
                    _fab.Beam(_steel, top, foot, 0.7f, 0.7f);
                    Vec2 p2 = T.AtLap(Math.Min(s1, s + 8)), d2 = Going(Math.Min(s1, s + 8)), r2 = new Vec2(-d2.Y, d2.X);
                    if (s + 8 < s1)
                    {
                        _fab.Beam(_steel, U(p + r * side * 11.0f, y - 2), U(p2 + r2 * side * 12.8f, 1), 0.3f);
                        _fab.Beam(_steel, U(p + r * side * 12.8f, 1), U(p2 + r2 * side * 11.0f, y - 2), 0.3f);
                        _fab.Tube(_oxide, U(p + r * side * 11.8f, y * 0.55), U(p2 + r2 * side * 11.8f, y * 0.55), 0.6f, 10, false);
                        _fab.Tube(_rust, U(p + r * side * 12.6f, y * 0.28), U(p2 + r2 * side * 12.6f, y * 0.28), 0.85f, 10, false);
                    }
                }
            }
            // two gantries over the bridge, with a tank on one
            foreach (double at in new[] { Lap(26, 0.12), Lap(27, 0.15) })
            {
                Vec2 p = T.AtLap(at), d = Going(at), r = new Vec2(-d.Y, d.X);
                double y = Ln.ProfAt(at);
                foreach (float side in new[] { -1f, 1f })
                    _fab.Beam(_yellow, U(p + r * side * 10.7f, y - 1), U(p + r * side * 10.7f, y + 9.5), 0.6f, 0.6f);
                _fab.Truss(_yellow, U(p - r * 10.7f, y + 8.2), U(p + r * 10.7f, y + 8.2), 1.4f, 1.0f, 0.18f, 1.8f);
                _fab.Tube(_rust, U(p - r * 12f, y + 10.4), U(p + r * 12f, y + 10.4), 0.7f, 12);
            }
        }

        // the slag heap: black, with the fire still in its cracks; a row of pots on the rails along its top
        readonly List<Renderer> _veins = new List<Renderer>();

        void SlagHeap()
        {
            for (int k = 0; k < 64; k++)
            {
                var (x, z, h, w) = Heaps[k % Heaps.Length];
                double a = Math.PI * 2 * RockMesh.Hash(k, 1, 9430), r = w * (0.12 + 0.75 * RockMesh.Hash(k, 2, 9430));
                var p = V(x + Math.Cos(a) * r, z + Math.Sin(a) * r);
                var pts = new List<Vec2>();
                double turn = a + 1.2 * (RockMesh.Hash(k, 3, 9430) - 0.5);
                for (int i = 0; i < 16; i++)
                {
                    if (RoadDist(p) < 11.2 || InHall(p, 2.5) || FromTower(p) < 38)
                        break;
                    pts.Add(p);
                    turn += 1.1 * (RockMesh.Hash(k, i + 10, 9431) - 0.5);
                    p += V(Math.Cos(turn), Math.Sin(turn)) * 0.75f;
                }
                if (pts.Count < 5)
                    continue;
                var m = new RockMesh();
                float wide = 0.35f + 0.4f * RockMesh.Hash(k, 5, 9430);
                m.Sheet(5, pts.Count, wide, pts.Count * 0.75f, (u, v) =>
                {
                    int i = Mathf.Min(pts.Count - 1, Mathf.RoundToInt(v * (pts.Count - 1)));
                    var d = Vec2.Normalize(pts[Math.Min(i + 1, pts.Count - 1)] - pts[Math.Max(0, i - 1)]);
                    float taper = 0.25f + Mathf.Sin(v * Mathf.PI);
                    return L(pts[i] + new Vec2(-d.Y, d.X) * ((u - 0.5f) * wide * taper), 0.16);
                }, (u, v) => 1.35f - 1.3f * Mathf.Abs(u - 0.5f) * 2f);
                if (m.Commit(Root, "slag vein", _crust, false)?.GetComponent<Renderer>() is Renderer q)
                    _veins.Add(q);
            }
            // boulders of cold slag
            for (int k = 0; k < 90; k++)
            {
                var (x, z, _, w) = Heaps[k % Heaps.Length];
                double a = Math.PI * 2 * RockMesh.Hash(k, 6, 9432), r = w * (0.3 + 1.1 * RockMesh.Hash(k, 7, 9432));
                var p = V(x + Math.Cos(a) * r, z + Math.Sin(a) * r);
                if (RoadDist(p) < 12 || InHall(p, 3) || FromTower(p) < 38)
                    continue;
                float q = 0.7f + 1.5f * RockMesh.Hash(k, 8, 9432);
                _fab.In(_slagM ??= Slaggy(), L(p)).Butte(L(p, -0.3), q, q * 0.8f, q * 1.1f, k * 50, 9433 + k, 6, 0.45f);
            }
            // the pots
            Vec2 t0 = V(-70, -50), t1 = V(-60, -78);
            var td = Vec2.Normalize(t1 - t0);
            var tr = new Vec2(-td.Y, td.X);
            double top = 21.5;
            foreach (float s in new[] { -0.8f, 0.8f })
                _fab.Beam(_steel, U(t0 + tr * s, top), U(t1 + tr * s, top), 0.2f, 0.3f);
            for (float s = 0; s < Vec2.Distance(t0, t1); s += 2.4f)
            {
                var p = t0 + td * s;
                _fab.Beam(_wood, U(p - tr * 1.6f, top - 0.2), U(p + tr * 1.6f, top - 0.2), 0.4f, 0.25f);
                if ((int)(s / 2.4f) % 3 == 0)
                    foreach (float o in new[] { -1.4f, 1.4f })
                        _fab.Beam(_iron, U(p + tr * o, top - 0.2), U(p + tr * o * 1.7f, 2), 0.36f);
            }
            for (int k = 0; k < 4; k++)
            {
                var p = t0 + td * (4.5f + k * 6.5f);
                _fab.Box(_iron, U(p, top + 0.7), new Vector3(1.9f, 0.5f, 3.6f), Along(td));
                bool tipped = k == 2;
                var q = Along(td) * Quaternion.Euler(0, 0, tipped ? -62f : 0f);
                _fab.Lathe(_iron, U(p, top + 1.2), new[] { (0.7f, 0f), (1.5f, 1.0f), (1.8f, 2.6f), (1.6f, 2.6f) }, 14, q);
                _fab.Lathe(_hot, U(p, top + 1.2), new[] { (1.6f, 2.35f), (0f, 2.4f) }, 14, q);
            }
            Fire(-58, 26, -66, 40, 420);
            Fire(-50, 6, -47, 26, 120);
        }

        Material? _slagM;

        static Material Slaggy()
        {
            var m = Plain("slag", new Color(0.36f, 0.33f, 0.34f), 0.25f);
            m.SetTexture("_BaseMap", RockMesh.Basalt());
            return m;
        }

        Transform? _jaw, _jib;
        readonly List<Transform> _cubes = new List<Transform>();

        void ScrapYard()
        {
            // heaps of wrecks, three and four high, wherever there's room
            var m = new ToyMesh();
            int n = 0;
            double s0 = Lap(FactoryTrack.HeapFoot, 0.0), s1 = Lap(32, 0.4);
            var h = T.Hazards.Find(x => x.Id == "tipper")!;
            var path = new List<Vec2>();
            for (double u = -16; u < 6; u += 2) path.Add(TipperAt(h, u).P);
            for (double s = s0; s < s1; s += 4.4)
                foreach (float side in new[] { -1f, 1f })
                    foreach (float lat in new[] { 13.6f, 19.5f, 25.5f })
                    {
                        n++;
                        Vec2 d = Going(s), p = T.AtLap(s) + new Vec2(-d.Y, d.X) * (side * lat);
                        if (InHall(p, 4) || FactoryTrack.Crusher.Grow(4f).HasPoint(p) || RoadDist(p) < 12.6 || path.Exists(q => Vec2.Distance(q, p) < 5.6f) || Vec2.Distance(p, CraneFoot) < 5 || RockMesh.Hash(n, 1, 9440) < 0.12f)
                            continue;
                        int tall = 1 + (int)(RockMesh.Hash(n, 2, 9440) * (lat > 15 ? 4.4f : 2.6f));
                        for (int k = 0; k < tall; k++)
                        {
                            m.At = Matrix4x4.TRS(L(p, k * 1.02 - 0.1), Quaternion.Euler(5f * (RockMesh.Hash(n, k, 9441) - 0.5f), 360f * RockMesh.Hash(n, k / 2, 9442), 7f * (RockMesh.Hash(n, k, 9443) - 0.5f) + (k == tall - 1 && n % 5 == 0 ? 180f : 0f)), Vector3.one);
                            if (k == tall - 1 && n % 5 == 0)
                                m.At *= Matrix4x4.Translate(Vector3.down * 1.3f);
                            Wreck(m, n * 7 + k);
                        }
                    }
            m.Put(Root, "wrecks");
            // the crusher: a steel box with one wall that comes and goes, a belt out of it, cubes
            var c = FactoryTrack.Crusher.GetCenter();
            _fab.Box(_iron, Q(c.X, 0.5, c.Y), new Vector3(13f, 1f, 17f));
            foreach (double z in new[] { -7.4, 7.4 })
                _fab.Box(_yellow, Q(c.X, 4.2, c.Y + z), new Vector3(11f, 7.4f, 1.6f));
            _fab.Box(_yellow, Q(c.X - 5.2, 4.2, c.Y), new Vector3(1.6f, 7.4f, 14f));
            foreach (double z in new[] { -7.4, 7.4 })
                _fab.Box(_stripe, Q(c.X, 7.7, c.Y + z), new Vector3(11.2f, 0.7f, 1.8f), null, 1.6f);
            foreach (double z in new[] { -3.5, 0, 3.5 })
                _fab.Tube(_steel, Q(c.X - 9.5, 4, c.Y + z), Q(c.X - 4, 4, c.Y + z), 0.75f, 12);
            _jaw = Node("jaw");
            var f = new Fab();
            f.Box(_oxide, new Vector3(0, 3.1f, 0), new Vector3(1.2f, 5.8f, 12.6f));
            for (int k = 0; k < 6; k++)
                f.Box(_iron, new Vector3(0.8f, 3.1f, -5f + 2f * k), new Vector3(0.6f, 5.6f, 0.7f));
            f.Commit(_jaw, "jaw");
            var y = new ToyMesh();
            Wreck(y, 3);
            _squash = Node("in the crusher");
            y.Put(_squash, "a car");
            // the crane that holds the magnet
            Vec2 foot = CraneFoot;
            _fab.Box(_conc, U(foot, 0.5), new Vector3(5f, 1.6f, 5f), null, 8f);
            _fab.Truss(_oxide, U(foot + V(-0.8, 0), 1), U(foot + V(-0.8, 0), 17.4), 1.6f, 1.6f, 0.24f, 1.9f);
            _jib = Node("jib");
            _jib.localPosition = U(foot, 17.6);
            var j = new Fab();
            float reach = Vec2.Distance(foot, Magnet.A);
            j.Truss(_oxide, new Vector3(0, 0, -7), new Vector3(0, 0, reach + 2.5f), 1.7f, 1.3f, 0.2f, 1.8f);
            j.Box(_conc, new Vector3(0, -0.2f, -6.4f), new Vector3(2.4f, 2.6f, 2.2f), null, 8f);
            j.Box(_yellow, new Vector3(1.6f, -0.9f, 1.2f), new Vector3(1.8f, 2.3f, 2.4f));
            j.Box(_glass, new Vector3(1.6f, -0.6f, 2.45f), new Vector3(1.5f, 1.4f, 0.08f));
            j.Commit(_jib, "jib");
            _jib.localRotation = Along(Magnet.A - foot);
        }

        Transform? _squash;
        static readonly Vec2 CraneFoot = V(-56.5, 13.5);
        KartHazard Magnet => T.Hazards.Find(x => x.Id == "magnet")!;

        /// <summary>A dead car, 4 m long: no wheels on some, no glass, the bonnet up.</summary>
        static void Wreck(ToyMesh m, int seed)
        {
            float H(int k) => RockMesh.Hash(seed, k, 9450);
            var paint = new[] { C.Red, C.Blue, C.Rust, C.Teal, C.Cream, C.Yellow, C.Grey, C.Wine, C.Rust }[(int)(H(1) * 8.99f)];
            float squash = 0.75f + 0.25f * H(2);
            m.Box(new Vector3(0, 0.42f, 0), new Vector3(1.75f, 0.5f, 4.0f), paint);
            m.Box(new Vector3(0, 0.66f + 0.22f * squash, -0.25f), new Vector3(1.45f, 0.5f * squash, 1.8f), C.Black).Box(new Vector3(0, 0.68f + 0.5f * squash, -0.25f), new Vector3(1.5f, 0.08f, 1.7f), paint);
            m.Box(new Vector3(0, H(3) < 0.4f ? 1.0f : 0.7f, 1.35f), new Vector3(1.6f, 0.07f, 1.2f), H(4) < 0.4f ? C.Rust : paint, Quaternion.Euler(H(3) < 0.4f ? -32f : 2f, 0, 0));
            m.Box(new Vector3(0, 0.34f, 2.02f), new Vector3(1.7f, 0.14f, 0.12f), C.Silver).Box(new Vector3(0, 0.34f, -2.02f), new Vector3(1.7f, 0.14f, 0.12f), C.Silver);
            for (int k = 0; k < 4; k++)
                if (H(5 + k) < 0.45f)
                    m.Rod(new Vector3(k % 2 == 0 ? -0.95f : 0.95f, 0.26f, k < 2 ? -1.3f : 1.3f), new Vector3(k % 2 == 0 ? -0.7f : 0.7f, 0.26f, k < 2 ? -1.3f : 1.3f), 0.32f, C.Black, 9);
                else
                    m.Rod(new Vector3(k % 2 == 0 ? -0.92f : 0.92f, 0.28f, k < 2 ? -1.3f : 1.3f), new Vector3(k % 2 == 0 ? -0.7f : 0.7f, 0.28f, k < 2 ? -1.3f : 1.3f), 0.15f, C.Rust, 7);
            m.Ball(new Vector3(H(9) < 0.5f ? 0.6f : -0.6f, 0.52f, 2.0f), 0.13f, C.White);
        }

        // ------------------------------------------------------------------ the proving ground

        /// <summary>Where the gun stands that fires the test shells, and how high its muzzle is.</summary>
        static readonly Vec2 Gun = V(-66, 86);
        const double GunY = 5.5;
        Transform? _gun, _barrel;

        void Proving()
        {
            // the gun, on a concrete ring
            _fab.Lathe(_conc, L(Gun, -0.5), new[] { (7f, 0f), (7f, 1.1f), (5.8f, 1.1f), (5.8f, 0.8f), (0f, 0.8f) }, 22, null, 8f);
            _gun = Node("gun");
            _gun.localPosition = L(Gun, 0.3);
            var f = new Fab();
            f.Lathe(_iron, Vector3.zero, new[] { (3.4f, 0f), (3.4f, 0.8f), (2.4f, 1.3f), (0f, 1.3f) }, 18);
            foreach (float s in new[] { -1.5f, 1.5f })
                f.Box(_green, new Vector3(s, 2.7f, 0), new Vector3(0.5f, 3.6f, 3f));
            f.Box(_green, new Vector3(0, 3.6f, 1.9f), new Vector3(5.4f, 4.6f, 0.25f), Quaternion.Euler(-14, 0, 0));
            f.Commit(_gun, "gun");
            _barrel = Node("barrel", _gun);
            _barrel.localPosition = new Vector3(0, 4.0f, 0.4f);
            f.Tube(_green, new Vector3(0, 0, -2.6f), new Vector3(0, 0, 1.8f), 0.95f, 14);
            f.Tube(_iron, new Vector3(0, 0, 1.8f), new Vector3(0, 0, 9.6f), 0.55f, 14);
            f.Tube(_iron, new Vector3(0, 0, 9.0f), new Vector3(0, 0, 10.4f), 0.8f, 14);
            f.Commit(_barrel, "barrel");
            // targets: a village of things to shoot at (most of them hit)
            var r = FactoryTrack.Targets;
            var m = new ToyMesh();
            for (int k = 0; k < 9; k++)
            {
                var p = r.Position + V(2 + (r.Size.X - 4) * RockMesh.Hash(k, 1, 9460), 2 + (r.Size.Y - 4) * RockMesh.Hash(k, 2, 9460));
                var q = Along(V(-34, 50) - p);
                foreach (float s in new[] { -1f, 1f })
                    _fab.Beam(_wood, L(p, -0.3) + q * new Vector3(s, 0, -0.1f), L(p, 4.3) + q * new Vector3(s, 0, -0.1f), 0.16f);
                for (int i = 0; i < 5; i++)
                {
                    float rad = 1.7f - 0.33f * i;
                    _fab.Lathe(i % 2 == 0 ? _white : _oxide, L(p, 3) + q * new Vector3(0, 0, 0.05f + 0.03f * i), new[] { (rad, 0f), (0f, 0.001f) }, 22, q * Quaternion.Euler(90, 0, 0));
                }
                for (int i = 0; i < 4; i++)
                    _fab.Lathe(_black, L(p, 3) + q * new Vector3(2.4f * (RockMesh.Hash(k, i, 9461) - 0.5f), 2.4f * (RockMesh.Hash(k, i, 9462) - 0.5f), 0.22f), new[] { (0.17f + 0.13f * RockMesh.Hash(k, i, 9463), 0f), (0f, 0.001f) }, 9, q * Quaternion.Euler(90, 0, 0));
            }
            foreach (var (x, z, yaw, k) in new[] { (-54.0, 44.0, 40f, 1), (-64.0, 60.0, 200f, 2), (-31.0, 82.0, 110f, 3), (-7.0, 78.0, 300f, 4) })
            {
                m.At = Matrix4x4.TRS(L(V(x, z), -0.25), Quaternion.Euler(4, yaw, k * 5 - 11), Vector3.one * 1.25f);
                TankHulk(m, k);
            }
            m.Put(Root, "hulks");
            // the testers' dugout: bags, a table, a tea urn; the pack's tent, tower and hedgehogs where there are any
            foreach (var (name, x, z, h, yaw) in new[] { ("kit/tent", -54.0, 66.0, 3.4, 60.0), ("kit/watchtower", -46.0, 78.0, 9.0, 30.0), ("kit/hummer", -44.5, 69.0, 2.0, 120.0), ("kit/hedgehog", -58.0, 50.0, 1.5, 20.0), ("kit/hedgehog", -50.0, 56.5, 1.5, 70.0),
                ("kit/hedgehog", -30.0, 74.0, 1.5, 10.0), ("kit/hedgehog", 4.0, 70.0, 1.5, 10.0), ("kit/container", 19.0, 52.0, 2.7, 15.0), ("kit/container_open", 25.0, 60.0, 2.7, 80.0), ("kit/generator", -48.5, 63.5, 1.7, 150.0),
                ("kit/drums", 15.5, 44.0, 1.1, 0.0), ("kit/bags_pallet", 14.5, 48.0, 1.3, 40.0) })
                Model(name, W3(V(x, z), Lie(V(x, z)) - 0.05), V3(0, h, 0), yaw);
        }

        /// <summary>A tank that has been a target for years.</summary>
        static void TankHulk(ToyMesh m, int seed)
        {
            var c = seed % 2 == 0 ? C.Rust : C.Green;
            m.Box(new Vector3(0, 0.95f, 0), new Vector3(2.4f, 0.8f, 5.2f), c).Box(new Vector3(0, 1.3f, 0.4f), new Vector3(2.9f, 0.3f, 4.6f), c);
            foreach (float x in new[] { -1.35f, 1.35f })
            {
                m.Box(new Vector3(x, 0.55f, 0), new Vector3(0.6f, 0.9f, 5.4f), C.Dark);
                for (int k = 0; k < 5; k++)
                    m.Rod(new Vector3(x - 0.34f, 0.5f, -2f + k), new Vector3(x + 0.34f, 0.5f, -2f + k), 0.42f, C.Rust, 10);
            }
            m.Lathe(new Vector3(0.1f, 1.45f, 0.2f), c, new[] { (1.15f, 0f), (1.05f, 0.55f), (0.6f, 0.85f), (0f, 0.9f) }, 12);
            m.Rod(new Vector3(0.1f, 1.8f, 1.1f), new Vector3(0.35f, 1.5f + 0.2f * (seed % 3), 4.0f), 0.14f, C.Dark);
            for (int k = 0; k < 5; k++)
                m.Ball(new Vector3(1.48f * (k % 2 == 0 ? 1 : -1), 1.1f + 0.2f * (k % 3), -1.6f + 0.8f * k), 0.2f, C.Black);
        }

        // ------------------------------------------------------------------ the rest of the works

        void Surroundings()
        {
            // sheds and chimneys in the haze all round: this place goes on for miles
            var far = Plain("far", new Color(0.5f, 0.51f, 0.5f), 0f);
            var dark = Plain("far_dark", new Color(0.42f, 0.42f, 0.41f), 0f);
            for (int k = 0; k < 74; k++)
            {
                double a = k * Math.PI * 2 / 74 + 0.05 * RockMesh.Hash(k, 1, 9470), r = 178 + 95 * RockMesh.Hash(k, 2, 9470);
                var p = V(8 + Math.Cos(a) * r, -42 + Math.Sin(a) * r);
                float w = 18 + 24 * RockMesh.Hash(k, 3, 9470), h = 8 + 16 * RockMesh.Hash(k, 4, 9470), dp = 14 + 12 * RockMesh.Hash(k, 5, 9470);
                var q = Along(V(8, -42) - p);
                var m = k % 3 == 0 ? dark : far;
                _fab.Box(m, U(p, h * 0.5 - 1), new Vector3(w, h, dp), q, 8f);
                if (k % 2 == 0)
                    for (int i = 0; i < 4; i++)
                        _fab.Box(m, U(p, h) + q * new Vector3((i - 1.5f) * w * 0.25f, 0, 0), new Vector3(w * 0.17f, w * 0.17f, dp), q * Quaternion.Euler(0, 0, 45), 8f);
                if (k % 5 == 1)
                    _fab.Lathe(dark, U(p, 0), new[] { (3f, 0f), (2f, 40f + 26f * RockMesh.Hash(k, 6, 9470)), (0f, 66f) }, 10);
                if (k % 11 == 3)
                    _fab.Lathe(far, U(p, 0), new[] { (22f, 0f), (17f, 22f), (14.5f, 40f), (16f, 52f) }, 20);
            }
            // the yard by the dispatch door: a lorry nobody has unloaded, a water tower on thin legs
            var t = new ToyMesh { At = Matrix4x4.TRS(L(V(20.5, 41), 0), Along(V(-1, 0.25f)), Vector3.one * 1.5f) };
            t.Box(new Vector3(0, 1.7f, -1.2f), new Vector3(2.3f, 2.2f, 6.2f), C.Green).Box(new Vector3(0, 1.3f, 2.9f), new Vector3(2.2f, 1.9f, 1.5f), C.Wine).Box(new Vector3(0, 1.7f, 3.2f), new Vector3(2.0f, 0.7f, 1.0f), C.Glass);
            foreach (float z in new[] { -3.4f, -2.2f, 2.8f })
                foreach (float x in new[] { -1f, 1f })
                    t.Rod(new Vector3(x - 0.18f, 0.48f, z), new Vector3(x + 0.18f, 0.48f, z), 0.48f, C.Black, 12);
            t.Put(Root, "lorry");
            var wt = V(36, 62);
            for (int k = 0; k < 4; k++)
            {
                var o = V(k % 2 == 0 ? -3 : 3, k < 2 ? -3 : 3);
                _fab.Beam(_steel, L(wt + o * 1.25f, -0.5), U(wt + o, 17), 0.35f);
            }
            _fab.Lathe(_rust, U(wt, 17), new[] { (1f, -1.6f), (5f, 0f), (5f, 6f), (0f, 8.4f) }, 20);
            // the fence round it all: posts, sagging wire
            for (int k = 0; k < 110; k++)
            {
                double a = k * Math.PI * 2 / 110;
                Vec2 At(double b) => V(8 + Math.Cos(b) * 138, -42 + Math.Sin(b) * 142);
                Vector3 p = L(At(a), 0), q = L(At(a + Math.PI * 2 / 110), 0);
                _fab.Beam(_conc, p, p + Vector3.up * 3.4f, 0.24f, 0.24f, 8f);
                foreach (float y in new[] { 1f, 2f, 3f })
                    _fab.Beam(_iron, p + Vector3.up * y, q + Vector3.up * (y - 0.12f), 0.05f);
            }
        }
    }
}
