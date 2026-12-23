using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Modes;

namespace SmuckoDome.Modes.TowerWars
{
    /// <summary>
    /// What LINE TOWER WARS and TEAM LINE TOWER WARS share (P4-TW-30, the server half): the players' orders from the
    /// command card (TwReqMsg / TwReqManyMsg / TwPickMsg) with the rate limit (about 12 a second, bursts of 20;
    /// line_tower_wars.gd:3195-3207), the tell back (TwTellMsg), the lab name and the BOTS switch. Owner rules: builder
    /// races are unique per yard, there is no match clock (time_left -1; a forced end counts down), sends are on the
    /// command card (no send pads). The client half (the RTS cursor, ghost, command card, tips, race card, sfx) is the
    /// PC handoff (PHASE4 6.3 PC handoff).
    /// </summary>
    public abstract class TowerWarsModeBase : ModeBase, IRosterView
    {
        bool IRosterView.IsBotClient(int pid) => Game.Roster.IsBot(pid);

        /// <summary>net.gd:419 Net.is_bot: a --bot test client (it plays itself). Roster.IsBot is "not a peer" (a filler
        /// bot); the Tower Wars brains drive --bot clients' yards, so they need Godot's meaning.</summary>
        protected bool BotClient(long pid) => pid > 0 && Game.Roster.Players.TryGetValue((int)pid, out var e) && e.Bot;
        bool IRosterView.InRoster(int pid) => Game.Roster.Players.ContainsKey(pid);
        bool IRosterView.HasBody(int pid) => Game.PlayersByPeer.ContainsKey(pid);
        bool IRosterView.InLab => Lab != "";
        string IRosterView.NameOf(int pid) => PNameOf(pid);

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : ShowLab != "" ? ShowLab : (Game != null ? Game.Roster.Lab : "");
        /// <summary>--lab=ltw_show / tltw_show on the command line of the one that hosts: the shop window for pictures (LtwMode.Show.cs).</summary>
        static readonly string ShowLab = Array.Find(Environment.GetCommandLineArgs(), a => a == "--lab=ltw_show" || a == "--lab=tltw_show") is string s ? s.Substring(6) : "";
        protected readonly List<IDisposable> Subs = new List<IDisposable>();
        readonly GdDict<int, (double Tokens, double At)> _rate = new GdDict<int, (double, double)>();
        readonly HashSet<int> _reqSeen = new HashSet<int>();
        /// <summary>Client: the last tell (the HUD's flash line; labs).</summary>
        public string LastTell = "";
        public int TellsSeen;
        protected double Now;

        public override void Configure()
        {
            base.Configure();
            TimeLeft = -1.0;   // (no clock: last yard standing)
            Scoring = new ModeScoring(this);
            var n = Game.Net;
            TwMsgIds.RegisterShared(n);
            Subs.Add(n.OnServer<TwReqMsg>((pid, m) => SrvReq(pid, m.A, m.Arg)));
            Subs.Add(n.OnServer<TwReqManyMsg>((pid, m) => SrvReqMany(pid, m.A, (int[])m.Cells.Clone())));
            Subs.Add(n.OnServer<TwPickMsg>((pid, m) => SrvPick(pid, m.R)));
            Subs.Add(n.OnClient<TwTellMsg>(m =>
            {
                if (m.Text.StartsWith(NewsMark, StringComparison.Ordinal))
                {
                    LastNews = m.Text.Substring(1);
                    Hud1?.News(LastNews);
                    return;
                }
                LastTell = m.Text;
                TellsSeen++;
            }));
        }

        protected virtual void OnDestroy()
        {
            foreach (var s in Subs)
                s.Dispose();
            Subs.Clear();
        }

        /// <summary>bots.gd on(): the pre-match BOTS row, else the yard's BOTS box (and lab bots_off*).</summary>
        public bool BotsOn()
        {
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            if (Lab.StartsWith("bots_off", StringComparison.Ordinal))
                return false;
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        /// <summary>line_tower_wars.gd:3195-3207 the rate limit: false = "slow down".</summary>
        protected bool RateOk(int pid)
        {
            if (_reqSeen.Add(pid))
                UnityEngine.Debug.Log(Title + ": first UI request from peer " + pid);
            var rt = _rate.Get(pid, (20.0, Now));
            rt.Tokens = Math.Min(20.0, rt.Tokens + (Now - rt.At) * 12.0);
            rt.At = Now;
            if (rt.Tokens < 1.0)
            {
                _rate[pid] = rt;
                return false;
            }
            rt.Tokens -= 1.0;
            _rate[pid] = rt;
            return true;
        }

        /// <summary>_tell(pid, text): to that player alone (bots: nobody).</summary>
        public void Tell(long pid, string text)
        {
            if (pid > 0 && text != "")
                Game.Net.ToPeer((int)pid, new TwTellMsg { Text = text }, Delivery.Reliable);
        }

        const string NewsMark = "#";
        /// <summary>(labs) the last news line.</summary>
        public string LastNews = "";
        /// <summary>This window's HUD, if it has one.</summary>
        protected abstract TwHud? Hud1 { get; }

        /// <summary>Server: something everyone should know, as a small line under the clock (not across the picture). Who got in where isn't
        /// said: the list of alleys shows it (TwHud.RowLives).</summary>
        protected void News(string text)
        {
            if (!text.Contains("back door!"))
                Game.Net.ToAll(new TwTellMsg { Text = NewsMark + text }, Delivery.Reliable);
        }

        /// <summary>The server's answer to one order ("" = done, else why not; the player is told).</summary>
        public abstract string SrvReq(int pid, int a, int arg);
        public abstract string SrvReqMany(int pid, int a, int[] cells);
        public abstract string SrvPick(int pid, int r);

        /// <summary>Client: send an order (the command card / labs).</summary>
        public void Req(int a, int arg) => Game.Net.ToServer(new TwReqMsg { A = a, Arg = arg }, Delivery.Reliable);
        public void ReqMany(int a, int[] cells) => Game.Net.ToServer(new TwReqManyMsg { A = a, Cells = cells }, Delivery.Reliable);
        public void Pick(int r) => Game.Net.ToServer(new TwPickMsg { R = r }, Delivery.Reliable);
    }
}
