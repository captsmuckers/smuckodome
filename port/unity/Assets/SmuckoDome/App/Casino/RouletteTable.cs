using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using R = SmuckoDome.Core.Casino.RouletteRules;
using Bld = SmuckoDome.Game.World.Build;
using GdSpace = SmuckoDome.Game.Space.GdSpace;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/roulette.gd (P4-CAS-28, over Core <see cref="RouletteRules"/>): THE BIG WHEEL OF MAYBE, a 19-pocket
    /// wheel on its platform and the betting table in front with four consoles on the south rail. Type a bet on a console's
    /// keypad (10 to 100), then press a number (0, 1..18) or RED / BLACK / ODD / EVEN / 1-9 / 10-18: each press puts the
    /// keypad's bet there (up to 1,000 on the table). The first bet starts Aunt Dot's 20 s clock; SPIN NOW (only with a bet of
    /// yours down) says you're ready, and once everyone with chips down has pressed it the clock is cut to 3 s (fair play:
    /// nobody cuts anyone else's betting short). Then NO MORE BETS, one "_c_spin" (the pocket), the number on the LEDs, the
    /// stacks pay. Your result goes on your console's LED. The stacks are public (everyone sees every bet; only you bet your
    /// chips). The wheel, the ball and the stacks on the felt are the client view (PC); the state is here.
    /// </summary>
    public sealed class RouletteTable : CasinoTable
    {
        public const string Tid = "roulette";
        public override string Id => Tid;
        public const float Top = 0.9f, ConGap = 1.5f, ConW = 1.44f, ConD = 0.56f;
        public const int Cons = 4;
        public const double TiltDeg = 32.0;
        const float NumX0 = 0.0f, NumPitch = 0.08f, OutU = 0.008f, OutPitch = 0.13f;
        static readonly float[] NumU = { -0.165f, -0.085f };
        static readonly Rgba[] OutCol = { new Rgba(0.85f, 0.15f, 0.15f), new Rgba(0.16f, 0.16f, 0.18f), new Rgba(0.25f, 0.55f, 0.95f), new Rgba(0.25f, 0.55f, 0.95f), new Rgba(0.95f, 0.75f, 0.2f), new Rgba(0.95f, 0.75f, 0.2f) };

        public string Phase = "bets";
        public double Timer = -1.0;
        public readonly List<RouletteBet> Bets = new List<RouletteBet>();
        public int Pocket = -1;
        public readonly List<int> Last = new List<int>();
        readonly GdDict<int, int> _conOf = new GdDict<int, int>();
        public readonly HashSet<int> ReadyToSpin = new HashSet<int>();
        GodotRng _rng = new GodotRng(1);
        bool _dirty;
        double _sendT, _refreshT;
        List<int> _betsSent = new List<int>();
        public int Spins, BetsN, Hurried;
        /// <summary>Labs: the next spin lands here (-1 = the RNG's).</summary>
        public int RigPocket = -1;
        public readonly List<CasinoKeypad> Kps = new List<CasinoKeypad>();
        public readonly List<CasinoKeypad> Leds = new List<CasinoKeypad>();

        public RouletteTable()
        {
            Steps = Array.Empty<long>();
            BetMin = R.MinBet;
            BetMax = R.MaxBet;
            Limit = 1000;
        }

        // ------------------------------------------------------------------ the betting table's geometry (world, Godot space)

        public static Vec2 FeltLo() => new Vec2(CasinoRoom.RouTable.X - CasinoRoom.RouSize.X * 0.5f + 0.25f, CasinoRoom.RouTable.Z - CasinoRoom.RouSize.Y * 0.5f + 0.1f);
        public static Vec2 FeltSize() => new Vec2(CasinoRoom.RouSize.X - 0.5f, CasinoRoom.RouSize.Y - 0.2f);

        /// <summary>roulette.gd:122-146 square_rect: (x, z, w, h) on the felt (room space).</summary>
        public static (float X, float Z, float W, float H) SquareRect(string sq)
        {
            var lo = FeltLo();
            var fs = FeltSize();
            float rh = fs.Y / 4f;
            int row = 0, k = 0, cells = 9;
            if (sq.StartsWith("n", StringComparison.Ordinal))
            {
                int n = int.Parse(sq.Substring(1));
                if (n == 0)
                {
                    row = 2;
                    cells = 3;
                }
                else
                {
                    row = n <= 9 ? 0 : 1;
                    k = (n - 1) % 9;
                }
            }
            else if (sq == "red" || sq == "black")
            {
                row = 2;
                cells = 3;
                k = sq == "red" ? 1 : 2;
            }
            else
            {
                row = 3;
                cells = 4;
                k = Array.IndexOf(new[] { "odd", "even", "low", "high" }, sq);
            }
            float w = fs.X / cells;
            return (lo.X + w * k, lo.Y + rh * row, w, rh);
        }

        /// <summary>roulette.gd:93-96 label_of: what's painted on a square.</summary>
        public static string LabelOf(string sq)
        {
            if (sq.StartsWith("n", StringComparison.Ordinal))
                return sq.Substring(1);
            foreach (var o in R.Outside)
                if (o[0] == sq)
                    return o[1];
            return sq;
        }

        public static Vec3 SquarePos(string sq)
        {
            var r = SquareRect(sq);
            return L.At(new Vec3(r.X + r.W * 0.5f, Top, r.Z + r.H * 0.5f));
        }

        public static Vec3 ConC(int i) => L.At(new Vec3(CasinoRoom.RouTable.X + (i - (Cons - 1) * 0.5f) * ConGap, Top + 0.08f, CasinoRoom.RouTable.Z + CasinoRoom.RouSize.Y * 0.5f + 0.26f));
        public static Vec3 DeskN() => new Vec3(0, (float)Math.Cos(TiltDeg * Math.PI / 180.0), (float)Math.Sin(TiltDeg * Math.PI / 180.0));
        public static Vec3 DeskD() => new Vec3(0, -(float)Math.Sin(TiltDeg * Math.PI / 180.0), (float)Math.Cos(TiltDeg * Math.PI / 180.0));
        public static Vec3 OnDesk(int i, float u, float x) => ConC(i) + DeskD() * u + new Vec3(x, 0, 0);
        public static Vec3 ConSpot(int i) { var c = ConC(i); return new Vec3(c.X, L.C.Y, c.Z + 0.75f); }

        /// <summary>roulette.gd:181-186 at_console: the floor in front of console i (casino_layout), or -1.</summary>
        public static int AtConsole(Vec3 pos)
        {
            for (int i = 0; i < Cons; i++)
            {
                var d = pos - ConSpot(i);
                if (Math.Abs(d.X) < 0.65f && d.Z > -0.3f && d.Z < 0.5f && d.Y < 2.0f)
                    return i;
            }
            return -1;
        }

        /// <summary>"c&lt;i&gt;.&lt;key&gt;".</summary>
        public static (int I, string Key) Split(string bid)
        {
            int dot = bid.IndexOf('.');
            if (!bid.StartsWith("c", StringComparison.Ordinal) || dot < 2 || !int.TryParse(bid.Substring(1, dot - 1), out int i))
                return (-1, "");
            return (i, bid.Substring(dot + 1));
        }

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>roulette.gd:267-302 build: the table (solid), its brass edge and felt squares, the four consoles.</summary>
        /// <summary>The betting table's body model (ThirdPartySetup.Props: "Roulette Table" by Notto, CC BY 4.0).</summary>
        public const string TableModel = "casino/roulette_table";

        public override void Build()
        {
            var tc = L.At(new Vec3(CasinoRoom.RouTable.X, 0, CasinoRoom.RouTable.Z));
            var rs = CasinoRoom.RouSize;
            var body = Bld.Box(Root, new Vec3(rs.X, Top - 0.04f, rs.Y), tc + new Vec3(0, (Top - 0.04f) * 0.5f, 0), CasinoRoom.Panel);
            if (Bld.Draws)
            {
                // the table's body: the model (Assets/ThirdParty, casino/roulette_table: its rail, top and legs; its own
                // 37-number layout and wheel are left out, the game's felt and squares below are the table's info) stretched
                // over the box, the felt's squares on top as before; else the box and a brass rim
                var model = Bld.Model(Root, TableModel, tc, new Vec3(rs.X + 0.3f, Top - 0.01f, rs.Y + 0.3f), 0.0, true);
                if (model != null)
                    body.GetComponent<UnityEngine.Renderer>().enabled = false;
                else
                    Bld.Box(Root, new Vec3(rs.X + 0.12f, 0.04f, rs.Y + 0.12f), tc + new Vec3(0, Top - 0.02f, 0), CasinoRoom.Brass, default, false);
                Bld.Box(Root, new Vec3(rs.X - 0.1f, 0.02f, rs.Y - 0.1f), tc + new Vec3(0, Top + 0.005f, 0), CasinoRoom.Felt, default, false);
                var sqs = new List<string>();
                for (int k = 0; k < R.N; k++)
                    sqs.Add("n" + k);
                sqs.AddRange(new[] { "red", "black", "odd", "even", "low", "high" });
                foreach (var sq in sqs)
                {
                    var r = SquareRect(sq);
                    var col = new Rgba(CasinoRoom.Felt.R * 0.85f, CasinoRoom.Felt.G * 0.85f, CasinoRoom.Felt.B * 0.85f);
                    if (sq.StartsWith("n", StringComparison.Ordinal))
                    {
                        int nn = int.Parse(sq.Substring(1));
                        col = nn == 0 ? new Rgba(0.1f, 0.5f, 0.25f) : (R.IsRed(nn) ? new Rgba(0.7f, 0.12f, 0.12f) : new Rgba(0.12f, 0.12f, 0.14f));
                    }
                    else if (sq == "red")
                        col = new Rgba(0.7f, 0.12f, 0.12f);
                    else if (sq == "black")
                        col = new Rgba(0.12f, 0.12f, 0.14f);
                    Bld.Box(Root, new Vec3(r.W - 0.04f, 0.012f, r.H - 0.04f), L.At(new Vec3(r.X + r.W * 0.5f, Top + 0.016f, r.Z + r.H * 0.5f)), col, default, false);
                    // roulette.gd:288-290: the square's name painted on it
                    var pl = SmuckoDome.Game.World.WorldText.Of(Bld.Paint(Root, LabelOf(sq), L.At(new Vec3(r.X + r.W * 0.5f, Top + 0.024f, r.Z + r.H * 0.5f + r.H * 0.28f)), 28,
                        new Rgba(1, 0.95f, 0.8f)));
                    if (pl != null)
                        pl.PixelSize = 0.0045;
                }
            }
            for (int i = 0; i < Cons; i++)
                Console(i);
            if (Bld.Draws)
                BuildWheel();
        }

        // ------------------------------------------------------------------ the wheel (client view)

        UnityEngine.Transform? _wheel, _ball;
        double _wheelA, _w0;

        static Vec3 WheelAt => L.At(CasinoRoom.Wheel + new Vec3(0, CasinoRoom.PlatformH, 0));

        /// <summary>roulette.gd:327-357 _wheel_look / _build_wheel: the placeholder wheel on the platform (origin = the wheel
        /// centre on the platform top; pocket k of ORDER at angle TAU*k/N counter-clockwise from +X, its number by the rim)
        /// and the ball.</summary>
        void BuildWheel()
        {
            var w = new UnityEngine.GameObject("RouletteWheel").transform;
            w.SetParent(Root, false);
            w.localPosition = GdSpace.ToUnity(WheelAt);
            float wr = CasinoRoom.WheelR;
            Bld.Cyl(w, wr, 0.18, new Vec3(0, 0.09f, 0), new Rgba(0.35f, 0.2f, 0.1f), default, false);
            Bld.Cyl(w, wr * 0.55, 0.22, new Vec3(0, 0.11f, 0), CasinoRoom.Brass, default, false);
            Bld.Cyl(w, 0.12, 0.6, new Vec3(0, 0.3f, 0), CasinoRoom.Brass, default, false);
            int nn = R.Order.Length;
            for (int k = 0; k < nn; k++)
            {
                int n = R.Order[k];
                double a = Math.PI * 2 * k / nn;
                var dir = new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a));
                var col = n == 0 ? new Rgba(0.1f, 0.55f, 0.25f) : (R.IsRed(n) ? new Rgba(0.75f, 0.1f, 0.1f) : new Rgba(0.1f, 0.1f, 0.12f));
                float deg = (float)(a * 180.0 / Math.PI);
                Bld.Box(w, new Vec3(0.55f, 0.06f, (float)(Math.PI * 2 * wr * 0.8 / nn - 0.03)), dir * wr * 0.78f + new Vec3(0, 0.2f, 0), col, new Vec3(0, -deg, 0), false);
                double ad = a + Math.PI / nn;
                Bld.Box(w, new Vec3(0.5f, 0.1f, 0.03f), new Vec3((float)Math.Cos(ad), 0, (float)Math.Sin(ad)) * wr * 0.78f + new Vec3(0, 0.24f, 0), CasinoRoom.Brass,
                    new Vec3(0, (float)(-ad * 180.0 / Math.PI), 0), false);
                var l = Bld.LabelText(w, n.ToString(System.Globalization.CultureInfo.InvariantCulture), dir * wr * 0.95f + new Vec3(0, 0.25f, 0), 40, new Rgba(1, 1, 0.9f), false, 0.006);
                if (l != null)
                    l.transform.localRotation = Bld.EulerDeg(new Vec3(-90f, -deg + 90f, 0));   // (lying flat, reading from the rim)
            }
            _wheel = w;
            var b = SmuckoDome.Game.World.Mats.Prim(UnityEngine.PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(b.GetComponent<UnityEngine.Collider>());
            b.name = "RouletteBall";
            b.transform.SetParent(Root, false);
            b.transform.localScale = UnityEngine.Vector3.one * 0.26f;
            SmuckoDome.Game.World.Mats.SetColor(b.GetComponent<UnityEngine.Renderer>(), new UnityEngine.Color(0.97f, 0.97f, 0.95f));
            _ball = b.transform;
            WheelFrame(0.0);
        }

        static double Smooth(double a, double b, double x)
        {
            double t = Math.Clamp((x - a) / (b - a), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }

        /// <summary>roulette.gd:607-637 _process: the wheel turns (three turns easing out over a spin, slowly otherwise); the
        /// ball runs the other way round the rim, spirals in and drops into its pocket; between spins it sits in the last
        /// number's pocket (on the rim before the first).</summary>
        void WheelFrame(double dt)
        {
            if (_wheel == null || _ball == null)
                return;
            float wr = CasinoRoom.WheelR;
            int nn = R.Order.Length;
            double ballA = 0.0, ballR = wr * 0.92, ballY = 0.35;
            if (SpinT >= 0.0)
            {
                double u = Math.Clamp(SpinT / (R.SpinTime - 0.5), 0.0, 1.0);
                double ease = 1.0 - Math.Pow(1.0 - u, 3.0);
                _wheelA = _w0 + ease * Math.PI * 2 * 3.0;
                double k = Array.IndexOf(R.Order, SpinPocket);
                ballA = _wheelA + Math.PI * 2 * k / nn - (1.0 - ease) * Math.PI * 2 * 7.0;
                ballR = wr * 0.92 + (wr * 0.78 - wr * 0.92) * Smooth(0.6, 0.95, u);
                ballY = 0.35 + Math.Abs(Math.Sin(u * 40.0)) * 0.12 * Smooth(0.55, 0.75, u) * (1.0 - Smooth(0.85, 1.0, u));
            }
            else
            {
                _wheelA += dt * 0.15;
                int last = (int)I(Cs.Get("n", (long)SpinPocket));
                double k = Array.IndexOf(R.Order, Math.Max(0, last));
                ballA = _wheelA + Math.PI * 2 * k / nn;
                bool any = (int)I(Cs.Get("n", -1L)) >= 0;
                ballR = any ? wr * 0.78 : wr * 0.92;
                if (!any)
                    ballA = 0.0;
            }
            _wheel.localRotation = Bld.EulerDeg(new Vec3(0, (float)(-_wheelA * 180.0 / Math.PI), 0));
            _ball.localPosition = GdSpace.ToUnity(WheelAt + new Vec3((float)Math.Cos(ballA), 0, (float)Math.Sin(ballA)) * (float)ballR + new Vec3(0, (float)ballY, 0));
        }

        /// <summary>roulette.gd:206-265 _console.</summary>
        void Console(int i)
        {
            var n = DeskN();
            var d = DeskD();
            var across = Vec3.UnitX;
            string pre = "c" + i + ".";
            var cc = ConC(i);
            Bld.Collider(Root, new Vec3(ConW, 0.8f, 0.3f), new Vec3(cc.X, L.C.Y + 0.42f, cc.Z + 0.02f));
            var kp = new CasinoKeypad(Btn, this, pre, R.MinBet, R.MaxBet, R.StartBet);
            Kps.Add(kp);
            kp.BuildKeys(Root, OnDesk(i, -0.165f, -0.64f) + n * 0.002f, across, d, n, 0.068f, 0.078f);
            kp.BuildPresets(Root, OnDesk(i, -0.165f, -0.39f), across, d, n, 0.066f, 0.078f);
            kp.BuildLed(Root, OnDesk(i, -0.12f, -0.215f) + n * 0.001f, -d, n, 0.17f, 0.13f);
            var lk = new CasinoKeypad(Btn, this, pre + "t.", 0, 0, 0);
            Leds.Add(lk);
            lk.BuildLed(Root, OnDesk(i, 0.075f, -0.215f) + n * 0.001f, -d, n, 0.17f, 0.13f);
            lk.LimText = "AUNT DOT'S CLOCK";
            Btn.Add(this, pre + "n0", Root, WorldButtonPose.Face(OnDesk(i, (NumU[0] + NumU[1]) * 0.5f, NumX0), n, -d), new ButtonOptions
            {
                Glyph = "0", Label = "BET ON 0", Color = new Rgba(0.15f, 0.6f, 0.3f), Size = new Vec3(0.068f, 0.028f, 0.15f), GlyphH = 0.045,
            });
            for (int k = 1; k < R.N; k++)
            {
                int row = k <= 9 ? 0 : 1;
                int col = (k - 1) % 9;
                Btn.Add(this, pre + "n" + k, Root, WorldButtonPose.Face(OnDesk(i, NumU[row], NumX0 + NumPitch * (col + 1)), n, -d), new ButtonOptions
                {
                    Glyph = k.ToString(), Label = "BET ON " + k, Color = R.IsRed(k) ? new Rgba(0.85f, 0.15f, 0.15f) : new Rgba(0.16f, 0.16f, 0.18f),
                    Size = new Vec3(0.068f, 0.028f, 0.068f), GlyphH = k < 10 ? 0.034 : 0.03,
                });
            }
            for (int k = 0; k < R.Outside.Length; k++)
            {
                var o = R.Outside[k];
                Btn.Add(this, pre + o[0], Root, WorldButtonPose.Face(OnDesk(i, OutU, NumX0 + 0.02f + OutPitch * k), n, -d), new ButtonOptions
                {
                    Glyph = o[1], Label = "BET ON " + o[1], Color = OutCol[k], Size = new Vec3(0.118f, 0.032f, 0.072f), GlyphH = o[1].Length > 3 ? 0.028 : 0.032,
                });
            }
            Btn.Add(this, pre + "spin", Root, WorldButtonPose.Face(OnDesk(i, 0.15f, 0.36f), n, -d), new ButtonOptions
            {
                Glyph = "SPIN NOW", Label = "SPIN NOW", Color = new Rgba(0.35f, 0.9f, 0.25f), Size = new Vec3(0.62f, 0.045f, 0.085f), GlyphH = 0.05,
            });
            if (!Bld.Draws)
                return;
            Bld.Box(Root, new Vec3(ConW - 0.04f, 0.8f, 0.26f), new Vec3(cc.X, L.C.Y + 0.4f, cc.Z), CasinoRoom.Panel, default, false);
            new KitBuilder(Root).Desk(cc, n, d, ConW, ConD).Done();
            // roulette.gd:254-264: what the bets pay, printed along the console
            var pays = Bld.LabelText(Root, "NUMBER PAYS 17:1     RED BLACK ODD EVEN 1-9 10-18 PAY 1:1 (0 TAKES THEM)", OnDesk(i, 0.066f, 0.36f) + n * 0.003f, 40,
                new Rgba(1, 0.85f, 0.5f), false, 0.017 / 40.0, 6, new Rgba(0.1f, 0.05f, 0.03f), 0.0, false);
            if (pays != null)
                pays.transform.localRotation = SmuckoDome.Game.World.WorldText.Facing(GdSpace.ToUnity(n), GdSpace.ToUnity(-d));
        }

        public override void ServerStart() => _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));

        // ------------------------------------------------------------------ betting (server)

        public override bool BettingOpen() => Phase == "bets";

        public override bool InRange(IPlayer p)
        {
            for (int i = 0; i < Cons; i++)
                if (Vec3.Distance(p.Position, ConC(i)) <= CasinoButtons.Reach + 0.3)
                    return true;
            return false;
        }

        public override bool Legal(string kind) => R.IsSquare(kind);

        public override void OnBet(int pid, string kind, long amount)
        {
            Timer = R.OnBet(Bets, pid, kind, (int)amount, Timer);
            BetsN++;
            _dirty = true;
            Casino.Game.Sfx("cs_chip_lay", SquarePos(kind), 0.8, 1.0);
        }

        public override bool ButtonEnabled(int pid, string bid)
        {
            var (i, k) = Split(bid);
            if (i < 0 || i >= Cons)
                return false;
            if (Kps[i].Handles(bid))
                return true;
            if (k == "spin")
                return Phase == "bets" && Timer > R.Hurry && Casino.HeldOn(Id, pid) > 0 && !ReadyToSpin.Contains(pid);
            return Phase == "bets";
        }

        /// <summary>roulette.gd:411-446 on_button.</summary>
        public override void OnButton(int pid, string bid)
        {
            var (i, k) = Split(bid);
            var kp = Kps[i];
            _conOf[pid] = i;
            if (kp.Handles(bid))
            {
                kp.K.OnKey(pid, bid, Chips(pid));
                return;
            }
            if (k == "spin")
            {
                if (Phase == "bets" && Timer > R.Hurry)
                {
                    ReadyToSpin.Add(pid);
                    kp.Flash(pid, "READY", new Rgba(0.5f, 1.0f, 0.45f), 1.5);
                    if (AllReady())
                    {
                        Timer = R.Hurry;
                        Hurried++;
                        _dirty = true;
                        Casino.Game.Sfx("bell", L.At(CasinoRoom.Wheel + new Vec3(2.5f, 1.5f, 0)), 0.8, 1.2);
                    }
                }
                return;
            }
            if (!R.IsSquare(k))
                return;
            long v = kp.K.Value(pid);
            if (!kp.K.Ok(pid, Chips(pid)))
            {
                kp.Flash(pid, v > Chips(pid) && v >= R.MinBet ? "NOT ENOUGH CHIPS" : GdFormat.F("BET %d-%d", R.MinBet, R.MaxBet));
                if (v > Chips(pid))
                    Casino.PityCheck(pid);
                return;
            }
            string err = Casino.TryBet(pid, Id, k, v);
            kp.K.Used(pid);
            if (err == "limit")
                kp.Flash(pid, "LIMIT " + ChipsRules.Fmt(Limit) + " ON THE TABLE");
            else if (err == "balance")
            {
                kp.Flash(pid, "NOT ENOUGH CHIPS");
                Casino.PityCheck(pid);
            }
            else if (err == "closed")
                kp.Flash(pid, "NO MORE BETS");
        }

        /// <summary>roulette.gd:449-453 all_ready.</summary>
        public bool AllReady()
        {
            if (!Casino.Escrow.TryGetValue(Id, out var es))
                return true;
            foreach (var kv in es)
                if (kv.Value > 0 && !ReadyToSpin.Contains((int)kv.Key))
                    return false;
            return true;
        }

        /// <summary>roulette.gd:460-487 tick.</summary>
        public override void Tick(double dt)
        {
            switch (Phase)
            {
                case "bets":
                    if (Timer >= 0.0)
                    {
                        Timer -= dt;
                        if (Timer <= 0.0)
                            Whistle();
                    }
                    break;
                case "spin":
                    Timer -= dt;
                    if (Timer <= 0.0)
                        Resolve();
                    break;
                case "show":
                    Timer -= dt;
                    if (Timer <= 0.0)
                    {
                        Phase = "bets";
                        Timer = -1.0;
                        _dirty = true;
                    }
                    break;
            }
            _sendT -= dt;
            _refreshT -= dt;
            if ((_dirty && _sendT <= 0.0) || _refreshT <= 0.0)
            {
                _dirty = false;
                _sendT = 0.15;
                _refreshT = 1.0;   // (the clock on the LEDs)
                var pb = R.PackedBets(Bets);
                if (!Same(pb, _betsSent))
                {
                    _betsSent = pb;
                    Bcast("_c_bets", BetsWire(pb));
                }
                Bcast("_c_state", State());
            }
        }

        static bool Same(List<int> a, List<int> b)
        {
            if (a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i] != b[i])
                    return false;
            return true;
        }

        static List<object?> BetsWire(List<int> pb)
        {
            var l = new List<object?>(pb.Count);
            foreach (var x in pb)
                l.Add((long)x);
            return l;
        }

        void Whistle()
        {
            Phase = "spin";
            Timer = R.SpinTime;
            Pocket = RigPocket >= 0 ? RigPocket : R.PickPocket(_rng);
            RigPocket = -1;
            ReadyToSpin.Clear();
            Spins++;
            Casino.Game.Sfx("whistle", L.At(CasinoRoom.Wheel + new Vec3(2.5f, 2, 0)), 1.2, 1.0);
            Bcast("_c_spin", (long)Pocket);
            _dirty = true;
        }

        /// <summary>roulette.gd:501-528 _resolve: every stack settled, each player's result on their console's LED.</summary>
        void Resolve()
        {
            Phase = "show";
            Timer = R.ShowTime;
            var won = new GdDict<int, long>();
            var staked = new GdDict<int, long>();
            foreach (var (pid, amt, pay, _) in R.Resolve(Bets, Pocket, Last))
            {
                Casino.Settle(Id, pid, amt, pay, false);
                won[pid] = won.Get(pid, 0) + pay;
                staked[pid] = staked.Get(pid, 0) + amt;
            }
            foreach (var pid in won.Keys())
            {
                Casino.Flush(pid);
                long net = won[pid] - staked[pid];
                var kp = Kps[_conOf.Get(pid, 0)];
                if (won[pid] > 0)
                {
                    kp.Flash(pid, "WIN " + ChipsRules.Fmt(won[pid]), new Rgba(0.5f, 1.0f, 0.45f), 4.0);
                    if (net >= 20 * 25)
                        Casino.Callout(GdFormat.F("%s won %s on the wheel!", Casino.Mode.PNameOf(pid), ChipsRules.Fmt(net)));
                }
                else
                    kp.Flash(pid, "LOSE " + ChipsRules.Fmt(staked[pid]), new Rgba(1, 0.4f, 0.35f), 3.0);
            }
            Casino.Game.Sfx(won.Count > 0 ? "cash" : "tick", L.At(CasinoRoom.Wheel + new Vec3(0, 1, 0)), 1.0, 1.0);
            _dirty = true;
        }

        /// <summary>roulette.gd:531-537 on_gone: bets still on the felt come back; once the ball's away they ride.</summary>
        public override bool OnGone(int pid)
        {
            if (Phase != "bets")
                return false;
            Bets.RemoveAll(b => b.Pid == pid);
            ReadyToSpin.Remove(pid);
            _dirty = true;
            return true;
        }

        public override void Teardown() => Bets.Clear();   // (casino.teardown refunds the escrow)

        GdDict<string, object?> State() => new GdDict<string, object?>
        {
            ["ph"] = Phase, ["t"] = Math.Round(Math.Max(Timer, 0.0), 1), ["last"] = BetsWire(Last), ["n"] = (long)(Phase == "show" ? Pocket : -1),
        };

        public override void OnJoin(int pid)
        {
            ToPeerMsg(pid, "_c_bets", BetsWire(R.PackedBets(Bets)));
            ToPeerMsg(pid, "_c_state", State());
        }

        // ------------------------------------------------------------------ client

        /// <summary>Client: the table state ("ph", "t", "last", "n") and the stacks [square, amount, pid].</summary>
        public GdDict<string, object?> Cs = new GdDict<string, object?>();
        public readonly List<(string Sq, long Amt, int Pid)> BetRows = new List<(string, long, int)>();
        /// <summary>Client: the spin under way (SpinT &gt;= 0: seconds into it; the view turns the wheel and drops the ball).</summary>
        public double SpinT = -1.0;
        public int SpinPocket;
        public int SpinsSeen;

        int MeId => Casino.Game.Net.MyId;
        string Ph => Cs.Get("ph", "bets") as string ?? "bets";

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_state":
                    if (a[0] is GdDict<string, object?> s)
                        Cs = s;
                    break;
                case "_c_bets":
                    BetRows.Clear();
                    if (a[0] is System.Collections.IList pb)
                        for (int k = 0; k + 2 < pb.Count; k += 3)
                            BetRows.Add((R.SquareOf((int)I(pb[k])), I(pb[k + 1]), (int)I(pb[k + 2])));
                    break;
                case "_c_spin":
                    SpinT = 0.0;
                    _w0 = _wheelA;
                    SpinPocket = (int)I(a[0]);
                    SpinsSeen++;
                    if (!Casino.Game.Roster.Dedicated)
                        SmuckoDome.Game.Audio.AudioSystem.At("cs_roulette", L.At(CasinoRoom.Wheel + new Vec3(0, 1, 0)), 1.0, 1.0);
                    break;
            }
        }

        public override void ClientTick(double dt)
        {
            if (SpinT >= 0.0)
            {
                SpinT += dt;
                if (SpinT > R.SpinTime + R.ShowTime)
                    SpinT = -1.0;
            }
            WheelFrame(dt);
            DrawLeds();
        }

        /// <summary>roulette.gd:683-708 _draw_leds: SPIN IN 12 / PLACE BETS / NO MORE BETS / 17 RED, and YOURS (my chips riding).</summary>
        void DrawLeds()
        {
            string ph = Ph;
            string txt;
            var col = new Rgba(1, 0.85f, 0.3f);
            if (ph == "bets")
            {
                double tl = F(Cs.Get("t", 0.0));
                txt = tl > 0.0 ? "SPIN IN " + (long)Math.Ceiling(tl) : "PLACE BETS";
                if (tl > 0.0 && tl <= R.Hurry)
                    col = new Rgba(1, 0.4f, 0.3f);
            }
            else if (ph == "spin")
            {
                txt = "NO MORE BETS";
                col = new Rgba(1, 0.5f, 0.3f);
            }
            else
            {
                int n = (int)I(Cs.Get("n", 0L));
                txt = n + " " + (n == 0 ? "GREEN" : (R.IsRed(n) ? "RED" : "BLACK"));
                col = n == 0 ? new Rgba(0.4f, 1, 0.5f) : (R.IsRed(n) ? new Rgba(1, 0.35f, 0.3f) : new Rgba(0.9f, 0.9f, 0.9f));
            }
            long mine = 0;
            foreach (var b in BetRows)
                if (b.Pid == MeId)
                    mine += b.Amt;
            if (mine > 0 && ph != "show")
                txt += "\nYOURS " + ChipsRules.Fmt(mine);
            foreach (var lk in Leds)
            {
                if (lk.Status == txt && lk.StatusCol.Equals(col))
                    continue;
                lk.Status = txt;
                lk.StatusCol = col;
                lk.Redraw(0);
            }
        }

        public override Vec3? FxPos(int pid) => L.At(CasinoRoom.Wheel + new Vec3(0, 1.5f, 1.0f));

        /// <summary>roulette.gd:718-731 focus_xf: looking down on the wheel while it spins (only while you play here), else at your
        /// eyes over the console you last pressed.</summary>
        public override CasinoFocus? FocusXf(IPlayer p)
        {
            var d = p.Position - L.C;
            bool near = Math.Abs(d.X - CasinoRoom.RouTable.X) < CasinoRoom.RouSize.X * 0.5f + 1.5f && d.Z > CasinoRoom.Wheel.Z - CasinoRoom.PlatformR - 1.0f
                && d.Z < CasinoRoom.RouTable.Z + CasinoRoom.RouSize.Y * 0.5f + 2.5f;
            if (Ph != "bets" && near && Btn.Engaged(Id, 1.5))
            {
                var pos = L.At(CasinoRoom.Wheel + new Vec3(0, 4.6f, 4.4f));
                return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(L.At(CasinoRoom.Wheel + new Vec3(0, 0.5f, 0.4f)) - pos), Key = "wheel" };
            }
            var lp = Btn.LastPress;
            if (!Btn.Engaged(Id) || lp == null)
                return null;
            int i = Split(lp.Value.Bid).I;
            if (i < 0 || i >= Cons)
                return null;
            var c = ConC(i);
            var at = c + new Vec3(0, 0.95f, 0.95f);
            return new CasinoFocus { Pos = at, Fw = Vec3.Normalize(c + new Vec3(0, -0.12f, -0.45f) - at), Look = true, Key = i.ToString() };
        }

        /// <summary>roulette.gd:734-744 button_lit: bets only between spins; SPIN NOW only with a bet of mine down.</summary>
        public override bool ButtonLit(string bid)
        {
            var (i, k) = Split(bid);
            if (i < 0 || i >= Cons)
                return false;
            if (Kps[i].Handles(bid))
                return true;
            if (k == "spin")
                return Ph == "bets" && F(Cs.Get("t", 0.0)) > R.Hurry && Riding() > 0;
            return Ph == "bets";
        }
    }
}
