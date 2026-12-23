using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.WorldButtons;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using C = SmuckoDome.Core.Casino.CrapsRules;
using Bld = SmuckoDome.Game.World.Build;
using WText = SmuckoDome.Game.World.WorldText;
using GdSpace = SmuckoDome.Game.Space.GdSpace;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// scripts/lobby/casino/craps.gd (P4-CAS-29, over Core <see cref="CrapsRules"/>): BACKYARD CRAPS in the Back Room, a felt
    /// pit with a padded back wall and two oversized fuzzy dice, played from two consoles on the north rail (keypad 10 to 100
    /// with its LED, PASS, DON'T PASS, ROLL, and the table's LED). Bets only on the come-out. ROLL: whoever presses it is the
    /// SHOOTER until they seven out (or walk off); Dale's tray throws both dice hard at the back wall: real physics dice with a
    /// random speed, spread and spin, now and then far too hard (more when drunk). A roll counts only if the dice left at
    /// 3 m/s or more, hit the back wall and each turned a full turn; the up faces are read once both are still (or after
    /// 4 s); a cocked die = NO ROLL. Nobody can touch the dice (<see cref="HouseProps"/>: touch_only -1, apart from every
    /// player and prop, CasinoFair). A point waiting 25 s with no ROLL: Dale rolls. Results go on the consoles' LEDs.
    /// The puck and the LED drawing are the client view (PC); the state is here.
    /// </summary>
    public sealed class CrapsTable : CasinoTable
    {
        public const string Tid = "craps";
        public override string Id => Tid;
        static readonly double[] RollSpeed = { 7.2, 8.6 };
        public const double Wild = 0.03, WildDrunk = 0.25, ShooterReach = 4.5, MinSpeed = 3.0, Settle = 0.3, ReadAfter = 4.0, GiveUp = 6.0;
        public const float Die = 0.3f;
        public const int Cons = 2;
        public const double TiltDeg = 32.0;
        const float ConW = 1.34f, ConD = 0.46f;
        static float BackX => CasinoRoom.Pit.X + CasinoRoom.PitSize.X * 0.5f;
        static readonly float[] ConX = { CasinoRoom.Pit.X - 1.4f, CasinoRoom.Pit.X + 1.4f };

        public sealed class Roll
        {
            public int By;
            public double T, Speed, Still;
            public double[] Rot = new double[2];
            public bool Wall, Shooter;
        }

        /// <summary>The table (point, bets, last rolls, msg, shooter, LED: Core).</summary>
        public readonly Core.Casino.CrapsTable T = new Core.Casino.CrapsTable();
        public readonly List<int> Dice = new List<int>();
        public Roll? Flying;
        public string Touched = "";
        readonly GdDict<int, int> _heldBy = new GdDict<int, int>();
        readonly GdDict<int, double> _idle = new GdDict<int, double>();
        double _homeT = -1.0;
        public double IdleT;
        readonly GdDict<int, int> _conOf = new GdDict<int, int>();
        GodotRng _rng = new GodotRng(1);
        bool _dirty = true;
        double _refresh;
        public int Throws, NoRolls, Off, CockedN, Placed, WildN, DaleRolled;
        readonly GdDict<int, string> _mineSent = new GdDict<int, string>();
        public readonly List<CasinoKeypad> Kps = new List<CasinoKeypad>();
        public readonly List<CasinoKeypad> Leds = new List<CasinoKeypad>();

        public CrapsTable()
        {
            Steps = Array.Empty<long>();
            BetMin = C.MinBet;
            BetMax = C.MaxBet;
            Limit = C.Limit;
        }

        // ------------------------------------------------------------------ geometry (room space unless said)

        public static Vec3 PitLo() => CasinoRoom.Pit - new Vec3(CasinoRoom.PitSize.X * 0.5f, 0, CasinoRoom.PitSize.Y * 0.5f);
        public static Vec3 PitHi() => CasinoRoom.Pit + new Vec3(CasinoRoom.PitSize.X * 0.5f, 0, CasinoRoom.PitSize.Y * 0.5f);

        /// <summary>craps.gd:77-82 in_pit (world).</summary>
        public static bool InPit(Vec3 pos)
        {
            var d = pos - L.C;
            var lo = PitLo();
            var hi = PitHi();
            return d.X > lo.X && d.X < hi.X && d.Z > lo.Z && d.Z < hi.Z && d.Y < 2.0f;
        }

        /// <summary>Where the dice leave Dale's tray (world).</summary>
        public static Vec3 LaunchPos(int k) => L.At(new Vec3(PitLo().X + 0.35f, 1.15f, CasinoRoom.Pit.Z - 0.2f + k * 0.4f));
        public static Vec3 TrayPos(int k) => L.At(new Vec3(PitLo().X - 0.45f, 0.95f + Die * 0.5f + 0.02f, PitHi().Z - 0.3f - k * 0.4f));
        public static Vec3 ConC(int i) => L.At(new Vec3(ConX[i], 0.98f, PitLo().Z - 0.47f));
        public static Vec3 DeskN() => new Vec3(0, (float)Math.Cos(TiltDeg * Math.PI / 180.0), -(float)Math.Sin(TiltDeg * Math.PI / 180.0));
        public static Vec3 DeskD() => new Vec3(0, -(float)Math.Sin(TiltDeg * Math.PI / 180.0), -(float)Math.Cos(TiltDeg * Math.PI / 180.0));
        /// <summary>A point on console i: u toward the player, a across (+ = the player's right, facing the pit = -X).</summary>
        public static Vec3 OnDesk(int i, float u, float a) => ConC(i) + DeskD() * u + new Vec3(-a, 0, 0);
        public static Vec3 ConSpot(int i) { var c = ConC(i); return new Vec3(c.X, L.C.Y, c.Z - 0.75f); }

        /// <summary>craps.gd:120-125 at_console (casino_layout).</summary>
        public static int AtConsole(Vec3 pos)
        {
            for (int i = 0; i < Cons; i++)
            {
                var d = pos - ConSpot(i);
                if (Math.Abs(d.X) < 0.6f && d.Z > -0.5f && d.Z < 0.3f && d.Y < 2.0f)
                    return i;
            }
            return -1;
        }

        public static (int I, string Key) Split(string bid) => RouletteTable.Split(bid);

        // ------------------------------------------------------------------ build (every peer)

        /// <summary>craps.gd:193-226 build: the felt, the rails and the clear guards over them, the padded back wall, Dale's tray,
        /// the consoles.</summary>
        public override void Build()
        {
            var lo = PitLo();
            var hi = PitHi();
            var c = CasinoRoom.Pit;
            var ps = CasinoRoom.PitSize;
            var rail = new Rgba(0.45f, 0.15f, 0.12f);
            if (Bld.Draws)
            {
                Bld.Box(Root, new Vec3(ps.X, 0.03f, ps.Y), L.At(c + new Vec3(0, 0.015f, 0)), CasinoRoom.Felt, default, false);
                Bld.Paint(Root, "BACKYARD CRAPS", L.At(c + new Vec3(-0.6f, 0.035f, 0.3f)), 70, new Rgba(1, 0.95f, 0.75f), 180.0);   // (craps.gd:198)
            }
            foreach (var s in new[] { -1f, 1f })
                Bld.Box(Root, new Vec3(ps.X + 0.4f, 0.5f, 0.2f), L.At(new Vec3(c.X, 0.25f, c.Z + s * (ps.Y * 0.5f + 0.1f))), rail);
            Bld.Box(Root, new Vec3(0.2f, 0.5f, ps.Y), L.At(new Vec3(lo.X - 0.1f, 0.25f, c.Z)), rail);
            foreach (var s in new[] { -1f, 1f })   // clear guards above the long rails: dice bounce back in
                Bld.Collider(Root, new Vec3(ps.X + 0.4f, 1.5f, 0.2f), L.At(new Vec3(c.X, 1.25f, c.Z + s * (ps.Y * 0.5f + 0.1f))));
            Bld.Collider(Root, new Vec3(0.3f, 1.2f, ps.Y + 0.4f), L.At(new Vec3(hi.X + 0.15f, 1.7f, c.Z)));
            Bld.Box(Root, new Vec3(0.3f, 1.1f, ps.Y + 0.4f), L.At(new Vec3(hi.X + 0.15f, 0.55f, c.Z)), new Rgba(0.15f, 0.15f, 0.18f));
            if (Bld.Draws)
                for (int i = 0; i < 7; i++)
                    for (int j = 0; j < 3; j++)
                        Bld.Box(Root, new Vec3(0.1f, 0.14f, 0.14f), L.At(new Vec3(hi.X - 0.03f, 0.25f + j * 0.3f, lo.Z + 0.3f + i * 0.4f)), new Rgba(0.25f, 0.25f, 0.3f), new Vec3(45, 0, 0), false);
            Bld.Box(Root, new Vec3(0.5f, 0.95f, 0.9f), L.At(new Vec3(lo.X - 0.45f, 0.475f, hi.Z - 0.5f)), new Rgba(0.32f, 0.2f, 0.12f));
            for (int i = 0; i < Cons; i++)
                Console(i);
            if (Bld.Draws)
            {
                // craps.gd:216-221: the POINT puck on the felt (OFF on the come-out), its number lying on it
                Bld.Cyl(Root, 0.22, 0.05, L.At(new Vec3(c.X + 1.6f, 0.055f, lo.Z + 0.6f)), new Rgba(0.12f, 0.12f, 0.12f), default, false);
                _puckT = Bld.LabelText(Root, "OFF", L.At(new Vec3(c.X + 1.6f, 0.085f, lo.Z + 0.6f)), 48, new Rgba(1, 1, 1), false, 0.004, 0);
                if (_puckT != null)
                    _puckT.transform.localRotation = WText.Facing(UnityEngine.Vector3.up, UnityEngine.Vector3.forward);
            }
        }

        /// <summary>The drawn puck (null where nothing draws).</summary>
        WText? _puckT;

        /// <summary>craps.gd:136-186 _console.</summary>
        void Console(int i)
        {
            var n = DeskN();
            var d = DeskD();
            var across = new Vec3(-1, 0, 0);
            string pre = "c" + i + ".";
            var cc = ConC(i);
            Bld.Collider(Root, new Vec3(ConW, 0.8f, 0.34f), new Vec3(cc.X, L.C.Y + 0.42f, cc.Z + 0.04f));
            var kp = new CasinoKeypad(Btn, this, pre, C.MinBet, C.MaxBet, C.StartBet);
            Kps.Add(kp);
            kp.BuildKeys(Root, OnDesk(i, -0.12f, -0.58f) + n * 0.002f, across, d, n, 0.066f, 0.076f);
            kp.BuildPresets(Root, OnDesk(i, -0.12f, -0.335f), across, d, n, 0.064f, 0.076f);
            kp.BuildLed(Root, OnDesk(i, -0.1f, -0.165f) + n * 0.001f, -d, n, 0.17f, 0.13f);
            var lk = new CasinoKeypad(Btn, this, pre + "t.", 0, 0, 0);
            Leds.Add(lk);
            lk.BuildLed(Root, OnDesk(i, 0.075f, -0.165f) + n * 0.001f, -d, n, 0.17f, 0.13f);
            lk.LimText = "THE TABLE";
            Btn.Add(this, pre + "pass", Root, WorldButtonPose.Face(OnDesk(i, -0.1f, 0.08f), n, -d), new ButtonOptions
            {
                Glyph = "PASS", Label = "BET ON PASS", Color = new Rgba(0.3f, 0.8f, 0.35f), Size = new Vec3(0.2f, 0.045f, 0.13f), GlyphH = 0.05,
            });
            Btn.Add(this, pre + "dont", Root, WorldButtonPose.Face(OnDesk(i, -0.1f, 0.32f), n, -d), new ButtonOptions
            {
                Glyph = "DON'T\nPASS", Label = "BET ON DON'T PASS", Color = new Rgba(0.9f, 0.25f, 0.2f), Size = new Vec3(0.2f, 0.045f, 0.13f), GlyphH = 0.034,
            });
            Btn.Add(this, pre + "roll", Root, WorldButtonPose.Face(OnDesk(i, 0.09f, 0.2f), n, -d), new ButtonOptions
            {
                Glyph = "ROLL", Label = "ROLL THE DICE", Color = new Rgba(1.0f, 0.95f, 0.9f), Size = new Vec3(0.44f, 0.05f, 0.12f), GlyphH = 0.06, Ink = new Rgba(0.8f, 0.1f, 0.15f),
            });
            if (!Bld.Draws)
                return;
            Bld.Box(Root, new Vec3(ConW - 0.04f, 0.8f, 0.3f), new Vec3(cc.X, L.C.Y + 0.4f, cc.Z + 0.04f), new Rgba(0.35f, 0.12f, 0.1f), default, false);
            new KitBuilder(Root).Desk(cc, n, d, ConW, ConD).Done();
            // craps.gd:175-185: the payouts printed under PASS / DON'T PASS
            var face = WText.Facing(GdSpace.ToUnity(n), GdSpace.ToUnity(-d));
            foreach (var (txt, a) in new[] { ("PAYS 1:1 · WITH THE SHOOTER", 0.08f), ("PAYS 1:1 · 12 PUSHES", 0.32f) })
            {
                var l = Bld.LabelText(Root, txt, OnDesk(i, -0.19f, a) + n * 0.003f, 40, new Rgba(1, 0.9f, 0.6f), false, 0.0145 / 40.0, 6,
                    new Rgba(0.1f, 0.05f, 0.03f), 0.0, false);
                if (l != null)
                    l.transform.localRotation = face;
            }
        }

        public override void ServerStart()
        {
            _rng = new GodotRng(BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0));
            for (int k = 0; k < 2; k++)
                Dice.Add(SpawnDie(k));
        }

        int SpawnDie(int k)
        {
            var e = Casino.SpawnProp(TrayPos(k), DieData());
            e.Meta["toy"] = "die";   // (fair.gd: the dice stay solid to each other)
            return e.Eid;
        }

        /// <summary>Labs: a seeded throw.</summary>
        public void LabSeed(long seed) => _rng = new GodotRng(seed);

        /// <summary>craps.gd:235-252 _die_data: a white cube with pips on all six faces (1 up, 6 down, 2 +X, 5 -X, 3 +Z, 4 -Z).</summary>
        static GdDict<string, object?> DieData()
        {
            var parts = new List<object?> { new GdDict<string, object?> { ["size"] = V(Die, Die, Die), ["color"] = Col(new Rgba(0.97f, 0.95f, 0.9f)) } };
            float h = Die * 0.5f + 0.003f, o = Die * 0.25f;
            var faces = new (Vec3 N, int F)[] { (Vec3.UnitY, 1), (-Vec3.UnitY, 6), (Vec3.UnitX, 2), (-Vec3.UnitX, 5), (Vec3.UnitZ, 3), (-Vec3.UnitZ, 4) };
            var pips = new Dictionary<int, (float, float)[]>
            {
                [1] = new[] { (0f, 0f) }, [2] = new[] { (-1f, -1f), (1f, 1f) }, [3] = new[] { (-1f, -1f), (0f, 0f), (1f, 1f) },
                [4] = new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) }, [5] = new[] { (-1f, -1f), (1f, -1f), (0f, 0f), (-1f, 1f), (1f, 1f) },
                [6] = new[] { (-1f, -1f), (1f, -1f), (-1f, 0f), (1f, 0f), (-1f, 1f), (1f, 1f) },
            };
            foreach (var (nv, f) in faces)
            {
                var u = Math.Abs(nv.X) < 0.5f ? Vec3.UnitX : Vec3.UnitZ;
                var v = Vec3.Cross(nv, u);
                foreach (var (px, py) in pips[f])
                {
                    var at = nv * h + u * px * o + v * py * o;
                    var sz = new Vec3(0.05f, 0.05f, 0.05f) - Vec3.Abs(nv) * 0.04f;
                    parts.Add(new GdDict<string, object?>
                    {
                        ["size"] = V(sz.X, sz.Y, sz.Z), ["offset"] = V(at.X, at.Y, at.Z), ["nocol"] = true,
                        ["color"] = Col(f == 1 ? new Rgba(0.85f, 0.1f, 0.15f) : new Rgba(0.1f, 0.1f, 0.12f)),
                    });
                }
            }
            return new GdDict<string, object?>
            {
                ["toy"] = "die", ["name"] = "fuzzy die", ["parts"] = parts, ["nograb"] = true, ["mass"] = 1.2, ["bounce"] = 0.35, ["friction"] = 0.6,
                ["fragility"] = 0.0, ["damp"] = 0.1, ["adamp"] = 0.5,
            };
        }

        static List<object?> V(float x, float y, float z) => new List<object?> { (double)x, (double)y, (double)z };
        static List<object?> Col(Rgba c) => new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };

        /// <summary>The dice: only the house touches them (fair play).</summary>
        public override IEnumerable<IEntity> HouseProps() => DiceAlive();

        List<IEntity> DiceAlive()
        {
            var o = new List<IEntity>();
            foreach (var id in Dice)
                if (Casino.Game.Entities.TryGetValue(id, out var e) && e != null && e.Valid)
                    o.Add(e);
            return o;
        }

        // ------------------------------------------------------------------ betting (server)

        public override bool BettingOpen() => T.Point == 0 && Flying == null;

        public override bool InRange(IPlayer p)
        {
            for (int i = 0; i < Cons; i++)
                if (Vec3.Distance(p.Position, ConC(i)) <= CasinoButtons.Reach + 0.3)
                    return true;
            return false;
        }

        public override bool Legal(string kind) => C.Legal(kind);

        public override void OnBet(int pid, string kind, long amount)
        {
            bool fresh = C.Mine(T.Bets, pid).Get(kind, 0) == 0;
            C.OnBet(T.Bets, pid, kind, (int)amount);
            _dirty = true;
            if (fresh)
                Casino.Game.Sfx("clink", L.At(CasinoRoom.Pit), 0.7, 1.2);
        }

        public override bool ButtonEnabled(int pid, string bid)
        {
            var (i, k) = Split(bid);
            if (i < 0 || i >= Cons)
                return false;
            if (Kps[i].Handles(bid))
                return true;
            switch (k)
            {
                case "pass":
                case "dont":
                    return BettingOpen();
                case "roll":
                    return Flying == null && (T.Shooter == 0 || T.Shooter == pid);
            }
            return false;
        }

        /// <summary>craps.gd:310-337 on_button.</summary>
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
            switch (k)
            {
                case "roll":
                    ThrowDice(pid);
                    break;
                case "pass":
                case "dont":
                {
                    long v = kp.K.Value(pid);
                    if (!kp.K.Ok(pid, Chips(pid)))
                    {
                        kp.Flash(pid, v > Chips(pid) && v >= C.MinBet ? "NOT ENOUGH CHIPS" : GdFormat.F("BET %d-%d", C.MinBet, C.MaxBet));
                        if (v > Chips(pid))
                            Casino.PityCheck(pid);
                        return;
                    }
                    string err = Casino.TryBet(pid, Id, k, v);
                    kp.K.Used(pid);
                    if (err == "closed")
                        kp.Flash(pid, "COME-OUT ONLY");
                    else if (err == "limit")
                        kp.Flash(pid, GdFormat.F("LIMIT %d", Limit));
                    else if (err == "balance")
                    {
                        kp.Flash(pid, "NOT ENOUGH CHIPS");
                        Casino.PityCheck(pid);
                    }
                    break;
                }
            }
        }

        static Vec3 RotY(Vec3 v, float a) => Vec3.Transform(v, Quat.CreateFromAxisAngle(Vec3.UnitY, a));

        /// <summary>craps.gd:340-372 throw_dice: Dale's tray throws both dice at the back wall; the presser is the shooter.</summary>
        public void ThrowDice(int pid)
        {
            var ds = DiceAlive();
            if (ds.Count < 2 || Flying != null)
                return;
            T.Shooter = pid;
            bool drunk = Casino.DrunkLevel(pid) >= 2;
            bool wild = _rng.Randf() < (drunk ? WildDrunk : Wild);
            double speed = _rng.RandfRange((float)RollSpeed[0], (float)RollSpeed[1]) * (wild ? 1.9 : 1.0);
            var dir = Vec3.Normalize(new Vec3(1.0f, wild ? 0.7f : 0.36f, _rng.RandfRange(-0.12f, 0.12f)));
            _homeT = -1.0;
            for (int k = 0; k < 2; k++)
            {
                var e = ds[k];
                DropAll(e);
                e.Freeze = false;
                e.Meta["nograb"] = true;
                float ax = _rng.Randf() * (MathF.PI * 2f), ay = _rng.Randf() * (MathF.PI * 2f), az = _rng.Randf() * (MathF.PI * 2f);
                e.Teleport(LaunchPos(k));
                e.Rotation = Quat.CreateFromYawPitchRoll(ay, ax, az);
                e.Velocity = RotY(dir, _rng.RandfRange(-0.05f, 0.05f)) * (float)speed * _rng.RandfRange(0.95f, 1.05f);
                var spin = new Vec3(_rng.RandfRange(-1, 1), _rng.RandfRange(-0.4f, 0.4f), _rng.RandfRange(-1, 1));
                e.AngularVelocity = Vec3.Normalize(spin) * _rng.RandfRange(18.0f, 26.0f);
                e.LastV = e.Velocity;
                e.Meta["last_toucher"] = (long)pid;
                _idle[e.Eid] = 0.0;
            }
            _heldBy.Clear();
            Throws++;
            if (wild)
                WildN++;
            Touched = Casino.Mode.PNameOf(pid);
            Flying = new Roll { By = pid, Speed = speed, Shooter = true };
            T.Led = "ROLLING...";
            Casino.Game.Sfx("dice", LaunchPos(0), 0.6, 1.3);
            _dirty = true;
        }

        /// <summary>craps.gd:375-397 tick.</summary>
        public override void Tick(double dt)
        {
            if (T.Shooter != 0)   // the shooter left (or walked away from the consoles): the dice are anyone's
            {
                var p = Casino.PlayerOf(T.Shooter);
                bool near = false;
                if (p != null)
                    for (int i = 0; i < Cons; i++)
                        near = near || Vec3.Distance(p.Position, ConC(i)) <= ShooterReach;
                if (!near && Flying == null)
                {
                    T.Shooter = 0;
                    _dirty = true;
                }
            }
            if (T.Point != 0 && Flying == null && _homeT < 0.0)
            {
                IdleT += dt;
                if (IdleT >= C.ShooterIdle)
                {
                    DaleRolled++;
                    ThrowDice(T.Shooter);   // (shooter 0: the dice were anyone's; Dale throws for the table)
                }
            }
            else
                IdleT = 0.0;
            TickDice(dt);
            _refresh -= dt;
            if (_dirty || _refresh <= 0.0)
            {
                _dirty = false;
                _refresh = 3.0;
                Bcast("_c_state", State());
                SendMine();
            }
        }

        IPlayer? Holder(IEntity e)
        {
            foreach (var p in Casino.Mode.Players())
                if (p is PlayerBody pb && pb.GrabTarget == e)
                    return p;
            return null;
        }

        void DropAll(IEntity e)
        {
            foreach (var p in Casino.Mode.Players())
                if (p is PlayerBody pb && pb.GrabTarget == e)
                    pb.Release();
        }

        /// <summary>craps.gd:416-471 _tick_dice (fair play keeps hands off the dice; a grab still ends a roll as Godot's does).</summary>
        void TickDice(double dt)
        {
            var ds = DiceAlive();
            if (ds.Count < 2)
            {
                for (int k = 0; k < 2; k++)
                    if (!(Casino.Game.Entities.TryGetValue(Dice[k], out var e) && e != null && e.Valid))
                        Dice[k] = SpawnDie(k);
                return;
            }
            for (int k = 0; k < 2; k++)
            {
                var h = Holder(ds[k]);
                if (h == null)
                    continue;
                if (!_heldBy.ContainsKey(ds[k].Eid) && Flying != null)
                    NoRoll("Picked up mid-roll: NO ROLL", false);
                _heldBy[ds[k].Eid] = h.PeerId;
                Touched = h.PName;
            }
            for (int k = 0; k < 2; k++)
                if (_heldBy.ContainsKey(ds[k].Eid) && Holder(ds[k]) == null)
                {
                    _heldBy.Remove(ds[k].Eid);
                    Placed++;
                    _homeT = 3.0;   // set down: never counts; Dale tidies up
                }
            if (Flying != null)
                Track(ds, dt);
            else if (_homeT >= 0.0)
            {
                _homeT -= dt;
                if (_homeT <= 0.0)
                {
                    _homeT = -1.0;
                    GoHome(ds);
                }
            }
            else
                foreach (var e in ds)
                {
                    if (Holder(e) == null && Vec3.Distance(e.Position, TrayPos(0)) > 1.2f && e.Velocity.Length() < 0.05f)
                    {
                        _idle[e.Eid] = _idle.Get(e.Eid, 0.0) + dt;
                        if (_idle[e.Eid] > 6.0)
                        {
                            GoHome(ds);
                            break;
                        }
                    }
                    else
                        _idle[e.Eid] = 0.0;
                }
        }

        /// <summary>craps.gd:494-532 _track: the throw in flight, then the read.</summary>
        void Track(List<IEntity> ds, double dt)
        {
            var r = Flying!;
            r.T += dt;
            bool still = true;
            var lo = PitLo();
            var hi = PitHi();
            for (int k = 0; k < 2; k++)
            {
                var e = ds[k];
                r.Rot[k] += e.AngularVelocity.Length() * dt;
                var d = e.Position - L.C;
                if (d.X > BackX - Die * 0.5f - 0.12f)
                    r.Wall = true;
                if (d.Y < -0.5f || d.Y > 6.0f || d.X < lo.X - 0.6f || d.X > hi.X + 0.5f || d.Z < lo.Z - 0.6f || d.Z > hi.Z + 0.6f)
                    if (r.T > 0.25 || d.Y < -0.5f)
                    {
                        Off++;
                        NoRoll("DICE OFF THE TABLE!  (Dale's fetching them)", true);
                        return;
                    }
                if (e.Velocity.Length() > 0.06f || e.AngularVelocity.Length() > 0.12f)
                    still = false;
            }
            r.Still = still ? r.Still + dt : 0.0;
            if (r.Still < Settle && r.T < ReadAfter)
                return;
            if (r.T > GiveUp)
            {
                NoRoll("NO ROLL", true);
                return;
            }
            bool ok = r.Shooter && r.Speed >= MinSpeed && r.Wall && r.Rot[0] >= Math.PI * 2 && r.Rot[1] >= Math.PI * 2;
            if (!ok)
            {
                NoRoll(!r.Shooter ? "NO ROLL: only ROLL counts" : (!r.Wall ? "NO ROLL: hit the back wall" : "NO ROLL: throw harder"), true);
                return;
            }
            int f1 = UpFace(ds[0]), f2 = UpFace(ds[1]);
            if (f1 == 0 || f2 == 0)
            {
                if (r.Still < Settle)
                    return;   // still moving at READ_AFTER: wait for GIVE_UP
                CockedN++;
                NoRoll("COCKED DIE: NO ROLL", true);
                return;
            }
            Rolled(r.By, f1, f2);
        }

        /// <summary>Labs: one _track step on the live dice; Dale tidies up now.</summary>
        public void LabTrack(double dt) => Track(DiceAlive(), dt);
        public void LabHome()
        {
            _homeT = -1.0;
            GoHome(DiceAlive());
        }

        public static int UpFace(IEntity e)
        {
            var q = e.Rotation;
            return C.UpFace(Vec3.Transform(Vec3.UnitX, q), Vec3.Transform(Vec3.UnitY, q), Vec3.Transform(Vec3.UnitZ, q));
        }

        void NoRoll(string why, bool home)
        {
            NoRolls++;
            Flying = null;
            T.Msg = why;
            T.Led = why.StartsWith("DICE OFF", StringComparison.Ordinal) ? "OFF THE TABLE" : (why.StartsWith("COCKED", StringComparison.Ordinal) ? "COCKED DIE" : "NO ROLL");
            _dirty = true;
            Casino.Game.Sfx("clunk", L.At(CasinoRoom.Pit), 0.8, 0.8);
            if (home)
                _homeT = 1.5;
        }

        void GoHome(List<IEntity> ds)
        {
            for (int k = 0; k < ds.Count; k++)
            {
                var e = ds[k];
                DropAll(e);
                e.Freeze = false;
                e.Meta["nograb"] = true;
                Casino.Game.Fx("poof", e.Position, 0.3);
                e.Teleport(TrayPos(k));
                e.Rotation = Quat.Identity;
                e.Velocity = Vec3.Zero;
                e.AngularVelocity = Vec3.Zero;
                _idle[e.Eid] = 0.0;
            }
        }

        /// <summary>craps.gd:558-592 _rolled (the table: Core), the results on the consoles' LEDs.</summary>
        void Rolled(int by, int f1, int f2)
        {
            Flying = null;
            _homeT = 2.0;
            Casino.Game.Sfx("dice", L.At(CasinoRoom.Pit), 1.0, 1.0);
            var settles = C.Rolled(T, by, Casino.Mode.PNameOf(by), f1, f2);
            foreach (var (pid, amt, pay, _) in settles)
            {
                Casino.Settle(Id, pid, amt, pay, true);
                var kp = Kps[_conOf.Get(pid, 0)];
                if (pay > amt)
                    kp.Flash(pid, "WIN " + ChipsRules.Fmt(pay), new Rgba(0.5f, 1.0f, 0.45f), 4.0);
                else if (pay == amt)
                    kp.Flash(pid, "PUSH", new Rgba(1, 0.9f, 0.5f), 3.0);
                else
                    kp.Flash(pid, "LOSE " + ChipsRules.Fmt(amt), new Rgba(1, 0.4f, 0.35f), 3.0);
            }
            if (settles.Count > 0)
                Casino.Game.Sfx("cash", L.At(CasinoRoom.Pit + new Vec3(0, 1, 0)), 0.9, 1.0);
            _dirty = true;
        }

        /// <summary>craps.gd:629-634 on_gone: come-out bets come back before the dice fly; with a point on they ride.</summary>
        public override bool OnGone(int pid)
        {
            if (!BettingOpen())
                return false;
            T.Bets.RemoveAll(b => b.Pid == pid);
            _dirty = true;
            return true;
        }

        public override void Teardown() => T.Bets.Clear();

        GdDict<string, object?> State()
        {
            var bt = C.BetTotals(T.Bets);
            var last = new List<object?>();
            foreach (var x in T.LastRolls)
                last.Add((long)x);
            return new GdDict<string, object?>
            {
                ["point"] = (long)T.Point, ["msg"] = T.Msg, ["last"] = last, ["touched"] = Touched,
                ["bets"] = new GdDict<string, object?> { ["pass"] = (long)bt.Get("pass", 0), ["dont"] = (long)bt.Get("dont", 0) },
                ["flying"] = Flying != null, ["led"] = T.Led, ["sh"] = (long)T.Shooter, ["shn"] = T.Shooter != 0 ? Casino.Mode.PNameOf(T.Shooter) : "",
            };
        }

        /// <summary>craps.gd:653-658 my_state's craps_mine: each bettor's own chips here, to them alone when it changes.</summary>
        void SendMine()
        {
            var pids = new HashSet<int>(_mineSent.Keys());
            foreach (var b in T.Bets)
                pids.Add(b.Pid);
            foreach (var pid in pids)
            {
                var mine = C.Mine(T.Bets, pid);
                string key = mine.Get("pass", 0) + "/" + mine.Get("dont", 0);
                if (_mineSent.Get(pid, "0/0") == key)
                    continue;
                if (key == "0/0")
                    _mineSent.Remove(pid);
                else
                    _mineSent[pid] = key;
                ToPeerMsg(pid, "_c_mine", (long)mine.Get("pass", 0), (long)mine.Get("dont", 0));
            }
        }

        public override void OnJoin(int pid) => ToPeerMsg(pid, "_c_state", State());

        // ------------------------------------------------------------------ client

        /// <summary>Client: the table's state ("point", "msg", "last", "touched", "bets", "flying", "led", "sh", "shn") and my own
        /// bets here (PASS, DON'T PASS).</summary>
        public GdDict<string, object?> Cs = new GdDict<string, object?>();
        public long MinePass, MineDont;
        public int StatesSeen;
        int MeId => Casino.Game.Net.MyId;
        bool CsFlying => Cs.Get("flying", false) is bool b && b;

        /// <summary>The puck's text (drawn on the puck in ClientTick): the point, or OFF.</summary>
        public string Puck => I(Cs.Get("point", 0L)) > 0 ? I(Cs.Get("point", 0L)).ToString() : "OFF";

        public override void OnMsg(string op, List<object?> a)
        {
            if (op == "_c_state" && a[0] is GdDict<string, object?> s)
            {
                Cs = s;
                StatesSeen++;
            }
            else if (op == "_c_mine")
            {
                MinePass = I(a[0]);
                MineDont = I(a[1]);
            }
        }

        /// <summary>craps.gd:674-695 _process: the table LED on each console (the point, the last roll, who's shooting; my bets).</summary>
        public override void ClientTick(double dt)
        {
            if (_puckT != null)   // (craps.gd:664-666)
            {
                _puckT.Text = Puck;
                var pc = I(Cs.Get("point", 0L)) > 0 ? UnityEngine.Color.white : new UnityEngine.Color(0.6f, 0.6f, 0.6f);
                if (_puckT.Color != pc)
                    _puckT.Color = pc;
            }
            if (Leds.Count == 0)
                return;
            string txt = Cs.Get("led", "COME OUT") as string ?? "COME OUT";
            var col = new Rgba(1, 0.85f, 0.3f);
            if (txt.Contains("WINS"))
                col = new Rgba(0.5f, 1, 0.45f);
            else if (txt.Contains("SEVEN OUT") || txt.Contains("CRAPS") || txt.Contains("NO ROLL") || txt.Contains("OFF") || txt.Contains("COCKED"))
                col = new Rgba(1, 0.45f, 0.35f);
            if (!txt.Contains("\n"))
            {
                long sh = I(Cs.Get("sh", 0L));
                if (MinePass > 0 || MineDont > 0)
                    txt += "\n" + (MinePass > 0 ? "PASS " + MinePass : "") + (MineDont > 0 ? " DP " + MineDont : "");
                else if (sh != 0 && !CsFlying)
                {
                    string shn = (Cs.Get("shn", "") as string ?? "").ToUpperInvariant();
                    txt += "\n" + (sh == MeId ? "YOU SHOOT" : shn.Substring(0, Math.Min(10, shn.Length)));
                }
            }
            txt = txt.Trim();
            foreach (var lk in Leds)
            {
                if (lk.Status == txt && lk.StatusCol.Equals(col))
                    continue;
                lk.Status = txt;
                lk.StatusCol = col;
                lk.Redraw(0);
            }
        }

        /// <summary>craps.gd:698-711 focus_xf: watching the dice tumble from behind Dale's tray while they fly (only while you
        /// play here), else at your eyes over the console you last pressed.</summary>
        public override CasinoFocus? FocusXf(IPlayer p)
        {
            var d = p.Position - L.C;
            var lo = PitLo();
            var hi = PitHi();
            if (CsFlying && Btn.Engaged(Id, 2.5) && !(d.X < lo.X - 3.0f || d.X > hi.X + 1.5f || d.Z < lo.Z - 2.5f || d.Z > hi.Z + 2.5f || d.Y > 2.5f))
            {
                var at = L.At(new Vec3(lo.X - 1.6f, 3.4f, CasinoRoom.Pit.Z));
                return new CasinoFocus { Pos = at, Fw = Vec3.Normalize(L.At(new Vec3(CasinoRoom.Pit.X + 1.0f, 0.2f, CasinoRoom.Pit.Z)) - at), Key = "dice" };
            }
            var lp = Btn.LastPress;
            if (!Btn.Engaged(Id) || lp == null)
                return null;
            int i = Split(lp.Value.Bid).I;
            if (i < 0 || i >= Cons)
                return null;
            var c = ConC(i);
            var pos = c + new Vec3(0, 1.2f, -1.05f);
            return new CasinoFocus { Pos = pos, Fw = Vec3.Normalize(c + new Vec3(0, -0.35f, 0.9f) - pos), Look = true, Key = i.ToString() };
        }

        public override bool ButtonLit(string bid)
        {
            var (i, k) = Split(bid);
            if (i < 0 || i >= Cons)
                return false;
            if (Kps[i].Handles(bid))
                return true;
            bool flying = CsFlying;
            switch (k)
            {
                case "pass":
                case "dont":
                    return I(Cs.Get("point", 0L)) == 0 && !flying;
                case "roll":
                {
                    long sh = I(Cs.Get("sh", 0L));
                    return !flying && (sh == 0 || sh == MeId);
                }
            }
            return true;
        }
    }
}
