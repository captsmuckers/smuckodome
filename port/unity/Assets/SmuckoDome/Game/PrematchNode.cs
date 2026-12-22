using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Settings;
using SmuckoDome.Game.Modes;

namespace SmuckoDome.Game
{
    /// <summary>prematch.gd:373 ask(pid, what) from a client (MessageIds.PregameAsk, client -&gt; server, reliable).</summary>
    public sealed class PrematchAskMsg : INetMessage
    {
        public string What = "";
        public void Write(NetWriter w) => w.String(What);
        public void Read(NetReader r) => What = r.String();
    }

    /// <summary>The pre-match screen's state for clients (prematch.gd:909 hud(), the slice subset; MessageIds.Hud,
    /// server -&gt; clients, 5 a second while the screen is up and once when it closes).</summary>
    public sealed class PrematchHudMsg : INetMessage
    {
        public bool Open;
        public string State = "";
        public string Mode = "";
        public double Clock;
        public double GoT = -1;
        public int ReadyN, Humans;
        public bool MeReady;
        /// <summary>S-UI-10..15: prematch.gd:909-930 hud() ({"t", "ready", "people", "bots", "n", "go", "why", "most", "pin", "offer",
        /// "acting", "take", "after", "pv_used", "auto", "pv", "sug", "teams", "set"} plus "rows": each shown settings row as the
        /// screen draws it) while the screen is up; practice_hud() (:897-907) while practising; else empty.</summary>
        public GdDict<string, object?> H = new GdDict<string, object?>();
        public void Write(NetWriter w) { w.Bool(Open); w.String(State); w.String(Mode); w.Double(Clock); w.Double(GoT); w.VarInt(ReadyN); w.VarInt(Humans); w.Bool(MeReady); w.Var(ModeHudMsg.Wire(H)); }
        public void Read(NetReader r) { Open = r.Bool(); State = r.String(); Mode = r.String(); Clock = r.Double(); GoT = r.Double(); ReadyN = (int)r.VarInt(); Humans = (int)r.VarInt(); MeReady = r.Bool(); H = r.Var() as GdDict<string, object?> ?? new GdDict<string, object?>(); }
    }

    /// <summary>
    /// scripts/prematch.gd, the slice subset (PHASE2 step 10): the READY screen over Core PrematchClock. A mode load that
    /// wants it (not the yard, a mode with a META card, not --short / --no-intro, no lab but the prematch ones) opens it:
    /// the session's state is "intro" (bodies spawned, the mode not ticking) until the clock, MOST ready, everyone
    /// READY or the host's START says go; then "play" and "GO!". --bot clients are always READY.
    /// TODO-L2: the settings store and its rows (BOTS, ROUNDS, LEVEL), the map vote, practice (Allowed = false here),
    /// the AWAY team plan reload, suggestions, the screen UI.
    /// </summary>
    public sealed class PrematchNode : IPrematchHost, IPrematch
    {
        /// <summary>prematch.gd:68 static played (one per process: every screen shares it).</summary>
        public static readonly GdDict<string, string> Played = new GdDict<string, string>();

        readonly GameSession _s;
        public readonly PrematchClock Clock;
        /// <summary>P4-S-FW-07: the pre-match settings (Core SettingsStore over the build's META rows).</summary>
        public readonly SettingsStore Store;
        public readonly SettingsSchema Schema;
        public readonly List<string> Events = new List<string>();
        double _hudT;
        /// <summary>prematch.gd:111 carry: what starts after a switching reload (1 practice, 0 the match).</summary>
        public int Carry = -1;
        /// <summary>prematch.gd:112 switched_from: the level the switch replaced (labs).</summary>
        public string SwitchedFrom = "";
        /// <summary>The last switching reload's reason (labs).</summary>
        public string SwitchWhy = "";
        // ---- practice running (prematch.gd:87-100)
        /// <summary>:89 the mode's own end fired in practice: the level reloads, practice goes on.</summary>
        public bool Restarting;
        /// <summary>:90 practice restarts (labs).</summary>
        public int Restarts;
        /// <summary>:88 seconds left before the practice cap.</summary>
        public double PracticeT;
        /// <summary>:94 why BACK IN runs ("host").</summary>
        public string BackWhy = "";
        /// <summary>:95 practice is over: the level reloads and the match starts at once.</summary>
        public bool AfterPractice;
        /// <summary>:98 practice is over: the level reloads and the screen opens again.</summary>
        public bool Returning;
        /// <summary>:100 practice rounds on this screen (labs).</summary>
        public int Practices;
        readonly GdDict<int, bool> _warned = new GdDict<int, bool>();
        GdDict<string, long> _itTurns = new GdDict<string, long>();

