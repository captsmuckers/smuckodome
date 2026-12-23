using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using PS = SmuckoDome.Core.Casino.PinballSim;
using Bld = SmuckoDome.Game.World.Build;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/pinball.gd (P4-CAS-41 / 42, over Core <see cref="PinballSim"/>): COSMIC COOKOUT, a real pinball
    /// machine in THE REC ROOM against the north wall. The table itself (physics + rules) is the Core sim; this is the
    /// cabinet, the money, the network and the client state the look reads.
    /// Play: aim at the cabinet, then PLAY 10 / 25 / 50 on the lockdown bar: that many chips for a 3-ball game. You're seated
    /// (frozen) at the machine and the camera looks down the playfield (fixed, your body off your own screen). {jump} or
    /// {use} stands you up: a game under way ends there and pays what the score has reached.
    /// Network (server-authoritative, responsive for the player): the player's own client runs the same deterministic sim
    /// (predicted) from the server's start state, steps it with its own inputs at once and sends the input bits per tick
    /// (<see cref="PinballReq"/> "s_in"); the server steps the authoritative sim with those bits at those ticks, waits for
    /// them up to MaxLag ticks behind its clock (then steps on with the last bits), never runs ahead of real time, and sends
    /// its state back every SyncEvery ticks: where the prediction differs the client rewinds and replays. The score, drains
    /// and payout are only ever the server's. Everyone else near the cabinet gets a small view packet 20 times a second.
    /// Fair: one player at a time; nobody else can press its buttons (ButtonEnabled / OwnerOf) or feed it inputs.
    /// </summary>
    public sealed partial class PinballTable : CasinoTable
    {
        public const string Tid = "pinball";
        public override string Id => Tid;
        /// <summary>pinball.gd:28-29 SPOT (casino space: the cabinet's front edge, on the floor) and YAW (0: the player stands
        /// south of it, facing north).</summary>
        public static readonly Vec3 Spot = new Vec3(11.4f, 0, 13.95f);
        public const double Yaw = 0.0;
        public static readonly long[] Prices = { 10, 25, 50 };
        /// <summary>pinball.gd:32 PAY: score -&gt; payout (x the price).</summary>
        public static readonly (long Score, long Mult)[] Pay = { (115000, 1), (270000, 2), (625000, 3) };
        public const double TiltDeg = 6.5;
        /// <summary>pinball.gd:34 FIELD_O (cabinet space: the playfield's front edge, middle).</summary>
        public static readonly Vec3 FieldO = new Vec3(0.0f, 0.86f, -0.08f);
        public const int Ahead = 6, MaxLag = 30, SyncEvery = 6, ViewEvery = 3, Hist = 150, HsN = 5;
        public const double WatchR = 14.0;

        // ---- server
        /// <summary>The authoritative table (every peer has one: the host's own game draws from it).</summary>
        public PS Sim = new PS();
        public int Player;
        public long Price;
        public long Gid;
        /// <summary>tick -&gt; input bits from the player.</summary>
        public readonly Dictionary<long, int> Ins = new Dictionary<long, int>();
        long _chead;
        /// <summary>Server ticks since the game started.</summary>
        public long Frames;
        int _lastBits;
        public bool Playing;
        int _syncT, _viewT;
        readonly List<long> _evq = new List<long>();
        /// <summary>The high scores [name, score], best first.</summary>
        public readonly List<(string Name, long Score)> Hs = new List<(string, long)>();
        long _lastScore;
        bool _closing;
        GodotRng _rng = new GodotRng(1);
        /// <summary>pinball.gd:57 st (labs).</summary>
        public int Games, Forced, Late, Syncs, Abandoned;
        public long BetSum, Paid;
        /// <summary>Labs / screenshots: a bot plays for the player on the server.</summary>
        public Bot? LabBot;
        /// <summary>Labs (server): what the net lab's clients saw (name -&gt; report), heard only while LabListen is on.</summary>
        public bool LabListen;
        public readonly GdDict<string, GdDict<string, object?>> LabReports = new GdDict<string, GdDict<string, object?>>();
        /// <summary>Keep the high scores in a file (off in the editor: the test runner never writes the player's file).</summary>
        public static bool HsPersist = !Application.isEditor;

        public PinballTable()
        {
            Steps = (long[])Prices.Clone();
            BetMin = Prices[0];
            BetMax = Prices[Prices.Length - 1];
            Limit = Prices[Prices.Length - 1];
        }

        public override string PlayName() => Help.Tables.TryGetValue(Tid, out var h) ? h.Name : "COSMIC COOKOUT";

        // ------------------------------------------------------------------ geometry (Godot space)

        /// <summary>pinball.gd:118 w: cabinet space -&gt; world (Godot).</summary>
        public static Vec3 W(Vec3 v) => L.At(Spot) + Vec3.Transform(v, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(Yaw * Math.PI / 180.0)));

        /// <summary>pinball.gd:123 fp: a point on the playfield (sim u, v; h above the wood) in field space.</summary>
        public static Vec3 Fp(double u, double v, double h = 0.0) => new Vec3((float)(u - PS.W * 0.5), (float)h, (float)-v);

        /// <summary>pinball.gd:128 field_xf: field space -&gt; cabinet space (tilted TILT_DEG about X, at FIELD_O).</summary>
        public static Vec3 FieldToCab(Vec3 f) => FieldO + Vec3.Transform(f, Quat.CreateFromAxisAngle(Vec3.UnitX, (float)(TiltDeg * Math.PI / 180.0)));

        /// <summary>A playfield point (u, v, h) in the world (Godot).</summary>
        public static Vec3 OnField(double u, double v, double h = 0.0) => W(FieldToCab(Fp(u, v, h)));

        /// <summary>pinball.gd:133 stand_local: where the player stands (cabinet space): at the lockdown bar.</summary>
        public static readonly Vec3 StandLocal = new Vec3(0.0f, 1.0f, 0.5f);
        public static Vec3 StandPos() => W(StandLocal);

        /// <summary>pinball.gd:141-146 payout.</summary>
        public static long Payout(long price, long score)
        {
            long m = 0;
            foreach (var t in Pay)
                if (score >= t.Score)
                    m = t.Mult;
            return price * m;
        }

        public static long[] Levels()
        {
            var o = new long[Pay.Length];
            for (int i = 0; i < Pay.Length; i++)
                o[i] = Pay[i].Score;
            return o;
        }

        /// <summary>pinball.gd:1495-1497 zone_at: the walk-up zone in front of the cabinet (not in casino_layout's list).</summary>
        public static bool ZoneAt(Vec3 pos)
        {
            var d = Vec3.Transform(pos - L.At(Spot), Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(-Yaw * Math.PI / 180.0)));
            return d.Z > 0.1f && d.Z < 1.4f && Math.Abs(d.X) < 0.5f && d.Y < 2.0f;
        }

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>pinball.gd:158-182 build: the body's collider and the PLAY buttons on the lockdown bar (pickable on the
        /// server too); the placeholder look where something draws (the real cabinet is the PC's view card).</summary>
        public override void Build()
        {
            Sim = new PS { Prizes = Levels() };
            Bld.Collider(Root, new Vec3(0.78f, 1.9f, 1.45f), W(new Vec3(0, 0.95f, -0.745f)), Yaw);
            var cols = new[] { new Rgba(0.4f, 0.9f, 1.0f), new Rgba(1.0f, 0.8f, 0.2f), new Rgba(1.0f, 0.35f, 0.3f) };
            for (int k = 0; k < Prices.Length; k++)
            {
                float px = -0.17f + k * 0.17f;
                Btn.Add(this, "g" + Prices[k], Root, WorldButtonPose.Face(W(new Vec3(px, 0.875f, 0.035f)), new Vec3(0, 0, 1), new Vec3(0, 1, 0)), new ButtonOptions
                {
                    Glyph = "PLAY " + Prices[k], Label = "PLAY " + Prices[k] + " CHIPS (3 BALLS)", Color = cols[k], Size = new Vec3(0.14f, 0.035f, 0.07f), GlyphH = 0.028,
                });
            }
            if (Bld.Draws)
                BuildLooks();
        }

        /// <summary>pinball.gd:185-187 server_start.</summary>
        public override void ServerStart()
        {
            _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));
            LoadHs();
            SendState();
        }

        /// <summary>Labs: a seeded game seed.</summary>
        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        // ------------------------------------------------------------------ the money and the machine (server)

        public override bool BettingOpen() => !Playing;

        public override bool InRange(IPlayer p) => p.PeerId == Player && Vec3.Distance(p.Position, StandPos()) < 2.5f;

        public override bool Legal(string kind) => kind == "game";

        /// <summary>pinball.gd:648-654 owner_of: the player, else whoever is in the machine.</summary>
        public override long OwnerOf(string place)
        {
            if (Player != 0)
                return Player;
            foreach (var kv in Btn.Inside)
                if (kv.Value.Tid == Id)
                    return kv.Key;
            return 0;
        }

        public override bool ButtonEnabled(int pid, string bid)
        {
            if (Player != 0 && Player != pid)
                return false;   // someone else's machine: hands off
            return !Playing;
        }

        /// <summary>pinball.gd:663-674 on_button: PLAY &lt;price&gt;.</summary>
        public override void OnButton(int pid, string bid)
        {
            if (!bid.StartsWith("g", StringComparison.Ordinal) || Playing)
                return;
            if (!long.TryParse(bid.Substring(1), out long pr) || Array.IndexOf(Prices, pr) < 0)
                return;
            Player = pid;
            string err = Casino.TryBet(pid, Id, "game", pr);
            if (err == "balance")
            {
                Casino.PityCheck(pid);
                Casino.Pop(pid, W(new Vec3(0, 1.5f, 0.1f)), "NOT ENOUGH CHIPS", Casino.PopRed, 0.8);
            }
            SendState();
        }

        /// <summary>pinball.gd:678-700 on_bet: the chips are in escrow, the game starts.</summary>
        public override void OnBet(int pid, string kind, long amount)
        {
            var p = Casino.PlayerOf(pid);
            Player = pid;
            Price = amount;
            Gid++;
            Playing = true;
            Ins.Clear();
            _chead = 0;
            Frames = 0;
            _lastBits = 0;
            _syncT = 0;
            _viewT = 0;
            _evq.Clear();
            Games++;
            BetSum += amount;
            long seedV = _rng.Randi();
            Sim.NewGame(seedV, Levels());
            if (p != null && !Casino.Seats.ContainsKey(pid))
                Casino.Sit(p, Id, 0, StandPos(), Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(Yaw * Math.PI / 180.0)));
            ToPeerMsg(pid, "_c_start", Gid, Sim.ToArray(), Frames);
            SendState();
        }

        /// <summary>pinball.gd:704-726 _finish: the game is over (or abandoned): pay by the score, high scores.</summary>
        void Finish(string why)
        {
            if (!Playing)
                return;
            Playing = false;
            long score = Sim.Score;
            long pay = Payout(Price, score);
            if (why == "over")
                SendSync();   // (the player's prediction ends on the server's own last state)
            Casino.Settle(Id, Player, Price, pay, true);
            Paid += pay;
            if (why != "over")
            {
                Abandoned++;
                Sim.Phase = PS.P_OVER;
            }
            _lastScore = score;
            string nm = Player != 0 ? Casino.Mode.PNameOf(Player) : "?";
            if (HsAdd(nm, score))
                SaveHs();
            if (pay >= Price * 3)
                Casino.Callout(GdFormat.F("%s scored %s on COSMIC COOKOUT!", nm, PS.Fmt(score)));
            if (_closing)
                return;   // (the lobby is closing: nobody to show it to)
            SendView(true);
            Bcast("_c_over", Gid, score, pay, Price);
            SendState();
        }

        void Abandon() => Finish("left");

        /// <summary>pinball.gd:734-739 on_stand: stood up ({jump}, {use}, a slap can't: guarded): the game ends there.</summary>
        public override void OnStand(int pid, int idx)
        {
            if (pid != Player)
                return;
            Abandon();
            Btn.Drop(pid);
            Player = 0;
            SendState();
        }

        /// <summary>pinball.gd:742-743: a game under way is riding: Tick ends it and pays the score so far.</summary>
        public override bool OnGone(int pid) => false;

        /// <summary>pinball.gd:749-751 cash_up: SMUCKO'S is closing (casino.gd:666-668 calls it before the escrow is
        /// refunded): a game under way pays its score, not just the price back.</summary>
        public void CashUp()
        {
            _closing = true;
            Abandon();
        }

        public override void Teardown()
        {
            Playing = false;
            Player = 0;
        }

        /// <summary>pinball.gd:759-787 tick.</summary>
        public override void Tick(double dt)
        {
            if (Player != 0)
            {
                var p = Casino.PlayerOf(Player);
                bool gone = p == null;
                bool away = !gone && !Casino.Seats.ContainsKey(Player) && (Btn.InOf(Player)?.Tid ?? "") != Id;
                if (gone || away)
                {
                    Abandon();
                    if (!gone && Casino.Seats.ContainsKey(Player))
                        Casino.Stand(p!);
                    Player = 0;
                    SendState();
                }
                else if (Casino.Seats.ContainsKey(Player) && (Casino.PressedOf(Player) & 1) != 0)
                {
                    int was = Player;
                    Casino.Stand(p!);   // ({jump} at the machine: up and away (OnStand ends a game under way))
                    Btn.Drop(was);
                }
            }
            if (!Playing)
                return;
            Frames++;
            ServerSteps();
            if (Sim.Phase == PS.P_OVER)
            {
                Finish("over");
                return;
            }
            if (++_syncT >= SyncEvery)
            {
                _syncT = 0;
                SendSync();
            }
            if (++_viewT >= ViewEvery)
            {
                _viewT = 0;
                SendView(false);
            }
        }

        bool HostPlays => Player == Casino.Game.Net.MyId && !Casino.Game.Roster.Dedicated;

        /// <summary>pinball.gd:792-807 _server_steps: as far as the player has sent (never ahead of the clock), or on with the
        /// last bits once they're MaxLag behind.</summary>
        void ServerSteps()
        {
            if (LabBot != null)
            {
                Ins[Sim.Tick + 1] = LabBot.Bits(Sim);
                _chead = Sim.Tick + 1;
            }
            else if (HostPlays)
            {
                Ins[Sim.Tick + 1] = ReadBits();
                _chead = Sim.Tick + 1;
            }
            int n = 0;
            while (n < 6 && Sim.Tick < Math.Min(_chead, Frames + Ahead))
            {
                StepOne();
                n++;
            }
            while (n < 6 && Sim.Tick < Frames - MaxLag)
            {
                Forced++;
                StepOne();
                n++;
            }
        }

        void StepOne()
        {
            long t = Sim.Tick + 1;
            int b = Ins.TryGetValue(t, out var v) ? v : _lastBits;
            Ins.Remove(t);
            _lastBits = b;
            Sim.Step(b);
            foreach (var e in Sim.Ev)
                if (_evq.Count < 120)
                {
                    _evq.Add(e.Kind);
                    _evq.Add(Math.Clamp(e.Arg, 0, 255));
                }
            if (Casino.Game.Roster.Dedicated || Player != Casino.Game.Net.MyId || LabBot != null)
                Sim.Ev.Clear();   // (the host's own game plays its sounds from Sim.Ev in ClientTick)
        }

        /// <summary>Server: a client's pinball request (<see cref="PinballReq"/>; the router reads it at once: FishNet reuses
        /// the instance). s_in = input bits, s_quit = leave, s_lab = a lab client's report.</summary>
        public void OnReq(int pid, PinballReq m)
        {
            switch (m.Op)
            {
                case "s_in":
                    if (pid == Player && m.Args.Count >= 3 && m.Args[0] is long && m.Args[1] is long && m.Args[2] is List<object?> l && l.Count <= 16 && l.TrueForAll(x => x is long))
                    {
                        var bits = new int[l.Count];
                        for (int i = 0; i < bits.Length; i++)
                            bits[i] = (int)I(l[i]);
                        SIn(pid, I(m.Args[0]), I(m.Args[1]), bits);
                    }
                    break;
                case "s_quit":
                    Quit(pid);
                    break;
                case "s_lab":
                    if (LabListen && m.Args.Count >= 2 && m.Args[0] is string nm && m.Args[1] is GdDict<string, object?> d)
                        LabReports[nm] = new GdDict<string, object?>(d);
                    break;
            }
        }

        /// <summary>pinball.gd:831-843 _s_in: the player's bits (the last 8 ticks up to head); anyone else's are dropped.</summary>
        public void SIn(int pid, long g, long head, int[] bits)
        {
            if (pid != Player || g != Gid || !Playing)
                return;
            if (head > Frames + Ahead + 120 || head < 0)
                return;   // (nonsense: way ahead of the clock)
            for (int k = 0; k < bits.Length; k++)
            {
                long t = head - bits.Length + 1 + k;
                if (t <= Sim.Tick)
                {
                    if (k == bits.Length - 1)
                        Late++;
                    continue;
                }
                Ins[t] = bits[k] & 15;
            }
            _chead = Math.Max(_chead, head);
        }

        /// <summary>pinball.gd:854-861 _quit.</summary>
        public void Quit(int pid)
        {
            if (pid != Player)
                return;
            var p = Casino.PlayerOf(pid);
            if (p != null && Casino.Seats.ContainsKey(pid))
                Casino.Stand(p);   // (OnStand ends the game)
            else
                OnStand(pid, 0);
        }

        void SendSync()
        {
            if (Player == Casino.Game.Net.MyId || LabBot != null)
                return;
            Syncs++;
            ToPeerMsg(Player, "_c_sync", Gid, Sim.ToArray(), Frames);
        }

        /// <summary>pinball.gd:872-906 _send_view: the view packet (everyone near the cabinet but the player): balls, flippers,
        /// plunger, lamps, events, the display. Quantised as Godot's: ball positions in 1/20000 (int16 range), flipper angles
        /// in 1/10000, the pull in 1/255. As a list: [tick, phase, ball_n, score, drops, pull, fa0, fa1, [bst, x, y]*,
        /// lamp bits (one long), [kind, arg]*, text].</summary>
        void SendView(bool final)
        {
            var balls = new List<object?>();
            for (int i = 0; i < PS.MaxBalls; i++)
                if (Sim.Bst[i] != 0)
                {
                    balls.Add((long)Sim.Bst[i]);
                    balls.Add((long)(int)(Math.Clamp(Sim.Bx[i], -0.1, 1.5) * 20000.0) - 10000);
                    balls.Add((long)(int)(Math.Clamp(Sim.Bst[i] != 3 ? Sim.By[i] : Sim.Bt[i], -0.1, 1.5) * 20000.0) - 10000);
                }
            long lamps = 0;
            var lb = Sim.LampBits();
            for (int k = 0; k < lb.Length && k < 8; k++)
                lamps |= (long)lb[k] << (8 * k);
            var ev = new List<object?>(_evq.Count);
            foreach (var e in _evq)
                ev.Add(e);
            _evq.Clear();
            var pkt = new List<object?>
            {
                Sim.Tick, (long)Sim.Phase, (long)Sim.BallN, Sim.Score, (long)Sim.DropsBits, (long)(int)(Sim.Pull * 255.0),
                (long)(short)(int)(Sim.Fa[0] * 10000.0), (long)(short)(int)(Sim.Fa[1] * 10000.0), balls, lamps, ev, Sim.DisplayText(),
            };
            var watch = W(new Vec3(0, 1, -0.6f));
            foreach (var q in Casino.InsidePlayers())
            {
                int pid = q.PeerId;
                if (pid == Player && LabBot == null)
                    continue;
                if (Vec3.Distance(q.Position, watch) > WatchR && !final)
                    continue;
                ToPeerMsg(pid, "_c_view", Gid, pkt);
            }
        }

        GdDict<string, object?> StateDict()
        {
            var hs = new List<object?>();
            foreach (var r in Hs)
                hs.Add(new List<object?> { r.Name, r.Score });
            return new GdDict<string, object?>
            {
                ["own"] = (long)Player, ["nm"] = Player != 0 ? Casino.Mode.PNameOf(Player) : "", ["on"] = Playing, ["price"] = Price, ["gid"] = Gid,
                ["hs"] = hs, ["last"] = _lastScore,
            };
        }

        /// <summary>pinball.gd:910-917 _send_state: the machine's state for everyone (reliable, on changes).</summary>
        void SendState() => Bcast("_c_st", StateDict());

        /// <summary>pinball.gd:920-923 on_join.</summary>
        public override void OnJoin(int pid) => ToPeerMsg(pid, "_c_st", StateDict());

        // ------------------------------------------------------------------ high scores (server, saved)

        string HsPath => "pinball_scores" + Casino.Session.Wallets.Store.LabTag() + ".json";

        /// <summary>pinball.gd:932-937 _load_hs.</summary>
        void LoadHs()
        {
            Hs.Clear();
            if (HsPersist)
            {
                string? txt = null;
                try { txt = Casino.Session.Wallets.Files.ReadOrNull(HsPath); }
                catch (Exception e) { Debug.LogWarning("pinball: high scores unreadable: " + e.Message); }
                if (txt != null && GdJson.Parse(txt) is System.Collections.IList rows)
                {
                    foreach (var r in rows)
                        if (r is System.Collections.IList row && row.Count >= 2)
                            Hs.Add((row[0] as string ?? "?", I(row[1])));
                    return;
                }
            }
            Hs.Add(("DAD", 400000));
            Hs.Add(("GRANDMA", 250000));
            Hs.Add(("UNCLE RICK", 150000));
            Hs.Add(("LILITH", 100000));
            Hs.Add(("DALE", 50000));
        }

        void SaveHs()
        {
            if (!HsPersist)
                return;
            var rows = new List<object?>();
            foreach (var r in Hs)
                rows.Add(new List<object?> { r.Name, r.Score });
            try { Casino.Session.Wallets.Files.WriteAtomic(HsPath, GdJson.Stringify(rows)); }
            catch (Exception e) { Debug.LogWarning("pinball: high scores not saved: " + e.Message); }
        }

        /// <summary>pinball.gd:946-954 _hs_add.</summary>
        public bool HsAdd(string nm, long score)
        {
            if (score <= 0)
                return false;
            if (Hs.Count >= HsN && score <= Hs[Hs.Count - 1].Score)
                return false;
            string n = nm.Length > 12 ? nm.Substring(0, 12) : nm;
            Hs.Add((n.ToUpperInvariant(), score));
            var stable = StableSort(Hs);   // (an equal score stays behind the older one)
            Hs.Clear();
            for (int i = 0; i < stable.Count && i < HsN; i++)
                Hs.Add(stable[i]);
            return true;
        }

        static List<(string Name, long Score)> StableSort(List<(string Name, long Score)> l)
        {
            var idx = new List<int>();
            for (int i = 0; i < l.Count; i++)
                idx.Add(i);
            idx.Sort((a, b) => l[a].Score != l[b].Score ? l[b].Score.CompareTo(l[a].Score) : a.CompareTo(b));
            var o = new List<(string, long)>();
            foreach (var i in idx)
                o.Add(l[i]);
            return o;
        }

        // ------------------------------------------------------------------ the bot (labs, screenshots)

        /// <summary>pinball_sim.gd:1316-1384 Bot (not in the Core port): a simulated player. Flips when a ball comes into
        /// reach of a flipper (after a reaction delay, with misses), holds a cradled ball now and then, plunges with a random
        /// pull. skill 0..1. Godot's RandomNumberGenerator is <see cref="GodotRng"/>, so a seeded bot plays the same game.</summary>
        public sealed class Bot
        {
            public double Skill;
            readonly GodotRng _r;
            readonly int[] _hold = new int[2], _wait = new int[2], _cool = new int[2];
            int _pulling, _pullFor;

            public Bot(double skill, long seed)
            {
                Skill = skill;
                _r = new GodotRng(seed);
            }

            public int Bits(PS sim)
            {
                int b = 0;
                if (sim.Phase != PS.P_PLAY)
                    return 0;
                bool lane = false;
                for (int i = 0; i < PS.MaxBalls; i++)
                    if (sim.InLane(i) && sim.By[i] < 0.08 && Math.Abs(sim.Vy[i]) < 0.05)
                        lane = true;
                if (lane)
                {
                    if (_pullFor == 0)
                        _pullFor = _r.RandiRange(25, 58);
                    _pulling++;
                    if (_pulling < _pullFor)
                        b |= 4;
                    else
                    {
                        _pulling = 0;
                        _pullFor = 0;
                    }
                }
                for (int s = 0; s < 2; s++)
                {
                    if (_cool[s] > 0)
                        _cool[s]--;
                    if (_wait[s] > 0)
                    {
                        _wait[s]--;
                        if (_wait[s] == 0)
                            _hold[s] = _r.RandiRange(8, 16);
                    }
                    if (_hold[s] > 0)
                    {
                        _hold[s]--;
                        b |= 1 << s;
                        continue;
                    }
                    if (_wait[s] > 0 || _cool[s] > 0)
                        continue;
                    var p = PS.Pivots[s];
                    double px = p.X, py = p.Y;
                    double lo = s == 0 ? px - 0.005 : px - 0.08;
                    double hi = s == 0 ? px + 0.08 : px + 0.005;
                    for (int i = 0; i < PS.MaxBalls; i++)
                    {
                        if (sim.Bst[i] != 1 || sim.InLane(i))
                            continue;
                        double x = sim.Bx[i], y = sim.By[i], uy = sim.Vy[i];
                        double line = py + 0.015 - Math.Abs(x - px) * 0.25;
                        double soon = 99.0;
                        if (uy < -0.05)
                            soon = (y - line) / -uy * 60.0;
                        else if (y < line + 0.05 && Math.Abs(sim.Vx[i]) < 0.6)
                            soon = 0.0;   // (rolling about on the flipper)
                        double xi = x + sim.Vx[i] * soon / 60.0;
                        if (xi < lo || xi > hi || y < py - 0.03 || soon > 4.0 + 3.0 * (1.0 - Skill))
                            continue;
                        if ((double)_r.Randf() < 0.15 + 0.85 * Skill)
                        {
                            int a = _r.RandiRange(1, 3);
                            int c = _r.RandiRange(-2, 4);
                            _wait[s] = Math.Max(1, (int)soon - a + (int)((1.0 - Skill) * c));
                        }
                        else
                            _cool[s] = 25;   // (looked away: no flip this time)
                        break;
                    }
                }
                return b;
            }
        }
    }

    /// <summary>pinball.gd s_in / s_quit / s_lab_report (client -&gt; server): Op "s_in" Args [gid, head, [bits x8]] (unreliable
    /// ordered), "s_quit" [] and "s_lab" [name, dict] (reliable). The server routes it to <see cref="PinballTable.OnReq"/>.</summary>
    public sealed class PinballReq : INetMessage
    {
        public string Op = "";
        public List<object?> Args = new List<object?>();
        public void Write(NetWriter w) { w.String(Op); w.VarInt(Args.Count); foreach (var a in Args) w.Var(a); }
        public void Read(NetReader r)
        {
            Op = r.String();
            int n = r.Count(1, 8);
            Args = new List<object?>(n);
            for (int i = 0; i < n; i++)
                Args.Add(r.Var());
        }
    }
}
