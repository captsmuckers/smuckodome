using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>
    /// Card P4-PB-02 (map data half): scripts/modes/paintball/maps.gd make(id), pb_map.gd spawn_point / deck_point /
    /// supports / add_cover, and the data each maps/&lt;id&gt;.gd _init fills (geometry and build() stay in Unity: PC PB-10/11).
    /// Golden: port/golden/paintball_rules/maps.json.
    /// </summary>
    public static partial class PaintballRules
    {
        static Vector3 V3(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        /// <summary>pb_map.gd add_cover: cover spots on the two long sides of a box obstacle.</summary>
        static void AddCover(PbMapData m, Vector3 c, Vector3 sz, double gap = 0.7)
        {
            if (sz.X > sz.Z)
            {
                foreach (double s in new[] { -1.0, 1.0 })
                    m.Cover.Add((c + V3(0, 0, s * (sz.Z * 0.5 + gap)), c));
            }
            else
            {
                foreach (double s in new[] { -1.0, 1.0 })
                    m.Cover.Add((c + V3(s * (sz.X * 0.5 + gap), 0, 0), c));
            }
        }

        /// <summary>maps.gd make(id) + maps/&lt;id&gt;.gd _init: the map's data (an unknown id makes the backyard).</summary>
        public static PbMapData MakeMap(string id)
        {
            switch (id)
            {
                case "culdesac": return Culdesac();
                case "park": return Park();
                case "site": return Site();
                case "mall": return Mall();
                default: return Backyard();
            }
        }

        /// <summary>pb_map.gd spawn_point(t, k) (culdesac / park / site / mall override it): global randf_range for the jitter.</summary>
        public static Vector3 MapSpawnPoint(PbMapData m, int t, int k, GodotGlobalRandom g)
        {
            double s = t == 0 ? -1.0 : 1.0;
            switch (m.Id)
            {
                case "culdesac":
                case "site":
                    k = k % 9;
                    return V3(s * (19.0 + (k / 3) * 1.1), 1.3, (k % 3 - 1) * 2.0 + g.RandfRange(-0.2, 0.2));
                case "park":
                    k = k % 9;
                    return V3(s * (28.4 + (k / 3) * 1.2), 1.3, (k % 3 - 1) * 2.0 + g.RandfRange(-0.2, 0.2));
                case "mall":
                    k = k % 9;
                    return V3(s * (30.4 + (k / 3) * 1.2), 1.3, (k % 3 - 1) * 2.0 + g.RandfRange(-0.2, 0.2));
            }
            Vector3 b = m.Bases[t];
            k = k % Math.Max(6, m.MaxTeam);
            return b + V3((t == 0 ? -1.0 : 1.0) * (k / 3) * 1.2, 1.3, (k % 3 - 1) * 1.8 + g.RandfRange(-0.2, 0.2));
        }

        /// <summary>pb_map.gd deck_point(side): global randf_range.</summary>
        public static Vector3 MapDeckPoint(PbMapData m, double side, GodotGlobalRandom g)
            => V3(g.RandfRange(-m.DeckX, m.DeckX), m.DeckY, side * (m.DeckZ + 0.3));

        /// <summary>pb_map.gd supports(problem).</summary>
        public static bool MapSupports(PbMapData m, string problem)
        {
            switch (problem)
            {
                case "sprinklers": return m.Sprinklers.Count > 0;
                case "mower": return m.MowerLanes.Count > 0;
            }
            return true;
        }

        /// <summary>maps/backyard.gd _init (SHED 14, TABLE 15).</summary>
        static PbMapData Backyard()
        {
            var m = new PbMapData { Id = "backyard", Name = "THE BACKYARD", Half = new Vector2(17f, 13f) };
            m.Bases = new List<Vector3> { V3(-15, 0, 0), V3(15, 0, 0) };
            for (int t = 0; t < 2; t++)
                m.Buckets.Add(m.Bases[t] + V3((t == 0 ? 1.0 : -1.0) * -1.3, 0, -3.0));
            m.DeckZ = 16.0;
            m.Pool = Vector3.Zero;
            m.PoolR = 2.1;
            m.Tramps = new List<Vector3> { V3(-5, 0, 8.5), V3(5, 0, 8.5) };
            m.Sprinklers = new List<Vector3> { V3(-6.5, 0, -4.5), V3(6.5, 0, -4.5), V3(-6.5, 0, 4.0), V3(6.5, 0, 4.0) };
            m.MowerLanes = new List<double> { -1.5, 4.5, -6.0, 0.5, 6.5, -3.5 };
            m.Hedges = new List<(Vector3, Vector3)>
            {
                (V3(-3.2, 0, -3.5), V3(3.2, 1.3, 0.8)), (V3(3.2, 0, -3.5), V3(3.2, 1.3, 0.8)),
                (V3(-8.5, 0, 0.5), V3(0.8, 1.3, 3.6)), (V3(8.5, 0, 0.5), V3(0.8, 1.3, 3.6)),
                (V3(-11.5, 0, -6.5), V3(2.6, 1.2, 0.8)), (V3(11.5, 0, -6.5), V3(2.6, 1.2, 0.8)),
                (V3(-11.5, 0, 6.5), V3(2.6, 1.2, 0.8)), (V3(11.5, 0, 6.5), V3(2.6, 1.2, 0.8)),
                (V3(-2.5, 0, 4.5), V3(2.0, 1.2, 0.8)), (V3(2.5, 0, 4.5), V3(2.0, 1.2, 0.8)),
            };
            m.Jugs = new List<Vector3> { V3(0, 0, 6.6), V3(0, 0, -6.3) };
            m.Weapons = new List<(Vector3, string)> { (V3(0, 0, -11.4), "slugger"), (V3(0, 0, 11.6), "splatter") };
            var all = new List<(Vector3, Vector3)>(m.Hedges)
            {
                (V3(0, 0, -8.8), V3(4.0, 2.4, 2.6)),   // SHED
                (V3(0, 0, 9.0), V3(2.4, 0.8, 1.0)),    // TABLE
            };
            foreach (var (c, sz) in all)
                AddCover(m, c, sz, 0.7);
            m.CrateBox = new Rect2(-6f, -7f, 12f, 14f);
            m.DogStart = V3(0, 0.6, -6.5);
            return m;
        }

        /// <summary>maps/culdesac.gd _init (consts 23-32).</summary>
        static PbMapData Culdesac()
        {
            const double HX0 = 8.0, HX1 = 16.0, UP = 3.0, ST_Z = -5.25, ST_X1 = 15.6;
            Vector3 TH = V3(8.0, 2.6, 10.5);
            Vector3 vanC = V3(0, 0, -2.5), vanS = V3(2.6, 3.0, 7.2);
            var m = new PbMapData { Id = "culdesac", Name = "CUL-DE-SAC SHOWDOWN", Size = "small", RoundTime = 80.0, MaxTeam = 6 };
            m.Half = new Vector2(22f, 13f);
            m.Bases = new List<Vector3> { V3(-19.6, 0, 0), V3(19.6, 0, 0) };
            m.BaseR = 3.2;
            for (int t = 0; t < 2; t++)
            {
                double s = t == 0 ? -1.0 : 1.0;
                m.Buckets.Add(V3(s * 20.8, 0, -3.2));
            }
            m.DeckZ = 15.5;
            m.DeckX = 11.0;
            m.DeckY = 3.2;
            m.Tramps = new List<Vector3> { V3(-19.5, 0, -9.6), V3(19.5, 0, -9.6) };
            m.Sprinklers = new List<Vector3> { V3(-19.0, 0, 6.0), V3(19.0, 0, 6.0), V3(-6.6, 0, -9.0), V3(6.6, 0, -9.0) };
            m.JetLen = 6.0;
            m.Hedges = new List<(Vector3, Vector3)>();
            foreach (var h in new[] { (V3(6.4, 0, 4.2), V3(0.8, 1.2, 2.6)), (V3(6.4, 0, -4.2), V3(0.8, 1.2, 2.6)) })
            {
                m.Hedges.Add(h);
                m.Hedges.Add((V3(-h.Item1.X, 0, h.Item1.Z), h.Item2));
            }
            m.Jugs = new List<Vector3> { V3(0, 0, 9.5), V3(0, 0, -11.0) };
            m.Weapons = new List<(Vector3, string)>
            {
                (V3(0, 0, 4.0), "splatter"), (V3(-TH.X, TH.Y, TH.Z + 0.6), "slugger"), (V3(TH.X, TH.Y, TH.Z + 0.6), "slugger"),
            };
            m.CrateBox = new Rect2(-4f, -11f, 8f, 22f);
            m.DogStart = V3(0, 0.6, 8.0);
            foreach (var h in m.Hedges)
                AddCover(m, h.Centre, h.Size);
            AddCover(m, vanC, vanS, 0.8);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                AddCover(m, V3(s * 3.3, 0, 8.0), V3(1.9, 1.4, 4.2));
                AddCover(m, V3(s * 11.5, 0, -10.0), V3(4.2, 1.4, 1.9));
                AddCover(m, V3(s * 11.5, 0, 2.6), V3(0.9, 1.0, 2.4));
                AddCover(m, V3(s * 5.2, 0, -7.6), V3(0.8, 1.0, 1.8));
                foreach (double z in new[] { -3.5, 3.5 })
                {
                    m.Cover.Add((V3(s * (HX0 + 0.8), 0, z), V3(s * HX0, 0, z)));
                    m.Cover.Add((V3(s * (HX0 + 0.8), UP, z), V3(s * HX0, UP, z)));
                }
                m.Cover.Add((V3(s * (HX1 + 0.8), 0, -1.0), V3(s * HX1, 0, -1.0)));
                m.Cover.Add((V3(s * (TH.X + 0.4), TH.Y, TH.Z), V3(s * (TH.X - 1.4), TH.Y, TH.Z)));
                m.Cover.Add((V3(s * 14.6, 0, -9.0), V3(s * 16.0, 0, -9.0)));
                m.Cover.Add((V3(s * 14.6, 0, 7.9), V3(s * 16.0, 0, 9.5)));
            }
            var pts = new[]
            {
                V3(7.0, 0, 0), V3(9.0, 0, 0),
                V3(15.0, 0, 2.25), V3(17.0, 0, 2.25),
                V3(13.5, 0, 5.0), V3(13.5, 0, 7.2),
                V3(12.0, 0, -1.0), V3(12.5, 0, -3.6),
                V3(8.75, 0, ST_Z), V3(ST_X1 - 0.4, UP, ST_Z), V3(15.0, UP, -3.3),
                V3(12.0, UP, 0.5), V3(9.2, UP, 0), V3(7.3, UP, 0),
                V3(15.0, 0, 7.9), V3(17.2, 0, 7.9), V3(15.0, 0, -7.9), V3(17.2, 0, -7.9),
                V3(19.5, 0, 0), V3(19.0, 0, 9.5), V3(19.0, 0, -6.5),
                V3(11.5, 0, 7.6), V3(11.5, 0, -7.4), V3(13.0, 0, -12.2), V3(7.0, 0, -12.0),
                V3(15.4, 0, 10.4), V3(15.6, 0, 11.6), V3(TH.X + 2.0, TH.Y, 11.6), V3(TH.X, TH.Y, TH.Z),
                V3(6.5, 0, 7.0), V3(6.5, 0, -7.2), V3(3.6, 0, -9.5), V3(3.6, 0, 3.5),
                V3(3.8, 0, 11.5),
            };
            foreach (var p in pts)
            {
                m.Nav.Add(p);
                m.Nav.Add(new Vector3(-p.X, p.Y, p.Z));
            }
            m.Nav.Add(V3(0, 0, -10.0));
            m.Nav.Add(V3(0, 0, 4.0));
            m.Nav.Add(V3(0, 0, 11.0));
            return m;
        }

        /// <summary>maps/park.gd _init (consts 17-25).</summary>
        static PbMapData Park()
        {
            Vector3 POND = V3(0, 0, 13.5);
            const double POND_R = 5.2, GZ_R = 3.4, TOWER_Y = 2.4;
            Vector3 TOWER = V3(15.5, 0, 10.0), SHELTER = V3(14.0, 0, -12.0);
            var TREES = new[]
            {
                V3(8, 0, -14), V3(9.5, 0, 19.5), V3(21, 0, -15.5), V3(25.5, 0, 15), V3(26, 0, -11),
                V3(19, 0, 2.8), V3(10.5, 0, -2.6), V3(30, 0, 18.5), V3(30, 0, -20.5), V3(4.5, 0, -21),
                V3(13.5, 0, 20.5), V3(28.5, 0, 9.0), V3(6.5, 0, 7.6),
            };
            var m = new PbMapData { Id = "park", Name = "PINECONE PARK", Size = "large", RoundTime = 120.0, MaxTeam = 8 };
            m.Half = new Vector2(32f, 22f);
            m.Bases = new List<Vector3> { V3(-29, 0, 0), V3(29, 0, 0) };
            m.BaseR = 3.8;
            for (int t = 0; t < 2; t++)
            {
                double s = t == 0 ? -1.0 : 1.0;
                m.Buckets.Add(V3(s * 30.5, 0, -3.6));
            }
            m.DeckZ = 24.5;
            m.DeckX = 16.0;
            m.DeckY = 3.2;
            m.Pool = POND;
            m.PoolR = POND_R;
            m.Tramps = new List<Vector3>();
            m.Sprinklers = new List<Vector3> { V3(-10, 0, 5.5), V3(10, 0, 5.5), V3(-23, 0, -5.5), V3(23, 0, -5.5) };
            m.JetLen = 7.5;
            m.MowerLanes = new List<double> { -5.5, 5.5, -18.5, 1.0, -5.5, 5.5 };
            foreach (var h in new[]
            {
                (V3(7.5, 0, 4.0), V3(3.0, 1.3, 0.8)), (V3(7.5, 0, -4.0), V3(3.0, 1.3, 0.8)),
                (V3(21.5, 0, 0.0), V3(0.8, 1.3, 4.0)), (V3(24.0, 0, 8.5), V3(3.2, 1.3, 0.8)),
                (V3(24.0, 0, -8.5), V3(3.2, 1.3, 0.8)), (V3(13.0, 0, -19.0), V3(4.0, 1.3, 0.8)),
                (V3(4.0, 0, -12.5), V3(0.8, 1.3, 3.0)), (V3(17.0, 0, -4.5), V3(2.6, 1.3, 0.8)),
            })
            {
                m.Hedges.Add(h);
                m.Hedges.Add((V3(-h.Item1.X, 0, h.Item1.Z), h.Item2));
            }
            m.Jugs = new List<Vector3> { V3(0, 0, -9.0), V3(-19.0, 0, -9.5), V3(19.0, 0, -9.5) };
            m.Weapons = new List<(Vector3, string)>
            {
                (V3(0, 0.2, 0), "splatter"), (V3(0, 0, -18.5), "splatter"),
                (V3(-TOWER.X, TOWER_Y, TOWER.Z), "slugger"), (V3(TOWER.X, TOWER_Y, TOWER.Z), "slugger"),
            };
            m.CrateBox = new Rect2(-20f, -16f, 40f, 26f);
            m.DogStart = V3(0, 0.6, -6.0);
            foreach (var h in m.Hedges)
                AddCover(m, h.Centre, h.Size);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                foreach (var tr in TREES)
                {
                    var p = V3(s * tr.X, 0, tr.Z);
                    m.Cover.Add((p + V3(s * 0.9, 0, 0), p));
                    m.Cover.Add((p - V3(s * 0.9, 0, 0), p));
                }
                foreach (double z in new[] { -0.6, 0.6 })
                    AddCover(m, V3(s * SHELTER.X + (z < 0 ? -1.6 : 1.6), 0, SHELTER.Z), V3(0.9, 0.8, 2.2));
                m.Cover.Add((V3(s * (GZ_R + 0.9), 0, 2.2), V3(s * GZ_R, 0, 2.2)));
                m.Cover.Add((V3(s * (GZ_R + 0.9), 0, -2.2), V3(s * GZ_R, 0, -2.2)));
                m.Cover.Add((V3(s * 1.6, 0.2, 1.6), V3(s * 2.4, 0, 2.4)));
                m.Cover.Add((V3(s * 1.6, 0.2, -1.6), V3(s * 2.4, 0, -2.4)));
                m.Cover.Add((V3(s * (TOWER.X + 0.6), TOWER_Y, TOWER.Z), V3(s * (TOWER.X - 1.5), TOWER_Y, TOWER.Z)));
                m.Cover.Add((V3(s * 27.0, 0, 4.0), V3(s * 28.5, 0, 4.0)));
                m.Cover.Add((V3(s * 27.0, 0, -4.0), V3(s * 28.5, 0, -4.0)));
            }
            var pts = new[]
            {
                V3(GZ_R + 1.0, 0, 0), V3(0.0, 0.2, 0.0),
                V3(TOWER.X, 0, TOWER.Z - 7.4), V3(TOWER.X, TOWER_Y, TOWER.Z - 1.0), V3(TOWER.X, TOWER_Y, TOWER.Z),
                V3(6.5, 0, 12.0), V3(6.5, 0, 17.5), V3(11.0, 0, -12.0), V3(17.0, 0, -12.0),
                V3(6.0, 0, -7.0), V3(14.0, 0, -7.0), V3(22.0, 0, -7.0), V3(28.0, 0, -7.0),
                V3(6.0, 0, 7.0), V3(22.0, 0, 4.5), V3(28.0, 0, 7.0), V3(12.0, 0, 0.0), V3(26.0, 0, 0.0),
                V3(7.0, 0, -17.0), V3(19.0, 0, -18.0), V3(28.0, 0, -16.0), V3(20.0, 0, 15.0), V3(28.0, 0, 18.0),
                V3(12.0, 0, 15.5),
            };
            foreach (var p in pts)
            {
                m.Nav.Add(p);
                if (Math.Abs(p.X) > 0.01)
                    m.Nav.Add(new Vector3(-p.X, p.Y, p.Z));
            }
            foreach (double z in new[] { -GZ_R - 1.0, GZ_R + 1.0, -17.0, 20.0 })
                m.Nav.Add(V3(0, 0, z));
            return m;
        }

        /// <summary>maps/site.gd _init (consts 19-27).</summary>
        static PbMapData Site()
        {
            const double HX = 7.0, UP = 3.0, DECK_Z = -0.5;
            Vector3 PILE = V3(0, 0, -12.6), MIXER = V3(0, 0, 12.5);
            var LUMBER = new[]
            {
                (V3(13.0, 0, -8.0), V3(4.2, 1.1, 1.3)), (V3(4.6, 0, 10.0), V3(1.3, 1.1, 3.6)), (V3(14.5, 0, 4.5), V3(1.3, 1.5, 3.4)),
            };
            var PIPES = new[] { V3(11.5, 0, -12.5), V3(15.0, 0, -1.5) };
            var m = new PbMapData { Id = "site", Name = "HALF-BUILT HOUSE", Size = "medium", RoundTime = 95.0, MaxTeam = 6 };
            m.Half = new Vector2(22f, 18f);
            m.Bases = new List<Vector3> { V3(-19.5, 0, 0), V3(19.5, 0, 0) };
            m.BaseR = 3.4;
            for (int t = 0; t < 2; t++)
            {
                double s = t == 0 ? -1.0 : 1.0;
                m.Buckets.Add(V3(s * 20.8, 0, -3.4));
            }
            m.DeckZ = 20.5;
            m.DeckX = 12.0;
            m.DeckY = 3.2;
            m.Jugs = new List<Vector3> { V3(0, 0, 4.0), V3(-11.5, 0, 9.0), V3(11.5, 0, 9.0) };
            m.Weapons = new List<(Vector3, string)>
            {
                (V3(0, UP, -4.0), "slugger"), (V3(0, 0, 14.0), "splatter"), (V3(0, 1.95, PILE.Z), "splatter"),
            };
            m.CrateBox = new Rect2(-12f, -8f, 24f, 16f);
            m.DogStart = V3(0, 0.6, 8.0);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                foreach (var l in LUMBER)
                    AddCover(m, V3(s * l.Item1.X, 0, l.Item1.Z), l.Item2);
                foreach (var pp in PIPES)
                    AddCover(m, V3(s * pp.X, 0, pp.Z), V3(3.0, 2.0, 2.4));
                AddCover(m, V3(s * 12.5, 0, 12.8), V3(2.6, 2.3, 1.3));
                AddCover(m, V3(s * 3.5, 0, -6.0 - 2.2), V3(1.2, 1.0, 1.2));
                foreach (double z in new[] { -3.5, 3.0 })
                {
                    m.Cover.Add((V3(s * (HX - 0.8), 0, z), V3(s * HX, 0, z)));
                    m.Cover.Add((V3(s * (HX + 0.8), 0, z), V3(s * HX, 0, z)));
                }
                m.Cover.Add((V3(s * 3.0, UP, -1.4), V3(s * 3.0, UP, DECK_Z + 0.2)));
                m.Cover.Add((V3(s * 8.4, UP, -1.0), V3(s * 9.4, UP, -1.0)));
                m.Cover.Add((V3(s * 2.0, 0, 9.4), V3(0, 0, MIXER.Z)));
                m.Cover.Add((V3(s * 2.2, 0, -7.6), V3(s * 2.2, 0, PILE.Z)));
            }
            AddCover(m, MIXER, V3(2.2, 1.8, 1.6));
            var pts = new[]
            {
                V3(5.0, 0, 7.2), V3(5.0, 0, 5.0), V3(1.8, 0, 7.2), V3(1.8, 0, 5.0),
                V3(2.0, 0, -7.2), V3(2.0, 0, -5.0),
                V3(HX + 1.0, 0, 1.8), V3(HX - 1.0, 0, 1.8),
                V3(3.0, 0, 5.6), V3(4.6, 0, 3.0),
                V3(3.0, UP, DECK_Z - 0.9), V3(4.5, UP, -3.5), V3(0.0, UP, -3.0),
                V3(6.2, UP, -3.2), V3(8.05, UP, -3.2), V3(8.05, UP, 4.6),
                V3(8.05, 0, 13.4), V3(10.6, 0, 13.4),
                V3(11.0, 0, 0.0), V3(11.0, 0, -5.0), V3(11.0, 0, 8.0), V3(16.0, 0, 9.0),
                V3(16.5, 0, -6.0), V3(8.5, 0, -10.0), V3(6.0, 0, 14.5), V3(16.0, 0, -10.0),
                V3(19.0, 0, 13.5), V3(5.5, 0, -16.5), V3(6.0, 0, -8.0),
            };
            foreach (var p in pts)
            {
                m.Nav.Add(p);
                m.Nav.Add(new Vector3(-p.X, p.Y, p.Z));
            }
            m.Nav.Add(V3(0, 0, -6.8));
            m.Nav.Add(V3(0, 1.95, PILE.Z));
            m.Nav.Add(V3(0, 0, 9.0));
            m.Nav.Add(V3(0, 0, 15.5));
            m.Nav.Add(V3(0, 0, 0.0));
            return m;
        }

        /// <summary>maps/mall.gd ROWS (24): [x, z from, z to, skipped slots].</summary>
        static readonly (double X, double Z0, double Z1, int[] Skip)[] MallRows =
        {
            (21.5, -18.5, 18.5, new[] { 3, 7, 8, 12 }), (13.0, 0.5, 18.5, new[] { 3 }), (5.6, 2.0, 16.5, new[] { 2 }),
        };

        /// <summary>maps/mall.gd _cars(s): [pos, yaw] of the parked cars on one side (the model column is build data).</summary>
        static List<(Vector3 Pos, double Yaw)> MallCars(double s)
        {
            var o = new List<(Vector3, double)>();
            int k = 0;
            foreach (var r in MallRows)
            {
                double x = r.X;
                long n = GdMath.RoundI((r.Z1 - r.Z0) / 2.7) + 1;
                for (int i = 0; i < n; i++)
                {
                    k += 1;
                    if (Array.IndexOf(r.Skip, i) >= 0)
                        continue;
                    double z = r.Z0 + i * 2.7;
                    double fwd = (i + k) % 3 != 0 ? 90.0 : -90.0;
                    o.Add((V3(s * (x + (i % 2 == 0 ? 0.25 : -0.2)), 0, z), fwd));
                }
            }
            o.Add((V3(s * 4.3, 0, -13.5), s > 0 ? 0.0 : 180.0));
            return o;
        }

        /// <summary>maps/mall.gd _init (consts 18-26).</summary>
        static PbMapData Mall()
        {
            const double DY = 3.2, RAMP_X = 16.5;
            var CORRALS = new[] { V3(17.3, 0, 7.0), V3(25.0, 0, -9.0) };
            var m = new PbMapData { Id = "mall", Name = "MALL PARKING LOT", Size = "large", RoundTime = 120.0, MaxTeam = 8 };
            m.Half = new Vector2(34f, 22f);
            m.Bases = new List<Vector3> { V3(-31, 0, 0), V3(31, 0, 0) };
            m.BaseR = 3.8;
            for (int t = 0; t < 2; t++)
            {
                double s = t == 0 ? -1.0 : 1.0;
                m.Buckets.Add(V3(s * 32.5, 0, -3.6));
            }
            m.DeckZ = 24.5;
            m.DeckX = 18.0;
            m.DeckY = 3.2;
            m.Jugs = new List<Vector3> { V3(0, 0, 15.0), V3(-26.0, 0, -15.0), V3(26.0, 0, -15.0) };
            m.Weapons = new List<(Vector3, string)> { (V3(0, DY, -13.5), "slugger"), (V3(0, 0, -13.5), "splatter"), (V3(0, 0, 6.0), "splatter") };
            m.CrateBox = new Rect2(-18f, -6f, 36f, 22f);
            m.DogStart = V3(0, 0.6, 8.0);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                foreach (var c in MallCars(s))
                {
                    bool alongX = Math.Abs(Math.Sin(GdMath.DegToRad(c.Yaw))) > 0.5;
                    AddCover(m, c.Pos, alongX ? V3(4.2, 1.4, 1.9) : V3(1.9, 1.4, 4.2), 0.65);
                    if (alongX)
                        foreach (double e in new[] { -1.0, 1.0 })
                            m.Cover.Add((c.Pos + V3(e * 2.8, 0, 0), c.Pos + V3(e * 1.6, 0, 0)));
                }
                foreach (var cr in CORRALS)
                    AddCover(m, V3(s * cr.X, 0, cr.Z), V3(1.2, 1.1, 3.4));
                foreach (double z in new[] { -16.0, -11.0 })
                    foreach (double x in new[] { 2.5, 6.5 })
                    {
                        m.Cover.Add((V3(s * x, 0, z + 0.9), V3(s * x, 0, z)));
                        m.Cover.Add((V3(s * x, 0, z - 0.9), V3(s * x, 0, z)));
                    }
                foreach (double x in new[] { 3.0, 7.0 })
                    m.Cover.Add((V3(s * x, DY, -9.4), V3(s * x, DY, -8.5)));
                m.Cover.Add((V3(s * 8.0, DY, -11.0), V3(s * 9.0, DY, -11.0)));
                m.Cover.Add((V3(s * 3.0, 0, 18.0), V3(s * 1.5, 0, 19.6)));
            }
            m.Cover.Add((V3(0, 0, 18.3), V3(0, 0, 19.6)));
            var pts = new[]
            {
                V3(RAMP_X + 1.2, 0, -15.0), V3(9.4, DY, -15.0), V3(5.0, DY, -11.0), V3(5.0, DY, -16.5),
                V3(8.5, 0, -10.0), V3(1.0, 0, -15.0), V3(10.5, 0, -19.5), V3(4.5, 0, -7.0),
                V3(17.3, 0, -19.5), V3(17.3, 0, -8.0), V3(17.3, 0, 1.0), V3(17.3, 0, 11.5), V3(17.3, 0, 19.5),
                V3(25.5, 0, -19.5), V3(25.5, 0, -3.5), V3(25.5, 0, 3.0), V3(25.5, 0, 14.0), V3(25.5, 0, 19.5),
                V3(9.3, 0, -1.0), V3(9.3, 0, 6.0), V3(9.3, 0, 19.0), V3(1.8, 0, 1.0), V3(1.8, 0, 15.5),
                V3(21.5, 0, -10.4), V3(21.5, 0, 1.75), V3(21.5, 0, 13.9), V3(13.0, 0, 8.6), V3(5.6, 0, 7.4), V3(29.0, 0, 0.0),
                V3(29.0, 0, -10.0), V3(29.0, 0, 10.0),
            };
            foreach (var p in pts)
            {
                m.Nav.Add(p);
                m.Nav.Add(new Vector3(-p.X, p.Y, p.Z));
            }
            foreach (var p in new[] { V3(0, DY, -13.5), V3(0, 0, -13.5), V3(0, 0, -6.5), V3(0, 0, 8.5), V3(0, 0, 21.0) })
                m.Nav.Add(p);
            return m;
        }
    }
}