        public PrematchNode(GameSession s)
        {
            _s = s;
            Clock = new PrematchClock(this, Played) { Allowed = s.PracticeAllowed };   // prematch.gd:115-118 (--no-practice)
            Schema = new SettingsSchema(new SessionSettingsHooks(s.Modes), MemorySettings.Process, new SessionRunInfo(s.Roster));
            Store = new SettingsStore(Schema, null);
        }

        Roster R => (Roster)_s.Roster;

        // ---- IPrematchHost
        public List<int> Roster() => R.Players.Keys();
        public bool IsBot(int pid) => R.Players.TryGetValue(pid, out var e) && e.Bot;
        public int HostId => R.HostId;
        public string PlayerName(int pid) => R.Players.TryGetValue(pid, out var e) ? e.Name : "someone";
        public void LogLine(string line) => R.LogLine(line);
        public string State => _s.State;
        public string ModeId => _s.ModeId;
        /// <summary>No settings store yet: every screen of a mode has the same settings, so a second screen of the
        /// same mode in this process is a repeat (STARTING IN 10). Never "" (that is "never played").</summary>
        public string Sig()
        {
            // prematch.gd:202-206 _sig: the settled settings as one string (never "": that is "never played")
            var parts = new List<string> { "s" };
            foreach (var kv in Store.Settled(Clock.Humans()))
                parts.Add(kv.Key + "=" + Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture));
            return string.Join(";", parts);
        }
        public void MapsBegin(string modeId, int n) { }
        public void SettingsTick(double dt, int n)
        {
            if (Store.Refit(n))
                LabEvent("refit");
            Store.Tick(dt);
        }
        public bool Votable(string rowId) => Store.Rows() is var rows && rows.Count > 0 && FindRow(rowId) is SettingRow r && r.Votable;
        public string StoreAsk(int pid, string what, bool editor, int n) => Store.Ask(pid, what, editor, n);

        SettingRow? FindRow(string id)
        {
            foreach (var r in Store.Rows())
                if (r.Id == id)
                    return r;
            return null;
        }

        /// <summary>prematch.gd:729-737 before_load(id): the settings open for the mode about to load (every server load,
        /// screen or not: mode.setting() reads them).</summary>
        public void BeforeLoad(string id)
        {
            if (id == "lobby")
                return;
            if (!(id == _s.ModeId && KeepsPlan) || Store.ModeId != id)
                Store.Open(id, R.Players.Count);
        }

        /// <summary>prematch.gd:129-130 keeps_plan: this reload keeps the teams (a practice restart / return / end, a
        /// level switch).</summary>
        public bool KeepsPlan => Restarting || Clock.Switching || Returning || AfterPractice;

        /// <summary>The mode's loaded level ("" for a mode without one).</summary>
        string CurMap() => _s.Mode?.LevelKey() ?? "";
        public void MapAsk(int pid, string what, bool host) { }
        public bool AskAnyTime(int pid, string what, bool host) => false;
        /// <summary>prematch.gd:499-516 _suggest: a guest's "set:" on a row they can't change becomes a suggestion chip on
        /// the host's panel (one per guest, 3 at most, a 10 s cooldown).</summary>
        public void Suggest(int pid, string kv)
        {
            if (Clock.SuggestCooling(pid))
                return;
            string id = GdStrings.GetSlice(kv, ":", 0);
            var r = Schema.Row(Store.ModeId, id);
            if (r == null)
                return;
            var v = Schema.Parse(Store.ModeId, r, kv.Substring(Math.Min(id.Length + 1, kv.Length)));
            if (v == null)
                return;
            Clock.Suggest(pid, id, v);
        }
        /// <summary>prematch.gd:811-820 _ep_vote: the end-practice vote (START THE MATCH; anyone, once it's called).</summary>
        public void EpVote(int pid)
        {
            if (Clock.BackT >= 0.0 || Clock.GoT >= 0.0 || IsBot(pid))
                return;
            if (Clock.EpT < 0.0)
            {
                Clock.EpT = PrematchClock.EpVote;
                Clock.EpYes.Clear();
                _s.Announce(GdFormat.F("%s wants to START THE MATCH: %s to agree", PlayerName(pid), "V / Y"), true);
                LabEvent("ep_vote");
            }
            Clock.EpYes[pid] = true;
            EpCheck();
        }

