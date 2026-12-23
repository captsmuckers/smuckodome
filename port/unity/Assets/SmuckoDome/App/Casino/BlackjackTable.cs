using System;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/blackjack.gd (P4-CAS-35, the table end to end over Core <see cref="BjTable"/> / <see cref="BjSeats"/>):
    /// Grandma's drop-in BLACKJACK. Six places round the +Z arc, each with its own button console on the rail: a bet keypad
    /// (10 to 250) with its LED, the presets, and PLAY / HIT / STAND / DOUBLE, lit only when legal for that place. Your first
    /// press at a console takes the place (one at a time); walking away gives it up (a hand in play stands). PLAY puts the
    /// keypad's bet on the felt; the deal comes 20 s after the first bet, or as soon as everyone at a console has bet.
    /// Fair: a place, its keypad and its hand are its player's alone (OwnerOf keeps it theirs while they step back); the
    /// hole card never leaves the server until Grandma turns it over. Messages go on the place's LED, never on the screen.
    /// The cards on the felt, the totals and the LED drawing are the client view (CAS-36, PC-ok).
    /// </summary>
    public sealed partial class BlackjackTable : CasinoTable
    {
        public const long MinBet = 10, MaxBet = 250, StartBet = 25;
        public override string Id => BjTable.Id;
        public readonly BjTable T = new BjTable();
        public readonly CasinoKeypad[] Kps = new CasinoKeypad[BjSeats.Seats];
        static readonly string[][] Acts = { new[] { "play", "PLAY" }, new[] { "hit", "HIT" }, new[] { "stand", "STAND" }, new[] { "double", "DOUBLE" } };
        static readonly Rgba[] ActCol = { new Rgba(0.35f, 0.85f, 0.3f), new Rgba(0.95f, 0.25f, 0.2f), new Rgba(1.0f, 0.72f, 0.12f), new Rgba(0.6f, 0.45f, 1.0f) };
        static readonly double[][] ActAt = { new[] { -0.08, 0.02 }, new[] { -0.215, 0.02 }, new[] { -0.08, 0.11 }, new[] { -0.215, 0.11 } };
        static readonly Rgba Felt = new Rgba(0.1f, 0.42f, 0.24f), Wood = new Rgba(0.4f, 0.22f, 0.12f), Brass = new Rgba(0.85f, 0.68f, 0.3f);
        bool _dirty = true;
        double _refresh;
        /// <summary>Labs: states sent with the hole card before it was turned over, and states sent.</summary>
        public int Leaks, SentStates;
        /// <summary>Client: the table as the server last sent it.</summary>
        public BjStateMsg? Shown;

        public BlackjackTable()
        {
            Steps = Array.Empty<long>();
            BetMin = MinBet;
            BetMax = MaxBet;
            Limit = MaxBet * 2;   // (a doubled bet)
        }

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>The table model (ThirdPartySetup.Props: "Blackjack Table" by Ravi Jangid, CC BY 4.0), stretched to
        /// TableFit (Godot x, y, z: as wide as the consoles' arc, the felt at TOP) with its straight edge TableEdge from the
        /// table's centre on Grandma's side.</summary>
        public const string TableModel = "casino/blackjack_table";
        static readonly Vec3 TableFit = new Vec3(3.6f, 0.94f, 2.35f);
        const float TableEdge = -0.92f;

        /// <summary>blackjack.gd:166-190 build + 194-210 _look (the table's plain shapes) + 140-162 _console per place.</summary>
        public override void Build()
        {
            var c = L.At(BjSeats.Bj);
            Bld.Collider(Root, new Vec3((float)BjSeats.BjR * 2f, 0.9f, (float)BjSeats.BjR * 1.2f), c + new Vec3(0, 0.45f, -0.1f));
            // the table: the half-moon model (Assets/ThirdParty, casino/blackjack_table) when installed, its straight edge
            // behind Grandma's cards and its curve out to just inside the consoles, the felt just under the cards; else the
            // plain shapes (the collider above either way)
            if (Bld.Model(Root, TableModel, c + new Vec3(0, 0, TableEdge + TableFit.Z * 0.5f), TableFit, 0.0, true) == null)
            {
                Bld.Cyl(Root, BjSeats.BjR, 0.08, c + new Vec3(0, 0.88f, 0), Felt, default, false);
                Bld.Cyl(Root, BjSeats.BjR + 0.08, 0.06, c + new Vec3(0, 0.84f, 0), Wood, default, false);
                Bld.Box(Root, new Vec3((float)BjSeats.BjR * 1.6f, 0.8f, 0.5f), c + new Vec3(0, 0.4f, -0.2f), new Rgba(0.32f, 0.2f, 0.12f), default, false);
            }
            for (int i = 0; i < BjSeats.Seats; i++)
                Console(i);
            if (Bld.Draws)
            {
                // blackjack.gd:182-195: each hand's total lies on the felt by its cards, read from that place
                for (int i = 0; i <= BjSeats.Seats; i++)
                {
                    var tp = BjSeats.TotalPos(i);
                    var l = Bld.LabelText(Root, "", tp, 30, new Rgba(1, 1, 1), false, 0.0028, 8, null, 0.0, false);
                    if (l == null)
                        continue;
                    var o = (tp - c) * new Vec3(1, 0, 1);
                    var outv = i < BjSeats.Seats && o.Length() > 0.001f ? Vec3.Normalize(o) : new Vec3(0, 0, 1);
                    l.transform.localRotation = WorldText.Facing(Vector3.up, (-outv).ToUnity());   // (lying flat, the text's bottom toward the player)
                    l.name = "Total" + i;
                    TotalTexts[i] = l;
                }
            }
            T.Settle = (tid, pid, stake, pay, save) => Casino.Settle(tid, (int)pid, stake, pay, save);
            T.PlayerName = pid => Casino.PlayerOf((int)pid) is IPlayer p ? p.PName : null;
        }

        void Console(int i)
        {
            var f = BjSeats.ConFrame(i);
            var n = f.N;
            var d = f.D;
            var right = f.Right;
            Bld.Collider(Root, new Vec3(0.34f, 0.85f, 0.34f), f.C + f.Out * 0.05f - new Vec3(0, 0.6f, 0), -BjSeats.Ang(i) * 180.0 / Math.PI);
            var kp = new CasinoKeypad(Btn, this, "s" + i + ".", MinBet, MaxBet, StartBet);
            Kps[i] = kp;
            kp.BuildKeys(Root, BjSeats.OnCon(f, -0.1, 0.32), right, d, n, 0.06f, 0.068f);
            kp.BuildPresets(Root, BjSeats.OnCon(f, -0.1, 0.085), right, d, n, 0.055f, 0.068f);
            kp.BuildLed(Root, BjSeats.OnCon(f, -0.11, -0.15) + n * 0.001f, -d, n, 0.25f, 0.085f);   // (blackjack.gd:154)
            for (int k = 0; k < Acts.Length; k++)
                Btn.Add(this, "s" + i + "." + Acts[k][0], Root, WorldButtonPose.Face(BjSeats.OnCon(f, ActAt[k][1], ActAt[k][0]), n, -d), new ButtonOptions
                {
                    Glyph = Acts[k][1], Label = Acts[k][1] + " BUTTON", Color = ActCol[k], Size = new Vec3(0.12f, 0.045f, 0.075f),
                    GlyphH = Acts[k][1].Length > 4 ? 0.03 : 0.04,
                });
            new KitBuilder(Root).Desk(f.C, n, d, 0.7f, 0.33f, thick: 0.04f).Done();
            Bld.Box(Root, new Vec3(0.12f, 0.9f, 0.12f), f.C - new Vec3(0, 0.55f, 0), new Rgba(0.3f, 0.18f, 0.1f), new Vec3(0, (float)(-BjSeats.Ang(i) * 180.0 / Math.PI), 0), false);
        }

        public override void ServerStart()
        {
            T.Rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));   // (blackjack.gd:215: a random seed)
            T.Shoe = BlackjackRules.NewShoe(T.Rng);
        }

        // ------------------------------------------------------------------ betting (server)

        public override bool BettingOpen() => T.BettingOpen();

        /// <summary>blackjack.gd:233-235 in_range: at your own place's console.</summary>
        public override bool InRange(IPlayer p)
        {
            int i = T.SeatOf(p.PeerId);
            return i >= 0 && Vec3.Distance(p.Position, BjSeats.ConFrame(i).C) <= CasinoButtons.Reach + 0.5;
        }

        public override bool Legal(string kind) => T.Legal(kind);

        public override void OnBet(int pid, string kind, long amount)
        {
            T.OnBet(pid, kind, amount);
            Casino.Game.Sfx("cs_chips", L.At(BjSeats.Bj + new Vec3(0, 1, 0)), 0.8, kind == "bet" ? 1.0 : 0.95);
            _dirty = true;
        }

        public override long OwnerOf(string place) => T.OwnerOf(place);
        public override bool ButtonEnabled(int pid, string bid) => T.ButtonEnabled(pid, bid);

        /// <summary>blackjack.gd:315-349 on_button.</summary>
        public override void OnButton(int pid, string bid)
        {
            var (i, key) = BjTable.Split(bid);
            if (i < 0 || i >= BjSeats.Seats)
                return;
            var kp = Kps[i];
            if (T.Claims.Get(i, 0) != pid)
            {
                T.Claim(i, pid);
                _dirty = true;
            }
            if (kp.Handles(bid))
            {
                kp.K.OnKey(pid, bid, Chips(pid));
                return;
            }
            switch (key)
            {
                case "play":
                    if (!kp.K.Ok(pid, Chips(pid)))
                    {
                        long v = kp.K.Value(pid);
                        kp.Flash(pid, v > Chips(pid) && v >= MinBet ? "NOT ENOUGH CHIPS" : GdFormat.F("BET %d-%d", MinBet, MaxBet));
                        if (v > Chips(pid))
                            Casino.PityCheck(pid);
                        return;
                    }
                    if (Casino.TryBet(pid, Id, "bet", kp.K.Value(pid)) == "balance")
                    {
                        kp.Flash(pid, "NOT ENOUGH CHIPS");
                        Casino.PityCheck(pid);
                    }
                    kp.K.Used(pid);
                    break;
                case "hit":
                {
                    var h = T.Hands[i];
                    h.Cards.Add(T.Card());
                    h.T = BjTable.Turn;
                    if (BlackjackRules.Points(h.Cards) >= 21)
                    {
                        h.Done = true;
                        if (BlackjackRules.IsBust(h.Cards))
                            T.St.Busts += 1;
                    }
                    _dirty = true;
                    break;
                }
                case "stand":
                    T.Hands[i].Done = true;
                    _dirty = true;
                    break;
                case "double":
                    if (Casino.TryBet(pid, Id, "double", T.Hands[i].Bet) != "")
                        kp.Flash(pid, "NOT ENOUGH CHIPS");
                    break;
            }
        }

        IPlayer? PlayerAt(int i) => Casino.PlayerOf((int)T.Claims.Get(i, 0));

        /// <summary>blackjack.gd:371-418 tick.</summary>
        public override void Tick(double dt)
        {
            foreach (var i in T.Claims.Keys())
            {
                var p = PlayerAt(i);
                if (p == null || !Casino.IsInside(p) || Vec3.Distance(p.Position, BjSeats.ConFrame(i).C) > CasinoButtons.Reach + 0.5)
                {
                    T.Unclaim(i);
                    _dirty = true;
                }
            }
            switch (T.Phase)
            {
                case "bets":
                    if (T.Timer >= 0.0)
                    {
                        T.Timer -= dt;
                        if (T.Timer <= 0.0)
                        {
                            T.Deal();
                            _dirty = true;
                        }
                    }
                    break;
                case "play":
                {
                    bool allDone = true;
                    foreach (var kv in T.Hands)
                    {
                        var h = kv.Value;
                        if (h.Done)
                            continue;
                        h.T -= dt;
                        if (h.T <= 0.0)
                        {
                            h.Done = true;   // the clock ran out: stand
                            _dirty = true;
                        }
                        else
                            allDone = false;
                    }
                    if (allDone)
                    {
                        T.Phase = "dealer";
                        T.Timer = BjTable.DealGap;
                        _dirty = true;
                    }
                    break;
                }
                case "dealer":
                    T.Timer -= dt;
                    if (T.Timer <= 0.0)
                    {
                        T.Timer = BjTable.DealGap;
                        if (BlackjackRules.DealerHits(T.Dealer) && T.AnyoneLive())
                        {
                            T.Dealer.Add(T.Card());
                            _dirty = true;
                        }
                        else
                        {
                            T.Pay();
                            _dirty = true;
                        }
                    }
                    break;
                case "show":
                    T.Timer -= dt;
                    if (T.Timer <= 0.0)
                    {
                        T.Phase = "bets";
                        T.Timer = -1.0;
                        T.Hands.Clear();
                        T.Dealer.Clear();
                        _dirty = true;
                    }
                    break;
            }
            _refresh -= dt;
            if (_dirty || _refresh <= 0.0)
            {
                _dirty = false;
                _refresh = 3.0;   // (a slow refresh; joiners get OnJoin)
                Send();
            }
        }

        public override bool OnGone(int pid)
        {
            bool r = T.OnGone(pid);
            _dirty = true;
            return r;
        }

        public override void Teardown() => T.Hands.Clear();

        /// <summary>blackjack.gd:490-495 _send.</summary>
        void Send()
        {
            var s = T.State();
            SentStates++;
            if (!(T.Phase == "dealer" || T.Phase == "show") && s.Dealer.Count > 1 && s.Dealer[1] != -1)
                Leaks++;
            Casino.ToLoaded(new BjStateWire { S = s }, Delivery.Reliable);
        }

        /// <summary>blackjack.gd:715-726 focus_xf: at your place (after your first press at its console, while you're still
        /// in reach) the camera is at your eyes over the console: your cards and Grandma's across the felt, the buttons
        /// under you. A vantage: turned once, then yours to look round.</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            var lpn = Btn.LastPress;
            if (!Btn.Engaged(Id) || lpn == null)
                return null;
            string bid = lpn.Value.Bid;
            int dot = bid.IndexOf('.');
            if (dot < 2 || !int.TryParse(bid.Substring(1, dot - 1), out int i) || i < 0 || i >= BjSeats.Seats)
                return null;
            var c = L.At(BjSeats.Bj);
            double a = BjSeats.Ang(i);
            var outw = new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a));
            var pos = c + outw * 2.75f + new Vec3(0, 2.0f, 0);
            var look = c + outw * 1.0f + new Vec3(0, (float)BjSeats.Top, 0);
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(look - pos), Look = true, Key = i.ToString() };
        }

        public override void OnJoin(int pid) => Casino.ToPeer(pid, new BjStateWire { S = T.State() }, Delivery.Reliable);

        /// <summary>Client: the table's state (blackjack.gd _c_state; the cards are drawn by the view card).</summary>
    }
}
