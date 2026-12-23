using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.NeighborSiege;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using R = SmuckoDome.Core.Modes.NeighborSiege.SiegeRules;
using F = SmuckoDome.Core.Modes.NeighborSiege.SiegeFlags;
using B = SmuckoDome.Core.Modes.NeighborSiege.SiegeBots;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.NeighborSiege
{
    /// <summary>
    /// neighbor_siege.gd's server wiring (cards P4-NS-08..10) over Core <see cref="SiegeRules"/>: the rules' state
    /// <see cref="S"/> is the game's (cats, HP, slots, owned, money, clocks, awards); each prop the mode spawns has one
    /// persistent <see cref="SgPiece"/> holding Godot's metas (slot, hp, fort, ammo, boom, shield) plus an engine-only
    /// <see cref="PieceExt"/> (live shot, its team, the hit list, the robot's march, bonk / tower times, dead). Before a Core
    /// call the pieces' positions and the players are refreshed (SyncIn); after it the call log runs (fx, say, the LED
    /// flashes, led_tick, ammo spawns, unslots, the tower's collider). Server tick order as game.gd:1499-1523.
    /// </summary>
    public sealed partial class NeighborSiegeMode
    {
        /// <summary>Engine-only per-prop state (Godot metas the rules never read).</summary>
        public sealed class PieceExt
        {
            public int? Live;
            public int LiveTeam = -1;
            public List<int>? Hit;
            public double? Robot;
            public int? RobotTeam;
            public double BonkT = -10.0, TowerT = -10.0;
            public bool Dead, WasHeld;
            /// <summary>data "model" (the lab's hit lines name the junk by it).</summary>
            public string Model = "";
        }

        /// <summary>eid -&gt; its metas (every prop the mode spawned), and the engine-only part.</summary>
        public readonly Dictionary<int, SgPiece> Pieces = new Dictionary<int, SgPiece>();
        public readonly Dictionary<int, PieceExt> Ext = new Dictionary<int, PieceExt>();
        /// <summary>The catapults' two kinematics each, and the engine-only cat fields.</summary>
        public readonly KinematicBody?[] Arm = new KinematicBody?[2], Base = new KinematicBody?[2];
        readonly double[] _yawPrev = new double[2], _loadT = new double[2];
        readonly Dictionary<int, (Vec2 M, int B)> _raw = new Dictionary<int, (Vec2, int)>();
        readonly Dictionary<int, int> _prevB = new Dictionary<int, int>();
        readonly Dictionary<int, int> _heldPrev = new Dictionary<int, int>();
        Dictionary<int, Vec3> _vmem = new Dictionary<int, Vec3>();
        int _shotId;
        public readonly GdDict<int, long> Rips = new GdDict<int, long>();
        public readonly double[] RobotDmgSum = { 0.0, 0.0 };
        long _tick;

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;
        public EntityBase? EntOf(int eid) => Game.Entities.TryGetValue(eid, out var e) && e is EntityBase eb && eb.Valid && !IsDead(eid) ? eb : null;
        bool IsDead(int eid) => Ext.TryGetValue(eid, out var x) && x.Dead;
        PieceExt X(int eid) { if (!Ext.TryGetValue(eid, out var x)) Ext[eid] = x = new PieceExt(); return x; }

        public List<PlayerBody> Players()
        {
            var o = new List<PlayerBody>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody pb && pb.Valid) o.Add(pb);
            return o;
        }

        List<PlayerBody> TeamPlayers(int t)
        {
            var o = new List<PlayerBody>();
            foreach (var p in Players())
                if (TeamOf(p.PeerId) == t) o.Add(p);
            return o;
        }

        static int Grabbers(EntityBase e) => e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;
        static int LastToucher(EntityBase e) => e.Meta.TryGetValue("last_toucher", out var g) ? (int)GdVar.Int(g) : 0;

        /// <summary>A body as the rules see it: a mode prop's own record (positions refreshed), else a fresh one (players,
        /// other props).</summary>
        public SgPiece PieceOf(EntityBase e)
        {
            if (!Pieces.TryGetValue(e.Eid, out var sp))
                sp = new SgPiece { Eid = e.Eid, Data = e is PropBody ? new SgData() : null };
            sp.Pos = e.Position;
            sp.Vel = e.Velocity;
            sp.Freeze = e.Freeze;
            sp.Rigid = e is PropBody || e is PlayerBody;
            sp.Grabbers = Grabbers(e);
            sp.IsPlayer = e is PlayerBody;
            return sp;
        }

        /// <summary>The rules' view of the world before a Core call.</summary>
        void SyncIn()
        {
            S.Teams.Clear();
            foreach (var kv in Teams) S.Teams[kv.Key] = kv.Value;
            S.Players.Clear();
            foreach (var p in Players())
            {
                var gt = p.GrabTarget as EntityBase;
                S.Players.Add(new SgPlayer
                {
                    Pid = p.PeerId, Name = p.PName, Team = TeamOf(p.PeerId), Pos = p.Position, NetFlags = p.NetFlags, Knocked = p.Knocked,
                    Held = gt != null && gt.Valid ? PieceOf(gt) : null, AimFlat = p.AimFlat,
                });
            }
            S.Entities.Clear();
            foreach (var kv in Game.Entities)
                if (kv.Value is EntityBase e && e.Valid && !(e is PlayerBody) && Pieces.ContainsKey(e.Eid) && !IsDead(e.Eid))
                    S.Entities.Add(PieceOf(e));
            S.TimeLeft = TimeLeft;
            S.InLab = Lab != "";
        }

        /// <summary>The rules' calls, in order (SgCall kinds).</summary>
        void RunLog()
        {
            var log = S.Log;
            for (int i = 0; i < log.Count; i++)
            {
                var c = log[i];
                switch (c.Kind)
                {
                    case "fx":
                        Game.Fx(c.Text, c.V, c.X);
                        break;
                    case "say":
                        Game.Announce(c.Text, c.Big);
                        break;
                    case "say_btn":
                        Say(c.A, c.Lid, c.Text, c.Big, c.Col);
                        break;
                    case "flash":
                        WorldBtns.Flash(c.A, c.Tid, c.Lid, c.Text, c.X, c.Col);
                        break;
                    case "led_tick":
                        LedTick();
                        break;
                    case "ammo":
                        var am = Ammo(c.A, c.Text, c.Big, c.At);
                        if (c.At != null && !c.Big)
                            am.SoftSettle();   // (bought into the bucket, onto whatever is in it: settled, not flung)
                        break;
                    case "unslot":
                        if (EntOf(c.A) is EntityBase ue)
                            UnslotBody(ue, c.V);
                        break;
                    case "tower_col_off":
                        if (TowerCol[c.A] != null && TowerCol[c.A]!.GetComponent<UnityEngine.Collider>() is UnityEngine.Collider tc)
                            tc.enabled = false;
                        break;
                }
            }
            log.Clear();
        }

        /// <summary>A Core call: the world in, the call, the log out.</summary>
        void Rules(Action call)
        {
            SyncIn();
            call();
            RunLog();
        }

        /// <summary>neighbor_siege.gd:526-536 _led_tick: the gunner post shows FREE or the gunner; BRACE counts down.</summary>
        void LedTick()
        {
            if (!Game.IsServer || S.Cats.Length < 2 || Arm[0] == null)
                return;
            for (int t = 0; t < 2; t++)
            {
                int g = S.Cats[t].Gunner;
                string name = g != 0 ? PNameOf(g).ToUpperInvariant() : "FREE";
                WorldBtns.SetLed("m", GdFormat.F("gun.%d", (long)t), g != 0 ? (name.Length > 12 ? name.Substring(0, 12) : name) : "FREE",
                    g != 0 ? new Rgba(1, 0.85f, 0.35f) : new Rgba(0.55f, 1.0f, 0.55f));
                if (S.BraceCd[t] > 0.0)
                    WorldBtns.SetLed("m", GdFormat.F("brace.%d", (long)t), GdFormat.Str(GdMath.CeilI(S.BraceCd[t])), new Rgba(1.0f, 0.4f, 0.3f));
                else
                    WorldBtns.SetLed("m", GdFormat.F("brace.%d", (long)t), "READY", new Rgba(0.55f, 1.0f, 0.55f));
            }
        }

        /// <summary>neighbor_siege.gd:541-548 _say: a short word on a button's LED for one player, or the whole team.</summary>
        void Say(int pid, string lid, string text, bool team = false, Rgba? col = null)
        {
            if (pid <= 0)
                return;
            var c = col ?? new Rgba(1, 0.3f, 0.25f);
            if (team)
                foreach (var p in TeamPlayers(TeamOf(pid)))
                    WorldBtns.Flash(p.PeerId, "m", lid, text, 1.6, c);
            else
                WorldBtns.Flash(pid, "m", lid, text, 1.4, c);
        }

        // ================================================================== server start (neighbor_siege.gd:549-601)

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> L(Vec3 v) => L(v.X, v.Y, v.Z);
        static List<object?> L(Rgba c) => L(c.R, c.G, c.B);
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }

        /// <summary>An SgXf (Godot basis columns + origin) as a position and rotation.</summary>
        static (Vec3 Pos, Quat Rot) Xf(SgXf x)
        {
            var m = new System.Numerics.Matrix4x4(x.X.X, x.X.Y, x.X.Z, 0, x.Y.X, x.Y.Y, x.Y.Z, 0, x.Z.X, x.Z.Y, x.Z.Z, 0, 0, 0, 0, 1);
            return (x.Origin, Quat.Normalize(Quat.CreateFromRotationMatrix(m)));
        }

        static Quat YawRot(double y) => Quat.CreateFromAxisAngle(Vec3.UnitY, (float)y);

        public override void ServerStart()
        {
            for (int t = 0; t < 2; t++)
            {
                double y = R.BaseYaw(t);
                var (ap, ar) = Xf(R.ArmXfY(t, y, R.RestR));
                var arm = (KinematicBody)Gs.SpawnAt("kinematic", ap, ar, P(("parts", new List<object?>
                {
                    P(("size", L(R.ArmPad + R.ArmBucket, 0.14, 0.5)), ("offset", L((R.ArmPad - R.ArmBucket) * 0.5, 0.0, 0)), ("color", L(Wood))),
                    P(("size", L(0.9, 0.08, 1.0)), ("offset", L(R.ArmPad - 0.45, 0.1, 0)), ("color", L(TeamCol[t]))),
                    P(("size", L(1.1, 0.1, 1.2)), ("offset", L(-R.ArmBucket, 0.1, 0)), ("color", L(DarkWood))),
                    P(("size", L(0.1, 0.45, 1.2)), ("offset", L(-R.ArmBucket - 0.55, 0.32, 0)), ("color", L(DarkWood))),
                    P(("size", L(0.1, 0.25, 1.2)), ("offset", L(-R.ArmBucket + 0.55, 0.22, 0)), ("color", L(DarkWood))),
                    P(("size", L(1.1, 0.35, 0.1)), ("offset", L(-R.ArmBucket, 0.27, 0.6)), ("color", L(DarkWood))),
                    P(("size", L(1.1, 0.35, 0.1)), ("offset", L(-R.ArmBucket, 0.27, -0.6)), ("color", L(DarkWood))),
                })));
                // (sync_to_physics = false: teleporting the arm must not sweep people across the yard)
                arm.Position = ap;
                arm.Rotation = ar;
                // Turntable: the frame turns with the aim (visual; the arm carries the collision).
                var bse = (KinematicBody)Gs.SpawnAt("kinematic", new Vec3(R.Pivot(t).X, 0, 0), YawRot(y), P(("parts", new List<object?>
                {
                    P(("shape", "cyl"), ("radius", 0.9), ("height", 0.12), ("offset", L(0, 0.06, 0)), ("color", L(DarkWood.Lightened(0.15))), ("nocol", true)),
                    P(("size", L(0.3, R.PivotY, 0.2)), ("offset", L(0, R.PivotY * 0.5 - 0.1, 0.75)), ("color", L(DarkWood)), ("nocol", true)),
                    P(("size", L(0.3, R.PivotY, 0.2)), ("offset", L(0, R.PivotY * 0.5 - 0.1, -0.75)), ("color", L(DarkWood)), ("nocol", true)),
                    P(("shape", "cyl"), ("radius", 0.07), ("height", 1.7), ("offset", L(0, R.PivotY, 0)), ("rot", L(90, 0, 0)), ("color", L(0.5, 0.5, 0.55)), ("nocol", true)),
                })));
                Arm[t] = arm;
                Base[t] = bse;
                var c = S.Cats[t];
                c.R = R.RestR;
                c.Swing = 0.0;
                c.Cd = 0.0;
                c.Aim = 0.0;
                c.AimWant = 0.0;
                c.Dist = 0.0;
                c.Tgt = R.ClampTgt(t, new Vec3((float)(R.F(t) * 12.0), 0, 0));
                c.Gunner = 0;
                _loadT[t] = 0.0;
                AimAtTgt(t);
                c.Aim = c.AimWant;
                _yawPrev[t] = R.Yaw(S, t);
                FortKit(t);
                for (int i = 0; i < 5; i++)
                    Ammo(t, R.AmmoJunk[i % R.AmmoJunk.Length]);
            }
            Rules(() => R.SyncFlags(S));
            PushFlags();
        }

        /// <summary>The synced flags onto the two kinematics each (Core SyncFlags computed them).</summary>
        void PushFlags()
        {
            for (int t = 0; t < 2; t++)
            {
                if (Base[t] != null) Base[t]!.NetFlags = S.Cats[t].BaseFlags;
                if (Arm[t] != null) Arm[t]!.NetFlags = S.Cats[t].ArmFlags;
            }
        }

        // ================================================================== server tick (neighbor_siege.gd:1499-1523)

        public override void ServerTick(double dt)
        {
            ServerTickRules(dt);
            HostViewTick(dt);
        }

        void ServerTickRules(double dt)
        {
            base.ServerTick(dt);
            _tick++;
            S.Clock += dt;
            HomeTick();
            LabSiege(dt);
            if (S.Winner >= 0)
                return;
            if (S.BuildT > 0.0)
            {
                S.BuildT -= dt;
                if (S.BuildT <= 0.0)
                    Game.Announce("SIEGE!", true);
            }
            InputTick(dt);
            for (int t = 0; t < 2; t++)
                CatTick(t, dt);
            HandsTick();
            TowerTick();
            FlightTick();
            RobotTick(dt);
            Rules(() => R.MoneyTick(S, dt, Game.Rng));
            for (int t = 0; t < 2; t++)
                S.BraceCd[t] = Math.Max(0.0, S.BraceCd[t] - dt);
            Rules(() => R.SyncFlags(S));
            PushFlags();
            if (_tick % 15 == 0)
                LedTick();
        }

        /// <summary>neighbor_siege.gd:1526-1539 _home_tick: anyone who gets into the other yard goes straight home.</summary>
        void HomeTick()
        {
            foreach (var p in Players())
            {
                int t = TeamOf(p.PeerId);
                if (t < 0 || p.Position.X * R.F(t) < R.HomeX)
                    continue;
                if (p.GrabTarget != null)
                    p.Release();
                foreach (var q in Players())
                    if (ReferenceEquals(q.GrabTarget, p))
                        q.Release();
                Respawn(p, SpawnPoint(p.PeerId, (int)(Game.Rng.Randi() % 6)));
                Game.Announce(p.PName + " got sent home");
                S.SentHome[p.PeerId] = S.SentHome.Get(p.PeerId, 0) + 1;
            }
        }

        public override void OnPlayerFell(IPlayer p) => Respawn(p, SpawnPoint(p.PeerId, (int)(Game.Rng.Randi() % 6)));

        /// <summary>(lab dispatch: neighbor_siege.gd:1933-1971, NS-13..18)</summary>
        partial void LabSiegeImpl(double dt);
        void LabSiege(double dt) => LabSiegeImpl(dt);

        // ================================================================== Core hooks (NS-03 / NS-04)

        public override void OnButton(int pid, string bid) => Rules(() => R.OnButton(S, pid, bid));
        public override bool ButtonEnabled(int pid, string bid) { SyncIn(); return R.ButtonEnabled(S, pid, bid); }
        public override void ButtonRefused(int pid, string bid, string why) => Rules(() => R.ButtonRefused(S, pid, bid, why));

        public override bool IsOver() => F.IsOver(S, Lab.StartsWith("siege", StringComparison.Ordinal));

        /// <summary>neighbor_siege.gd:1857-1861 hud: the clock and a bar per tower.</summary>
        public override HudData Hud()
        {
            S.TimeLeft = TimeLeft;
            var sh = F.Hud(S, Title);
            var h = new HudData { Title = sh.Title, Timer = sh.Timer };
            var bars = new List<object?>();
            foreach (var b in sh.Bars)
                bars.Add(new GdDict<string, object?> { ["text"] = b.Text, ["v"] = b.V, ["c"] = new List<object?> { (double)b.C.R, (double)b.C.G, (double)b.C.B, (double)b.C.A } });
            h.Extra["bars"] = bars;
            return h;
        }

        public override string ResultsText() { SyncIn(); return SiegeLooks.Say(F.ResultsText(S, Scoring)); }
        public override string UnstuckAllowed(IPlayer p)
        {
            SyncIn();
            foreach (var sp in S.Players)
                if (sp.Pid == p.PeerId) return B.UnstuckAllowed(S, sp);
            return "";
        }
    }
}