        /// <summary>prematch.gd:823-832 _ep_check: more than half of the people: MATCH IN 5.</summary>
        void EpCheck()
        {
            var hs = Clock.Humans();
            int y = 0;
            foreach (int pid in hs)
                if (Clock.EpYes.Has(pid))
                    y += 1;
            if (hs.Count > 0 && y * 2 > hs.Count)
            {
                Clock.EpT = -1.0;
                StartNow("vote");
            }
        }

        /// <summary>prematch.gd:785-794 start_now: practice ends into the match, MATCH IN 5..1 (the host's Start match,
        /// a passed vote, the cap).</summary>
        public void StartNow(string why)
        {
            if (!Clock.Practicing || Restarting || Clock.BackT >= 0.0 || Clock.GoT >= 0.0)
                return;
            Clock.GoT = PrematchClock.Countdown;
            Clock.GoWhy = why;
            Clock.EpT = -1.0;
            Clock.EpYes.Clear();
            R.LogLine(GdFormat.F("Practice: match in %d (%s)", (long)PrematchClock.Countdown, why));
            LabEvent("countdown");
        }

        /// <summary>prematch.gd:835-844 back_to_screen: the host's Back to settings, BACK IN 3..1, then the screen.</summary>
        public void BackToScreen(string why)
        {
            if (!Clock.Practicing || Clock.BackT >= 0.0 || Clock.GoT >= 0.0 || Restarting)
                return;
            Clock.BackT = PrematchClock.BackIn;
            BackWhy = why;
            Clock.EpT = -1.0;
            Clock.EpYes.Clear();
            R.LogLine(GdFormat.F("Practice: back to the pre-match (%s)", why));
            LabEvent("back_in");
        }

        /// <summary>prematch.gd:797-808 end_practice: the countdown ran out: the same level again, for real, same
        /// teams (Begin: AfterPractice).</summary>
        void EndPractice()
        {
            Clock.Practicing = false;
            Clock.GoT = -1.0;
            Clock.How = Clock.GoWhy;
            AfterPractice = true;
            Core.Modes.RoundMachine.ItTurns = _itTurns;   // (1 vs All: practice IT turns don't count)
            SetModePracticing(false);
            _s.ReplayLevel = CurMap();
            R.LogLine(GdFormat.F("Practice over (%s)", Clock.How));
            LabEvent("over");
            _s.RequestMode(_s.ModeId);
        }

        /// <summary>prematch.gd:847-855 _return_to_screen: the same level reloads with the same teams and the screen
        /// opens again (Begin: Returning).</summary>
        void ReturnToScreen()
        {
            Clock.Practicing = false;
            Clock.BackT = -1.0;
            Returning = true;
            Core.Modes.RoundMachine.ItTurns = _itTurns;
            SetModePracticing(false);
            _s.ReplayLevel = CurMap();
            _s.RequestMode(_s.ModeId);
        }

        /// <summary>prematch.gd:858-865 _check_warn: PRACTICE 1:00 / 0:10 before the cap.</summary>
        void CheckWarn()
        {
            foreach (int w in PrematchClock.Warn)
            {
                if (PracticeT <= w && !_warned.Has(w))
                {
                    _warned[w] = true;
                    if (Clock.BackT < 0.0 && Clock.GoT < 0.0 && PracticeT > w - 2.0 && PracticeT > PrematchClock.Countdown)
                    {
                        _s.Announce(GdFormat.F("PRACTICE  %d:%02d", (long)(w / 60), (long)(w % 60)), true);
                        LabEvent("warn" + w);
                    }
                }
            }
        }

