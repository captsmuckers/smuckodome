using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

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
        /// <summary>mode.gd:623-631 team_of(pid) (assigns a balanced team to a newcomer: it writes mode.teams).
        /// The machine calls it from end_round, timeout_winners, results_text and _round_result_text.</summary>
        int TeamOf(int pid);
        /// <summary>mode.gd:520-525 team_ids(t): peers on team t that have a body, in mode.teams order.
        /// The machine calls it from match_winners, _wants_tie_round and timeout_winners.</summary>
        List<int> TeamIds(int t);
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

        readonly IRoundHost _host;
        readonly IRoundGame _game;
        readonly ModeScoring _scoring;
        readonly GodotGlobalRandom _rng;

        List<int> _lastWinners = new List<int>();               // :72
        List<int> _its = new List<int>();                       // :73
        readonly List<int> _wasIt = new List<int>();            // :74
        bool _sdPlayed;                                         // :81
        List<int> _sdTied = new List<int>();                    // :82
        List<int> _otTied = new List<int>();                    // :83
        readonly GdDict<int, bool> _roundIds = new GdDict<int, bool>();     // :84
        bool _rosterBuilt;                                      // :85
        readonly GdDict<int, bool> _benched = new GdDict<int, bool>();      // :86
        readonly GdDict<int, long> _helperTags = new GdDict<int, long>();   // :87

        /// <summary>rng = the global generator round_mode.gd:387 shuffles with (Array.shuffle).</summary>
        public RoundMachine(IRoundHost host, IRoundGame game, ModeScoring scoring, string format, string title, GodotGlobalRandom rng)
        {
            _host = host;
            _game = game;
            _scoring = scoring;
            Format = format;
            Title = title;
            _rng = rng;
        }

        public string Format { get; }
        public string Title { get; set; }
        public double RoundTime { get; set; } = 60.0;   // :63
        public bool QuietGo { get; set; }               // :64
        public bool CountdownFreeze { get; set; } = true; // :76
        public bool TieRound { get; set; } = true;      // :77
        /// <summary>round_mode.gd:65; settable by modes before Start (big_rick game.gd:483 boss_keg starts at round 2).</summary>
        public int RoundN { get; set; }         // :65
        /// <summary>mode.gd:66; modes write it too (hockey's goal pause stops the clock, overtime adds to it).</summary>
        public double RoundLeft { get; set; }   // :66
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
        /// <summary>:72 _last_winners: the filtered winners of the round that ended last (labs and tests read it).</summary>
        public IReadOnlyList<int> LastWinners => _lastWinners;
        /// <summary>:82 _sd_tied: who plays the sudden-death round (FFA).</summary>
        public IReadOnlyList<int> SdTied => _sdTied;

        static string PhaseName(RoundPhase p)
        {
            switch (p)
            {
                case RoundPhase.Countdown: return "countdown";
                case RoundPhase.Play: return "play";
                case RoundPhase.Post: return "post";
                default: return "done";
            }
        }

        bool IsFfa => Format == MatchFormat.FreeForAll;
        bool IsTeams => Format == MatchFormat.Teams;
        bool IsOneVsAll => Format == MatchFormat.OneVsAll;

        // ------------------------------------------------------------------ helpers for games (round_mode.gd:199-298)

        /// <summary>:202-223 end_round. Does nothing outside the play phase.</summary>
        /// <summary>A game's end_round override, the part before super.end_round (e.g. driveway_avalanche game.gd:589-598
        /// counts side wins from the unfiltered winners). Called for every end, including the machine's own clock end.</summary>
        public Action<List<int>> BeforeEndRound;
        /// <summary>A game's end_round override, the part after super.end_round (lab bookkeeping, game.gd:599).</summary>
        public Action<List<int>> AfterEndRound;
        /// <summary>A game's _pick_its override that skips super (labs fixing the IT): return the ITs, or null for the
        /// default pick. Skipping super also skips the IT-turn count, as in Godot.</summary>
        public Func<List<int>> PickItsInstead;
        /// <summary>A game's _pick_its override, the part after super._pick_its: gets the picked ITs, returns the ITs.</summary>
        public Func<List<int>, List<int>> PickItsAfter;
        /// <summary>A game's _match_decided override (round_mode.gd:548; games/floor_is_lava/game.gd:1506: always true).</summary>
        public Func<bool>? MatchDecidedInstead;
        /// <summary>The current ITs (round_mode.gd _its), for games and labs.</summary>
        public List<int> Its => _its;

        public void EndRound(List<int> winners)
        {
            if (Phase != RoundPhase.Play)
                return;
            if (BeforeEndRound != null)
            {
                BeforeEndRound(winners);
                if (Phase != RoundPhase.Play)
                    return;
            }
            EndRoundBase(winners);
            AfterEndRound?.Invoke(winners);
        }

        void EndRoundBase(List<int> winners)
        {
            winners = winners.FindAll(pid => Live(pid) && InRound(pid));
            _lastWinners = winners;
            bool oneVAll = IsOneVsAll;
            bool itWon = oneVAll && winners.Count > 0 && IsIt(winners[0]);
            foreach (int pid in winners)
                RoundWins[pid] = RoundWins.Get(pid, 0L) + (oneVAll && IsIt(pid) ? ItWinPoints : 1);
            if (itWon)
            {
                foreach (var kv in _helperTags)
                {
                    int pid = kv.Key;
                    if (!winners.Contains(pid) && !IsIt(pid) && Live(pid))
                        RoundWins[pid] = RoundWins.Get(pid, 0L) + HelperPoints;
                }
            }
            if (IsTeams && winners.Count > 0)
                TeamWins[_host.TeamOf(winners[0])] += 1;
            Overtime = false;
            _host.Announce(RoundResultText(), true);
            Phase = RoundPhase.Post;
            PhaseT = Post;
        }

        /// <summary>:226-228 add_points (also bumps MatchPoints).</summary>
        public void AddPoints(int pid, double n)
        {
            RoundPoints[pid] = RoundPoints.Get(pid, 0.0) + n;
            ModeScoring.Bump(MatchPoints, pid, n);   // (MVP tie-break, mode.gd match_pay)
        }

        /// <summary>:241-242 credit_helper.</summary>
        public void CreditHelper(int pid) => _helperTags[pid] = _helperTags.Get(pid, 0L) + 1;

        /// <summary>:246-247 in_round.</summary>
        public bool InRound(int pid)
            => !_rosterBuilt || _roundIds.Has(pid) || (!SuddenDeath && (Phase == RoundPhase.Countdown || !Joins(pid)));

        /// <summary>:252-253 _joins: people (Net.players) get benched when they join mid-round; bots a game spawns
        /// itself play at once. (The labs' _lab_joiners stand-ins are people in the roster here.)</summary>
        bool Joins(int pid) => _host.InRoster(pid);

        /// <summary>:257-262 everyone (in this round).</summary>
        public List<int> Everyone()
        {
            var output = new List<int>();
            foreach (int pid in _host.PeersWithBodies())
            {
                if (InRound(pid))
                    output.Add(pid);
            }
            return output;
        }

        /// <summary>:266-267 benched_ids.</summary>
        public List<int> BenchedIds() => _benched.Keys();

        /// <summary>:270-271 _live.</summary>
        bool Live(int pid) => _host.HasBody(pid);

        /// <summary>:274-275. Returns the machine's own list, as GDScript returns the array itself (copy it before
        /// changing it, as the labs do with duplicate()).</summary>
        public List<int> ItIds() => _its;
        /// <summary>:278-279.</summary>
        public bool IsIt(int pid) => _its.Contains(pid);

        /// <summary>:282-287 crowd_ids.</summary>
        public List<int> CrowdIds()
        {
            var output = new List<int>();
            foreach (int pid in Everyone())
            {
                if (!_its.Contains(pid))
                    output.Add(pid);
            }
            return output;
        }

        /// <summary>:398-400 round_count (the "rounds" setting, else 3).</summary>
        public int RoundCount()
        {
            object? v = _host.Setting("rounds");
            return v != null ? (int)Math.Max(GdVar.Int(v), 1L) : Rounds;
        }

        /// <summary>:404-405 wins_needed.</summary>
        public int WinsNeeded() => RoundCount() / 2 + 1;

        /// <summary>:127-144 the default timeout_winners (RoundModeBase.TimeoutWinners calls this).</summary>
        public List<int> DefaultTimeoutWinners()
        {
            if (IsOneVsAll)
                return CrowdIds();   // the IT has to *win*; surviving the clock is the crowd's win
            if (RoundPoints.IsEmpty)
                return new List<int>();
            double best = double.NegativeInfinity;
            foreach (var kv in RoundPoints)
                best = Math.Max(best, kv.Value);
            if (IsTeams)
            {
                var tp = new double[] { 0.0, 0.0 };
                foreach (var kv in RoundPoints)
                    tp[_host.TeamOf(kv.Key)] += kv.Value;
                if (tp[0] == tp[1])
                    return new List<int>();
                return _host.TeamIds(tp[0] > tp[1] ? 0 : 1);
            }
            var output = new List<int>();
            foreach (var kv in RoundPoints)
            {
                int pid = kv.Key;
                if (kv.Value == best && best > 0 && InRound(pid) && Live(pid))
                    output.Add(pid);
            }
            return output;
        }

        // ------------------------------------------------------------------ the machine (round_mode.gd:301-594)

        /// <summary>:307-312 server_start (minus the smoke-lab bots).</summary>
        public void Start()
        {
            if (_host.ShortRounds)
                RoundTime = Math.Min(RoundTime, 12.0);
            NextRound();
        }

        /// <summary>:317-327 on_player_left. (_its keeps them: games check who's present themselves.)</summary>
        public void OnPlayerLeft(int pid)
        {
            RoundPoints.Remove(pid);
            RoundWins.Remove(pid);
            _roundIds.Remove(pid);
            _benched.Remove(pid);
            _helperTags.Remove(pid);
            _sdTied.Remove(pid);
            _otTied.Remove(pid);
            _lastWinners.Remove(pid);
            _game.RecomputeTarget();
        }

        /// <summary>:330-365 _next_round (minus the round labs).</summary>
        void NextRound()
        {
            RoundN += 1;
            RoundPoints.Clear();
            _helperTags.Clear();
            _lastWinners = new List<int>();
            Overtime = false;
            // Who plays: everyone here (a sudden-death round: only the tied players, FFA).
            _roundIds.Clear();
            _rosterBuilt = true;
            foreach (int pid in _host.PeersWithBodies())
            {
                if (!(SuddenDeath && IsFfa) || _sdTied.Contains(pid))
                    _roundIds[pid] = true;
            }
            foreach (var kv in _benched)
            {
                if (_host.HasBody(kv.Key))
                    _host.SetBenched(kv.Key, false);
            }
            _benched.Clear();
            if (IsOneVsAll && !SuddenDeath)
                PickIts();
            _host.RespawnAllForRound();
            _game.SetupRound(RoundN);
            RoundLeft = RoundTime * (SuddenDeath ? SuddenDeathTime : 1.0);
            Phase = RoundPhase.Countdown;
            PhaseT = Countdown;
            BenchTick();
            if (SuddenDeath)
                _host.Announce("SUDDEN DEATH" + (IsFfa ? "   " + Names(_sdTied) : ""), true);
            else
                _host.Announce(_game.RoundBanner() + (_its.Count > 0 ? "   IT: " + Names(_its) : ""), true);
        }

        /// <summary>:368-369 _it_key: the roster name (a rejoin keeps the count), else "#pid".</summary>
        string ItKey(int pid) => _host.InRoster(pid) ? _host.NameOf(pid) : GdFormat.F("#%d", (long)pid);

        /// <summary>:374-381 _pick_its: fewest turns as IT this session first, random among equals; AWAY people last.
        /// (Public for the labs' "one IT from 7" check, which calls it directly.)</summary>
        public void PickIts()
        {
            var instead = PickItsInstead?.Invoke();
            if (instead != null)
            {
                _its = new List<int>(instead);
                return;
            }
            PickItsBase();
            if (PickItsAfter != null)
                _its = new List<int>(PickItsAfter(new List<int>(_its)));
        }

        void PickItsBase()
        {
            var ids = ItOrder(Everyone());
            int want = ids.Count >= TwoItsFrom ? 2 : 1;
            _its = ids.GetRange(0, Math.Min(want, ids.Count));
            _wasIt.AddRange(_its);
            foreach (int pid in _its)
            {
                string k = ItKey(pid);
                ItTurns[k] = ItTurns.Get(k, 0L) + 1;
            }
        }

        /// <summary>:385-390 _it_order (shuffle on the global generator, then stable sort by turns; AWAY last).
        /// Godot sorts 17+ ids with introsort, which is not stable: with that many players and equal ranks the order
        /// can differ from Godot (GdSort note); 16 or fewer match exactly.</summary>
        public List<int> ItOrder(List<int> ids)
        {
            ids = new List<int>(ids);
            _rng.Shuffle(ids);
            bool fair = GdFormat.Str(_host.Setting("it")) != "random";
            GdSort.Custom(ids, (a, b) => ItRank(a, fair) < ItRank(b, fair));
            return ids;
        }

        /// <summary>:393-394 _it_rank.</summary>
        long ItRank(int pid, bool fair) => (fair ? ItTurns.Get(ItKey(pid), 0L) : 0L) + (_host.IsAway(pid) ? 1000 : 0);

        /// <summary>:422-437 _bench_tick: bench anyone here who isn't in the round (joined mid-round); freeze for the countdown.</summary>
        void BenchTick()
        {
            bool fz = Phase == RoundPhase.Countdown;
            foreach (int pid in _host.PeersWithBodies())
            {
                _host.SetFrozen(pid, fz && _game.FreezeInCountdown(pid));
                if (_benched.Has(pid) && InRound(pid))
                {
                    _benched.Remove(pid);   // (a game that runs its own _next_round: the countdown lets them back in)
                    _host.SetBenched(pid, false);
                }
                else if (!InRound(pid) && !_benched.Has(pid))
                {
                    _benched[pid] = true;
                    _host.SetBenched(pid, true);
                }
            }
        }

        /// <summary>:440-483 server_tick (minus bots and labs).</summary>
        public void Tick(double dt)
        {
            PhaseT -= dt;
            switch (Phase)
            {
                case RoundPhase.Countdown:
                    if (PhaseT <= 0.0)
                    {
                        Phase = RoundPhase.Play;
                        if (!SuddenDeath)
                        {
                            _rosterBuilt = true;
                            foreach (int pid in _host.PeersWithBodies())
                                _roundIds[pid] = true;   // whoever joined during the countdown plays
                        }
                        if (!QuietGo)
                            _host.Announce("GO!", true);
                    }
                    break;
                case RoundPhase.Play:
                    if (!Overtime)
                        RoundLeft -= dt;
                    if (!LabQuiet)
                        _game.RoundTick(dt);
                    if (Phase == RoundPhase.Play)
                    {
                        if (Overtime)
                            OvertimeTick(dt);
                        else if (RoundLeft <= 0.0)
                        {
                            RoundLeft = 0.0;
                            Timeout();
                        }
                    }
                    break;
                case RoundPhase.Post:
                    if (PhaseT <= 0.0)
                    {
                        if (MatchDecided())
                        {
                            if (Practicing)
                                PracticeAgain();   // (practice: the match "win" starts it over, scripts/prematch.gd)
                            else if (WantsTieRound())
                                StartSuddenDeath();
                            else
                                Phase = RoundPhase.Done;
                        }
                        else
                            NextRound();
                    }
                    break;
            }
            BenchTick();
        }

        /// <summary>:487-499 _timeout: the clock ran out. FFA with 2+ winners: the game's overtime phase or overtime_pick.</summary>
        void Timeout()
        {
            var w = _game.TimeoutWinners();
            w = w.FindAll(pid => Live(pid) && InRound(pid));
            if (!IsFfa || w.Count < 2)
            {
                EndRound(w);
                return;
            }
            _otTied = w;   // (the same list overtime_begin gets, as in GDScript)
            if (_game.OvertimeBegin(w))
            {
                Overtime = true;
                OvertimeT = 0.0;
                _host.Announce("OVERTIME", true);
            }
            else
                EndRound(_game.OvertimePick(w));
        }

        /// <summary>:502-509 _overtime_tick.</summary>
        void OvertimeTick(double dt)
        {
            OvertimeT += dt;
            var alive = _game.AliveIds();
            var left = _otTied.FindAll(pid => alive.Contains(pid) && Live(pid));
            if (left.Count == 1)
                EndRound(left);
            else if (left.Count == 0 || OvertimeT >= OvertimeMax)
                EndRound(_game.OvertimePick(left.Count == 0 ? _otTied : left));
        }

        /// <summary>:513-520 _wants_tie_round: after the last round, a tie that should be played off?</summary>
        bool WantsTieRound()
        {
            if (!TieRound || _sdPlayed)
                return false;
            if (IsFfa)
                return TiedForFirst().Count >= 2;
            if (IsTeams)
                return MatchWinners().Count == 0 && _host.TeamIds(0).Count > 0 && _host.TeamIds(1).Count > 0;
            return false;
        }

        /// <summary>:524-528 _tied_for_first: who shares the lead (nobody won a round: everyone playing).</summary>
        List<int> TiedForFirst()
        {
            var w = MatchWinners();
            if (w.Count == 0 && ConnectedWins().IsEmpty)
                w = _host.PeersWithBodies();
            return w;
        }

        /// <summary>:531-537 _start_sudden_death.</summary>
        void StartSuddenDeath()
        {
            _sdPlayed = true;
            SuddenDeath = true;
            _sdTied = IsFfa ? TiedForFirst() : new List<int>();
            NextRound();
        }

        /// <summary>:540-545 _connected_wins (also the results card's ranking: results_rank, :625-626).</summary>
        public GdDict<int, long> ConnectedWins()
        {
            var d = new GdDict<int, long>();
            foreach (var kv in RoundWins)
            {
                if (Live(kv.Key))
                    d[kv.Key] = kv.Value;
            }
            return d;
        }

        /// <summary>:548-555 _match_decided.</summary>
        bool MatchDecided()
        {
            if (MatchDecidedInstead != null)
                return MatchDecidedInstead();   // (a game's own _match_decided: Floor Is Lava's one climb is the match)
            if (RoundN >= RoundCount())
                return true;
            if (IsOneVsAll)
                return false;   // everyone gets a turn at being IT
            if (IsTeams)
                return Math.Max(TeamWins[0], TeamWins[1]) >= WinsNeeded();
            if (RoundWins.IsEmpty)
                return false;
            long best = long.MinValue;
            foreach (var kv in RoundWins)
                best = Math.Max(best, kv.Value);
            return best >= WinsNeeded();
        }

        /// <summary>:558-559.</summary>
        public bool IsOver => Phase == RoundPhase.Done;

        /// <summary>:564-573 _practice_again: a decided match starts over at round 1 (no sudden death, scores cleared).</summary>
        void PracticeAgain()
        {
            RoundN = 0;
            RoundWins.Clear();
            TeamWins[0] = 0;
            TeamWins[1] = 0;
            MatchPoints.Clear();
            SuddenDeath = false;
            _sdPlayed = false;
            _sdTied = new List<int>();
            _game.PracticeReset();
            NextRound();
        }

        /// <summary>:580-594 match_winners.</summary>
        /// <summary>A game's match_winners override, the part after super.match_winners: gets the default winners,
        /// returns the winners (yard_sale game.gd:918-929 breaks a rounds tie by the most banked). Used everywhere the
        /// machine asks for the match winners (tie rounds, results, pay).</summary>
        public Func<List<int>, List<int>> MatchWinnersAfter;

        public List<int> MatchWinners()
        {
            var w = MatchWinnersBase();
            return MatchWinnersAfter != null ? new List<int>(MatchWinnersAfter(new List<int>(w))) : w;
        }

        List<int> MatchWinnersBase()
        {
            if (IsTeams)
            {
                if (TeamWins[0] == TeamWins[1])
                    return new List<int>();
                return _host.TeamIds(TeamWins[0] > TeamWins[1] ? 0 : 1);
            }
            var wins = ConnectedWins();
            if (wins.IsEmpty)
            {
                // Nobody won a round, not even the sudden-death round: the tied players share it.
                return SuddenDeath ? _sdTied.FindAll(pid => Live(pid)) : new List<int>();
            }
            long best = long.MinValue;
            foreach (var kv in wins)
                best = Math.Max(best, kv.Value);
            var output = new List<int>();
            foreach (var kv in wins)
            {
                if (kv.Value == best)
                    output.Add(kv.Key);
            }
            return output;
        }

        /// <summary>:597-616 results_text (extraResults = the game's extra_results()). Notes "&lt;Title&gt; winner" for
        /// every match winner (call it once per match, as game.gd does).</summary>
        public string ResultsText(List<string> extraResults)
        {
            var w = MatchWinners();
            var lines = new List<string>();
            if (IsTeams)
            {
                lines.Add(w.Count > 0
                    ? GdFormat.F("%s WINS  %d - %d", TeamRules.TeamNames[_host.TeamOf(w[0])],
                        (long)Math.Max(TeamWins[0], TeamWins[1]), (long)Math.Min(TeamWins[0], TeamWins[1]))
                    : GdFormat.F("DRAW  %d - %d", (long)TeamWins[0], (long)TeamWins[1]));
            }
            else if (w.Count == 0)
                lines.Add("Nobody won. Impressive.");
            else
            {
                long n = RoundWins.Get(w[0], 0L);
                string unit = IsOneVsAll ? "point" : "round";
                lines.Add(GdFormat.F("WINNER: %s  (%d %s%s)", Names(w), n, unit, n == 1 ? "" : "s"));
            }
            _scoring.NoteAll(w, GdFormat.F("%s winner", GdStrings.Capitalize(Title)));
            if (!IsTeams && ConnectedWins().Count > 1)
            {
                lines.Add("");
                lines.AddRange(_scoring.Ranking(ConnectedWins(), "%d"));
            }
            var extra = extraResults;
            if (extra.Count > 0)
            {
                lines.Add("");
                lines.AddRange(extra);
            }
            return string.Join("\n", lines);
        }

        /// <summary>:629-630 results_unit.</summary>
        public string ResultsUnit() => IsOneVsAll ? "PTS" : "ROUNDS";

        /// <summary>:633-634 team_score: [RED, BLUE] rounds in Teams, else [].</summary>
        public List<int> TeamScore() => IsTeams ? new List<int> { TeamWins[0], TeamWins[1] } : new List<int>();

        /// <summary>:637-656 hud(): lines + center + timer. roundLines = the game's round_lines().</summary>
        public HudData Hud(List<string> roundLines)
        {
            var lines = new List<string>
            {
                SuddenDeath ? "SUDDEN DEATH" : GdFormat.F("ROUND %d of %d", (long)Math.Max(RoundN, 1), (long)RoundCount()),
            };
            if (IsTeams)
                lines.Add(GdFormat.F("RED %d   BLUE %d", (long)TeamWins[0], (long)TeamWins[1]));
            else if (!ConnectedWins().IsEmpty)
            {
                var parts = new List<string>();
                var wins = ConnectedWins();
                foreach (var kv in wins)
                    parts.Add(GdFormat.F("%s %d", _host.NameOf(kv.Key), kv.Value));
                lines.Add((IsOneVsAll ? "Points: " : "Rounds: ") + string.Join("  ", parts));
            }
            if (_its.Count > 0)
                lines.Add("IT: " + Names(_its));
            lines.AddRange(roundLines);
            string center = "";
            if (Phase == RoundPhase.Countdown)
                center = GdFormat.F("%s  ·  %d", SuddenDeath ? "SUDDEN DEATH" : GdFormat.F("ROUND %d", (long)RoundN), GdMath.CeilI(PhaseT));
            else if (Overtime)
                center = "OVERTIME";
            // (post phase: the result is already the big announcement; repeating it here showed it twice)
            return new HudData { Title = Title, Timer = Phase == RoundPhase.Play ? RoundLeft : -1.0, Lines = lines, Center = center };
        }

        /// <summary>:295-298 voice_fx part: "ghost" while out of the round in play/post, else null (caller falls back).</summary>
        public string? VoiceFx(int pid)
        {
            if ((Phase == RoundPhase.Play || Phase == RoundPhase.Post) && Everyone().Contains(pid) && !_game.AliveIds().Contains(pid))
                return "ghost";
            return null;
        }

        /// <summary>:726-728 debug_summary.</summary>
        public string DebugSummary(int pid)
            => GdFormat.F("round %d/%d, phase %s, %.1f s left, round points %s, it %s", (long)RoundN, (long)RoundCount(),
                PhaseName(Phase), RoundLeft, RoundPoints.Has(pid) ? GdFormat.Str(RoundPoints[pid]) : "0",
                IsIt(pid) ? "true" : "false");

        /// <summary>A game's _round_result_text override (e.g. big_rick game.gd:540): returns the round-end announcement,
        /// or null for the default text.</summary>
        public Func<string?>? RoundResultTextInstead;

        /// <summary>:659-668 _round_result_text.</summary>
        string RoundResultText()
        {
            var own = RoundResultTextInstead?.Invoke();
            if (own != null)
                return own;
            if (SuddenDeath && _lastWinners.Count > 0 && !IsTeams)
                return GdFormat.F("SUDDEN DEATH: %s", Names(_lastWinners));
            if (_lastWinners.Count == 0)
                return GdFormat.F("Round %d: nobody wins", (long)RoundN);
            if (IsTeams)
                return GdFormat.F("Round %d: %s", (long)RoundN, TeamRules.TeamNames[_host.TeamOf(_lastWinners[0])]);
            if (IsOneVsAll)
                return GdFormat.F("Round %d: %s", (long)RoundN, _its.Contains(_lastWinners[0]) ? "IT wins!" : "the crowd wins!");
            return GdFormat.F("Round %d: %s", (long)RoundN, Names(_lastWinners));
        }

        /// <summary>:671-675 _names.</summary>
        string Names(List<int> ids)
        {
            var n = new List<string>();
            foreach (int pid in ids)
                n.Add(_host.NameOf(pid));
            return string.Join(", ", n);
        }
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
