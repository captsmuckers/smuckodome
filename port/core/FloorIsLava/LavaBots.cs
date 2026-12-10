// games/floor_is_lava/game.gd 2838-2884 (_plan_for, _bot_sloppy, _wait_i, _wp_gap) and 3134-3250 (the nav grid:
// _nav_grid, _nav_dir, _nav_sight) (card P4-FIL-13; exporter + stubs: P4-FIL-03). _hash01 is in LavaRules.Lurk.cs.
// bot_input is LavaBots.Input.cs (FIL-14). Golden: port/golden/lava_bots (tools/port_export/lava_bots.gd).
using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.FloorIsLava
{
    public sealed partial class LavaRules
    {
        /// <summary>game.gd:3134 cell size (m).</summary>
        public const double NavCell = 0.5;
        /// <summary>game.gd:3135 (HX * 2 / NAV_CELL)</summary>
        public const int NavW = 50;
        /// <summary>game.gd:3136</summary>
        public const int NavH = 30;
        /// <summary>game.gd:2838 _bot_plan</summary>
        public readonly GdDict<int, LavaBotPlan> BotPlan = new GdDict<int, LavaBotPlan>();
        /// <summary>game.gd:3137 _nav: floor -> grid (1 = blocked), row-major cz * NAV_W + cx.</summary>
        public readonly Dictionary<int, byte[]> Nav = new Dictionary<int, byte[]>();
        /// <summary>game.gd:3138 _nav_c</summary>
        public readonly GdDict<int, LavaNavCache> NavC = new GdDict<int, LavaNavCache>();
        /// <summary>game.gd _bt: the bots' clock (server_tick).</summary>
        public double Bt;
        /// <summary>BotBrain.skill(pid) (bot_brain.gd:24: the roster's skill, else a name hash): given by the game.</summary>
        public Func<int, double> Skill = _ => 1.0;
        /// <summary>"--lava-bot-skill" on the command line (_bot_sloppy in a lab).</summary>
        public bool LavaBotSkillArg;

        /// <summary>game.gd:2841-2862 _plan_for</summary>
        public LavaBotPlan PlanFor(int pid, int k, Vector3 pos = default) => throw new NotImplementedException();

        /// <summary>game.gd:2866-2867 _bot_sloppy</summary>
        public bool BotSloppy() => throw new NotImplementedException();

        /// <summary>game.gd:2870-2875 _wait_i</summary>
        public static int WaitI(List<Waypoint> route) => throw new NotImplementedException();

        /// <summary>game.gd:2879-2884 _wp_gap</summary>
        public static double WpGap(Waypoint w, Vector3 pos) => throw new NotImplementedException();

        /// <summary>game.gd:3141-3175 _nav_grid (PlayerScript.STEP_MAX = climb.gd T.step_max = 1.15)</summary>
        public byte[] NavGrid(int k) => throw new NotImplementedException();

        /// <summary>game.gd:3178-3239 _nav_dir</summary>
        public Vector3 NavDir(int pid, int k, Vector3 pos, Vector3 target, Vector3 straight) => throw new NotImplementedException();

        /// <summary>game.gd:3243-3250 _nav_sight</summary>
        public static bool NavSight(byte[] g, Vector2 a, Vector2 b, int s0) => throw new NotImplementedException();
    }
}