        /// <summary>prematch.gd:868-882 abort_practice: back to the yard from practice (game.gd _end_early): no screen,
        /// no match.</summary>
        public void AbortPractice()
        {
            Clock.Practicing = false;
            Clock.BackT = -1.0;
            Clock.GoT = -1.0;
            Clock.EpT = -1.0;
            Returning = false;
            AfterPractice = false;
            Restarting = false;
            Core.Modes.RoundMachine.ItTurns = _itTurns;
            SetModePracticing(false);
            R.LogLine("Practice: back to the yard");
            LabEvent("yard");
        }

        /// <summary>prematch.gd:885-894 restart_practice: the mode's own end fired in practice: reload the same level,
        /// practice goes on (the clock and the teams carry over).</summary>
        void RestartPractice()
        {
            Restarting = true;
            Restarts += 1;
            _s.ReplayLevel = CurMap();
            _s.Announce("PRACTICE  AGAIN", true);
            R.LogLine("Practice: the match ended, again");
            _s.RequestMode(_s.ModeId);
        }

        /// <summary>mode.practicing (round_mode's machine reads its own copy).</summary>
        void SetModePracticing(bool on)
        {
            if (_s.Mode == null)
                return;
            _s.Mode.Practicing = on;
            if (_s.Mode is Modes.RoundModeBase rm && rm.Rounds != null)
                rm.Rounds.Practicing = on;
        }
        public void LabEvent(string what) => Events.Add(what);

        /// <summary>prematch.gd:614-656 _go, the host's part (after Core PrematchClock.Go made the AWAY list): a level
        /// setting that changed since the level loaded, or AWAY players in a game with sides or an IT, reloads the mode
        /// once (same teams, or the AWAY plan) and starts at once (Begin: switching). Else _go_now. (The map vote: TODO-L2.)</summary>
        public void Go(bool practice)
        {
            string level = "", why = "";
            string lc = Store.LevelChanged(Clock.Humans());
            if (lc != "")   // a level setting (BOTS...) changed since the level loaded: reload with it
            {
                level = CurMap();
                why = lc + " changed";
            }
            if (!practice && !Clock.Away.IsEmpty && RoleGame() && _s.Mode != null)
            {
                var plan = PlanWithAway();   // balance the people who are here; the AWAY ones go last
                if (!SamePlan(plan, _s.Mode.TeamPlan) || why != "")
                {
                    _s.Mode.TeamPlan = plan;
                    if (why == "")
                    {
                        level = CurMap();
                        why = "AWAY players";
                    }
                }
            }
            if (why != "")   // reload once (same teams, or the AWAY plan), then start at once (Begin: switching)
            {
                Clock.Switching = true;
                Carry = practice ? 1 : 0;
                SwitchedFrom = CurMap();
                SwitchWhy = why;
                _s.ReplayLevel = level;
                R.LogLine(GdFormat.F("Pre-match: the level reloads (%s)", why));
                Events.Add("switch");
                _s.RequestMode(_s.ModeId);
                return;
            }
            GoNow(practice);
        }

        static bool SamePlan(GdDict<int, int> a, GdDict<int, int> b)
        {
            if (a.Count != b.Count)
                return false;
            foreach (var kv in a)
                if (!b.TryGetValue(kv.Key, out int t) || t != kv.Value)
                    return false;
            return true;
        }

        /// <summary>prematch.gd:659-664 _role_game: a game with sides or an IT (team balance and roles care who is here).</summary>
        public bool RoleGame()
        {
            string ty = _s.Modes.MetaOf(_s.ModeId)?.Type ?? "";
            return ty.Contains("Teams") || ty == "Crews" || ty == "1 vs All";
        }

        /// <summary>prematch.gd:667-679 _plan_with_away: teams for the people who are here (scripts/teams.gd plan_peers),
        /// then the AWAY ones one by one on the smaller side.</summary>
        public GdDict<int, int> PlanWithAway()
        {
            var here = new GdDict<int, string>();
            foreach (var kv in R.Players)
                if (!Clock.Away.Has(kv.Key))
                    here[kv.Key] = kv.Value.Name;
            var plan = _s.TeamsPlanner.PlanPeers(here, _s.Rng);
            foreach (int pid in Clock.Away.Keys())
            {
                var n = new int[2];
                foreach (var kv in plan)
                    n[Math.Clamp(kv.Value, 0, 1)] += 1;
                plan[pid] = n[0] <= n[1] ? 0 : 1;
            }
            return plan;
        }

