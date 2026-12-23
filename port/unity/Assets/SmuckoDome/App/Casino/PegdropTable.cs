using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using P = SmuckoDome.Core.Casino.PegdropRules;
using Bld = SmuckoDome.Game.World.Build;
using GdSpace = SmuckoDome.Game.Space.GdSpace;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/pegdrop.gd (P4-CAS-32, over Core <see cref="PegdropRules"/>): THE PEG DROP, a 9 m peg board in the
    /// north-east corner played with a big glossy bowling ball. From the STAND in front of the board (machine buttons, no
    /// floor pad): type a bet (25 to 100), pick where it goes in with the five DROP AT buttons ("at0".."at4"), press DROP: the
    /// bet buys a ball that bounces down the pegs into one of 7 slots (0x 1x 3x 10x 3x 1x 0x; the odds don't depend on where
    /// it goes in). Several people can drop at once (each ball in its own lane through the glass box); every ball is its
    /// buyer's alone (fair play: nobody touches it). Drunk hands wobble the drop point.
    /// The server rolls the slot (Core RollSlot), picks from a launch cache (below: plain C#, pegdrop.gd:368-402) a simulated
    /// launch from that part of the top that really ends there, and sends ONE packed int ("_c_drop"); every client runs the
    /// same Core Sim. Chips are paid when the ball lands. The board, glass, pegs, slots, dropper rail, the bowling balls and
    /// the marker are the PC's view card; the state they read is <see cref="Balls"/> / <see cref="Drawn"/>,
    /// <see cref="MarkerOn"/> / <see cref="MarkerPos"/>.
    /// </summary>
    public sealed class PegdropTable : CasinoTable
    {
        public const string Tid = "pegdrop";
        public override string Id => Tid;
        public const float Depth = 1.1f, Tilt = 32.0f, StandW = 1.52f, StandD = 0.46f, PosA0 = -0.06f, PosPitch = 0.125f;
        /// <summary>pegdrop.gd:45 (z offsets in the glass box: concurrent balls pass each other).</summary>
        public static readonly float[] Lanes = { 0.0f, -0.24f, 0.24f, -0.12f };

        public sealed class Flight
        {
            public int Pid, Slot;
            public long Stake;
            public double Land;
        }

        /// <summary>pegdrop.gd:58 st (labs).</summary>
        public sealed class Stats
        {
            public int Drops, Landed, Sims, Misfit, Shifted;
            public long Paid, Staked;
            public readonly int[] Slots = new int[7];
            public double MaxShift, MaxRide;
        }

        // ------------------------------------------------------------------ server state
        public readonly List<Flight> Flying = new List<Flight>();
        /// <summary>Server: the launch cache, per start bin, per slot: [lu, lv, seed, t].</summary>
        public readonly List<List<(int Lu, int Lv, int Sd, double T)>[]> Cache = new List<List<(int, int, int, double)>[]>();
        public readonly GdDict<int, int> PosOf = new GdDict<int, int>();
        public CasinoKeypad Kp = null!;
        public CasinoKeypad InfoLed = null!;
        readonly GdDict<int, double> _cool = new GdDict<int, double>();
        GodotRng _rng = new GodotRng(1);
        double _now, _dropU = -1.0;
        int _warm, _lane;
        /// <summary>Labs: the next drop lands here (-1 = the roll's).</summary>
        public int ForceSlot = -1;
        public readonly Stats St = new Stats();

        public PegdropTable()
        {
            Steps = Array.Empty<long>();
            BetMin = P.MinBet;
            BetMax = P.MaxBet;
            Limit = P.Limit;   // (a few balls of yours in the air at once)
        }

        // ------------------------------------------------------------------ geometry (world, Godot space)

        public static float X0() => CasinoRoom.Peg.X - (float)P.W * 0.5f;
        public static float BoardZ() => CasinoRoom.Peg.Z;
        public static Vec3 PadPos() => L.At(new Vec3(CasinoRoom.Peg.X, 0, BoardZ() + Depth * 0.5f + 0.55f));
        public static Vec3 StandC() => L.At(new Vec3(CasinoRoom.Peg.X, 0.98f, BoardZ() + Depth * 0.5f + 0.5f));
        public static Vec3 DeskN() => new Vec3(0, MathF.Cos(Tilt * MathF.PI / 180f), MathF.Sin(Tilt * MathF.PI / 180f));
        public static Vec3 DeskD() => new Vec3(0, -MathF.Sin(Tilt * MathF.PI / 180f), MathF.Cos(Tilt * MathF.PI / 180f));
        /// <summary>pegdrop.gd:112 on_desk: u toward the player, a across (+ = the player's right = +X).</summary>
        public static Vec3 OnDesk(float u, float a) => StandC() + DeskD() * u + new Vec3(a, 0, 0);
        /// <summary>pegdrop.gd:116 stand_spot: where you stand to play (casino_layout's spin_to_pegdrop measures to it).</summary>
        public static Vec3 StandSpot() { var c = StandC(); return new Vec3(c.X, L.C.Y, c.Z + 0.75f); }

        /// <summary>pegdrop.gd:88-90 on_pad: in front of the stand (casino_layout, Godot area 144).</summary>
        public static bool OnPad(Vec3 pos)
        {
            var d = pos - StandSpot();
            return Math.Abs(d.X) < 0.8f && d.Z > -0.3f && d.Z < 0.6f && d.Y < 2.0f;
        }

        /// <summary>pegdrop.gd:193-195 watching: close enough to the board to keep watching your ball.</summary>
        public static bool Watching(Vec3 pos)
        {
            var d = pos - PadPos();
            return Math.Abs(d.X) < P.W * 0.5 + 1.0 && d.Z > -0.8f && d.Z < 2.5f && d.Y < 2.5f;
        }

        /// <summary>pegdrop.gd:204 board_point: a board point (u from the left edge, v up) in world space, at lane k's depth.</summary>
        public static Vec3 BoardPoint(Vec2 uv, int lane = 0) => L.At(new Vec3(X0() + uv.X, uv.Y, BoardZ() + Lanes[lane % Lanes.Length]));

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>pegdrop.gd:407-417 build: the glass box (solid: nobody climbs in), then the stand. The board, pegs, slots and
        /// sign are the PC's view (a placeholder back panel here).</summary>
        public override void Build()
        {
            P.Pegs();
            var c = L.At(new Vec3(CasinoRoom.Peg.X, 0, BoardZ()));
            float w = (float)P.W, h = (float)P.H, bz = c.Z;
            Bld.Collider(Root, new Vec3(w + 0.4f, h + 1.0f, 0.1f), new Vec3(c.X, (h + 1.0f) * 0.5f + c.Y, bz + Depth * 0.5f + 0.05f));
            Bld.Collider(Root, new Vec3(w + 0.4f, h + 1.0f, 0.1f), new Vec3(c.X, (h + 1.0f) * 0.5f + c.Y, bz - Depth * 0.5f - 0.05f));
            foreach (float s in new[] { -1f, 1f })
                Bld.Collider(Root, new Vec3(0.15f, h + 1.0f, Depth + 0.2f), new Vec3(c.X + s * (w * 0.5f + 0.075f), (h + 1.0f) * 0.5f + c.Y, bz));
            if (Bld.Draws)
            {
                // pegdrop.gd:418-457 _look (origin = the bottom centre of the board): the back, the glass front the pays sit on,
                // the brass sides and dropper rail, the slots' floors and dividers, the name in neon, the pegs
                Bld.Box(Root, new Vec3(w + 0.4f, h + 0.6f, 0.06f), c + new Vec3(0, (h + 0.6f) * 0.5f, -Depth * 0.5f - 0.05f), new Rgba(0.2f, 0.12f, 0.25f), default, false);
                Bld.Box(Root, new Vec3(w + 0.4f, h + 0.6f, 0.03f), c + new Vec3(0, (h + 0.6f) * 0.5f, Depth * 0.5f + 0.05f), new Rgba(0.8f, 0.9f, 1.0f, 0.07f), default, false);
                foreach (float s in new[] { -1f, 1f })
                    Bld.Box(Root, new Vec3(0.15f, h + 0.6f, Depth + 0.2f), c + new Vec3(s * (w * 0.5f + 0.075f), (h + 0.6f) * 0.5f, 0), CasinoRoom.Brass, default, false);
                Bld.Box(Root, new Vec3(w + 0.4f, 0.12f, Depth + 0.2f), c + new Vec3(0, (float)(P.EntryV + P.BallR + 0.12), 0), CasinoRoom.Brass, default, false);   // the dropper rail
                for (int k = 0; k < 7; k++)   // pegdrop.gd:429-434: each slot's floor, and its pay over it, on the glass
                {
                    float x = -w * 0.5f + (k + 0.5f) * w / 7.0f;
                    var col = P.Pays[k] == 10 ? new Rgba(1, 0.85f, 0.2f) : (P.Pays[k] > 0 ? new Rgba(0.5f, 0.9f, 0.5f) : new Rgba(0.5f, 0.5f, 0.55f));
                    Bld.Box(Root, new Vec3(w / 7.0f - 0.1f, 0.03f, Depth), c + new Vec3(x, 0.02f, 0), col, default, false);
                    Bld.LabelText(Root, P.Pays[k] + "x", c + new Vec3(x, (float)P.SlotH + 0.25f, Depth * 0.5f + 0.09f), 48, col.Lightened(0.3), false, 0.008);
                }
                for (int k = 1; k < 7; k++)
                    Bld.Box(Root, new Vec3((float)P.DivR * 2f, (float)P.SlotH, Depth), c + new Vec3(-w * 0.5f + k * w / 7.0f, (float)P.SlotH * 0.5f, 0), new Rgba(0.9f, 0.9f, 0.95f), default, false);
                CasinoSigns.Plate(Root, "pegs", "PEG DROP", 'c', c + new Vec3(0, h + 0.5f, Depth * 0.5f), 0.95f, 0f);
                foreach (var pg in P.Pegs())
                {
                    var peg = Bld.Cyl(Root, P.PegR, Depth, c + new Vec3(-w * 0.5f + pg.X, pg.Y, 0), new Rgba(0.95f, 0.4f, 0.5f), new Vec3(90, 0, 0), false);
                    var pr = peg.GetComponent<UnityEngine.Renderer>();
                    if (pr != null)
                        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            BuildStand();
        }

        /// <summary>pegdrop.gd:124-185 _stand: the keypad, presets and LED, the info LED, DROP AT 1..5, DROP.</summary>
        void BuildStand()
        {
            var n = DeskN();
            var d = DeskD();
            var across = Vec3.UnitX;
            var c = StandC();
            Bld.Collider(Root, new Vec3(StandW, 0.8f, 0.32f), new Vec3(c.X, L.C.Y + 0.42f, c.Z - 0.02f));
            Kp = new CasinoKeypad(Btn, this, "", P.MinBet, P.MaxBet, P.Cost);
            Kp.BuildKeys(Root, OnDesk(-0.115f, -0.7f) + n * 0.002f, across, d, n, 0.064f, 0.076f);
            Kp.BuildPresets(Root, OnDesk(-0.115f, -0.46f), across, d, n, 0.062f, 0.076f);
            Kp.BuildLed(Root, OnDesk(-0.09f, -0.295f) + n * 0.001f, -d, n, 0.16f, 0.12f);
            InfoLed = new CasinoKeypad(Btn, this, "i.", 0, 0, 0);
            InfoLed.BuildLed(Root, OnDesk(0.08f, -0.295f) + n * 0.001f, -d, n, 0.16f, 0.12f);
            InfoLed.LimText = "PEG DROP";
            string[] glyphs = { "<<", "<", "|", ">", ">>" };
            string[] names = { "FAR LEFT", "LEFT", "MIDDLE", "RIGHT", "FAR RIGHT" };
            for (int k = 0; k < P.PosU.Length; k++)
                Btn.Add(this, "at" + k, Root, WorldButtonPose.Face(OnDesk(-0.09f, PosA0 + k * PosPitch), n, -d), new ButtonOptions
                {
                    Glyph = glyphs[k], Label = "DROP AT " + (k + 1) + " (" + names[k] + ")", Color = new Rgba(0.55f, 0.85f, 1.0f), Size = new Vec3(0.1f, 0.04f, 0.09f), GlyphH = 0.04,
                });
            Btn.Add(this, "drop", Root, WorldButtonPose.Face(OnDesk(0.08f, PosA0 + 2 * PosPitch), n, -d), new ButtonOptions
            {
                Glyph = "DROP", Label = "DROP A BALL", Color = new Rgba(1.0f, 0.4f, 0.7f), Size = new Vec3(0.6f, 0.055f, 0.12f), GlyphH = 0.07,
            });
            if (!Bld.Draws)
                return;
            Bld.Box(Root, new Vec3(StandW - 0.04f, 0.8f, 0.28f), new Vec3(c.X, L.C.Y + 0.4f, c.Z - 0.02f), new Rgba(0.25f, 0.14f, 0.3f), default, false);
            new KitBuilder(Root).Desk(c, n, d, StandW, StandD).Done();
            // pegdrop.gd:161-170: the heading over the DROP AT buttons
            var head = Bld.LabelText(Root, "WHERE IT GOES IN", OnDesk(-0.175f, PosA0 + 2 * PosPitch) + n * 0.003f, 40, new Rgba(0.7f, 0.9f, 1.0f), false, 0.02 / 40.0, 6,
                new Rgba(0.05f, 0.03f, 0.08f), 0.0, false);
            if (head != null)
                head.transform.localRotation = SmuckoDome.Game.World.WorldText.Facing(GdSpace.ToUnity(n), GdSpace.ToUnity(-d));
        }

        public override void ServerStart()
        {
            _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));
            Cache.Clear();
            for (int b = 0; b < P.Bins; b++)
            {
                var per = new List<(int, int, int, double)>[7];
                for (int k = 0; k < 7; k++)
                    per[k] = new List<(int, int, int, double)>();
                Cache.Add(per);
            }
        }

        /// <summary>Labs: a seeded table rng (pegdrop.gd's lab sets _rng.seed).</summary>
        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        /// <summary>pegdrop.gd:209-216 roll_slot (from the table's rng).</summary>
        public int RollSlot() => P.RollSlot(_rng);

        // ------------------------------------------------------------------ the launch cache (server; pegdrop.gd:368-402, not in Core)

        /// <summary>pegdrop.gd:373-381 _warm_one: simulate one random launch from start bin b, file it under the slot it ends in.</summary>
        public void WarmOne(int b)
        {
            int lu = (int)Math.Clamp((long)((b + _rng.Randf()) / (double)P.Bins * 1024.0), 0, 1023);
            int lv = (int)(_rng.Randi() % 256);
            int sd = (int)(_rng.Randi() % 65536);
            var r = P.Sim(lu, lv, sd, false);
            St.Sims++;
            var lst = Cache[b][r.Slot];
            if (lst.Count < 16 && r.T < 5.5)   // (only the lively ones: no ball dawdling for 8 s)
                lst.Add((lu, lv, sd, r.T));
        }

        public bool CacheReady(int b)
        {
            for (int k = 0; k < 7; k++)
                if (Cache[b][k].Count < 3)
                    return false;
            return true;
        }

        /// <summary>pegdrop.gd:392-402 _launch_for: a launch from start bin b (or the nearest bin that has one) ending in slot k.</summary>
        public (int Lu, int Lv, int Sd, double T)? LaunchFor(int b, int k)
        {
            for (int tries = 0; tries < 6; tries++)
            {
                if (Cache[b][k].Count > 0)
                    break;
                WarmOne(b);   // (still warming up: try a few right now)
            }
            for (int dist = 0; dist < P.Bins; dist++)
                foreach (int bb in new[] { b - dist, b + dist })
                    if (bb >= 0 && bb < P.Bins && Cache[bb][k].Count > 0)
                    {
                        var lst = Cache[bb][k];
                        return lst[(int)(_rng.Randi() % (uint)lst.Count)];
                    }
            return null;
        }

        // ------------------------------------------------------------------ betting (server)

        public override bool BettingOpen() => true;
        public override bool InRange(IPlayer p) => Vec3.Distance(p.Position, StandC()) <= CasinoButtons.Reach + 0.3;
        public override bool Legal(string kind) => kind == "drop";
        public long BetFor(int pid) => Kp.K.Value(pid);

        /// <summary>pegdrop.gd:487-501 on_button: the keypad, "at0".."at4" (where the ball goes in), "drop".</summary>
        public override void OnButton(int pid, string bid)
        {
            if (Kp.Handles(bid))
            {
                Kp.K.OnKey(pid, bid, Chips(pid));
                return;
            }
            if (bid.StartsWith("at", StringComparison.Ordinal))
            {
                int.TryParse(bid.Substring(2), out int k);
                PosOf[pid] = Math.Clamp(k, 0, P.PosU.Length - 1);
                ToPeerMsg(pid, "_c_pos", (long)PosOf[pid]);   // (pegdrop.gd my_state "ppos": to me alone)
                return;
            }
            if (bid == "drop")
            {
                long v = Kp.K.Value(pid);
                if (!Kp.K.Ok(pid, Chips(pid)))
                {
                    Kp.Flash(pid, v > Chips(pid) && v >= P.MinBet ? "NOT ENOUGH CHIPS" : GdFormat.F("BET %d-%d", P.MinBet, P.MaxBet));
                    if (v > Chips(pid))
                        Casino.PityCheck(pid);
                    return;
                }
                Drop(pid, v, P.PosU[PosOf.Get(pid, 2)]);
                Kp.K.Used(pid);
            }
        }

        /// <summary>pegdrop.gd:567-579 drop: player pid buys a ball for bet chips, in at x metres from the board's left edge (-1 =
        /// above where they stand). Every check is Casino.TryBet's; returns its error ("" = the ball is on its way).</summary>
        public string Drop(int pid, long bet, double x = -1.0)
        {
            if (_now - _cool.Get(pid, -99.0) < P.Cooldown)
                return "cooldown";
            _cool[pid] = _now;
            _dropU = x;
            string err = Casino.TryBet(pid, Id, "drop", bet);
            _dropU = -1.0;
            if (err == "balance")
            {
                Kp.Flash(pid, "NOT ENOUGH CHIPS");
                Casino.PityCheck(pid);
            }
            else if (err == "limit")
                Kp.Flash(pid, "LET ONE LAND");
            return err;
        }

        /// <summary>pegdrop.gd:506-530 on_bet: a ball is bought (its stake in escrow): its slot, a launch from where it goes in
        /// that lands there; it pays when it lands (Tick).</summary>
        public override void OnBet(int pid, string kind, long amount)
        {
            double u = _dropU;
            if (u < 0.0)
            {
                var p = Casino.PlayerOf(pid);
                u = p != null ? p.Position.X - L.C.X - X0() : P.W * 0.5;
            }
            bool drunk = Casino.DrunkLevel(pid) >= 2;
            u += _rng.RandfRange(-1.0f, 1.0f) * (drunk ? 1.3 : 0.15);   // (a drunk hand wobbles the drop point)
            int lu = P.UToLu(u);
            int slot = ForceSlot < 0 ? RollSlot() : ForceSlot;
            ForceSlot = -1;
            var ln = LaunchFor(P.BinOf(lu), slot);
            if (ln == null)
            {
                St.Misfit++;   // (no launch for that slot yet: it still pays what it was dealt)
                ln = (lu, 128, 0, 4.0);
            }
            else
            {
                double shift = Math.Abs(P.LuToU(ln.Value.Lu) - P.LuToU(lu));
                if (P.BinOf(ln.Value.Lu) != P.BinOf(lu))
                    St.Shifted++;
                St.MaxShift = Math.Max(St.MaxShift, shift);
            }
            _lane = (_lane + 1) % Lanes.Length;
            St.Drops++;
            St.Staked += amount;
            St.MaxRide = Math.Max(St.MaxRide, P.DropT + ln.Value.T);
            Flying.Add(new Flight { Pid = pid, Stake = amount, Slot = slot, Land = _now + P.DropT + ln.Value.T });
            Bcast("_c_drop", (long)pid, P.Pack(slot, _lane, ln.Value.Lu, ln.Value.Lv, ln.Value.Sd, 0.0));
        }

        /// <summary>pegdrop.gd:533-545 _landed.</summary>
        void Landed(Flight f)
        {
            int slot = f.Slot;
            long pay = f.Stake * P.Pays[slot];
            St.Landed++;
            St.Slots[slot]++;
            St.Paid += pay;
            Casino.Settle(Id, f.Pid, f.Stake, pay, true);
            InfoLed.Flash(f.Pid, P.Pays[slot] + "x" + (pay > 0 ? "\n+" + ChipsRules.Fmt(pay) : ""),
                pay > f.Stake ? new Rgba(0.5f, 1.0f, 0.45f) : (pay > 0 ? new Rgba(1, 0.9f, 0.5f) : new Rgba(1, 0.4f, 0.35f)), 3.0);
            if (P.Pays[slot] >= 10 && Casino.PlayerOf(f.Pid) is IPlayer p)
                Casino.Callout(p.PName + " hit the 10x slot on the Peg Drop!");
            Casino.Game.Sfx(pay > 0 ? "cash" : "trombone", BoardPoint(new Vec2((float)((slot + 0.5) * P.W / 7.0), 0.5f)), 1.0, 1.0);
        }

        /// <summary>pegdrop.gd:548-560 tick.</summary>
        public override void Tick(double dt)
        {
            _now += dt;
            // Warm the launch cache a few sims a tick until every start bin has launches for every slot
            if (Cache.Count == P.Bins && _warm < P.Bins * 400)
                for (int k = 0; k < 2; k++)
                {
                    int b = _warm % P.Bins;
                    _warm++;
                    if (!CacheReady(b))
                        WarmOne(b);
                }
            for (int k = 0; k < Flying.Count; k++)
                if (_now >= Flying[k].Land)
                {
                    var f = Flying[k];
                    Flying.RemoveAt(k--);
                    Landed(f);   // (left mid-drop: it still lands as rolled; Settle pays their wallet file)
                }
        }

        /// <summary>pegdrop.gd:583 on_gone: a ball in the air lands where it was rolled and pays as usual.</summary>
        public override bool OnGone(int pid) => false;

        public override void Teardown() => Flying.Clear();   // (casino.teardown refunds the escrow: balls in the air go back)

        public override void OnJoin(int pid) => ToPeerMsg(pid, "_c_pos", (long)PosOf.Get(pid, 2));

        /// <summary>pegdrop.gd:596-605 lab_rtp (Core LabRtp: n rolls from seed 2025).</summary>
        public (double Rtp, List<int> Slots, bool Ok) LabRtp(int n) => P.LabRtp(n);

        // ------------------------------------------------------------------ client

        public sealed class Ball
        {
            public int Pid, Slot, Lane, HitI;
            public List<Vec2> Path = new List<Vec2>();
            public List<float> Hits = new List<float>();
            public double T, Spin, UPrev;
        }

        /// <summary>Client: the balls (at most 16; the colour is the buyer's: Pid).</summary>
        public readonly List<Ball> Balls = new List<Ball>();
        /// <summary>Client: where to draw each ball now: world position, roll (radians about z) and scale (pops in, fades out).</summary>
        public readonly List<(int Pid, Vec3 Pos, double Spin, double Scale)> Drawn = new List<(int, Vec3, double, double)>();
        /// <summary>Client: my DROP AT choice (0..4), and the ghost ball marking it on the dropper rail while I'm at the stand.</summary>
        public int Ppos = 2;
        public bool MarkerOn;
        public Vec3 MarkerPos;
        public int DrawnMax, ClientMisfits, DropsSeen;

        int MeId => Casino.Game.Net.MyId;

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_pos":
                    Ppos = (int)I(a[0]);
                    break;
                case "_c_drop":
                {
                    if (Casino.Game.Roster.Dedicated)
                        return;
                    int pid = (int)I(a[0]);
                    long code = I(a[1]);
                    int slot = (int)(code & 7), lane = (int)((code >> 3) & 3), lu = (int)((code >> 5) & 1023), lv = (int)((code >> 15) & 255), sd = (int)((code >> 23) & 65535);
                    if (Balls.Count >= 16)
                        Balls.RemoveAt(0);
                    var r = P.Sim(lu, lv, sd);
                    if (r.Slot != slot)
                        ClientMisfits++;
                    DropsSeen++;
                    SmuckoDome.Game.Audio.AudioSystem.At("clunk", BoardPoint(new Vec2((float)P.LuToU(lu), (float)P.EntryV)), 0.9, 0.8);   // (in it goes)
                    Balls.Add(new Ball { Pid = pid, Path = r.Path, Hits = r.Hits, T = ((code >> 39) & 31) / 20.0, Slot = slot, Lane = lane, UPrev = P.LuToU(lu) });
                    break;
                }
            }
        }

        /// <summary>pegdrop.gd:630-639 ball_at: where a ball is t s after it was dropped (board u, v): it pops in at the top.</summary>
        public static Vec2 BallAt(List<Vec2> path, double t)
        {
            if (path.Count == 0)
                return new Vec2((float)(P.W * 0.5), (float)P.BallR);
            if (t < P.DropT)
                return path[0] + new Vec2(0, (float)(0.25 * (1.0 - t / P.DropT)));
            double f = (t - P.DropT) * 30.0;
            int i = (int)f;
            if (i >= path.Count - 1)
                return path[path.Count - 1];
            return Vec2.Lerp(path[i], path[i + 1], (float)(f - i));
        }

        public static double RideT(Ball b) => P.DropT + b.Path.Count / 30.0;

        /// <summary>pegdrop.gd:688-717 _process (the state; the ball meshes are the view's).</summary>
        public override void ClientTick(double dt)
        {
            DrawStand();
            foreach (var b in Balls)
                b.T += dt;
            Balls.RemoveAll(b => b.T >= RideT(b) + 1.2);
            Drawn.Clear();
            foreach (var b in Balls)
            {
                var uv = BallAt(b.Path, b.T);
                while (b.HitI < b.Hits.Count && b.T - P.DropT >= b.Hits[b.HitI])
                {
                    b.HitI++;
                    if (!Casino.Game.Roster.Dedicated)
                        SmuckoDome.Game.Audio.AudioSystem.At("clunk", BoardPoint(uv, b.Lane), 0.5, 1.3 + UnityEngine.Random.value * 0.3);
                }
                b.Spin -= (uv.X - b.UPrev) / P.BallR;   // (it rolls the way it moves)
                b.UPrev = uv.X;
                double s = Math.Clamp(b.T / P.DropT, 0.2, 1.0);
                double over = b.T - RideT(b);
                if (over > 0.6)
                    s *= Math.Clamp(1.0 - (over - 0.6) / 0.6, 0.0, 1.0);   // (gone from the slot after a moment)
                Drawn.Add((b.Pid, BoardPoint(uv, b.Lane), b.Spin, s));
            }
            DrawnMax = Math.Max(DrawnMax, Drawn.Count);
        }

        /// <summary>pegdrop.gd:721-727 my_ball: my newest ball still falling, or null.</summary>
        public Ball? MyBall()
        {
            for (int i = Balls.Count - 1; i >= 0; i--)
                if (Balls[i].Pid == MeId && Balls[i].T < RideT(Balls[i]))
                    return Balls[i];
            return null;
        }

        /// <summary>pegdrop.gd:732-744 focus_xf: while my ball falls (and I stay by the board) the board face on, following the
        /// ball down (fixed); else, at the stand, a vantage over it (you look round yourself).</summary>
        public override CasinoFocus? FocusXf(IPlayer p)
        {
            var b = MyBall();
            if (b == null || !Watching(p.Position))
            {
                if (!Btn.Engaged(Id))
                    return null;
                var c = StandC();
                var at = c + new Vec3(0, 1.35f, 1.6f);
                return new CasinoFocus { Pos = at, Fw = Vec3.Normalize(c + new Vec3(0, -0.09f, -1.0f) - at), Look = true, Key = "stand" };
            }
            var uv = BallAt(b.Path, b.T);
            float y = Math.Clamp(uv.Y, 2.8f, (float)P.H - 2.6f);
            var bc = L.At(new Vec3(CasinoRoom.Peg.X, 0, BoardZ()));
            var pos = bc + new Vec3(0, y + 0.8f, 7.5f);
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(bc + new Vec3(0, y - 0.3f, 0) - pos), Key = "ball" };
        }

        /// <summary>pegdrop.gd:748-763 _draw_stand: my drop point on the rail, and the stand's info LED (DROP AT 3 / ROLLING...).</summary>
        void DrawStand()
        {
            int k = Math.Clamp(Ppos, 0, P.PosU.Length - 1);
            MarkerOn = Btn.Engaged(Id);
            if (MarkerOn)
                MarkerPos = BoardPoint(new Vec2((float)P.PosU[k], (float)(P.EntryV + 0.15)), 0) + new Vec3(0, 0, Depth * 0.5f + 0.25f);
            if (InfoLed == null)
                return;
            bool rolling = MyBall() != null;
            string txt = rolling ? "ROLLING..." : "DROP AT " + (k + 1);
            var col = rolling ? new Rgba(1, 0.6f, 0.85f) : new Rgba(0.6f, 0.85f, 1.0f);
            if (InfoLed.Status != txt || !InfoLed.StatusCol.Equals(col))
            {
                InfoLed.Status = txt;
                InfoLed.StatusCol = col;
                InfoLed.Redraw(0);
            }
        }
    }
}
