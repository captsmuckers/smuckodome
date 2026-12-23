using System;
using System.Collections.Generic;
using SmuckoDome.Core.CritterCourt;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.CritterCourt;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using CR = SmuckoDome.Core.Modes.CritterCourt.CourtRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.CritterCourt
{
    /// <summary>
    /// games/critter_court/game.gd server wiring (card P4-CC-14) over Core <see cref="CourtRules"/>: one
    /// <see cref="CcCtx"/> per match; this mode is its <see cref="ICcWorld"/> (the rocket ray, ball / Pete / cow spawns).
    /// Each server tick: the engine-owned body / prop fields in, the inputs in, Core's round tick (or the countdown filter),
    /// then what Core changed back onto the bodies (velocity, spin, mass, collision mask, the animal capsule, axis locks,
    /// feel_off, position, the filtered input) and its calls in order. Engine side as in game.gd: the filler bots and team
    /// balance (_balance / _add_bot / _remove_bot), the court size for the head count (_next_round), laying the cover
    /// (classic / generated), the 10 Hz state sync, the timeout path through Core's end_round (NEXT HIT WINS).
    /// </summary>
    /// <summary>procgen.gd:53-59 KINDS, the engine's half (Core's CcKind keeps only the footprint): mass, colour, centre
    /// height of each cover piece.</summary>
    public static class CcCoverKinds
    {
        public sealed class Kind
        {
            public Vec3 Size;
            public double Mass, Y;
            public Rgba Color;
        }

        static readonly Dictionary<string, Kind> Table = new Dictionary<string, Kind>
        {
            ["bush"] = new Kind { Size = new Vec3(2.0f, 1.0f, 0.6f), Mass = 45.0, Color = new Rgba(0.25f, 0.52f, 0.22f), Y = 0.55 },
            ["chair"] = new Kind { Size = new Vec3(0.75f, 0.85f, 1.4f), Mass = 14.0, Color = new Rgba(0.9f, 0.85f, 0.6f), Y = 0.45 },
            ["shrub"] = new Kind { Size = new Vec3(1.1f, 0.95f, 1.1f), Mass = 30.0, Color = new Rgba(0.22f, 0.47f, 0.2f), Y = 0.5 },
            ["logs"] = new Kind { Size = new Vec3(1.8f, 0.8f, 1.0f), Mass = 60.0, Color = new Rgba(0.5f, 0.33f, 0.2f), Y = 0.42 },
            ["crate"] = new Kind { Size = new Vec3(1.0f, 1.0f, 1.0f), Mass = 22.0, Color = new Rgba(0.75f, 0.58f, 0.36f), Y = 0.52 },
        };

        public static Kind Of(string k) => Table.TryGetValue(k, out var v) ? v : Table["crate"];
    }

    public sealed partial class CritterCourtMode : ICcWorld
    {
        public readonly CcState S = new CcState();
        public readonly CcRoster R = new CcRoster();
        public readonly CcEvents Ev = new CcEvents();
        public CcCtx C = null!;
        public readonly List<CcProp> CoverProps = new List<CcProp>();
        public readonly List<CcItem> CoverItems = new List<CcItem>();
        public readonly List<int> CoverTries = new List<int>();
        readonly Dictionary<int, InputFrame> _written = new Dictionary<int, InputFrame>();
        readonly Dictionary<int, (Vec3 Pos, Vec3 Vel, Vec3 AngVel, double Mass, int Mask, bool Shape, bool Lx, bool Lz, bool Feel, Vec3 Up)> _before =
            new Dictionary<int, (Vec3, Vec3, Vec3, double, int, bool, bool, bool, bool, Vec3)>();
        double _syncT;
        public int CallsRun, FxSent;
        GameSession Gs => (GameSession)Game;

        void ServerConfigure()
        {
            R.Teams = Teams;   // (one dictionary: the mode's teams are the rules' teams)
            C = new CcCtx(S, R, Ev, this, Game.Rng);
            Rounds.AfterEndRound = w => LabRoundEnd(w);
        }

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;
        static double YawOf(Quat q)
        {
            var z = Vec3.Transform(Vec3.UnitZ, q);
            return Math.Atan2(z.X, z.Z);
        }

        bool BotsOn => !(Setting("bots") is bool b) || b;

        // ================================================================== the world (ICcWorld)

        /// <summary>The rocket ray: world layer (mask 1), the shooter's body excluded.</summary>
        public CcRayHit? Ray(Vec3 from, Vec3 to, int excludePid)
        {
            if (!(Game.Physics is SessionPhysics ph))
                return null;
            var excl = new List<int>();
            if (PlayerOf(excludePid) is PlayerBody me)
                excl.Add(me.Eid);
            if (!(ph.Ray(from, to, 1u, excl) is RayHit h))
                return null;
            if (h.Entity is PlayerBody pb)
                return new CcRayHit(h.Position, pb.PeerId, 0, pb.Position, true);
            if (h.Entity is PropBody pr)
                return new CcRayHit(h.Position, 0, pr.Eid, pr.Position, !pr.Freeze);
            return new CcRayHit(h.Position, 0, 0, default, false);
        }

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> Lv(Vec3 v) => L(v.X, v.Y, v.Z);
        static List<object?> Lc(float r, float g, float b, float a = 1f) => L(r, g, b, a);
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }

        /// <summary>The rules' spawns: the dung ball (game.gd:1953), Pete (2042), a cow (4099). Returns the eid.</summary>
        public int Spawn(string kind, Vec3 at, double yaw)
        {
            var rot = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yaw);
            GdDict<string, object?> d;
            switch (kind)
            {
                case "ball":
                    d = P(("name", ""), ("parts", new List<object?>
                    {
                        P(("shape", "sphere"), ("radius", CR.BallR), ("color", Lc(0.45f, 0.3f, 0.15f))),
                        P(("size", L(0.5, 0.03, 0.05)), ("offset", L(0.1, CR.BallR - 0.02, 0.1)), ("rot", L(0, 30, 0)), ("color", Lc(0.85f, 0.75f, 0.35f)), ("nocol", true)),
                        P(("size", L(0.4, 0.03, 0.05)), ("offset", L(-0.2, 0.2, CR.BallR - 0.05)), ("rot", L(60, -20, 0)), ("color", Lc(0.85f, 0.75f, 0.35f)), ("nocol", true)),
                    }), ("mass", CR.BallMass), ("fragility", 0.0), ("nograb", true), ("bounce", 0.3));
                    break;
                case "pete":
                    d = P(("name", ""), ("parts", CcAnimalLooks.PropParts(CcAnimalLooks.Pete)), ("mass", 60.0 * CcAnimals.StatsOf(CcAnimalLooks.Pete).Weight),
                        ("fragility", 0.0), ("lock_tilt", true), ("damp", 0.4), ("nograb", true), ("status", new List<object?> { "PETE THE POSSUM" }));
                    break;
                default:   // "cow"
                {
                    var W = Lc(0.96f, 0.96f, 0.94f);
                    var B = Lc(0.1f, 0.1f, 0.1f);
                    var horn = Lc(0.9f, 0.85f, 0.7f);
                    GdDict<string, object?> Part(double sx, double sy, double sz, double ox, double oy, double oz, List<object?> c, bool col = false) =>
                        col ? P(("size", L(sx, sy, sz)), ("color", c)) : P(("size", L(sx, sy, sz)), ("offset", L(ox, oy, oz)), ("color", c), ("nocol", true));
                    d = P(("name", ""), ("parts", new List<object?>
                    {
                        Part(0.9, 0.8, 1.6, 0, 0, 0, W, true), Part(0.5, 0.5, 0.5, 0, 0.25, -1.0, W), Part(0.52, 0.2, 0.2, 0, 0.08, -1.25, Lc(1.0f, 0.7f, 0.75f)),
                        Part(0.6, 0.45, 0.02, 0.46, 0.05, 0.1, B), Part(0.02, 0.4, 0.5, -0.46, 0.1, -0.3, B), Part(0.05, 0.15, 0.05, -0.2, 0.55, -1.0, horn),
                        Part(0.05, 0.15, 0.05, 0.2, 0.55, -1.0, horn), Part(0.15, 0.5, 0.15, -0.3, -0.6, -0.6, W), Part(0.15, 0.5, 0.15, 0.3, -0.6, -0.6, W),
                        Part(0.15, 0.5, 0.15, -0.3, -0.6, 0.6, W), Part(0.15, 0.5, 0.15, 0.3, -0.6, 0.6, W),
                    }), ("mass", 300.0), ("fragility", 0.0), ("lock_tilt", true), ("nograb", true), ("damp", 0.5));
                    break;
                }
            }
            return Gs.SpawnAt("prop", at, rot, d).Eid;
        }

        // ================================================================== the rules' view

        /// <summary>Engine-owned fields in (game.gd reads them live): the bodies (persistent CcBody per player: the rules keep
        /// their own fields on it), the props, the roster, the inputs.</summary>
        void SyncIn()
        {
            R.TeamPlan.Clear();
            foreach (var kv in TeamPlan) R.TeamPlan[kv.Key] = kv.Value;
            R.NetNames.Clear();
            R.NetBots.Clear();
            R.Peers.Clear();
            foreach (var kv in Game.Roster.Players)
            {
                R.NetNames[kv.Key] = kv.Value.Name;
                R.Peers.Add(kv.Key);
                if (kv.Value.Bot)
                    R.NetBots.Add(kv.Key);
            }
            var gone = new List<int>();
            foreach (var kv in R.Bodies)
                if (PlayerOf(kv.Key) == null) gone.Add(kv.Key);
            foreach (int pid in gone) R.Bodies.Remove(pid);
            _before.Clear();
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                if (!R.Bodies.TryGetValue(kv.Key, out var b))
                    R.Bodies[kv.Key] = b = new CcBody { Pid = kv.Key };
                var g = pb.GrabTarget as EntityBase;
                b.PName = pb.PName;
                b.Team = TeamOf(kv.Key);
                b.Pos = pb.Position;
                b.Vel = pb.Velocity;
                b.AngVel = pb.AngularVelocity;
                b.Mass = pb.Mass;
                b.RotY = YawOf(pb.Rotation);
                b.Up = Vec3.Transform(Vec3.UnitY, pb.Rotation);
                b.Aim = pb.Aim;
                b.AimFlat = pb.AimFlat;
                b.Facing = pb.Facing;
                b.Knocked = pb.Knocked;
                b.Grounded = pb.Ground() != null;
                b.Grab = g != null ? (g is PlayerBody gp ? gp.PeerId : g.Eid) : 0;
                b.Vehicle = pb.Vehicle != null;
                _before[kv.Key] = (b.Pos, b.Vel, b.AngVel, b.Mass, b.CollisionMask, b.AnimalShape, b.AxisLockX, b.AxisLockZ, b.FeelOff, b.Up);
            }
            void Prop(CcProp e)
            {
                if (Game.Entities.TryGetValue(e.Eid, out var ent) && ent is EntityBase eb && eb.Valid)
                {
                    e.Pos = eb.Position;
                    e.Vel = eb.Velocity;
                    e.AngVel = eb.AngularVelocity;
                    e.RotY = YawOf(eb.Rotation);
                    e.Mass = eb.Mass;
                }
            }
            foreach (var e in S.Props.Values()) Prop(e);
            foreach (var e in S.Covers) Prop(e);
            S.Lab = Lab;
            S.Phase = Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Post ? "post" : "done";
            S.RoundLeft = RoundLeft;
            S.RoundN = Rounds.RoundN;
            S.LevelSeed = (int)LevelSeed;
            S.Inputs.Clear();
            foreach (var kv in Game.Inputs)
                S.Inputs[kv.Key] = new CcInput { M = kv.Value.Move, B = (int)kv.Value.Held, A = kv.Value.Aim == Vec3.Zero ? (Vec3?)null : kv.Value.Aim,
                    F = _written.TryGetValue(kv.Key, out var w) && w.Equals(kv.Value) };
        }

        /// <summary>What the rules changed back onto the bodies, the filtered inputs, then the calls in order.</summary>
        void ApplyOut(bool inputs = true)
        {
            foreach (var kv in R.Bodies)
            {
                var pb = PlayerOf(kv.Key);
                if (pb == null || !_before.TryGetValue(kv.Key, out var bf))
                    continue;
                var b = kv.Value;
                if (b.AnimalShape != bf.Shape)
                    SetAnimalShape(pb, b.AnimalShape);
                if (b.Pos != bf.Pos)
                    pb.Position = b.Pos;
                if (b.Up != bf.Up && b.Up == Vec3.UnitY)
                    pb.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)b.RotY);
                if (b.Vel != bf.Vel)
                    pb.Velocity = b.Vel;
                if (b.AngVel != bf.AngVel)
                    pb.AngularVelocity = b.AngVel;
                if (Math.Abs(b.Mass - bf.Mass) > 1e-9)
                    pb.Mass = (float)b.Mass;
                if (b.CollisionMask != bf.Mask)
                    pb.SetCollisionMask((uint)b.CollisionMask);
                if (b.AxisLockX != bf.Lx || b.AxisLockZ != bf.Lz)
                    pb.SetTiltLocks(b.AxisLockX, b.AxisLockZ);
                if (b.FeelOff != bf.Feel)
                {
                    if (b.FeelOff) pb.Meta["feel_off"] = new List<object?> { "jump" };
                    else pb.Meta.Remove("feel_off");
                }
                pb.Eliminated = b.Eliminated;
            }
            foreach (var kv in S.Inputs)
            {
                if (!inputs)
                    break;   // (a lab tick: the lab just wrote this tick's raw input; Core filters it next)
                if (!kv.Value.F || !Game.Inputs.TryGetValue(kv.Key, out var f))
                    continue;
                f.Move = kv.Value.M;
                f.Held = (Buttons)kv.Value.B;
                if (kv.Value.A is Vec3 a)
                    f.Aim = a;
                Game.Inputs[kv.Key] = f;
                _written[kv.Key] = f;
            }
            RunCalls();
        }

        /// <summary>game.gd:1325-1357 the capsule swap: ANIMAL_R x ANIMAL_H for an animal, the player's own back for a human.</summary>
        static void SetAnimalShape(PlayerBody pb, bool animal)
        {
            var cap = pb.GetComponent<CapsuleCollider>();
            if (cap == null)
                return;
            cap.radius = animal ? (float)CR.AnimalR : 0.38f;
            cap.height = animal ? (float)CR.AnimalH : (float)PlayerBody.BodyH;
            if (animal)
                pb.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)YawOf(pb.Rotation));   // animals stay on their feet
        }

        EntityBase? Ent(object? eid) => eid != null && Game.Entities.TryGetValue((int)GdVar.Int(eid), out var e) && e is EntityBase eb && eb.Valid ? eb : null;
        static Vec3 V3(object? o) => o is Vec3 v ? v : default;

        /// <summary>c.Ev.Calls in order (the PHASE4 CC done notes' list).</summary>
        void RunCalls()
        {
            var calls = new List<CcCall>(Ev.Calls);
            Ev.Calls.Clear();
            Ev.Said.Clear();
            Ev.Ends.Clear();
            foreach (var c in calls)
            {
                CallsRun++;
                var a = c.Args;
                switch (c.Kind)
                {
                    case "fx":
                        FxAll((string)a[0]!, (object?[])a[1]!);
                        break;
                    case "say":
                        Game.Announce((string)a[0]!, (bool)a[1]!);
                        break;
                    case "end":
                        Rounds.EndRound((List<int>)a[0]!);
                        break;
                    case "respawn":
                        if (PlayerOf((int)GdVar.Int(a[0])) is PlayerBody rp)
                            Respawn(rp, V3(a[1]));
                        break;
                    case "knock":
                        PlayerOf((int)GdVar.Int(a[0]))?.Knock(GdVar.Float(a[1]));
                        break;
                    case "release":
                        PlayerOf((int)GdVar.Int(a[0]))?.Release();
                        break;
                    case "imp":
                        PlayerOf((int)GdVar.Int(a[0]))?.ApplyCentralImpulse(V3(a[1]));
                        break;
                    case "pimp":
                        Ent(a[0])?.ApplyCentralImpulse(V3(a[1]));
                        break;
                    case "pimp_at":
                        if (Ent(a[0]) is EntityBase pe)
                            pe.ApplyImpulseAt(V3(a[1]), pe.Position + V3(a[2]));
                        break;
                    case "force":
                        Ent(a[0])?.ApplyCentralForce(V3(a[1]));
                        break;
                    case "despawn":
                        if (Ent(a[0]) is EntityBase de)
                            Gs.Despawn(de.Eid);
                        break;
                    case "reset_prop":
                        if (Ent(a[0]) is IProp rp2)
                            ResetProp(rp2, V3(a[1]));
                        break;
                    case "gfx":
                        Game.Fx((string)a[0]!, V3(a[1]), GdVar.Float(a[2]));
                        break;
                    case "lay_cover":
                        LayCover();
                        break;
                }
            }
        }

        // ================================================================== sending (game.gd:2180-2209 _tell / _fx_all)

        /// <summary>_fx_all: the host's own handler (if it draws) and every client.</summary>
        void FxAll(string method, object?[] a)
        {
            FxSent++;
            switch (method)
            {
                case "_c_state":
                    Out(CcStateMsg.From((CcSync)a[0]!), Delivery.UnreliableOrdered, 1);
                    break;
                case "_c_rocket":
                    Out(new CcRocketMsg { Id = (int)GdVar.Int(a[0]), Pos = V3(a[1]), Vel = V3(a[2]), Team = (int)GdVar.Int(a[3]), Gold = (bool)a[4]! }, Delivery.Unreliable);
                    break;
                case "_c_boom":
                    Out(new CcBoomMsg { Id = (int)GdVar.Int(a[0]), Pos = V3(a[1]), Kind = (int)GdVar.Int(a[2]) }, Delivery.Unreliable);
                    break;
                case "_c_turn":
                    Out(new CcTurnMsg { Pid = (int)GdVar.Int(a[0]), Kind = (int)GdVar.Int(a[1]), Team = (int)GdVar.Int(a[2]), Why = (string)a[3]! }, Delivery.Reliable);
                    break;
                case "_c_sound":
                    Out(new CcFxMsg { Method = method, Text = (string)a[0]!, A = V3(a[1]), F = (float)GdVar.Float(a[2]) }, Delivery.Unreliable);
                    break;
                case "_c_carrier":
                case "_c_launch":
                    Out(new CcFxMsg { Method = method, Id = (int)GdVar.Int(a[0]), A = V3(a[1]) }, Delivery.Unreliable);
                    break;
                case "_c_cloud":
                    Out(new CcFxMsg { Method = method, A = V3(a[0]), F = (float)GdVar.Float(a[1]) }, Delivery.Unreliable);
                    break;
                case "_c_web":
                    Out(new CcFxMsg { Method = method, Id = (int)GdVar.Int(a[0]), A = V3(a[1]), B = V3(a[2]) }, Delivery.Unreliable);
                    break;
                case "_c_web_end":
                    Out(new CcFxMsg { Method = method, Id = (int)GdVar.Int(a[0]), A = V3(a[1]), Flag = (bool)a[2]! }, Delivery.Unreliable);
                    break;
                case "_c_wave":
                    Out(new CcFxMsg { Method = method, A = V3(a[0]) }, Delivery.Unreliable);
                    break;
            }
        }

        void Out<T>(T m, Delivery d, int channel = 0) where T : INetMessage, new()
        {
            if (!Game.Roster.Dedicated)
                OnClientMsg(m);
            Game.Net.ToSome(p => p != 1, m, d, channel);
        }

        /// <summary>game.gd:2180-2186 _tell: one player's screen.</summary>
        public void Tell(int pid, string text)
        {
            if (pid == 1)
            {
                if (!Game.Roster.Dedicated) Game.Announce(text, false);
            }
            else if (Game.Roster.Players.Has(pid))
                Game.Net.ToPeer(pid, new CcTellMsg { Text = text }, Delivery.Reliable);
        }

        // ================================================================== teams and filler bots (game.gd:480-552)

        public bool SoloLab => CR.SoloLab(Lab);
        /// <summary>(tests) a team's size as the rules count it.</summary>
        public static int TeamIdsOf(CritterCourtMode m, int t) => m.TeamIds(t).Count;

        /// <summary>game.gd:491-510 _balance: filler bots even the teams up to the team goal (BOTS ON; not in the solo labs).</summary>
        public void Balance()
        {
            if (!BotsOn || SoloLab)
                return;
            int perTeam = CR.TeamGoal(Lab);
            for (int k = 0; k < 14; k++)
            {
                int a0 = TeamIds(0).Count, a1 = TeamIds(1).Count;
                int big = a0 > a1 ? 0 : 1, small = 1 - big;
                int ab = big == 0 ? a0 : a1, asm = small == 0 ? a0 : a1;
                if (a0 == a1 && a0 >= perTeam)
                    return;
                if (ab > asm && ab > perTeam)
                {
                    int bot = FillerOn(big);
                    if (bot != 0)
                    {
                        RemoveBot(bot);
                        continue;
                    }
                }
                if (a0 + a1 >= 16)
                    return;
                AddBot(asm < ab ? small : 0);
            }
        }

        int FillerOn(int t)
        {
            foreach (int pid in S.MyBots)
                if (Teams.Get(pid, -1) == t && Game.PlayersByPeer.ContainsKey(pid))
                    return pid;
            return 0;
        }

        /// <summary>game.gd:520-531 _add_bot.</summary>
        public int AddBot(int t)
        {
            int pid = 940;
            while (Game.PlayersByPeer.ContainsKey(pid) || S.MyBots.Contains(pid))
                pid++;
            int k = pid - 940;
            Teams[pid] = t;
            var d = SpawnData(pid);
            var col = Rgba.FromHsv((k * 0.17 + 0.1) % 1.0, 0.55, 0.9);
            var data = new GdDict<string, object?>();
            foreach (var kv in d.Values) data[kv.Key] = kv.Value;
            data["peer"] = (long)pid;
            data["name"] = "Bot " + CR.BotNames[k % CR.BotNames.Length];
            data["color"] = L(col.R, col.G, col.B);
            S.MyBots.Add(pid);
            Gs.SpawnAt("player", RoundSpawn(pid, k) + Vec3.UnitY, Quat.Identity, data);
            Game.Inputs[pid] = new InputFrame { Held = Buttons.Jump, CamOrigin = GdVec.Inf };   // bots are "ready" on the card
            return pid;
        }

        /// <summary>game.gd:534-542 _remove_bot.</summary>
        public void RemoveBot(int pid)
        {
            S.MyBots.Remove(pid);
            Teams.Remove(pid);
            Game.Inputs.Remove(pid);
            S.Ps.Remove(pid);
            if (PlayerOf(pid) is PlayerBody b)
                Gs.Despawn(b.Eid);
        }

        /// <summary>game.gd:545-551 spawn_data: a human who joins while filler bots play takes a bot's team.</summary>
        public override SpawnData SpawnData(int pid)
        {
            if (!Teams.Has(pid) && !S.MyBots.Contains(pid) && Game.Roster.Players.Has(pid))
                foreach (int b in S.MyBots)
                    if (Game.PlayersByPeer.ContainsKey(b))
                    {
                        Teams[pid] = Teams[b];
                        break;
                    }
            return TeamSpawnData(pid);
        }

        /// <summary>game.gd:554-560 on_player_spawned.</summary>
        public override void OnPlayerSpawned(IPlayer p)
        {
            LevelSeedSync.Send(Game, p.PeerId, LevelSeed);
            CR.Ensure(S, p.PeerId);
            if (S.MyBots.Contains(p.PeerId) || Rounds.RoundN == 0)
                return;
            Balance();
            Respawn(p, RoundSpawn(p.PeerId, 0) + new Vec3(0, 0.5f, 0));
        }

        public override Vec3 SpawnPoint(int pid, int idx) => RoundSpawn(pid, idx);
        public override Vec3 RoundSpawn(int pid, int i)
        {
            SyncIn();
            return CR.RoundSpawn(S, R, pid, i, Game.Rng);
        }
        public override Vec3 HomeDir(int team, Vec3 from) => CR.HomeDir(team);

        // ================================================================== rounds (game.gd:609-760)

        public override void ServerStart()
        {
            if (Lab == "critter_rocket" || Lab == "critter_pen" || Lab == "critter_reload" || Lab == "critter_ui" || Lab == "cc_procgen")
                RoundTime = 999.0;
            else if (Lab == "critter_balance")
                RoundTime = 1e6;
            PreNextRound();
            base.ServerStart();
            if (Lab == "cc_procgen")
                LabProcgen();
        }

        /// <summary>game.gd:621-626 _next_round's own part: balance, then the court size from the head count, before anyone
        /// is placed (the machine places everyone before setup_round, so this runs just before it starts a round).</summary>
        void PreNextRound()
        {
            Balance();
            S.SizeI = CR.SizeFor(Players().Count);
            ApplySize(S.SizeI);
        }

        public override void SetupRound(int n)
        {
            SyncIn();
            CR.SetupRound(C, n);
            ApplyOut();
            LabSetupRound(n);
        }

        /// <summary>game.gd:671-707 _lay_cover: the classic cover (seed 0) or procgen's mirrored set for (seed, round, size).</summary>
        void LayCover()
        {
            foreach (var e in CoverProps)
                if (Game.Entities.ContainsKey(e.Eid)) Gs.Despawn(e.Eid);
            CoverProps.Clear();
            S.Covers.Clear();
            CoverItems.Clear();
            if (LevelSeed > 0)
            {
                var gen = CritterCourtProcgen.Generate(LevelSeed, Rounds.RoundN, S.SizeI);
                CoverItems.AddRange(gen.Items);
                CoverTries.Add(gen.Tries);
                for (int k = 0; k < CoverItems.Count; k++)
                {
                    var it = CoverItems[k];
                    var kd = CcCoverKinds.Of(it.K);
                    var e = Gs.SpawnAt("prop", new Vec3((float)it.X, (float)kd.Y, (float)it.Z), Quat.CreateFromAxisAngle(Vec3.UnitY, (float)it.Yaw),
                        P(("name", ""), ("parts", new List<object?> { P(("size", Lv(kd.Size)), ("color", Lc(kd.Color.R, kd.Color.G, kd.Color.B))) }),
                            ("mass", kd.Mass), ("fragility", 0.0), ("cc", (long)k)));
                    AddCover(e, it.K);
                }
                return;
            }
            CoverItems.AddRange(CritterCourtProcgen.Classic(CritterCourtProcgen.Geom(S.SizeI)));
            CoverTries.Add(0);
            var s = CR.SizeOf(S.SizeI);
            float hx = (float)s.Hx, hz = (float)s.Hz, cz = (float)CR.CourtCz(S.SizeI);
            for (int t = 0; t < 2; t++)
            {
                foreach (float k in new[] { -1f, 1f })
                {
                    var hp = new Vec3((float)CR.Side(t) * hx * 0.45f, 0.55f, cz + k * hz * 0.45f);
                    var e = Gs.SpawnAt("prop", hp, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(Math.PI * 0.5)), P(("name", ""),
                        ("parts", new List<object?> { P(("size", L(2.0, 1.0, 0.6)), ("color", Lc(0.25f, 0.52f, 0.22f))) }), ("mass", 45.0), ("fragility", 0.0)));
                    AddCover(e, "bush");
                }
                var cp = new Vec3((float)CR.Side(t) * hx * 0.72f, 0.45f, cz);
                var ch = Gs.SpawnAt("prop", cp, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(CR.Side(t) * Math.PI * 0.5)), P(("name", ""),
                    ("parts", new List<object?> { P(("size", L(0.75, 0.85, 1.4)), ("color", Lc(0.9f, 0.85f, 0.6f))) }), ("mass", 14.0), ("fragility", 0.0)));
                AddCover(ch, "chair");
            }
        }

        void AddCover(IEntity e, string kind)
        {
            var cp = new CcProp { Eid = e.Eid, Kind = kind, Pos = e.Position, Mass = ((EntityBase)e).Mass };
            CoverProps.Add(cp);
            S.Covers.Add(cp);
        }

        // ================================================================== ticks (game.gd:710-760)

        double _botT;

        public override void ServerTick(double dt)
        {
            S.Clock += dt;
            S.Bt += dt;
            _botT += dt;
            if (S.Bt % 0.5 < dt)
                Balance();
            foreach (int pid in S.MyBots)
                if (Game.PlayersByPeer.ContainsKey(pid))
                    Game.Inputs[pid] = BotFrame(pid, S.Bt);
            if (Lab.StartsWith("critter_match", StringComparison.Ordinal))
                Game.Inputs[1] = BotFrame(1, S.Bt);
            if (Phase == RoundPhase.Post && Rounds.PhaseT - dt <= 0.0)
                PreNextRound();
            base.ServerTick(dt);
            if (Phase != RoundPhase.Play)
            {
                SyncIn();
                CR.FilterInputs(C, true);
                ApplyOut();
            }
            _syncT -= dt;
            if (_syncT <= 0.0 || S.Dirty)
            {
                _syncT = 0.1;
                S.Dirty = false;
                CR.Sync(C);
                RunCalls();
            }
            LabServerTick(dt);
            HostPen();   // (what people stand on: at the ticks, on every server; the view may come once a picture)
            if (!Game.Roster.Dedicated && !HostFrames)
                ClientTick(dt);   // (Godot's _process on the host: every tick at --fixed-fps; the labs read it)
        }

        /// <summary>game.gd:734-760 round_tick: the lab's scripted tick (before the filter reads the input), then Core's. The
        /// buzzer goes through Core's end_round here (the machine decremented the clock and checks it after this): a
        /// dead-even round becomes NEXT HIT WINS (the clock is set to OT_T, so the machine's own timeout doesn't fire).</summary>
        public override void RoundTick(double dt)
        {
            LabRoundTick(dt);
            SyncIn();
            CR.RoundTick(C, dt);
            if (Phase == RoundPhase.Play && S.RoundLeft <= 0.0)
            {
                var w = CR.TimeoutWinners(S, R);
                CR.EndRound(C, w);
            }
            if (S.CcOt && S.RoundLeft > RoundLeft)
                RoundLeft = S.RoundLeft;
            ApplyOut();
        }

        public override List<int> TimeoutWinners()
        {
            SyncIn();
            return CR.TimeoutWinners(S, R);
        }

        /// <summary>game.gd:2724 bot_input (Core B6) as an engine input.</summary>
        InputFrame BotFrame(int pid, double t)
        {
            SyncIn();
            var ci = CR.BotInput(C, pid, t);
            if (ci == null)
                return new InputFrame { CamOrigin = GdVec.Inf };
            var f = new InputFrame { Move = ci.M, Raw = ci.M, Held = (Buttons)ci.B, Aim = ci.A ?? Vec3.Zero, CamOrigin = GdVec.Inf };
            return f;
        }

        public override InputFrame? BotInput(int pid, double t) => BotFrame(pid, t);

        public override void OnPlayerFell(IPlayer p)
        {
            SyncIn();
            if (R.Body(p.PeerId) is CcBody b)
                CR.OnPlayerFell(C, b);
            ApplyOut();
        }

        // ================================================================== HUD, results, voice, unstuck

        public override HudData Hud()
        {
            var h = base.Hud();
            if (Rounds.RoundN > 0)
            {
                var ch = CR.Hud(S, R);
                if (ch.Bars != null)
                {
                    var bars = new List<object?>();
                    foreach (var b in ch.Bars)
                        bars.Add(P(("text", b.Text), ("v", b.V), ("c", Lc(b.C.R, b.C.G, b.C.B, b.C.A))));
                    h.Extra["bars"] = bars;
                }
                if (ch.Center != null)
                    h.Center = ch.Center;
            }
            return h;
        }

        public override List<string> RoundLines() => CR.RoundLines();
        public override List<string> ExtraResults() => CR.ExtraResults(C, Scoring, CourtName());
        /// <summary>game.gd:2112-2116 voice_fx: a critter in the pen sounds like its kind; else "" (no super: nobody turns ghost here).</summary>
        public override string VoiceFx(int pid) => CR.VoiceFx(S, pid) ?? "";

        public override Vec3 UnstuckPoint(IPlayer p)
        {
            SyncIn();
            return R.Body(p.PeerId) is CcBody b && CR.UnstuckPoint(C, b) is Vec3 v ? v : RoundSpawn(p.PeerId, 0);
        }

        public override string UnstuckAllowed(IPlayer p)
        {
            SyncIn();
            return R.Body(p.PeerId) is CcBody b ? CR.UnstuckAllowed(C, b) : "";
        }
    }
}