        /// <summary>prematch.gd:687-693 _away_tick (every play tick): an AWAY person is back on their first input.</summary>
        public void AwayTick()
        {
            foreach (int pid in Clock.Away.Keys())
            {
                if (!_s.Inputs.TryGetValue(pid, out var i))
                    continue;
                if ((i.Held & ~SmuckoDome.Core.Net.Buttons.SteerHelp) != 0 || i.Move.Length() > 0.3f)
                {
                    Clock.Away.Remove(pid);
                    R.LogLine(GdFormat.F("%s is back (was AWAY)", PlayerName(pid)));
                    LabEvent("away_back");
                }
            }
        }

        /// <summary>prematch.gd:747-783 practice_tick, every play tick after the mode's: AWAY people coming back. True
        /// while practice runs (the caller doesn't end the match on the mode's own win).</summary>
        public bool PracticeTick(double dt)
        {
            if (!Clock.Away.IsEmpty)
                AwayTick();
            if (!Clock.Practicing)
                return false;
            if (Restarting || Returning || AfterPractice)
                return true;
            PracticeT -= dt;
            _hudT -= dt;
            if (_hudT <= 0.0)
            {
                _hudT = 0.2;
                SendHud();   // (game.gd:407-408: the practice badge rides the HUD)
            }
            var roster = Roster();
            foreach (int pid in Clock.EpYes.Keys())
                if (!roster.Contains(pid))
                    Clock.EpYes.Remove(pid);
            if (Clock.EpT >= 0.0)
            {
                Clock.EpT -= dt;
                EpCheck();
                if (Clock.EpT < 0.0 && Clock.BackT < 0.0)
                {
                    Clock.EpYes.Clear();
                    _s.Announce("Not enough votes: practice goes on");
                    LabEvent("ep_fail");
                }
            }
            CheckWarn();
            if (Clock.BackT >= 0.0)
            {
                Clock.BackT -= dt;
                if (Clock.BackT <= 0.0)
                    ReturnToScreen();
                return true;
            }
            if (Clock.GoT >= 0.0)
            {
                Clock.GoT -= dt;
                if (Clock.GoT <= 0.0)
                    EndPractice();
                return true;
            }
            if (PracticeT <= PrematchClock.Countdown)
            {
                StartNow("time");
                return true;
            }
            if (_s.Mode != null && _s.Mode.IsOver())
                RestartPractice();
            return true;
        }

        /// <summary>prematch.gd:696-720 _go_now (the match; practice is off): play, "GO!".</summary>
        public void GoNow(bool practice)
        {
            _s.SetState("play");
            if (practice && Clock.Allowed)
            {
                Clock.Practicing = true;
                Practices += 1;
                PracticeT = _s.Mode != null ? _s.Mode.PracticeTime() : 300.0;
                Clock.BackT = -1.0;
                BackWhy = "";
                Clock.EpT = -1.0;
                Clock.EpYes.Clear();
                Restarts = 0;
                Clock.Ready.Clear();
                _warned.Clear();
                _itTurns = Core.Modes.RoundMachine.ItTurns.Duplicate();
                SetModePracticing(true);
                _s.Announce("PRACTICE!", true);
                R.LogLine(GdFormat.F("Practice starts (%s)", Clock.PracWhy));
                Events.Add("practice");
                SendHud();
                return;
            }
            Clock.Practicing = false;
            if (!(_s.Mode is Modes.RoundModeBase rm && rm.QuietGo) && !(_s.Mode?.StartsItself ?? false))
                _s.Announce("GO!", true);
            R.LogLine(GdFormat.F("Round starts (%s)", Clock.How));
            Events.Add("go");
            SendHud();
        }

        // ---- IPrematch
        /// <summary>prematch.gd:739-745 value(id): what the group settled on.</summary>
        public object? Value(string id) => Store.Value(id, Clock.Humans());
        public bool IsAway(int pid) => Clock.IsAway(pid);
        public bool Practicing => Clock.Practicing;
        public string StoreModeId => Store.ModeId;

