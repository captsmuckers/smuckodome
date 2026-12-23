using System;
using System.Collections.Generic;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// blackjack.gd:86-114, 186-200, 509-712 (P4-CAS-36): the felt on every client. The cards the state says are on the
    /// table lie there: new ones slide out of Grandma's shoe (the opening deal one at a time round the table from her
    /// left, then hers; the hole card face down), a hole card that's known turns over, a growing hand re-centres, cards
    /// that left go into the discard rack (a client joining mid-hand gets them laid out, no animation). Once they've
    /// landed, each hand's total lies on the felt by its cards (busted hands dim; WIN / PUSH / LOSE at the pay-out), and
    /// every place's LED says what matters there (BET IN 25, YOUR TURN 15, WIN +50, someone's name, NEXT HAND). Buttons
    /// light only when they're legal for me. (No floating text and no rules plaque: the rules are on the Tab card.)
    /// <see cref="Totals"/> holds the totals' text (labs); <see cref="TotalTexts"/> draws them where something draws.
    /// </summary>
    public sealed partial class BlackjackTable
    {
        public const double DealEvery = 0.2, Step = 0.115, StepD = 0.17;
        static readonly Vec3 ShoeAt = new Vec3(0.85f, 0, -0.95f), DiscardAt = new Vec3(-0.85f, 0, -0.95f);
        /// <summary>"s&lt;seat&gt;_&lt;k&gt;" / "d&lt;k&gt;" -&gt; the card on the felt (client).</summary>
        public readonly Dictionary<string, Card> Cards = new Dictionary<string, Card>();
        /// <summary>Each hand's total (6 seats, then Grandma's): text and colour.</summary>
        public readonly (string Text, Rgba Col)[] Totals = new (string, Rgba)[BjSeats.Seats + 1];
        /// <summary>The totals lying on the felt (null where nothing draws).</summary>
        public readonly SmuckoDome.Game.World.WorldText?[] TotalTexts = new SmuckoDome.Game.World.WorldText?[BjSeats.Seats + 1];
        bool _synced;
        double _labelT = -1.0;

        static Pose Flat(Vec3 o, Vec3 dirGd)
        {
            var f = dirGd.ToUnity();
            return new Pose(o.ToUnity(), Quaternion.LookRotation(f, Vector3.up));
        }

        static Vec3 RotY(Vec3 v, double deg)
        {
            double a = deg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
            return new Vec3((float)(v.X * c + v.Z * s), v.Y, (float)(-v.X * s + v.Z * c));
        }

        /// <summary>blackjack.gd:86-97 card_xf: card k of n in hand i (i = SEATS: Grandma's): flat, top toward Grandma,
        /// readable from the chair. Unity space.</summary>
        public static Pose CardPose(int i, int k, int n)
        {
            Vec3 o, dir;
            double w = Step;
            if (i >= BjSeats.Seats)
            {
                o = L.At(BjSeats.Bj + new Vec3(0, (float)BjSeats.Top, -0.68f));
                dir = new Vec3(0, 0, -1);
                w = StepD;
            }
            else
            {
                o = BjSeats.Spot(i);
                var to = L.At(BjSeats.Bj) - o;
                to.Y = 0;
                dir = Vec3.Normalize(to);
                if (OnModel)
                    return OverRail(i, k, n, dir);
            }
            var x = Vec3.Normalize(Vec3.Cross(Vec3.UnitY, -dir));   // (Godot Basis.looking_at: z = -dir, x = up x z)
            var p = o + x * (float)((k - (n - 1) * 0.5) * w) + new Vec3(0, 0.002f + 0.003f * k, 0);
            return Flat(p, dir);
        }

        /// <summary>The table model is what's drawn here (Models.Load: null without the pack, on a server and in the tests): the cards lie as its rail
        /// asks. Without it they lie flat on the plain table, where Godot had them.</summary>
        static bool OnModel => SmuckoDome.Game.World.Models.Load(TableModel) != null;

        /// <summary>CardPose, and where that's my own hand a little higher: long hands side by side touch, and then mine lies on top on my
        /// screen.</summary>
        public static Pose HandPose(int i, int k, int n, bool mine)
        {
            var at = CardPose(i, k, n);
            if (mine && i < BjSeats.Seats && OnModel)
                at.position += Vector3.up * 0.018f;
            return at;
        }

        /// <summary>How far out from the table's middle the near edge of place i's cards lies: past the model's padded rail, short of what my desk
        /// hides from my seat.</summary>
        static readonly float[] NearEdge = { 1.375f, 1.285f, 1.235f, 1.235f, 1.285f, 1.375f };

        /// <summary>Card k of n at place i on the table model (2026-12-23: the places' cards lay under its rail, which hid their middle). They lean on
        /// the rail, their far edge up on it and their near edge down on the wood, tipped towards the player; a longer hand lies closer
        /// together (every corner still shows its rank and suit), so that it hardly reaches the neighbours'.</summary>
        static Pose OverRail(int i, int k, int n, Vec3 dir)
        {
            const float nearY = 0.918f, farY = 0.953f;   // (over the rail's 0.938 all the way: measured on the model for every place, up to 6 cards)
            var x = Vec3.Normalize(Vec3.Cross(Vec3.UnitY, -dir));
            float tip = MathF.Asin((farY - nearY) / Card.H), step = Math.Min((float)Step, Math.Max(0.064f, 0.21f / Math.Max(1, n - 1)));
            var up = dir * MathF.Cos(tip) + new Vec3(0, MathF.Sin(tip), 0);   // (along the card, to its top)
            var p = L.At(BjSeats.Bj) - dir * NearEdge[i] + new Vec3(0, nearY + 0.003f * k, 0) + up * (Card.H * 0.5f) + x * ((k - (n - 1) * 0.5f) * step);
            var face = Vec3.UnitY * MathF.Cos(tip) - dir * MathF.Sin(tip);
            return new Pose(p.ToUnity(), Quaternion.LookRotation(up.ToUnity(), face.ToUnity()));
        }

        /// <summary>blackjack.gd:100-101 shoe_xf.</summary>
        public static Pose ShoePose() => Flat(L.At(BjSeats.Bj + ShoeAt) + new Vec3(0, (float)BjSeats.Top + 0.15f, 0), RotY(new Vec3(0, 0, -1), -20));

        /// <summary>blackjack.gd:104-105 discard_xf.</summary>
        public static Pose DiscardPose(int k) => Flat(L.At(BjSeats.Bj + DiscardAt) + new Vec3(0, (float)BjSeats.Top + 0.09f + 0.002f * k, 0), RotY(new Vec3(0, 0, -1), 20));

        /// <summary>blackjack.gd:513-518 _c_state (client): the felt follows the state.</summary>
        public void OnState(BjStateMsg s)
        {
            Shown = s;
            if (!Casino.Game.Roster.Dedicated && Root != null)
            {
                SyncCards();
                StakesLook();
            }
        }

        /// <summary>blackjack.gd:531-544 _wanted: key -&gt; (hand, k, n, face).</summary>
        Dictionary<string, (int Hand, int K, int N, int Face)> Wanted()
        {
            var want = new Dictionary<string, (int, int, int, int)>();
            var s = Shown!;
            for (int k = 0; k < s.Dealer.Count; k++)
                want["d" + k] = (BjSeats.Seats, k, s.Dealer.Count, s.Dealer[k]);
            for (int i = 0; i < s.Seats.Count; i++)
            {
                var cards = s.Seats[i].Cards;
                for (int k = 0; k < cards.Count; k++)
                    want["s" + i + "_" + k] = (i, k, cards.Count, cards[k]);
            }
            return want;
        }

        /// <summary>blackjack.gd:548-586 _sync_cards.</summary>
        void SyncCards()
        {
            var want = Wanted();
            var gone = new List<string>();
            foreach (var key in Cards.Keys)
                if (!want.ContainsKey(key))
                    gone.Add(key);
            gone.Sort(string.CompareOrdinal);
            for (int j = 0; j < gone.Count; j++)
            {
                var old = Cards[gone[j]];
                Cards.Remove(gone[j]);
                if (old != null)
                {
                    old.Dim(false);
                    old.Sweep(DiscardPose(j % 8), 0.04f * j);
                }
            }
            var fresh = new List<(int K, int Hand, string Key)>();
            foreach (var kv in want)
            {
                var w = kv.Value;
                if (Cards.TryGetValue(kv.Key, out var c) && c != null)
                {
                    c.SlideTo(HandPose(w.Hand, w.K, w.N, Mine(w.Hand)));
                    if (w.Face >= 0 && w.Face != c.Face)
                        c.Flip(w.Face, c.Busy ? Card.Slide : 0f);
                }
                else
                    fresh.Add((w.K, w.Hand, kv.Key));
            }
            fresh.Sort((a, b) => a.K != b.K ? a.K.CompareTo(b.K) : a.Hand != b.Hand ? a.Hand.CompareTo(b.Hand) : string.CompareOrdinal(a.Key, b.Key));   // by round, then seat (Grandma's last)
            float wait = 0f;
            foreach (var f in fresh)
            {
                var w = want[f.Key];
                var c = Card.Make(Root, "Card_" + f.Key);
                Cards[f.Key] = c;
                var at = HandPose(w.Hand, w.K, w.N, Mine(w.Hand));
                if (!_synced)
                    c.Place(at, w.Face);
                else if (w.Hand == BjSeats.Seats && w.K == 1 && fresh.Count > 1)
                {
                    c.Deal(ShoePose(), at, -1, wait);   // the hole card goes down face down, even when she turns it at once
                    if (w.Face >= 0)
                    {
                        c.Flip(w.Face, wait + Card.Slide + 0.5f);
                        wait += 0.5f;
                    }
                    wait += (float)DealEvery;
                }
                else
                {
                    c.Deal(ShoePose(), at, w.Face, wait);
                    wait += (float)DealEvery;
                }
            }
            _synced = true;
            _labelT = wait + (fresh.Count > 0 ? Card.Slide : 0f);
            Leds();
        }

        /// <summary>blackjack.gd:589-596 _process (client): the labels once the cards they describe have landed.</summary>
        public override void ClientTick(double dt)
        {
            if (_labelT >= 0.0)
            {
                _labelT -= dt;
                if (_labelT < 0.0)
                    LabelHands();
            }
        }

        static BjSeatRow EmptyRow => new BjSeatRow("", new List<int>(), 0, 0, false);
        BjSeatRow Row(int i) => Shown != null && i < Shown.Seats.Count ? Shown.Seats[i] : EmptyRow;
        int MeId => Casino.Game.Net.MyId;
        bool Mine(int hand) => hand < BjSeats.Seats && Row(hand).Pid == MeId;

        /// <summary>blackjack.gd:600-648 _label_hands: the totals on the felt ("14", "soft 17", BLACKJACK!, BUST; then WIN /
        /// PUSH / LOSE at the pay-out), busted hands dim, Grandma's "Grandma: 10 + ?".</summary>
        void LabelHands()
        {
            if (Shown == null)
                return;
            string ph = Shown.Ph;
            var d = Shown.Dealer;
            for (int i = 0; i < BjSeats.Seats; i++)
            {
                var row = Row(i);
                var cards = row.Cards;
                long bet = row.Bet;
                string txt = "";
                var col = new Rgba(1, 1, 1);
                if (cards.Count > 0)
                {
                    txt = BlackjackRules.Describe(cards);
                    if (BlackjackRules.IsBust(cards))
                        col = new Rgba(1, 0.35f, 0.3f);
                    else if (BlackjackRules.IsBlackjack(cards))
                    {
                        txt = "BLACKJACK!";
                        col = new Rgba(1, 0.85f, 0.25f);
                    }
                    if (ph == "show" && d.Count > 0 && !d.Contains(-1))
                    {
                        long pay = BlackjackRules.Payout(cards, false, (int)bet, d);
                        txt += pay > bet ? "  WIN" : pay == bet ? "  PUSH" : "  LOSE";
                        if (pay > bet)
                            col = new Rgba(0.5f, 1, 0.5f);
                    }
                }
                else if (bet > 0)
                {
                    txt = bet + " chips";
                    col = new Rgba(1, 0.9f, 0.6f);
                }
                else if (row.Name != "" && ph == "bets")
                {
                    txt = row.Name;   // (someone's at this place, no bet yet)
                    col = new Rgba(0.8f, 0.8f, 0.8f);
                }
                Totals[i] = (txt, col);
                for (int k = 0; k < cards.Count; k++)
                    if (Cards.TryGetValue("s" + i + "_" + k, out var c) && c != null)
                        c.Dim(BlackjackRules.IsBust(cards));
            }
            if (d.Count == 0)
                Totals[BjSeats.Seats] = ("", new Rgba(1, 0.95f, 0.8f));
            else if (d.Contains(-1))
                Totals[BjSeats.Seats] = ("Countess: " + BlackjackRules.Describe(new List<int> { d[0] }) + " + ?", new Rgba(1, 0.95f, 0.8f));
            else
                Totals[BjSeats.Seats] = ("Countess: " + (BlackjackRules.IsBlackjack(d) ? "BLACKJACK!" : BlackjackRules.Describe(d)),
                    BlackjackRules.IsBust(d) ? new Rgba(1, 0.35f, 0.3f) : new Rgba(1, 0.95f, 0.8f));
            for (int i = 0; i < TotalTexts.Length; i++)
                if (TotalTexts[i] is SmuckoDome.Game.World.WorldText tt)
                {
                    tt.Text = Totals[i].Text ?? "";
                    tt.Color = Totals[i].Col.ToUnity();
                }
            Leds();
        }

        /// <summary>blackjack.gd:660-690 _leds: each place's LED on this client.</summary>
        void Leds()
        {
            if (Shown == null)
                return;
            string ph = Shown.Ph;
            var d = Shown.Dealer;
            for (int i = 0; i < Math.Min(BjSeats.Seats, Kps.Length); i++)
            {
                var kp = Kps[i];
                if (kp == null)
                    continue;
                var row = Row(i);
                long who = row.Pid;
                var cards = row.Cards;
                long bet = row.Bet;
                string txt = "";
                var col = new Rgba(1, 0.85f, 0.3f);
                if (who != 0 && who != MeId)
                {
                    txt = row.Name.ToUpperInvariant();
                    if (txt.Length > 10)
                        txt = txt.Substring(0, 10);
                    col = new Rgba(1, 0.6f, 0.3f);
                }
                else if (cards.Count == 0)
                {
                    if (bet > 0)
                        txt = "BET IN " + ChipsRules.Fmt(bet);
                    else if (ph != "bets")
                    {
                        txt = "NEXT HAND";
                        col = new Rgba(0.6f, 0.6f, 0.6f);
                    }
                }
                else if (ph == "play" && !row.Done)
                    txt = who == MeId ? "YOUR TURN " + BlackjackRules.Points(cards) : BlackjackRules.Describe(cards);
                else if (ph == "show" && d.Count > 0 && !d.Contains(-1))
                {
                    long pay = BlackjackRules.Payout(cards, false, (int)bet, d);
                    txt = pay > bet ? "WIN +" + ChipsRules.Fmt(pay - bet) : pay == bet ? "PUSH" : "LOSE";
                    col = pay > bet ? new Rgba(0.5f, 1, 0.45f) : pay == bet ? new Rgba(1, 0.9f, 0.5f) : new Rgba(1, 0.4f, 0.35f);
                }
                else
                    txt = BlackjackRules.IsBust(cards) ? "BUST" : BlackjackRules.Describe(cards).ToUpperInvariant();
                kp.Status = txt;
                kp.StatusCol = col;
                kp.Redraw(Casino.Me.Chips);
            }
        }

        /// <summary>blackjack.gd:693-712 button_lit (client): lit = legal for me at that place now.</summary>
        public override bool ButtonLit(string bid)
        {
            int dot = bid.IndexOf('.');
            if (dot < 2 || bid[0] != 's' || !int.TryParse(bid.Substring(1, dot - 1), out int i) || i < 0 || i >= BjSeats.Seats)
                return false;
            var row = Row(i);
            long who = row.Pid;
            if (who != 0 && who != MeId)
                return false;
            string ph = Shown?.Ph ?? "bets";
            var cards = row.Cards;
            switch (bid.Substring(dot + 1))
            {
                case "play":
                    return ph == "bets" && row.Bet == 0;
                case "hit":
                case "stand":
                    return ph == "play" && who == MeId && cards.Count > 0 && !row.Done;
                case "double":
                    return ph == "play" && who == MeId && cards.Count > 0 && !row.Done && BlackjackRules.CanDouble(cards);
            }
            return true;
        }
    }
}
