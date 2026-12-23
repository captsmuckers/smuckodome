using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Modes;
using World = SmuckoDome.Game.World.Build;
using UnityEngine;
using Y = SmuckoDome.Core.Yard.YardGames;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Yard
{
    /// <summary>
    /// THE YARD's static scenery, built on every peer (scripts/modes/lobby.gd:75-165 build_static and
    /// scripts/lobby/yard.gd:68-230): the lawn and the street ground, the fence with its invisible walls, the house and
    /// the neighbours, five trees with solid trunks, the mirror corner, the Hall of Fame board, the grill and the kiddie
    /// pool, the toy rack and trampoline, the garage with the kart track, the basketball half-court, the bowling lane and
    /// the throw games. Positions are the Core layout (<see cref="Y"/>). No casino geometry (the casino is an on-demand
    /// sub-level, PHASE4 6.2).
    /// Owner rules applied: no floor pads (the wardrobe pad is gone: the mirror corner gets a MIRROR button, P4-YARD-17)
    /// and no floating how-to lines (the rack / balloon / garage / hoop hints are not built); signs and boards stay.
    /// By area, a file each: Lot, Rack, Garage, Games (2026-12-23).
    /// </summary>
    public static partial class YardLayout
    {
        static readonly Rgba Dark = new Rgba(0.32f, 0.2f, 0.12f);

        /// <summary>lobby.gd:186 WARDROBE: the mirror corner.</summary>
        public static readonly Vec3 Wardrobe = new Vec3(-5.5f, 0, 3.5f);

        /// <summary>lobby.gd:75-165 build_static (scenery part) + yard.gd build. m = the mode (for WallIn).</summary>
        public static void Build(ModeBase m)
        {
            var t = m.transform;
            Lot(t);
            Fire(t);
            Rack(t);
            Garage(t);
            Court(t);
            Lane(t);
            Throws(t);
            // Signpost at the spawn: which way to everything
            World.Board(t, "TOY RACK  >\nHOOPS + BOWLING  >\n<  GARAGE + KARTS\n<  CORNHOLE + CANS", new Vec3(2.6f, 0, 1.2f), 0.0, 26);
            // lobby.gd:156-165 _hard_walls: a 45 m player-only wall along the fence line (balloons top out at 8 m)
            m.WallIn(new Vec3(Y.X0, -2.0f, Y.Z0), new Vec3(Y.X1, 0, Y.Z1));
        }
    }
}