        /// <summary>prematch.gd:133-166 begin(): a switching reload starts at once; else a fresh screen.</summary>
        public void Begin()
        {
            _s.SetState("intro");
            if (Restarting)   // practice restart (the mode's own end fired): practice goes on, nothing else changes
            {
                Restarting = false;
                _s.SetState("play");
                SetModePracticing(true);
                LabEvent("restart");
                return;
            }
            if (Clock.Switching)   // a level setting's winner / the AWAY plan just loaded: straight on (no second screen)
            {
                Clock.Switching = false;
                MapsBegin("", 0);
                GoNow(Carry == 1);
                return;
            }
            if (AfterPractice)   // practice ended into the match: the same level again, for real, at once
            {
                AfterPractice = false;
                Clock.PostPractice = true;
                Clock.Practicing = false;
                Clock.Ready.Clear();
                Clock.Away.Clear();
                MapsBegin("", 0);
                Clock.GoT = -1.0;
                Played[_s.ModeId] = Sig();
                GoNow(false);
                return;
            }
            if (Returning)   // Back to settings from practice: the same screen again, same settings, nobody ready
            {
                Returning = false;
                Clock.PostPractice = true;
                Clock.Open();
                Events.Add("open");
                LabEvent("back");
                SendHud();
                return;
            }
            Clock.PostPractice = false;
            Practices = 0;
            Clock.Open();
            Events.Add("open");
            SendHud();
        }

        /// <summary>Server, every tick while the screen is up (game.gd:373-375).</summary>
        public void Tick(double dt)
        {
            // prematch_sentai_4 race: a practice vote called during a running MATCH IN (ready / time / auto) must
            // settle before that countdown starts the match. Clock.Tick handles the vote before the countdown, so
            // the vote's time runs out on this tick when the countdown's does (a pass: PRACTICE IN instead).
            if (Clock.GoT >= 0.0 && Clock.GoT - dt <= 0.0 && Clock.PvT >= 0.0 && Clock.PvLast == "" && Clock.PracInT < 0.0)
            {
                Clock.PvT = Math.Min(Clock.PvT, dt * 0.5);
                LabEvent("pv_race");
            }
            Clock.Tick(dt);
            _hudT -= dt;
            if (_hudT <= 0.0)
            {
                _hudT = 0.2;
                SendHud();
            }
        }

        public void Ask(int pid, string what) => Clock.Ask(pid, what);

        static List<object?> Ids(IEnumerable<int> pids)
        {
            var o = new List<object?>();
            foreach (int p in pids) o.Add((long)p);
            return o;
        }

        static long Ceil(double t) => t >= 0.0 ? (long)Math.Ceiling(t) : -1;

