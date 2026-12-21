using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// casino.gd:557-616 + 780-842 (P4-CAS-19): how the casino tells you things, in the room and never as a line on the
    /// screen (the owner, 2026-11-29: "I don't like reading a random text line on my screen").
    /// - Results: every bet settled this tick (or over a table's FxBatch seconds: pachinko's balls) goes out once per
    ///   player per table to everyone with the casino; each client plays it where it happened (FxPos: the table's own
    ///   spot, else just above the button that player pressed last there, else over their head). My own win is shown in
    ///   front of my camera too when the table's spot isn't in view. Tables with OwnFx skip it; QuietPush skips pushes.
    /// - Pops: one to three words rising over a machine, the bar or a head (the daily stack's PLAY A MATCH FIRST,
    ///   GRANDMA's pity chips, LAST CALL!, 86'd!), to one player or everyone down here (CasinoPopMsg).
    /// - Callouts (a big win, a jackpot) go on the High Rollers board for HOT_TIME s, at most one every CALLOUT_GAP s
    ///   (the board itself is CAS-24's: <see cref="BoardDirty"/>).
    /// The looks are <see cref="WinFx"/> (CAS-25).
    /// </summary>
    public sealed partial class Casino
    {
        public const double CalloutGap = 10.0, HotTime = 30.0;
        public static readonly Rgba PopGold = new Rgba(1.0f, 0.86f, 0.25f), PopPink = new Rgba(1.0f, 0.55f, 0.8f),
            PopRed = new Rgba(1.0f, 0.42f, 0.35f), PopGrey = new Rgba(0.85f, 0.88f, 0.95f);

        /// <summary>(labs) [pid, text] of every pop the server sent (200 at most).</summary>
        public readonly List<(int Pid, string Text)> PopsSent = new List<(int, string)>();
        /// <summary>Client: the pops that landed here (labs).</summary>
        public readonly List<CasinoPopMsg> PopsSeen = new List<CasinoPopMsg>();
        /// <summary>The latest callout (on the High Rollers board for HOT_TIME s; kept in Core Store too).</summary>
        public string Hot = "";
        /// <summary>The board should be redrawn now (a callout came or went: CAS-24 reads and clears it).</summary>
        public bool BoardDirty;
        public int Callouts;
        double _calloutT, _hotT;
        bool _lastCall;
        readonly GdDict<string, double> _resultT = new GdDict<string, double>();

        // ------------------------------------------------------------------ results (server)

        /// <summary>casino.gd:557-573 _flush_results.</summary>
        void FlushResults()
        {
            var res = Bank.Results;   // (the bank's _results rows: CAS-06)
            if (res.Count == 0)
                return;
            foreach (var k in res.Keys())
            {
                var r = res[k];
                Tables.TryGetValue(r.Tid, out var t);
                double wait = t != null ? t.FxBatch : 0.0;
                if (_clock - _resultT.Get(k, _clock) < wait)
                    continue;
                res.Remove(k);
                _resultT.Remove(k);
                if (t != null && (t.OwnFx || (t.QuietPush && r.Stake == r.Pay)))
                    continue;
                if (r.Stake <= 0 && r.Pay <= 0)
                    continue;
                ToLoaded(new CasinoResultMsg { Tid = r.Tid, Pid = (int)r.Pid, Stake = r.Stake, Pay = r.Pay }, Delivery.Reliable);
            }
        }

        /// <summary>When a result row starts (FxBatch counts from the first bet settled into it).</summary>
        void ResultStarted(string rk)
        {
            if (!_resultT.ContainsKey(rk))
                _resultT[rk] = _clock;
        }

        /// <summary>casino.gd:833-838 result_fx: a result that wasn't a table bet (a scratcher): the same effect.</summary>
        public void ResultFx(string tid, int pid, long stake, long pay)
        {
            string rk = tid + "|" + pid;
            var rr = Bank.Results.Get(rk, null!) ?? new BankResult { Tid = tid, Pid = pid };
            rr.Stake += stake;
            rr.Pay += pay;
            Bank.Results[rk] = rr;
            ResultStarted(rk);
        }

        // ------------------------------------------------------------------ results (client)

        /// <summary>casino.gd:576-596 _c_result: mine is my LastResult (the wallet card counts it: CAS-24); everyone with
        /// the casino sees it at the table; my own win also in front of my camera when the table isn't in view.</summary>
        public void OnResult(CasinoResultMsg m)
        {
            bool mine = m.Pid == Game.Net.MyId;
            if (mine)
            {
                LastResult = new CasinoResultMsg { Tid = m.Tid, Pid = m.Pid, Stake = m.Stake, Pay = m.Pay };   // (the facade reuses m)
                LastResultAt = _cl;
            }
            if (Game.Roster.Dedicated)
                return;
            ResultsSeen++;
            var at = FxPos(m.Tid, m.Pid);
            WinFx.Play(this, at, m.Stake, m.Pay, mine);
            if (mine && m.Pay > m.Stake && Game.Rig is ICameraRig cam)
            {
                var fw = Vec3.Normalize(cam.Aim());
                var to = at - cam.CamPosition;
                if (to.Length() > 9.0f || Vec3.Dot(Vec3.Normalize(to), fw) < 0.85f)
                {
                    var right = Vec3.Cross(fw, Vec3.UnitY);
                    var up = right.LengthSquared() > 1e-6f ? Vec3.Normalize(Vec3.Cross(Vec3.Normalize(right), fw)) : Vec3.UnitY;
                    WinFx.Play(this, cam.CamPosition + fw * 1.6f - up * 0.1f, m.Stake, m.Pay, false, false);
                }
            }
        }

        /// <summary>The client clock when my last result came (the wallet card's count-up: CAS-24).</summary>
        public double LastResultAt = -1.0;
        double _cl;

        /// <summary>casino.gd:600-614 fx_pos: where a result pops up: the table's own spot (roulette's wheel...), else just
        /// above the button that player pressed last there, else over their head.</summary>
        public Vec3 FxPos(string tid, int pid)
        {
            if (Tables.TryGetValue(tid, out var t) && t.FxPos(pid) is Vec3 tp && float.IsFinite(tp.X))
                return tp;
            if (Btn.LastBy.TryGetValue(pid, out var lb) && lb.TryGetValue(tid, out var bid) && bid != "")
            {
                var b = Btn.PosOf(CasinoButtons.Key(tid, bid));
                if (float.IsFinite(b.X))
                    return b + Vec3.UnitY * 0.55f;
            }
            var p = PlayerOf(pid);
            if (p != null)
                return p.Position + Vec3.UnitY * 1.9f;
            return L.At(ArriveRoom + Vec3.UnitY * 2.0f);
        }

        // ------------------------------------------------------------------ pops

        /// <summary>casino.gd:806-812 pop: a word or two at a spot in the room, to one player (or -1: everyone down here).</summary>
        public void Pop(int pid, Vec3 at, string text, Rgba? col = null, double size = 1.0)
        {
            if (PopsSent.Count < 200)
                PopsSent.Add((pid, text));
            var m = new CasinoPopMsg { At = at, Text = text, Col = col ?? PopGold, Size = (float)size };
            if (pid == -1)
                ToLoaded(m, Delivery.Reliable);
            else
                ToPeer(pid, m, Delivery.Reliable);
        }

        /// <summary>casino.gd:815-819 pop_head: over this player's head (their own, or everyone's: 86'd!).</summary>
        public void PopHead(int pid, string text, Rgba? col = null, double size = 1.0, bool everyone = false)
        {
            var p = PlayerOf(pid);
            if (p == null)
                return;
            Pop(everyone ? -1 : pid, p.Position + Vec3.UnitY * 2.1f, text, col, size);
        }

        /// <summary>casino.gd:822-826 _c_pop.</summary>
        public void OnPop(CasinoPopMsg m)
        {
            if (Game.Roster.Dedicated)
                return;
            if (PopsSeen.Count < 200)
                PopsSeen.Add(new CasinoPopMsg { At = m.At, Text = m.Text, Col = m.Col, Size = m.Size });   // (the facade reuses m)
            WinFx.Word(this, m.At, m.Text, m.Col, m.Size);
        }

        /// <summary>casino.gd:1024-1031 _tick_last_call: the yard's vote counts down: LAST CALL! over the bar and every
        /// head down here (open bets come back at the teardown).</summary>
        void TickLastCall()
        {
            bool on = Mode.Countdown >= 0.0;
            if (on && !_lastCall)
            {
                Pop(-1, L.At(new Vec3(CasinoRoom.BarX, 3.0f, 3.0f)), "LAST CALL!", PopRed, 1.6);
                foreach (var p in InsidePlayers())
                    PopHead(p.PeerId, "LAST CALL!", PopRed, 1.2);
            }
            _lastCall = on;
        }

        // ------------------------------------------------------------------ callouts

        /// <summary>casino.gd:781-789 callout: on the High Rollers board for HOT_TIME s (at most one every CALLOUT_GAP s),
        /// no longer a line on everyone's screen.</summary>
        public void Callout(string text)
        {
            if (_calloutT > 0.0)
                return;
            _calloutT = CalloutGap;
            Hot = text;
            _hotT = HotTime;
            Store.Hot = text;
            Store.HotUntil = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0 + HotTime;
            Callouts++;
            BoardDirty = true;
        }

        /// <summary>A callout that skips the gap (the jackpot: casino._callout_t = 0.0 first).</summary>
        public void CalloutNow(string text)
        {
            _calloutT = 0.0;
            Callout(text);
        }

        /// <summary>casino.gd:897-903 (tick): the callout gap and the hot line running out.</summary>
        void TickCallouts(double dt)
        {
            _calloutT = Math.Max(0.0, _calloutT - dt);
            if (_hotT > 0.0)
            {
                _hotT -= dt;
                if (_hotT <= 0.0)
                {
                    Hot = "";
                    BoardDirty = true;
                }
            }
        }

        /// <summary>casino.gd:288: a rebuilt casino keeps the board's line for the rest of its time (Core Store outlives it).</summary>
        void RestoreHot()
        {
            double left = Store.HotUntil - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            if (Store.Hot != "" && left > 0.0)
            {
                Hot = Store.Hot;
                _hotT = left;
            }
        }

        /// <summary>The client clock (results / pops; the area's frame steps it).</summary>
        public void ClientTick(double dt)
        {
            _cl += dt;
            TickTables(dt);   // (casino.gd _throttle: far tables less often; Casino.Throttle.cs)
        }
    }
}
