using System;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Paintball
{
    /// <summary>
    /// The engine-side parts server_tick calls (paintball.gd:556-653), in the order it calls them. The Unity mode
    /// implements it; the golden test logs the same calls the exporter's shims log ("fill_teams", "hedges", "stop",
    /// "begin", the problem tick counts, the sync count).
    /// </summary>
    public interface IPbRoundHooks
    {
        /// <summary>paintball.gd:478 _fill_teams (filler bots: PC).</summary>
        void FillTeams();
        /// <summary>paintball.gd:412 _respawn_hedges (props: PC).</summary>
        void RespawnHedges();
        /// <summary>paintball.gd:1363 _stop_problems (PaintballProblems.StopProblems; it empties s.Active).</summary>
        void StopProblems();
        /// <summary>paintball.gd:1338 _begin_problem.</summary>
        void BeginProblem(string pr);
        /// <summary>paintball.gd:1391 _tick_problem.</summary>
        void TickProblem(string pr, double dt);
        /// <summary>paintball.gd:654 _tick_players (PaintballRules.TickPlayers).</summary>
        void TickPlayers(double dt);
        /// <summary>paintball.gd:1276 _tick_balloons (PC).</summary>
        void TickBalloons(double dt);
        /// <summary>paintball.gd:1199 _tick_pickups (PC).</summary>
        void TickPickups(double dt);
        /// <summary>paintball.gd:789 _tick_tramps (PC).</summary>
        void TickTramps();
        /// <summary>paintball.gd:1095 _flush_tracers (PaintballCodec).</summary>
        void FlushTracers();
        /// <summary>paintball.gd:1128 _sync (PaintballCodec), every 0.1 s.</summary>
        void Sync();
    }

    /// <summary>
    /// scripts/modes/paintball.gd part B (card P4-PB-03): the round machine (444-477 _start_round, 517-537 _end_round,
    /// 556-643 server_tick: overtime, the problem order, wipes), 644-650 _record_history, 1862-1863 is_over.
    /// The golden sessions also run _eliminate (1047-1077, PaintballRules.Players.cs): port it with this card if PB-04
    /// is not in yet. Golden: port/golden/paintball_rules/rounds.json.
    /// </summary>
    public static partial class PaintballRules
    {
        /// <summary>
        /// paintball.gd:444-474 _start_round. respawn(p, at) = log ("respawn", pid, at) and set p.Pos = at (the mode
        /// teleports the body; mode.gd:207).
        /// </summary>
        public static void StartRound(PbState s, GodotGlobalRandom g, IPbRoundHooks h) => throw new NotImplementedException();

        /// <summary>paintball.gd:517-535 _end_round.</summary>
        public static void EndRound(PbState s, int t, string why, IPbRoundHooks h) => throw new NotImplementedException();

        /// <summary>paintball.gd:556-641 server_tick (mode.gd:83-85 super: time_left; PbLab.tick and the filler bots' think are PC).</summary>
        public static void ServerTick(PbState s, double dt, GodotGlobalRandom g, IPbRoundHooks h) => throw new NotImplementedException();

        /// <summary>paintball.gd:644-650 _record_history.</summary>
        public static void RecordHistory(PbState s) => throw new NotImplementedException();

        /// <summary>paintball.gd:1862-1863 is_over.</summary>
        public static bool IsOver(PbState s) => throw new NotImplementedException();
    }
}
