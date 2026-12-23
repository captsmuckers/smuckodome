using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using P = SmuckoDome.Core.Casino.PachinkoRules;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using GdSpace = SmuckoDome.Game.Space.GdSpace;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/pachinko.gd (P4-CAS-31, over Core <see cref="PachinkoRules"/>): PEGGY'S PACHINKO, three upright
    /// cabinets at the north end of the slot row (the glass faces +X). Each has a control deck under the glass: a keypad for
    /// how many balls a FIRE loads (1 to 40, a chip a ball) with its LED, FIRE (press: that many balls, one every 0.5 s; hold
    /// {grab} / {use} on it: it keeps firing), POWER - / POWER + (the launch knob; the power, FEVER and TILT on the second LED)
    /// and NUDGE (3 in 10 s = TILT: 10 s lockout). Your first press takes the cabinet; walking away frees it and empties its
    /// tray. Fair: someone else's cabinet is hands off (ButtonEnabled refuses, OwnerOf keeps it theirs; a nudge on it is a clunk).
    /// The server deals each ball's pocket (Core Drop: the knob shifts the odds), then picks from a launch cache (below: plain
    /// C#, ported from pachinko.gd:349-376) a simulated launch that really ends in that pocket, and sends ONE packed int per
    /// ball ("_c_balls"); every client runs the same Core Sim and draws the ball into that pocket. Chips are paid when the ball
    /// lands. The cabinets, the pins, the steel balls and the deck's looks are the PC's view card; the state they read is
    /// <see cref="Balls"/> / <see cref="Drawn"/>, <see cref="CabRows"/>, <see cref="CabSign"/>, <see cref="Shake"/>.
    /// </summary>
    public sealed class PachinkoTable : CasinoTable
    {
        public const string Tid = "pachinko";
        public override string Id => Tid;
        public const double FireGap = 0.5;
        // pachinko.gd:110-113 the control deck (cabinet space)
        public static readonly Vec3 Deck = new Vec3(0.62f, 0.74f, 0.0f);
        public const float DeckTilt = 40.0f, DeckW = 1.2f, DeckD = 0.4f;
        public static readonly Rgba[] CabCols = { new Rgba(1, 0.5f, 0.7f), new Rgba(0.5f, 0.8f, 1), new Rgba(1, 0.85f, 0.4f) };
        static readonly string[] PocketNames = { "out", "tulip", "start", "out" };

        public sealed class Cab
        {
            public int Pid, Scatter, Queue;
            public double Power = 0.5, Fire, Fever, Tilt;
            public List<double> Slaps = new List<double>();
        }

        public sealed class Flight
        {
            public int Cab, Pid, Pay;
            public string R = "out";
            public double Land;
        }

        /// <summary>pachinko.gd:66 st (labs).</summary>
        public sealed class Stats
        {
            public int Balls, Tulips, Starts, FeverCatches, Tilts, Landed, Sims, Misfit;
        }

        // ------------------------------------------------------------------ server state
        public readonly List<Cab> Cabs = new List<Cab>();
        public readonly List<CasinoKeypad> Kps = new List<CasinoKeypad>();
        public readonly List<CasinoKeypad> Leds = new List<CasinoKeypad>();
        public readonly List<Flight> Flying = new List<Flight>();
        /// <summary>Server: the launch cache, per knob bin, per pocket ("out", "tulip", "start"): [lu, lv, seed, t].</summary>
        public readonly List<Dictionary<string, List<(int Lu, int Lv, int Sd, double T)>>> Cache = new List<Dictionary<string, List<(int, int, int, double)>>>();
        public readonly Stats St = new Stats();
        GodotRng _rng = new GodotRng(1);
        double _now, _sendT;
        int _warm;
        readonly List<(int Cab, int Pocket, int Lu, int Lv, int Sd, double At)> _out = new List<(int, int, int, int, int, double)>();
        string _cabsSent = "";
        /// <summary>Labs: every ball code sent ("_c_balls"), so a lab can re-run each client sim without a client.</summary>
        public readonly List<long> SentCodes = new List<long>();

        public override double FxBatch => 1.5;   // (results: one pop-up per 1.5 s of balls, not one per ball)

        public PachinkoTable()
        {
            Steps = new long[] { 1 };
            Limit = P.BallsMax;
        }

        // ------------------------------------------------------------------ geometry (world, Godot space)

        public static Vec3 CabPos(int i) => L.At(new Vec3((float)L.SlotX - 0.2f, 0, CasinoRoom.PachZ[i]));
        /// <summary>pachinko.gd:92 spot: where you stand to play cabinet i.</summary>
        public static Vec3 Spot(int i) => CabPos(i) + new Vec3(1.4f, 0, 0);
        /// <summary>pachinko.gd:97 board_point: a point on cabinet i's board (u along it, v up).</summary>
        public static Vec3 BoardPoint(int i, Vec2 uv, float outward = 0f) => CabPos(i) + new Vec3((float)(P.BoardX + P.BallR) + outward, uv.Y, uv.X);

        /// <summary>pachinko.gd:101-106 cab_at: which cabinet's spot this floor point is on (casino_layout, Godot area 360), or -1.</summary>
        public static int CabAt(Vec3 pos)
        {
            for (int i = 0; i < P.N; i++)
            {
                var d = pos - Spot(i);
                if (Math.Abs(d.X) < 0.5f && Math.Abs(d.Z) < 0.6f && d.Y < 2.0f)
                    return i;
            }
            return -1;
        }

        public static Vec3 DeckN() => new Vec3(MathF.Sin(DeckTilt * MathF.PI / 180f), MathF.Cos(DeckTilt * MathF.PI / 180f), 0);
        public static Vec3 DeckDir() => new Vec3(MathF.Cos(DeckTilt * MathF.PI / 180f), -MathF.Sin(DeckTilt * MathF.PI / 180f), 0);
        /// <summary>pachinko.gd:125 on_deck: u toward the player, a across (+ = the player's right = -Z).</summary>
        public static Vec3 OnDeck(int i, float u, float a) => CabPos(i) + Deck + DeckDir() * u + new Vec3(0, 0, -a);
        public static Vec3 DeckC(int i) => CabPos(i) + Deck;

        /// <summary>pachinko.gd:134-138 _split: "c&lt;i&gt;.&lt;key&gt;".</summary>
        public static (int I, string Key) Split(string bid)
        {
            int dot = bid.IndexOf('.');
            if (!bid.StartsWith("c", StringComparison.Ordinal) || dot < 2 || !int.TryParse(bid.Substring(1, dot - 1), out int i))
                return (-1, "");
            return (i, bid.Substring(dot + 1));
        }

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>pachinko.gd:381-415 build: per cabinet its state, its collider and its deck. The cabinet body, board, pins,
        /// pockets, rail and balls are the PC's view (a placeholder body here).</summary>
        public override void Build()
        {
            P.Pins();
            for (int i = 0; i < P.N; i++)
            {
                Cabs.Add(new Cab());
                Bld.Collider(Root, new Vec3(0.7f, 2.6f, 1.3f), CabPos(i) + new Vec3(0, 1.3f, 0));
                if (Bld.Draws)
                {
                    Bld.Box(Root, new Vec3(0.7f, 2.6f, 1.3f), CabPos(i) + new Vec3(0, 1.3f, 0), CabCols[i].Darkened(0.3), default, false);
                    Bld.Box(Root, new Vec3(0.03f, 1.72f, 1.0f), CabPos(i) + new Vec3((float)P.BoardX - 0.03f, 1.5f, 0), new Rgba(0.97f, 0.95f, 0.9f), default, false);
                    // pachinko.gd:458-467: "5" under each tulip and FEVER under the START pocket, on the board
                    float bx = (float)P.BoardX + 0.03f;
                    foreach (var tp in P.Tulips)
                        Bld.LabelText(Root, "5", CabPos(i) + new Vec3(bx, tp.Y - 0.1f, tp.X), 40, new Rgba(1, 0.8f, 0.9f), false, 0.0022, 14, null, 90.0);
                    Bld.LabelText(Root, "FEVER", CabPos(i) + new Vec3(bx, P.Start.Y - 0.1f, P.Start.X), 32, new Rgba(0.6f, 1, 0.7f), false, 0.0018, 14, null, 90.0);
                    // pachinko.gd:389-393: the sign on top of the cabinet (DrawCabs fills it from CabSign)
                    _signT[i] = Bld.LabelText(Root, CabSign[i], CabPos(i) + new Vec3(0.4f, 2.45f, 0), 24, new Rgba(1, 0.9f, 0.5f), false, 0.004, 14, null, 90.0);
                }
                BuildDeck(i);
            }
        }

        /// <summary>pachinko.gd:141-194 _deck: the ball keypad + presets + LED, the knob LED, POWER - / +, NUDGE, FIRE.</summary>
        void BuildDeck(int i)
        {
            var n = DeckN();
            var d = DeckDir();
            var across = new Vec3(0, 0, -1);
            string pre = "c" + i + ".";
            Bld.Collider(Root, new Vec3(0.42f, 0.62f, DeckW), CabPos(i) + new Vec3(0.6f, 0.31f, 0));
            var kp = new CasinoKeypad(Btn, this, pre, 1, P.BallsMax, P.BallsStart);
            Kps.Add(kp);
            kp.BuildKeys(Root, OnDeck(i, -0.111f, -0.55f) + n * 0.002f, across, d, n, 0.062f, 0.074f);
            kp.BuildPresets(Root, OnDeck(i, -0.111f, -0.315f), across, d, n, 0.06f, 0.074f);
            kp.BuildLed(Root, OnDeck(i, -0.085f, -0.155f) + n * 0.001f, -d, n, 0.15f, 0.12f);
            kp.LimText = "BALLS A FIRE (1 CHIP EACH)";
            var lk = new CasinoKeypad(Btn, this, pre + "t.", 0, 0, 0);
            Leds.Add(lk);
            lk.BuildLed(Root, OnDeck(i, 0.08f, -0.155f) + n * 0.001f, -d, n, 0.15f, 0.12f);
            lk.LimText = "LAUNCH KNOB";
            Btn.Add(this, pre + "pm", Root, WorldButtonPose.Face(OnDeck(i, -0.075f, 0.025f), n, -d), new ButtonOptions
            {
                Glyph = "-", Label = "POWER -", Color = new Rgba(0.35f, 0.6f, 1.0f), Size = new Vec3(0.1f, 0.04f, 0.08f), GlyphH = 0.07,
            });
            Btn.Add(this, pre + "pp", Root, WorldButtonPose.Face(OnDeck(i, -0.075f, 0.14f), n, -d), new ButtonOptions
            {
                Glyph = "+", Label = "POWER +", Color = new Rgba(0.35f, 0.6f, 1.0f), Size = new Vec3(0.1f, 0.04f, 0.08f), GlyphH = 0.07,
            });
            Btn.Add(this, pre + "nudge", Root, WorldButtonPose.Face(OnDeck(i, 0.08f, 0.083f), n, -d), new ButtonOptions
            {
                Glyph = "NUDGE", Label = "NUDGE (3 = TILT)", Color = new Rgba(1.0f, 0.6f, 0.15f), Size = new Vec3(0.22f, 0.04f, 0.08f), GlyphH = 0.034,
            });
            Btn.Add(this, pre + "fire", Root, WorldButtonPose.Face(OnDeck(i, 0.0f, 0.37f), n, -d), new ButtonOptions
            {
                Glyph = "FIRE", Label = "FIRE (HOLD TO KEEP FIRING)", Color = new Rgba(1.0f, 0.25f, 0.3f), Size = new Vec3(0.21f, 0.06f, 0.21f), GlyphH = 0.06, Round = true,
            });
            if (!Bld.Draws)
                return;
            Bld.Box(Root, new Vec3(0.38f, 0.6f, DeckW - 0.04f), CabPos(i) + new Vec3(0.58f, 0.3f, 0), CabCols[i].Darkened(0.4), default, false);
            new KitBuilder(Root).Desk(DeckC(i), n, d, DeckW, DeckD).Done();
            // pachinko.gd:185-194: POWER printed over the - / + buttons
            var pw = Bld.LabelText(Root, "POWER", OnDeck(i, -0.14f, 0.083f) + n * 0.003f, 40, new Rgba(0.6f, 0.8f, 1.0f), false, 0.02 / 40.0, 6,
                new Rgba(0.05f, 0.05f, 0.1f), 0.0, false);
            if (pw != null)
                pw.transform.localRotation = WText.Facing(GdSpace.ToUnity(n), GdSpace.ToUnity(-d));
        }

        /// <summary>The drawn cabinet signs (null where nothing draws).</summary>
        readonly WText?[] _signT = new WText?[P.N];

        public override void ServerStart()
        {
            _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));
            Cache.Clear();
            for (int b = 0; b < P.Bins; b++)
                Cache.Add(new Dictionary<string, List<(int, int, int, double)>>
                {
                    ["out"] = new List<(int, int, int, double)>(), ["tulip"] = new List<(int, int, int, double)>(), ["start"] = new List<(int, int, int, double)>(),
                });
        }

        /// <summary>Labs: a seeded table rng.</summary>
        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        // ------------------------------------------------------------------ the launch cache (server; pachinko.gd:349-376, not in Core)

        /// <summary>pachinko.gd:350-358 _warm_one: simulate one random launch in knob bin b and file it under the pocket it ends in.</summary>
        public void WarmOne(int b)
        {
            int lu = (int)Math.Clamp((long)((b + _rng.Randf()) / (double)P.Bins * 1023.0), 0, 1023);
            int lv = (int)(_rng.Randi() % 256);
            int sd = (int)(_rng.Randi() % 65536);
            var r = P.Sim(lu, lv, sd, false);
            St.Sims++;
            var lst = Cache[b][r.Pocket];
            if (lst.Count < 24 && r.T < 4.0)   // (only the lively ones: no ball dawdling for 6 s)
                lst.Add((lu, lv, sd, r.T));
        }

        public bool CacheReady(int b) => Cache[b]["tulip"].Count >= 4 && Cache[b]["start"].Count >= 2 && Cache[b]["out"].Count >= 4;

        /// <summary>pachinko.gd:366-376 _launch_for: a launch from knob bin b (or the nearest bin that has one) ending in kind.</summary>
        public (int Lu, int Lv, int Sd, double T)? LaunchFor(int b, string kind)
        {
            for (int tries = 0; tries < 4; tries++)
            {
                if (Cache[b][kind].Count > 0)
                    break;
                WarmOne(b);   // (still warming up: try a few right now)
            }
            for (int dist = 0; dist < P.Bins; dist++)
                foreach (int bb in new[] { b - dist, b + dist })
                    if (bb >= 0 && bb < P.Bins && Cache[bb][kind].Count > 0)
                    {
                        var lst = Cache[bb][kind];
                        return lst[(int)(_rng.Randi() % (uint)lst.Count)];
                    }
            return null;
        }

        // ------------------------------------------------------------------ betting (server)

        public override bool BettingOpen() => true;

        int Mine(int pid)
        {
            for (int i = 0; i < P.N; i++)
                if (Cabs[i].Pid == pid)
                    return i;
            return -1;
        }

        /// <summary>pachinko.gd:490-492 in_range: your own cabinet, in reach, not tilted.</summary>
        public override bool InRange(IPlayer p)
        {
            int i = Mine(p.PeerId);
            return i >= 0 && Cabs[i].Tilt <= 0.0 && Vec3.Distance(p.Position, DeckC(i)) <= CasinoButtons.Reach + 0.3;
        }

        void Claim(int i, int pid)
        {
            if (Cabs[i].Pid == pid)
                return;
            int old = Mine(pid);
            if (old >= 0)
                Release(old);
            Cabs[i].Pid = pid;
            Sync();
        }

        void Release(int i)
        {
            Cabs[i].Pid = 0;
            Cabs[i].Queue = 0;
            Sync();
        }

        public override long OwnerOf(string place)
        {
            int i = Split(place + ".x").I;
            return i >= 0 && i < Cabs.Count ? Cabs[i].Pid : 0;
        }

        /// <summary>pachinko.gd:516-526 button_enabled: someone else's cabinet is hands off; FIRE / NUDGE not while tilted.</summary>
        public override bool ButtonEnabled(int pid, string bid)
        {
            var (i, key) = Split(bid);
            if (i < 0 || i >= P.N)
                return false;
            var c = Cabs[i];
            if (c.Pid != 0 && c.Pid != pid)
                return false;
            if (key == "fire" || key == "nudge")
                return c.Tilt <= 0.0;
            return true;
        }

        /// <summary>pachinko.gd:529-552 on_button.</summary>
        public override void OnButton(int pid, string bid)
        {
            var (i, key) = Split(bid);
            var c = Cabs[i];
            var kp = Kps[i];
            Claim(i, pid);
            if (kp.Handles(bid))
            {
                kp.K.OnKey(pid, bid, Chips(pid));
                return;
            }
            switch (key)
            {
                case "pm":
                case "pp":
                    c.Power = P.PowerAfter(c.Power, key == "pp");
                    Sync();
                    break;
                case "nudge":
                    Nudge(pid, i);
                    break;
                case "fire":
                    if (!kp.K.Ok(pid, Chips(pid)))
                    {
                        long v = kp.K.Value(pid);
                        kp.Flash(pid, v > Chips(pid) && v >= 1 ? "NOT ENOUGH CHIPS" : "1-" + P.BallsMax + " BALLS");
                        if (v > Chips(pid))
                            Casino.PityCheck(pid);
                        return;
                    }
                    c.Queue = (int)Math.Min(P.BallsMax, c.Queue + kp.K.Value(pid));
                    kp.K.Used(pid);
                    Sync();
                    break;
            }
        }

        public override bool Legal(string kind) => int.TryParse(kind, out int i) && i >= 0 && i < P.N && i.ToString() == kind;

        /// <summary>pachinko.gd:561-584 on_bet: a ball is fired (its chip in escrow): deal its pocket, pick a launch that goes
        /// there; it pays when it lands (Tick).</summary>
        public override void OnBet(int pid, string kind, long amount)
        {
            int i = int.Parse(kind);
            var c = Cabs[i];
            string r = P.Drop(_rng, c.Power, c.Fever > 0.0);
            if (c.Scatter > 0)
            {
                c.Scatter--;
                r = "out";
            }
            St.Balls++;
            int pay = P.PayOf(r);
            int b = Math.Clamp((int)(c.Power * P.Bins), 0, P.Bins - 1);
            var ln = LaunchFor(b, r == "fever" ? "tulip" : r);
            double land = P.LaunchT + (ln != null ? ln.Value.T : 2.0);
            if (ln == null)
            {
                St.Misfit++;   // (no launch for that pocket yet: it still pays what it was dealt)
                ln = (512, 128, 0, 2.0);
            }
            Flying.Add(new Flight { Cab = i, Pid = pid, Pay = pay, R = r, Land = _now + land });
            _out.Add((i, P.PocketCode(r), ln.Value.Lu, ln.Value.Lv, ln.Value.Sd, _now));
        }

        /// <summary>pachinko.gd:587-604 _landed.</summary>
        void Landed(Flight f)
        {
            int i = f.Cab;
            St.Landed++;
            switch (f.R)
            {
                case "tulip":
                    St.Tulips++;
                    break;
                case "fever":
                    St.FeverCatches++;
                    break;
                case "start":
                    St.Starts++;
                    Cabs[i].Fever = P.FeverTime;
                    Casino.Game.Sfx("jingle", CabPos(i) + new Vec3(0.4f, 1.5f, 0), 1.0, 1.1);
                    Leds[i].Flash(f.Pid, "FEVER!", new Rgba(0.5f, 1.0f, 0.45f), 3.0);
                    Sync();
                    break;
            }
            Casino.Settle(Id, f.Pid, 1, f.Pay, false);
            if (f.Pay > 0)
                Casino.Game.Sfx("tick", CabPos(i) + new Vec3(0.4f, 1.0f, 0), 0.6, 1.6);
        }

        /// <summary>pachinko.gd:607-653 tick.</summary>
        public override void Tick(double dt)
        {
            _now += dt;
            // Warm the launch cache a few sims a tick until every knob bin has launches for every pocket
            if (Cache.Count == P.Bins && _warm < P.Bins * 80)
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
                    Landed(f);
                }
            for (int i = 0; i < P.N; i++)
            {
                var c = Cabs[i];
                c.Fever = Math.Max(0.0, c.Fever - dt);
                c.Tilt = Math.Max(0.0, c.Tilt - dt);
                c.Fire = Math.Max(0.0, c.Fire - dt);
                int pid = c.Pid;
                if (pid == 0)
                    continue;
                var p = Casino.PlayerOf(pid);
                if (p == null || !Casino.IsInside(p) || Vec3.Distance(p.Position, DeckC(i)) > CasinoButtons.Reach + 0.5)
                {
                    Release(i);   // walked away (or gone): the cabinet is free and its tray empty
                    continue;
                }
                // FIRE loads Queue balls; holding {grab} (or {use}) on FIRE keeps it going
                bool holding = (Casino.ButtonsOf(pid) & 10) != 0 && Btn.HoverOf(pid) == CasinoButtons.Key(Id, "c" + i + ".fire");
                if ((c.Queue > 0 || holding) && c.Fire <= 0.0 && c.Tilt <= 0.0)
                {
                    c.Fire = FireGap;
                    string err = Casino.TryBet(pid, Id, i.ToString(), 1);
                    if (err == "")
                        c.Queue = Math.Max(0, c.Queue - 1);
                    else
                    {
                        c.Queue = 0;
                        if (err == "balance")
                        {
                            Kps[i].Flash(pid, "OUT OF CHIPS");
                            Casino.PityCheck(pid);
                        }
                    }
                }
            }
            _sendT -= dt;
            if (_out.Count > 0 && _sendT <= 0.0)
            {
                _sendT = 0.25;
                var codes = new List<object?>(_out.Count);
                foreach (var o in _out)
                {
                    long code = P.Pack(o.Cab, o.Pocket, o.Lu, o.Lv, o.Sd, _now - o.At);
                    codes.Add(code);
                    SentCodes.Add(code);
                }
                Bcast("_c_balls", codes);
                _out.Clear();
                Sync();
            }
        }

        /// <summary>pachinko.gd:658-674 nudge: on your own cabinet a shake (3 in 10 s = TILT); on someone else's only the clunk
        /// (fair play: nobody touches another player's balls).</summary>
        public void Nudge(int pid, int i)
        {
            var c = Cabs[i];
            Casino.Game.Sfx("clunk", CabPos(i) + new Vec3(0.4f, 1.2f, 0), 0.9, 1.2);
            if (c.Pid != pid)
                return;
            Bcast("_c_nudge", (long)i);
            if (P.Nudge(c.Slaps, _now))
            {
                c.Tilt = P.TiltTime;
                c.Fever = 0.0;
                St.Tilts++;
                Casino.Game.Sfx("trombone", CabPos(i) + new Vec3(0.4f, 1.5f, 0), 1.0, 1.0);
                c.Queue = 0;
            }
            Sync();
        }

        /// <summary>pachinko.gd:678 on_gone: balls already in the air land and pay as usual.</summary>
        public override bool OnGone(int pid) => false;

        public override void Teardown() => Flying.Clear();   // (casino.teardown refunds the escrow: balls in the air go back)

        /// <summary>pachinko.gd:687-694 _sync: each cabinet [fever s, tilt s, power, owner, tray], to everyone when it changes.</summary>
        void Sync(bool force = false)
        {
            var s = new List<object?>(Cabs.Count);
            var key = new System.Text.StringBuilder();
            foreach (var c in Cabs)
            {
                long fe = (long)Math.Ceiling(c.Fever), ti = (long)Math.Ceiling(c.Tilt);
                double pw = GdMath.Snapped(c.Power, 0.01);
                s.Add(new List<object?> { fe, ti, pw, (long)c.Pid, (long)c.Queue });
                key.Append(fe).Append(',').Append(ti).Append(',').Append(pw).Append(',').Append(c.Pid).Append(',').Append(c.Queue).Append(';');
            }
            string k = key.ToString();
            if (k == _cabsSent && !force)
                return;
            _cabsSent = k;
            Bcast("_c_cabs", s);
        }

        public override void OnJoin(int pid) => Sync(true);

        /// <summary>pachinko.gd:702-717 lab_rtp: n balls at the sweet spot with auto-fire timing (reseeds the table's rng, 2024).</summary>
        public (double Rtp, bool Ok) LabRtp(int n)
        {
            _rng = new GodotRng(2024);
            long cost = 0, back = 0;
            int feverLeft = 0;
            for (int k = 0; k < n; k++)
            {
                cost++;
                string r = P.Drop(_rng, P.Sweet, feverLeft > 0);
                if (feverLeft > 0)
                    feverLeft--;
                if (r == "tulip")
                    back += P.TulipPay;
                else if (r == "fever")
                    back += P.FeverPay;
                else if (r == "start")
                    feverLeft = (int)(P.FeverTime / FireGap);
            }
            double rtp = (double)back / cost;
            return (GdMath.Snapped(rtp, 0.001), Math.Abs(rtp - 0.92) < 0.03);
        }

        // ------------------------------------------------------------------ client

        public sealed class Ball
        {
            public int Cab;
            public List<Vec2> Path = new List<Vec2>();
            public Vec2 End;
            public double T;
            public string Pocket = "out";
        }

        /// <summary>Client: the balls on the boards (each plays its own sim's path; at most 64).</summary>
        public readonly List<Ball> Balls = new List<Ball>();
        /// <summary>Client: where to draw each ball now (cabinet, board u / v; BoardPoint gives the world point).</summary>
        public readonly List<(int Cab, Vec2 Uv)> Drawn = new List<(int, Vec2)>();
        /// <summary>Client: each cabinet [fever s, tilt s, power, owner, tray] (the server's "_c_cabs").</summary>
        public readonly List<long[]> CabRows = new List<long[]>();
        public readonly List<double> CabPower = new List<double>();
        /// <summary>Client: the sign on top of each cabinet (TILT 7 / FEVER 12! / PEGGY'S), its tulips wide (FEVER) and lit (not tilted).</summary>
        public readonly string[] CabSign = { "STEEL RAIN", "STEEL RAIN", "STEEL RAIN" };
        public readonly bool[] TulipWide = new bool[P.N], TulipLit = { true, true, true };
        /// <summary>Client: a nudge shakes the cabinet (seconds left; <see cref="ShakeZ"/> is its offset along z).</summary>
        public readonly double[] Shake = new double[P.N];
        public int DrawnMax, ClientMisfits;

        int MeId => Casino.Game.Net.MyId;

        public override void OnMsg(string op, List<object?> a)
        {
            switch (op)
            {
                case "_c_balls":
                    if (Casino.Game.Roster.Dedicated || !(a[0] is System.Collections.IList lst))
                        return;
                    foreach (var code in lst)
                    {
                        if (Balls.Count >= 64)
                            break;
                        long c = I(code);
                        int lu = (int)((c >> 4) & 1023), lv = (int)((c >> 14) & 255), sd = (int)((c >> 22) & 65535);
                        var r = P.Sim(lu, lv, sd);
                        string want = PocketNames[(int)((c >> 2) & 3)];
                        if (r.Pocket != want)
                            ClientMisfits++;
                        Balls.Add(new Ball { Cab = (int)(c & 3), Path = r.Path, End = r.End, T = ((c >> 38) & 31) / 20.0, Pocket = want });
                    }
                    break;
                case "_c_cabs":
                    CabRows.Clear();
                    CabPower.Clear();
                    if (a[0] is System.Collections.IList rows)
                        foreach (var row in rows)
                            if (row is System.Collections.IList r && r.Count >= 5)
                            {
                                CabRows.Add(new[] { I(r[0]), I(r[1]), 0L, I(r[3]), I(r[4]) });
                                CabPower.Add(F(r[2]));
                            }
                    break;
                case "_c_nudge":
                {
                    int i = (int)I(a[0]);
                    if (i >= 0 && i < Shake.Length)
                        Shake[i] = 0.35;
                    break;
                }
            }
        }

        /// <summary>pachinko.gd:749-765 ball_at: where a ball is t s after it was fired (board u, v): up the rail and over the top,
        /// then its path.</summary>
        public static Vec2 BallAt(List<Vec2> path, double t)
        {
            if (path.Count == 0)
                return new Vec2(-0.46f, (float)P.OutV);
            if (t < P.LaunchT)
            {
                double s = t / P.LaunchT;
                var top = new Vec2(-0.46f, (float)(P.EntryV + 0.02));
                if (s < 0.55)
                    return new Vec2(-0.46f, (float)GdMath.Lerp(P.OutV + 0.05, top.Y, s / 0.55));
                float k = (float)((s - 0.55) / 0.45);   // over the top: a little arc to where the sim starts
                var e = path[0];
                var mid = new Vec2((top.X + e.X) * 0.5f, (float)(P.EntryV + 0.1));
                return Vec2.Lerp(Vec2.Lerp(top, mid, k), Vec2.Lerp(mid, e, k), k);
            }
            double f = (t - P.LaunchT) * 30.0;
            int i = (int)f;
            if (i >= path.Count - 1)
                return path[path.Count - 1];
            return Vec2.Lerp(path[i], path[i + 1], (float)(f - i));
        }

        /// <summary>pachinko.gd:768-811 _process (the state; the multimesh and the cabinets' nodes are the view's).</summary>
        public override void ClientTick(double dt)
        {
            foreach (var b in Balls)
                b.T += dt;
            Balls.RemoveAll(b => b.T >= P.LaunchT + b.Path.Count / 30.0 + 0.35);
            Drawn.Clear();
            foreach (var b in Balls)
            {
                var uv = BallAt(b.Path, b.T);
                double endT = P.LaunchT + b.Path.Count / 30.0;
                if (b.T > endT)
                    uv.Y -= (float)((b.T - endT) * (b.Pocket != "out" ? 0.25 : 0.8));   // into the pocket / out the bottom
                if (Drawn.Count < 64)
                    Drawn.Add((b.Cab, uv));
            }
            DrawnMax = Math.Max(DrawnMax, Drawn.Count);
            for (int i = 0; i < P.N; i++)
                Shake[i] = Math.Max(0.0, Shake[i] - dt);
            DrawCabs();
        }

        /// <summary>The view's cabinet offset along z while it shakes (pachinko.gd:811).</summary>
        public double ShakeZ(int i) => Math.Sin(Shake[i] * 60.0) * 0.02 * Shake[i] / 0.35;

        /// <summary>pachinko.gd:792-837 _draw_cabs / _draw_leds: the sign, the tulips, the knob LED (POWER 68%, FEVER / TILT /
        /// TRAY) and IN USE on someone else's ball keypad.</summary>
        void DrawCabs()
        {
            for (int i = 0; i < Math.Min(CabRows.Count, P.N); i++)
            {
                var c = CabRows[i];
                CabSign[i] = c[1] > 0 ? "TILT " + c[1] : (c[0] > 0 ? "FEVER " + c[0] + "!" : "STEEL RAIN");
                if (_signT[i] is WText st)
                    st.Text = CabSign[i];
                TulipWide[i] = c[0] > 0;
                TulipLit[i] = c[1] <= 0;
                if (i >= Leds.Count)
                    continue;
                long own = c[3];
                string txt = "POWER " + (long)Math.Round(CabPower[i] * 100.0) + "%";
                var col = new Rgba(0.55f, 0.8f, 1.0f);
                if (c[1] > 0)
                {
                    txt = "TILT " + c[1];
                    col = new Rgba(1, 0.35f, 0.3f);
                }
                else if (c[0] > 0)
                {
                    txt += "\nFEVER " + c[0];
                    col = new Rgba(0.5f, 1, 0.45f);
                }
                else if (c[4] > 0)
                    txt += "\nTRAY " + c[4];
                var lk = Leds[i];
                if (lk.Status != txt || !lk.StatusCol.Equals(col))
                {
                    lk.Status = txt;
                    lk.StatusCol = col;
                    lk.Redraw(0);
                }
                string use = own != 0 && own != MeId ? "IN USE" : "";
                if (Kps[i].Status != use)
                {
                    Kps[i].Status = use;
                    Kps[i].StatusCol = new Rgba(1, 0.6f, 0.3f);
                    Kps[i].Redraw(Casino.Me.Chips);
                }
            }
        }

        /// <summary>pachinko.gd:842-851 focus_xf: at your eyes in front of the glass, the whole deck and board in view (a vantage).</summary>
        public override CasinoFocus? FocusXf(IPlayer me)
        {
            var lp = Btn.LastPress;
            if (!Btn.Engaged(Id) || lp == null)
                return null;
            int i = Split(lp.Value.Bid).I;
            if (i < 0 || i >= P.N)
                return null;
            var o = CabPos(i);
            var pos = o + new Vec3(2.6f, 2.4f, 0.0f);
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(o + new Vec3(0.4f, 1.355f, 0.0f) - pos), Look = true, Key = i.ToString() };
        }

        /// <summary>pachinko.gd:855-867 button_lit: not someone else's cabinet; FIRE / NUDGE not while tilted.</summary>
        public override bool ButtonLit(string bid)
        {
            var (i, key) = Split(bid);
            if (i < 0 || i >= CabRows.Count)
                return i >= 0;
            var c = CabRows[i];
            if (c[3] != 0 && c[3] != MeId)
                return false;
            if (key == "fire" || key == "nudge")
                return c[1] <= 0;
            return true;
        }
    }
}
