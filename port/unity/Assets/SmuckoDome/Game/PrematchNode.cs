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
        public void BeforeLoad(string id) => Store.Open(id, R.Players.Count);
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

        /// <summary>prematch.gd:696-720 _go_now (the match; practice is off): play, "GO!".</summary>
        public void Go(bool practice)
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

        /// <summary>prematch.gd:133-166 begin() for a fresh screen.</summary>
        public void Begin()
        {
            _s.SetState("intro");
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
