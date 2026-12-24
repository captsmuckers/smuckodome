using System;
using System.Collections.Generic;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using UnityEngine;
using LB = SmuckoDome.Core.FloorIsLava.LavaBuild;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.FloorIsLava
{
    /// <summary>
    /// Card P4-FIL-16: the server wiring of games/floor_is_lava/game.gd over Core <see cref="LavaRules"/>. One LavaPlayer
    /// per body and one LavaBody per spawned prop mirror the engine; every tick: the engine's fields in (SyncIn), the
    /// round machine (SetupRound / RoundTick call Core), Core's _parkour_sfx / _lurk_tick (post) / _pieces_tick /
    /// the 10 Hz state, then what Core changed back out (SyncOut: positions, velocities, the lurker switch, gravity,
    /// parkour, nograb) and its calls in order (game's, the players', the bodies': sfx, fx, say, spawn, despawn,
    /// respawn, state, lids, end, pk_off, release, imp, force, cforce, torque, shatter).
    /// </summary>
    public sealed partial class FloorIsLavaMode
    {
        public LavaRules R = null!;
        readonly Dictionary<int, LavaPlayer> _lp = new Dictionary<int, LavaPlayer>();
        readonly Dictionary<int, (Vec3 Pos, Vec3 Vel, bool Elim, double Grav, bool Pk, double Slap, bool NoGrab, int Layer)> _before =
            new Dictionary<int, (Vec3, Vec3, bool, double, bool, double, bool, int)>();
        /// <summary>Core eid -> engine prop, and back.</summary>
        readonly Dictionary<int, PropBody> _props = new Dictionary<int, PropBody>();
        readonly Dictionary<int, LavaBody> _bodyOf = new Dictionary<int, LavaBody>();
        readonly Dictionary<int, Vec3> _bodyPos = new Dictionary<int, Vec3>();
        public readonly List<int> MyBots = new List<int>();
        public double Bt;
        public int StatesSent, CallsRun;
        static readonly Dictionary<string, LavaKind> KindByName = new Dictionary<string, LavaKind>();

        void ServerConfigure()
        {
            R = new LavaRules(Tower, this, Game.Rng, Scoring) { Lab = Lab };
            R.Skill = pid => 1.0;
            if (KindByName.Count == 0)
                foreach (var kv in LavaRules.Kinds)
                    KindByName[kv.Value.Name] = kv.Value;
        }

        void ServerLayoutBuilt() { }

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;

        string PhaseName() => Phase switch
        {
            RoundPhase.Countdown => "countdown",
            RoundPhase.Play => "play",
            RoundPhase.Post => "post",
            _ => "done",
        };

        // ================================================================== the mirror

        object? GroundOf(PlayerBody pb, bool feet)
        {
            var mv = pb.Mover;
            if (mv == null)
                return null;
            if (feet)
                return mv.FeetGround(pb.Position) ? LavaPlayer.Static : null;
            if (!mv.Ground(pb.Position, out var hit))
                return null;
            var rb = hit.collider.attachedRigidbody;
            if (rb != null && rb.GetComponent<PropBody>() is PropBody pr && _bodyOf.TryGetValue(pr.Eid, out var lb))
                return lb;
            return LavaPlayer.Static;
        }

        /// <summary>The engine's fields into the rules' mirror (before anything reads them this tick).</summary>
        void SyncIn()
        {
            R.Lab = Lab;
            R.Phase = PhaseName();
            R.RoundN = Rounds.RoundN;
            R.NetPlayers = Game.Roster.Players.Count;
            R.PlayersByPeer.Clear();
            _before.Clear();
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                if (!_lp.TryGetValue(kv.Key, out var lp))
                    _lp[kv.Key] = lp = new LavaPlayer { PeerId = kv.Key, Mass = 60.0 };
                lp.Pname = pb.PName;
                lp.Pos = pb.Position;
                lp.LinearVelocity = pb.Velocity;
                lp.LastV = pb.LastV;
                lp.Eliminated = pb.Eliminated;
                lp.GravityScale = pb.GravityScale;
                lp.Parkour = pb.Parkour;
                lp.HasGrabTarget = pb.GrabTarget != null;
                lp.SlapCd = pb.SlapCooldown;
                lp.AimFlat = pb.AimFlat;
                lp.Facing = pb.Facing;
                lp.Knocked = pb.Knocked;
                lp.NoGrab = pb.Meta.ContainsKey("nograb");
                var mv = pb.Mover;
                lp.AirT = mv?.S.AirT ?? 0.0;
                lp.JumpBuf = mv?.S.JumpBuf ?? 0.0;
                lp.Mantling = mv?.Mantling ?? false;
                lp.Climbing = mv?.Climbing ?? false;
                lp.Mantles = pb.PkStats.Mantles;
                lp.ClimbN = mv?.ClimbNormal() ?? Vec3.Zero;
                lp.Ground = GroundOf(pb, false);
                lp.FeetGround = GroundOf(pb, true);
                lp.Log.Clear();
                R.PlayersByPeer[kv.Key] = lp;
                _before[kv.Key] = (lp.Pos, lp.LinearVelocity, lp.Eliminated, lp.GravityScale, lp.Parkour, lp.SlapCd, lp.NoGrab, lp.CollisionLayer);
                var inp = Game.Inputs.TryGetValue(kv.Key, out var f) ? f : default;
                R.Inputs[kv.Key] = new LavaInput { M = inp.Move, B = (int)inp.Held, A = inp.Aim.LengthSquared() > 0f ? inp.Aim : (Vec3?)null };
            }
            foreach (var b in R.Made)
            {
                if (b.Dead || !_props.TryGetValue(b.Eid, out var pr))
                    continue;
                if (!pr.Valid)
                {
                    b.Dead = true;
                    continue;
                }
                b.Pos = pr.Position;
                var q = pr.Rotation;
                b.BX = Vec3.Transform(Vec3.UnitX, q);
                b.BY = Vec3.Transform(Vec3.UnitY, q);
                b.BZ = Vec3.Transform(Vec3.UnitZ, q);
                b.LinearVelocity = pr.Velocity;
                b.AngularVelocity = pr.AngularVelocity;
                b.LastV = pr.LastV;
                b.Health = pr.Health;
                b.Log.Clear();
                _bodyPos[b.Eid] = b.Pos;
            }
        }

        /// <summary>The inputs again (after the labs wrote their bots').</summary>
        void SyncInputs()
        {
            foreach (var pid in R.PlayersByPeer.Keys())
            {
                var inp = Game.Inputs.TryGetValue(pid, out var f) ? f : default;
                R.Inputs[pid] = new LavaInput { M = inp.Move, B = (int)inp.Held, A = inp.Aim.LengthSquared() > 0f ? inp.Aim : (Vec3?)null };
            }
        }

        /// <summary>What the rules changed, back onto the engine, then their calls in order.</summary>
        void SyncOut()
        {
            foreach (var kv in R.PlayersByPeer)
            {
                var lp = kv.Value;
                var pb = PlayerOf(kv.Key);
                if (pb == null)
                    continue;
                if (!_before.TryGetValue(kv.Key, out var bf))
                    continue;
                // (only what the rules changed: a lab may have moved the engine body itself this tick)
                if (lp.Pos != bf.Pos)
                    pb.Position = lp.Pos;
                if (lp.LinearVelocity != bf.Vel)
                    pb.Velocity = lp.LinearVelocity;
                if (lp.Eliminated != bf.Elim)
                    pb.Eliminated = lp.Eliminated;
                if (lp.GravityScale != bf.Grav)
                    pb.GravityScale = lp.GravityScale;
                if (lp.Parkour != bf.Pk)
                    pb.Parkour = lp.Parkour;
                if (lp.SlapCd != bf.Slap)
                    pb.SlapCooldown = lp.SlapCd;
                if (lp.CollisionLayer != bf.Layer)
                    pb.gameObject.layer = lp.CollisionLayer == LavaRules.LurkLayer ? KinematicMover.LurkLayer : 0;
                if (lp.NoGrab != bf.NoGrab)
                {
                    if (lp.NoGrab)
                        pb.Meta["nograb"] = true;
                    else
                        pb.Meta.Remove("nograb");
                }
            }
            foreach (var b in R.Made)
            {
                if (!_props.TryGetValue(b.Eid, out var pr) || !pr.Valid)
                    continue;
                if (pr.Freeze != b.Frozen)
                    pr.Freeze = b.Frozen;
                if (_bodyPos.TryGetValue(b.Eid, out var p0) && b.Pos != p0)
                    pr.Position = b.Pos;   // (a sinker going under: moved by the rules)
                pr.Health = b.Health;
                pr.State = b.State;
            }
            Drain(R.Log);
            foreach (var c in R.EnLog)
                if (c.Kind == "en_open")
                    Enemies.FloorOpened(Convert.ToInt32(c.Args[0]));   // (game.gd:1784 enemies.floor_opened(f))
            R.EnLog.Clear();
            foreach (var lp in R.PlayersByPeer.Values())
                Drain(lp.Log);
            foreach (var b in R.Made)
                Drain(b.Log);
        }

        static Vec3 V(object? o) => o is Vec3 v ? v : Vec3.Zero;

        void Drain(List<LavaCall> log)
        {
            for (int i = 0; i < log.Count; i++)
            {
                var c = log[i];
                var a = c.Args;
                CallsRun++;
                switch (c.Kind)
                {
                    case "sfx": SfxOut((string)a[0]!, V(a[1]), (double)a[2]!, (double)a[3]!); break;
                    case "fx": Game.Fx((string)a[0]!, V(a[1]), (double)a[2]!); break;
                    case "say": Game.Announce((string)a[0]!, (bool)a[1]!); break;
                    case "despawn":
                    {
                        int eid = (int)a[0]!;
                        if (_props.TryGetValue(eid, out var pr))
                        {
                            if (pr.Valid)
                                Game.Despawn(pr.Eid);
                            _bodyOf.Remove(pr.Eid);
                            _props.Remove(eid);
                        }
                        break;
                    }
                    case "spawn": SpawnBody((int)a[0]!, (string)a[1]!, V(a[2]), a[3] is double y ? y : 0.0, V(a[4])); break;
                    case "respawn":
                        if (PlayerOf((int)a[0]!) is PlayerBody rp)
                        {
                            rp.ResetMotion(V(a[1]));
                            rp.Position = V(a[1]);
                        }
                        break;
                    case "state": SendLavaState(); break;
                    case "lids": Builder?.ApplyLids(R.Lk); break;
                    case "end":
                        if (Phase == RoundPhase.Play)
                            Rounds.EndRound(new List<int>((List<int>)a[0]!));
                        break;
                    case "pk_off": PlayerOf((int)a[0]!)?.Mover?.ParkourOff(); break;
                    case "release": PlayerOf((int)a[0]!)?.Release(); break;
                    case "imp":
                        if (PlayerOf((int)a[0]!) is PlayerBody ip)
                            ip.Velocity = ip.Velocity + V(a[1]) / 60f;
                        break;
                    case "force":
                        if (_props.TryGetValue((int)a[0]!, out var fp) && fp.Valid)
                            fp.ApplyForceAt(V(a[1]), fp.Position + V(a[2]));
                        break;
                    case "cforce":
                        if (_props.TryGetValue((int)a[0]!, out var cp) && cp.Valid)
                            cp.ApplyCentralForce(V(a[1]));
                        break;
                    case "torque":
                        if (_props.TryGetValue((int)a[0]!, out var tp) && tp.Valid)
                            { var tv = V(a[1]); var trb = tp.GetComponent<Rigidbody>(); if (trb != null && !trb.isKinematic) trb.AddTorque(new Vector3(-tv.X, -tv.Y, tv.Z), ForceMode.Impulse); }
                        break;
                    case "shatter":
                        if (_props.TryGetValue((int)a[0]!, out var sp) && sp.Valid)
                        {
                            Game.Despawn(sp.Eid);
                            _bodyOf.Remove(sp.Eid);
                            _props.Remove((int)a[0]!);
                        }
                        break;
                }
            }
            log.Clear();
        }

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }

        /// <summary>game.gd:1645-1680 _spawn_piece (a furniture prop: its kind's box) or 2354 lurker_splash's blob (name "").</summary>
        void SpawnBody(int coreEid, string name, Vec3 pos, double yaw, Vec3 vel)
        {
            GdDict<string, object?> d;
            if (name == "")
                d = P(("name", ""), ("parts", new List<object?> { P(("shape", "sphere"), ("radius", 0.2), ("color", L(1.0, 0.45, 0.08))) }),
                    ("mass", 3.0), ("fragility", 0.0), ("splat", true), ("splat_fx", "fire"), ("life", 3.0), ("nograb", true),
                    ("vel", L(vel.X, vel.Y, vel.Z)), ("bounce", 0.0));
            else
            {
                var k = KindByName.TryGetValue(name, out var kk) ? kk : null;
                var s = k?.Size ?? new Vec3(0.6f, 0.5f, 0.6f);
                var col = k?.Color ?? LB.Wood;
                d = P(("name", name), ("parts", new List<object?> { P(("size", L(s.X, s.Y, s.Z)), ("color", L(col.R, col.G, col.B))) }),
                    ("mass", k?.Mass ?? 10.0), ("fragility", 0.0), ("friction", 0.9), ("damp", 0.1), ("adamp", 0.6), ("bounce", 0.0), ("look", name));
                if (k != null && !k.Grab)
                    d["nograb"] = true;
                if (k != null && k.Sink)
                    d["frozen"] = true;
            }
            var e = Gs.SpawnAt("prop", pos, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)yaw), d);
            if (!(e is PropBody pr))
                return;
            _props[coreEid] = pr;
            foreach (var b in R.Made)
                if (b.Eid == coreEid)
                {
                    _bodyOf[pr.Eid] = b;
                    if (name == "")
                        pr.Meta["lurker"] = (long)b.Lurker;
                    break;
                }
        }

        LavaStateMsg ServerState()
        {
            var d = _stateMsg;
            d.Y = Math.Round(R.LavaY * 100.0) / 100.0;
            d.Lk = new List<int>(R.Lk);
            d.F = R.Fire.Keys();
            d.O = R.Toast.Keys();
            d.Sw = R.SwapUsed.Keys();
            d.P = R.Phase == "play";
            return d;
        }
        readonly LavaStateMsg _stateMsg = new LavaStateMsg();

        /// <summary>game.gd:2597-2611 _send_state + _fx_all (everyone watching).</summary>
        void SendLavaState()
        {
            var d = ServerState();
            StatesSent++;
            foreach (int pid in Game.Net.Audience)
                if (pid != 1)
                    Game.Net.ToPeer(pid, d, Delivery.Unreliable);
        }

        // ================================================================== the round machine's hooks

        /// <summary>game.gd:1682-1700 server_tick.</summary>
        public override void ServerTick(double dt)
        {
            Bt += dt;
            R.Bt = Bt;
            SyncIn();
            bool labIn = LabBotInputs();
            if (DriveFillers())
            {
                SyncIn();   // (a new filler's mirror)
                labIn = true;
            }
            if (labIn)
                SyncInputs();
            base.ServerTick(dt);
            R.Phase = PhaseName();
            R.ParkourSfx(dt);
            if (R.Phase == "post")
                R.LurkTick(dt);
            R.PiecesTick(dt);
            R.SendT -= dt;
            if (R.SendT <= 0.0)
                R.SendState();
            SyncOut();
            Enemies.Tick(dt);   // (game.gd:1691: every server tick, every phase)
            LabAfterTick(dt);
        }

        public override void SetupRound(int n)
        {
            R.Phase = PhaseName();
            R.RoundN = n;
            LabSetupBots(n);
            R.SetupRound(n);
            Enemies.Reset(LevelFor(Lab, Setting("enemies")));   // (game.gd:1561)
            foreach (var lp in R.PlayersByPeer.Values())
                lp.Parkour = Lab != "lava_moves";
            LabSetupRound(n);
            SyncOut();
        }

        public override void RoundTick(double dt)
        {
            R.Phase = "play";
            if (LabRoundTick(dt))
                return;
            R.RoundTick(dt);
        }

        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(pid, i);
        public override Vec3 SpawnPoint(int pid, int idx) => R.RoundSpawn(pid, idx);
        public override List<int> TimeoutWinners() => R.TimeoutWinners();
        public override List<int> AliveIds() => R != null ? R.AliveIds() : base.AliveIds();

        public override void OnPlayerSpawned(IPlayer p)
        {
            int pid = p.PeerId;
            LevelSeedSync.Send(Game, pid, TowerSeed);   // late joiners build the same tower (a second copy is ignored)
            if (p is PlayerBody pb)
                pb.Parkour = Lab != "lava_moves";
            if (Rounds.RoundN > 0 && Phase == RoundPhase.Play && Lab != "lava_jump_net" && Lab != "lava_pk_net")
            {
                SyncIn();
                if (_lp.TryGetValue(pid, out var lp))
                {
                    R.Toast[pid] = true;
                    R.ToLurker(lp, lp.Pos);
                }
                SyncOut();
            }
        }

        public override void OnPlayerFell(IPlayer p)
        {
            SyncIn();
            if (_lp.TryGetValue(p.PeerId, out var lp))
                R.OnPlayerFell(lp);
            SyncOut();
        }

        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (b is IPlayer bp && _lp.TryGetValue(a.PeerId, out var la) && _lp.TryGetValue(bp.PeerId, out var lb))
                R.OnSlap(la, lb);
        }

        public override void OnSplat(IProp prop, IEntity body)
        {
            if (!(prop is PropBody pr) || !_bodyOf.TryGetValue(pr.Eid, out var lbody))
                return;
            lbody.LastV = pr.LastV;
            R.OnSplat(lbody, body is IPlayer bp && _lp.TryGetValue(bp.PeerId, out var lp) ? lp : null);
        }

        public override InputFrame? BotInput(int pid, double t)
        {
            var li = R?.BotInput(pid, t);
            if (li == null)
                return null;
            return new InputFrame { Move = li.M, Held = (Buttons)li.B, Aim = li.A ?? Vec3.Zero, CamOrigin = GdVec.Inf };
        }

        /// <summary>game.gd:2509-2515 hud: no ROUND line.</summary>
        public override HudData Hud()
        {
            var h = base.Hud();
            if (h.Lines.Count > 0 && h.Lines[0].StartsWith("ROUND", StringComparison.Ordinal))
                h.Lines.RemoveAt(0);
            return h;
        }

        public override List<string> RoundLines() => R != null ? R.RoundLines() : new List<string>();
        public override List<string> ExtraResults() => R.ExtraResults();
        public override string ResultsUnit() => LavaRules.ResultsUnit();
        public override GdDict<int, double> ResultsRank()
        {
            var o = new GdDict<int, double>();
            foreach (var kv in R.ResultsRank())
                o[kv.Key] = kv.Value;
            return o;
        }
        public override string VoiceFx(int pid)
        {
            string v = R != null ? R.VoiceFx(pid) : "";
            return v != "" ? v : base.VoiceFx(pid);   // (game.gd:2504 super: round_mode.gd, then mode.gd)
        }
        public override Vec3 UnstuckPoint(IPlayer p) => _lp.TryGetValue(p.PeerId, out var lp) ? R.UnstuckPoint(lp) : p.Position;
        public override string UnstuckAllowed(IPlayer p) => _lp.TryGetValue(p.PeerId, out var lp) ? R.UnstuckAllowed(lp) : "";
    }
}
