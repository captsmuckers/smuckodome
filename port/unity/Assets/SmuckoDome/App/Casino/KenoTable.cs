using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.WorldButtons;
using K = SmuckoDome.Core.Casino.KenoRules;
using W = SmuckoDome.Core.Casino.WingMachineRules;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/keno.gd (P4-CAS-45, over Core <see cref="KenoRules"/>): KENO, in the Rec Room on the west wall: a
    /// cabinet with a slanted board of 40 number buttons. Pick up to 10 (press again to un-pick), or QUICK PICK, CLEAR; type a
    /// bet, PLAY. The draw (10 of 40) is made on the server at PLAY, sent with ONE event ("_c_draw": the draw and the picks),
    /// and paid when the last ball lands (DRAW_T = 4.7 s; the bet's in escrow; walking away pays the draw at once). The
    /// board's colours, the ten tray balls and the bubble are the PC's view (the pay table and the LED are drawn here): it reads <see cref="NumCol"/>,
    /// <see cref="BallsOut"/>, <see cref="Anim"/>, <see cref="PayLines"/> and the LED.
    /// </summary>
    public sealed class KenoTable : WingMachine
    {
        public const string Tid = "keno";
        public override string Id => Tid;
        // keno.gd:208-211 the number board (machine space)
        public static readonly Vec3 Board = new Vec3(0.22f, 1.43f, 0.0f);
        public const double BoardTilt = 50.0;
        public const int Cols = 8;
        public const float Pitch = 0.1f;
        public static readonly Rgba CFree = new Rgba(0.95f, 0.93f, 0.86f), CPick = new Rgba(0.35f, 0.65f, 1.0f), CHit = new Rgba(1.0f, 0.78f, 0.1f),
            ColDrawn = new Rgba(0.85f, 0.5f, 0.95f);

        public sealed class Round
        {
            public int Pid, Bet, Step, Hits;
            public double Mult = 1.0, T;
            public List<int> Picks = new List<int>(), Drawn = new List<int>();
        }

        /// <summary>Server: the player's numbers (1..40), kept between rounds; the live round (null = none).</summary>
        public readonly List<int> Picks = new List<int>();
        public Round? Rnd;
        /// <summary>Labs: the next draw.</summary>
        public readonly List<int> Force = new List<int>();

        public KenoTable()
        {
            Spot = CasinoRoom.Keno;
            Yaw = 0.0;
            Title = "KENO";
            Tint = new Rgba(0.15f, 0.3f, 0.95f);
        }

        /// <summary>casino_layout's walk-up zone (Godot area 196).</summary>
        public static bool AtMachine(Vec3 pos) => ZoneAt(CasinoRoom.Keno, 0.0, 1.5f, pos);

        /// <summary>keno.gd:50-62 roll_draw.</summary>
        List<int> RollDraw()
        {
            if (Force.Count > 0)
            {
                var f = new List<int>(Force);
                Force.Clear();
                return f;
            }
            return K.RollDraw(Rng);
        }

        // ------------------------------------------------------------------ the round

        protected override WingRound? Live() => Rnd == null ? null : new WingRound { Pid = Rnd.Pid, Bet = Rnd.Bet, Mult = Rnd.Mult, Step = Rnd.Step };

        protected override void SetMult(double m)
        {
            if (Rnd != null)
                Rnd.Mult = m;
        }

        protected override void DropRound() => Rnd = null;

        protected override bool Can(int pid, string bid) => K.Can(Picks, bid, Rnd != null);

        /// <summary>keno.gd:121-138 act.</summary>
        protected override void Act(int pid, string bid)
        {
            if (bid == "play")
            {
                if (Picks.Count == 0)
                {
                    Kp.Flash(pid, "PICK NUMBERS");
                    return;
                }
                Play(pid);
                return;
            }
            K.Act(Picks, bid, Rng);
            Dirty = true;
        }

        /// <summary>keno.gd:141-144: a new player starts with a clean board.</summary>
        public override void OnButton(int pid, string bid)
        {
            if (Player != pid && Rnd == null)
                Picks.Clear();
            base.OnButton(pid, bid);
        }

        /// <summary>keno.gd:147-154 begin: the draw is decided now (walking away still pays it).</summary>
        protected override void Begin(int pid, int bet)
        {
            var d = RollDraw();
            int h = K.Hits(Picks, d);
            Rnd = new Round { Pid = pid, Bet = bet, Picks = new List<int>(Picks), Drawn = d, Hits = h, T = 0.0, Step = 1, Mult = K.PayMult(Picks.Count, h) };
            Bcast("_c_draw", Wire(d), Wire(Picks));
        }

        static List<object?> Wire(List<int> l)
        {
            var o = new List<object?>(l.Count);
            foreach (int x in l)
                o.Add((long)x);
            return o;
        }

        protected override void GameTick(double dt)
        {
            if (Rnd == null)
                return;
            Rnd.T += dt;
            if (Rnd.T >= K.DrawT)
                Finish();
        }

        void Finish()
        {
            if (Rnd == null)
                return;
            if (Rnd.Mult > 0.0)
                CashOut("draw");
            else
                Bust("draw");
        }

        /// <summary>keno.gd:176-177: walking away pays the draw.</summary>
        public override void WalkAway(bool quiet = false)
        {
            if (Rnd == null)
                return;
            if (Rnd.Mult > 0.0)
                CashOut("draw", quiet);
            else
                Bust("draw");
        }

        protected override void View(GdDict<string, object?> v)
        {
            v["picks"] = Wire(Picks);
            if (Rnd != null)
            {
                v["drawn"] = Wire(Rnd.Drawn);
                v["hits"] = (long)Rnd.Hits;
            }
        }

        public override void Teardown()
        {
            base.Teardown();
            Picks.Clear();
        }

        public static KenoRtp LabRtp(int n, long seed = 41) => K.LabRtp(n, seed);

        protected override Vec3 CamFrom() => new Vec3(2.8f, 1.95f, 0.0f);
        protected override Vec3 CamTo() => new Vec3(0.25f, 1.45f, 0.0f);

        // ------------------------------------------------------------------ build (every peer)

        public static Vec3 BoardN() => new Vec3((float)Math.Sin(BoardTilt * Math.PI / 180.0), (float)Math.Cos(BoardTilt * Math.PI / 180.0), 0);
        /// <summary>Down the board, toward the player.</summary>
        public static Vec3 BoardD() => new Vec3((float)Math.Cos(BoardTilt * Math.PI / 180.0), -(float)Math.Sin(BoardTilt * Math.PI / 180.0), 0);

        /// <summary>keno.gd:228-232 num_pos (machine space).</summary>
        public static Vec3 NumPos(int x)
        {
            int i = x - 1, col = i % Cols, row = i / Cols;
            return Board + new Vec3(0, 0, (Cols - 1) * 0.5f * Pitch - col * Pitch) + BoardD() * ((row - 2) * Pitch);
        }

        /// <summary>keno.gd:326 _tray: where ball i rests (machine space).</summary>
        public static Vec3 Tray(int i) => new Vec3(0.12f, 1.96f, 0.63f - i * 0.14f);

        /// <summary>keno.gd:235-260 build_game: the 40 numbers, PLAY / QUICK PICK / CLEAR, the cabinet's colliders; a
        /// placeholder body, the status LED and the pay table sign (the PC's view draws the board's slab, the tray, the bubble).</summary>
        protected override void BuildGame()
        {
            var n = BoardN();
            for (int x = 1; x <= K.N; x++)
                MBtn("n" + x, NumPos(x), n, -BoardD(), new ButtonOptions { Glyph = x.ToString(), Label = "NUMBER " + x, Color = CFree, Size = new Vec3(0.082f, 0.03f, 0.082f), GlyphH = 0.042 });
            DeskBtn("play", 0.05, -0.04, new ButtonOptions { Glyph = "PLAY", Label = "PLAY BUTTON", Color = new Rgba(0.35f, 0.9f, 0.3f), Size = new Vec3(0.3f, 0.05f, 0.24f), GlyphH = 0.08 });
            DeskBtn("quick", -0.1, -0.44, new ButtonOptions { Glyph = "QUICK PICK", Label = "QUICK PICK", Color = new Rgba(1.0f, 0.75f, 0.15f), Size = new Vec3(0.36f, 0.045f, 0.12f), GlyphH = 0.045 });
            DeskBtn("clear", 0.12, -0.44, new ButtonOptions { Glyph = "CLEAR", Label = "CLEAR PICKS", Color = new Rgba(0.92f, 0.22f, 0.2f), Size = new Vec3(0.36f, 0.045f, 0.12f), GlyphH = 0.05 });
            // (the cabinet's shape: one 0.8 m deep box stuck out in front of the tilted board and blocked the top rows' sight)
            MCollider(new Vec3(0.8f, 1.05f, 1.6f), new Vec3(0, 0.525f, 0));
            MCollider(new Vec3(0.45f, 1.75f, 1.6f), new Vec3(-0.18f, 1.9f, 0));
            if (!Bld.Draws)
                return;
            Bld.Box(Mroot, new Vec3(0.8f, 1.05f, 1.6f), new Vec3(0, 0.52f, 0), Dark(Tint, 0.25f), default, false);
            Bld.Box(Mroot, new Vec3(0.45f, 1.75f, 1.6f), new Vec3(-0.18f, 1.9f, 0), Dark(Tint, 0.25f), default, false);
            Bld.Box(Mroot, new Vec3(0.62f, 0.4f, 0.95f), Board - n * 0.2f, new Rgba(0.06f, 0.05f, 0.12f), new Vec3(0, 0, -(float)BoardTilt), false);
            Bld.Box(Mroot, new Vec3(0.6f, 0.45f, 1.7f), new Vec3(-0.1f, 3.0f, 0), new Rgba(0.08f, 0.06f, 0.14f), default, false);
            CasinoRoom.Neon(Mroot, "KENO", new Vec3(0.21f, 3.0f, 0), 120, new Rgba(0.45f, 0.85f, 1.0f), 90f);   // (keno.gd:263)
            BuildLed(new Vec3(0.08f, 2.3f, 0), 1.2f, 0.26f);   // (keno.gd:264)
            // keno.gd:313-323: the pay table, a sign on the cabinet's right (Draw fills it from PayLines)
            Bld.Box(Mroot, new Vec3(0.04f, 0.9f, 0.36f), new Vec3(0.06f, 1.0f + 0.45f + 0.05f, -0.62f), new Rgba(0.05f, 0.04f, 0.08f), default, false);
            _payT = Bld.LabelText(Mroot, PayLines, new Vec3(0.085f, 1.5f, -0.65f), 40, new Rgba(1, 0.9f, 0.5f), false, 0.001, 0, null, 90.0, false);
            // keno.gd:266-286: the ten tray balls, each with its number on the side facing out (hidden until drawn)
            for (int i = 0; i < K.Draw; i++)
            {
                var b = new UnityEngine.GameObject("keno ball " + i).transform;
                b.SetParent(Mroot, false);
                b.localPosition = SmuckoDome.Game.Space.GdSpace.ToUnity(Tray(i));
                var sp = SmuckoDome.Game.World.Mats.Prim(UnityEngine.PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(sp.GetComponent<UnityEngine.Collider>());
                sp.transform.SetParent(b, false);
                sp.transform.localScale = UnityEngine.Vector3.one * 0.124f;
                var r = sp.GetComponent<UnityEngine.Renderer>();
                r.sharedMaterial = BallPlain;
                var l = Bld.LabelText(b, "", new Vec3(0.064f, 0, 0), 48, new Rgba(0.1f, 0.08f, 0.1f), false, 0.0013, 0, null, 90.0, false);
                b.gameObject.SetActive(false);
                _balls.Add((b, r, l));
            }
            // keno.gd:287-310: the bubble, a glass dome with balls tumbling in it during a draw
            var dome = SmuckoDome.Game.World.Mats.Prim(UnityEngine.PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(dome.GetComponent<UnityEngine.Collider>());
            dome.name = "keno bubble";
            dome.transform.SetParent(Mroot, false);
            dome.transform.localPosition = SmuckoDome.Game.Space.GdSpace.ToUnity(BubbleAt);
            dome.transform.localScale = UnityEngine.Vector3.one * 0.64f;
            var gm = SmuckoDome.Game.World.Mats.Lit(new UnityEngine.Color(0.75f, 0.9f, 1.0f, 0.22f), "keno glass");
            gm.SetFloat("_Smoothness", 0.95f);
            dome.GetComponent<UnityEngine.Renderer>().sharedMaterial = gm;
            var cols = new[] { new Rgba(1, 0.4f, 0.4f), new Rgba(1, 0.85f, 0.3f), new Rgba(0.4f, 0.75f, 1.0f) };
            for (int k = 0; k < 9; k++)
            {
                var bb = SmuckoDome.Game.World.Mats.Prim(UnityEngine.PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(bb.GetComponent<UnityEngine.Collider>());
                bb.transform.SetParent(dome.transform, false);
                bb.transform.localScale = UnityEngine.Vector3.one * (0.1f / 0.64f);   // (radius 0.05 inside the 0.64 m dome)
                SmuckoDome.Game.World.Mats.SetColor(bb.GetComponent<UnityEngine.Renderer>(), cols[k % 3].ToUnity());
                _bubble.Add(bb.transform);
            }
            _dome = dome;
            dome.SetActive(false);
        }

        static readonly Vec3 BubbleAt = new Vec3(-0.1f, 2.88f, 0.58f);
        readonly List<(UnityEngine.Transform B, UnityEngine.Renderer R, SmuckoDome.Game.World.WorldText? L)> _balls = new List<(UnityEngine.Transform, UnityEngine.Renderer, SmuckoDome.Game.World.WorldText?)>();
        readonly List<UnityEngine.Transform> _bubble = new List<UnityEngine.Transform>();
        UnityEngine.GameObject? _dome;
        static UnityEngine.Material? _ballPlain, _ballHit;
        static UnityEngine.Material BallPlain => _ballPlain != null ? _ballPlain : (_ballPlain = SmuckoDome.Game.World.Mats.Lit(new UnityEngine.Color(0.97f, 0.95f, 0.9f), "keno ball"));
        static UnityEngine.Material BallHit => _ballHit != null ? _ballHit : (_ballHit = SmuckoDome.Game.World.Mats.Glowing(CHit.ToUnity(), CHit.ToUnity() * 1.2f, "keno ball hit"));
        /// <summary>Per drawn ball: seconds since it left the bubble (its drop and pop), -1 = resting.</summary>
        readonly double[] _ballT = new double[K.Draw];

        /// <summary>keno.gd:452-457 tween: from the bubble to the tray in 0.25 s (quad in), then a pop (1.4 on a hit) over 0.2 s.</summary>
        void BallFrame(int i, double dt)
        {
            if (i >= _balls.Count || _ballT[i] < 0)
                return;
            _ballT[i] += dt;
            double t = _ballT[i];
            var (b, _, _) = _balls[i];
            bool hit = i < BallsOut.Count && BallsOut[i].Hit;
            float u = (float)Math.Min(1.0, t / 0.25);
            b.localPosition = UnityEngine.Vector3.LerpUnclamped(SmuckoDome.Game.Space.GdSpace.ToUnity(BubbleAt), SmuckoDome.Game.Space.GdSpace.ToUnity(Tray(i)), u * u);
            float s = 1f;
            if (t > 0.25 && t <= 0.33)
                s = UnityEngine.Mathf.Lerp(1f, hit ? 1.4f : 1f, (float)((t - 0.25) / 0.08));
            else if (t > 0.33 && t <= 0.45)
                s = UnityEngine.Mathf.Lerp(hit ? 1.4f : 1f, 1f, (float)((t - 0.33) / 0.12));
            b.localScale = UnityEngine.Vector3.one * s;
            if (t > 0.45)
                _ballT[i] = -1;
        }

        /// <summary>The drawn pay table (null where nothing draws).</summary>
        SmuckoDome.Game.World.WorldText? _payT;

        // ------------------------------------------------------------------ client

        public readonly List<int> CPicks = new List<int>();
        public readonly List<int> CDrawn = new List<int>();

        /// <summary>The draw playing on this client (keno.gd _anim; null = none): seconds in, the draw, the picks, balls out.</summary>
        public sealed class DrawAnim
        {
            public double T;
            public List<int> Drawn = new List<int>(), Picks = new List<int>();
            public int Shown;
            public long Bet;
        }

        public DrawAnim? Anim;
        List<int> _lastDrawn = new List<int>(), _lastPicks = new List<int>();
        /// <summary>The balls in the tray now (in order; Hit = one of the picks): the PC drops each from the bubble as it comes.</summary>
        public readonly List<(int X, bool Hit)> BallsOut = new List<(int, bool)>();
        /// <summary>The pay table on the cabinet for the picks now ("PAYS (x BET)" + lines).</summary>
        public string PayLines = "";
        readonly Rgba[] _numCol = new Rgba[K.N + 1];

        /// <summary>keno.gd _tone: number x's colour now (free / picked / hit / drawn).</summary>
        public Rgba NumCol(int x) => x >= 1 && x <= K.N ? _numCol[x] : CFree;

        static void Read(object? v, List<int> into)
        {
            into.Clear();
            if (v is System.Collections.IList l)
                foreach (var o in l)
                    into.Add((int)I(o));
        }

        protected override void ReadView(GdDict<string, object?> s)
        {
            Read(s.Get("picks", null), CPicks);
            Read(s.Get("drawn", null), CDrawn);
        }

        protected override void OnGameMsg(string op, List<object?> a)
        {
            if (op != "_c_draw")
                return;
            var an = new DrawAnim { Bet = CBet };
            Read(a[0], an.Drawn);
            Read(a[1], an.Picks);
            Anim = an;
            BallsOut.Clear();
            foreach (var (b, _, _) in _balls)
                b.gameObject.SetActive(false);
            Sound("slot_spin", new Vec3(0, 2.9f, 0.58f), 0.6, 1.3);
            Draw();
        }

        protected override bool Lit(string bid)
        {
            bool on = COn || Anim != null;
            if (bid.StartsWith("n", StringComparison.Ordinal))
                return !on && (CPicks.Contains((int)GdVar.Int(bid.Substring(1))) || CPicks.Count < K.MaxPicks);
            if (bid == "play")
                return !on && CPicks.Count > 0;
            return !on;
        }

        public override string HoverLabel(string bid)
        {
            if (bid.StartsWith("n", StringComparison.Ordinal))
            {
                int x = (int)GdVar.Int(bid.Substring(1));
                bool mine = Anim == null ? CPicks.Contains(x) : Anim.Picks.Contains(x);
                if (Anim != null)
                    return x + " · " + (ShownDrawn().Contains(x) ? (mine ? "HIT!" : "DRAWN") : (mine ? "YOUR PICK" : "NOT PICKED"));
                return (mine ? "UN-PICK " : "PICK ") + x;
            }
            if (bid == "play")
            {
                int k = CPicks.Count;
                return k > 0 ? "PLAY " + k + " NUMBER" + (k == 1 ? "" : "S") : "PICK NUMBERS FIRST";
            }
            return "";
        }

        /// <summary>keno.gd:379-384 _shown_drawn: the balls out so far, or the last draw while the picks haven't changed.</summary>
        List<int> ShownDrawn()
        {
            if (Anim == null)
            {
                bool same = _lastDrawn.Count > 0 && CPicks.Count == _lastPicks.Count && CPicks.TrueForAll(x => _lastPicks.Contains(x));
                return same ? _lastDrawn : new List<int>();
            }
            return Anim.Drawn.GetRange(0, Math.Min(Anim.Shown, Anim.Drawn.Count));
        }

        /// <summary>keno.gd:387-417 draw.</summary>
        protected override void Draw()
        {
            var p = Anim == null ? CPicks : Anim.Picks;
            var dn = ShownDrawn();
            for (int x = 1; x <= K.N; x++)
                _numCol[x] = p.Contains(x) ? (dn.Contains(x) ? CHit : CPick) : (dn.Contains(x) ? ColDrawn : CFree);
            int k = p.Count;
            string txt = "PAYS (x BET)\n";
            if (k == 0)
                txt += "\nPICK 1-10\nNUMBERS\n\n1 PICK:\n1 HIT x3.8\n\n10 PICKS:\n10 HITS\nx3000";
            else
            {
                txt += k + " PICK" + (k == 1 ? "" : "S") + "\n";
                for (int h = k; h >= 0; h--)
                {
                    double m = K.PayMult(k, h);
                    if (m > 0.0)
                        txt += h + " HIT" + (h == 1 ? " " : "S") + "  x" + (m == Math.Floor(m) ? GdFormat.Str((long)m) : GdFormat.Str(m)) + "\n";
                }
            }
            PayLines = txt;
            if (_payT != null)
                _payT.Text = txt;
            if (Anim != null)
                LedSet("BET " + W.Fmt(CBet != 0 ? CBet : Anim.Bet) + "   " + k + " PICKS\nHITS " + K.Hits(p, dn), new Rgba(0.45f, 1.0f, 0.55f));
            else if (k > 0)
                LedIdle(k + " PICK" + (k == 1 ? "" : "S"), new Rgba(1.0f, 0.85f, 0.35f));
            else
                LedIdle("PICK UP TO 10\nNUMBERS", new Rgba(1.0f, 0.85f, 0.35f));
        }

        /// <summary>keno.gd:430-463 _process: the balls come out one every BALL_T.</summary>
        protected override void GameClientTick(double dt)
        {
            if (Anim == null)
            {
                if (_dome != null)
                    _dome.SetActive(false);
                return;
            }
            Anim.T += dt;
            if (_dome != null)
            {
                _dome.SetActive(true);
                for (int k = 0; k < _bubble.Count; k++)
                {
                    double a = Anim.T * (6.0 + k) + k * 1.7;   // (dome-local, metres / 0.64)
                    _bubble[k].localPosition = SmuckoDome.Game.Space.GdSpace.ToUnity(new Vec3((float)(Math.Sin(a * 1.3) * 0.18), (float)(Math.Cos(a) * 0.17), (float)(Math.Cos(a * 0.7 + k) * 0.18))) / 0.64f;
                }
            }
            for (int i = 0; i < _balls.Count; i++)
                BallFrame(i, dt);
            int shown = Math.Min(K.Draw, (int)(Anim.T / K.BallT));
            if (shown != Anim.Shown)
            {
                for (int i = Anim.Shown; i < shown && i < Anim.Drawn.Count; i++)
                {
                    int x = Anim.Drawn[i];
                    bool hit = Anim.Picks.Contains(x);
                    BallsOut.Add((x, hit));
                    if (i < _balls.Count)
                    {
                        var (b, r, l) = _balls[i];
                        if (l != null)
                            l.Text = x.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        r.sharedMaterial = hit ? BallHit : BallPlain;
                        b.gameObject.SetActive(true);
                        _ballT[i] = 0.0;
                        BallFrame(i, 0.0);
                    }
                    Sound(hit ? "bell" : "clink", Tray(i), hit ? 0.5 : 0.4, 1.0 + 0.04 * i);
                }
                Anim.Shown = shown;
                Draw();
            }
            if (Anim.T > K.DrawT + 0.6 && !COn)
            {
                _lastDrawn = Anim.Drawn;
                _lastPicks = Anim.Picks;
                Anim = null;
                Draw();
            }
        }

        /// <summary>keno.gd:470-480 ended: the show waits for the last ball.</summary>
        protected override void OnEnded(string why, long pay, double mult)
        {
            After(Math.Max(0.0, K.DrawT - (Anim?.T ?? K.DrawT)), () =>
            {
                var p = Anim?.Picks ?? _lastPicks;
                var d = Anim?.Drawn ?? _lastDrawn;
                int h = K.Hits(p, d);
                ShowEnd(why, pay, mult, h + " HIT" + (h == 1 ? "" : "S"));
                if (pay > 0)
                    LedHold(h + " HITS  WIN " + W.Fmt(pay) + "\n" + MultX(mult), new Rgba(1.0f, 0.9f, 0.3f));
                else
                    LedHold(h + " HIT" + (h == 1 ? "" : "S") + "\nNO WIN", new Rgba(1.0f, 0.45f, 0.35f));
            });
        }
    }
}
