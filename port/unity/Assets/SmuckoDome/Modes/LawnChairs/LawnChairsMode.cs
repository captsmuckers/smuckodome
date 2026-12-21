using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.LawnChairs;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.LawnChairs.ChairRules;
using CS = SmuckoDome.Core.Modes.LawnChairs.ChairSeats;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.LawnChairs
{
    /// <summary>
    /// games/lawn_chairs/game.gd on RoundModeBase (wave 2, Free-for-all). The rules are Core ChairRules (stops, the
    /// check, chairs, overtime) and ChairSeats (sitting, the seat spring, drag-offs); this class builds the backyard,
    /// feeds the rules the bodies and chairs (pose as a basis), writes back what they changed, applies their calls
    /// (radio / chair / dog props with reserved eids, despawns, impulses, forces, jumping the gun, end_round), keeps the
    /// sitter-chair collision exceptions (on when seated, off once apart), and runs what Core leaves to the engine: the
    /// {use}/{jump}/{slap} edges, slaps on sitters, hecklers' hands off, the fence, Biscuit the dog, the bots and the labs
    /// (lc_sit, lc_tug, lc_twists, lc_small, lc_round12, lc_three, lc_check, lc_overtime, lc_big).
    /// TODO-L2: models (chairs, radio, table, sofa, doghouse, lanterns), the radio's notes and music, labels / hints,
    /// the sit pose, prompts, unstuck_point. Heckler bots throw a chair at the fence with a full-charge Throw (player.gd
    /// throw_at isn't ported).
    /// </summary>
    public sealed class LawnChairsMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "lawn_chairs",
            Name = "LAWN CHAIRS",
            Type = MatchFormat.FreeForAll,
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "When the music stops, sit in a chair. No seat, you're out. Last one sitting wins the round.",
                How = new[]
                {
                    "Keep moving while the radio plays. When it cuts out, press {use} by a chair.",
                    "Hold {grab} on a sitter to drag them off (their seat stays empty), or yank the chair. {slap} back; {jump} stands up.",
                    "Biscuit the dog steals chairs: {grab} him. Out? Heckle: {grab}, {slap}, throw chairs over the fence.",
                    GdFormat.F("Best of 3. Two players: first to %d seats. At the buzzer: one chair left, a last scramble.", (long)R.PointsToWin),
                },
                Tip = "The radio doesn't always mean it. Neither does Biscuit.",
                Team = "Free-for-all",
            },
            ShotCam = "0,15,14,0,0,0",
            Settings = new[]   // game.gd META "settings"
            {
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "lc_sit", "lc_tug", "lc_twists", "lc_small", "lc_round12", "lc_three", "lc_check", "lc_overtime", "lc_big", "lawn_chairs_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        const double SlapWindow = 2.5;
        const int SlapsToUnseat = 3;
        const double DogSpeed = 6.5, DogDragSpeed = 3.2;
        static readonly string[] RoundLabs = { "lc_small", "lc_round12", "lc_three", "lc_overtime", "lc_big" };

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : Game.Roster.Lab;
        bool RoundLab => Array.IndexOf(RoundLabs, Lab) >= 0;

        public readonly LcState S = new LcState();
        readonly LcRoster _r = new LcRoster();
        readonly LcSeats _t = new LcSeats();
        readonly GdDict<int, int> _prevB = new GdDict<int, int>();
        readonly List<(int Pid, int Chair)> _ignored = new List<(int, int)>();
        public readonly GdDict<int, double> FenceThrows = new GdDict<int, double>();
        public readonly GdDict<int, double> DogGrabs = new GdDict<int, double>();
        public readonly GdDict<int, double> JumpedGun = new GdDict<int, double>();
        bool _endedInOt;
        double _otLen;
        // labs
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        bool _labHold;
        readonly List<int> _labBots = new List<int>();
        readonly GdDict<int, InputFrame> _li = new GdDict<int, InputFrame>();
        int _ls;
        double _lt;
        readonly GdDict<string, object?> _l = new GdDict<string, object?>();
        int _labChair;
        bool _buried;
        int _maxChairs;

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundTime;   // safety cap only: rounds end by elimination or points
            SpawnCenter = new Vec3(0, 1, 5);
            MoveProfile = "party";
            Rounds.AfterEndRound = AfterEnd;
            Rounds.BeforeEndRound = BeforeEnd;
        }

        // ------------------------------------------------------------------ level (every peer, game.gd:170-218)

        public override void BuildStatic()
        {
            float Y = (float)R.Yard;
            for (int i = 0; i < 4; i++)   // wall_in(-15..15)
            {
                bool x = i < 2;
                float sgn = i % 2 == 0 ? -1f : 1f;
                Build.Barrier(transform, x ? new Vec3(1, 45, 32) : new Vec3(32, 45, 1), x ? new Vec3(sgn * 15.5f, 19.5f, 0) : new Vec3(0, 19.5f, sgn * 15.5f));
            }
            var ground = Build.Box(transform, new Vec3(30, 1, 30), new Vec3(0, -0.5f, 0), new Rgba(0.36f, 0.62f, 0.28f));
            // Godot's default friction is 1.0 (Unity's 0.6): with 0.6 under them the chairs (0.9, the lower one wins)
            // slid away from Biscuit's nose and he never got close enough to take one (lc_twists).
            ground.GetComponent<Collider>().sharedMaterial = new PhysicsMaterial("lawn") { dynamicFriction = 1f, staticFriction = 1f, frictionCombine = PhysicsMaterialCombine.Minimum };
            Build.Surround(transform, Vec3.Zero, new Vec2(Y, Y), 11);
            Build.FenceWall(transform, new Vec3(Y * 2, 1.2f, 0.2f), new Vec3(0, 0.6f, -Y));
            Build.FenceWall(transform, new Vec3(Y * 2, 1.2f, 0.2f), new Vec3(0, 0.6f, Y));
            Build.FenceWall(transform, new Vec3(0.2f, 1.2f, Y * 2), new Vec3(-Y, 0.6f, 0));
            Build.FenceWall(transform, new Vec3(0.2f, 1.2f, Y * 2), new Vec3(Y, 0.6f, 0));
            if (Build.Draws)
                Build.Box(transform, new Vec3(12, 0.04f, 12), Vec3.Zero, new Rgba(0.6f, 0.55f, 0.5f), default, false);
            Build.Collider(transform, new Vec3(1.0f, 0.75f, 1.0f), new Vec3(0, 0.375f, 0));   // the table (the radio sits on it)
            Build.Cyl(transform, 0.35, 0.9, new Vec3(4.5f, 0.45f, -4.5f), new Rgba(0.2f, 0.2f, 0.22f));   // grill
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Build.Collider(transform, new Vec3(0.3f, 1.6f, 0.3f), new Vec3(sx * 5.5f, 0.8f, sz * 5.5f));   // lanterns
            Build.Collider(transform, new Vec3(0.9f, 0.8f, 2.0f), new Vec3(-7, 0.4f, 3));   // the sofa that is NOT a chair
            Build.Box(transform, new Vec3(1.0f, 0.8f, 1.0f), R.Doghouse + new Vec3(0, 0.4f, 0), new Rgba(0.55f, 0.38f, 0.22f));
            Build.Board(transform, "LAWN CHAIRS", new Vec3(0, 0, -9.2f), 0.0, 72);
        }

        // ------------------------------------------------------------------ the rules' view (server)

        static Quat FromBasis(Vec3 bx, Vec3 by, Vec3 bz)
            => Quat.Normalize(Quat.CreateFromRotationMatrix(new System.Numerics.Matrix4x4(bx.X, bx.Y, bx.Z, 0, by.X, by.Y, by.Z, 0, bz.X, bz.Y, bz.Z, 0, 0, 0, 0, 1)));

        EntityBase? Ent(int eid) => eid != 0 && Game.Entities.TryGetValue(eid, out var e) && e is EntityBase eb && eb.Valid ? eb : null;

        LcRoster Sync()
        {
            _r.Everyone = Everyone();
            _r.NetPlayers = new List<int>(Game.Roster.Players.Keys());
            var seen = new HashSet<int>();
            foreach (var kv in Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null) continue;
                seen.Add(kv.Key);
                if (!_r.Bodies.TryGetValue(kv.Key, out var b))
                    _r.Bodies[kv.Key] = b = new LcBody { Pid = kv.Key };
                b.PName = p.PName;
                b.Pos = p.Position;
                b.Vel = p.Velocity;
                b.AngVel = p.AngularVelocity;
                b.Eliminated = p.Eliminated;
                b.Mass = p.Mass;
                if (!_t.Players.TryGetValue(kv.Key, out var sp))
                    _t.Players[kv.Key] = sp = new LcSeatPlayer { Pid = kv.Key };
                if (p is PlayerBody pb)
                {
                    sp.Knocked = pb.Knocked;
                    sp.Strength = pb.StrengthNow();
                    sp.Facing = pb.Facing;
                    var gt = pb.GrabTarget;
                    sp.GrabKind = gt == null ? "" : gt is IPlayer ? "player" : S.Chairs.Exists(c => c.Eid == gt.Eid) ? "chair" : "prop";
                    sp.GrabId = gt == null ? 0 : gt is IPlayer gp ? gp.PeerId : gt.Eid;
                }
            }
            foreach (var k in _r.Bodies.Keys())
                if (!seen.Contains(k))
                {
                    _r.Bodies.Remove(k);
                    _t.Players.Remove(k);
                }
            _r.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _r.Names[kv.Key] = kv.Value.Name;
            foreach (var c in S.Chairs)
            {
                var e = Ent(c.Eid);
                if (e == null)
                {
                    c.Alive = false;
                    continue;
                }
                c.Pos = e.Position;
                var q = e.Rotation;
                c.BX = Vec3.Transform(Vec3.UnitX, q);
                c.BY = Vec3.Transform(Vec3.UnitY, q);
                c.BZ = Vec3.Transform(Vec3.UnitZ, q);
                c.Vel = e.Velocity;
                c.AngVel = e.AngularVelocity;
                c.Grabbers = e.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;
            }
            S.Overtime = Overtime;
            S.RoundN = RoundN;
            S.RoundPoints = RoundPoints;   // (round_mode's round_points: the rules read and the machine writes the same one)
            return _r;
        }

        sealed class Snap
        {
            public readonly GdDict<int, (Vec3 P, Vec3 V, Vec3 W, bool E)> B = new GdDict<int, (Vec3, Vec3, Vec3, bool)>();
            public readonly GdDict<int, (double K, Vec3 F)> T = new GdDict<int, (double, Vec3)>();
            public readonly GdDict<int, (Vec3 P, Vec3 X, Vec3 Y, Vec3 Z, Vec3 V, Vec3 W, int St)> C = new GdDict<int, (Vec3, Vec3, Vec3, Vec3, Vec3, Vec3, int)>();
            public readonly GdDict<int, int> Seats = new GdDict<int, int>();
        }

        Snap Take()
        {
            var s = new Snap();
            foreach (var b in _r.Bodies.Values()) s.B[b.Pid] = (b.Pos, b.Vel, b.AngVel, b.Eliminated);
            foreach (var t in _t.Players.Values()) s.T[t.Pid] = (t.Knocked, t.Facing);
            foreach (var c in S.Chairs) s.C[c.Eid] = (c.Pos, c.BX, c.BY, c.BZ, c.Vel, c.AngVel, c.State);
            foreach (var kv in S.SeatOf) s.Seats[kv.Key] = kv.Value.Eid;
            return s;
        }

        /// <summary>Write back what the rules changed (bodies, seat players, chairs), keep the seat collision exceptions,
        /// then do the engine calls in order.</summary>
        void Apply(Snap? before = null)
        {
            var gs = (GameSession)Game;
            if (before != null)
            {
                foreach (var b in _r.Bodies.Values())
                {
                    if (!before.B.TryGetValue(b.Pid, out var o) || !Game.PlayersByPeer.TryGetValue(b.Pid, out var p) || p == null)
                        continue;
                    if (b.Pos != o.P) p.Position = b.Pos;
                    if (b.Vel != o.V) p.Velocity = b.Vel;
                    if (b.AngVel != o.W) p.AngularVelocity = b.AngVel;
                    if (b.Eliminated != o.E) p.Eliminated = b.Eliminated;
                }
                foreach (var t in _t.Players.Values())
                    if (before.T.TryGetValue(t.Pid, out var o) && Game.PlayersByPeer.TryGetValue(t.Pid, out var p) && p is PlayerBody pb)
                    {
                        if (t.Knocked != o.K) pb.Knocked = t.Knocked;
                        if (t.Facing != o.F) pb.Facing = t.Facing;
                    }
                foreach (var c in S.Chairs)
                {
                    if (!before.C.TryGetValue(c.Eid, out var o) || !(Ent(c.Eid) is EntityBase e))
                        continue;
                    if (c.BX != o.X || c.BY != o.Y || c.BZ != o.Z) e.Rotation = FromBasis(c.BX, c.BY, c.BZ);
                    if (c.Pos != o.P) e.Position = c.Pos;
                    if (c.Vel != o.V) e.Velocity = c.Vel;
                    if (c.AngVel != o.W) e.AngularVelocity = c.AngVel;
                    if (c.State != o.St && e is PropBody pr) pr.State = c.State;
                }
                foreach (var kv in S.SeatOf)   // newly seated: no collisions with their chair (game.gd:807-808)
                    if (!before.Seats.TryGetValue(kv.Key, out int was) || was != kv.Value.Eid)
                        Ignore(kv.Key, kv.Value.Eid, true);
            }
            var log = new List<LcCall>(S.Log);
            S.Log.Clear();
            foreach (var c in log)
            {
                Game.PlayersByPeer.TryGetValue(c.A, out var p);
                switch (c.Kind)
                {
                    case "spawn":
                        Spawn(gs, c);
                        break;
                    case "despawn":
                        gs.Despawn(c.A);
                        break;
                    case "radio":
                        if (Ent(S.Radio) is PropBody rp) rp.State = c.A;
                        break;
                    case "say":
                        Game.Announce(c.Text, c.Big);
                        break;
                    case "imp":
                        if (p != null) p.ApplyCentralImpulse(c.V);
                        break;
                    case "force":
                        if (p is EntityBase fe) fe.ApplyCentralForce(c.V);
                        break;
                    case "jump_gun":
                        if (p is PlayerBody jb) JumpGun(jb);
                        break;
                    case "end":
                        if (RoundLab && !LabDone)   // (game.gd:593-594 _finish: the round labs report before end_round)
                            LabRoundOver(c.W ?? new List<int>());
                        EndRound(c.W ?? new List<int>());
                        break;
                }
            }
        }

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }

        void Spawn(GameSession gs, LcCall c)
        {
            switch (c.Text)
            {
                case "Radio":
                    gs.SpawnAs(c.A, "prop", c.V, Quat.Identity, P(("name", "Radio"), ("frozen", true), ("nograb", true), ("fragility", 0.0),
                        ("parts", new List<object?> { P(("shape", "box"), ("size", L(0.4, 0.25, 0.2)), ("color", L(0.7, 0.2, 0.15))) })));
                    break;
                case "Biscuit":
                {
                    var d = gs.SpawnAs(c.A, "prop", c.V, Quat.Identity, P(("name", "Biscuit"), ("mass", 14.0), ("lock_tilt", true), ("fragility", 0.0), ("friction", 0.4),
                        ("parts", new List<object?>
                        {
                            P(("shape", "box"), ("size", L(0.34, 0.3, 0.7)), ("offset", L(0, 0.3, 0)), ("color", L(0.62, 0.42, 0.22))),
                            P(("shape", "sphere"), ("radius", 0.17), ("offset", L(0, 0.52, -0.42)), ("color", L(0.62, 0.42, 0.22))),
                        })));
                    d.Meta["last_toucher"] = 0L;
                    break;
                }
                default:   // Chair
                {
                    var ch = S.Chairs.Find(x => x.Eid == c.A);
                    var rot = ch != null ? FromBasis(ch.BX, ch.BY, ch.BZ) : Quat.Identity;
                    var e = (EntityBase)gs.SpawnAs(c.A, "prop", c.V, rot, P(("name", "Chair"), ("mass", 8.0), ("fragility", 0.0), ("friction", 0.9),
                        ("parts", new List<object?>
                        {
                            P(("shape", "box"), ("size", L(0.56, 0.46, 0.56)), ("offset", L(0, 0.23, -0.2)), ("color", L(1, 1, 1))),
                            P(("shape", "box"), ("size", L(0.56, 0.50, 0.08)), ("offset", L(0, 0.71, 0.06)), ("color", L(1, 1, 1))),
                        })));
                    if (c.V2 != Vec3.Zero) e.Velocity = c.V2;
                    break;
                }
            }
        }

        /// <summary>add / remove_collision_exception_with between a player and a chair.</summary>
        void Ignore(int pid, int chairEid, bool on)
        {
            if (!Game.PlayersByPeer.TryGetValue(pid, out var p) || !(p is Component pc) || !(Ent(chairEid) is EntityBase ce))
                return;
            foreach (var a in pc.GetComponentsInChildren<Collider>())
                foreach (var b in ce.GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(a, b, on);
            if (on && !_ignored.Contains((pid, chairEid)))
                _ignored.Add((pid, chairEid));
            else if (!on)
                _ignored.Remove((pid, chairEid));
        }

        /// <summary>game.gd:841-853 _sep_tick: the exception goes once the old sitter is away from the chair.</summary>
        void SepTick()
        {
            foreach (var sp in new List<(int Pid, LcChair Chair)>(S.Sep))
            {
                if (!Game.PlayersByPeer.TryGetValue(sp.Pid, out var p) || p == null || !sp.Chair.Alive || Ent(sp.Chair.Eid) == null)
                {
                    S.Sep.Remove(sp);
                    continue;
                }
                if (S.SeatOf.Get(sp.Pid, null!) == sp.Chair)
                    continue;
                if (R.Flat(p.Position, CS.SeatPt(sp.Chair)) > 0.9 || p.Position.Y - sp.Chair.Pos.Y > 1.6)
                {
                    Ignore(sp.Pid, sp.Chair.Eid, false);
                    S.Sep.Remove(sp);
                }
            }
        }

        /// <summary>game.gd:856-861 _drop_all_exceptions</summary>
        void DropAllExceptions()
        {
            foreach (var (pid, c) in new List<(int, int)>(_ignored))
                Ignore(pid, c, false);
            _ignored.Clear();
            S.Sep.Clear();
        }

        // ------------------------------------------------------------------ the round machine (game.gd:247-666)

        /// <summary>game.gd:1831-1838 unstuck_point: six spots round the ring, 3 m out, from where you are.</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            int c = Math.Max(S.Chairs.Count, 1);
            double a = Math.Atan2(p.Position.Z, p.Position.X);
            var cands = new List<Vec3>();
            for (int k = 0; k < 6; k++)
            {
                double b = a + k * Math.PI * 2 / 6.0;
                cands.Add(new Vec3((float)Math.Cos(b), 0, (float)Math.Sin(b)) * (float)(R.RingRadius(c) + 3.0) + Vec3.UnitY * 1.5f);
            }
            return SafeSpot(p, cands);
        }

        /// <summary>game.gd:1841-1848 unstuck_allowed.</summary>
        public override string UnstuckAllowed(IPlayer p)
        {
            if (S.SeatOf.Has(p.PeerId))
                return "You're in a chair: you're not stuck!";
            if (S.HolderOf.Values().Contains(p.PeerId) || S.HolderOf.Has(p.PeerId))
                return "Someone's got hold of you!";
            if (S.Stage == "hush" || S.Stage == "sit" || S.Stage == "reveal")
                return "Not while everyone's going for a chair!";
            return "";
        }

        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(S, Sync(), i);
        public override Vec3 SpawnPoint(int pid, int idx) => RoundSpawn(pid, idx);
        public override Vec3 OvertimeCenter() => R.OvertimeCenter(S);
        public override List<int> TimeoutWinners() => R.TimeoutWinners(S, Sync());

        public override bool OvertimeBegin(List<int> tied)
        {
            var ro = Sync();
            var b = Take();
            R.OvertimeBegin(S, ro, tied, Game.Rng, ((GameSession)Game).ReserveEid);
            Apply(b);
            Game.Announce("LAST CALL", true);
            return true;
        }

        public override void RecomputeTarget()
        {
            var ro = Sync();
            var b = Take();
            R.Prune(S, ro);
            if (S.Stage == "music" && S.PendingWin == null && !Overtime)
                R.ManageChairs(S, ro, Game.Rng, ((GameSession)Game).ReserveEid);
            Apply(b);
        }

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (Phase == RoundPhase.Play && S.Stage != "pre" && S.Stage != "done")
                p.Eliminated = true;   // joined mid-round: heckle until the next round
        }

        public override void OnPlayerFell(IPlayer p) => BackIn(p);

        /// <summary>game.gd:999-1004 _back_in: off the seat, back in the yard outside the ring.</summary>
        void BackIn(IPlayer p)
        {
            var ro = Sync();
            var b = Take();
            if (S.SeatOf.Has(p.PeerId))
                R.Unseat(S, ro, p.PeerId);
            Apply(b);
            int c = Math.Max(S.Chairs.Count, 1);
            double a = Game.Rng.Randf() * Math.PI * 2;
            Respawn(p, new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)(R.RingRadius(c) + 3.0) + Vec3.UnitY * 1.5f);
        }

        public override void SetupRound(int n)
        {
            DropAllExceptions();
            var ro = Sync();
            var b = Take();
            R.SetupRound(S, ro, n, Game.Rng, ((GameSession)Game).ReserveEid);
            if (Lab == "lc_round12")
            {
                S.CfgRound = 3;
                S.DogPlan = new List<int> { Game.Rng.RandiRange(1, 2) };
            }
            Apply(b);
            if (Lab.StartsWith("lc_", StringComparison.Ordinal) && n == 1)
                LabSetup();
            if (RoundLab && n > 1 && !LabDone)
            {
                LabM["FAIL"] = GdFormat.F("round 1 hit the %d s safety cap", (long)RoundTime);
                LabDone = true;
            }
        }

        void BeforeEnd(List<int> winners)
        {
            if (Phase != RoundPhase.Play)
                return;
            _endedInOt = Overtime;
            _otLen = Overtime ? Rounds.OvertimeT : 0.0;
            // Overtime knock-outs can let the machine end the round before the rules finish it: the labs need their report.
            if (S.Stage != "done" && RoundLab)
            {
                S.Stage = "done";
                LabRoundOver(winners);
            }
        }

        void AfterEnd(List<int> winners) { }

        public override List<string> ExtraResults()
        {
            static GdDict<int, double> D(GdDict<int, long> d) { var o = new GdDict<int, double>(); foreach (var kv in d) o[kv.Key] = kv.Value; return o; }
            var lines = new List<string>();
            Award(lines, D(S.SeatedTotal), "Musical Genius: %s (%d stops seated)");
            Award(lines, D(S.Steals), "Chair Thief: %s (%d steals)");
            Award(lines, FenceThrows, "Over the Fence: %s (%d chairs)");
            Award(lines, D(S.HeckleSteals), "Heckler of the Year: %s (%d people ruined)");
            Award(lines, DogGrabs, "Biscuit's Rival: %s (%d dog grabs)");
            Award(lines, JumpedGun, "Jumped the Gun: %s (%d fake-outs)", AwardKind.Shame);
            Award(lines, D(S.FirstOut), "First One Out: %s (%d rounds)", AwardKind.Shame);
            return lines;
        }

        // ------------------------------------------------------------------ the tick (game.gd:359-381)

        public override void RoundTick(double dt)
        {
            S.Now += dt;
            foreach (var kv in _li)
                Game.Inputs[kv.Key] = kv.Value;   // labs: ours wins
            var ro = Sync();
            var b = Take();
            if (RoundLeft <= dt * 1.5)
                S.Log.Add(new LcCall("radio", 0));
            if (S.Stage == "pre")
            {
                R.BeginRound(S, ro, Game.Rng, ((GameSession)Game).ReserveEid);
                if (_labHold)
                {
                    S.Log.RemoveAll(c => c.Kind == "radio");
                    S.Stage = "lab";
                }
            }
            if (S.Stage == "done")
            {
                Apply(b);
                return;
            }
            R.Prune(S, ro);
            Apply(b);
            if (S.Stage == "done")
                return;
            ro = Sync();
            b = Take();
            InputsTick(ro);
            CS.SeatTick(S, ro, _t);
            HecklersTick(ro);
            Apply(b);
            BoundsTick();
            DogTick(dt);
            SepTick();
            if (!_labHold)
            {
                ro = Sync();
                b = Take();
                R.StageTick(S, ro, dt, AddPoints, Game.Rng, ((GameSession)Game).ReserveEid);
                Apply(b);
            }
            if (Lab.StartsWith("lc_", StringComparison.Ordinal) && S.Stage != "done")
                LabTick(dt);
        }

        /// <summary>game.gd:745-760 _inputs_tick: {jump} stands up, {slap} back at a holder, {use} sits.</summary>
        void InputsTick(LcRoster ro)
        {
            var tries = new List<int>();
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody p))
                    continue;
                int pid = kv.Key;
                int bb = Game.Inputs.TryGetValue(pid, out var f) ? (int)f.Held : 0;
                int pr = bb & ~_prevB.Get(pid, 0);
                _prevB[pid] = bb;
                if (S.SeatOf.Has(pid))
                {
                    if ((pr & 1) != 0)
                        R.Unseat(S, ro, pid);   // {jump} stands up
                    else if ((pr & 4) != 0 && p.Knocked > 0.0 && p.SlapCooldown <= 0.0)
                        p.Slap();   // slap back at whoever holds you (player.gd blocks slaps while held)
                }
                else if ((pr & 8) != 0 && (S.Stage == "hush" || S.Stage == "fake" || S.Stage == "sit"))
                    tries.Add(pid);
            }
            if (tries.Count > 0)
                CS.TrySits(S, ro, _t, tries);
        }

        /// <summary>game.gd:939-957 on_slap: one slap only wobbles a sitter; three fast ones knock them off.</summary>
        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (!(b is PlayerBody bp))
                return;
            int pid = bp.PeerId;
            _t.LastSlapper[pid] = (a.PeerId, S.Now);
            if (!S.SeatOf.TryGetValue(pid, out var c))
                return;
            var hits = S.SlapLog.TryGetValue(pid, out var hl) ? hl.FindAll(t => S.Now - t < SlapWindow) : new List<double>();
            hits.Add(S.Now);
            S.SlapLog[pid] = hits;
            if (hits.Count >= SlapsToUnseat)
            {
                var ro = Sync();
                var bf = Take();
                R.Unseat(S, ro, pid, a.PeerId);
                Apply(bf);
                return;
            }
            if (Ent(c.Eid) is EntityBase ce)
            {
                bp.Velocity = ce.Velocity + (bp.Velocity - ce.Velocity) * 0.2f;
                bp.Knocked = 0.0;
                ce.Velocity *= 0.2f;
                ce.AngularVelocity *= 0.2f;
            }
            _t.Calm[c.Eid] = 2;
        }

        /// <summary>game.gd:960-966 _jump_gun: sitting on a fake-out launches you.</summary>
        void JumpGun(PlayerBody p)
        {
            double a = Game.Rng.Randf() * Math.PI * 2;
            var r = new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * 2.0f;
            p.ApplyCentralImpulse((Vec3.UnitY * 5.0f + new Vec3(r.X, 0, r.Y)) * p.Mass);
            p.Knock(1.0);
            Game.Announce(R.PNameOf(_r, p.PeerId).ToUpperInvariant() + ": TOO SOON!");
            JumpedGun[p.PeerId] = JumpedGun.Get(p.PeerId, 0.0) + 1;
        }

        /// <summary>game.gd:971-979 _hecklers_tick: an eliminated player can't hold a chair during a stop.</summary>
        void HecklersTick(LcRoster ro)
        {
            if (S.Stage != "hush" && S.Stage != "fake" && S.Stage != "sit")
                return;
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody p && p.Eliminated && p.GrabTarget != null && S.Chairs.Exists(c => c.Eid == p.GrabTarget.Eid))
                {
                    p.Knock(0.3);
                    if (_t.Players.TryGetValue(kv.Key, out var sp)) sp.Knocked = p.Knocked;
                    if (!S.HandsOffSaid)
                    {
                        S.HandsOffSaid = true;
                        Game.Announce("HANDS OFF!");
                    }
                }
        }

        /// <summary>game.gd:982-996 _bounds_tick: a chair over the fence is lost (credit to whoever touched it last);
        /// a player outside comes back in.</summary>
        void BoundsTick()
        {
            var ro = Sync();
            var b = Take();
            foreach (var c in new List<LcChair>(S.Chairs))
            {
                if (!c.Alive || !R.Outside(c.Pos))
                    continue;
                if (S.SitterOf.Has(c.Eid))
                    R.Unseat(S, ro, S.SitterOf[c.Eid]);
                var e = Ent(c.Eid);
                int who = e != null && e.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
                if (who != 0 && Game.PlayersByPeer.ContainsKey(who))
                    FenceThrows[who] = FenceThrows.Get(who, 0.0) + 1;
                Game.Announce("CHAIR LOST!");
                S.Chairs.Remove(c);
                c.Alive = false;
                Game.Despawn(c.Eid);
            }
            Apply(b);
            foreach (var p in Players())
                if (R.Outside(p.Position))
                    BackIn(p);
        }

        // ------------------------------------------------------------------ Biscuit (game.gd:1018-1128)

        void DogSteer(EntityBase dog, Vec3 want, Vec3 face)
        {
            var hv = new Vec3(dog.Velocity.X, 0, dog.Velocity.Z);
            dog.ApplyCentralForce((want - hv) * 6.0f * dog.Mass);
            face.Y = 0;
            var fwd = Vec3.Transform(-Vec3.UnitZ, dog.Rotation);
            fwd.Y = 0;
            if (face.LengthGd() > 0.05f && fwd.LengthGd() > 0.05f)
            {
                double err = Vec3.Normalize(fwd).SignedAngleTo(Vec3.Normalize(face), Vec3.UnitY);
                dog.AngularVelocity = new Vec3(0, (float)GdMath.Clamp(err * 10.0, -12.0, 12.0), 0);
            }
        }

        void DogGone()
        {
            R.DogGone(S);
            Apply();
        }

        void DogTick(double dt)
        {
            if (S.Dog == 0)
                return;
            var dog = Ent(S.Dog);
            if (dog == null)
            {
                S.Dog = 0;
                return;
            }
            S.DogLife += dt;
            var pos = dog.Position;
            if (R.Outside(pos))
            {
                Game.Announce("Biscuit went to visit the neighbours");
                DogGone();
                return;
            }
            bool grabbed = dog.Meta.TryGetValue("grabbers", out var gv) && GdVar.Int(gv) > 0;
            bool touched = grabbed || (dog.Meta.TryGetValue("last_toucher", out var tv) && GdVar.Int(tv) != 0);
            var home = new Vec3(R.DogHome.X - pos.X, 0, R.DogHome.Z - pos.Z);
            var chair = S.DogChair != 0 ? S.Chairs.Find(c => c.Eid == S.DogChair && c.Alive) : null;
            switch (S.DogState)
            {
                case "run":
                {
                    if (touched)
                    {
                        CS.DogFlee(S);
                        S.Log.Clear();
                        return;
                    }
                    Sync();
                    if (chair == null || S.SitterOf.Has(chair.Eid) || !R.Upright(chair))
                        chair = CS.FreeChairNear(S, pos, 99.0);
                    S.DogChair = chair?.Eid ?? 0;
                    if (chair == null || S.DogLife > 8.0)
                    {
                        CS.DogFlee(S);
                        S.Log.Clear();
                        return;
                    }
                    var to = chair.Pos - pos;
                    to.Y = 0;
                    DogSteer(dog, Vec3.Normalize(to) * (float)DogSpeed, to);
                    // game.gd:1082 takes it at 0.9 m from the chair's origin. In PhysX the dog shoves a chair it meets
                    // seat-first ahead of it (the seat keeps his nose ~1.07 m off): pressed against it counts too.
                    var cv = new Vec3(chair.Vel.X, 0, chair.Vel.Z);
                    bool pushing = to.LengthGd() < 1.15f && cv.LengthGd() > 0.5f && Vec3.Dot(cv, to) > 0f;
                    if (to.LengthGd() < 0.9f || pushing)
                    {
                        S.DogState = "drag";
                        Game.Announce("Biscuit stole a chair!", true);
                    }
                    break;
                }
                case "drag":
                {
                    if (touched)
                    {
                        if (grabbed)
                        {
                            int who = dog.Meta.TryGetValue("last_toucher", out var w) ? (int)GdVar.Int(w) : 0;
                            if (who != 0)
                                DogGrabs[who] = DogGrabs.Get(who, 0.0) + 1;
                        }
                        CS.DogFlee(S);
                        S.Log.Clear();
                        return;
                    }
                    var ce = chair != null ? Ent(chair.Eid) : null;
                    if (chair == null || ce == null || S.SitterOf.Has(chair.Eid))
                    {
                        CS.DogFlee(S);
                        S.Log.Clear();
                        return;
                    }
                    var toC = ce.Position - pos;
                    toC.Y = 0;
                    var fwd = toC.LengthGd() > 0.05f ? Vec3.Normalize(toC) : GdVec.Forward;
                    var mouth = pos + fwd * 0.55f + Vec3.UnitY * 0.35f;
                    var cp = ce.Position + Vec3.UnitY * 0.3f;
                    if (Vec3.Distance(mouth, cp) > 1.2f)
                    {
                        CS.DogFlee(S);
                        S.Log.Clear();
                        return;
                    }
                    var want = mouth + fwd * 0.35f - Vec3.UnitY * 0.05f;
                    var f = ((want - cp) * 40.0f * ce.Mass - (ce.Velocity - dog.Velocity) * 6.0f * ce.Mass).LimitLength(250.0);
                    ce.ApplyCentralForce(f);
                    dog.ApplyCentralForce(-f * 0.5f);
                    DogSteer(dog, Vec3.Normalize(home) * (float)DogDragSpeed, toC);   // walks home backwards, tugging
                    if (home.LengthGd() < 1.0f || S.DogLife > 20.0)
                    {
                        Game.Announce("Biscuit buried a chair!");
                        if (Lab == "lc_twists")
                            _buried = true;
                        S.Chairs.Remove(chair);
                        chair.Alive = false;
                        Game.Despawn(chair.Eid);
                        DogGone();
                    }
                    break;
                }
                case "flee":
                    DogSteer(dog, home.LengthGd() > 0.01f ? Vec3.Normalize(home) * (float)DogSpeed : Vec3.Zero, home);
                    if ((home.LengthGd() < 1.0f && !grabbed) || S.DogLife > 30.0)
                        DogGone();
                    break;
            }
        }

        // ------------------------------------------------------------------ bots (game.gd:1238-1419, engine side)

        readonly GdDict<int, GdDict<string, object?>> _bm = new GdDict<int, GdDict<string, object?>>();
        readonly GdDict<int, int> _assign = new GdDict<int, int>();
        double _assignAt = -1.0;

        Vec3 RingWalk(int pid, Vec3 pos)
        {
            var ids = Everyone();
            ids.Sort();
            double slot = Math.PI * 2 * ids.IndexOf(pid) / Math.Max(ids.Count, 1.0) + S.Now * 0.45;
            double r = R.RingRadius(Math.Max(S.Chairs.Count, 1)) + 1.5;
            var want = new Vec3((float)Math.Cos(slot), 0, (float)Math.Sin(slot)) * (float)r;
            double th = Math.Atan2(pos.Z, pos.X);
            double diff = AngleDiff(th, slot);
            if (new Vec2(pos.X, pos.Z).Length() > r - 0.8 && Math.Abs(diff) > 0.5)
            {
                double step = th + GdMath.Clamp(diff, -0.6, 0.6);   // go around, not through the chairs
                want = new Vec3((float)Math.Cos(step), 0, (float)Math.Sin(step)) * (float)r;
            }
            return want;
        }

        /// <summary>Godot angle_difference(from, to): the shortest signed turn from `from` to `to`.</summary>
        static double AngleDiff(double from, double to)
        {
            double d = (to - from) % (Math.PI * 2);
            return (2 * d) % (Math.PI * 2) - d;
        }

        PlayerBody? NearestSitter(PlayerBody p)
        {
            PlayerBody? best = null;
            double bd = 1e9;
            foreach (var kv in S.SeatOf)
            {
                if (kv.Key == p.PeerId || !Game.PlayersByPeer.TryGetValue(kv.Key, out var q) || !(q is PlayerBody qb))
                    continue;
                double d = Vec3.Distance(qb.Position, p.Position);
                if (d < bd)
                {
                    bd = d;
                    best = qb;
                }
            }
            return best;
        }

        (Vec3 Target, int B, Vec3 Aim) BotTug(PlayerBody p, GdDict<string, object?> mem, double t)
        {
            var pos = p.Position;
            if (t < (double)mem.Get("cool", 0.0)!)
                return (pos, 0, Vec3.Zero);
            var gt = p.GrabTarget;
            bool gtChair = gt != null && S.Chairs.Exists(c => c.Eid == gt.Eid);
            if (gt != null && !(gt is IPlayer) && !(gtChair && S.SitterOf.Has(gt.Eid)))
            {
                mem["cool"] = t + 0.3;   // grabbed an empty chair or junk by mistake: let go
                return (pos, 0, Vec3.Zero);
            }
            if (gt is IPlayer gp && !S.SeatOf.Has(gp.PeerId) && S.Alive.Contains(p.PeerId))
            {
                mem.Remove("grab_t");
                mem["cool"] = t + 0.1;   // dragged them off: let go and take the seat
                return (pos, 0, Vec3.Zero);
            }
            if (gt != null)
            {
                if (!mem.Has("grab_t"))
                    mem["grab_t"] = t;
                if (t - (double)mem["grab_t"]! > 2.5)
                {
                    mem.Remove("grab_t");
                    mem["cool"] = t + 0.5;
                    return (pos, 0, Vec3.Zero);
                }
                var anchor = gt.Position;
                if (gt is IPlayer gp2 && S.SeatOf.TryGetValue(gp2.PeerId, out var sc))
                    anchor = sc.Pos;
                var away = new Vec3(pos.X - anchor.X, 0, pos.Z - anchor.Z);
                return (pos + (away.LengthGd() > 0.001f ? Vec3.Normalize(away) : Vec3.Zero) * 2.0f, 2, gt.Position - pos);
            }
            mem.Remove("grab_t");
            var s = NearestSitter(p);
            if (s == null)
                return (RingWalk(p.PeerId, pos), 0, Vec3.Zero);
            return (s.Position, R.Flat(pos, s.Position) < 1.6 ? 2 : 0, s.Position - pos);
        }

        /// <summary>game.gd:1309-1328 _bot_chair: spread the bots over the free chairs (closest pairs first).</summary>
        LcChair? BotChair(int pid)
        {
            if (_assignAt != S.Now)
            {
                _assignAt = S.Now;
                _assign.Clear();
                var pairs = new List<(double D, int Pid, LcChair C)>();
                foreach (var kv in Game.PlayersByPeer)
                {
                    if (kv.Value == null || !S.Alive.Contains(kv.Key) || S.SeatOf.Has(kv.Key))
                        continue;
                    foreach (var c in S.Chairs)
                        if (c.Alive && !S.SitterOf.Has(c.Eid) && R.Upright(c))
                            pairs.Add((R.Flat(kv.Value.Position, CS.SeatPt(c)), kv.Key, c));
                }
                GdSort.Custom(pairs, (a, b) => a.D < b.D);
                var used = new HashSet<int>();
                foreach (var pr in pairs)
                    if (!_assign.Has(pr.Pid) && !used.Contains(pr.C.Eid))
                    {
                        _assign[pr.Pid] = pr.C.Eid;
                        used.Add(pr.C.Eid);
                    }
            }
            return _assign.TryGetValue(pid, out int eid) ? S.Chairs.Find(c => c.Eid == eid && c.Alive) : null;
        }

        static InputFrame In(Vec2 m, Vec3 a, int b) => new InputFrame { Move = m, Raw = m, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf };

        public override InputFrame? BotInput(int pid, double t)
        {
            if (!Game.PlayersByPeer.TryGetValue(pid, out var pp) || !(pp is PlayerBody p))
                return null;
            Sync();
            if (!_bm.TryGetValue(pid, out var mem))
                _bm[pid] = mem = new GdDict<string, object?>();
            var pos = p.Position;
            int useBit = GdMath.FMod(t * 5.0 + pid, 1.0) < 0.5 ? 8 : 0;
            int slapBit = GdMath.FMod(t * 3.0 + pid * 0.37, 1.0) < 0.5 ? 4 : 0;
            var target = pos;
            int b = 0;
            var aim = Vec3.Zero;
            bool stopStage = S.Stage == "hush" || S.Stage == "fake" || S.Stage == "sit";
            if (S.SeatOf.Has(pid))
            {
                if (Game.PlayersByPeer.TryGetValue(S.HolderOf.Get(pid, 0), out var h) && h != null)
                {
                    aim = h.Position - pos;
                    b |= slapBit;
                }
            }
            else if (S.Stage == "pre" || S.Stage == "reveal" || S.Stage == "done" || S.Stage == "lab")
                target = RingWalk(pid, pos);
            else if (S.Alive.Contains(pid))
            {
                if ((long)mem.Get("stop_id", -1L)! != S.MusicId)
                {
                    mem["stop_id"] = (long)S.MusicId;
                    mem["bites"] = Lab == "" && Game.Rng.Randf() < (1.0 - BotRules.Skill(pid, PNameOf(pid), null, Game.Rng)) * 0.35;
                    mem.Remove("sit_t");
                }
                if (S.Stage == "sit" && !mem.Has("sit_t"))
                    mem["sit_t"] = t + (Lab == "" ? BotRules.Reaction(BotRules.Skill(pid, PNameOf(pid), null, Game.Rng)) : 0.0);
                bool impulsive = pid == 900 || pid == 910 || (mem.Get("bites", false) is bool bt && bt);
                bool heard = S.Stage == "sit" && t >= (double)mem.Get("sit_t", 0.0)!;
                if (S.Stage == "music" || (!heard && !impulsive))
                    target = RingWalk(pid, pos);
                else
                {
                    var c = BotChair(pid);
                    if (c != null && p.GrabTarget == null)
                    {
                        target = CS.SeatPt(c);
                        aim = target - pos;
                        if (R.Flat(pos, target) < 1.2)
                            b |= useBit;
                    }
                    else
                    {
                        var r = BotTug(p, mem, t);
                        target = r.Target;
                        b |= r.B;
                        aim = r.Aim;
                    }
                }
            }
            else if (stopStage)
            {
                var r = BotTug(p, mem, t);
                target = r.Target;
                b |= r.B;
                aim = r.Aim;
            }
            else
            {
                // heckler during the music: sometimes carry a chair to the fence and throw it over
                if ((long)mem.Get("mid", -1L)! != S.MusicId)
                {
                    mem["mid"] = (long)S.MusicId;
                    mem["throw"] = Game.Rng.Randf() < 0.3;
                }
                target = RingWalk(pid, pos);
                if (mem.Get("throw", false) is bool th && th)
                {
                    var gt = p.GrabTarget;
                    if (gt != null && S.Chairs.Exists(c => c.Eid == gt.Eid))
                    {
                        var fence = Math.Abs(pos.X) > Math.Abs(pos.Z) ? new Vec3(Math.Sign(pos.X) * (float)R.Yard, 0, pos.Z) : new Vec3(pos.X, 0, Math.Sign(pos.Z) * (float)R.Yard);
                        target = fence;
                        aim = fence - pos;
                        b |= 2;
                        if (R.Flat(pos, fence) < 1.8)
                        {
                            p.Throw(1.0);   // (player.gd throw_at: not ported; a full-charge throw at the fence)
                            mem["throw"] = false;
                        }
                    }
                    else
                    {
                        var c = CS.FreeChairNear(S, pos, 99.0);
                        if (c != null)
                        {
                            target = c.Pos;
                            aim = target - pos;
                            if (R.Flat(pos, target) < 1.4)
                                b |= 2;
                        }
                    }
                }
            }
            var to = new Vec3(target.X - pos.X, 0, target.Z - pos.Z);
            var m = new Vec2(to.X, to.Z);
            m = m.Length() < 0.3f ? Vec2.Zero : m.LimitLength(1.0);
            var af = new Vec3(aim.X, 0, aim.Z);
            if (af.LengthGd() < 0.05f) af = new Vec3(m.X, 0, m.Y);
            if (af.LengthGd() < 0.05f) af = new Vec3(0, 0, -1);
            return In(m, Vec3.Normalize(af), b);
        }

        // ------------------------------------------------------------------ labs (game.gd:1422-1821)

        void LabSetup()
        {
            int n = Lab switch
            {
                "lc_sit" => 1, "lc_tug" => 3, "lc_twists" => 3, "lc_small" => 1, "lc_round12" => 11, "lc_three" => 2, "lc_check" => 2,
                "lc_overtime" => 3, "lc_big" => 15, _ => 0,
            };
            var gs = (GameSession)Game;
            for (int k = 0; k < n; k++)
            {
                int pid = 910 + k;
                gs.SpawnAt("player", new Vec3(-4 + k * 0.9f, 1.0f, 6.5f), Quat.Identity, new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Bot" + k });
                _labBots.Add(pid);
            }
            _labHold = Lab == "lc_sit" || Lab == "lc_tug" || Lab == "lc_twists" || Lab == "lc_check";
            if (Lab == "lc_overtime")
                RoundTime = 5.0;   // the buzzer before the first stop: four players level on 0
        }

        void LabForce(string st)
        {
            S.Stage = st;
            S.StageT = 999.0;
            if (Ent(S.Radio) is PropBody rp)
                rp.State = st switch { "music" => 1, "hush" => 2, "fake" => 2, "sit" => 3, _ => 0 };
        }

        PlayerBody LabP(int k) => (PlayerBody)Game.PlayersByPeer[910 + k]!;

        static InputFrame Go(IEntity p, Vec3 target, int b, Vec3 aim = default, double stop = 0.3)
        {
            var to = new Vec3(target.X - p.Position.X, 0, target.Z - p.Position.Z);
            var m = new Vec2(to.X, to.Z);
            m = m.Length() < stop ? Vec2.Zero : m.LimitLength(1.0);
            var a = aim != Vec3.Zero ? aim : new Vec3(to.X, 0, to.Z);
            if (a.LengthGd() < 0.05f) a = new Vec3(0, 0, -1);
            return In(m, Vec3.Normalize(a), b);
        }

        void Next(bool resetInputs = true)
        {
            _ls += 1;
            _lt = 0.0;
            if (resetInputs)
                foreach (var k in _li.Keys())
                    _li[k] = In(Vec2.Zero, Vec3.Zero, 0);
        }

        int SpawnChair(Vec3 pos, double yaw, Vec3 vel = default)
        {
            var c = R.SpawnChair(S, pos, yaw, vel, ((GameSession)Game).ReserveEid);
            Apply();
            return c.Eid;
        }

        void SpawnRing(int c)
        {
            R.SpawnRing(S, c, ((GameSession)Game).ReserveEid);
            Apply();
        }

        int LabChairAt(Vec3 pos, double yaw)
        {
            SpawnRing(0);
            return SpawnChair(pos, yaw);
        }

        LcChair Chair(int eid) => S.Chairs.Find(c => c.Eid == eid)!;

        /// <summary>game.gd:1468-1476 _reseat</summary>
        void Reseat(PlayerBody p, int chairEid, Vec3 pos, double yaw)
        {
            var ro = Sync();
            var b = Take();
            if (S.SeatOf.Has(p.PeerId))
                R.Unseat(S, ro, p.PeerId);
            Apply(b);
            DropAllExceptions();
            var ce = Ent(chairEid)!;
            ce.Position = pos;
            ce.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yaw);
            ce.Velocity = Vec3.Zero;
            ce.AngularVelocity = Vec3.Zero;
            p.Knocked = 0.0;
            ro = Sync();
            b = Take();
            CS.Seat(S, ro.Bodies[p.PeerId], Chair(chairEid));
            Apply(b);
        }

        void ParkHost()
        {
            if (Game.PlayersByPeer.TryGetValue(1, out var h) && h != null)
                Respawn(h, new Vec3(7, 1.2f, 7));
            _li[1] = In(Vec2.Zero, Vec3.Zero, 0);
        }

        void LabTick(double dt)
        {
            if (LabDone)
                return;
            _lt += dt;
            switch (Lab)
            {
                case "lc_sit": LabSit(); break;
                case "lc_tug": LabTug(); break;
                case "lc_twists": LabTwists(); break;
                case "lc_check": LabCheck(); break;
                default:
                    if (RoundLab)
                    {
                        foreach (var kv in Game.PlayersByPeer)
                            if (BotInput(kv.Key, S.Now) is InputFrame f) _li[kv.Key] = f;
                        _maxChairs = Math.Max(_maxChairs, S.Chairs.Count);
                        if (S.Now > 200.0)
                        {
                            LabM["FAIL"] = "the round never ended";
                            LabDone = true;
                        }
                    }
                    break;
            }
            foreach (var kv in _li)
                Game.Inputs[kv.Key] = kv.Value;
        }

        void Report(bool ok)
        {
            if (!ok)
                LabM["FAIL"] = "FAIL";
            LabDone = true;
        }

        /// <summary>game.gd:1504-1531 lc_sit: Use during the music doesn't sit; Use during SIT! does, quickly.</summary>
        void LabSit()
        {
            var a = LabP(0);
            switch (_ls)
            {
                case 0:
                    ParkHost();
                    _labChair = LabChairAt(new Vec3(0, 0.1f, 3), Math.PI);
                    SpawnChair(new Vec3(-3, 0.1f, 0), 0.0);
                    SpawnChair(new Vec3(3, 0.1f, 0), 0.0);
                    Respawn(a, new Vec3(0, 1.2f, 4.6f));
                    LabForce("music");
                    Next();
                    break;
                case 1:
                    _li[a.PeerId] = Go(a, CS.SeatPt(Chair(_labChair)), GdMath.FMod(_lt * 5.0, 1.0) < 0.5 ? 8 : 0);
                    if (_lt > 1.5)
                    {
                        LabM["refused_in_music"] = !S.SeatOf.Has(a.PeerId);
                        Respawn(a, new Vec3(0, 1.2f, 5.5f));
                        Next();
                    }
                    break;
                case 2:
                    if (_lt > 0.5)
                    {
                        LabForce("sit");
                        _l["t0"] = S.Now;
                        Next();
                    }
                    break;
                case 3:
                    _li[a.PeerId] = Go(a, CS.SeatPt(Chair(_labChair)), GdMath.FMod(_lt * 5.0, 1.0) < 0.5 ? 8 : 0);
                    if (S.SeatOf.Has(a.PeerId) || _lt > 4.0)
                    {
                        LabM["seated"] = S.SeatOf.Has(a.PeerId);
                        LabM["t_to_sit"] = Math.Round(S.Now - (double)_l["t0"]!, 2);
                        Report((bool)LabM["refused_in_music"]! && (bool)LabM["seated"]! && (double)LabM["t_to_sit"]! < 2.5);
                    }
                    break;
            }
        }

        /// <summary>game.gd:1535-1640 lc_tug: one grab, two grabs, one slap, three slaps, a quick throw, a late throw.</summary>
        void LabTug()
        {
            var a = LabP(0);
            var b = LabP(1);
            var c = LabP(2);
            var cpos = new Vec3(0, 0.1f, 3);
            var spot = new Vec3(0, 1.2f, 4.4f);
            var toward = new Vec3(0, 0, -1);
            var away = new Vec3(0, 0, 8);
            _t.LabTug = true;
            bool seated = S.SeatOf.Has(a.PeerId);
            switch (_ls)
            {
                case 0:
                    ParkHost();
                    LabForce("sit");
                    _labChair = LabChairAt(cpos, Math.PI);
                    Respawn(b, spot);
                    Respawn(c, new Vec3(5, 1.2f, 6));
                    Next();
                    break;
                case 1:
                case 3:
                case 5:
                case 9:
                case 11:
                    if (_lt > (_ls == 1 || _ls == 3 ? 0.4 : 0.5))
                    {
                        Reseat(a, _labChair, cpos, Math.PI);
                        Next();
                    }
                    break;
                case 2:   // one grabber hauls the sitter away
                    if (b.GrabTarget == a && !_l.Has("g1"))
                        _l["g1"] = S.Now;
                    _li[b.PeerId] = Go(b, _l.Has("g1") ? away : b.Position, 2, toward);
                    if (!seated || _lt > 5.0)
                    {
                        LabM["one_grab_s"] = !seated ? Math.Round(S.Now - (double)_l.Get("g1", S.Now)!, 2) : 9.0;
                        Respawn(b, spot + new Vec3(-0.45f, 0, 0));
                        Respawn(c, spot + new Vec3(0.45f, 0, 0));
                        Next();
                    }
                    break;
                case 4:   // two grabbers
                {
                    bool both = b.GrabTarget == a && c.GrabTarget == a;
                    if (both && !_l.Has("g2"))
                        _l["g2"] = S.Now;
                    foreach (var q in new[] { b, c })
                        _li[q.PeerId] = Go(q, _l.Has("g2") ? away : q.Position, 2, a.Position - q.Position);
                    if (!seated || _lt > 5.0)
                    {
                        LabM["two_grab_s"] = !seated ? Math.Round(S.Now - (double)_l.Get("g2", S.Now)!, 2) : 9.0;
                        Respawn(b, new Vec3(0, 1.2f, 4.0f));
                        Respawn(c, new Vec3(5, 1.2f, 6));
                        Next();
                    }
                    break;
                }
                case 6:   // one slap
                    _li[b.PeerId] = Go(b, b.Position, _lt > 0.1 && _lt < 0.15 ? 4 : 0, toward);
                    if (_lt > 0.9)
                    {
                        LabM["slap1_seated"] = seated;
                        Next();
                    }
                    break;
                case 7:
                    if (_lt > 0.3)
                    {
                        Respawn(b, new Vec3(0, 1.2f, 4.0f));
                        Reseat(a, _labChair, cpos, Math.PI);
                        Next();
                    }
                    break;
                case 8:   // three fast slaps
                {
                    int k = (int)(_lt / 0.5);
                    bool on = k < 3 && GdMath.FMod(_lt, 0.5) > 0.1 && GdMath.FMod(_lt, 0.5) < 0.15;
                    _li[b.PeerId] = Go(b, b.Position, on ? 4 : 0, toward);
                    if (_lt > 1.9)
                    {
                        LabM["slap3_seated"] = seated;
                        Respawn(b, spot);
                        Next();
                    }
                    break;
                }
                case 10:  // grab and throw at once
                {
                    if (b.GrabTarget == a && !_l.Has("g3"))
                        _l["g3"] = S.Now;
                    double since = _l.Has("g3") ? S.Now - (double)_l["g3"]! : -1.0;
                    bool thr = since > 0.15 && since < 0.2;
                    _li[b.PeerId] = Go(b, b.Position, 2 | (thr ? 4 : 0), toward);
                    if (since > 0.9)
                    {
                        LabM["quick_throw_blocked"] = seated && _t.Guards > 0;
                        Respawn(b, spot);
                        Next();
                    }
                    else if (_lt > 4.0)
                    {
                        LabM["quick_throw_blocked"] = false;
                        Next();
                    }
                    break;
                }
                case 12:  // hold a full second, then throw
                {
                    if (b.GrabTarget == a && !_l.Has("g4"))
                        _l["g4"] = S.Now;
                    double since = _l.Has("g4") ? S.Now - (double)_l["g4"]! : 0.0;
                    if (_l.Has("g4") && since > 1.0 && !_l.Has("thrown"))
                    {
                        _l["thrown"] = true;
                        LabM["late_seated_before_throw"] = seated;
                    }
                    bool thr2 = _l.Has("g4") && since > 1.0 && since < 1.05;
                    _li[b.PeerId] = Go(b, b.Position, 2 | (thr2 ? 4 : 0), toward);
                    if ((_l.Has("g4") && since > 1.8) || _lt > 5.0)
                    {
                        LabM["late_throw_unseats"] = !seated;
                        double o = (double)LabM.Get("one_grab_s", 9.0)!;
                        bool ok = o >= 0.6 && o <= 2.0 && (double)LabM.Get("two_grab_s", 9.0)! < o * 0.6 && (LabM.Get("slap1_seated", false) is bool s1 && s1)
                            && !(LabM.Get("slap3_seated", true) is bool s3 && s3) && (LabM.Get("quick_throw_blocked", false) is bool q && q) && (bool)LabM["late_throw_unseats"]!;
                        Report(ok);
                    }
                    break;
                }
            }
        }

        /// <summary>game.gd:1644-1744 lc_twists: fence throw, refill, a fake stop, two dog runs.</summary>
        void LabTwists()
        {
            var h = LabP(0);
            var g = LabP(1);
            var imp = LabP(2);
            switch (_ls)
            {
                case 0:
                    ParkHost();
                    LabForce("music");
                    _labChair = LabChairAt(new Vec3(7.4f, 0.1f, 0), Math.PI * 0.5);
                    Respawn(h, new Vec3(6.3f, 1.2f, 0));
                    Respawn(g, new Vec3(-3, 1.2f, 6));
                    Respawn(imp, new Vec3(3, 1.2f, 6));
                    Next();
                    break;
                case 1:   // (a) carry the chair to the fence and throw it over
                {
                    var lc = Ent(_labChair);
                    bool held = lc != null && h.GrabTarget == lc;
                    if (held && !_l.Has("held"))
                        _l["held"] = S.Now;
                    double since = _l.Has("held") ? S.Now - (double)_l["held"]! : 0.0;
                    bool thr = since > 0.4 && since < 0.75;
                    var aim = _l.Has("held") ? new Vec3(1, 0.2f, 0) : new Vec3(1, 0, 0);
                    _li[h.PeerId] = Go(h, h.Position, 2 | (thr ? 4 : 0), aim);
                    if (lc == null || _lt > 4.0)
                    {
                        LabM["fence_despawned"] = lc == null && FenceThrows.Get(h.PeerId, 0.0) > 0;
                        Next();
                    }
                    break;
                }
                case 2:   // (b) reveal with one chair too few: Mrs. Okafor refills
                {
                    var ro = Sync();
                    S.Alive = Everyone();
                    int w = R.Wanted(S, ro);
                    SpawnRing(w);
                    var gone = S.Chairs[S.Chairs.Count - 1];
                    S.Chairs.RemoveAt(S.Chairs.Count - 1);
                    gone.Alive = false;
                    Game.Despawn(gone.Eid);
                    var b = Take();
                    R.ManageChairs(S, ro, Game.Rng, ((GameSession)Game).ReserveEid);
                    Apply(b);
                    _l["w"] = (long)w;
                    Next();
                    break;
                }
                case 3:
                    if (_lt > 2.5)
                    {
                        Sync();
                        R.PruneChairs(S);
                        bool inside = true;
                        foreach (var ch in S.Chairs)
                            inside = inside && !R.Outside(ch.Pos);
                        LabM["refilled"] = S.Chairs.Count == (long)_l["w"]! && inside;
                        var b = Take();
                        R.UprightAll(S);
                        Apply(b);
                        Next();
                    }
                    break;
                case 4:   // (c) a fake stop with an impulsive bot
                {
                    Sync();
                    var ch = CS.FreeChairNear(S, Vec3.Zero, 99.0)!;
                    _l["fc"] = (long)ch.Eid;
                    Respawn(imp, CS.SeatPt(ch) + ch.BZ * -0.9f + Vec3.UnitY * 0.3f);
                    LabForce("fake");
                    Next();
                    break;
                }
                case 5:
                {
                    var fc = Chair((int)(long)_l["fc"]!);
                    _li[imp.PeerId] = Go(imp, CS.SeatPt(fc), GdMath.FMod(_lt * 5.0, 1.0) < 0.5 ? 8 : 0);
                    if (_lt > 0.6)
                    {
                        LabM["gun_jumped"] = JumpedGun.Get(imp.PeerId, 0.0) > 0 && !S.SeatOf.Has(imp.PeerId);
                        _li[imp.PeerId] = In(Vec2.Zero, Vec3.Zero, 0);
                        _labHold = false;
                        S.StageT = 0.2;
                        Next(false);
                    }
                    break;
                }
                case 6:
                    if (S.Stage == "music" || _lt > 2.0)
                    {
                        LabM["music_resumed"] = S.Stage == "music" && Ent(S.Radio) is PropBody rp && rp.State == 1;
                        _labHold = true;
                        LabForce("music");
                        Respawn(imp, new Vec3(3, 1.2f, 7));
                        Next();
                    }
                    break;
                case 7:   // (d) Biscuit with nobody near
                {
                    var ro = Sync();
                    S.Alive = Everyone();
                    SpawnRing(R.Wanted(S, ro));
                    _buried = false;
                    R.DogStart(S, ((GameSession)Game).ReserveEid);
                    Apply();
                    _l["d0"] = S.Now;
                    Next();
                    break;
                }
                case 8:
                    if (_buried || _lt > 15.0)
                    {
                        LabM["dog_took_chair"] = _buried;
                        LabM["dog_s"] = Math.Round(S.Now - (double)_l["d0"]!, 2);
                        Next();
                    }
                    break;
                case 9:
                {
                    DogGone();
                    var ro = Sync();
                    SpawnRing(R.Wanted(S, ro));
                    R.DogStart(S, ((GameSession)Game).ReserveEid);
                    Apply();
                    Next();
                    break;
                }
                case 10:  // (e) grab Biscuit while he drags a chair
                {
                    var dog = Ent(S.Dog);
                    if (S.DogState == "drag" && !_l.Has("grab_on") && dog != null && Ent(S.DogChair) is EntityBase dc)
                    {
                        _l["grab_on"] = true;
                        var fwd = dc.Position - dog.Position;
                        fwd.Y = 0;
                        fwd = Vec3.Normalize(fwd);
                        Respawn(g, dog.Position - fwd * 1.0f + Vec3.UnitY * 0.9f);
                    }
                    if (_l.Has("grab_on") && dog != null)
                        _li[g.PeerId] = Go(g, dog.Position, 2, dog.Position - g.Position, 0.6);
                    if ((_l.Has("grab_on") && (S.DogState == "flee" || S.Dog == 0)) || _lt > 10.0)
                    {
                        LabM["dog_dropped"] = _l.Has("grab_on") && S.DogState != "drag" && DogGrabs.Get(g.PeerId, 0.0) > 0;
                        bool ok = true;
                        foreach (var k in new[] { "fence_despawned", "refilled", "gun_jumped", "music_resumed", "dog_took_chair", "dog_dropped" })
                            ok = ok && LabM.Get(k, false) is bool v && v;
                        ok = ok && (double)LabM.Get("dog_s", 99.0)! < 12.0;
                        Report(ok);
                    }
                    break;
                }
            }
        }

        /// <summary>game.gd:1750-1782 lc_check: no rescue (A) and a chair lost during the stop (B).</summary>
        void LabCheck()
        {
            if (_ls != 0 || _lt < 0.5)
                return;
            _ls = 1;
            var a = LabP(0);
            var bb = LabP(1);
            var ids = new List<int> { 1, a.PeerId, bb.PeerId };
            foreach (var scen in new[] { "A", "B" })
            {
                foreach (int pid in ids)
                    Game.PlayersByPeer[pid]!.Eliminated = false;
                S.Alive = new List<int>(ids);
                S.SmallMode = false;
                S.PendingWin = null;
                S.OutsLog = new List<int>();
                SpawnRing(2);
                S.ChairsAtStop = 2;
                var ro = Sync();
                var snap = Take();
                CS.Seat(S, ro.Bodies[a.PeerId], S.Chairs[0]);
                S.SitTime = new GdDict<int, double> { [1] = 0.2, [a.PeerId] = 2.0, [bb.PeerId] = 1.5 };
                if (scen == "A")
                {
                    CS.Seat(S, ro.Bodies[bb.PeerId], S.Chairs[1]);
                    R.Unseat(S, ro, bb.PeerId, 1);   // dragged off by the host
                }
                else
                {
                    var gone = S.Chairs[1];
                    S.Chairs.Remove(gone);
                    gone.Alive = false;
                    Game.Despawn(gone.Eid);   // over the fence
                }
                S.Stage = "sit";
                R.Check(S, ro, AddPoints);
                Apply(snap);
                LabM[scen] = GdFormat.F("alive=%d a_in=%s b_in=%s host_in=%s", (long)S.Alive.Count, S.Alive.Contains(a.PeerId).ToString(),
                    S.Alive.Contains(bb.PeerId).ToString(), S.Alive.Contains(1).ToString());
                _l[scen] = (S.Alive.Count, S.Alive.Contains(a.PeerId), S.Alive.Contains(bb.PeerId), S.Alive.Contains(1));
                ro = Sync();
                snap = Take();
                foreach (int pid in S.SeatOf.Keys())
                    R.Unseat(S, ro, pid);
                Apply(snap);
            }
            var A = ((int, bool, bool, bool))_l["A"]!;
            var B = ((int, bool, bool, bool))_l["B"]!;
            Report(A.Item1 == 1 && A.Item2 && !A.Item3 && !A.Item4 && B.Item1 == 2 && B.Item2 && B.Item3 && !B.Item4);
        }

        /// <summary>game.gd:1785-1815 _lab_round_over</summary>
        void LabRoundOver(List<int> ids)
        {
            double best = 0.0;
            foreach (var v in RoundPoints.Values()) best = Math.Max(best, v);
            LabM["small_mode"] = S.SmallMode;
            LabM["stops"] = (long)S.StopI;
            LabM["round_s"] = Math.Round(S.Now, 2);
            LabM["winners"] = (long)ids.Count;
            LabM["winner_points"] = best;
            LabM["outs_per_stop"] = string.Join(",", S.OutsLog);
            LabM["fakes"] = (long)S.Fakes;
            LabM["dog_runs"] = (long)S.DogRuns;
            LabM["players"] = (long)Players().Count;
            LabM["overtimes"] = (long)S.OtRounds;
            LabM["max_chairs"] = (long)_maxChairs;
            bool ok;
            if (Lab == "lc_small")
                ok = S.SmallMode && (int)best == R.PointsToWin && S.Now >= 10.0 && S.Now <= 70.0;
            else if (Lab == "lc_three")
                ok = !S.SmallMode && ids.Count == 1 && S.OutsLog.Count >= 2 && S.StopI >= 2;
            else if (Lab == "lc_overtime")
            {
                ok = Overtime && ids.Count == 1 && S.OtRounds == 1 && Rounds.OvertimeT < RoundMachine.OvertimeMax - 0.5;
                LabM["overtime_s"] = Math.Round(Rounds.OvertimeT, 1);
            }
            else if (Lab == "lc_big")
                ok = ids.Count == 1 && S.Now <= RoundTime && S.StopI >= 2 && _maxChairs <= 10;
            else
                ok = ids.Count == 1 && S.Now <= RoundTime && S.StopI >= 2 && _maxChairs <= 8;
            Report(ok);
        }
    }
}
