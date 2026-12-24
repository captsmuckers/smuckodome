using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.WorldButtons;
using H = SmuckoDome.Core.Casino.HiloRules;
using W = SmuckoDome.Core.Casino.WingMachineRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/hilo.gd (P4-CAS-44, over Core <see cref="HiloRules"/>): HI-LO, in the Rec Room on the west wall: a
    /// tall card cabinet with one BIG playing card in its window. Type a bet, press DEAL: a card turns up. HIGHER or LOWER
    /// (each says what you'd hold if right and your chance): the next card flips up. Right: the multiplier grows (0.95 x the
    /// product of the fair factors 12/(13-r) or 12/(r-1)); wrong: the stake is gone; the same rank again is a push. A
    /// can't-lose guess (HIGHER on an ace, LOWER on a king) just turns the next card. Capped at x500 (cashed out for you).
    /// Every card is drawn from a full fresh deck (randi_range(0, 51)). The cabinet, the big card and the history row are the
    /// PC's view (the arrows and the LED are drawn here); the client state it reads is <see cref="BigCard"/>, <see cref="HistShown"/>, the LED.
    /// </summary>
    public sealed class HiloTable : WingMachine
    {
        public const string Tid = "hilo";
        public override string Id => Tid;
        public const float CardS = 2.0f;
        public static readonly Vec3 BigAt = new Vec3(0.44f, 1.58f, 0.0f), HiAt = new Vec3(0.43f, 1.6f, 0.45f), LoAt = new Vec3(0.43f, 1.6f, -0.45f);

        /// <summary>Server: the live round (null = none).</summary>
        public HiloRound? Rnd;
        /// <summary>Labs: the next cards drawn (0..51), in order.</summary>
        public readonly List<int> Force = new List<int>();

        public HiloTable()
        {
            Spot = CasinoRoom.Hilo;
            Yaw = 0.0;
            Title = "HI-LO";
            Tint = new Rgba(0.9f, 0.1f, 0.2f);
        }

        /// <summary>casino_layout's walk-up zone (Godot area 196).</summary>
        public static bool AtMachine(Vec3 pos) => ZoneAt(CasinoRoom.Hilo, 0.0, 1.5f, pos);

        int DrawCard()
        {
            if (Force.Count > 0)
            {
                int c = Force[0];
                Force.RemoveAt(0);
                return c;
            }
            return Rng.RandiRange(0, 51);
        }

        // ------------------------------------------------------------------ the round

        protected override WingRound? Live() => Rnd == null ? null : new WingRound { Pid = Rnd.Pid, Bet = Rnd.Bet, Mult = Rnd.Mult, Step = Rnd.Step };

        protected override void SetMult(double m)
        {
            if (Rnd != null)
                Rnd.Mult = m;
        }

        protected override void DropRound() => Rnd = null;

        /// <summary>hilo.gd:60-65 begin: the first card turns up.</summary>
        protected override void Begin(int pid, int bet)
        {
            int c = DrawCard();
            Rnd = new HiloRound { Pid = pid, Bet = bet, Mult = 1.0, Step = 0, Card = c, Prod = 1.0, Hist = new List<int> { c }, Last = "deal" };
        }

        protected override bool Can(int pid, string bid) => H.Can(Rnd, bid);

        protected override void Act(int pid, string bid)
        {
            switch (bid)
            {
                case "play":
                    Play(pid);
                    break;
                case "hi":
                case "lo":
                    Guess(bid == "hi");
                    break;
                case "cash":
                    CashOut();
                    break;
            }
        }

        /// <summary>hilo.gd:90-123 guess: the next card flips up (HiloRules.Guess with the labs' forced cards).</summary>
        public void Guess(bool hi)
        {
            if (Rnd == null)
                return;
            int r = H.Rank(Rnd.Card);
            if (H.Factor(r, hi) < 1.0)
                return;
            int c = DrawCard();
            int r2 = H.Rank(c);
            Rnd.Card = c;
            Rnd.Hist.Add(c);
            if (Rnd.Hist.Count > 7)
                Rnd.Hist.RemoveAt(0);
            if (r2 == r || H.Factor(r, hi) == 1.0)   // (a tie, or a can't-lose guess: a new card, nothing changes)
            {
                Rnd.Last = r2 == r ? "same" : "next";
                Dirty = true;
                return;
            }
            if ((r2 > r) == hi)
            {
                Rnd.Prod *= H.Factor(r, hi);
                Rnd.Mult = H.Edge * Rnd.Prod;
                Rnd.Step++;
                Rnd.Last = "right";
                Dirty = true;
                if (Rnd.Mult >= H.Cap)
                {
                    Rnd.Mult = H.Cap;
                    CashOut("cap");
                }
                return;
            }
            Rnd.Last = "wrong";
            Bcast("_c_st", State());   // (the losing card shows before the round ends)
            Bust();
        }

        protected override void View(GdDict<string, object?> v)
        {
            if (Rnd == null)
                return;
            var hist = new List<object?>();
            foreach (int c in Rnd.Hist)
                hist.Add((long)c);
            v["card"] = (long)Rnd.Card;
            v["prod"] = Rnd.Prod;
            v["hist"] = hist;
            v["last"] = Rnd.Last;
        }

        public static (int Rounds, double Rtp, double Cashed) LabRtp(int n, long seed = 31) => H.LabRtp(n, seed);

        protected override Vec3 CamFrom() => new Vec3(2.8f, 1.98f, 0.0f);
        protected override Vec3 CamTo() => new Vec3(0.4f, 1.5f, 0.0f);

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>hilo.gd:166-207 build_game: DEAL and CASH OUT on the desk, HIGHER / LOWER on the face either side of the
        /// card; a placeholder cabinet (the PC's view draws the real one).</summary>
        protected override void BuildGame()
        {
            DeskBtn("play", 0.0, -0.02, new ButtonOptions { Glyph = "DEAL", Label = "DEAL BUTTON", Color = new Rgba(0.10f, 0.40f, 0.09f), Size = new Vec3(0.34f, 0.055f, 0.22f), GlyphH = 0.085 });
            DeskBtn("cash", 0.0, -0.42, new ButtonOptions { Glyph = "CASH OUT", Label = "CASH OUT", Color = new Rgba(0.66f, 0.40f, 0.04f), Size = new Vec3(0.36f, 0.055f, 0.22f), GlyphH = 0.065 });
            MBtn("hi", HiAt, Vec3.UnitX, Vec3.UnitY, new ButtonOptions { Glyph = "HIGHER", Label = "HIGHER", Color = new Rgba(0.07f, 0.22f, 0.55f), Size = new Vec3(0.38f, 0.06f, 0.3f), GlyphH = 0.05 });
            MBtn("lo", LoAt, Vec3.UnitX, Vec3.UnitY, new ButtonOptions { Glyph = "LOWER", Label = "LOWER", Color = new Rgba(0.50f, 0.05f, 0.15f), Size = new Vec3(0.38f, 0.06f, 0.3f), GlyphH = 0.05 });
            MCollider(new Vec3(0.8f, 2.6f, 1.5f), new Vec3(0, 1.3f, 0));
            if (!Bld.Draws)
                return;
            WingCab.Hilo(Mroot);
            _look = new HiloLook(Mroot);
            CasinoSigns.Plate(Mroot, "hilo", "HI-LO", 'y', new Vec3(0.47f, 2.64f, 0), 0.5f, 90f);   // (hilo.gd:204)
            BuildLed(new Vec3(0.43f, 2.17f, 0), 1.3f, 0.24f);   // (hilo.gd:207)
            // hilo.gd:208-211 + 224-235 _side_label: the arrows over HIGHER and under LOWER
            Bld.LabelText(Mroot, "▲", HiAt + new Vec3(0.01f, 0.23f, 0), 48, new Rgba(0.55f, 0.8f, 1.0f), false, 0.0022, 8, new Rgba(0.02f, 0.1f, 0.06f), 90.0, false);
            Bld.LabelText(Mroot, "▼", LoAt + new Vec3(0.01f, -0.23f, 0), 48, new Rgba(1.0f, 0.6f, 0.75f), false, 0.0022, 8, new Rgba(0.02f, 0.1f, 0.06f), 90.0, false);
        }

        // ------------------------------------------------------------------ client

        public int CCard = -1;
        public double CProd = 1.0;
        public readonly List<int> CHist = new List<int>();
        public string CLast = "";
        /// <summary>The big card in the window (-1 = none dealt / its back), how many times it was dealt / flipped, and the
        /// small cards along the bottom (newest first, up to 6).</summary>
        public int BigCard = -1, Deals;
        public readonly List<int> HistShown = new List<int>();
        int _shown = -2;
        HiloLook? _look;
        int _drawn;
        /// <summary>The new card hasn't turned yet: the caps don't give its rank away with the odds.</summary>
        bool _faceDown;

        protected override void GameClientTick(double dt)
        {
            _look?.Tick(dt);
            _faceDown = _look != null && _look.FaceDown;
            Caps("hi", "lo");
        }

        /// <summary>How long the next card takes to turn: until then nothing on the machine says what it is.</summary>
        public const double TurnTime = Card.Slide + Card.FlipTime;
        /// <summary>What the machine says (the LED, the odds, the lit buttons): the state, but only once the card that made it has turned.
        /// (Until 2026-12-23 the new multiplier stood there half a second before the card.)</summary>
        (bool On, long Bet, double Mult, int Step, int Card, double Prod) _says = (false, 0L, 1.0, 0, -1, 1.0);
        double _turned = -1.0;
        /// <summary>The next card is on its way.</summary>
        public bool Turning => Clock < _turned;

        /// <summary>The card has turned (or there was none to wait for): the machine says how it stands now.</summary>
        void Say()
        {
            _says = (COn, CBet, CMult, CStep, CCard, CProd);
            if (COn)
                LedSet("BET " + W.Fmt(CBet) + "   " + MultX(CMult) + "\nCASH OUT " + (CStep > 0 ? W.Fmt(W.PayOf(CBet, CMult)) : "-"), new Rgba(0.45f, 1.0f, 0.55f));
            else
                LedIdle("HIGHER\nOR LOWER?", new Rgba(1.0f, 0.85f, 0.35f));
        }

        protected override void ReadView(GdDict<string, object?> s)
        {
            CCard = s.ContainsKey("card") ? (int)I(s["card"]) : -1;
            CProd = F(s.Get("prod", 1.0));
            CLast = s.Get("last", "") as string ?? "";
            CHist.Clear();
            if (s.Get("hist", null) is System.Collections.IList l)
                foreach (var o in l)
                    CHist.Add((int)I(o));
        }

        /// <summary>hilo.gd:224-233 _odds: "×1.34 71%", "×1.00 100%" on a can't-lose guess, "-" when it can't win; nothing while the card turns.</summary>
        public string Odds(bool hi)
        {
            if (Turning || !_says.On || _says.Card < 0)
                return "";
            int r = H.Rank(_says.Card);
            if (H.Factor(r, hi) <= 0.0)
                return "-";
            if (H.Factor(r, hi) == 1.0)
                return MultX(_says.Mult) + " 100%";
            return MultX(H.NextMult(_says.Prod, r, hi)) + " " + GdFormat.Str((long)Math.Round(H.Chance(r, hi) * 100.0)) + "%";
        }

        public override string HoverLabel(string bid)
        {
            if (bid != "hi" && bid != "lo")
                return "";
            string o = Odds(bid == "hi");
            return (bid == "hi" ? "HIGHER" : "LOWER") + (o == "" || o == "-" ? "" : " " + o.Replace(" ", " · "));
        }

        public override string GlyphText(string bid)
        {
            if (bid != "hi" && bid != "lo")
                return "";
            string o = _faceDown ? "" : Odds(bid == "hi");
            return (bid == "hi" ? "HIGHER" : "LOWER") + (o != "" && o != "-" ? "\n" + o : "");
        }

        protected override bool Lit(string bid)
        {
            switch (bid)
            {
                case "play":
                    return !_says.On;
                case "hi":
                case "lo":
                    return _says.On && _says.Card >= 0 && H.Factor(H.Rank(_says.Card), bid == "hi") >= 1.0;
                case "cash":
                    return _says.On && _says.Step > 0;
            }
            return false;
        }

        /// <summary>hilo.gd:259-288 draw.</summary>
        protected override void Draw()
        {
            if (CCard != _shown && CCard >= 0)
            {
                bool fresh = _shown < -1 || CLast == "deal";
                _shown = CCard;
                BigCard = CCard;
                Deals++;
                Sound("clink", BigAt, 0.6, 1.2);
                if (!fresh)
                {
                    string last = CLast;
                    double at = _turned = Clock + TurnTime;
                    After(TurnTime, () =>
                    {
                        if (_turned > at)
                            return;   // (another one is turning already: it says it)
                        Say();
                        FlipFx(last);
                    });
                }
            }
            int deals = _drawn;
            _drawn = Deals;
            HistShown.Clear();
            for (int k = CHist.Count - 2; k >= 0 && HistShown.Count < 6; k--)
                HistShown.Add(CHist[k]);
            if (deals != Deals)
                _look?.Deal(BigCard, HistShown);   // (now: a card that loses is followed at once by an empty state)
            if (!Turning)
                Say();
        }

        void FlipFx(string last)
        {
            if (last == "right")
            {
                Pop("RIGHT!  " + MultX(CMult), new Rgba(0.5f, 1.0f, 0.5f), 0.8);
                Sound("jingle", BigAt, 0.7, 1.2);
            }
            else if (last == "same")
            {
                Pop("SAME!  no change", new Rgba(0.85f, 0.9f, 1.0f), 0.7);
                Sound("tick", BigAt, 0.8, 0.9);
            }
        }

        /// <summary>hilo.gd:303-319 ended: a bust waits for the losing card to flip.</summary>
        protected override void OnEnded(string why, long pay, double mult)
        {
            double delay = Turning ? _turned - Clock : 0.0;   // (a bust, or the cap: with the card, not before)
            HoldFor(delay + 3.5);
            _shown = -2;
            After(delay, () =>
            {
                Say();
                ShowEnd(why, pay, mult, "WRONG!");
                if (pay > 0)
                    LedHold("WIN " + W.Fmt(pay) + "\n" + MultX(mult), new Rgba(1.0f, 0.9f, 0.3f));
                else
                    LedHold("BUSTED\nTHE HOUSE THANKS YOU", new Rgba(1.0f, 0.4f, 0.35f));
            });
        }
    }
}
