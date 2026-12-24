using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Paintball;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using R = SmuckoDome.Core.Paintball.PaintballRules;
using P = SmuckoDome.Core.Paintball.PaintballProblems;
using Codec = SmuckoDome.Core.Paintball.PaintballCodec;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Paintball
{
    /// <summary>
    /// paintball.gd's server wiring (cards P4-PB-09, PB-14) over Core <see cref="PaintballRules"/> (round machine, player
    /// tick, damage), <see cref="PaintballProblems"/> and <see cref="PaintballCodec"/>. Before a Core call the bodies and
    /// loose entities are copied in (SyncIn: game.players_by_peer / game.entities order); Core's writes to a body go back
    /// only where Core changed them (so an engine hook's own writes in the same tick stay), and its call log runs in order
    /// (FlushOut) before any engine hook does its own work, so impulses, says and despawns keep Godot's order.
    /// Engine parts here: server_start 389-409, _respawn_hedges 412-424, _fill_teams 478-514, pickups 1199-1245,
    /// balloons 1276-1333, trampolines 789-817, the mode hooks 1824-1858.
    /// </summary>
    public sealed partial class PaintballMode : IPbRoundHooks, IPbProblemHooks
    {
        /// <summary>What SyncIn read from a body (Core's writes are the fields that differ afterwards).</summary>
        sealed class Snap
        {
            public int ButtonMask, Team;
            public bool FaceAim, Eliminated;
            public Vec3 Facing, LastV, AngVel;
            public string Mods = "";
        }

        readonly Dictionary<int, PbBody> _bodies = new Dictionary<int, PbBody>();
        readonly Dictionary<int, Snap> _snap = new Dictionary<int, Snap>();
        /// <summary>The props Core spawned (bolt rings, crates), by their real eid.</summary>
        readonly Dictionary<int, PbProp> _coreProps = new Dictionary<int, PbProp>();
        readonly Dictionary<int, PbProp> _props = new Dictionary<int, PbProp>();
        /// <summary>This tick's tracers (paintball.gd:101 _tr), sent once per tick.</summary>
        readonly List<byte> _tr = new List<byte>();

        public readonly List<EntityBase?> Hedges = new List<EntityBase?>();
        public readonly List<EntityBase> Balloons = new List<EntityBase>();
        public readonly List<PlayerBody> FillBots = new List<PlayerBody>();
        public readonly Dictionary<int, PbBots.Mem> BotMem = new Dictionary<int, PbBots.Mem>();
        readonly Dictionary<int, double> _balCd = new Dictionary<int, double>();
        readonly Dictionary<int, EntityBase> _balHeld = new Dictionary<int, EntityBase>();
        readonly double[] _balT = { 0.0, 0.0 };
        readonly Dictionary<int, double[]> _bounce = new Dictionary<int, double[]>();
        public int TrampBounces, BalloonSplats, BigHeadHits;
        bool _inCore;

        public PlayerBody? PlayerOf(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && pb.Valid ? pb : null;
        public EntityBase? EntOf(int eid) => Game.Entities.TryGetValue(eid, out var e) && e is EntityBase eb && eb.Valid ? eb : null;

        public List<PlayerBody> Players()
        {
            var o = new List<PlayerBody>();
            foreach (var kv in Game.PlayersByPeer)
                if (kv.Value is PlayerBody pb && pb.Valid) o.Add(pb);
            return o;
        }

        public bool IsOut(int pid) => S.Out.Get(pid, false);
        public PbPlayer Ps(int pid) => R.Ps(S, pid);
        public double Clock => S.Clock;

        static string ModsKey(GdDict<string, double> m)
        {
            if (m.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var kv in m) sb.Append(kv.Key).Append('=').Append(kv.Value.ToString("R")).Append(';');
            return sb.ToString();
        }

        // ================================================================== the rules' view

        /// <summary>The bodies and loose entities as the rules see them (game.players_by_peer, game.entities).</summary>
        public void SyncIn()
        {
            S.Lab = Lab;
            S.Teams.Clear();
            foreach (var kv in Teams) S.Teams[kv.Key] = kv.Value;
            S.TeamPlan.Clear();
            foreach (var kv in TeamPlan) S.TeamPlan[kv.Key] = kv.Value;
            S.RoundsSetting = Setting("rounds") is object rs ? (int)GdVar.Int(rs) : 3;
            S.RoundTimeSetting = Setting("round_time") is object rts ? (int)GdVar.Int(rts) : 0;
            S.Peers.Clear();
            S.BotClients.Clear();
            foreach (var kv in Game.Roster.Players)
            {
                if (!Game.Roster.IsBot(kv.Key)) S.Peers.Add(kv.Key);   // (Net.is_peer: a real endpoint)
                if (kv.Value.Bot) S.BotClients.Add(kv.Key);           // (Net.is_bot: a --bot client)
            }
            S.Bodies.Clear();
            S.Entities.Clear();
            _snap.Clear();
            foreach (var kv in Game.Entities)
            {
                if (!(kv.Value is EntityBase e) || !e.Valid)
                    continue;
                if (e is PlayerBody p)
                {
                    if (!_bodies.TryGetValue(p.PeerId, out var b))
                        _bodies[p.PeerId] = b = new PbBody { Pid = p.PeerId };
                    b.Eid = p.Eid;
                    b.PName = p.PName;
                    b.Team = p.Team;
                    b.Pos = p.Position;
                    b.Vel = p.Velocity;
                    b.Mass = p.Mass;
                    b.AimFlat = p.AimFlat;
                    b.Aim = p.Aim;
                    b.Facing = p.Facing;
                    b.Up = p.Up;
                    b.Knocked = p.Knocked;
                    b.InVehicle = p.Vehicle != null;
                    b.HasCam = p.HasCam;
                    b.Eliminated = p.Eliminated;
                    b.Mods = new GdDict<string, double>();
                    foreach (var m in p.Mods) b.Mods[m.Key] = m.Value;
                    b.ButtonMask = p.ButtonMask;
                    b.FaceAim = p.FaceAim;
                    b.LastV = p.LastV;
                    b.AngVel = p.AngularVelocity;
                    b.Freeze = false;
                    b.Dead = false;
                    _snap[p.PeerId] = new Snap
                    {
                        ButtonMask = b.ButtonMask, Team = b.Team, FaceAim = b.FaceAim, Eliminated = b.Eliminated, Facing = b.Facing,
                        LastV = b.LastV, AngVel = b.AngVel, Mods = ModsKey(b.Mods),
                    };
                    S.Bodies[p.PeerId] = b;
                    S.Entities[p.Eid] = b;
                    continue;
                }
                if (!_coreProps.TryGetValue(e.Eid, out var pr))
                {
                    if (!_props.TryGetValue(e.Eid, out pr))
                        _props[e.Eid] = pr = new PbProp { Eid = e.Eid };
                }
                pr.Pos = e.Position;
                pr.Vel = e.Velocity;
                pr.Mass = e.Mass;
                pr.Freeze = e.Freeze;
                pr.Dead = false;
                S.Entities[e.Eid] = pr;
            }
            // (game.players_by_peer order: the roster's join order, which the rules' players() walk)
            var ordered = new GdDict<int, PbBody>();
            foreach (var kv in Game.PlayersByPeer)
                if (S.Bodies.Has(kv.Key)) ordered[kv.Key] = S.Bodies[kv.Key];
            S.Bodies = ordered;
            S.TimeLeft = -1.0;
        }

        /// <summary>Core's writes to the bodies (only the fields it changed), then its call log in order.</summary>
        public void FlushOut()
        {
            foreach (var kv in S.Bodies)
            {
                var b = kv.Value;
                var p = PlayerOf(kv.Key);
                if (p == null || !_snap.TryGetValue(kv.Key, out var sn))
                    continue;
                if (b.ButtonMask != sn.ButtonMask) { p.ButtonMask = b.ButtonMask; sn.ButtonMask = b.ButtonMask; }
                if (b.Team != sn.Team) { p.Team = b.Team; sn.Team = b.Team; }
                if (b.FaceAim != sn.FaceAim) { p.FaceAim = b.FaceAim; sn.FaceAim = b.FaceAim; }
                if (b.Eliminated != sn.Eliminated) { p.Eliminated = b.Eliminated; sn.Eliminated = b.Eliminated; }
                if (b.Facing != sn.Facing) { p.Facing = b.Facing; sn.Facing = b.Facing; }
                if (b.LastV != sn.LastV) { p.LastV = b.LastV; sn.LastV = b.LastV; }
                if (b.AngVel != sn.AngVel) { p.AngularVelocity += b.AngVel - sn.AngVel; sn.AngVel = b.AngVel; }
                string mk = ModsKey(b.Mods);
                if (mk != sn.Mods)
                {
                    p.Mods.Clear();
                    foreach (var m in b.Mods) p.Mods[m.Key] = m.Value;
                    sn.Mods = mk;
                }
            }
            RunLog();
        }

        /// <summary>The rules' engine calls, in order (PbCall kinds; see PaintballTypes.cs).</summary>
        void RunLog()
        {
            var log = S.Log;
            for (int i = 0; i < log.Count; i++)
            {
                var c = log[i];
                var a = c.Args;
                switch (c.Kind)
                {
                    case "say":
                        Game.Announce((string)a[0]!, a.Length > 1 && a[1] is bool bg && bg);
                        break;
                    case "fx":
                        Fx((string)a[0]!, (Vec3)a[1]!, Convert.ToDouble(a[2]));
                        break;
                    case "imp":
                        PlayerOf(Convert.ToInt32(a[0]))?.ApplyCentralImpulse((Vec3)a[1]!);
                        break;
                    case "force":
                        PlayerOf(Convert.ToInt32(a[0]))?.ApplyCentralForce((Vec3)a[1]!);
                        break;
                    case "knock":
                        PlayerOf(Convert.ToInt32(a[0]))?.Knock(Convert.ToDouble(a[1]));
                        break;
                    case "respawn":
                    {
                        var p = PlayerOf(Convert.ToInt32(a[0]));
                        if (p != null)
                            Respawn(p, (Vec3)a[1]!);
                        break;
                    }
                    case "eimp":
                        EntOf(Convert.ToInt32(a[0]))?.ApplyCentralImpulse((Vec3)a[1]!);
                        break;
                    case "eforce":
                        EntOf(Convert.ToInt32(a[0]))?.ApplyCentralForce((Vec3)a[1]!);
                        break;
                    case "spawn":
                        SpawnCoreProp(Convert.ToInt32(a[2]), (Vec3)a[1]!);
                        break;
                    case "despawn":
                    {
                        int eid = Convert.ToInt32(a[0]);
                        _coreProps.Remove(eid);
                        if (EntOf(eid) != null)
                            Game.Despawn(eid);
                        break;
                    }
                    case "all":
                        SendAll((string)a[0]!, (object?[])a[1]!);
                        break;
                    case "to":
                        SendTo(Convert.ToInt32(a[0]), (string)a[1]!, (object?[])a[2]!);
                        break;
                }
            }
            log.Clear();
        }

        /// <summary>A storm ring (paintball.gd:1705) or a supply crate (1795-1799) Core spawned: the real prop, and the
        /// rules' record re-keyed to its eid.</summary>
        void SpawnCoreProp(int coreEid, Vec3 at)
        {
            if (!S.Entities.Has(coreEid) || !(S.Entities[coreEid] is PbProp pr))
                return;
            GdDict<string, object?> d;
            if (pr.Crate != "")
                d = new GdDict<string, object?>
                {
                    ["size"] = L(0.8, 0.8, 0.8), ["color"] = Col(R.CrateColors[pr.Crate]), ["mass"] = 8.0, ["fragility"] = 0.0, ["nograb"] = true,
                    ["damp"] = 2.5, ["label_h"] = 1.0, ["status"] = new List<object?> { R.CrateNames[pr.Crate] },
                };
            else
                d = new GdDict<string, object?>
                {
                    ["parts"] = new List<object?> { PartCyl(R.BoltR, 0.04, new Rgba(1, 0.95f, 0.3f, 0.45f), nocol: true) },
                    ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0,
                };
            var e = (EntityBase)Gs.SpawnAt("prop", at, Quat.Identity, d);
            if (pr.Crate != "")
                e.Meta["crate"] = pr.Crate;
            S.Entities.Remove(coreEid);
            pr.Eid = e.Eid;
            S.Entities[e.Eid] = pr;
            _coreProps[e.Eid] = pr;
        }

        // ---- spawn-data helpers (Godot vectors / colours as lists, prop.gd's keys)

        public static List<object?> L(double x, double y, double z) => new List<object?> { x, y, z };
        public static List<object?> L(Vec3 v) => new List<object?> { (double)v.X, (double)v.Y, (double)v.Z };
        public static List<object?> Col(Rgba c) => new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A };

        public static GdDict<string, object?> PartBox(Vec3 size, Rgba c, Vec3 off = default, bool nocol = false, Vec3 rot = default)
        {
            var d = new GdDict<string, object?> { ["size"] = L(size), ["color"] = Col(c) };
            if (off != Vec3.Zero) d["offset"] = L(off);
            if (rot != Vec3.Zero) d["rot"] = L(rot);
            if (nocol) d["nocol"] = true;
            return d;
        }

        public static GdDict<string, object?> PartCyl(double r, double h, Rgba c, Vec3 off = default, bool nocol = false, Vec3 rot = default)
        {
            var d = new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = r, ["height"] = h, ["color"] = Col(c) };
            if (off != Vec3.Zero) d["offset"] = L(off);
            if (rot != Vec3.Zero) d["rot"] = L(rot);
            if (nocol) d["nocol"] = true;
            return d;
        }

        public static GdDict<string, object?> PartSphere(double r, Rgba c, Vec3 off = default, bool nocol = false)
        {
            var d = new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = r, ["color"] = Col(c) };
            if (off != Vec3.Zero) d["offset"] = L(off);
            if (nocol) d["nocol"] = true;
            return d;
        }

        public void Fx(string kind, Vec3 pos, double size = 1.0)
        {
            Game.Fx(kind, pos, size);
            FxLog?.Invoke(kind, pos);
        }

        /// <summary>(labs) every fx the server plays.</summary>
        public Action<string, Vec3>? FxLog;

        // ================================================================== server start / tick

        /// <summary>paintball.gd:389-409 server_start.</summary>
        public override void ServerStart()
        {
            var order = new List<string>(R.Problems);
            Shuffle(order);
            if (Lab.StartsWith("paintball", StringComparison.Ordinal))
            {
                order = new List<string>(R.Problems);   // lab runs every problem in a fixed order
                if (Lab == "paintball_bighead")
                    order = new List<string> { "supply", "sprinklers", "dog", "storm" };
                if (Lab == "paintball_dog")
                    order = new List<string> { "dog", "dog", "dog", "dog" };
            }
            if (ProblemsOverride != null)
                order = new List<string>(ProblemsOverride);
            order = order.FindAll(pr => R.MapSupports(S.Map!, pr));
            if (order.Count == 0)
                order = new List<string> { "supply" };
            S.ProblemOrder = order;
            RespawnHedges();
            Map!.Props(new MapHost(this));
            foreach (var pos in S.Map!.Jugs)
                S.Pickups.Add(new PbPickup { Kind = "jug", Pos = pos });
            foreach (var wp in S.Map.Weapons)
                S.Pickups.Add(new PbPickup { Kind = wp.Kind, Pos = wp.Pos });
        }

        /// <summary>Godot --pb-problems=... (testing: force the rotation).</summary>
        public static string[]? ProblemsOverride;

        /// <summary>Array.shuffle (global rng: Fisher-Yates from the back, Godot's order).</summary>
        void Shuffle<T>(List<T> a)
        {
            for (int i = a.Count - 1; i >= 1; i--)
            {
                int j = (int)(Game.Rng.Randi() % (uint)(i + 1));
                (a[i], a[j]) = (a[j], a[i]);
            }
        }

        /// <summary>paintball.gd:556-641 server_tick (Core's round machine; the lab and the filler bots run in its first
        /// engine hook, after the clock moves, as Godot's order has them).</summary>
        public override void ServerTick(double dt)
        {
            Rtt.ServerTick();
            _preDone = false;
            _dt = dt;
            SyncIn();
            _inCore = true;
            if (Quiet())
                QuietTick(dt);
            else
                R.ServerTick(S, dt, Game.Rng, this);
            _inCore = false;
            FlushOut();
            HostViewTick(dt);
        }

        /// <summary>paintball.gd:556-586 with PbLab.quiet() true (mechanic labs: no problems, no round end): Core's
        /// ServerTick up to that return (Core has no hook for it).</summary>
        void QuietTick(double dt)
        {
            IPbRoundHooks h = this;
            S.Clock += dt;
            R.RecordHistory(S);
            h.TickBalloons(dt);
            h.TickPickups(dt);
            h.TickPlayers(dt);
            h.TickTramps();
            h.FlushTracers();
            S.SyncT -= dt;
            if (S.SyncT <= 0.0)
            {
                S.SyncT = 0.1;
                h.Sync();
            }
            if (S.Pause > 0.0)
            {
                S.Pause -= dt;
                if (S.Pause <= 0.0 && S.Winner < 0)
                    R.StartRound(S, Game.Rng, h);
                return;
            }
            if (S.Winner >= 0)
                return;
            S.RoundT += dt;
            for (int t = 0; t < 2; t++)
                if (S.HeadT[t] > 0.0)
                    S.HeadT[t] = Math.Max(0.0, S.HeadT[t] - dt);
        }

        bool _preDone;
        double _dt;

        /// <summary>paintball.gd:559-562 PbLab.tick + the filler bots' think, then the world buttons see the new inputs
        /// (_tick_players' _wbtn.filter).</summary>
        void PreTick()
        {
            if (_preDone)
                return;
            _preDone = true;
            LabTick(_dt);
            foreach (var b in FillBots)
                if (b.Valid)
                    Game.Inputs[b.PeerId] = PbBots.Think(this, b, _dt);
            Gs.Buttons?.Filter(Game.Inputs);   // (the holds themselves run in GameSession's button tick, next tick)
        }

        // ================================================================== IPbRoundHooks

        void IPbRoundHooks.FillTeams() { FlushOut(); FillTeams(); SyncIn(); }
        void IPbRoundHooks.RespawnHedges() { FlushOut(); RespawnHedges(); SyncIn(); }

        void IPbRoundHooks.StopProblems()
        {
            P.StopProblems(S);
            FlushOut();
            StopEngineProblems();
        }

        void IPbRoundHooks.BeginProblem(string pr)
        {
            P.BeginProblem(S, pr, this);
            FlushOut();
            if (pr == "storm")
                SetGroundFriction(S.Map!.GroundSlippery ? 0.15 : 1.0);
        }

        void IPbRoundHooks.TickProblem(string pr, double dt) => P.TickProblem(S, pr, dt, Game.Rng, this);

        void IPbRoundHooks.TickPlayers(double dt)
        {
            var g = Game.Rng;
            R.TickPlayers(S, dt, pid => Game.Inputs.TryGetValue(pid, out var inp) ? ((int)inp.Held, inp.Move) : (0, Vec2.Zero), g, this,
                pid => (Game as GameSession)?.InputQueueOf(pid)?.Stale ?? 0);
        }

        void IPbRoundHooks.TickBalloons(double dt)
        {
            PreTick();
            FlushOut();
            TickBalloons(dt);
        }

        void IPbRoundHooks.TickPickups(double dt) { FlushOut(); TickPickups(dt); }
        void IPbRoundHooks.TickTramps() { FlushOut(); TickTramps(); }
        void IPbRoundHooks.FlushTracers() => Codec.FlushTracers(S, _tr);
        void IPbRoundHooks.Sync() => Codec.Sync(S);

        // ================================================================== hedges, filler bots

        /// <summary>paintball.gd:412-424 _respawn_hedges: the hedges the mower ate come back (frozen props).</summary>
        void RespawnHedges()
        {
            var hs = S.Map!.Hedges;
            while (Hedges.Count < hs.Count) Hedges.Add(null);
            for (int i = 0; i < hs.Count; i++)
            {
                var h = Hedges[i];
                if (h != null && h.Valid)
                    continue;
                Vec3 c = hs[i].Centre, sz = hs[i].Size;
                var top = new Vec3(sz.X + 0.1f, 0.25f, sz.Z + 0.1f);
                var d = new GdDict<string, object?>
                {
                    ["parts"] = new List<object?>
                    {
                        PartBox(sz, new Rgba(0.16f, 0.4f, 0.17f)),
                        PartBox(top, new Rgba(0.24f, 0.52f, 0.22f), new Vec3(0, sz.Y * 0.5f - 0.05f, 0), nocol: true),
                        PartBox(new Vec3(sz.X * 0.6f, 0.2f, sz.Z + 0.12f), new Rgba(0.2f, 0.47f, 0.2f), new Vec3(sz.X * 0.1f, -0.1f, 0), nocol: true),
                    },
                    ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0, ["mass"] = 200.0,
                    // map pass 1: the cover is a kit piece fitted to the hedge's box (a sandbag wall on the grass maps, a concrete
                    // barrier on the hard ones); clients without the pack draw the hedge
                    ["model"] = MapId == "backyard" || MapId == "park" ? "kit/barrier_c" : "kit/jersey_barrier", ["model_stretch"] = true,
                };
                Hedges[i] = (EntityBase)Gs.SpawnAt("prop", c + new Vec3(0, sz.Y * 0.5f, 0), Quat.Identity, d);
            }
        }

        static readonly string[] FillNames = { "Gary Next Door", "Mrs. Henderson", "Coach Dave", "Little Timmy" };

        bool BotsOn() => !(Setting("bots") is bool on) || on;

        /// <summary>paintball.gd:478-514 _fill_teams: bots fill an empty team (as many as the other has people, up to 3).</summary>
        void FillTeams()
        {
            bool labFill = Lab.StartsWith("bots_", StringComparison.Ordinal) && !Lab.StartsWith("bots_off", StringComparison.Ordinal);
            if (Lab != "" && Lab != "paintball_fill" && !labFill)
                return;   // (labs bring their own teams; paintball_fill tests this)
            if (!BotsOn())
                return;
            var humans = new[] { 0, 0 };
            foreach (var p in Players())
                if (!FillBots.Contains(p))
                    humans[TeamOf(p.PeerId)] += 1;
            var need = new[] { 0, 0 };
            for (int t = 0; t < 2; t++)
                if (humans[t] == 0 && humans[1 - t] > 0)
                    need[t] = Math.Clamp(humans[1 - t], 1, 3);
            foreach (var b in new List<PlayerBody>(FillBots))
            {
                if (!b.Valid)
                {
                    FillBots.Remove(b);
                    continue;
                }
                if (need[b.Team] > 0)
                {
                    need[b.Team] -= 1;
                    continue;
                }
                FillBots.Remove(b);   // not needed any more
                Teams.Remove(b.PeerId);
                S.Pl.Remove(b.PeerId);
                BotMem.Remove(b.PeerId);
                Game.Inputs.Remove(b.PeerId);
                Game.Despawn(b.Eid);
            }
            for (int t = 0; t < 2; t++)
                for (int k = 0; k < need[t]; k++)
                {
                    int pid = 950;
                    while (Game.PlayersByPeer.Has(pid) || Teams.Has(pid))
                        pid += 1;
                    Teams[pid] = t;
                    string nm = FillNames[(pid - 950) % 4];
                    var col = Rgba.FromHsv(Game.Rng.Randf(), 0.5, 0.9);
                    var b = SpawnBot(pid, SpawnPoint(pid, k), nm, col, t);
                    R.Fresh(S, pid);
                    if (b != null)
                        FillBots.Add(b);
                }
        }

        /// <summary>game.spawn("player", pos, {"peer", "name", "color", "team", "hat"}).</summary>
        public PlayerBody? SpawnBot(int pid, Vec3 pos, string name, Rgba col, int team)
        {
            var data = new GdDict<string, object?>
            {
                ["peer"] = (long)pid, ["name"] = name, ["color"] = Col(col), ["team"] = (long)team, ["hat"] = Col(TeamCol[team]),
            };
            var e = Gs.SpawnAt("player", pos, Quat.Identity, data) as PlayerBody;
            Game.Inputs[pid] = new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
            if (e != null)
                e.Team = team;
            return e;
        }

        // ================================================================== pickups (1199-1245)

        /// <summary>paintball.gd:1199-1222 _tick_pickups: jugs and weapons on their spots, Biscuit's dropped jugs.</summary>
        void TickPickups(double dt)
        {
            var ps = Players();
            foreach (var pk in S.Pickups)
            {
                var e = pk.Ent != null ? EntOf(pk.Ent.Eid) : null;
                if (e == null)
                {
                    pk.Ent = null;
                    pk.T -= dt;
                    if (pk.T <= 0.0)
                    {
                        var ne = SpawnPickup(pk.Kind, pk.Pos);
                        _props[ne.Eid] = new PbProp { Eid = ne.Eid, Pos = ne.Position, Freeze = true };
                        pk.Ent = _props[ne.Eid];
                    }
                    continue;
                }
                foreach (var p in ps)
                {
                    if (IsOut(p.PeerId))
                        continue;
                    if (p.Position.DistanceTo(e.Position) < 1.4f)
                    {
                        if (Take(p, pk.Kind))
                        {
                            Game.Despawn(e.Eid);
                            pk.Ent = null;
                            pk.T = pk.Kind == "jug" ? R.JugRespawn : R.WeaponRespawn;
                            break;
                        }
                    }
                }
            }
            // Loose jugs (Biscuit dropped one)
            foreach (var kv in new List<KeyValuePair<int, IEntity>>(Game.Entities))
            {
                if (!(kv.Value is EntityBase e) || !e.Valid || !e.Meta.Has("loose"))
                    continue;
                foreach (var p in ps)
                    if (!IsOut(p.PeerId) && p.Position.DistanceTo(e.Position) < 1.4f && Take(p, "jug"))
                    {
                        Game.Despawn(e.Eid);
                        break;
                    }
            }
        }

        /// <summary>paintball.gd:1248 _take through Core (its fx run at once).</summary>
        bool Take(PlayerBody p, string kind)
        {
            SyncBody(p);
            bool ok = R.Take(S, S.Bodies[p.PeerId], kind);
            RunLog();
            return ok;
        }

        /// <summary>Refresh one body's copy (an engine hook mid-tick).</summary>
        void SyncBody(PlayerBody p)
        {
            if (!S.Bodies.Has(p.PeerId))
            {
                SyncIn();
                return;
            }
            var b = S.Bodies[p.PeerId];
            b.Pos = p.Position;
            b.Vel = p.Velocity;
        }

        /// <summary>paintball.gd:1225-1245 _spawn_pickup.</summary>
        public EntityBase SpawnPickup(string kind, Vec3 pos, bool frozen = true)
        {
            List<object?> parts;
            if (kind == "jug")
                parts = new List<object?>
                {
                    PartCyl(0.22, 0.45, new Rgba(0.95f, 0.97f, 1.0f), nocol: frozen),
                    PartCyl(0.1, 0.12, new Rgba(1.0f, 0.55f, 0.2f), new Vec3(0, 0.28f, 0), nocol: true),
                    PartBox(new Vec3(0.3f, 0.16f, 0.05f), new Rgba(0.95f, 0.3f, 0.55f), new Vec3(0, 0.02f, 0.21f), nocol: true),
                };
            else
            {
                parts = GunParts(kind, R.CrateColors.Get(kind, new Rgba(1, 1, 1)), true);
                ((GdDict<string, object?>)parts[0]!)["nocol"] = true;
            }
            var d = new GdDict<string, object?>
            {
                ["parts"] = parts, ["nograb"] = true, ["fragility"] = 0.0, ["label_h"] = 0.9,
                ["status"] = new List<object?> { R.CrateNames.Get(kind, "PAINT") },
            };
            if (frozen)
                d["frozen"] = true;
            else
            {
                d["mass"] = 2.0;
                d["vel"] = L(Game.Rng.RandfRange(-2, 2), 4, Game.Rng.RandfRange(-2, 2));
            }
            var e = (EntityBase)Gs.SpawnAt("prop", pos + new Vec3(0, frozen ? 0.75f : 0.6f, 0), Quat.Identity, d);
            e.Meta["pickup"] = kind;
            return e;
        }

        // ================================================================== hecklers' water balloons (1276-1333)

        static readonly Rgba[] BalloonCols = { new Rgba(0.4f, 0.7f, 1.0f), new Rgba(1.0f, 0.5f, 0.8f), new Rgba(1.0f, 0.85f, 0.3f) };

        /// <summary>paintball.gd:1276-1313 _tick_balloons: a pile of 5 on each deck, one back every BALLOON_REFILL s; after
        /// a throw a heckler waits BALLOON_CD before picking up the next.</summary>
        void TickBalloons(double dt)
        {
            Balloons.RemoveAll(b => !b.Valid);
            int[] perDeck = { 0, 0 };
            foreach (var b in Balloons)
                if (b.Meta.Has("on_pile"))
                    perDeck[b.Position.Z < 0 ? 0 : 1] += 1;
            var m = S.Map!;
            for (int k = 0; k < 2; k++)
            {
                double s = k == 0 ? -1.0 : 1.0;
                _balT[k] = Math.Max(0.0, _balT[k] - dt);
                if (perDeck[k] < 5 && (_balT[k] <= 0.0 || S.RoundN == 0))
                {
                    _balT[k] = R.BalloonRefill;
                    double x = Game.Rng.RandfRange(-m.DeckX - 1.0, m.DeckX + 1.0);
                    var c = BalloonCols[Game.Rng.Randi() % 3];
                    var d = new GdDict<string, object?>
                    {
                        ["parts"] = new List<object?> { PartSphere(0.22, c) },
                        ["mass"] = 1.0, ["fragility"] = 0.0, ["splat"] = true, ["bounce"] = 0.0,
                    };
                    var bal = (EntityBase)Gs.SpawnAt("prop", new Vec3((float)x, (float)(m.DeckY - 0.5), (float)(s * (m.DeckZ + 1.2))), Quat.Identity, d);
                    bal.Meta["balloon"] = true;
                    bal.Meta["on_pile"] = true;
                    Balloons.Add(bal);
                }
            }
            // Who holds one, who just threw one
            foreach (var p in Players())
            {
                int pid = p.PeerId;
                if (!IsOut(pid))
                    continue;
                var gt = p.GrabTarget as EntityBase;
                var held = gt != null && gt.Valid && gt.Meta.Has("balloon") ? gt : null;
                _balHeld.TryGetValue(pid, out var had);
                if (held != null)
                {
                    held.Meta.Remove("on_pile");
                    _balHeld[pid] = held;
                }
                else if (had != null)
                {
                    _balHeld.Remove(pid);
                    _balCd[pid] = S.Clock + R.BalloonCd;   // let go of it (a throw): wait before the next
                }
                // On cooldown: no picking up (the grab button does nothing up there for a moment)
                p.ButtonMask = held == null && S.Clock < (_balCd.TryGetValue(pid, out var cd) ? cd : 0.0) ? ~2 : -1;
                if (S.Bodies.Has(pid) && _snap.TryGetValue(pid, out var sn))
                    S.Bodies[pid].ButtonMask = sn.ButtonMask = p.ButtonMask;
            }
        }

        /// <summary>paintball.gd:1316-1333 on_splat: a thrown balloon heals the thrower's team and flattens the other.</summary>
        public override void OnSplat(IProp prop, IEntity body)
        {
            var e = prop as EntityBase;
            if (e == null || !e.Meta.Has("balloon"))
                return;
            int who = e.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
            if (who == 0 || !Teams.Has(who))
                return;   // nobody threw it (it rolled off the deck): no splash, no award
            int t = Teams.Get(who, -1);
            BalloonSplats += 1;
            Fx("splash", e.Position, 1.4);
            if (!_inCore)
                SyncIn();
            foreach (var p in Players())
            {
                if (IsOut(p.PeerId) || p.Position.DistanceTo(e.Position) > 2.4f)
                    continue;
                if (p.Team == t)
                {
                    R.Heal(S, S.Bodies[p.PeerId], R.WashHeal);
                    RunLog();
                }
                else
                {
                    p.ApplyCentralImpulse((Vec3.UnitY * 3.0f + Vec3.Normalize(p.Position - e.Position) * 3.0f) * p.Mass);
                    p.Knock(1.2);
                    S.BalloonHits[who] = S.BalloonHits.Get(who, 0) + 1;
                }
            }
        }

        // ================================================================== trampolines (789-817)

        /// <summary>paintball.gd:789-805 _tick_tramps: a body on a trampoline goes up at TRAMP_V; a player's last_v follows
        /// its velocity through the bounce (no "hit hard = knocked" jolt).</summary>
        void TickTramps()
        {
            var m = S.Map!;
            foreach (var kv in new List<KeyValuePair<int, IEntity>>(Game.Entities))
            {
                if (!(kv.Value is EntityBase e) || !e.Valid || e.Freeze)
                    continue;
                bool isPl = e is PlayerBody;
                foreach (var tp in m.Tramps)
                {
                    var pos = e.Position;
                    double d = new Vec2(pos.X - tp.X, pos.Z - tp.Z).Length();
                    double feet = pos.Y - (isPl ? 0.85 : 0.3);
                    if (d < m.TrampR && feet > m.TrampTop - 0.15 && feet < m.TrampTop + 0.35 && e.Velocity.Y < 1.0f)
                    {
                        var v = e.Velocity;
                        v.Y = (float)R.TrampV;
                        e.Velocity = v;
                        if (e is PlayerBody p)
                        {
                            p.LastV = v;
                            _bounce[p.PeerId] = new[] { S.Clock, S.Clock + 0.4 };
                            TrampBounces += 1;
                            Fx("poof", pos + Vec3.UnitY * -0.8f, 0.4);
                        }
                    }
                }
            }
            TickBounce();
        }

        /// <summary>paintball.gd:808-817 _tick_bounce.</summary>
        void TickBounce()
        {
            foreach (int pid in new List<int>(_bounce.Keys))
            {
                var p = PlayerOf(pid);
                var bt = _bounce[pid];
                if (p == null || S.Clock > bt[0] + 6.0)
                {
                    _bounce.Remove(pid);
                    continue;
                }
                p.LastV = p.Velocity;
                if (Math.Abs(p.Velocity.Y) > 0.6f)
                    bt[1] = Math.Max(bt[1], S.Clock + 0.35);   // still in the air: keep it going
                else if (S.Clock > bt[1])
                    _bounce.Remove(pid);   // landed a moment ago: done
            }
        }

        public bool Bouncing(int pid) => _bounce.ContainsKey(pid);

        // ================================================================== the mode hooks (1824-1858)

        /// <summary>paintball.gd:1824-1838 on_player_spawned.</summary>
        public override void OnPlayerSpawned(IPlayer ip)
        {
            if (!Game.IsServer || !(ip is PlayerBody p))
                return;
            int pid = p.PeerId;
            if (pid != 1 && Game.Roster.Players.Has(pid))
                SendMapTo(pid);   // late joiners
            R.Fresh(S, pid);
            if (FillBots.Count > 0 && !Teams.Has(pid) && !TeamPlan.Has(pid) && FillBots[0].Valid)
                Teams[pid] = FillBots[0].Team;   // a newcomer takes a bot's team (the bot leaves at the next round)
            p.Team = TeamOf(pid);
            S.BoardDirty = true;
            if (S.Pause <= 0.0 && S.RoundT > 5.0 && S.Contested)
            {
                // Joined mid-round: heckle until the next one.
                S.Out[pid] = true;
                p.Eliminated = true;
                Respawn(p, R.DeckPoint(S, 1.0, Game.Rng));
            }
        }

        /// <summary>paintball.gd:1841-1845 on_player_fell.</summary>
        public override void OnPlayerFell(IPlayer p)
        {
            if (IsOut(p.PeerId))
                Respawn(p, R.DeckPoint(S, 1.0, Game.Rng));
            else
                Respawn(p, SpawnPoint(p.PeerId, (int)(Game.Rng.Randi() % 6)));
        }

        /// <summary>paintball.gd:1848-1856 on_prop_fell.</summary>
        public override void OnPropFell(IProp prop)
        {
            var e = prop as EntityBase;
            if (e != null && e.Meta.Has("pickup"))
            {
                ResetProp(prop, new Vec3(0, 1.5f, 0));
                return;
            }
            if (e != null && Dog != null && e == Dog)
            {
                ResetProp(prop, S.Map!.DogStart + Vec3.UnitY * 0.4f);
                return;
            }
            base.OnPropFell(prop);
        }

        /// <summary>paintball.gd:1859-1861 on_slap: a slap on Biscuit.</summary>
        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (Dog != null && Dog.Valid && b == (IEntity)Dog)
                DogHit(a != null ? a.PeerId : 0, "a slap");
        }

        public override void OnPlayerLeft(int pid) => Rtt.Forget(pid);
    }
}
