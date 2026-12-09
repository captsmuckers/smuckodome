using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Modes
{
    /// <summary>
    /// What the pre-match clock needs from the running game (prematch.gd reached these through <c>Net</c>, <c>game</c>,
    /// the map vote and the settings store). The settings store (Core.Settings SettingsStore) and the map vote
    /// (Core.Settings MapVote) stay behind this interface; the clock only gets their answers.
    /// </summary>
    public interface IPrematchHost
    {
        /// <summary>Net.players.keys(): the roster in join order (spectators and a mode's own CPU bodies are not in it).</summary>
        List<int> Roster();
        /// <summary>net.gd:419 is_bot.</summary>
        bool IsBot(int pid);
        /// <summary>net.gd:306 host_id (0 = none). is_host(pid) = pid != 0 and pid == host_id.</summary>
        int HostId { get; }
        /// <summary>Net.players[pid].name (only asked for peers in the roster).</summary>
        string PlayerName(int pid);
        /// <summary>Net.log_line.</summary>
        void LogLine(string line);
        /// <summary>game._state ("intro" while the screen is up, "play" after).</summary>
        string State { get; }
        /// <summary>game.mode_id.</summary>
        string ModeId { get; }
        /// <summary>prematch.gd:198-201 _sig(): the store's settings as one string (a repeat = the same string).</summary>
        string Sig();
        /// <summary>prematch.gd:194 maps.begin(game.mode_id, roster().size()).</summary>
        void MapsBegin(string modeId, int n);
        /// <summary>prematch.gd:236-239: maps.refit(n); store.refit(n) (lab event "refit" when it changed); store.tick(dt).</summary>
        void SettingsTick(double dt, int n);
        /// <summary>prematch.gd:422: store.S.row(mode_id, row_id).get("votable", false).</summary>
        bool Votable(string rowId);
        /// <summary>prematch.gd:427 store.ask(pid, what, editor, roster().size(), cur_map()): "game", "ok" or "".</summary>
        string StoreAsk(int pid, string what, bool editor, int n);
        /// <summary>prematch.gd:416-418 maps.ask(pid, what, host, cur_map()).</summary>
        void MapAsk(int pid, string what, bool host);
        /// <summary>prematch.gd:384-402: the "map_default:" and "import:" requests (any time). True = handled.</summary>
        bool AskAnyTime(int pid, string what, bool host);
        /// <summary>prematch.gd:494-511 _suggest(pid, kv): parses the row and value with the store, then
        /// <see cref="PrematchClock.Suggest"/>.</summary>
        void Suggest(int pid, string kv);
        /// <summary>prematch.gd:404-415, while practice runs: _ep_vote(pid).</summary>
        void EpVote(int pid);
        /// <summary>prematch.gd start_now(why) (practice into the match).</summary>
        void StartNow(string why);
        /// <summary>prematch.gd back_to_screen(why).</summary>
        void BackToScreen(string why);
        /// <summary>The rest of prematch.gd:616-660 _go after the AWAY list: the map vote / level setting / AWAY team
        /// plan reload (switching) or _go_now(practice).</summary>
        void Go(bool practice);
        /// <summary>prematch.gd:965-968 _lab_event.</summary>
        void LabEvent(string what);
    }

    /// <summary>A suggestion chip on the host's panel (prematch.gd:126 suggest entries).</summary>
    public sealed class PrematchSuggestion
    {
        public int Pid;
        public string Row = "";
        public object? Value;
        public double T;
    }

    /// <summary>
    /// The pre-match screen's ready-up state machine (scripts/prematch.gd:133-300, the screen requests :382-490 and the
    /// practice vote :514-597): the soft clock, MOST ready, MATCH IN 5..1, repeats, HOLD, the host's START, the hard
    /// cap, the practice vote and PRACTICE IN 3..1, the acting host. Practice running (practice_tick and after),
    /// the HUD dictionaries and the settings store are elsewhere.
    /// </summary>
    public sealed class PrematchClock
    {
        public const double Clock = 60.0;         // prematch.gd:47 the soft clock
        public const double HardCap = 180.0;      // :48
        public const double Most = 20.0;          // :49 more than half ready: a 20 s clock
        public const double HostKeep = 30.0;      // :50
        public const double Countdown = 5.0;      // :51 MATCH IN 5..1
        public const double Repeat = 10.0;        // :52 a repeat: STARTING IN 10
        public const double Restart = 10.0;       // :53 a setting changed during a countdown
        public const double PracIn = 3.0;         // :54 PRACTICE IN 3..1
        public const double BackIn = 3.0;         // :55
        public const double PVote = 15.0;         // :56 the practice vote
        public const double EpVote = 30.0;        // :57 the end-practice vote
        public const double Afk = 45.0;           // :58
        public const double TakeOffer = 15.0;     // :59
        public const double SuggestCool = 10.0;   // :60
        public static readonly int[] Warn = { 60, 10 };   // :61

        readonly IPrematchHost _host;

        /// <summary>prematch.gd:63 t: the soft clock, seconds left.</summary>
        public double T;
        /// <summary>:64 open_t: seconds the screen has been up.</summary>
        public double OpenT;
        /// <summary>:65 most: more than half are ready (MostT runs).</summary>
        public bool MostOn;
        /// <summary>:66 most_t: the 20 s clock.</summary>
        public double MostT = -1.0;
        /// <summary>:67 auto: a repeat's STARTING IN 10.</summary>
        public bool Auto;
        /// <summary>:68 static played: mode id -> the settings it was last played with this session (shared by every
        /// screen of the process; pass the same dictionary to each clock).</summary>
        public readonly GdDict<string, string> Played;
        /// <summary>:69 away.</summary>
        public readonly GdDict<int, bool> Away = new GdDict<int, bool>();
        /// <summary>:70 ready.</summary>
        public readonly GdDict<int, bool> Ready = new GdDict<int, bool>();
        /// <summary>:71 go_t: MATCH IN seconds left (-1 = none).</summary>
        public double GoT = -1.0;
        /// <summary>:72 go_why: "ready", "host", "time", "auto".</summary>
        public string GoWhy = "";
        /// <summary>:73 how the last screen ended.</summary>
        public string How = "";
        /// <summary>:74 allowed: practice at all (--no-practice, the prematch_off lab).</summary>
        public bool Allowed = true;
        /// <summary>:76 pv_t: the practice vote's seconds left (-1 = no vote).</summary>
        public double PvT = -1.0;
        public int PvBy;
        public readonly GdDict<int, bool> PvYes = new GdDict<int, bool>();
        public readonly GdDict<int, bool> PvNo = new GdDict<int, bool>();
        /// <summary>:80 pv_used: this visit's practice vote was called.</summary>
        public bool PvUsed;
        /// <summary>:81 pv_last: "passed" / "failed".</summary>
        public string PvLast = "";
        /// <summary>:82 prac_in_t: PRACTICE IN 3..1 (-1 = none).</summary>
        public double PracInT = -1.0;
        public string PracWhy = "";
        /// <summary>:85 practicing (set by the practice side).</summary>
        public bool Practicing;
        /// <summary>:92 back_t (practice: BACK IN 3..1).</summary>
        public double BackT = -1.0;
        /// <summary>:95 ep_yes.</summary>
        public readonly GdDict<int, bool> EpYes = new GdDict<int, bool>();
        /// <summary>:96 ep_t.</summary>
        public double EpT = -1.0;
        /// <summary>:98 post_practice: this screen came after a practice round.</summary>
        public bool PostPractice;
        /// <summary>:101 acting_host (0 = none).</summary>
        public int ActingHost;
        /// <summary>:102 host_idle.</summary>
        public double HostIdle;
        /// <summary>:103 take: peer -> seconds left on their "take over settings?" offer.</summary>
        public readonly GdDict<int, double> Take = new GdDict<int, double>();
        /// <summary>:104 suggest: chips on the host's panel.</summary>
        public readonly List<PrematchSuggestion> Suggestions = new List<PrematchSuggestion>();
        readonly GdDict<int, double> _sugCool = new GdDict<int, double>();
        /// <summary>:109 switching: a level setting won, the mode is reloading on it.</summary>
        public bool Switching;

        public PrematchClock(IPrematchHost host, GdDict<string, string> played)
        {
            _host = host;
            Played = played;
        }

        bool IsHost(int pid) => pid != 0 && pid == _host.HostId;

        bool InRoster(int pid) => _host.Roster().Contains(pid);

        /// <summary>prematch.gd:166-195 _open: a fresh screen visit (the clock at 60, nobody ready but the bots, no
        /// votes); a repeat with the same settings opens on STARTING IN 10.</summary>
        public void Open()
        {
            T = Clock;
            OpenT = 0.0;
            MostOn = false;
            MostT = -1.0;
            Auto = false;
            Ready.Clear();
            Away.Clear();
            GoT = -1.0;
            GoWhy = "";
            How = "";
            PvUsed = false;
            PvT = -1.0;
            PvYes.Clear();
            PvNo.Clear();
            PracInT = -1.0;
            Practicing = false;
            BackT = -1.0;
            EpT = -1.0;
            EpYes.Clear();
            ActingHost = 0;
            HostIdle = 0.0;
            Take.Clear();
            Suggestions.Clear();
            foreach (int pid in _host.Roster())
                if (_host.IsBot(pid))
                    Ready[pid] = true;
            _host.MapsBegin(_host.ModeId, _host.Roster().Count);
            if (!PostPractice && Played.Get(_host.ModeId, "") == _host.Sig())
            {
                Auto = true;   // a repeat with the same settings: STARTING IN 10 by itself (anyone's HOLD stops it)
                StartCountdown("auto", Repeat);
            }
        }

        /// <summary>prematch.gd:204-206 clock_left: the soft clock, or the 20 s "most ready" clock if it's shorter.</summary>
        public double ClockLeft() => MostOn ? Math.Min(T, MostT) : T;

        /// <summary>prematch.gd:214-215 humans: the roster without bots.</summary>
        public List<int> Humans()
        {
            var outp = new List<int>();
            foreach (int pid in _host.Roster())
                if (!_host.IsBot(pid))
                    outp.Add(pid);
            return outp;
        }

        /// <summary>prematch.gd:218-223 ready_people.</summary>
        public int ReadyPeople()
        {
            int n = 0;
            foreach (int pid in Humans())
                if (Ready.Has(pid))
                    n += 1;
            return n;
        }

        /// <summary>prematch.gd:227-231 all_ready: every person is ready (bots never block; only bots: ready if any).</summary>
        public bool AllReady()
        {
            var hs = Humans();
            if (hs.Count == 0)
                return _host.Roster().Count != 0;
            return ReadyPeople() == hs.Count;
        }

        /// <summary>prematch.gd:234-300 tick: roster upkeep, offers and chips time out, the practice vote, PRACTICE IN,
        /// then the soft clock (it runs during a countdown too), MATCH IN, the hard cap, MOST ready, and the starts.</summary>
        public void Tick(double dt)
        {
            var roster = _host.Roster();
            foreach (int pid in roster)
                if (_host.IsBot(pid))
                    Ready[pid] = true;
            foreach (var d in new[] { Ready, PvYes, PvNo, EpYes, Away })
                foreach (int pid in d.Keys())
                    if (!roster.Contains(pid))
                        d.Remove(pid);
            foreach (int pid in Take.Keys())
                if (!roster.Contains(pid))
                    Take.Remove(pid);
            if (ActingHost != 0 && !roster.Contains(ActingHost))
                ActingHost = 0;
            _host.SettingsTick(dt, roster.Count);
            HostIdle += dt;
            foreach (int pid in Take.Keys())
            {
                Take[pid] -= dt;
                if (Take[pid] <= 0.0)
                    Take.Remove(pid);
            }
            foreach (int pid in _sugCool.Keys())
            {
                _sugCool[pid] -= dt;
                if (_sugCool[pid] <= 0.0)
                    _sugCool.Remove(pid);
            }
            foreach (var s in Suggestions.ToArray())
            {
                s.T -= dt;
                if (s.T <= 0.0)
                    Suggestions.Remove(s);
            }
            if (PvT >= 0.0)
            {
                PvT -= dt;
                if (PvT <= 0.0 && PvLast == "")
                    PvSettle();
                else
                    PvCheck();
            }
            if (_host.HostId != 0 && Ready.Has(_host.HostId))
                HostIdle = 0.0;   // (a READY host is here: nobody is offered the take-over)
            if (PracInT >= 0.0)
            {
                PracInT -= dt;
                if (PracInT <= 0.0)
                {
                    PracInT = -1.0;
                    Go(true);
                }
                return;
            }
            OpenT += dt;
            T -= dt;   // (the soft clock runs during a countdown too: toggling READY can't hold the screen)
            if (GoT >= 0.0)
            {
                ReadyUpgrade();
                GoT -= dt;
                if (GoT <= 0.0)
                {
                    GoT = -1.0;
                    Go(false);
                }
                return;
            }
            if (OpenT >= HardCap)
            {
                StartCountdown("time");   // the hard cap: nothing a guest does stops this one
                return;
            }
            int hs = Humans().Count;
            int rp = ReadyPeople();
            if (MostOn)
            {
                MostT -= dt;
                if (rp * 3 <= hs)   // (it only stops when the ready count falls to a third)
                {
                    MostOn = false;
                    MostT = -1.0;
                    _host.LabEvent("most_off");
                }
            }
            else if (hs > 1 && rp * 2 > hs && !AllReady())
            {
                MostOn = true;
                MostT = Most;
                _host.LabEvent("most");
            }
            if (AllReady())
                StartCountdown("ready");
            else if (T <= 0.0 || (MostOn && MostT <= 0.0))
                StartCountdown("time");
        }

        /// <summary>prematch.gd:303-326 _countdown: MATCH IN (secs). A running one is only upgraded (the host's START
        /// or everyone ready on a repeat); a running practice vote is settled first (the host's START fails it).</summary>
        public void StartCountdown(string why, double secs = Countdown)
        {
            if (GoT >= 0.0)
            {
                if (why == "host" || (why == "ready" && GoWhy == "auto"))
                {
                    GoWhy = why;   // (the host's START: nothing cancels it now; everyone ready on a repeat: ready)
                    How = why;
                    Auto = false;
                    GoT = Math.Min(GoT, Countdown);
                }
                return;
            }
            if (PvT >= 0.0)
            {
                if (why == "host")
                    PvFail();
                else
                {
                    PvSettle();
                    if (PracInT >= 0.0)
                        return;   // (it passed: PRACTICE IN 3..1 instead)
                }
            }
            GoT = secs;
            GoWhy = why;
            How = why;
            PvT = -1.0;
            PvYes.Clear();
            PvNo.Clear();
            _host.LogLine(GdFormat.F("Pre-match: match in %d (%s)", (long)secs, why));
            _host.LabEvent("countdown");
        }

        /// <summary>prematch.gd:331-345 _settings_changed: a game-changing setting changed. Nobody is un-readied; a
        /// running countdown stops and (if its reason still holds) starts again at 10 s; past the hard cap nothing
        /// restarts.</summary>
        public void SettingsChanged()
        {
            string why = GoT >= 0.0 ? GoWhy : "";
            Auto = false;
            if (why == "" || OpenT >= HardCap)
                return;
            GoT = -1.0;
            GoWhy = "";
            How = "";
            _host.LabEvent("cd_restart");
            if (why == "auto")
            {
                if (AllReady())
                    StartCountdown("ready", Restart);
            }
            else if (why != "ready" || AllReady())
                StartCountdown(why, Restart);
        }

        /// <summary>prematch.gd:348-354 _cancel_ready_countdown: an un-ready stops a "ready" countdown only.</summary>
        void CancelReadyCountdown()
        {
            if (GoT >= 0.0 && GoWhy == "ready")
            {
                GoT = -1.0;
                GoWhy = "";
                How = "";
                _host.LogLine("Pre-match: countdown stopped");
                _host.LabEvent("cancel");
            }
        }

        /// <summary>prematch.gd:358-359 editor: the host or the acting host may change settings.</summary>
        public bool Editor(int pid) => IsHost(pid) || (ActingHost != 0 && pid == ActingHost);

        /// <summary>prematch.gd:369-484 ask: a player's request (see the GDScript comment for the words).</summary>
        public void Ask(int pid, string what)
        {
            if (!InRoster(pid))
                return;
            bool host = IsHost(pid);
            if (what == "practice_on" || what == "practice_off")
                return;   // (the old vote-menu switch: practice only happens when asked now)
            if (what.StartsWith("map_default:", StringComparison.Ordinal) || what.StartsWith("import:", StringComparison.Ordinal))
            {
                _host.AskAnyTime(pid, what, host);
                return;
            }
            if (Practicing && _host.State == "play")
            {
                switch (what)
                {
                    case "practice_end":
                        _host.EpVote(pid);
                        break;
                    case "start":
                        if (host)
                            _host.StartNow("host");
                        else
                            _host.EpVote(pid);
                        break;
                    case "back":   // Back to settings: the host only
                        if (host)
                            _host.BackToScreen("host");
                        break;
                }
                return;
            }
            if (_host.State != "intro" || _host.ModeId == "lobby" || Switching)
                return;
            if (host)
            {
                HostIdle = 0.0;
                if (ActingHost != 0)
                {
                    ActingHost = 0;   // the real host touching anything takes it back
                    _host.LogLine("Pre-match: the host is back");
                }
            }
            if (what.StartsWith("map", StringComparison.Ordinal))
            {
                _host.MapAsk(pid, what, host);
                return;
            }
            if (what.StartsWith("set:", StringComparison.Ordinal) || what.StartsWith("lock:", StringComparison.Ordinal)
                || what.StartsWith("default:", StringComparison.Ordinal) || what == "reset")
            {
                string rowId = GdStrings.GetSlice(what, ":", 1);
                bool votable = what != "reset" ? _host.Votable(rowId) : false;
                if (!Editor(pid) && !votable)
                {
                    OfferTake(pid);
                    if (what.StartsWith("set:", StringComparison.Ordinal))
                        _host.Suggest(pid, what.Substring(4));
                }
                bool ed = what == "reset" ? host : Editor(pid);   // (RESET forgets the remembered settings: the host only)
                string res = _host.StoreAsk(pid, what, ed, _host.Roster().Count);
                if (res == "game" || res == "ok")
                {
                    if (host)   // (the host isn't racing the clock; an acting host gets no top-up)
                    {
                        T = Math.Max(T, HostKeep);
                        if (MostOn)
                            MostT = Math.Max(MostT, HostKeep);
                    }
                }
                if (res == "game")   // a game-changing change: the countdown starts again (nobody is un-readied)
                    SettingsChanged();
                return;
            }
            if (what.StartsWith("suggest:", StringComparison.Ordinal))
            {
                if (!Editor(pid))
                {
                    OfferTake(pid);
                    _host.Suggest(pid, what.Substring(8));
                }
                return;
            }
            switch (what)
            {
                case "ready":
                    if (Ready.Has(pid) && !_host.IsBot(pid))
                    {
                        Ready.Remove(pid);
                        CancelReadyCountdown();
                    }
                    else
                    {
                        Ready[pid] = true;
                        ReadyUpgrade();
                    }
                    break;
                case "ready_on":
                    Ready[pid] = true;
                    ReadyUpgrade();
                    break;
                case "hold":   // a repeat's STARTING IN 10: stop it, the normal READY flow
                    if (GoT >= 0.0 && GoWhy == "auto" && !_host.IsBot(pid))
                    {
                        GoT = -1.0;
                        GoWhy = "";
                        Auto = false;
                        T = Math.Max(T, Clock);
                        _host.LogLine(GdFormat.F("Pre-match: %s says HOLD", _host.PlayerName(pid)));
                        _host.LabEvent("hold");
                    }
                    break;
                case "unready":
                    if (!_host.IsBot(pid))
                    {
                        Ready.Remove(pid);
                        CancelReadyCountdown();
                    }
                    break;
                case "start":
                    if (host)
                    {
                        PracInT = -1.0;
                        StartCountdown("host");
                    }
                    break;
                case "practice":
                    if (!Allowed)
                        return;
                    if (host)
                        PracticeIn("host");
                    else
                        PvVote(pid, true);
                    break;
                case "practice_yes":
                    PvVote(pid, true);
                    break;
                case "practice_no":
                    PvVote(pid, false);
                    break;
                case "take_over":
                    if (Take.Has(pid) && HostIdle >= Afk && !IsHost(pid))
                    {
                        ActingHost = pid;
                        Take.Clear();
                        _host.LogLine(GdFormat.F("Pre-match: %s takes over the settings (the host is away)", _host.PlayerName(pid)));
                        _host.LabEvent("acting");
                    }
                    break;
            }
        }

        /// <summary>prematch.gd:488-490 _ready_upgrade: everyone READY during a repeat's STARTING IN 10: MATCH IN 5 now.</summary>
        void ReadyUpgrade()
        {
            if (GoT >= 0.0 && GoWhy == "auto" && AllReady())
                StartCountdown("ready");
        }

        /// <summary>prematch.gd:493-495 _offer_take.</summary>
        void OfferTake(int pid)
        {
            if (HostIdle >= Afk && ActingHost != pid && !IsHost(pid))
                Take[pid] = TakeOffer;
        }

        /// <summary>prematch.gd:504-511, the part of _suggest after the store parsed the row and value: the 10 s
        /// cooldown, one chip per player, at most 3 (the oldest goes).</summary>
        public void Suggest(int pid, string row, object? value)
        {
            if (_sugCool.Has(pid))
                return;
            _sugCool[pid] = SuggestCool;
            foreach (var s in Suggestions.ToArray())
                if (s.Pid == pid)
                    Suggestions.Remove(s);
            Suggestions.Add(new PrematchSuggestion { Pid = pid, Row = row, Value = value, T = 10.0 });
            if (Suggestions.Count > 3)
                Suggestions.RemoveAt(0);
        }

        /// <summary>prematch.gd:498-499 the cooldown check at the top of _suggest.</summary>
        public bool SuggestCooling(int pid) => _sugCool.Has(pid);

        /// <summary>prematch.gd:516-536 _pv_vote: call (one per visit, not a bot, not past the hard cap) or back the vote.</summary>
        void PvVote(int pid, bool yes)
        {
            if (PracInT >= 0.0 || GoT >= 0.0 && GoWhy == "host")
                return;
            if (PvT < 0.0)
            {
                if (!yes || PvUsed || _host.IsBot(pid) || OpenT >= HardCap)
                    return;   // (one practice vote per screen visit; the host can still call practice)
                PvUsed = true;
                PvT = PVote;
                PvBy = pid;
                PvYes.Clear();
                PvNo.Clear();
                PvLast = "";
                _host.LogLine(GdFormat.F("Pre-match: %s wants PRACTICE", _host.PlayerName(pid)));
                _host.LabEvent("pvote");
            }
            if (yes)
            {
                PvYes[pid] = true;
                PvNo.Remove(pid);
            }
            else
            {
                PvNo[pid] = true;
                PvYes.Remove(pid);
            }
            PvCheck();
        }

        /// <summary>prematch.gd:540-549 _pv_count: (yes, no, not voted yet) among the people.</summary>
        public (int Yes, int No, int Left) PvCount()
        {
            var hs = Humans();
            int y = 0;
            int no = 0;
            foreach (int pid in hs)
            {
                if (PvYes.Has(pid))
                    y += 1;
                else if (PvNo.Has(pid))
                    no += 1;
            }
            return (y, no, hs.Count - y - no);
        }

        /// <summary>prematch.gd:554-562 _pv_check: pass early on more than half of the people (at least 2 yes); settle
        /// early when everyone voted or it can't pass any more.</summary>
        void PvCheck()
        {
            if (PvT < 0.0)
                return;
            var c = PvCount();
            int n = c.Yes + c.No + c.Left;
            if (c.Yes >= 2 && c.Yes * 2 > n)
                PvPass();
            else if (c.Left == 0 || c.Yes + c.Left <= c.No || c.Yes + c.Left < 2)
                PvSettle();
        }

        /// <summary>prematch.gd:566-571 _pv_settle: a majority of the votes cast, at least 2 yes.</summary>
        void PvSettle()
        {
            var c = PvCount();
            if (c.Yes >= 2 && c.Yes > c.No)
                PvPass();
            else
                PvFail();
        }

        /// <summary>prematch.gd:574-577 _pv_pass.</summary>
        void PvPass()
        {
            PvT = -1.0;
            PvLast = "passed";
            PracticeIn("vote");
        }

        /// <summary>prematch.gd:580-586 _pv_fail.</summary>
        void PvFail()
        {
            PvT = -1.0;
            PvLast = "failed";
            PvYes.Clear();
            PvNo.Clear();
            _host.LogLine("Pre-match: the practice vote failed");
            _host.LabEvent("pvote_fail");
        }

        /// <summary>prematch.gd:590-606 _practice_in: PRACTICE IN 3..1 for everyone; clears every person's READY.</summary>
        public void PracticeIn(string why)
        {
            if (PracInT >= 0.0 || !Allowed)
                return;
            PvT = -1.0;
            PvYes.Clear();
            PvNo.Clear();
            GoT = -1.0;
            GoWhy = "";
            PracInT = PracIn;
            PracWhy = why;
            How = "practice";
            foreach (int p in Ready.Keys())
                if (!_host.IsBot(p))
                    Ready.Remove(p);
            _host.LogLine(GdFormat.F("Pre-match: practice in %d (%s)", (long)PracIn, why));
            _host.LabEvent("practice_in");
        }

        /// <summary>prematch.gd:611-660 _go, the screen's part: "time" if nothing else said; for the match, anyone not
        /// READY when the clock started it is AWAY, and the settings are remembered (repeats). The reload decision
        /// (map vote, level settings, the AWAY team plan) and the start are <see cref="IPrematchHost.Go"/>.</summary>
        public void Go(bool practice)
        {
            if (_host.State != "intro" || Switching)
                return;
            if (How == "")
                How = "time";
            if (!practice)
            {
                Away.Clear();
                if (How == "time")   // (only the clock running out leaves people behind; a repeat's or the host's start:
                {
                    foreach (int pid in Humans())   // everyone is here)
                        if (!Ready.Has(pid))
                            Away[pid] = true;
                }
                Played[_host.ModeId] = _host.Sig();
                if (!Away.IsEmpty)
                {
                    var names = new List<string>();
                    foreach (int p in Away.Keys())
                        names.Add(_host.PlayerName(p));
                    _host.LogLine(GdFormat.F("Pre-match: AWAY at the start: %s", string.Join(", ", names)));
                }
            }
            _host.Go(practice);
        }

        /// <summary>prematch.gd:678-679 is_away.</summary>
        public bool IsAway(int pid) => Away.Has(pid);
    }
}
