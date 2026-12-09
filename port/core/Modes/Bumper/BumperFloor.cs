using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Modes.Bumper
{
    /// <summary>
    /// games/bumper/game.gd, the procedural floor (cards 102 and 103): the arena tile layouts, the seats, floor-plan
    /// geometry, ring symmetry, the seeded floor generator and its validator.
    /// Engine side (phase 4): the whole match (balls, vehicle_step, contacts and punches, tiles crumbling, the
    /// sprinkler, junk, pies, outs, overtime, bots, labs), building tiles from the layout, the bumps' parts
    /// (_bump_parts), the tile colours / boards, and _round_variant (level_seed, map, round, seat count, outer).
    /// </summary>
    public static class BumperFloor
    {
        /// <summary>game.gd:68</summary>
        public static readonly string[] MapIds = { "pool", "tramp", "deck" };
        /// <summary>game.gd:70 centre disc radius, then the outer edge of each ring.</summary>
        public static readonly double[] Rings = { 3.0, 5.5, 8.0, 10.5 };
        /// <summary>game.gd:71 tiles per ring (round arenas).</summary>
        public static readonly int[] Segs = { 10, 14, 18 };
        /// <summary>game.gd:106</summary>
        public const double SeatClear = 2.0;
        /// <summary>game.gd:107</summary>
        public const double MinSolid = 0.8;
        /// <summary>game.gd:108</summary>
        public const int MaxOrbit = 8;
        /// <summary>game.gd:109</summary>
        public const int VariantTries = 6;

        const double Tau = Math.PI * 2.0;

        /// <summary>MAPS[map].shape (game.gd:60-66): "round" for pool and tramp, "square" for deck.</summary>
        public static string Shape(string map) => map == "deck" ? "square" : "round";

        // ------------------------------------------------------------------ card 102 (A)

        /// <summary>game.gd:312-351 _layout_of: the tiles for an arena with rings 1..outer.</summary>
        public static List<BpTile> LayoutOf(string map, int outer)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1505-1511 _seats: n seats on a circle, x / z.</summary>
        public static List<Vector2> Seats(int n, int outer)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1515-1535 _feet</summary>
        public static List<BpFoot> Feet(string map, List<BpTile> lay)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1539-1555 _foot_dist: distance from a point to a tile (0 inside).</summary>
        public static double FootDist(BpFoot f, Vector2 p)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1558-1565 _bump_dist</summary>
        public static double BumpDist(BpBump b, Vector2 p)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1568-1573 _area: the area of the tiles that are not holes.</summary>
        public static double Area(List<BpFoot> feet, List<int> holes)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1597-1602 _ring_ids</summary>
        public static List<int> RingIds(List<BpFoot> feet, int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1578-1594 _ring_sym</summary>
        public static BpSym RingSym(List<BpFoot> feet, int k, int n)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1605-1609 _orbit: li and the tiles it turns onto.</summary>
        public static List<int> Orbit(int li, BpSym sym)
        {
            throw new NotImplementedException();
        }

        // ------------------------------------------------------------------ card 103 (B)

        /// <summary>game.gd:1489-1501 _variant: up to VARIANT_TRIES seeded tries of Gen + Check.</summary>
        public static BpResult Variant(long s, string map, int rnd, int n, int outer, List<BpTile> lay)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1612-1704 _gen: holes, bumps and the crumble order.</summary>
        public static BpVariant Gen(Seeded r, string map, List<BpFoot> feet, List<Vector2> seats, int n, int outer)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1707-1712 _near_seat</summary>
        public static bool NearSeat(List<BpFoot> fs, List<Vector2> seats)
        {
            throw new NotImplementedException();
        }

        /// <summary>game.gd:1718-1764 _check: the validator ("" = fine, else why not).</summary>
        public static string Check(BpVariant v, List<BpFoot> feet, List<Vector2> seats, int n, int outer)
        {
            throw new NotImplementedException();
        }
    }
}
