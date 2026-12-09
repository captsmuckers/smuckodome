using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.Firefighters
{
    /// <summary>
    /// scripts/modes/firefighters.gd (FIRE WARS), the pure parts (cards 98 and 99): the street's geometry, the fire
    /// (growth, damage, soot, spreading), molotov splats, ground fires, torching people, the neighbour's molotovs,
    /// callouts, the winner and the HUD bars.
    /// Engine side (phase 4, on ModeBase): build_static / houses / fence, server_start (rooms, hoses; the fire arrays
    /// start at 0 with SpreadT = SPREAD_T), molotov and puddle entities from the calls, the windows' visuals (fire /
    /// soot on the room entities), tools (_tools_tick: ammo, the crate's button, throws with ThrowVel / HandPos),
    /// hoses (_hoses_tick, _spray: raycasts and shape queries, though its fire damage is SPRAY_RATE per second within
    /// SPRAY_R of a slot), cats, _smash_bottle, settings(), prompts, sounds, results_text, bots, labs.
    /// </summary>
    public static class FireRules
    {
        /// <summary>firefighters.gd:21</summary>
        public const double RoundTime = 90.0;
        /// <summary>firefighters.gd:22</summary>
        public const double HpMax = 100.0;
        /// <summary>firefighters.gd:23 % per second for a just-lit room...</summary>
        public const double DrainMin = 0.25;
        /// <summary>firefighters.gd:24 ...up to this when it's fully ablaze.</summary>
        public const double DrainMax = 0.6;
        /// <summary>firefighters.gd:25 house fronts at z = -10 (RED) and +10 (BLUE).</summary>
        public const double FrontZ0 = 10.0;
        /// <summary>firefighters.gd:26</summary>
        public const double Depth = 8.0;
        /// <summary>firefighters.gd:27</summary>
        public const double Width = 14.0;
        /// <summary>firefighters.gd:28</summary>
        public const double WallH = 6.6;
        /// <summary>firefighters.gd:30</summary>
        public static readonly double[] RoomX = { -4.5, 0.0, 4.5 };
        /// <summary>firefighters.gd:31</summary>
        public static readonly double[] RoomY = { 1.7, 4.7 };
        /// <summary>firefighters.gd:32 rooms next to each room (0-2 downstairs, 3-5 upstairs).</summary>
        public static readonly int[][] Neighbors = { new[] { 1, 3 }, new[] { 0, 2, 4 }, new[] { 1, 5 }, new[] { 0, 4 }, new[] { 1, 3, 5 }, new[] { 2, 4 } };
        /// <summary>firefighters.gd:33</summary>
        public static readonly double[] HydrantX = { -8.5, 8.5, 0.0 };
        /// <summary>firefighters.gd:34</summary>
        public const double HydrantZ = 5.6;
        /// <summary>firefighters.gd:35</summary>
        public const double CrateX = 3.0;
        /// <summary>firefighters.gd:36</summary>
        public const double CrateZ = 6.0;
        /// <summary>firefighters.gd:38</summary>
        public const double SprayR = 2.0;
        /// <summary>firefighters.gd:44</summary>
        public const double SprayRate = 0.4;
        /// <summary>firefighters.gd:50</summary>
        public const double ThrowFlat = 9.5;
        /// <summary>firefighters.gd:51</summary>
        public const double ThrowUp = 4.0;
        /// <summary>firefighters.gd:52</summary>
        public const double ThrowAim = 9.0;
        /// <summary>firefighters.gd:53 fire intensity per second.</summary>
        public const double Grow = 0.08;
        /// <summary>firefighters.gd:54</summary>
        public const double SpreadT0 = 8.0;
        /// <summary>mode.gd:71</summary>
        static readonly string[] TeamNames = { "RED", "BLUE" };

        // ------------------------------------------------------------------ card 98 (A)

        /// <summary>firefighters.gd:105-106 _f: RED +1, BLUE -1.</summary>
        public static double F(int t) => throw new NotImplementedException();

        /// <summary>firefighters.gd:109-110 front_z</summary>
        public static double FrontZ(int t) => throw new NotImplementedException();

        /// <summary>firefighters.gd:113-114 slot: room i's window on team t's house.</summary>
        public static Vector3 Slot(int t, int i) => throw new NotImplementedException();

        /// <summary>firefighters.gd:117-118 crate_pos</summary>
        public static Vector3 CratePos(int t) => throw new NotImplementedException();

        /// <summary>firefighters.gd:127-128 hose_count: hoses for a team of n.</summary>
        public static int HoseCount(int n) => throw new NotImplementedException();

        /// <summary>firefighters.gd:131-132 hp_pct</summary>
        public static long HpPct(FfState s, int t) => throw new NotImplementedException();

        /// <summary>firefighters.gd:143-144 home_dir: toward your own house.</summary>
        public static Vector3 HomeDir(int team, Vector3 from) => throw new NotImplementedException();

        /// <summary>firefighters.gd:147-149 spawn_point</summary>
        public static Vector3 SpawnPoint(int team, int idx) => throw new NotImplementedException();

        /// <summary>firefighters.gd:335-336 _hose_home</summary>
        public static Vector3 HoseHome(Vector3 h, int t) => throw new NotImplementedException();

        /// <summary>firefighters.gd:354-357 throw_vel: flat along the aim, higher (and further) when looking up.</summary>
        public static Vector3 ThrowVel(Vector3 aim)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:360-363 hand_pos</summary>
        public static Vector3 HandPos(Vector3 pos, Vector3 aim)
        {
            throw new NotImplementedException();
        }

        // ------------------------------------------------------------------ card 99 (B)

        /// <summary>firefighters.gd:425-430 burning: rooms on fire.</summary>
        public static int Burning(FfState s, int t)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:368-376 _ignite</summary>
        public static void Ignite(FfState s, int t, int i, double amount, int by)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:379-383 _extinguish</summary>
        public static void Extinguish(FfState s, int t, int i, int by)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:386-422 _fires_tick: fires grow and burn the house down, leave soot, credit the
        /// arsonist, spread (upstairs half the time from the ground floor: randf, else randi); half-gone and burned-down
        /// calls.</summary>
        public static void FiresTick(FfState s, FfRoster r, double dt, GodotGlobalRandom g)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:434-479 on_splat for a molotov at pos thrown by `by` (0 = nobody) that hit
        /// <paramref name="bodyPid"/> (0 = not a player): the nearest window within 2.4 m, else the nearest room of a
        /// house wall it hit, else (low) a puddle of fire; own goals and hits; everyone within 1.6 m is torched.</summary>
        public static void OnSplat(FfState s, FfRoster r, Vector3 pos, int by, int bodyPid, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:482-492 _torch: knocked flat and flung (once per 1.2 s), credited to the thrower if an
        /// enemy.</summary>
        public static void Torch(FfState s, FfRoster r, FfBody p, Vector3 from, int by)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:495-511 _ground_fires_tick: puddles burn out (or their entity is gone: despawn) and
        /// torch anyone standing in them.</summary>
        public static void GroundFiresTick(FfState s, FfRoster r, double dt)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:538-548 _callouts: the start, one minute, 15 seconds (once each).</summary>
        public static void Callouts(FfState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:870-895 _neighbor_tick: with one side empty, the neighbour lobs a molotov at the
        /// other house every 7-10 s (after 6 s); draws: the wait, the throw's x, the room (randi), its jitter x, y.</summary>
        public static void NeighborTick(FfState s, FfRoster r, double dt, GodotGlobalRandom g, Func<int> spawnEid)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:1059-1067 winner: the house still standing (both burned = a draw), else the
        /// healthier one (unrounded; level within 0.001 = a draw, -1).</summary>
        public static int Winner(FfState s)
        {
            throw new NotImplementedException();
        }

        /// <summary>firefighters.gd:1070-1078 hud's bars: ("RED HOUSE 87%", hp / HP_MAX) per team.</summary>
        public static List<(string Text, double V)> HudBars(FfState s)
        {
            throw new NotImplementedException();
        }
    }
}
