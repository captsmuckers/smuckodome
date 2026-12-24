using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.Bumper;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using M = SmuckoDome.Core.Modes.Bumper.BumperMatch;
using Ball = SmuckoDome.Core.Modes.Bumper.BumperBall;
using Floor = SmuckoDome.Core.Modes.Bumper.BumperFloor;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.Bumper
{
    /// <summary>
    /// games/bumper/game.gd on RoundModeBase; WRECKING BALL SUMO since 2026-12-23 (its looks and words: SumoLooks.cs, SumoFloor.cs). The rules are Core BumperMatch (stages, outs, credit, overtime,
    /// timeout, pies, splats), BumperBall (ball handling and punches) and BumperFloor (the layout); this class builds the
    /// three arenas, spawns the floor tiles (kinematics), crumbles them ring by ring and tilts the arena toward the crowd
    /// (_floor_tick: the crumble schedule is not in Core yet, P4-BUM-01), runs the sprinkler and the junk, gives every
    /// player a ball (a "ball" vehicle driven through ModeBase.VehicleStep), turns ball-on-ball contacts into punches
    /// (from last tick's velocities), applies the rules' calls, and runs the bots (<see cref="BumperBots"/>: engine side
    /// until P4-BUM-04) and the labs (bumper_knock, bumper_pies, bumper_stages, bumper_overtime, bumper_pool / tramp / deck / big).
    /// The classic floors only: the seeded variants (BumperFloor, level_seed) are TODO-L2, as are the models, boards,
    /// hints, fx and sounds, prompts, unstuck.
    /// </summary>
    public sealed class BumperMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "bumper",
            Name = "WRECKING BALL SUMO",
            Type = MatchFormat.FreeForAll,
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Ride your wrecking ball and knock everyone else off the plates. Last one on wins the round.",
                How = new[]
                {
                    "{move} rolls, {jump} hops, {slap} dashes, hold {grab} to brace (heavy and hard to move).",
                    "Plates glow before they drop, ring by ring, and the floor tilts toward the crowd. Watch the sweeper.",
                    "Knocked off? Grab pans of grease from the benches and throw them at whoever is still up there.",
                    "Best of 3, a new arena every round.",
                },
                Tip = "A dash into a braced ball is a very good way to fall off.",
                Team = "Free-for-all",
            },
            ShotCam = "0,14,18,0,1,0",
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "bumper_knock", "bumper_pies", "bumper_stages", "bumper_pool", "bumper_tramp", "bumper_deck", "bumper_overtime", "bumper_big" },
        };

        public override ModeMeta Meta => MetaTable;

        // game.gd:59-66 MAPS (the numbers Core doesn't carry): tilt, bounce, jump, tile colours
        sealed class MapLook
        {
            public readonly double Tilt, Bounce, Jump;
            public readonly Rgba C0, C1, Center;
            public MapLook(double tilt, double bounce, double jump, Rgba c0, Rgba c1, Rgba center)
            {
                Tilt = tilt; Bounce = bounce; Jump = jump; C0 = c0; C1 = c1; Center = center;
            }
        }
        static readonly GdDict<string, MapLook> Looks = new GdDict<string, MapLook>
        {
            ["pool"] = new MapLook(9.0, 0.3, 6.5, new Rgba(0.40f, 0.42f, 0.45f), new Rgba(0.30f, 0.32f, 0.35f), new Rgba(0.42f, 0.22f, 0.12f)),
            ["tramp"] = new MapLook(5.0, 0.8, 9.5, new Rgba(0.13f, 0.13f, 0.15f), new Rgba(0.2f, 0.2f, 0.23f), new Rgba(0.9f, 0.3f, 0.2f)),
            ["deck"] = new MapLook(6.0, 0.2, 6.5, new Rgba(0.62f, 0.43f, 0.26f), new Rgba(0.55f, 0.37f, 0.22f), new Rgba(0.68f, 0.5f, 0.32f)),
        };
        const double RMax = 10.5, Warn = 1.8, SprR = 5.0;
        public static readonly string[] BotNames = { "Clanger", "Rivet", "Sumo", "Rolly", "Slag", "Wobbles", "Boom", "Shackle", "Ingot", "Plank",
            "Winch", "Crunch", "Gantry", "Bloop", "Girder" };

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : Game.Roster.Lab;
        bool QuietLab => Lab == "bumper_knock" || Lab == "bumper_pies";

        public readonly BmState S = new BmState();
        readonly BmRoster _r = new BmRoster();
        readonly List<BmCall> _calls = new List<BmCall>();
        readonly GdDict<int, int> _dashes = new GdDict<int, int>();
        readonly GdDict<int, Vec3> _prevV = new GdDict<int, Vec3>();
        readonly GdDict<string, double> _pairCd = new GdDict<string, double>();
        // engine side of the floor: per tile eid its local pose and (falling) its world pose at the drop
        readonly GdDict<int, (Vec3 Pos, Quat Rot)> _tileXf = new GdDict<int, (Vec3, Quat)>();
        readonly GdDict<int, (Vec3 Pos, Quat Rot)> _fallXf = new GdDict<int, (Vec3, Quat)>();
        readonly GdDict<int, (Vec3 Pos, Quat Rot)> _netXf = new GdDict<int, (Vec3, Quat)>();
        double[] _ringAt = { 1e9, 58.0, 36.0, 13.0 };
        int _ringOn = -1;
        double _nextTile, _tileEvery = 1.0, _netAt = 8.0, _sprFlip, _sprDir = 1.0, _bt;
        public double MaxTiltSeen, TiltDeg;
        public int TilesFallen, JunkRolled;
        public readonly List<int> MyBots = new List<int>();
        public readonly List<string> RoundWinnerNames = new List<string>();
        bool _endedInOt;
        double _otLen;
        int _piesLeftOver;
        readonly BumperBots _bots;
        // labs
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        readonly GdDict<string, object?> _lab = new GdDict<string, object?>();

        public BumperMode() => _bots = new BumperBots(this);

        public override void Configure()
        {
            base.Configure();
            RoundTime = 75.0;
            KillY = -12.0;
            SpawnCenter = M.MapC("pool") + new Vec3(0, 1.5f, (float)(RMax + 6.0));
            MoveProfile = "party";
            Rounds.BeforeEndRound = BeforeEnd;
            S.KillY = KillY;
        }

        MapLook Look => Looks[S.MapId];
        public Vec3 Center => M.Center(S);
        public Vec3 ToWorld(Vec3 local) => M.ArenaXf(S, local);
        public Vec3 Local(Vec3 world) => M.Local(S, world);
        Quat ArenaRot => FromBasis(S.ArenaBX, S.ArenaBY, S.ArenaBZ);

        static Quat FromBasis(Vec3 bx, Vec3 by, Vec3 bz)
            => Quat.Normalize(Quat.CreateFromRotationMatrix(new System.Numerics.Matrix4x4(bx.X, bx.Y, bx.Z, 0, by.X, by.Y, by.Z, 0, bz.X, bz.Y, bz.Z, 0, 0, 0, 0, 1)));

        // ------------------------------------------------------------------ the world (every peer, game.gd:225-307)

        public override void BuildStatic()
        {
            foreach (string id in M.MapIds)
            {
                var c = M.MapC(id);
                Build.Box(transform, new Vec3(64, 1, 64), c + new Vec3(0, -0.5f, 0), new Rgba(0.36f, 0.62f, 0.28f));
                for (int i = 0; i < 4; i++)   // wall_in(c - 32 .. c + 32)
                {
                    bool x = i < 2;
                    float sgn = i % 2 == 0 ? -1f : 1f;
                    Build.Barrier(transform, x ? new Vec3(1, 45, 66) : new Vec3(66, 45, 1), c + (x ? new Vec3(sgn * 32.5f, 19.5f, 0) : new Vec3(0, 19.5f, sgn * 32.5f)));
                }
                for (int i = 0; i < 24; i++)   // spectators stay on the lawn (player-only: balls, pies and junk pass)
                {
                    double a = i * Math.PI * 2 / 24.0;
                    var bp = c + new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)(RMax + 2.2) + new Vec3(0, 4, 0);
                    var bar = Build.Barrier(transform, new Vec3(3.2f, 8, 0.3f), bp);
                    bar.transform.localRotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(Math.PI * 0.5 - a)).ToUnity();
                }
                for (int i = 0; i < 4; i++)   // pie tables
                {
                    double a = (i + 0.5) * Math.PI * 2 / 4.0;
                    var tp = c + new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)(RMax + 4.0);
                    Build.Box(transform, new Vec3(1.6f, 0.8f, 0.9f), tp + new Vec3(0, 0.4f, 0), new Rgba(0.55f, 0.38f, 0.22f), new Vec3(0, (float)((Math.PI * 0.5 - a) * 180.0 / Math.PI), 0));
                }
            }
        }

        SumoLooks? _looks;

        public override void ClientFrame(double dt)
        {
            _looks ??= new SumoLooks(transform);
            _looks.Frame(Game, (float)dt);
        }

        // ------------------------------------------------------------------ the rules' view (server)

        BmRoster Sync()
        {
            _r.Everyone = Everyone();
            _r.NetNames.Clear();
            foreach (var kv in Game.Roster.Players)
                _r.NetNames[kv.Key] = kv.Value.Name;
            var seen = new HashSet<int>();
            foreach (var kv in Game.PlayersByPeer)
            {
                if (kv.Value == null) continue;
                seen.Add(kv.Key);
                if (!_r.Bodies.TryGetValue(kv.Key, out var b))
                    _r.Bodies[kv.Key] = b = new BmPlayer { Pid = kv.Key };
                b.PName = kv.Value.PName;
                b.Eliminated = kv.Value.Eliminated;
                S.Buttons[kv.Key] = Game.Inputs.TryGetValue(kv.Key, out var f) ? (int)f.Held : 0;
            }
            foreach (var k in _r.Bodies.Keys())
                if (!seen.Contains(k))
                    _r.Bodies.Remove(k);
            foreach (var kv in S.BallOf)
            {
                var e = Ent(kv.Value.Eid);
                if (e == null)
                    kv.Value.Valid = false;
                else
                    kv.Value.Pos = e.Position;
            }
            S.Phase = Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Post ? "post" : "done";
            S.RoundN = RoundN;
            S.Lab = Lab;
            S.RoundPoints = RoundPoints;   // (the machine's round_points; "points" bumps match_points)
            return _r;
        }

        public EntityBase? Ent(int eid) => eid != 0 && Game.Entities.TryGetValue(eid, out var e) && e is EntityBase eb && eb.Valid ? eb : null;

        void Apply()
        {
            var gs = (GameSession)Game;
            foreach (var b in _r.Bodies.Values())
                if (Game.PlayersByPeer.TryGetValue(b.Pid, out var p) && p != null && p.Eliminated != b.Eliminated)
                    p.Eliminated = b.Eliminated;
            var log = new List<BmCall>(_calls);
            _calls.Clear();
            foreach (var c in log)
            {
                Game.PlayersByPeer.TryGetValue(c.A, out var p);
                switch (c.Kind)
                {
                    case "spawn":
                        SpawnFor(gs, c);
                        break;
                    case "despawn":
                        _prevV.Remove(c.A);
                        gs.Despawn(c.A);
                        break;
                    case "respawn":
                        if (p != null) Respawn(p, c.V);
                        break;
                    case "say":
                        Game.Announce(SumoLooks.Say(c.Text), c.Big);
                        break;
                    case "points":
                        ModeScoring.Bump(Rounds.MatchPoints, c.A, c.S);   // (round_points: the rules wrote the machine's own)
                        break;
                    case "tint":
                        if (Ent(c.A) is KinematicBody kb) kb.NetFlags = c.Big ? 1 : 0;
                        break;
                    case "end":
                        EndRound(c.W ?? new List<int>());
                        break;
                }
            }
        }

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B);
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }

        /// <summary>game.gd:98-101 PIE.</summary>
        static GdDict<string, object?> Pie() => P(("parts", new List<object?>
        {
            P(("shape", "cyl"), ("radius", 0.28), ("height", 0.1), ("color", L(0.8, 0.6, 0.3))),
        }), ("mass", 1.5), ("fragility", 0.0), ("splat", true), ("name", ""), ("look", "grease"), ("bounce", 0.0));

        void SpawnFor(GameSession gs, BmCall c)
        {
            switch (c.Text)
            {
                case "vehicle":   // game.gd:628-638 _give_ball (the rules already filled S.Balls / S.BallOf)
                {
                    var st = S.Balls.Get(c.A, null!);
                    Game.PlayersByPeer.TryGetValue(st?.Pid ?? 0, out var p);
                    var col = p != null && Game.Roster.Players.TryGetValue(p.PeerId, out var re) ? re.Color : Rgba.FromHsv((st?.Pid ?? 0) * 0.13 % 1.0, 0.65, 0.95);
                    var v = (VehicleBody)gs.SpawnAs(c.A, "vehicle", c.V, Quat.Identity, P(("kind", "ball"), ("color", C(col)), ("no_exit", true), ("plain", true)));
                    if (st != null) st.Mass = v.Mass;
                    v.ModeOwnsStep = true;   // (as vehicle.gd:433: the rider's seat is ours, on top and upright; the preset's own seat went round with the ball, head down)
                    v.AngularDampSet = 0.3;   // (vehicles default to 1.5, which fights the roll)
                    if (p is PlayerBody pb) v.Enter(pb);
                    _prevV.Remove(c.A);
                    break;
                }
                case "kinematic":   // the sprinkler (game.gd:917-921)
                    gs.SpawnAs(c.A, "kinematic", c.V, ArenaRot, P(("parts", new List<object?>
                    {
                        P(("size", L(SprR * 2.0, 0.3, 0.3)), ("color", L(0.95, 0.85, 0.2))),
                        P(("shape", "sphere"), ("radius", 0.22), ("offset", L(SprR, 0, 0)), ("color", L(0.2, 0.6, 0.3))),
                        P(("shape", "sphere"), ("radius", 0.22), ("offset", L(-SprR, 0, 0)), ("color", L(0.2, 0.6, 0.3))),
                    }), ("friction", 0.2)));
                    break;
                default:   // "prop": a pie on a table
                {
                    var pie = gs.SpawnAs(c.A, "prop", c.V, Quat.Identity, Pie());
                    pie.Meta["bumper_pie"] = true;
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ the floor (game.gd:365-551)

        /// <summary>game.gd:365-429 _build_floor (classic floors): a kinematic per layout tile, the crumble order (a bite
        /// that grows both ways from a random spot), the ring times, the trampoline net.</summary>
        void BuildFloor()
        {
            var gs = (GameSession)Game;
            foreach (var tl in S.Tiles)
                if (Ent(tl.Eid) != null) gs.Despawn(tl.Eid);
            foreach (var nt in S.Nets)
                if (Ent(nt.Eid) != null) gs.Despawn(nt.Eid);
            S.Tiles.Clear();
            S.Nets.Clear();
            _tileXf.Clear();
            _fallXf.Clear();
            _netXf.Clear();
            S.ArenaBX = Vec3.UnitX;
            S.ArenaBY = Vec3.UnitY;
            S.ArenaBZ = Vec3.UnitZ;
            TiltDeg = 0.0;
            var byRing = new List<List<int>> { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            var look = Look;
            var lay = Floor.LayoutOf(S.MapId, S.Outer);
            int idx = 0;
            foreach (var t in lay)
            {
                var rot = FromBasis(t.BX, Vec3.UnitY, t.BZ);
                List<object?> parts;
                if (t.Ring == 0 && Floor.Shape(S.MapId) == "round")
                    parts = new List<object?> { P(("shape", "cyl"), ("radius", Floor.Rings[0]), ("height", 0.5), ("color", C(look.Center))) };
                else
                    parts = new List<object?> { P(("size", L(t.Size.X, t.Size.Y, t.Size.Z)), ("color", C(t.Ring == 0 ? look.Center : idx % 2 == 0 ? look.C0 : look.C1))) };
                var node = (KinematicBody)gs.SpawnAt("kinematic", ToWorld(t.Origin), ArenaRot * rot, P(("parts", parts), ("friction", 0.9), ("bounce", look.Bounce)));
                S.Tiles.Add(new BmTile { Ring = t.Ring, State = "solid", Eid = node.Eid });
                _tileXf[node.Eid] = (t.Origin, rot);
                byRing[t.Ring].Add(S.Tiles.Count - 1);
                idx++;
            }
            S.RingsLeft = new List<List<int>> { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            for (int k = 1; k <= S.Outer; k++)
            {
                var ids = byRing[k];
                int n = ids.Count;
                int s0 = (int)(Game.Rng.Randi() % (uint)n);
                var order = new List<int> { ids[s0] };
                for (int j = 1; j < n; j++)
                {
                    int step = (j + 1) / 2 * (j % 2 == 1 ? 1 : -1);
                    order.Add(ids[((s0 + step) % n + n) % n]);
                }
                S.RingsLeft[k] = order;
            }
            _ringAt = S.Outer == 2 ? new[] { 1e9, 50.0, 13.0, 1e9 } : new[] { 1e9, 58.0, 36.0, 13.0 };
            _ringOn = -1;
            if (QuietLab)
                _ringAt = new[] { 1e9, 1e9, 1e9, 1e9 };
            if (S.MapId == "tramp")
            {
                double edge = Floor.Rings[S.Outer];
                int n = S.Outer == 3 ? 20 : 16;
                var nets = new List<BmNet>();
                for (int i = 0; i < n; i++)
                {
                    double a = (i + 0.5) * Math.PI * 2 / n;
                    double w = Math.PI * 2 * edge / n + 0.1;
                    var lpos = new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)(edge + 0.15) + new Vec3(0, 1.1f, 0);
                    var lrot = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(Math.PI * 0.5 - a));
                    var node = gs.SpawnAt("kinematic", ToWorld(lpos), ArenaRot * lrot, P(("parts", new List<object?>
                    {
                        P(("size", L(w, 2.2, 0.1)), ("color", L(0.05, 0.05, 0.08))),
                    }), ("friction", 0.3), ("bounce", 0.6)));
                    nets.Add(new BmNet { State = "up", Eid = node.Eid });
                    _netXf[node.Eid] = (lpos, lrot);
                }
                Game.Rng.Shuffle(nets);
                S.Nets = nets;
                _netAt = QuietLab ? 1e9 : 7.0;
            }
        }

        /// <summary>game.gd:452-541 _floor_tick: start the next ring (outermost first), warn and drop its tiles one by one,
        /// the trampoline net, and the tilt toward the crowd; then every tile and net is posed from the arena transform.</summary>
        void FloorTick(double dt)
        {
            var gs = (GameSession)Game;
            if (Phase == RoundPhase.Play)
            {
                int alive = M.Alive(S, _r).Count;
                if (_ringOn < 0 || S.RingsLeft[_ringOn].Count == 0)
                {
                    for (int k = S.Outer; k > 0; k--)
                    {
                        if (S.RingsLeft[k].Count == 0)
                            continue;
                        double at = _ringAt[k];
                        if (alive <= 3 && _ringOn > 0 && S.RingsLeft[_ringOn].Count == 0)
                            at = Math.Min(at, _nextTile + 3.0);
                        if (S.Clock >= at)
                        {
                            _ringOn = k;
                            _tileEvery = (k > 1 ? 20.0 : 16.0) / S.RingsLeft[k].Count;
                            _nextTile = S.Clock;
                            Game.Announce("THE EDGE IS GOING!", true);
                        }
                        break;
                    }
                }
                if (_ringOn > 0 && S.RingsLeft[_ringOn].Count > 0 && S.Clock >= _nextTile)
                {
                    int ti = S.RingsLeft[_ringOn][0];
                    S.RingsLeft[_ringOn].RemoveAt(0);
                    S.Tiles[ti].State = "warn";
                    S.Tiles[ti].T = Warn;
                    if (Ent(S.Tiles[ti].Eid) is KinematicBody kb) kb.NetFlags = 1;
                    double every = _tileEvery * (alive <= 2 ? 0.5 : alive <= 3 ? 0.7 : 1.0);
                    _nextTile = S.Clock + every;
                }
                if (S.Nets.Count > 0 && S.Clock >= _netAt)
                {
                    foreach (var nt in S.Nets)
                        if (nt.State == "up")
                        {
                            nt.State = "fall";
                            if (nt == S.Nets[0])
                                Game.Announce(SumoLooks.Say("NET DOWN!"), true);
                            break;
                        }
                    _netAt = S.Clock + 0.7;
                }
                // Tilt toward the crowd (the pool cover sags, the deck creaks, the trampoline dips)
                var sum = Vec3.Zero;
                int nb = 0;
                foreach (var b in S.BallOf.Values())
                {
                    if (!b.Valid) continue;
                    var lp = Local(b.Pos);
                    sum += new Vec3(lp.X, 0, lp.Z);
                    nb++;
                }
                var cm = sum / (float)Math.Max(nb, 2.0) / (float)RMax;
                double maxNow = GdMath.Lerp(2.5, Look.Tilt, GdMath.Clamp(S.Clock / 55.0, 0.0, 1.0));
                double wantDeg = Math.Min(cm.Length() * 2.2 * maxNow, maxNow);
                var want = Quat.Identity;
                if (cm.Length() > 0.01f && wantDeg > 0.05)
                    want = Quat.CreateFromAxisAngle(Vec3.Normalize(Vec3.Cross(Vec3.UnitY, Vec3.Normalize(cm))), (float)(wantDeg * Math.PI / 180.0));
                var cur = Quat.Slerp(ArenaRot, want, (float)GdMath.Clamp(dt * 0.9, 0.0, 1.0));
                S.ArenaBX = Vec3.Transform(Vec3.UnitX, cur);
                S.ArenaBY = Vec3.Transform(Vec3.UnitY, cur);
                S.ArenaBZ = Vec3.Transform(Vec3.UnitZ, cur);
                TiltDeg = 2.0 * Math.Acos(Math.Min(1.0, Math.Abs(cur.W))) * 180.0 / Math.PI;
                MaxTiltSeen = Math.Max(MaxTiltSeen, TiltDeg);
            }
            var arot = ArenaRot;
            foreach (var tl in S.Tiles)
            {
                if (tl.State == "gone" || !(Ent(tl.Eid) is KinematicBody nd) || !_tileXf.TryGetValue(tl.Eid, out var lx))
                    continue;
                switch (tl.State)
                {
                    case "solid":
                        nd.MoveTo(ToWorld(lx.Pos), arot * lx.Rot);
                        break;
                    case "warn":
                    {
                        tl.T -= dt;
                        // (it's tinted (net_flags) and rattles. Reduce flashing, the host's: it sinks a hand's breadth, slowly)
                        float j = (long)(S.Clock * 20.0) % 2 == 0 ? 0.05f : -0.05f, down = (float)(0.12 * GdMath.Clamp(1.0 - tl.T / Warn, 0.0, 1.0));
                        nd.MoveTo(ToWorld(lx.Pos + (SmuckoDome.Game.Feel.Flashing.Reduced ? new Vec3(0, -down, 0) : new Vec3(j, 0, -j))), arot * lx.Rot);
                        if (tl.T <= 0.0)
                        {
                            tl.State = "fall";
                            tl.T = 0.0;
                            _fallXf[tl.Eid] = (nd.Position, nd.Rotation);
                            TilesFallen += 1;
                        }
                        break;
                    }
                    case "fall":
                    {
                        tl.T += dt;
                        double drop = 0.5 * 14.0 * tl.T * tl.T;
                        var f = _fallXf[tl.Eid];
                        var c = Center;
                        var outv = new Vec3(f.Pos.X - c.X, 0, f.Pos.Z - c.Z);
                        outv = outv.LengthSquared() > 1e-6f ? Vec3.Normalize(outv) : Vec3.UnitX;
                        var axis = Vec3.Normalize(Vec3.Cross(outv, Vec3.UnitY));
                        nd.MoveTo(f.Pos - Vec3.UnitY * (float)drop, Quat.CreateFromAxisAngle(axis, (float)(-tl.T * 0.8)) * f.Rot);
                        if (drop > 14.0)
                        {
                            tl.State = "gone";
                            gs.Despawn(tl.Eid);
                        }
                        break;
                    }
                }
            }
            foreach (var nt in S.Nets)
            {
                if (nt.State == "gone" || !(Ent(nt.Eid) is KinematicBody nd) || !_netXf.TryGetValue(nt.Eid, out var lx))
                    continue;
                if (nt.State == "fall")
                {
                    nt.T += dt;
                    if (nt.T > 1.2)
                    {
                        nt.State = "gone";
                        gs.Despawn(nt.Eid);
                        continue;
                    }
                }
                nd.MoveTo(ToWorld(lx.Pos - Vec3.UnitY * (float)(nt.T * nt.T * 4.0)), arot * lx.Rot);
            }
        }

        // ------------------------------------------------------------------ hazards (game.gd:556-625)

        void SprinklerTick(double dt)
        {
            if (!(Ent(S.Sprinkler) is KinematicBody spr))
                return;
            if (Phase == RoundPhase.Play && !S.SprOn && S.Clock >= 32.0 && !QuietLab)
            {
                S.SprOn = true;
                _sprFlip = S.Clock + 12.0;
                Game.Announce(SumoLooks.Say("SPRINKLER!"), true);
            }
            double wantH = S.SprOn ? 0.25 : -0.7;
            S.SprH = S.SprH < wantH ? Math.Min(S.SprH + dt * 0.8, wantH) : Math.Max(S.SprH - dt * 0.8, wantH);
            if (S.SprOn)
            {
                if (S.Clock >= _sprFlip)
                {
                    _sprFlip = S.Clock + Game.Rng.RandfRange(9.0, 14.0);
                    _sprDir = -_sprDir;
                    Game.Announce("REVERSE!");
                }
                double spd = GdMath.Lerp(1.1, 2.2, GdMath.Clamp((S.Clock - 32.0) / 40.0, 0.0, 1.0));
                S.SprAng += _sprDir * spd * dt;
            }
            spr.MoveTo(ToWorld(new Vec3(0, (float)S.SprH, 0)), ArenaRot * Quat.CreateFromAxisAngle(Vec3.UnitY, (float)S.SprAng));
        }

        void JunkTick(double dt)
        {
            var gs = (GameSession)Game;
            foreach (int j in new List<int>(S.Junk))
            {
                var e = Ent(j);
                if (e == null)
                    S.Junk.Remove(j);
                else if (e.Position.Y < M.MapY(S.MapId) - 6.0)
                {
                    S.Junk.Remove(j);
                    gs.Despawn(j);
                }
            }
            if (Phase != RoundPhase.Play || S.Clock < 17.0 || QuietLab)
                return;
            S.JunkT -= dt;
            if (S.JunkT > 0.0 || S.Junk.Count >= 2)
                return;
            var g = Game.Rng;
            S.JunkT = g.RandfRange(5.5, 9.0);
            double a = g.Randf() * Math.PI * 2;
            double e0 = M.Edge(S);
            var from = new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)(e0 + 1.2) + new Vec3(0, 1.0f, 0);
            if (S.MapId == "deck")
                from = new Vec3((float)g.RandfRange(-6, 6), 1.0f, (float)(-e0 - 1.2));
            var to = new Vec3((float)g.RandfRange(-2.5, 2.5), 0.5f, (float)g.RandfRange(-2.5, 2.5));
            var wp = ToWorld(from);
            var dir = Vec3.Normalize(Vec3.Transform(to - from, ArenaRot));
            var kinds = S.MapId == "pool" ? new[] { "beachball", "beachball", "tire" } : S.MapId == "tramp" ? new[] { "ball", "tire", "beachball" } : new[] { "grill", "cooler", "tire", "barrel" };
            string kind = kinds[g.Randi() % (uint)kinds.Length];
            GdDict<string, object?> d = kind switch
            {
                "beachball" => P(("parts", new List<object?> { P(("shape", "sphere"), ("radius", 0.75), ("color", L(1, 0.9, 0.3))) }), ("mass", 7.0), ("bounce", 0.7), ("name", "BUOY"), ("look", "buoy")),
                "ball" => P(("parts", new List<object?> { P(("shape", "sphere"), ("radius", 0.45), ("color", L(0.95, 0.95, 0.95))) }), ("mass", 6.0), ("bounce", 0.8), ("look", "smallbuoy")),
                "tire" => P(("parts", new List<object?> { P(("shape", "cyl"), ("radius", 0.45), ("height", 0.3), ("rot", L(90, 0, 0)), ("color", L(0.1, 0.1, 0.1))) }), ("mass", 22.0), ("name", "TYRE"), ("look", "tyre")),
                "grill" => P(("size", L(0.8, 1.0, 0.6)), ("mass", 45.0), ("color", L(0.15, 0.15, 0.17)), ("name", "ENGINE BLOCK"), ("look", "engine")),
                "cooler" => P(("size", L(0.9, 0.55, 0.55)), ("mass", 30.0), ("color", L(0.2, 0.5, 0.9)), ("name", "TOOLBOX"), ("look", "toolbox")),
                _ => P(("parts", new List<object?> { P(("shape", "cyl"), ("radius", 0.35), ("height", 0.9), ("rot", L(90, 0, 0)), ("color", L(0.3, 0.45, 0.7))) }), ("mass", 18.0), ("name", "OIL DRUM"), ("look", "drum")),
            };
            var vel = dir * (float)g.RandfRange(7.0, 9.0);
            d["fragility"] = 0.0;
            d["nograb"] = true;
            d["life"] = 10.0;
            d["vel"] = L(vel.X, vel.Y, vel.Z);
            var j2 = gs.SpawnAt("prop", wp, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)Math.Atan2(dir.X, dir.Z)), d);
            S.Junk.Add(j2.Eid);
            JunkRolled += 1;
            if (JunkRolled == 1 || g.Randf() < 0.3)
                Game.Announce(GdFormat.F("INCOMING: %s!", d.TryGetValue("name", out var nm) && nm is string ns && ns != "" ? ns : "JUNK"));
        }

        // ------------------------------------------------------------------ balls (game.gd:650-822)

        /// <summary>game.gd:667-678 _on_ground: touching anything that isn't a ball or a player, below the middle.</summary>
        bool OnGround(VehicleBody v)
        {
            var scene = ((GameSession)Game).PhysicsScene;
            var cols = new Collider[8];
            var at = (v.Position - Vec3.UnitY * (float)(Ball.BallR * 0.3 + 0.15)).ToUnity();
            int n = scene.OverlapSphere(at, (float)(Ball.BallR * 0.7), cols, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var e = cols[i].GetComponentInParent<EntityBase>();
                if (e == v || e is VehicleBody || e is PlayerBody)
                    continue;
                return true;
            }
            return false;
        }

        /// <summary>game.gd:683-749 vehicle_step for our balls (Core BumperBall.VehicleStep; the forces, velocity, mass,
        /// damping and the rider's seat applied here).</summary>
        public override bool VehicleStep(VehicleBody v, double dt)
        {
            if (!S.Balls.TryGetValue(v.Eid, out var st) || st == null)
                return false;
            v.ActionCd = 1.0;   // (vehicle.action(), the cart ram, never fires; {slap} is our dash)
            var d = v.Driver;
            bool hasInput = d != null && Game.Inputs.ContainsKey(st.Pid);
            var f = hasInput ? Game.Inputs[st.Pid] : default;
            var body = new BallBody { Pos = v.Position, Vel = v.Velocity, Mass = v.Mass, LinearDamp = v.LinearDampSet };
            var vel0 = body.Vel;
            var res = Ball.VehicleStep(st, body, d != null && d.Valid, hasInput, f.Move, (int)f.Held, Phase == RoundPhase.Countdown,
                OnGround(v), Look.Jump, dt, _bt, _dashes);
            v.NetFlags = res.NetFlags;
            if (d == null || !d.Valid)
                return true;
            v.Mass = (float)body.Mass;
            v.LinearDampSet = body.LinearDamp;
            if (body.Vel != vel0)
                v.Velocity = body.Vel;
            foreach (var force in res.Forces)
                v.ApplyCentralForce(force);
            if (res.Seat)
                d.PoseSeated(res.SeatPos, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)res.SeatYaw));
            return true;
        }

        /// <summary>game.gd:752-777 _contacts_tick: ball-on-ball punches from last tick's velocities.</summary>
        void ContactsTick()
        {
            var list = new List<VehicleBody>();
            foreach (var b in S.BallOf.Values())
                if (b.Valid && Ent(b.Eid) is VehicleBody vb)
                    list.Add(vb);
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                {
                    var a = list[i];
                    var b = list[j];
                    var dpos = b.Position - a.Position;
                    float dist = dpos.Length();
                    if (dist > Ball.BallR * 2.0 + 0.15 || dist < 0.01f)
                        continue;
                    string key = Math.Min(a.Eid, b.Eid) + ":" + Math.Max(a.Eid, b.Eid);
                    if (S.Clock < _pairCd.Get(key, -1.0))
                        continue;
                    var n = dpos / dist;
                    var va = _prevV.TryGetValue(a.Eid, out var pa) ? pa : a.Velocity;
                    var vb2 = _prevV.TryGetValue(b.Eid, out var pb) ? pb : b.Velocity;
                    double rel = Vec3.Dot(va - vb2, n);
                    if (rel < 1.2)
                        continue;
                    _pairCd[key] = S.Clock + 0.3;
                    if (!S.Balls.TryGetValue(a.Eid, out var sa) || !S.Balls.TryGetValue(b.Eid, out var sb))
                        continue;
                    double ca = Math.Max(Vec3.Dot(va, n), 0.0), cb = Math.Max(-Vec3.Dot(vb2, n), 0.0);
                    var ba = new BallBody { Pos = a.Position, Vel = a.Velocity, Mass = a.Mass };
                    var bb = new BallBody { Pos = b.Position, Vel = b.Velocity, Mass = b.Mass };
                    Ball.PunchHit(ba, sa, bb, sb, n, rel, ca, cb, S.Clock, S.LastHit);
                    a.Velocity = ba.Vel;
                    b.Velocity = bb.Vel;
                    if (Lab == "bumper_knock")
                    {
                        _lab["_last_rel"] = rel;
                        _lab["_punched"] = true;
                    }
                }
        }

        void RecordV()
        {
            foreach (var b in S.BallOf.Values())
                if (b.Valid && Ent(b.Eid) is VehicleBody vb)
                    _prevV[vb.Eid] = vb.Velocity;
        }

        public override void OnSplat(IProp prop, IEntity body)
        {
            if (!(body is VehicleBody vb) || !(prop is PropBody pr))
                return;
            int who = pr.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
            vb.Velocity = M.OnSplat(S, true, vb.Eid, vb.Position, vb.Velocity, pr.LastV, pr.Position, who);
        }

        // ------------------------------------------------------------------ the round (game.gd:827-1113)

        public override void ServerStart()
        {
            string fixedMap = Lab == "bumper_pool" || Lab == "bumper_tramp" || Lab == "bumper_deck" ? Lab.Substring("bumper_".Length) : "";
            S.StageOrder = M.StageOrderFor(fixedMap, Game.Rng);
            SpawnMyBots();
            RoundTime = M.BeginMatchRoundTime(RoundTime, Game.Roster.ShortRounds, Lab);
            base.ServerStart();
        }

        void SpawnMyBots()
        {
            int n = Lab switch
            {
                "bumper_pool" or "bumper_tramp" or "bumper_deck" => 7,
                "bumper_stages" => 3,
                "bumper_overtime" => 2,
                "bumper_big" => 15,
                "bumper_knock" or "bumper_pies" => 1,
                _ => 0,
            };
            var gs = (GameSession)Game;
            for (int k = 0; k < n; k++)
            {
                int pid = 920 + k;
                var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = BotNames[k] };
                gs.SpawnAt("player", SpawnPoint(pid, k + 1), Quat.Identity, d);
                MyBots.Add(pid);
            }
        }

        /// <summary>game.gd:221-222 spawn_point: on the lawn beside the current arena.</summary>
        public override Vec3 SpawnPoint(int pid, int idx) => M.MapC(S.MapId) + new Vec3(-7.0f + (idx % 8) * 2.0f, 1.2f, (float)(RMax + 6.0 + (idx / 8) * 2.0));
        /// <summary>game.gd:1886-1891 unstuck_point: six spots round the rink (R_MAX + 5 out, 1.2 up), then a spawn.</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            var c = M.MapC(S.MapId);
            var cands = new List<Vec3>();
            for (int k = 0; k < 6; k++)
            {
                double a = Math.PI * 2 * k / 6.0;
                cands.Add(c + new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * (float)(RMax + 5.0) + new Vec3(0, 1.2f, 0));
            }
            cands.Add(SpawnPoint(p.PeerId, 0));
            return SafeSpot(p, cands);
        }

        /// <summary>game.gd:1894-1897 unstuck_allowed.</summary>
        public override string UnstuckAllowed(IPlayer p) => S.BallOf.Has(p.PeerId) ? "You're on a ball: roll your way out!" : "";

        public override Vec3 RoundSpawn(int pid, int i) => M.RoundSpawn(S, Sync(), i);
        public override string RoundBanner() => SumoLooks.Say(M.RoundBanner(S, RoundN));
        public override List<int> TimeoutWinners() => M.TimeoutWinners(S, Sync());
        public override List<int> AliveIds() => M.Alive(S, Sync());

        public override bool OvertimeBegin(List<int> tied)
        {
            Sync();
            M.OvertimeBegin(S, Game.Rng, _calls);
            Apply();
            return true;
        }

        void BeforeEnd(List<int> winners)
        {
            if (Phase != RoundPhase.Play)
                return;
            _endedInOt = Overtime;
            _otLen = Overtime ? Rounds.OvertimeT : 0.0;
            RoundWinnerNames.Add(winners.Count > 0 ? string.Join(", ", winners.ConvertAll(w => M.PNameOf(_r, w))) : "-");
        }

        /// <summary>game.gd:883-886 _next_round's arena + 911-967 setup_round.</summary>
        public override void SetupRound(int n)
        {
            M.NextRound(S, n - 1);
            var ro = Sync();
            _pairCd.Clear();
            _prevV.Clear();
            M.SetupRound(S, ro, Game.Rng, ((GameSession)Game).ReserveEid, eid => Ent(eid) != null, BuildFloor, _calls);
            Apply();
            _piesLeftOver = 0;
            foreach (var e in Game.Entities.Values())
                if (e is EntityBase eb && eb.Valid && eb.Meta.Has("bumper_pie"))
                    _piesLeftOver += 1;
            if (QuietLab)
            {
                _lab.Clear();
                _lab["step"] = 0L;
                _lab["t"] = 0.0;
            }
        }

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (RoundN <= 0)
                return;
            var ro = Sync();
            if (!ro.Bodies.TryGetValue(p.PeerId, out var b))
                return;
            if (Phase == RoundPhase.Countdown)
            {
                var pos = M.RoundSpawn(S, ro, Players().Count);
                Respawn(p, pos);
                M.GiveBall(S, b, pos, ((GameSession)Game).ReserveEid, _calls);
            }
            else
                M.ToLawn(S, b, Game.Rng, _calls);
            Apply();
        }

        public override void ServerTick(double dt)
        {
            _bt += dt;
            _bots.Tick();
            base.ServerTick(dt);
            if (Phase == RoundPhase.Play)
                S.Clock += dt;
            Sync();
            FloorTick(dt);
            SprinklerTick(dt);
            JunkTick(dt);
            ContactsTick();
            Sync();
            M.OutsTick(S, _r, Game.Rng, ((GameSession)Game).ReserveEid, _calls);
            Apply();
            M.PiesTick(S, dt, Game.Rng, ((GameSession)Game).ReserveEid, eid => Ent(eid)?.Position, _calls);
            Apply();
            RecordV();
            LabTick(dt);
        }

        public override void RoundTick(double dt)
        {
            M.RoundTick(S, Sync(), _calls);
            Apply();
        }

        public override List<string> ExtraResults()
        {
            var lines = new List<string> { SumoLooks.Say(M.ArenasLine(S.StagesPlayed)) };
            Award(lines, S.Knockoffs, "Sumo champion: %s (%d knock-offs)");
            Award(lines, S.Assists, "Heckler of the year: %s (%d knocked off with grease)");
            Award(lines, S.PieBallHits, "Grease artillery: %s (%d balls hit)");
            Award(lines, S.SelfFalls, "Rolled off by themself: %s (%d)", AwardKind.Shame);
            return lines;
        }

        public double Bt => _bt;
        public List<VehicleBody> AliveBalls()
        {
            var o = new List<VehicleBody>();
            foreach (var b in S.BallOf.Values())
                if (b.Valid && Ent(b.Eid) is VehicleBody vb)
                    o.Add(vb);
            return o;
        }
        public VehicleBody? BallOf(int pid) => S.BallOf.TryGetValue(pid, out var b) && b.Valid ? Ent(b.Eid) as VehicleBody : null;

        // ------------------------------------------------------------------ labs (game.gd:1271-1461)

        static long Sum(GdDict<int, double> d) { double s = 0; foreach (var v in d.Values()) s += v; return (long)s; }

        void LabTick(double dt)
        {
            if (LabDone)
                return;
            switch (Lab)
            {
                case "bumper_stages":
                    if (Phase == RoundPhase.Done || IsOver())
                    {
                        LabM["order"] = string.Join(",", S.StageOrder);
                        LabM["played"] = string.Join(",", S.StagesPlayed);
                        LabM["rounds"] = (long)RoundN;
                        LabM["banners"] = string.Join(" | ", S.Banners);
                        var seen = new HashSet<string>();
                        for (int k = 0; k < S.StagesPlayed.Count; k++)
                        {
                            string id = S.StagesPlayed[k];
                            if (!seen.Add(id)) LabM["FAIL"] = id + " played twice";
                            if (k >= S.Banners.Count || !S.Banners[k].Contains(M.MapName(id))) LabM["FAIL"] = GdFormat.F("round %d banner doesn't name %s", (long)(k + 1), M.MapName(id));
                        }
                        var srt = new List<string>(S.StageOrder);
                        srt.Sort(string.CompareOrdinal);
                        if (string.Join(",", srt) != "deck,pool,tramp") LabM["FAIL"] = "the order isn't the three arenas";
                        if (S.StagesPlayed.Count != RoundN) LabM["FAIL"] = "rounds and arenas don't match";
                        if (RoundN < 2) LabM["FAIL"] = "the match ended after one round";
                        LabDone = true;
                    }
                    return;
                case "bumper_overtime":
                    if (Phase == RoundPhase.Post)
                    {
                        LabM["winners"] = (long)Rounds.LastWinners.Count;
                        LabM["overtimes"] = (long)S.OtRounds;
                        LabM["ended_in_overtime"] = _endedInOt;
                        LabM["overtime_s"] = Math.Round(_otLen, 1);
                        LabM["self_falls"] = Sum(S.SelfFalls);
                        LabM["tiles_fell"] = (long)TilesFallen;
                        int w = Rounds.LastWinners.Count > 0 ? Rounds.LastWinners[0] : 0;
                        LabM["winner_self_falls"] = (long)S.SelfFalls.Get(w, 0.0);
                        if (S.OtRounds < 1 || !_endedInOt || Rounds.LastWinners.Count != 1 || _otLen >= RoundMachine.OvertimeMax - 0.5)
                            LabM["FAIL"] = "a buzzer with three on didn't end in overtime with one winner (before the 20 s cap)";
                        else if ((long)LabM["winner_self_falls"]! != 0)
                            LabM["FAIL"] = "the winner was shamed for rolling off";
                        LabDone = true;
                    }
                    return;
                case "bumper_pool":
                case "bumper_tramp":
                case "bumper_deck":
                case "bumper_big":
                    if (Phase == RoundPhase.Countdown && _piesLeftOver > 0)
                    {
                        _lab["pies_left"] = (long)_lab.Get("pies_left", 0L)! + _piesLeftOver;
                        _piesLeftOver = 0;
                    }
                    if (Phase == RoundPhase.Done || IsOver())
                    {
                        var mw = Rounds.MatchWinners();
                        LabM["map"] = S.MapId;
                        LabM["rounds"] = (long)RoundN;
                        LabM["winners"] = (long)mw.Count;
                        LabM["round_winners"] = string.Join(" | ", RoundWinnerNames);
                        LabM["knockoffs"] = Sum(S.Knockoffs);
                        LabM["self_falls"] = Sum(S.SelfFalls);
                        long ds = 0; foreach (var v in _dashes.Values()) ds += v;
                        LabM["dashes"] = ds;
                        LabM["tiles_fell"] = (long)TilesFallen;
                        LabM["junk"] = (long)JunkRolled;
                        LabM["max_tilt"] = Math.Round(MaxTiltSeen, 2);
                        LabM["sprinkler"] = S.SprOn;
                        LabM["t"] = Math.Round(_bt, 2);
                        LabM["players"] = (long)Players().Count;
                        LabM["overtimes"] = (long)S.OtRounds;
                        LabM["pies_left_at_round_start"] = (long)_lab.Get("pies_left", 0L)!;
                        if (mw.Count != 1) LabM["FAIL"] = "the match should end with one winner";
                        else if (Sum(S.Knockoffs) == 0) LabM["FAIL"] = "nobody knocked anybody off";
                        else if ((long)LabM["pies_left_at_round_start"]! != 0) LabM["FAIL"] = "last round's pies were still around";
                        LabDone = true;
                    }
                    return;
            }
            if (Phase != RoundPhase.Play || !_lab.Has("step"))
                return;
            if (Lab == "bumper_knock")
                LabKnock(dt);
            else if (Lab == "bumper_pies")
                LabPies(dt);
        }

        void Place(VehicleBody v, Vec3 local)
        {
            v.Position = ToWorld(local);
            v.Rotation = Quat.Identity;
            v.Velocity = Vec3.Zero;
            v.AngularVelocity = Vec3.Zero;
            _prevV[v.Eid] = Vec3.Zero;
        }

        static double HSpeed(EntityBase v) => new Vec2(v.Velocity.X, v.Velocity.Z).Length();

        /// <summary>game.gd:1375-1428 _lab_knock: plain roll, dash, dash into a braced ball, head-on dash.</summary>
        void LabKnock(double dt)
        {
            var host = BallOf(1);
            var dummy = BallOf(920);
            if (host == null || dummy == null)
            {
                LabM["FAIL"] = "missing balls";
                LabDone = true;
                return;
            }
            var tries = new[] { "plain", "dash", "braced", "headon" };
            int step = (int)(long)_lab["step"]!;
            if (step >= tries.Length)
            {
                double plain = (double)LabM["plain"]!, dash = (double)LabM["dash"]!, braced = (double)LabM["braced"]!;
                if (dash < 3.5) LabM["FAIL"] = "dash hit too weak";
                else if (dash < plain * 1.25) LabM["FAIL"] = "dash isn't stronger than a plain bump";
                else if (braced > dash * 0.6) LabM["FAIL"] = "bracing doesn't help";
                LabDone = true;
                return;
            }
            string kind = tries[step];
            double t = (double)_lab["t"]! + dt;
            _lab["t"] = t;
            if (t < 0.05)
            {
                Place(host, new Vec3(-5.5f, (float)(Ball.BallR + 0.05), 0));
                Place(dummy, new Vec3(kind != "headon" ? 0.5f : 4.5f, (float)(Ball.BallR + 0.05), 0));
                _lab["hit_at"] = -1.0;
                _lab["dashed"] = false;
                _lab["_punched"] = false;
                S.Balls[host.Eid].DashCd = 0.0;
                S.Balls[dummy.Eid].DashCd = 0.0;
                return;
            }
            int hb = 0;
            if (kind != "plain" && !(bool)_lab["dashed"]! && Vec3.Distance(dummy.Position, host.Position) < 3.2f)
            {
                hb = 4;
                _lab["dashed"] = true;
            }
            Game.Inputs[1] = new InputFrame { Move = new Vec2(1, 0), Held = (Buttons)hb, CamOrigin = GdVec.Inf };
            Game.Inputs[920] = new InputFrame { Move = kind == "headon" ? new Vec2(-1, 0) : Vec2.Zero, Held = (Buttons)(kind == "braced" ? 2 : 0), CamOrigin = GdVec.Inf };
            double hitAt = (double)_lab["hit_at"]!;
            // (game.gd:1404: touching. In PhysX a 13 m/s dash and the punch have the balls apart again by the time the lab
            // looks; the punch that fired between them this tick counts as the touch.)
            if (hitAt < 0.0 && (Vec3.Distance(dummy.Position, host.Position) < Ball.BallR * 2.0 + 0.1 || (_lab.Get("_punched", false) is bool pu && pu)))
            {
                _lab["hit_at"] = hitAt = t;
                LabM[kind + "_closing"] = Math.Round((double)host.Velocity.Length(), 2);
                _lab["from"] = kind != "headon" ? dummy.Position : host.Position;
            }
            if (hitAt >= 0.0)
            {
                if (t - hitAt > 0.5)
                {
                    var moved = (kind != "headon" ? dummy.Position : host.Position) - (Vec3)_lab["from"]!;
                    LabM[kind] = Math.Round((double)new Vec2(moved.X, moved.Z).Length(), 2);
                    _lab["step"] = (long)(step + 1);
                    _lab["t"] = 0.0;
                }
            }
            else if (t > 4.0)
            {
                LabM[kind] = 0.0;
                _lab["step"] = (long)(step + 1);
                _lab["t"] = 0.0;
            }
        }

        /// <summary>game.gd:1431-1458 _lab_pies: a pie thrown by the (knocked-out) host hits a still ball.</summary>
        void LabPies(double dt)
        {
            var dummy = BallOf(920);
            if (dummy == null)
            {
                LabM["FAIL"] = "no ball";
                LabDone = true;
                return;
            }
            double t = (double)_lab["t"]! + dt;
            _lab["t"] = t;
            if ((long)_lab["step"]! == 0)
            {
                var ro = Sync();
                if (S.BallOf.Has(1) && ro.Bodies.TryGetValue(1, out var hb))
                {
                    M.DropBall(S, 1, _calls);
                    M.ToLawn(S, hb, Game.Rng, _calls);
                    Apply();
                }
                Place(dummy, new Vec3(0, (float)(Ball.BallR + 0.05), 0));
                var from = ToWorld(new Vec3(-4.0f, (float)(Ball.BallR + 0.6), 0));
                var aim = Vec3.Normalize(dummy.Position - from);
                var d = Pie();
                var vel = aim * 13.0f;
                d["vel"] = L(vel.X, vel.Y, vel.Z);
                var pie = ((GameSession)Game).SpawnAt("prop", from, Quat.Identity, d);
                pie.Meta["last_toucher"] = 1L;
                _lab["step"] = 1L;
                _lab["t"] = 0.0;
                _lab["max"] = 0.0;
                return;
            }
            Game.Inputs.Remove(920);
            _lab["max"] = Math.Max((double)_lab["max"]!, HSpeed(dummy));
            if (t > 1.2)
            {
                int pies = 0;
                foreach (var pile in S.Piles) pies += pile.Count;
                LabM["ball_speed"] = Math.Round((double)_lab["max"]!, 2);
                LabM["credited"] = (long)S.PieBallHits.Get(1, 0.0);
                LabM["lawn_pies"] = (long)pies;
                if ((double)_lab["max"]! < 4.0) LabM["FAIL"] = "a pie barely moves a ball";
                else if (S.PieBallHits.Get(1, 0.0) != 1) LabM["FAIL"] = "the pie hit wasn't credited";
                LabDone = true;
            }
        }
    }
}
