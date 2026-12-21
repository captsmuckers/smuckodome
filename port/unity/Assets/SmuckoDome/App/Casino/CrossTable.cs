using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.WorldButtons;
using X = SmuckoDome.Core.Casino.CrossRules;
using W = SmuckoDome.Core.Casino.WingMachineRules;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using GdSpace = SmuckoDome.Game.Space.GdSpace;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/cross.gd (P4-CAS-46, over Core <see cref="CrossRules"/>): CROSS THE STREET, in the Rec Room on the
    /// east wall: a street under glass on the machine (8 lanes of traffic between two sidewalks). Type a bet, GO: the walker
    /// steps up to the curb. Every STEP crosses one lane: lane k gets you hit with chance BONK[k] (10% .. 35%), rolled on the
    /// server at the press; after k lanes the stake is worth 0.95 / (the chance of getting that far). CASH OUT after the
    /// first lane; the far sidewalk cashes out for you. The street, the traffic and the walker are the PC's view (the lane
    /// multipliers and the LED are drawn here): it reads <see cref="WalkerLane"/>, <see cref="BonkT"/>, <see cref="LaneCol"/> and the LED.
    /// </summary>
    public sealed class CrossTable : WingMachine
    {
        public const string Tid = "cross";
        public override string Id => Tid;
        // cross.gd:113-117 the street board (machine space)
        public static readonly Vec3 Street = new Vec3(-0.05f, 1.34f, 0.0f);
        public const double StreetTilt = 38.0;
        public const float LaneW = 0.15f, WalkW = 0.2f, Depth = 0.8f;

        /// <summary>Server: the live round (null = none).</summary>
        public CrossRound? Rnd;
        /// <summary>Labs: the next steps' outcomes (true = hit), in order.</summary>
        public readonly List<bool> Force = new List<bool>();

        public CrossTable()
        {
            Spot = CasinoRoom.Cross;
            Yaw = 180.0;
            Title = "CROSS THE STREET";
            Tint = new Rgba(0.95f, 0.55f, 0.05f);
        }

        /// <summary>casino_layout's walk-up zone (Godot area 196).</summary>
        public static bool AtMachine(Vec3 pos) => ZoneAt(CasinoRoom.Cross, 180.0, 1.5f, pos);

        // ------------------------------------------------------------------ the round

        protected override WingRound? Live() => Rnd == null ? null : new WingRound { Pid = Rnd.Pid, Bet = Rnd.Bet, Mult = Rnd.Mult, Step = Rnd.Step };

        protected override void SetMult(double m)
        {
            if (Rnd != null)
                Rnd.Mult = m;
        }

        protected override void DropRound() => Rnd = null;

        protected override void Begin(int pid, int bet) => Rnd = new CrossRound { Pid = pid, Bet = bet, Mult = 1.0, Step = 0 };

        protected override bool Can(int pid, string bid) => X.Can(Rnd, bid);

        protected override void Act(int pid, string bid)
        {
            switch (bid)
            {
                case "play":
                    Play(pid);
                    break;
                case "step":
                    StepOver();
                    break;
                case "cash":
                    CashOut();
                    break;
            }
        }

        /// <summary>cross.gd:89-102 step: cross the next lane.</summary>
        public void StepOver()
        {
            if (Rnd == null)
                return;
            int lane = Rnd.Step;
            if (X.BonkAt(Rng, Force, lane))
            {
                Rnd.Bonk = lane;
                Bcast("_c_st", State());   // (the hit shows before the round ends)
                Bust("bonk");
                return;
            }
            Rnd.Step = lane + 1;
            Rnd.Mult = X.MultAt(Rnd.Step);
            Dirty = true;
            if (Rnd.Step >= X.Lanes)
                CashOut("made");
        }

        protected override void View(GdDict<string, object?> v) => v.Merge(X.View(Rnd), true);

        public static (int Rounds, double Rtp, int MadeIt) LabRtp(int n, long seed = 61) => X.LabRtp(n, seed);

        protected override Vec3 CamFrom() => new Vec3(2.9f, 1.75f, 0.0f);
        protected override Vec3 CamTo() => new Vec3(0.1f, 1.3f, 0.0f);

        // ------------------------------------------------------------------ build (every peer)

        public static Vec3 StN() => new Vec3((float)Math.Sin(StreetTilt * Math.PI / 180.0), (float)Math.Cos(StreetTilt * Math.PI / 180.0), 0);
        public static Vec3 StD() => new Vec3((float)Math.Cos(StreetTilt * Math.PI / 180.0), -(float)Math.Sin(StreetTilt * Math.PI / 180.0), 0);

        /// <summary>cross.gd:140-141 on_street: a = across (+ = the player's right, the far side), b = down the board toward the
        /// player, h = up off it (machine space).</summary>
        public static Vec3 OnStreet(double a, double b, double h = 0.0) => Street + new Vec3(0, 0, -(float)a) + StD() * (float)b + StN() * (float)h;

        /// <summary>cross.gd:145-151 lane_a: across position of lane k's middle (-1 = the near sidewalk, LANES = the far one).</summary>
        public static double LaneA(int k)
        {
            double x0 = -(X.Lanes * LaneW) * 0.5;
            if (k < 0)
                return x0 - WalkW * 0.5;
            if (k >= X.Lanes)
                return -x0 + WalkW * 0.5;
            return x0 + (k + 0.5) * LaneW;
        }

        /// <summary>cross.gd:154-158 build_game: GO / STEP / CASH OUT; the cabinet's collider; a placeholder body and street.</summary>
        protected override void BuildGame()
        {
            DeskBtn("play", 0.12, -0.02, new ButtonOptions { Glyph = "GO", Label = "GO (START)", Color = new Rgba(0.35f, 0.9f, 0.3f), Size = new Vec3(0.24f, 0.05f, 0.12f), GlyphH = 0.07 });
            DeskBtn("step", -0.08, -0.12, new ButtonOptions { Glyph = "STEP", Label = "STEP", Color = new Rgba(0.3f, 0.65f, 1.0f), Size = new Vec3(0.5f, 0.06f, 0.18f), GlyphH = 0.085 });
            DeskBtn("cash", 0.12, -0.42, new ButtonOptions { Glyph = "CASH OUT", Label = "CASH OUT", Color = new Rgba(1.0f, 0.75f, 0.15f), Size = new Vec3(0.34f, 0.05f, 0.12f), GlyphH = 0.05 });
            MCollider(new Vec3(0.9f, 2.6f, 1.9f), new Vec3(-0.15f, 1.3f, 0));
            if (!Bld.Draws)
                return;
            Bld.Box(Mroot, new Vec3(0.9f, 1.0f, 1.9f), new Vec3(-0.15f, 0.5f, 0), Dark(Tint, 0.3f), default, false);
            Bld.Box(Mroot, new Vec3(0.3f, 1.6f, 1.9f), new Vec3(-0.5f, 1.8f, 0), Dark(Tint, 0.3f), default, false);
            float width = X.Lanes * LaneW + WalkW * 2.0f;
            Bld.Box(Mroot, new Vec3(Depth + 0.12f, 0.12f, width + 0.12f), OnStreet(0, 0, -0.06), Dark(Tint, 0.5f), new Vec3(0, 0, -(float)StreetTilt), false);
            Bld.Box(Mroot, new Vec3(Depth, 0.01f, X.Lanes * LaneW), OnStreet(0, 0, 0.0), new Rgba(0.22f, 0.22f, 0.26f), new Vec3(0, 0, -(float)StreetTilt), false);
            // cross.gd:186-197: the lane multipliers along the street's top edge, lying on it
            var face = WText.Facing(GdSpace.ToUnity(StN()), GdSpace.ToUnity(-StD()));
            for (int k = 0; k < X.Lanes; k++)
            {
                var l = Bld.LabelText(Mroot, LaneText(k), OnStreet(LaneA(k), -Depth * 0.5 + 0.05, 0.008), 40, LaneCol(k), false, 0.0011, 6,
                    new Rgba(0.05f, 0.05f, 0.08f), 0.0, false);
                if (l != null)
                    l.transform.localRotation = face;
                _laneT[k] = l;
            }
            CasinoRoom.Neon(Mroot, "CROSS THE STREET", new Vec3(-0.34f, 2.3f, 0), 56, new Rgba(1.0f, 0.75f, 0.3f), 90f);   // (cross.gd:198)
            BuildLed(new Vec3(-0.33f, 1.93f, 0), 1.5f, 0.26f);   // (cross.gd:199)
        }

        /// <summary>The drawn lane multipliers (null where nothing draws).</summary>
        readonly WText?[] _laneT = new WText?[X.Lanes];

        // ------------------------------------------------------------------ client

        /// <summary>The lane the car hit you in (-1 = none).</summary>
        public int CBonk = -1;
        /// <summary>The walker's lane now (-1 = the near curb; the PC hops it there), and the hit's show (-1 = none; else
        /// seconds in: the car comes 0.35 s, then the spin and the lie-down, over at 3.2 s).</summary>
        public int WalkerLane = -1;
        public double BonkT = -1.0;
        public int Hops, Bonks;

        protected override void ReadView(GdDict<string, object?> s) => CBonk = (int)I(s.Get("bonk", -1L));

        public Rgba LaneCol(int i) => COn && i < CStep ? new Rgba(0.5f, 1.0f, 0.5f) : (COn && i == CStep ? new Rgba(1, 0.9f, 0.3f) : new Rgba(1, 1, 0.9f, 0.85f));

        /// <summary>The multiplier painted on lane i.</summary>
        public static string LaneText(int i) => MultX(X.MultAt(i + 1));

        protected override bool Lit(string bid)
        {
            switch (bid)
            {
                case "play":
                    return !COn;
                case "step":
                    return COn && CBonk < 0;
                case "cash":
                    return COn && CStep > 0;
            }
            return false;
        }

        public override string HoverLabel(string bid)
        {
            if (!COn)
                return "";
            int k = CStep;
            if (bid == "step" && k < X.Lanes)
                return "STEP · LANE " + (k + 1) + " " + MultX(X.MultAt(k + 1)) + " · " + (long)Math.Round((1.0 - X.Bonk[k]) * 100.0) + "% SAFE";
            if (bid == "cash" && k > 0)
                return "CASH OUT " + W.Fmt(W.PayOf(CBet, CMult));
            return "";
        }

        void Walk(int lane)
        {
            if (lane != WalkerLane)
                Hops++;
            WalkerLane = lane;
        }

        /// <summary>cross.gd:281-300 draw.</summary>
        protected override void Draw()
        {
            if (COn && CBonk >= 0)
            {
                Walk(CBonk);
                BonkT = 0.0;
                Bonks++;
            }
            else if (COn)
            {
                Walk(CStep - 1);
                if (CStep > 0)
                    Sound("jump", OnStreet(LaneA(CStep - 1), 0), 0.45, 1.4);
            }
            for (int i = 0; i < X.Lanes; i++)   // (cross.gd:301-302)
                if (_laneT[i] is WText lt)
                {
                    var lc = GdSpace.ToUnity(LaneCol(i));
                    if (lt.Color != lc)
                        lt.Color = lc;
                }
            if (COn)
                LedSet("BET " + W.Fmt(CBet) + "   LANE " + CStep + "/" + X.Lanes + "   " + MultX(CMult) + "\nCASH OUT " + (CStep > 0 ? W.Fmt(W.PayOf(CBet, CMult)) : "-"),
                    new Rgba(0.45f, 1.0f, 0.55f));
            else
                LedIdle("LOOK\nBOTH WAYS!", new Rgba(1.0f, 0.85f, 0.35f));
        }

        /// <summary>cross.gd:303-350 _process: the hit's timing (the drawing is the view's).</summary>
        protected override void GameClientTick(double dt)
        {
            if (BonkT < 0.0)
                return;
            double was = BonkT;
            BonkT += dt;
            if (was < 0.35 && BonkT >= 0.35)
            {
                var at = OnStreet(LaneA(Math.Max(0, WalkerLane)), 0.0);
                Sound("kart_horn", at, 0.7, 1.3);
                Sound("impact_light", at, 0.9, 1.4);
                Pop("BONK!", new Rgba(1, 0.55f, 0.2f), 1.0);
            }
            if (BonkT > 3.2)
            {
                BonkT = -1.0;
                Walk(-1);
            }
        }

        protected override void OnEnded(string why, long pay, double mult)
        {
            After(why == "bonk" ? 0.9 : 0.2, () =>
            {
                ShowEnd(why, pay, mult, "BONK!");
                if (pay > 0)
                    LedHold((why == "made" ? "MADE IT ACROSS!\n" : "SAFE ON THE CURB\n") + "WIN " + W.Fmt(pay) + "   " + MultX(mult), new Rgba(1.0f, 0.9f, 0.3f));
                else
                    LedHold("BONK!\nSEE STARS, LOSE THE BET", new Rgba(1.0f, 0.45f, 0.35f));
            });
            if (why != "bonk")
                After(2.0, () =>
                {
                    if (!COn)
                        Walk(-1);
                });
        }
    }
}
