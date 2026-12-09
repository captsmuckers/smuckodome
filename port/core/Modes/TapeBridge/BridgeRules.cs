using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.TapeBridge
{
    /// <summary>
    /// scripts/modes/tape_bridge.gd, the pure parts (cards 92 and 93): spawns and homes, the snap planner (sockets,
    /// plan: the ghost and where Use puts a piece), the wall cycle, the flood, the neighbour's junk, soggy and
    /// swept-away junk, falls, who's across, the winner, the timeout points and the HUD.
    /// Engine side (phase 4, on ModeBase): build_static, server_start (stakes, posts, junk piles, grills, coolers,
    /// water, the wall entity), place() (a physics shape query finds what to tape) and on_use_held around Plan,
    /// _mode_rules (raycasts: no jumping the drain, no standing on the post, no throwing the BBQ, grill mass by
    /// GrillKg), _over_deck, the wall entity's position (WallY) and net_flags, the client ghost, prompts, sounds,
    /// settings(), results_text (award lines), bots, labs.
    /// </summary>
    public static class BridgeRules
    {
        /// <summary>tape_bridge.gd:20 canal spans z in [-CANAL, CANAL].</summary>
        public const double Canal = 3.0;
        /// <summary>tape_bridge.gd:21 lane centre x per team.</summary>
        public static readonly double[] Lanes = { -6.0, 6.0 };
        /// <summary>tape_bridge.gd:22 stakes per bank, per lane.</summary>
        public static readonly double[] StakeDx = { -1.2, 0.0, 1.2 };
        /// <summary>tape_bridge.gd:23</summary>
        public const double PierDepth = 0.3;
        /// <summary>tape_bridge.gd:24</summary>
        public const double Round = 240.0;
        /// <summary>tape_bridge.gd:25 the flash flood starts here.</summary>
        public const double FloodAt = 150.0;
        /// <summary>tape_bridge.gd:26 m/s: the most horizontal speed you keep in the air over open water.</summary>
        public const double OpenMaxV = 3.5;
        /// <summary>tape_bridge.gd:28 grill kg for a team of 3+.</summary>
        public const double GrillBig = 55.0;
        /// <summary>tape_bridge.gd:29 ...and for a team of 1-2.</summary>
        public const double GrillSmall = 30.0;
        /// <summary>tape_bridge.gd:30</summary>
        public const double WaterStart = -1.6;
        /// <summary>tape_bridge.gd:31</summary>
        public static readonly Vector3 ZoneHalf = new Vector3(2.6f, 3.0f, 2.0f);
        /// <summary>tape_bridge.gd:33</summary>
        public const double WallClosed = 30.0;
        /// <summary>tape_bridge.gd:34</summary>
        public const double WallOpenT = 15.0;
        /// <summary>tape_bridge.gd:35 warnings + countdown ticks this long before it opens / closes.</summary>
        public const double WallWarn = 5.0;
        /// <summary>tape_bridge.gd:36</summary>
        public const double WallH = 5.0;
        /// <summary>tape_bridge.gd:37</summary>
        public const double WallThick = 0.4;
        /// <summary>tape_bridge.gd:38 entity y when it's sunk into the ground.</summary>
        public const double WallDownY = -(WallH + 0.05);
        /// <summary>tape_bridge.gd:39 people this close to the wall line get nudged off it before it rises.</summary>
        public const double WallClear = 0.75;
        /// <summary>mode.gd:71</summary>
        static readonly string[] TeamNames = { "RED", "BLUE" };

        // ------------------------------------------------------------------ card 92 (A)

        /// <summary>tape_bridge.gd:102-104 spawn_point: rows of three by your lane.</summary>
        public static Vector3 SpawnPoint(int team, int idx) => throw new NotImplementedException();

        /// <summary>tape_bridge.gd:107-108 _home: back by your lane (one randf_range draw).</summary>
        public static Vector3 Home(int t, GodotGlobalRandom g) => throw new NotImplementedException();

        /// <summary>tape_bridge.gd:111-112 _zone: the team's BBQ across the drain.</summary>
        public static Vector3 Zone(int t) => throw new NotImplementedException();

        /// <summary>tape_bridge.gd:116-117 _pile_x</summary>
        public static double PileX(int t) => throw new NotImplementedException();

        /// <summary>tape_bridge.gd:121-122 side_of: 0 = RED (x &lt; 0), 1 = BLUE.</summary>
        public static int SideOf(Vector3 pos) => throw new NotImplementedException();

        /// <summary>tape_bridge.gd:340-341 _bbq_home</summary>
        public static Vector3 BbqHome(int t, bool cooler) => throw new NotImplementedException();

        /// <summary>tape_bridge.gd:345-346 grill_kg</summary>
        public static double GrillKg(int n) => throw new NotImplementedException();

        /// <summary>tape_bridge.gd:457-461 _taken: a taped piece already sits there.</summary>
        public static bool Taken(IReadOnlyList<Vector3> taken, Vector3 c)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:373-385 sockets: every snap point (stake and post sockets; both ends of taped junk),
        /// in entity order, skipping <paramref name="skip"/>.</summary>
        public static List<TbSocket> Sockets(IEnumerable<TbEnt> ents, TbEnt? skip)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:392-454 plan: where the held piece would go (null = nowhere): the support nearest the
        /// spot in front of you, and a far support in range and roughly in the aim (then it spans both).</summary>
        public static TbPlan? Plan(Vector3 pos, Vector3 aim, TbEnt? piece, IReadOnlyList<TbEnt> ents)
        {
            throw new NotImplementedException();
        }

        // ------------------------------------------------------------------ card 93 (B)

        /// <summary>tape_bridge.gd:134-135 wall_left: seconds until the wall changes.</summary>
        public static double WallLeft(TbState s) => throw new NotImplementedException();

        /// <summary>tape_bridge.gd:138-156 _wall_tick: the cycle, the 5 s warning (closing only), the wall sliding
        /// (WallY: down at 4 m/s, up at 9 m/s).</summary>
        public static void WallTick(TbState s, IReadOnlyList<TbBody> players, double dt, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:159-167 _open_wall</summary>
        public static void OpenWall(TbState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:170-219 _close_wall: anyone on the wrong half goes home (letting go), anyone on the
        /// line steps off it; loose junk across the line is pushed off it; a BBQ prop on the wrong half goes home.</summary>
        public static void CloseWall(TbState s, IReadOnlyList<TbBody> players, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:651-718 server_tick without the round clock, labs and _mode_rules: the wall, the
        /// flood (WaterY; "FLASH FLOOD"), the neighbour's plank every 35 s (a randf() for its colour, then a
        /// randf_range for its x), swept-away and soggy junk, falls into the water, BBQ props in the water, who's
        /// across and the winner.</summary>
        public static void ServerTick(TbState s, IReadOnlyList<TbBody> players, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:721-722 _is_across</summary>
        public static bool IsAcross(TbBody p) => throw new NotImplementedException();

        /// <summary>tape_bridge.gd:725-730 _in_zone: the prop is at team t's BBQ.</summary>
        public static bool InZone(TbState s, int id, int t)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:735-738 _points: the timeout score (share across + 0.5 per BBQ prop home).</summary>
        public static double Points(TbState s, IReadOnlyList<TbBody> players, int t)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:813-816 on_player_fell: a dunk, back home.</summary>
        public static void OnPlayerFell(TbState s, TbBody p, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:819-833 on_prop_fell: a grill or cooler goes back by its lane (untaped, let go;
        /// randf_range for x); junk is lost; then mode.gd's on_prop_fell ("prop_fell") for anything but the BBQ.</summary>
        public static void OnPropFell(TbState s, IReadOnlyList<TbBody> players, TbEnt prop, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:836-842 on_untape: ripping the other team's tape counts (no golden case).</summary>
        public static void OnUntape(TbState s, int state, int by, IReadOnlyList<TbBody> players)
        {
            throw new NotImplementedException();
        }

        /// <summary>tape_bridge.gd:856-865 hud: the centre countdown in the wall's last 5 s, and the chips line
        /// ("WALL UP 12  ·  RED 1/2 +½  ·  BLUE 0/2").</summary>
        public static (string Center, string Chips) Hud(TbState s, IReadOnlyList<TbBody> players)
        {
            throw new NotImplementedException();
        }
    }
}
