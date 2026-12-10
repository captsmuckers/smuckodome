using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Modes.CookoutLine
{
    /// <summary>A cookout bot's brain (game.gd:1588 _bm[pid]) as far as the helpers use it: where it was and when
    /// (pos, pos_t), the sidestep window and direction (side_t, side_dir: 1 until set), banned items (eid -&gt; until).
    /// The rest of the brain (goal, tries, prev, want, sig, sig_t, hold_t, spot_t, near_t, yaw) is card P4-CL-06.</summary>
    public sealed class CookBotBrain
    {
        public Vector3 Pos;
        public double PosT;
        public double SideT;
        public double SideDir = 1.0;
        public GdDict<int, double> Ban = new GdDict<int, double>();
    }

    /// <summary>
    /// games/cookout_line/game.gd bots, the pure helpers (card P4-CL-05, part): OBST, _nav (around one obstacle box
    /// at a time), _aim_at, _walk (with the stuck sidestep: one global randf), _grill_spot, _nearest_ing.
    /// Not carded yet: _bot_tray, _crew*, _fit_order with a bot, _fetch, bot_input, _bot_think (P4-CL-06).
    /// STUB: the gate is `Modes.CookoutLine.CookBotsTests` (golden cookout_line/bots_nav).
    /// </summary>
    public static class CookBots
    {
        /// <summary>game.gd:1443 rad/s a bot turns while carrying a tower.</summary>
        public const double BotTurn = 3.0;

        /// <summary>game.gd:1445-1451 obstacle boxes (centre, half size): grill, prep tables, belts, window counters,
        /// order boards.</summary>
        public static readonly (Vector2 C, Vector2 H)[] Obst =
        {
            (new Vector2(0, 0), new Vector2(1.6f, 0.8f)),
            (new Vector2(-9.5f, 0.5f), new Vector2(1.4f, 0.6f)), (new Vector2(9.5f, 0.5f), new Vector2(1.4f, 0.6f)),
            (new Vector2(-11, -6), new Vector2(0.55f, 3.05f)), (new Vector2(11, -6), new Vector2(0.55f, 3.05f)),
            (new Vector2(-14.9f, 5), new Vector2(0.5f, 0.9f)), (new Vector2(14.9f, 5), new Vector2(0.5f, 0.9f)),
            (new Vector2(0, -5.1f), new Vector2(4.5f, 0.2f)),
        };

        /// <summary>game.gd:1483-1519 _nav: the next point to walk to from a toward b, around one box at a time.</summary>
        public static Vector3 Nav(Vector3 a, Vector3 b) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1483-1519 _nav");

        /// <summary>game.gd:1891-1897 _aim_at: stand still and aim at a point (from the body + 0.4 up), pressing b.</summary>
        public static InputFrame AimAt(Vector3 bodyPos, Vector3 at, int b) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1891-1897 _aim_at");

        /// <summary>game.gd:1900-1929 _walk: toward `to` via _nav, sidestepping when stuck; sprint when far and empty-
        /// handed (<paramref name="holding"/> = p.grab_target != null).</summary>
        public static InputFrame Walk(Vector3 bodyPos, Vector3 aimFlat, bool holding, CookBotBrain bm, double t, Vector3 to, double stop,
            Vector3 face, GodotGlobalRandom g) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1900-1929 _walk");

        /// <summary>game.gd:1821-1833 _grill_spot: where a team's bot stands to cook (a free row on its side).</summary>
        public static Vector3 GrillSpot(CkState s, int team) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1821-1833 _grill_spot");

        /// <summary>game.gd:1522-1530 _bot_tray: the bot's tray (team members by pid, one tray each in turn), or null.</summary>
        public static CkEnt? BotTray(CkState s, CkRoster r, int pid) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1522-1530 _bot_tray");

        /// <summary>game.gd:1534-1540 _crew: the bots (pids in <see cref="CkState.Bm"/>) on this tray, sorted.</summary>
        public static List<int> Crew(CkState s, CkRoster r, int pid, CkEnt? tray) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1534-1540 _crew");

        /// <summary>game.gd:1543-1547 _crew_any: a bot on this tray, or 0.</summary>
        public static int CrewAny(CkState s, CkRoster r, CkEnt? tray) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1543-1547 _crew_any");

        /// <summary>game.gd:1550 _crew_role.</summary>
        public static int CrewRole(CkState s, CkRoster r, int pid, CkEnt? tray) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1550 _crew_role");

        /// <summary>game.gd:1554 _crew_size.</summary>
        public static int CrewSize(CkState s, CkRoster r, int pid, CkEnt? tray) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1554 _crew_size");

        /// <summary>game.gd:1558-1581 _fit_order with a bot: like CookRules.FitOrder, but a team-mate's tray already
        /// on an order costs 100 and a next layer it can't get now costs 1000 (uses the bot's board, its
        /// <see cref="CkState.TrayOrder"/> and <see cref="NearestIng"/> with its brain, or an empty one).</summary>
        public static List<string> FitOrderBot(CkState s, CkRoster r, List<string> tower, int pid) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1558-1581 _fit_order (p != null)");

        /// <summary>game.gd:1836-1866 _nearest_ing: the nearest takeable ingredient of a kind (and stage), or null.</summary>
        public static CkEnt? NearestIng(CkState s, CkRoster r, int pid, Vector3 bodyPos, string kind, int stage, CookBotBrain bm,
            bool ownBelt = false, int mine = 0) =>
            throw new NotImplementedException("P4-CL-05: port game.gd:1836-1866 _nearest_ing");
    }
}