        /// <summary>prematch.gd:909-930 hud(), plus "rows" (the shown settings rows: id, label, the value's label, help,
        /// votable; a Godot client read them from its own copy of the schema).</summary>
        public GdDict<string, object?> HudDict()
        {
            var hs = Clock.Humans();
            var bots = new List<int>();
            foreach (int pid in Roster())
                if (IsBot(pid)) bots.Add(pid);
            var h = new GdDict<string, object?>
            {
                ["t"] = (long)Math.Max(0, Math.Ceiling(Clock.ClockLeft())), ["ready"] = Ids(Clock.Ready.Keys()), ["people"] = Ids(hs), ["bots"] = Ids(bots),
                ["n"] = (long)hs.Count, ["go"] = Ceil(Clock.GoT), ["why"] = Clock.GoWhy, ["most"] = Clock.MostOn, ["pin"] = Ceil(Clock.PracInT),
                ["offer"] = Clock.Allowed, ["acting"] = (long)Clock.ActingHost, ["take"] = Ids(Clock.Take.Keys()), ["after"] = Clock.PostPractice,
                ["pv_used"] = Clock.PvUsed, ["auto"] = Clock.Auto,
            };
            if (Clock.PvT >= 0.0)
                h["pv"] = new GdDict<string, object?> { ["by"] = (long)Clock.PvBy, ["yes"] = Ids(Clock.PvYes.Keys()), ["no"] = Ids(Clock.PvNo.Keys()), ["t"] = Ceil(Clock.PvT) };
            if (Clock.Suggestions.Count > 0)
            {
                var sg = new List<object?>();
                foreach (var x in Clock.Suggestions)
                    sg.Add(new GdDict<string, object?> { ["pid"] = (long)x.Pid, ["row"] = x.Row, ["value"] = x.Value });
                h["sug"] = sg;
            }
            var m = _s.Mode;
            if (m != null && m.TeamPlan.Count > 0 && _s.Modes.MetaOf(_s.ModeId) is ModeMeta meta && (meta.Type.Contains("Teams") || meta.Type == "Crews"))
            {
                var tp = new GdDict<string, object?>();
                foreach (var kv in m.TeamPlan) tp[kv.Key.ToString()] = (long)kv.Value;
                foreach (var kv in m.Teams)   // (the mode's own teams win: people who joined after the plan)
                    if (R.Players.Has(kv.Key)) tp[kv.Key.ToString()] = (long)kv.Value;
                h["teams"] = tp;
            }
            h["set"] = Store.Hud(hs, "");
            var rows = new List<object?>();
            var vals = Store.Settled(hs);
            foreach (var r in Store.Rows())
            {
                if (!SettingsSchema.Shown(r, vals))
                    continue;
                vals.TryGetValue(r.Id, out var v);
                // prematch_hud.gd:1140-1164 step_row: the neighbouring choices (a client sends "set:" / "suggest:" with them)
                var ch = Schema.Choices(_s.ModeId, r, hs.Count);
                int at = -1;
                for (int i = 0; i < ch.Count; i++)
                    if (SettingsSchema.Same(ch[i].Value, v)) at = i;
                string Txt(object? x) => x is bool bx ? (bx ? "true" : "false") : Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                rows.Add(new GdDict<string, object?>
                {
                    ["id"] = r.Id, ["label"] = r.Label, ["value"] = Schema.LabelOf(_s.ModeId, r, v), ["help"] = r.Help, ["votable"] = r.Votable,
                    ["adv"] = r.Advanced,
                    ["prev"] = ch.Count > 0 ? Txt(ch[(at - 1 + ch.Count) % ch.Count].Value) : "",
                    ["next"] = ch.Count > 0 ? Txt(ch[(at + 1) % ch.Count].Value) : "",
                });
            }
            h["rows"] = rows;
            return h;
        }

        /// <summary>prematch.gd:897-907 practice_hud.</summary>
        public GdDict<string, object?> PracticeDict()
        {
            var hs = Clock.Humans();
            long y = 0;
            foreach (int pid in hs)
                if (Clock.EpYes.Has(pid)) y++;
            var h = new GdDict<string, object?>
            {
                ["t"] = (long)Math.Max(0, Math.Ceiling(PracticeT)), ["n"] = (long)hs.Count, ["back"] = Ceil(Clock.BackT), ["go"] = Ceil(Clock.GoT),
                ["why"] = Clock.GoT >= 0.0 ? Clock.GoWhy : BackWhy,
            };
            h["ep"] = Clock.EpT >= 0.0 ? new GdDict<string, object?> { ["yes"] = Ids(Clock.EpYes.Keys()), ["y"] = y, ["t"] = Ceil(Clock.EpT) } : new GdDict<string, object?>();
            h["practice"] = true;
            return h;
        }

        /// <summary>The host's own copy of the last pre-match message (clients: GameSession.LastPrematch).</summary>
        public PrematchHudMsg? HostView;

        void SendHud()
        {
            bool open = _s.State == "intro";
            var hd = open ? HudDict() : Clock.Practicing ? PracticeDict() : new GdDict<string, object?>();
            HostView = new PrematchHudMsg
            {
                Open = open, State = _s.State, Mode = _s.ModeId, Clock = Clock.ClockLeft(), GoT = Clock.GoT,
                ReadyN = Clock.ReadyPeople(), Humans = Clock.Humans().Count, MeReady = Clock.Ready.Has(1), H = hd,
            };
            foreach (int pid in R.Players.Keys())
            {
                if (pid == 1)
                    continue;
                var m = new PrematchHudMsg
                {
                    Open = open, State = _s.State, Mode = _s.ModeId, Clock = Clock.ClockLeft(), GoT = Clock.GoT,
                    ReadyN = Clock.ReadyPeople(), Humans = Clock.Humans().Count, MeReady = Clock.Ready.Has(pid), H = hd,
                };
                _s.Net.ToPeer(pid, m, Delivery.Reliable);
            }
        }
    }
}
