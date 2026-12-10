// games/floor_is_lava/game.gd 164-219 (KINDS, RAFT_LOOK, RAFT_MODEL, FURN), 1599-1680 (which piece where, the spawn),
// 1979-2089 (the pieces in the lava: float / sink / burn maths, as forces through Force / CentralForce), 2682-2689
// (lava_amb_db) (card P4-FIL-12). See LavaRules.cs.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaRules
    {
        /// <summary>game.gd:164-187 KINDS (in order; port the table: name, size, mass, lift, burn, sink, tall, grab, model, color).</summary>
        public static readonly SmuckoDome.Core.Gd.GdDict<string, LavaKind> Kinds = new SmuckoDome.Core.Gd.GdDict<string, LavaKind>();

        /// <summary>game.gd:197-219 FURN: per theme, [kind, x, z, yaw (deg), lift] most important first.</summary>
        public static readonly object[][][] Furn = new object[0][][];

        /// <summary>game.gd:1599-1610 _spawn_floor</summary>
        public void SpawnFloor(int k) => throw new NotImplementedException();

        /// <summary>game.gd:1613-1635 _furn_blocked (L = a FURN row)</summary>
        public bool FurnBlocked(int k, object[] l) => throw new NotImplementedException();

        /// <summary>game.gd:1638-1642 _clear_pieces</summary>
        public void ClearPieces() => throw new NotImplementedException();

        /// <summary>game.gd:1645-1680 _spawn_piece: mode.gd furniture() = Spawn(d.name, pos, d.mass, ZERO,
        /// yaw: get_euler().y of Basis(UP, deg_to_rad(yaw)), bx/bz of that basis); layer 1 | FURN_LAYER; a sinker frozen.</summary>
        public LavaPiece SpawnPiece(string kind, Vector3 lp, double yaw, int k = 0) => throw new NotImplementedException();

        /// <summary>game.gd:1979-2003 _pieces_tick</summary>
        public void PiecesTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2006-2044 _float_tick (a tall kind's first push: two G.RandfRange draws)</summary>
        public void FloatTick(LavaPiece pc, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2047-2061 _sink_tick</summary>
        public void SinkTick(LavaPiece pc, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2064-2074 _burn_tick</summary>
        public void BurnTick(LavaPiece pc, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2077-2081 _piece_of</summary>
        public LavaPiece? PieceOf(object? e) => throw new NotImplementedException();

        /// <summary>game.gd:2084-2088 top_of_piece</summary>
        public static double TopOfPiece(LavaPiece pc) => throw new NotImplementedException();

        /// <summary>game.gd:2682-2689 lava_amb_db: the ambience level at d metres over the lava.</summary>
        public static double LavaAmbDb(double d) => throw new NotImplementedException();
    }
}
