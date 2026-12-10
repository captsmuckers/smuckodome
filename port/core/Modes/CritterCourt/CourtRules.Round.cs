using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes.CritterCourt
{
    /// <summary>Group A4 (P4-CC-05): the round flow: a fresh round, the server's round tick (inputs, players, rockets,
    /// golds, the Pen, events, the win check, NEXT HIT WINS), the end of a round (the overtime at a dead-even buzzer),
    /// the input filter and the players on the court. (The state halves of _to_pen / _make_animal / _make_human are
    /// in CourtRules.Shove.cs; _next_round, server_start and server_tick's filler bots and sync timer are engine side,
    /// P4-CC-14.)</summary>
    public static partial class CourtRules
    {
        /// <summary>game.gd:629-669 setup_round (the cover itself is laid by the engine: the "lay_cover" call).</summary>
        public static void SetupRound(CcCtx c, int n) => throw new NotImplementedException();

        /// <summary>game.gd:734-760 round_tick (the labs' own scripted ticks are engine side).</summary>
        public static void RoundTick(CcCtx c, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:768-789 end_round: a dead-even buzzer goes to NEXT HIT WINS (OT_T) once; otherwise the
        /// comeback-kid credit, the round length and round_mode's end_round (the "end" call).</summary>
        public static void EndRound(CcCtx c, List<int> winners) => throw new NotImplementedException();

        /// <summary>game.gd:834-867 _filter_inputs: keep each player's raw input (CcState.Raw), this tick's presses, and
        /// hand the body a filtered copy (F set). frozen: the countdown (server_tick, phase != "play").</summary>
        public static void FilterInputs(CcCtx c, bool frozen) => throw new NotImplementedException();

        /// <summary>game.gd:869-927 _tick_players: timers, the beat into the Pen, animals, landing, reload, the
        /// self-refilling launcher, dives, shots, falling off.</summary>
        public static void TickPlayers(CcCtx c, double dt) => throw new NotImplementedException();
    }
}
