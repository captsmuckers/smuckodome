using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;
using Pk = SmuckoDome.Core.Casino.PokerTable;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// poker.gd:1199-1250, 1428-1595 (P4-CAS-37, the client state; every peer with the casino): the public state and my
    /// own hole cards from the server, each place's LED line (mine: BUY IN 1,000 / WAITING FOR PLAYERS / YOUR TURN 14 ·
    /// CALL 40 / FOLDED / SITTING OUT / WIN +300; someone else's: their name, stack, THINKING, AWAY), the buttons lit only
    /// when legal for me, and the machine camera's vantage at my place. No text on the screen: it is all on the LEDs.
    /// The hand's name and the winners over the pot are drawn here (world text, DrawPlaque); the rest of the felt (cards
    /// sliding and flipping, chip piles and their bet / pot labels, the dealer button, the turn ring) is the PC card (PHASE4
    /// 6.2 PC handoff: CAS-37 view).
    /// </summary>
    public sealed partial class HoldemTable
    {
        /// <summary>Client: the public state as the server last sent it (Pk.Unpack), and my hole cards {h, i, c}.</summary>
        public GdDict<string, object?> Cs = new GdDict<string, object?>();
        public (long H, int I, List<int> C) MyHole = (-1, -1, new List<int>());
        public int StatesSeen, HolesSeen;
        double _tAt, _cl, _ledT;
        /// <summary>The name of the last showdown's hand (the plaque over the pot).</summary>
        public string Plaque => Cs.Get("r", null) is GdDict<string, object?> r && Cs.Get("ph", "") as string == "show" ? (r.Get("name", "") as string ?? "") : "";

        /// <summary>The drawn plaque over the pot and the winners' line under it (null where nothing draws).</summary>
        SmuckoDome.Game.World.WorldText? _plaqueT, _plaque2T;

        int MeId => Casino.Game.Net.MyId;

        /// <summary>poker.gd:1389-1400: the plaque over the pot at the showdown (the hand's name; "BOB & ANN  +300").</summary>
        void DrawPlaque()
        {
            if (_plaqueT == null)
                return;
            _plaqueT.Text = Plaque;
            string line = "";
            if (Ph == "show" && Cs.Get("r", null) is GdDict<string, object?> r && r.Get("won", null) is System.Collections.IList won)
            {
                var names = new List<string>();
                long amt = 0;
                foreach (var w in won)
                    if (w is System.Collections.IList e && e.Count >= 2)
                    {
                        names.Add(Row((int)N(e[0]))[1] as string ?? "");
                        amt = Math.Max(amt, N(e[1]));
                    }
                if (names.Count > 0)
                    line = string.Join(" & ", names) + "  +" + ChipsRules.Fmt(amt);
            }
            if (_plaque2T != null)
                _plaque2T.Text = line;
        }

        /// <summary>poker.gd:1206-1213 _c_state (the facade reuses its message: Unpack builds new objects).</summary>
        public void OnState(object?[] a)
        {
            Cs = Pk.Unpack(a);
            _tAt = _cl;
            StatesSeen++;
            Leds();
            DrawPlaque();
            SyncCards();   // (poker.gd:1213: the cards follow every state; HoldemTable.View.cs)
        }

        /// <summary>poker.gd:1199-1202 _c_hole.</summary>
        public void OnHole(long h, int i, List<int> c)
        {
            MyHole = (h, i, new List<int>(c));
            HolesSeen++;
        }

        public override void ClientTick(double dt)
        {
            _cl += dt;
            SyncChips(dt);
            if (Cs.Count > 0 && MyPlace() != View)
                SyncCards();   // (poker.gd:1408-1411: I took or left a place: the board turns to me)
            RingTick();
            _ledT -= dt;
            if (_ledT <= 0.0)
            {
                _ledT = 0.1;
                Leds();
            }
        }

        static readonly List<object?> EmptyRow = new List<object?> { 0L, "", 0L, 0L, 0L, "", new List<int>(), 0L };

        List<object?> Row(int i) => Cs.Get("s", null) is List<object?> rows && i < rows.Count ? (List<object?>)rows[i]! : EmptyRow;
        static long N(object? v) => Convert.ToInt64(v);
        string Ph => Cs.Get("ph", "wait") as string ?? "wait";
        int Actor => (int)N(Cs.Get("a", -1L));
        List<object?> Opts => Cs.Get("o", null) as List<object?> ?? new List<object?> { 0L, 0L, 0L, false };

        /// <summary>poker.gd:1226-1235 my_place: where I sit, else the console I've taken; -1 none.</summary>
        public int MyPlace()
        {
            for (int i = 0; i < Pk.Seats; i++)
                if (N(Row(i)[0]) == MeId)
                    return i;
            for (int i = 0; i < Pk.Seats; i++)
                if (N(Row(i)[7]) == MeId)
                    return i;
            return -1;
        }

        /// <summary>poker.gd:1560-1565 my_seat.</summary>
        public int MySeat()
        {
            for (int i = 0; i < Pk.Seats; i++)
                if (N(Row(i)[0]) == MeId)
                    return i;
            return -1;
        }

        /// <summary>poker.gd:1238-1240 turn_left: counted down here from the last state.</summary>
        public double TurnLeft() => Math.Max(0.0, Convert.ToDouble(Cs.Get("t", 0.0)) - (_cl - _tAt));

        /// <summary>poker.gd:1243-1250 _cards_of: mine face up (from my own message), others as the state says.</summary>
        public List<int> CardsOf(int i)
        {
            var row = Row(i);
            var cards = (List<int>)row[6]!;
            if (cards.Count == 0)
                return cards;
            if (N(row[0]) == MeId && MyHole.H == N(Cs.Get("h", -2L)) && MyHole.I == i && cards[0] == -1)
                return MyHole.C;
            return cards;
        }

        static string Up10(object? s)
        {
            string t = (s as string ?? "").ToUpperInvariant();
            return t.Length > 10 ? t.Substring(0, 10) : t;
        }

        /// <summary>poker.gd:1449-1524 _leds: each place's LED line on this client.</summary>
        void Leds()
        {
            int me = MeId;
            string ph = Ph;
            int a = Actor;
            var o = Opts;
            var won = new Dictionary<long, long>();
            if (Cs.Get("r", null) is GdDict<string, object?> r && r.Get("won", null) is System.Collections.IEnumerable ws)
                foreach (var w in ws)
                    if (w is List<int> pr)
                        won[N(pr[0])] = N(pr[1]);
            for (int i = 0; i < Math.Min(Pk.Seats, Kps.Length); i++)
            {
                var kp = Kps[i];
                if (kp == null)
                    continue;
                var row = Row(i);
                long who = N(row[0]);
                long fl = N(row[4]);
                string stack = ChipsRules.Fmt(N(row[2]));
                string txt;
                var col = new Rgba(1, 0.85f, 0.3f);
                if (who != 0 && who != me)
                {
                    txt = Up10(row[1]) + "\n" + stack;
                    col = new Rgba(1, 0.6f, 0.3f);
                    if (a == i && ph == "bet")
                    {
                        txt = Up10(row[1]) + "\nTHINKING " + (int)Math.Ceiling(TurnLeft());
                        col = new Rgba(1, 0.85f, 0.3f);
                    }
                    else if ((fl & Pk.FOut) != 0)
                        txt += " · AWAY";
                }
                else if (who == 0)
                {
                    long cl = N(row[7]);
                    if (cl != 0 && cl != me)
                    {
                        txt = "TAKEN";
                        col = new Rgba(0.6f, 0.6f, 0.6f);
                    }
                    else if (cl == me)
                    {
                        long v = kp.Shown >= 0 ? kp.Shown : kp.K.Dflt;
                        bool ok = v >= Pk.BuyMin && v <= Pk.BuyMax && v <= Casino.Me.Chips;
                        txt = ok ? "BUY IN\n" + ChipsRules.Fmt(v)
                            : (v >= Pk.BuyMin && v <= Pk.BuyMax ? "NOT ENOUGH CHIPS\n" + ChipsRules.Fmt(v) : GdFormat.F("BUY IN %d-%s\n%s", Pk.BuyMin, ChipsRules.Fmt(Pk.BuyMax), ChipsRules.Fmt(v)));
                        col = ok ? new Rgba(0.45f, 1.0f, 0.5f) : new Rgba(1, 0.35f, 0.3f);
                    }
                    else
                    {
                        txt = "OPEN SEAT";
                        col = new Rgba(0.45f, 1.0f, 0.5f);
                    }
                }
                else if (ph == "show" && won.ContainsKey(i))
                {
                    txt = "WIN +" + ChipsRules.Fmt(won[i]) + "\n" + stack;
                    col = new Rgba(0.5f, 1, 0.45f);
                }
                else if ((fl & Pk.FOut) != 0)
                {
                    txt = "SITTING OUT\n" + stack;
                    col = new Rgba(0.7f, 0.7f, 0.7f);
                }
                else if (ph == "wait")
                {
                    txt = "WAITING FOR\nPLAYERS";
                    col = new Rgba(0.7f, 0.85f, 1.0f);
                }
                else if ((fl & Pk.FNew) != 0 || (fl & Pk.FLive) == 0)
                {
                    txt = "NEXT HAND\n" + stack;
                    col = new Rgba(0.7f, 0.85f, 1.0f);
                }
                else if ((fl & Pk.FFold) != 0)
                {
                    txt = "FOLDED\n" + stack;
                    col = new Rgba(0.7f, 0.7f, 0.7f);
                }
                else if (a == i && ph == "bet")
                {
                    int tl = (int)Math.Ceiling(TurnLeft());
                    long v = kp.Shown >= 0 ? kp.Shown : N(o[1]);
                    txt = "YOUR TURN " + tl + "\n" + (N(o[0]) > 0 ? "CALL " + ChipsRules.Fmt(N(o[0])) : "CHECK?") + "\n"
                        + ((bool)o[3]! ? "RAISE TO " + ChipsRules.Fmt(v) : "STACK " + stack);
                    col = tl <= 5 ? new Rgba(1, 0.35f, 0.3f) : new Rgba(1, 0.9f, 0.3f);
                }
                else if ((fl & Pk.FAllin) != 0)
                {
                    txt = "ALL IN";
                    col = new Rgba(0.75f, 0.55f, 1.0f);
                }
                else
                {
                    string whose = a >= 0 ? Up10(Row(a)[1]) : "";
                    txt = "STACK " + stack + "\n" + (whose != "" ? whose + "'S TURN" : "");
                    col = new Rgba(0.45f, 1.0f, 0.5f);
                }
                kp.Status = txt;
                kp.StatusCol = col;
                kp.Redraw(Casino.Me.Chips);
            }
        }

        /// <summary>poker.gd:1527-1557 button_lit (client): lit = legal for me at that place now.</summary>
        public override bool ButtonLit(string bid)
        {
            var (i, k) = Pk.Split(bid);
            if (i < 0 || i >= Pk.Seats)
                return false;
            int me = MeId;
            var row = Row(i);
            long who = N(row[0]);
            long cl = N(row[7]);
            if (who != 0 && who != me)
                return false;
            if (who == 0 && cl != 0 && cl != me)
                return false;
            bool seated = who == me;
            bool turn = seated && Ph == "bet" && Actor == i;
            var o = Opts;
            switch (k)
            {
                case "buyin":
                    return !seated && MySeat() < 0;
                case "cashout":
                    return seated;
                case "fold":
                case "allin":
                case "xhalf":
                case "xpot":
                    return turn;
                case "check":
                    return turn && N(o[0]) <= 0;
                case "call":
                    return turn && N(o[0]) > 0;
                case "raise":
                    return turn && (bool)o[3]!;
            }
            return true;
        }

        /// <summary>poker.gd:1580-1587 focus_xf: at your place (after a press there, still in reach) the camera is at your
        /// eyes behind the console, looking at the felt.</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            var lpn = Btn.LastPress;
            if (!Btn.Engaged(Id) || lpn == null)
                return null;
            var (i, _) = Pk.Split(lpn.Value.Bid);
            if (i < 0 || i >= Pk.Seats)
                return null;
            var eye = L.At(PkAt + Rim(i, 1.5f)) + new Vec3(0, 2.15f, 0);
            var look = L.At(PkAt + Rim(i, -0.5f)) + new Vec3(0, Top, 0);
            return new CasinoFocus { Pos = eye, Fw = Vec3.Normalize(look - eye), Look = false, Key = i.ToString() };
        }
    }
}
