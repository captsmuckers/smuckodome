using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Settings;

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
        public void Write(NetWriter w) { w.Bool(Open); w.String(State); w.String(Mode); w.Double(Clock); w.Double(GoT); w.VarInt(ReadyN); w.VarInt(Humans); w.Bool(MeReady); }
        public void Read(NetReader r) { Open = r.Bool(); State = r.String(); Mode = r.String(); Clock = r.Double(); GoT = r.Double(); ReadyN = (int)r.VarInt(); Humans = (int)r.VarInt(); MeReady = r.Bool(); }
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

        public PrematchNode(GameSession s)
        {
            _s = s;
            Clock = new PrematchClock(this, Played) { Allowed = false };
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
        public bool KeepsPlan => Clock.Switching;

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
        public void EpVote(int pid) { }
        public void StartNow(string why) { }
        public void BackToScreen(string why) { }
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
                if (i.Held != 0 || i.Move.Length() > 0.3f)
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
            return false;
        }

        /// <summary>prematch.gd:696-720 _go_now (the match; practice is off): play, "GO!".</summary>
        public void GoNow(bool practice)
        {
            _s.SetState("play");
            if (!(_s.Mode is Modes.RoundModeBase rm && rm.QuietGo))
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
            if (Clock.Switching)   // a level setting's winner / the AWAY plan just loaded: straight on (no second screen)
            {
                Clock.Switching = false;
                MapsBegin("", 0);
                GoNow(Carry == 1);
                return;
            }
            Clock.Open();
            Events.Add("open");
            SendHud();
        }

        /// <summary>Server, every tick while the screen is up (game.gd:373-375).</summary>
        public void Tick(double dt)
        {
            Clock.Tick(dt);
            _hudT -= dt;
            if (_hudT <= 0.0)
            {
                _hudT = 0.2;
                SendHud();
            }
        }

        public void Ask(int pid, string what) => Clock.Ask(pid, what);

        void SendHud()
        {
            bool open = _s.State == "intro";
            foreach (int pid in R.Players.Keys())
            {
                if (pid == 1)
                    continue;
                var m = new PrematchHudMsg
                {
                    Open = open, State = _s.State, Mode = _s.ModeId, Clock = Clock.ClockLeft(), GoT = Clock.GoT,
                    ReadyN = Clock.ReadyPeople(), Humans = Clock.Humans().Count, MeReady = Clock.Ready.Has(pid),
                };
                _s.Net.ToPeer(pid, m, Delivery.Reliable);
            }
        }
    }
}
