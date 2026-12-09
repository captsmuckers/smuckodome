using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes
{
    /// <summary>META "type" (round_mode.gd:28-31, 102-103). Co-op and Crews games use the FFA machine.</summary>
    public static class MatchFormat
    {
        public const string FreeForAll = "Free-for-all";
        public const string Teams = "Teams";
        public const string OneVsAll = "1 vs All";
    }

    /// <summary>round_mode.gd:70 phase values.</summary>
    public enum RoundPhase { Countdown, Play, Post, Done }

    /// <summary>
    /// What the round machine needs from the running game (implemented by SmuckoDome.Game RoundModeBase).
    /// Everything here is something round_mode.gd reached through <c>game</c>, <c>Net</c> or a player body.
    /// </summary>
    public interface IRoundHost : IRosterView
    {
        /// <summary>mode.gd:513-517 everyone() BEFORE round filtering: peers with a body, in players_by_peer order.</summary>
        List<int> PeersWithBodies();
        /// <summary>The setting value (mode.gd:107-111): "rounds", "it", "level"; null when the mode has no such row.</summary>
        object? Setting(string id);
        /// <summary>mode.gd:116-117 is_away.</summary>
        bool IsAway(int pid);
        /// <summary>game.announce(text, big) (game.gd:1120).</summary>
        void Announce(string text, bool big);
        /// <summary>round_mode.gd:353-356: respawn every body at round_spawn(pid, i) + UP*0.5, i counting players() order.</summary>
        void RespawnAllForRound();
        /// <summary>round_mode.gd:426: p.frozen = value.</summary>
        void SetFrozen(int pid, bool frozen);
        /// <summary>round_mode.gd:347-349, 429-437: p.eliminated = p.benched = value; when benching, move to bench_spot(p) if any.</summary>
        void SetBenched(int pid, bool benched);
        /// <summary>Net.short_rounds (round_mode.gd:308).</summary>
        bool ShortRounds { get; }
        /// <summary>Net.lab (smoke / round_* labs).</summary>
        string Lab { get; }
    }

    /// <summary>
    /// The game's hooks into the round machine: the overridable functions listed at round_mode.gd:6-26. RoundModeBase
    /// implements this by calling its own virtual methods, so a game overrides methods on RoundModeBase, never this.
    /// </summary>
    public interface IRoundGame
    {
        void SetupRound(int n);
        void RoundTick(double dt);
        List<int> TimeoutWinners();
        bool OvertimeBegin(List<int> tied);
        List<int> OvertimePick(List<int> tied);
        bool FreezeInCountdown(int pid);
        string RoundBanner();
        void PracticeReset();
        /// <summary>Optional hook "recompute_target" (round_mode.gd:326-327); no-op by default.</summary>
        void RecomputeTarget();
        /// <summary>The overridable alive_ids() (round_mode.gd:290-291; default = Everyone()).</summary>
        List<int> AliveIds();
    }

    /// <summary>
    /// scripts/modes/round_mode.gd as engine-free C#: rounds, countdown, clock, round and match winners, sudden death,
    /// overtime, benching mid-round joiners, 1 vs All IT rotation, HUD lines and the results text. Labs (round_lab,
    /// round_settings_lab, smoke) are NOT part of this class; their checks become tests.
    /// Field names follow the GDScript variables so a reviewer can diff them side by side.
    /// </summary>
    public sealed class RoundMachine
    {
        public const int Rounds = 3;                 // round_mode.gd:51
        public const double Countdown = 3.0;         // :52
        public const double Post = 3.0;              // :53
        public const double SuddenDeathTime = 0.6;   // :54
        public const double OvertimeMax = 20.0;      // :55
        public const int ItWinPoints = 2;            // :56
        public const int HelperPoints = 1;           // :57
        public const int TwoItsFrom = 8;             // :58

        /// <summary>round_mode.gd:61 static it_turns: name (or "#pid") -> times IT this server session, all games.</summary>
        public static GdDict<string, long> ItTurns = new GdDict<string, long>();

        public RoundMachine(IRoundHost host, IRoundGame game, ModeScoring scoring, string format, string title, SmuckoDome.Core.Rng.GodotGlobalRandom rng)
            => throw new NotImplementedException();

        public string Format { get; }
        public string Title { get; set; }
        public double RoundTime { get; set; } = 60.0;   // :63
        public bool QuietGo { get; set; }               // :64
        public bool CountdownFreeze { get; set; } = true; // :76
        public bool TieRound { get; set; } = true;      // :77
        public int RoundN { get; private set; }         // :65
        public double RoundLeft { get; private set; }   // :66
        public GdDict<int, long> RoundWins { get; } = new GdDict<int, long>();      // :67
        public int[] TeamWins { get; } = new int[2];                                 // :68
        public GdDict<int, double> RoundPoints { get; } = new GdDict<int, double>(); // :69
        public GdDict<int, double> MatchPoints { get; } = new GdDict<int, double>(); // :232
        public RoundPhase Phase { get; private set; } = RoundPhase.Countdown;       // :70
        public double PhaseT { get; private set; }                                   // :71 _phase_t
        public bool SuddenDeath { get; private set; }                                // :78
        public bool Overtime { get; private set; }                                   // :79
        public double OvertimeT { get; private set; }                                // :80
        /// <summary>mode.gd:56 practicing (scripts/prematch.gd sets it).</summary>
        public bool Practicing { get; set; }
        /// <summary>(labs) round_mode.gd:91 lab_quiet: round_tick doesn't run.</summary>
        public bool LabQuiet { get; set; }

        // ---- API games call (round_mode.gd:199-298)
        /// <summary>:202-223 end_round.</summary>
        public void EndRound(List<int> winners) => throw new NotImplementedException();
        /// <summary>:226-228 add_points (also bumps MatchPoints).</summary>
        public void AddPoints(int pid, double n) => throw new NotImplementedException();
        /// <summary>:241-242 credit_helper.</summary>
        public void CreditHelper(int pid) => throw new NotImplementedException();
        /// <summary>:246-247 in_round.</summary>
        public bool InRound(int pid) => throw new NotImplementedException();
        /// <summary>:257-262 everyone (in this round).</summary>
        public List<int> Everyone() => throw new NotImplementedException();
        /// <summary>:266-267 benched_ids.</summary>
        public List<int> BenchedIds() => throw new NotImplementedException();
        /// <summary>:274-279.</summary>
        public List<int> ItIds() => throw new NotImplementedException();
        public bool IsIt(int pid) => throw new NotImplementedException();
        /// <summary>:282-287 crowd_ids.</summary>
        public List<int> CrowdIds() => throw new NotImplementedException();
        /// <summary>:398-400 round_count (the "rounds" setting, else 3).</summary>
        public int RoundCount() => throw new NotImplementedException();
        /// <summary>:404-405 wins_needed.</summary>
        public int WinsNeeded() => throw new NotImplementedException();
        /// <summary>:127-144 the default timeout_winners (RoundModeBase.TimeoutWinners calls this).</summary>
        public List<int> DefaultTimeoutWinners(Func<int, int> teamOf, Func<int, List<int>> teamIds) => throw new NotImplementedException();

        // ---- the machine (round_mode.gd:301-594)
        /// <summary>:307-312 server_start (minus the smoke-lab bots).</summary>
        public void Start() => throw new NotImplementedException();
        /// <summary>:317-327 on_player_left.</summary>
        public void OnPlayerLeft(int pid) => throw new NotImplementedException();
        /// <summary>:440-483 server_tick (minus labs).</summary>
        public void Tick(double dt) => throw new NotImplementedException();
        /// <summary>:558-559.</summary>
        public bool IsOver => Phase == RoundPhase.Done;
        /// <summary>:580-594 match_winners.</summary>
        public List<int> MatchWinners(Func<int, List<int>> teamIds) => throw new NotImplementedException();
        /// <summary>:597-616 results_text (extraResults = the game's extra_results()).</summary>
        public string ResultsText(List<string> extraResults, Func<int, int> teamOf) => throw new NotImplementedException();
        /// <summary>:625-634 results card hooks.</summary>
        public GdDict<int, long> ConnectedWins() => throw new NotImplementedException();
        public string ResultsUnit() => throw new NotImplementedException();
        public List<int> TeamScore() => throw new NotImplementedException();
        /// <summary>:637-656 hud(): lines + center + timer. roundLines = the game's round_lines().</summary>
        public HudData Hud(List<string> roundLines) => throw new NotImplementedException();
        /// <summary>:295-298 voice_fx part: "ghost" while out of the round in play/post, else null (caller falls back).</summary>
        public string? VoiceFx(int pid) => throw new NotImplementedException();
        /// <summary>:726-728 debug_summary.</summary>
        public string DebugSummary(int pid) => throw new NotImplementedException();
        /// <summary>:385-390 _it_order (shuffle on the global generator, then stable sort by turns; AWAY last).</summary>
        public List<int> ItOrder(List<int> ids) => throw new NotImplementedException();
    }

    /// <summary>
    /// The HUD dictionary every mode returns from hud() (mode.gd:132-133, round_mode.gd:656) and game.gd sends at 5 Hz
    /// (game.gd:397-422): {"title", "timer", "lines", "center"} plus optional mode keys ("bars", ...).
    /// Extra holds mode-specific keys as loose values until a mode's HUD is ported to typed fields.
    /// </summary>
    public sealed class HudData
    {
        public string Title = "";
        /// <summary>Seconds left; -1 = no clock.</summary>
        public double Timer = -1.0;
        public List<string> Lines = new List<string>();
        public string Center = "";
        public GdDict<string, object?> Extra = new GdDict<string, object?>();
    }
}
