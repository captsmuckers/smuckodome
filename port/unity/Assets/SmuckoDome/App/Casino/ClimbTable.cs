using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.WorldButtons;
using C = SmuckoDome.Core.Casino.ClimbRules;
using W = SmuckoDome.Core.Casino.WingMachineRules;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/climb.gd (P4-CAS-46, over Core <see cref="ClimbRules"/>): TREEHOUSE CLIMB, in the Rec Room on the
    /// east wall: a tower of 8 rows of boards nailed up a trunk, a climber at its foot. Pick EASY / MEDIUM / HARD, type a bet,
    /// CLIMB; a BOARD button (1-4, 1-3 on MEDIUM) steps onto that board of the next row: a sound board and the multiplier
    /// climbs (0.95 / safe^rows), a rotten one snaps and the stake is gone. CASH OUT after the first row; the top row cashes
    /// out for you. The rotten boards are rolled at the start and never sent until their row is stepped on. The tower,
    /// planks and the climber are the PC's view (the row multipliers and the LED are drawn here as world text): it reads <see cref="PlankCol"/>, <see cref="KidAt"/>,
    /// <see cref="FallT"/> and the LED.
    /// </summary>
    public sealed class ClimbTable : WingMachine
    {
        public const string Tid = "climb";
        public override string Id => Tid;
        // climb.gd:186-190 the look's frame (machine space)
        public static readonly Vec3 Tower = new Vec3(-0.05f, 0.0f, 0.0f);
        public const float RowY0 = 1.75f, RowDy = 0.33f, RowX = 0.35f, BoardW = 0.24f;
        static readonly Rgba[] DiffCol = { new Rgba(0.45f, 0.9f, 0.4f), new Rgba(1.0f, 0.78f, 0.2f), new Rgba(0.95f, 0.3f, 0.25f) };

        /// <summary>Server: the difficulty picked (kept between rounds) and the live round (null = none).</summary>
        public int Diff;
        public ClimbRound? Rnd;
        /// <summary>Labs: the rows' rotten boards for the next round.</summary>
        public List<List<int>>? ForceRot;

        public ClimbTable()
        {
            Spot = CasinoRoom.Climb;
            Yaw = 180.0;
            Title = "TREEHOUSE CLIMB";
            Tint = new Rgba(0.05f, 0.5f, 0.45f);
        }

        /// <summary>casino_layout's walk-up zone (Godot area 196).</summary>
        public static bool AtMachine(Vec3 pos) => ZoneAt(CasinoRoom.Climb, 180.0, 1.5f, pos);

        // ------------------------------------------------------------------ the round

        protected override WingRound? Live() => Rnd == null ? null : new WingRound { Pid = Rnd.Pid, Bet = Rnd.Bet, Mult = Rnd.Mult, Step = Rnd.Step };

        protected override void SetMult(double m)
        {
            if (Rnd != null)
                Rnd.Mult = m;
        }

        protected override void DropRound() => Rnd = null;

        protected override bool Can(int pid, string bid) => C.Can(Rnd, bid);

        /// <summary>climb.gd:103-112 act.</summary>
        protected override void Act(int pid, string bid)
        {
            if (bid.StartsWith("d", StringComparison.Ordinal))
            {
                Diff = C.DiffOf(bid);
                Dirty = true;
            }
            else if (bid == "play")
                Play(pid);
            else if (bid == "cash")
                CashOut();
            else if (bid.StartsWith("b", StringComparison.Ordinal))
                Step((int)GdVar.Int(bid.Substring(1)));
        }

        /// <summary>climb.gd:115-119 begin: the rotten boards are rolled (or the labs' forced ones).</summary>
        protected override void Begin(int pid, int bet)
        {
            if (ForceRot != null && ForceRot.Count > 0)
            {
                var rot = new List<List<int>>();
                foreach (var r in ForceRot)
                    rot.Add(new List<int>(r));
                ForceRot = null;
                Rnd = new ClimbRound { Pid = pid, Bet = bet, Mult = 1.0, Step = 0, Diff = Diff, Rot = rot, Path = new List<int>() };
                return;
            }
            Rnd = C.Begin(pid, bet, Diff, Rng);
        }

        /// <summary>climb.gd:122-136 step onto board i of the next row.</summary>
        public void Step(int i)
        {
            if (Rnd == null || i < 0 || i >= C.Boards(Rnd.Diff))
                return;
            var s = C.Step(Rnd, i);
            if (Rnd.Fell)
            {
                Bcast("_c_st", State());   // (the snap shows before the round ends)
                Bust("fell");
                return;
            }
            Dirty = true;
            if (s != null)
                CashOut("top");
        }

        protected override void View(GdDict<string, object?> v) => v.Merge(C.View(Rnd, Diff), true);

        public static (int Rounds, double Rtp, int Tops) LabRtp(int n, long seed = 51) => C.LabRtp(n, seed);

        protected override Vec3 CamFrom() => new Vec3(3.4f, 1.85f, 0.0f);
        protected override Vec3 CamTo() => new Vec3(0.3f, 1.69f, 0.0f);

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>climb.gd:203-204 board_btn: the BOARD buttons on a sign under the deck, facing the player.</summary>
        public static Vec3 BoardBtn(int i) => new Vec3(0.42f, 1.17f, 0.36f - i * 0.24f);

        /// <summary>climb.gd:207-209 plank_pos (machine space).</summary>
        public static Vec3 PlankPos(int d, int row, int i)
        {
            int n = C.Boards(d);
            return Tower + new Vec3(RowX, RowY0 + row * RowDy, ((n - 1) * 0.5f - i) * (BoardW + 0.06f));
        }

        public static Vec3 Foot() => new Vec3(0.25f, RowY0 - RowDy, 0.2f);
        public static Vec3 Pile() => new Vec3(0.22f, RowY0 - RowDy + 0.02f, -0.45f);

        /// <summary>climb.gd:212-224 build_game: difficulty, BOARD 1-4, CLIMB, CASH OUT; the tower's collider; a placeholder
        /// backdrop and trunk.</summary>
        protected override void BuildGame()
        {
            for (int k = 0; k < 3; k++)
                DeskBtn("d" + k, -0.17, 0.08 - k * 0.27, new ButtonOptions
                {
                    Glyph = C.DiffNames[k], Label = C.DiffNames[k] + " (" + C.DiffBoards[k] + " BOARDS, " + C.DiffRotten[k] + " ROTTEN)",
                    Color = DiffCol[k], Size = new Vec3(0.24f, 0.035f, 0.08f), GlyphH = 0.04,
                });
            for (int i = 0; i < 4; i++)
                MBtn("b" + i, BoardBtn(i), Vec3.UnitX, Vec3.UnitY, new ButtonOptions
                {
                    Glyph = "BOARD " + (i + 1), Label = "BOARD " + (i + 1), Color = new Rgba(0.85f, 0.6f, 0.32f), Size = new Vec3(0.21f, 0.05f, 0.17f), GlyphH = 0.04,
                });
            DeskBtn("play", 0.06, -0.02, new ButtonOptions { Glyph = "CLIMB", Label = "CLIMB BUTTON", Color = new Rgba(0.35f, 0.9f, 0.3f), Size = new Vec3(0.3f, 0.055f, 0.18f), GlyphH = 0.075 });
            DeskBtn("cash", 0.06, -0.42, new ButtonOptions { Glyph = "CASH OUT", Label = "CASH OUT", Color = new Rgba(1.0f, 0.75f, 0.15f), Size = new Vec3(0.36f, 0.055f, 0.18f), GlyphH = 0.06 });
            MCollider(new Vec3(0.5f, 5.6f, 2.1f), new Vec3(-0.2f, 2.8f, 0));
            if (!Bld.Draws)
                return;
            WingCab.Climb(Mroot);
            _look = new ClimbLook(Mroot, (n, row, i) => SmuckoDome.Game.Space.GdSpace.ToUnity(PlankPos(n == 3 ? 1 : 0, row, i) + new Vec3(0, 0.025f, 0)), Up(Foot()), Up(Pile()));
            CasinoSigns.Plate(Mroot, "treehouse", "TREEHOUSE CLIMB", 'g', new Vec3(0.085f, 5.90f, 0), 0.6f, 90f);   // (climb.gd:212)
            BuildLed(new Vec3(0.27f, 2.0f, 0.845f), 0.37f, 0.86f);   // (climb.gd:222)
            // climb.gd:235-245: the multiplier by each row of boards (left-aligned, facing the player)
            for (int r = 0; r < C.Rows; r++)
            {
                var l = Bld.LabelText(Mroot, RowText(r), new Vec3(RowX - 0.08f, RowY0 + r * RowDy - 0.02f, -0.66f), 40, RowCol(r), false, 0.0022, 8,
                    new Rgba(0.05f, 0.1f, 0.2f), 90.0, false);
                l?.Align(-1);
                _rowT[r] = l;
            }
        }

        /// <summary>The drawn row multipliers (null where nothing draws).</summary>
        readonly WText?[] _rowT = new WText?[C.Rows];

        // ------------------------------------------------------------------ client

        public int CDiff;
        public bool CFell;
        public readonly List<int> CPath = new List<int>();
        public readonly List<List<int>> CRot = new List<List<int>>();
        /// <summary>Where the climber stands now (machine space; the PC hops it there), and its fall into the leaves
        /// (-1 = not falling; else seconds in, 0.7 s from FallFrom to the pile).</summary>
        public Vec3 KidAt = Foot();
        public Vec3 FallFrom;
        public double FallT = -1.0;
        public int Hops, Falls;
        int _lastPath = -1;
        ClimbLook? _look;
        static UnityEngine.Vector3 Up(Vec3 v) => SmuckoDome.Game.Space.GdSpace.ToUnity(v);

        /// <summary>What a board shows: 0 plain, 1 the row you're choosing on, 2 one he stood on, 3 rotten (<see cref="PlankCol"/>'s cases).</summary>
        int PlankLook(int row, int i)
        {
            if (row < CRot.Count)
                return CRot[row].Contains(i) ? 3 : row < CPath.Count && CPath[row] == i ? 2 : 0;
            return COn && row == CStep ? 1 : 0;
        }

        protected override void ReadView(GdDict<string, object?> s)
        {
            CDiff = (int)I(s.Get("diff", 0L));
            CFell = s.Get("fell", false) is bool b && b;
            CPath.Clear();
            if (s.Get("path", null) is System.Collections.IList p)
                foreach (var o in p)
                    CPath.Add((int)I(o));
            CRot.Clear();
            if (s.Get("rot", null) is System.Collections.IList r)
                foreach (var row in r)
                {
                    var l = new List<int>();
                    if (row is System.Collections.IList rl)
                        foreach (var o in rl)
                            l.Add((int)I(o));
                    CRot.Add(l);
                }
        }

        /// <summary>climb.gd:287-307 the planks: is board i of a row shown (MEDIUM hides the 4th), its colour, snapped.</summary>
        public bool PlankShown(int i) => i < C.Boards(CDiff);

        public Rgba PlankCol(int row, int i)
        {
            if (row < CRot.Count)
            {
                if (CRot[row].Contains(i))
                    return new Rgba(0.35f, 0.3f, 0.12f);   // rotten (shown once that row's stepped on)
                if (row < CPath.Count && CPath[row] == i)
                    return new Rgba(0.95f, 0.8f, 0.35f);
            }
            else if (COn && row == CStep)
                return new Rgba(0.9f, 0.65f, 0.35f);   // the row you're choosing on
            return new Rgba(0.72f, 0.5f, 0.28f);
        }

        public bool PlankSnapped(int row, int i) => row < CRot.Count && CRot[row].Contains(i) && row < CPath.Count && CPath[row] == i;

        /// <summary>The multiplier painted by row r (and its colour: climbed / next / ahead).</summary>
        public string RowText(int r) => MultX(C.MultAt(CDiff, r + 1));

        public Rgba RowCol(int r) => COn && r < CStep ? new Rgba(0.5f, 1.0f, 0.5f) : (COn && r == CStep ? new Rgba(1, 0.9f, 0.3f) : new Rgba(1, 1, 0.85f, 0.8f));

        protected override bool Lit(string bid)
        {
            if (bid.StartsWith("d", StringComparison.Ordinal) || bid == "play")
                return !COn;
            if (bid == "cash")
                return COn && CStep > 0;
            if (bid.StartsWith("b", StringComparison.Ordinal))
                return COn && GdVar.Int(bid.Substring(1)) < C.Boards(CDiff);
            return false;
        }

        public override string HoverLabel(string bid)
        {
            if (bid.StartsWith("b", StringComparison.Ordinal) && COn)
            {
                int nx = CStep + 1;
                return "BOARD " + (GdVar.Int(bid.Substring(1)) + 1) + " · ROW " + nx + " " + MultX(C.MultAt(CDiff, nx));
            }
            if (bid == "cash" && COn && CStep > 0)
                return "CASH OUT " + W.Fmt(W.PayOf(CBet, CMult));
            return "";
        }

        /// <summary>The difficulty buttons: the picked one reads "&gt; EASY &lt;".</summary>
        public override string GlyphText(string bid)
        {
            if (bid.Length == 2 && bid[0] == 'd' && char.IsDigit(bid[1]))
            {
                int k = bid[1] - '0';
                return k < 3 ? (k == CDiff ? "> " + C.DiffNames[k] + " <" : C.DiffNames[k]) : "";
            }
            return "";
        }

        /// <summary>climb.gd:283-337 draw.</summary>
        protected override void Draw()
        {
            var target = Foot();
            if (COn && !CFell && CStep > 0 && CStep - 1 < CPath.Count)
                target = PlankPos(CDiff, CStep - 1, CPath[CStep - 1]) + new Vec3(0.02f, 0.03f, 0);
            if (CFell && CPath.Count > 0)
            {
                int row = CPath.Count - 1;
                FallFrom = PlankPos(CDiff, row, CPath[row]) + new Vec3(0.02f, 0.03f, 0);
                KidAt = FallFrom;
                FallT = 0.0;
                Falls++;
                _look?.Break(row, CPath[row]);
                Sound("clunk", KidAt, 0.8, 0.7);
            }
            else if (CPath.Count != _lastPath || !COn)
            {
                if (target != KidAt)
                {
                    KidAt = target;
                    Hops++;
                    if (COn && CPath.Count > 0)
                        Sound("jump", target, 0.5, 1.3);
                }
            }
            _lastPath = CPath.Count;
            for (int r = 0; r < C.Rows; r++)   // (climb.gd:317-319)
                if (_rowT[r] is WText rt)
                {
                    rt.Text = RowText(r);
                    var rc = SmuckoDome.Game.Space.GdSpace.ToUnity(RowCol(r));
                    if (rt.Color != rc)
                        rt.Color = rc;
                }
            if (COn)
                LedSet(C.DiffNames[CDiff] + "\nBET " + W.Fmt(CBet) + "\nROW " + CStep + "/" + C.Rows + "\n" + MultX(CMult) + "\nCASH " + (CStep > 0 ? W.Fmt(W.PayOf(CBet, CMult)) : "-"),
                    new Rgba(0.45f, 1.0f, 0.55f));
            else
                LedIdle(C.DiffNames[CDiff] + "\n" + C.DiffBoards[CDiff] + " BOARDS\n" + C.DiffRotten[CDiff] + " ROTTEN", new Rgba(1.0f, 0.85f, 0.35f));
        }

        /// <summary>climb.gd:340-354 _process: the fall into the leaf pile.</summary>
        protected override void GameClientTick(double dt)
        {
            Fall(dt);
            Caps("d0", "d1", "d2");
            _look?.Tick(dt, C.Boards(CDiff), Up(KidAt), FallT, Up(FallFrom), Up(Foot()), Up(Pile()), PlankLook, COn);
        }

        void Fall(double dt)
        {
            if (FallT < 0.0)
                return;
            FallT += dt;
            if (FallT >= 0.7)
            {
                FallT = -1.0;
                KidAt = Pile() + new Vec3(0, 0.08f, 0);
                Sound("splat", Pile(), 0.7, 1.0);
            }
        }

        protected override void OnEnded(string why, long pay, double mult)
        {
            if (why == "top")
                _look?.Top();
            After(why == "fell" ? 0.75 : 0.2, () =>
            {
                ShowEnd(why, pay, mult, "ROTTEN BOARD!");
                if (pay > 0)
                    LedHold((why == "top" ? "THE TOP!\n" : "CASHED\nOUT\n") + "WIN\n+" + W.Fmt(pay) + "\n" + MultX(mult), new Rgba(1.0f, 0.9f, 0.3f));
                else
                    LedHold("CRACK!\nINTO\nTHE\nLEAVES", new Rgba(1.0f, 0.45f, 0.35f));
                After(1.6, () =>
                {
                    if (!COn)
                        KidAt = Foot();
                });
            });
        }
    }
}
