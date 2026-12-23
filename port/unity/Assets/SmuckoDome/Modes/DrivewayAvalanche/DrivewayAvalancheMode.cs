using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.DrivewayAvalanche;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.DrivewayAvalanche.AvalancheRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.DrivewayAvalanche
{
    /// <summary>
    /// games/driveway_avalanche/game.gd on RoundModeBase (wave 2, 1 vs All). The rules are Core AvalancheRules; this
    /// class builds the hill (a tilted slab, the landing, the garage, cover), feeds the rules the bodies and the junk,
    /// applies what they ask (junk spawns with reserved eids, despawns, knocks, forces, impulses, respawns, calls,
    /// end_round), rewrites the IT's input (_it_inputs: its buttons belong to the junk pile), aims along the IT's
    /// camera with a ray (_aim_point), and runs the bots (_bot_it / _bot_climber, engine side: not in Core) and the
    /// labs (da_hit, da_top, da_match, da_scale, da_rules).
    /// TODO-L2: models (sedan, hedge, bushes, tree), boards / paint / hints, fence lines on the retaining walls, the
    /// demo avalanche for a solo host, the roll guide and the client state (_broadcast_state), sounds and fx, prompts.
    /// </summary>
    public sealed partial class DrivewayAvalancheMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "driveway_avalanche",
            Name = "JUNKYARD HILL",
            Type = MatchFormat.OneVsAll,
            Quick = true,
            MinPlayers = 3,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Climbers: get up the hill and tag whoever is IT. IT: send the scrap down and hold out.",
                How = new[]
                {
                    "Climbers: reach the top and tag the IT ({slap} or bump). One tag wins the round for every climber.",
                    "Scrap bowls you over and you slide back. Get behind the wreck and the sheet metal; {grab} catches a drum, a tyre or a buoy.",
                    "IT: {slap} sends scrap where you look, {use} picks OIL DRUM / TYRE / BUOY / ENGINE BLOCK, {grab} drops the FRIDGE; {slap} shoves a climber who reaches you.",
                    "The IT wins if the clock (45 s) runs out. 3 rounds, IT points.",
                },
                Tip = "The fridge with the skull takes its whole lane. Everyone sees it coming. Nobody moves anyway.",
                Team = "1 vs All",
            },
            ShotCam = "13,15,24,0,5,-6",
            Settings = new[]   // game.gd META "settings"
            {
                new GdDict<string, object?> { ["use"] = "it", ["label"] = "IT", ["applies"] = "level",
                    ["choices"] = new List<object?> { new List<object?> { "fair", "FAIR TURNS" }, new List<object?> { "random", "RANDOM" } },
                    ["help"] = "Who stands at the top: fewest turns first, or anyone." },
                new GdDict<string, object?> { ["use"] = "rounds",
                    ["choices"] = new List<object?> { new List<object?> { 1L, "1 ROUND" }, new List<object?> { 3L, "3 ROUNDS" }, new List<object?> { 5L, "5 ROUNDS" } },
                    ["help"] = "Every round has a new IT; points add up over all of them." },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "da_hit", "da_top", "da_match", "da_scale", "da_rules", "driveway_avalanche_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        // game.gd:116-121 colours, :124-128 bot routes [x, z, cover?]
        static readonly Rgba Concrete = new Rgba(0.66f, 0.64f, 0.6f), Siding = new Rgba(0.86f, 0.8f, 0.68f), Trim = new Rgba(0.95f, 0.95f, 0.92f),
            Stone = new Rgba(0.55f, 0.52f, 0.48f), HedgeGreen = new Rgba(0.2f, 0.45f, 0.2f), GrassC = new Rgba(0.36f, 0.62f, 0.28f),
            WhiteC = new Rgba(0.95f, 0.95f, 0.95f), DarkWoodC = new Rgba(0.32f, 0.2f, 0.12f);
        static readonly Rgba[] BallCols = { new Rgba(1.0f, 0.35f, 0.4f), new Rgba(0.3f, 0.6f, 1.0f), new Rgba(1.0f, 0.85f, 0.2f), new Rgba(0.4f, 0.85f, 0.45f) };
        static readonly Rgba[] BinCols = { new Rgba(0.2f, 0.45f, 0.25f), new Rgba(0.2f, 0.3f, 0.6f), new Rgba(0.35f, 0.35f, 0.38f) };
        static readonly (double X, double Z, bool Cover)[][] Routes =
        {
            new[] { (0.9, 11.0, false), (0.6, 0.0, false), (0.3, -9.0, false), (0.0, -14.5, false) },
            new[] { (-1.9, 6.6, true), (-4.9, 2.0, false), (-5.6, -8.0, false), (-3.0, -14.5, false) },
            new[] { (5.6, 11.5, false), (6.2, 4.6, true), (6.2, -2.0, true), (6.4, -9.2, true), (6.4, -11.4, false), (4.5, -14.5, false) },
        };
        static readonly double[][] FenceRuns = { new[] { 10.5, 5.2 }, new[] { 4.2, -1.3 }, new[] { -2.3, -8.0 } };
        static readonly Vec2[] Bushes = { new Vec2(5.4f, 9.0f), new Vec2(7.0f, 6.2f), new Vec2(5.2f, 2.8f), new Vec2(6.9f, -0.6f), new Vec2(5.0f, -4.2f), new Vec2(6.8f, -7.0f) };
        static readonly Vec3 CarAt = new Vec3(-1.9f, 0, 3.0f);
        const double HedgeZ = -10.2;

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : Game.Roster.Lab;

        public readonly DaState S = new DaState();
        readonly DaRoster _r = new DaRoster();
        readonly List<int> _bots = new List<int>();
        readonly GdDict<int, InputFrame> _itWritten = new GdDict<int, InputFrame>();
        readonly GdDict<int, Brain> _bs = new GdDict<int, Brain>();
        GameObject? _pen;
        double _botT;
        // labs
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        double _llT, _labZ0;

        sealed class Brain
        {
            public int Route, Wp;
            public double Wait, Stuck, Side;
            public Vec3 Last;
        }

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundTime;
            SpawnCenter = new Vec3(0, 1.0f, 18.0f);
            KillY = -6.0;
            MoveProfile = "party";
            Rounds.PickItsInstead = LabIts;
            Rounds.BeforeEndRound = BeforeEnd;
            Rounds.AfterEndRound = AfterEnd;
        }

        // ================================================================== the level (every peer, game.gd:200-316)

        public override void BuildStatic()
        {
            PickSetup();
            // wall_in(-23..23, -29..27, 55): four tall player-only barriers
            for (int i = 0; i < 4; i++)
            {
                bool x = i < 2;
                float sgn = i % 2 == 0 ? -1f : 1f;
                var pos = x ? new Vec3(sgn * 23.5f, 21.5f, -1f) : new Vec3(0, 21.5f, sgn < 0 ? -29.5f : 27.5f);
                var size = x ? new Vec3(1, 55, 58) : new Vec3(48, 55, 1);
                Build.Barrier(transform, size, pos);
            }
            float HX = (float)R.HalfX, RISE = (float)R.Rise, LEN = (float)R.Len, ZBOT = (float)R.ZBot, ZTOP = (float)R.ZTop,
                LB = (float)R.LandBack, SZ = (float)R.StreetZ, DH = (float)R.DriveHalf;
            float slope = (float)Math.Sqrt(LEN * LEN + RISE * RISE);
            Build.Box(transform, new Vec3(HX * 2 + 30, 1, SZ - ZBOT + 8), new Vec3(0, -0.5f, (ZBOT + SZ) * 0.5f + 2), GrassC);
            Build.Box(transform, new Vec3(HX * 2 + 30, 0.05f, 5.5f), new Vec3(0, 0.025f, 18.6f), new Rgba(0.3f, 0.3f, 0.32f), default, false);
            Build.Box(transform, new Vec3(DH * 2, 0.06f, 2.2f), new Vec3(0, 0.03f, 16.0f), Concrete, default, false);
            Build.Surround(transform, new Vec3(0, 0, -3.0f), new Vec2(HX + 0.6f, 24.0f), 23, "swe");
            // The hill: one thick slab (its top face is the slope), tilted about x.
            var frame = new GameObject("slope_frame");
            frame.transform.SetParent(transform, false);
            frame.transform.localPosition = new Vec3(0, RISE * 0.5f, 0).ToUnity();
            frame.transform.localRotation = Quat.CreateFromAxisAngle(Vec3.UnitX, (float)R.Ang()).ToUnity();
            var ft = frame.transform;
            Build.Box(ft, new Vec3(HX * 2, 3.0f, slope), new Vec3(0, -1.5f, 0), GrassC);
            Build.Box(ft, new Vec3(DH * 2, 0.04f, slope), new Vec3(0, 0.02f, 0), Concrete, default, false);
            foreach (float lx in new[] { -1.2f, 1.2f })
                for (float k = -slope * 0.5f + 1.0f; k < slope * 0.5f - 1.0f; k += 2.6f)
                    Build.Box(ft, new Vec3(0.12f, 0.02f, 1.2f), new Vec3(lx, 0.05f, k), WhiteC, default, false);
            // Cover: the parked car (a box until the model library), the fence runs, the hedge, the bushes.
            float cz = (float)R.Lz(CarAt.Z);
            Build.Collider(ft, new Vec3(1.9f, 1.35f, 4.2f), new Vec3(CarAt.X, 0.68f, cz));
            if (Build.Draws)
                Build.Box(ft, new Vec3(1.9f, 1.3f, 4.2f), new Vec3(CarAt.X, 0.65f, cz), new Rgba(0.75f, 0.2f, 0.2f), default, false);
            foreach (var run in FenceRuns)
            {
                float z0 = (float)R.Lz(run[0]), z1 = (float)R.Lz(run[1]);
                Build.FenceWall(ft, new Vec3(0.2f, 1.2f, Math.Abs(z0 - z1)), new Vec3((float)R.FenceX, 0.6f, (z0 + z1) * 0.5f));
            }
            foreach (var seg in new[] { new[] { R.FenceX + 0.1, 5.9 }, new[] { 6.9, R.HalfX } })
            {
                float w = (float)(seg[1] - seg[0]), cx = (float)((seg[0] + seg[1]) * 0.5);
                Build.Collider(ft, new Vec3(w, 1.5f, 0.9f), new Vec3(cx, 0.75f, (float)R.Lz(HedgeZ)));
                if (Build.Draws)
                    Build.Box(ft, new Vec3(w, 1.5f, 0.9f), new Vec3(cx, 0.75f, (float)R.Lz(HedgeZ)), HedgeGreen, default, false);
            }
            foreach (var b in Bushes)   // (upright, world space: ModelHull.solid's fallback post)
            {
                var bp = R.SlopePos(b.X, b.Y);
                Build.Collider(transform, new Vec3(0.9f, 1.6f, 0.9f), bp + new Vec3(0, 0.5f, 0));
                if (Build.Draws)
                    Build.Cyl(transform, 0.5, 1.1, bp + new Vec3(0, 0.4f, 0), HedgeGreen, default, false);
            }
            var tp = R.SlopePos(-6.2, -3.5);
            Build.Cyl(transform, 0.3, 3.0, tp + new Vec3(0, 1.0f, 0), DarkWoodC);
            var hp = R.SlopePos(-6.6, 7.5);
            Build.Cyl(transform, 0.08, 3.4, hp + new Vec3(0, 1.4f, 0), new Rgba(0.3f, 0.3f, 0.32f));
            for (int k = 0; k < 2; k++)
                Build.Box(transform, new Vec3(0.65f, 1.0f, 0.65f), R.SlopePos(-5.5 + k * 0.8, 13.4) + new Vec3(0, 0.4f, 0), BinCols[k]);
            // The top: the landing block, the garage and the house, the back wall.
            Build.Box(transform, new Vec3(HX * 2, RISE, -(LB - ZTOP) + 8.0f), new Vec3(0, RISE * 0.5f, (ZTOP + LB - 8.0f) * 0.5f), Concrete);
            Build.Box(transform, new Vec3(10.0f, 4.0f, 6.0f), new Vec3(-2.0f, RISE + 2.0f, LB - 3.0f), Siding);
            Build.Box(transform, new Vec3(6.0f, 7.0f, 6.0f), new Vec3(6.0f, RISE + 3.5f, LB - 3.0f), new Rgba(0.7f, 0.78f, 0.86f));
            Build.Box(transform, new Vec3(HX * 2, 6.0f, 0.4f), new Vec3(0, RISE + 3.0f, LB - 6.2f), Siding);
            if (Build.Draws)
                Build.Box(transform, new Vec3(4.2f, 2.8f, 0.08f), new Vec3(-2.0f, RISE + 1.4f, LB + 0.03f), Trim, default, false);
            // The sides: stepped stone walls (looks), the invisible walls that keep junk and people on the hill, the curb.
            if (Build.Draws)
                for (float z = ZBOT; z > LB - 6.0f; z -= 2.0f)
                {
                    float h = (float)R.SurfaceY(z - 1.0) + 0.3f;
                    foreach (float sx in new[] { -1f, 1f })
                        Build.Box(transform, new Vec3(0.5f, h, 2.0f), new Vec3(sx * (HX + 0.25f), h * 0.5f, z - 1.0f), Stone, default, false);
                }
            foreach (float sx in new[] { -1f, 1f })
                Build.Collider(transform, new Vec3(0.4f, RISE + 8.0f, SZ - LB + 8.0f), new Vec3(sx * (HX + 0.2f), (RISE + 8.0f) * 0.5f - 1.0f, (SZ + LB) * 0.5f));
            Build.Collider(transform, new Vec3(HX * 2 + 1.0f, 1.2f, 0.4f), new Vec3(0, 0.6f, SZ + 0.2f));
            Build.FenceWall(transform, new Vec3(HX * 2, 1.2f, 0.2f), new Vec3(0, 0.6f, SZ + 0.5f));
            Build.Barrier(transform, new Vec3(HX * 2, 4.0f, 0.3f), new Vec3(0, 2.0f, SZ + 0.5f));
        }

        // ================================================================== what's seen

        readonly JunkLooks _looks = new JunkLooks();

        public override void ClientFrame(double dt)
        {
            base.ClientFrame(dt);
            _looks.Frame(Game);
            PickFrame((float)dt);
        }

        // ================================================================== the rules' view (server)

        DaRoster Sync()
        {
            _r.Its = new List<int>(ItIds());
            _r.Everyone = Everyone();
            _r.Benched.Clear();
            var seen = new HashSet<int>();
            foreach (var kv in Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null) continue;
                seen.Add(kv.Key);
                if (!InRound(kv.Key))
                    _r.Benched.Add(kv.Key);
                if (!_r.Bodies.TryGetValue(kv.Key, out var b))
                    _r.Bodies[kv.Key] = b = new DaBody { Pid = kv.Key };
                b.PName = p.PName;
                b.Pos = p.Position;
                b.Vel = p.Velocity;
                b.AngVel = p.AngularVelocity;
                b.Mass = p.Mass;
                if (p is PlayerBody pb)
                {
                    b.Aim = pb.Aim;
                    b.Knocked = pb.Knocked;
                    b.SlapCd = pb.SlapCooldown;
                    b.SlapAnim = pb.SlapAnim;
                    b.Facing = pb.Facing;
                    b.GrabJunk = pb.GrabTarget is IEntity ge ? ge.Eid : 0;
                }
            }
            foreach (var k in _r.Bodies.Keys())
                if (!seen.Contains(k))
                    _r.Bodies.Remove(k);
            _r.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _r.Names[kv.Key] = kv.Value.Name;
            foreach (var kv in S.Things)
            {
                var o = kv.Value;
                if (Game.Entities.TryGetValue(kv.Key, out var e) && e is EntityBase eb && eb.Valid)
                {
                    o.Pos = eb.Position;
                    o.Vel = eb.Velocity;
                    o.AxisX = Vec3.Transform(Vec3.UnitX, eb.Rotation);
                    o.Grabbers = eb.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : 0;
                    o.Dead = false;
                }
                else
                    o.Dead = true;
            }
            return _r;
        }

        /// <summary>Write back what the rules changed on the bodies, then do the engine calls in order.</summary>
        void Apply(GdDict<int, (Vec3 P, Vec3 V, Vec3 W, double Cd, double Anim, Vec3 F)>? before = null)
        {
            var gs = (GameSession)Game;
            if (before != null)
                foreach (var b in _r.Bodies.Values())
                {
                    if (!before.TryGetValue(b.Pid, out var o) || !Game.PlayersByPeer.TryGetValue(b.Pid, out var p) || p == null)
                        continue;
                    if (b.Pos != o.P) p.Position = b.Pos;
                    if (b.Vel != o.V) p.Velocity = b.Vel;
                    if (b.AngVel != o.W) p.AngularVelocity = b.AngVel;
                    if (p is PlayerBody pb)
                    {
                        if (b.SlapCd != o.Cd) pb.SlapCooldown = b.SlapCd;
                        if (b.SlapAnim != o.Anim) pb.SlapAnim = b.SlapAnim;
                        if (b.Facing != o.F) pb.Facing = b.Facing;
                    }
                }
            var log = new List<DaCall>(S.Log);
            S.Log.Clear();
            foreach (var c in log)
            {
                Game.PlayersByPeer.TryGetValue(c.A, out var p);
                switch (c.Kind)
                {
                    case "spawn":
                        SpawnJunk(gs, c);
                        break;
                    case "despawn":
                        gs.Despawn(c.A);
                        break;
                    case "say":
                        Game.Announce(JunkLooks.Say(c.Text), c.Big);
                        break;
                    case "knock":
                        if (p is PlayerBody kb) kb.Knock(c.X);
                        break;
                    case "force":
                        if (p is EntityBase fe) fe.ApplyCentralForce(c.V);
                        break;
                    case "imp":
                        if (p != null) p.ApplyCentralImpulse(c.V);
                        break;
                    case "respawn":
                        if (p != null) Respawn(p, c.V);
                        break;
                    case "end":
                        var w = c.W ?? new List<int>();
                        EndRound(w);
                        break;
                }
            }
        }

        GdDict<int, (Vec3 P, Vec3 V, Vec3 W, double Cd, double Anim, Vec3 F)> Snapshot()
        {
            var d = new GdDict<int, (Vec3, Vec3, Vec3, double, double, Vec3)>();
            foreach (var b in _r.Bodies.Values())
                d[b.Pid] = (b.Pos, b.Vel, b.AngVel, b.SlapCd, b.SlapAnim, b.Facing);
            return d;
        }

        /// <summary>game.gd:695-704 + _junk_data (:721-750): the prop for a rolled piece, its spin, no collisions with its IT.</summary>
        void SpawnJunk(GameSession gs, DaCall c)
        {
            if (!S.Things.TryGetValue(c.A, out var o))
                return;
            var dir = c.V2.LengthGd() > 0.01f ? Vec3.Normalize(new Vec3(c.V2.X, 0, c.V2.Z)) : GdVec.Back;
            var rot = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)Math.Atan2(-dir.X, -dir.Z));   // Basis.looking_at(dir, UP)
            var d = JunkData(o.Kind, o.Colour);
            d["life"] = R.JunkLife;
            d["junk"] = o.Kind + ":" + Math.Max(o.Colour, 0);   // (what it looks like: JunkLooks)
            var e = (EntityBase)gs.SpawnAs(c.A, "prop", c.V, rot, d);
            e.Velocity = c.V2;
            e.AngularVelocity = o.Spin;
            if (o.By != 0 && Game.PlayersByPeer.TryGetValue(o.By, out var it) && it is Component ic)
                foreach (var a in e.GetComponentsInChildren<Collider>())
                    foreach (var b in ic.GetComponentsInChildren<Collider>())
                        Physics.IgnoreCollision(a, b);
        }

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B);
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }

        /// <summary>game.gd:721-750 _junk_data (the colour index was drawn by the rules).</summary>
        static GdDict<string, object?> JunkData(string kind, int colour)
        {
            switch (kind)
            {
                case "bin":
                {
                    var c = BinCols[Math.Max(colour, 0) % BinCols.Length];
                    return P(("name", ""), ("mass", 8.0), ("fragility", 0.0), ("bounce", 0.2), ("friction", 0.5), ("adamp", 0.1), ("parts", new List<object?>
                    {
                        P(("shape", "cyl"), ("radius", 0.4), ("height", 1.0), ("rot", L(0, 0, 90)), ("color", C(c))),
                    }));
                }
                case "tyre":
                    return P(("name", ""), ("mass", 6.0), ("fragility", 0.0), ("bounce", 0.55), ("friction", 0.8), ("adamp", 0.1), ("parts", new List<object?>
                    {
                        P(("shape", "cyl"), ("radius", 0.45), ("height", 0.32), ("rot", L(0, 0, 90)), ("color", L(0.1, 0.1, 0.11))),
                    }));
                case "ball":
                {
                    var c = BallCols[Math.Max(colour, 0) % BallCols.Length];
                    return P(("name", ""), ("mass", 1.2), ("fragility", 0.0), ("bounce", 0.8), ("friction", 0.4), ("damp", 0.25), ("parts", new List<object?>
                    {
                        P(("shape", "sphere"), ("radius", 0.55), ("color", C(c))),
                    }));
                }
                case "grill":
                    return P(("name", ""), ("mass", 25.0), ("fragility", 0.0), ("bounce", 0.15), ("friction", 0.5), ("nograb", true), ("parts", new List<object?>
                    {
                        P(("shape", "box"), ("size", L(0.9, 0.7, 0.6)), ("color", L(0.14, 0.14, 0.15))),
                    }));
                default:   // fridge, lying on its back, tumbling end over end like a log
                    return P(("name", "FRIDGE"), ("mass", 60.0), ("fragility", 0.0), ("bounce", 0.1), ("friction", 0.12), ("adamp", 0.1), ("nograb", true), ("parts", new List<object?>
                    {
                        P(("shape", "box"), ("size", L(1.9, 0.8, 0.85)), ("color", L(0.96, 0.96, 0.93))),
                    }));
            }
        }

        /// <summary>game.gd:411-426 _aim_point: where the IT's aim ray (from its head, world layer, past the ITs) hits.</summary>
        Vec3 AimPoint(DaBody p, Vec3 a)
        {
            var head = p.Pos + Vec3.UnitY * 0.9f;
            if (a.LengthGd() < 0.1f)
                a = new Vec3(0, -0.35f, 1);
            a = Vec3.Normalize(a);
            var hits = new RaycastHit[16];
            int n = ((GameSession)Game).PhysicsScene.Raycast(head.ToUnity(), a.ToUnity(), hits, 60f, PhysicsLayers.UnityMaskOf(1u), QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vec3? at = null;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                var ent = h.collider.GetComponentInParent<EntityBase>();
                if (ent is IPlayer ip && _r.Its.Contains(ip.PeerId))
                    continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    at = h.point.ToGd();
                }
            }
            return at ?? head + a * 60.0f;
        }

        // ================================================================== round machine hooks (game.gd:429-611)

        public override void ServerStart()
        {
            switch (Lab)
            {
                case "da_hit": case "da_top": LabBots(1); break;
                case "da_match": LabBots(3); break;
                case "da_scale": LabBots(11); break;
                case "da_rules": LabBots(2); break;
            }
            _pen = Build.Barrier(transform, new Vec3((float)R.HalfX * 2, 4.0f, 0.3f), new Vec3(0, 2.0f, (float)R.PenZ));
            base.ServerStart();
        }

        void LabBots(int n)
        {
            var gs = (GameSession)Game;
            for (int k = 0; k < n; k++)
            {
                int pid = 900 + k;
                var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Bot" + "ABCDEFGHIJK"[k] };
                gs.SpawnAt("player", R.StreetSpot(k + 1), Quat.Identity, d);
                _bots.Add(pid);
            }
        }

        /// <summary>game.gd:451-460 _pick_its: the labs pick the IT (da_hit / da_top: BotA; da_rules: the host); null = the
        /// default pick.</summary>
        List<int>? LabIts() => Lab == "da_hit" || Lab == "da_top" ? new List<int> { 900 } : Lab == "da_rules" ? new List<int> { 1 } : null;

        /// <summary>game.gd:589-598 end_round, before super: count the side that won (every end, the clock's too; Core
        /// EndRound already counted a tag and set "post").</summary>
        void BeforeEnd(List<int> winners)
        {
            if (S.Phase != "play")
                return;
            bool itWon = winners.Count > 0 && Rounds.Its.Contains(winners[0]);
            S.SideWins[itWon ? 1 : 0] += 1;
            S.Phase = "post";
        }

        /// <summary>game.gd:599 end_round, after super: the labs (match points counted by now).</summary>
        void AfterEnd(List<int> winners) => LabRoundEnd(winners, winners.Count > 0 && Rounds.Its.Contains(winners[0]));

        public override List<int> TimeoutWinners() => R.TimeoutWinners(Sync());   // deliberate: the IT wins on the clock (game.gd header)

        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(Sync(), pid, i);
        public override Vec3 SpawnPoint(int pid, int idx) => RoundSpawn(pid, idx);
        public override Vec3? BenchSpot(IPlayer p) => R.BenchSpot();

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (InRound(p.PeerId))
                Respawn(p, RoundSpawn(p.PeerId, Players().Count));
        }

        public override void OnPlayerFell(IPlayer p)
        {
            var ro = Sync();
            if (ro.Bodies.TryGetValue(p.PeerId, out var b))
                R.OnPlayerFell(S, ro, b, Game.Rng);
            Apply();
        }

        public override void SetupRound(int n)
        {
            ClearJunk();
            S.Imm.Clear();
            S.Slide.Clear();
            _bs.Clear();
            S.Phase = "play";
            R.SetupIts(S, Sync());
        }

        void ClearJunk()
        {
            foreach (int id in S.Junk)
                Game.Despawn(id);
            S.Junk.Clear();
            S.Things.Clear();
        }

        /// <summary>game.gd:509-522 _ensure_its: round 1 is set up before anyone has spawned (outside labs).</summary>
        void EnsureIts()
        {
            if (Phase == RoundPhase.Done || Phase == RoundPhase.Post)
                return;
            if (ItIds().Count == 0 && Everyone().Count >= 2)
            {
                PickIts();
                R.SetupIts(S, Sync());
                ClearJunk();
                int i = 0;
                foreach (var p in Players())
                    Respawn(p, RoundSpawn(p.PeerId, i++) + new Vec3(0, 0.3f, 0));
                Game.Announce("AT THE TOP: " + string.Join(", ", ItIds().ConvertAll(PNameOf)), true);
            }
            else if (Phase == RoundPhase.Play && ItIds().Count > 0 && R.PresentIts(Sync()).Count == 0 && !Lab.StartsWith("da_", StringComparison.Ordinal))
            {
                var w = R.CrowdIds(_r);
                R.EndRound(S, _r, w);   // the IT left
                Apply();
            }
        }

        public override void ServerTick(double dt)
        {
            EnsureIts();
            if (_pen != null)
                _pen.GetComponent<Collider>().enabled = Phase == RoundPhase.Countdown;
            DriveBots(dt);
            base.ServerTick(dt);
            PickTick();
        }

        /// <summary>round_mode.gd:694-700 _drive_bots (+ game.gd:554-566): the lab bots and the host play by bot_input,
        /// then the labs' own inputs, then the IT's input rewrite.</summary>
        void DriveBots(double dt)
        {
            if (_bots.Count > 0)
            {
                _botT += dt;
                foreach (int pid in _bots)
                    if (BotInput(pid, _botT) is InputFrame f) Game.Inputs[pid] = f;
                if (BotInput(1, _botT) is InputFrame hf) Game.Inputs[1] = hf;
            }
            if (Phase != RoundPhase.Done)
            {
                LabDrive(dt);
                ItInputs();
            }
        }

        /// <summary>game.gd:569-586 _it_inputs: the IT's buttons belong to the junk pile (Core ItInputs); the engine gets
        /// its input without grab, slap or use. A frame we wrote last tick is not fresh input.</summary>
        void ItInputs()
        {
            var ro = Sync();
            var before = Snapshot();
            R.ItInputs(S, ro, pid =>
            {
                if (!Game.Inputs.TryGetValue(pid, out var f) || (_itWritten.TryGetValue(pid, out var w) && w.Equals(f)))
                    return null;
                return ((int)f.Held, f.Aim.LengthGd() > 0.01f ? f.Aim : (Vec3?)null);
            });
            foreach (var kv in S.St)
            {
                if (!ro.Bodies.Has(kv.Key))
                    continue;
                var f = Game.Inputs.TryGetValue(kv.Key, out var cur) ? cur : new InputFrame { CamOrigin = GdVec.Inf };
                f.Held = (Buttons)(kv.Value.RawB & ~(2 | 4 | 8));
                if (kv.Value.RawA is Vec3 ra) f.Aim = ra;
                Game.Inputs[kv.Key] = f;
                _itWritten[kv.Key] = f;
            }
            Apply(before);
        }

        public override void RoundTick(double dt)
        {
            var ro = Sync();
            var before = Snapshot();
            var hits0 = new GdDict<int, int>();
            foreach (var kv in S.Things) hits0[kv.Key] = kv.Value.Hits.Count;
            S.Phase = "play";
            R.RoundTick(S, ro, dt, pid => Game.Inputs.TryGetValue(pid, out var i) ? (int)i.Held : 0, AimPoint, Game.Rng, ((GameSession)Game).ReserveEid);
            foreach (var kv in S.Things)   // (game.gd:790 lab_m["hit_" + kind])
            {
                int d = kv.Value.Hits.Count - hits0.Get(kv.Key, 0);
                if (d > 0) LabM["hit_" + kv.Value.Kind] = (long)LabM.Get("hit_" + kv.Value.Kind, 0L)! + d;
            }
            foreach (var c in S.Log)
                if (c.Kind == "knock" && _bs.TryGetValue(c.A, out var br))
                    br.Wait = 0.0;   // (_bowl: a bot that got bowled stops waiting at cover)
            Apply(before);
            if (S.Phase == "play")
                LabMeasure();
        }

        public override List<string> RoundLines() => new List<string>();

        public override List<string> ExtraResults()
        {
            static GdDict<int, double> D(GdDict<int, long> d) { var o = new GdDict<int, double>(); foreach (var kv in d) o[kv.Key] = kv.Value; return o; }
            var lines = new List<string> { GdFormat.F("Rounds: climbers %d, the top %d", (long)S.SideWins[0], (long)S.SideWins[1]) };
            Award(lines, D(S.Tags), "Summit: %s (tagged the IT %d times)");
            Award(lines, D(S.Bowled), "Bowling league: %s (bowled over %d climbers)");
            Award(lines, D(S.Strikes), "STRIKE: %s (%d strikes)");
            Award(lines, D(S.Catches), "Safe hands: %s (caught %d pieces of scrap)");
            Award(lines, D(S.GotBowled), "Bowling pin: %s (bowled over %d times)", AwardKind.Shame);
            Award(lines, D(S.Fridged), "Fridge magnet: %s (flattened by %d fridges)", AwardKind.Shame);
            return lines;
        }

        // ================================================================== bots (game.gd:1004-1153, engine side)

        static float Flat(Vec3 a, Vec3 b) => new Vec2(a.X - b.X, a.Z - b.Z).Length();

        public override InputFrame? BotInput(int pid, double t)
        {
            var ro = Sync();
            if (!ro.Bodies.TryGetValue(pid, out var p))
                return null;
            return IsIt(pid) ? BotIt(pid, p, t, ro) : BotClimber(pid, p, t, ro);
        }

        static InputFrame In(Vec2 m, Vec3 a, int b) => new InputFrame { Move = m, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf };

        /// <summary>game.gd:1015-1070 _bot_it.</summary>
        InputFrame BotIt(int pid, DaBody p, double t, DaRoster ro)
        {
            var down = Vec3.Normalize(new Vec3(0, -0.35f, 1));
            if (!S.St.TryGetValue(pid, out var s) || Phase != RoundPhase.Play)
                return In(Vec2.Zero, down, 0);
            DaBody? best = null;
            double bz = double.PositiveInfinity;
            int mid = 0;
            var cl = R.Climbers(ro);
            foreach (var c in cl)
            {
                double z = c.Pos.Z + (S.Imm.Get(c.Pid, 0.0) > 0.0 ? 8.0 : 0.0) + Math.Abs(c.Pos.X - p.Pos.X) * 0.3;
                if (c.Pos.Z < R.ZBot && c.Pos.Z > -6.0)
                    mid += 1;
                if (c.Pos.Z < R.ZBot + 1.0 && z < bz)
                {
                    bz = z;
                    best = c;
                }
            }
            if (best == null)
                return In(new Vec2(0, (float)GdMath.Clamp((R.ItZ - p.Pos.Z) * 0.8, -1, 1)), down, 0);
            double dist0 = Flat(best.Pos, p.Pos);
            foreach (var c in cl)
                if (Flat(c.Pos, p.Pos) < R.ShoveR && c.Knocked <= 0.0 && Math.Abs(c.Pos.Y - p.Pos.Y) < 1.6)
                {
                    best = c;
                    break;
                }
            var lead = best.Pos + best.Vel * (float)(GdMath.Clamp(dist0 / 10.0, 0.2, 1.6) * 0.7);
            var head = p.Pos + Vec3.UnitY * 0.9f;
            var a = Vec3.Normalize(lead - head);
            double dist = Flat(best.Pos, p.Pos);
            int want = 0;
            if (dist < 6.0) want = 2;
            else if (dist > 18.0) want = 1;
            else if (GdMath.FMod(t + pid, 9.0) < 2.0) want = 3;
            bool toggle = (long)(t * 30.0) % 2 == 0;
            int b = 0;
            if (dist < R.ShoveR && s.Shove <= 0.0)
            {
                if (toggle) b |= 4;
            }
            else if (s.Sel != want && toggle)
                b |= 8;
            else if (toggle)
            {
                if (s.Cd.Get(R.Menu[s.Sel], 0.0) <= 0.0 && best.Pos.Z < R.ZBot - 0.5)
                    b |= 4;
                if (s.Cd.Get("fridge", 0.0) <= 0.0 && (mid >= 2 || best.Pos.Z < -4.0) && best.Pos.Z < R.ZBot - 2.0)
                    b |= 2;
            }
            double mx = GdMath.Clamp((GdMath.Clamp(best.Pos.X, -6.5, 6.5) - p.Pos.X) * 0.5, -1.0, 1.0);
            double mz = GdMath.Clamp((R.ItZ - p.Pos.Z) * 0.8, -1.0, 1.0);
            if (dist < 3.5)
            {
                var away = p.Pos - best.Pos;
                mx = GdMath.Clamp(away.X, -1.0, 1.0);
                mz = GdMath.Clamp(-0.4 + away.Z * 0.2, -1.0, 1.0);
            }
            return In(new Vec2((float)mx, (float)mz), a, b);
        }

        /// <summary>game.gd:1073-1153 _bot_climber.</summary>
        InputFrame BotClimber(int pid, DaBody p, double t, DaRoster ro)
        {
            if (!_bs.TryGetValue(pid, out var br))
                _bs[pid] = br = new Brain { Route = (pid * 7 + RoundN) % Routes.Length, Last = p.Pos, Side = pid % 2 == 0 ? 1.0 : -1.0 };
            if (Phase != RoundPhase.Play)
                return In(Vec2.Zero, GdVec.Forward, 0);
            var pos = p.Pos;
            const double dt = 0.0167;
            int b = 16;
            var m = Vec2.Zero;
            if (pos.Z < R.ZTop + 1.0 && pos.Y > R.Rise - 1.0)   // up top: go for the IT
            {
                DaBody? tgt = null;
                double td = double.PositiveInfinity;
                foreach (int ip in ro.Its)
                    if (ro.Bodies.TryGetValue(ip, out var it) && Flat(it.Pos, pos) < td)
                    {
                        td = Flat(it.Pos, pos);
                        tgt = it;
                    }
                if (tgt != null)
                {
                    var to0 = tgt.Pos - pos;
                    m = Vec2.Normalize(new Vec2(to0.X, to0.Z));
                    if (td < R.TagSlapR - 0.1 && (long)(t * 20.0) % 2 == 0)
                        b |= 4;
                    return In(m, new Vec3(m.X, 0, m.Y), b);
                }
            }
            var route = Routes[br.Route];
            int wi = Math.Min(br.Wp, route.Length - 1);
            while (wi > 0 && route[wi - 1].Z < pos.Z - 1.5)
                wi -= 1;
            br.Wp = wi;
            var wp = route[wi];
            var to = new Vec3((float)wp.X - pos.X, 0, (float)wp.Z - pos.Z);
            DaJunk? threat = null;
            double tdist = double.PositiveInfinity;
            foreach (int id in S.Junk)
            {
                if (!S.Things.TryGetValue(id, out var o) || o.Dead || o.Vel.Z < 1.0f)
                    continue;
                double dz = pos.Z - o.Pos.Z, dx = pos.X - o.Pos.X;
                double w = o.Kind == "fridge" ? 1.6 : 1.0;
                if (dz > -0.5 && dz < 9.0 && Math.Abs(dx - o.Vel.X / Math.Max(o.Vel.Z, 1.0) * dz) < w && dz < tdist)
                {
                    tdist = dz;
                    threat = o;
                }
            }
            if (to.LengthGd() < 0.8f && wi < route.Length - 1)
            {
                if (wp.Cover && threat != null && br.Wait < 1.5)
                    br.Wait += dt;
                else
                {
                    br.Wait = 0.0;
                    br.Wp = wi + 1;
                }
            }
            else
                m = Vec2.Normalize(new Vec2(to.X, to.Z));
            if (threat != null && !(wp.Cover && to.LengthGd() < 0.8f))
            {
                double dx2 = pos.X - threat.Pos.X;
                double side = Math.Abs(dx2) > 0.2 ? Math.Sign(dx2) : br.Side;
                if (Math.Abs(pos.X + side * 1.5) > R.HalfX - 0.6)
                    side = -side;
                m = Vec2.Normalize(new Vec2((float)side, -0.2f));
            }
            br.Stuck += dt;
            if (br.Stuck > 1.5)
            {
                if (Vec3.Distance(pos, br.Last) < 0.6f && m.Length() > 0.1f)
                {
                    m = new Vec2(-m.Y, m.X) * (float)br.Side;
                    b |= 1;
                    br.Side = -br.Side;
                }
                br.Stuck = 0.0;
                br.Last = pos;
            }
            return In(m, Vec3.Normalize(new Vec3(m.X, -0.1f, m.Length() > 0.1f ? m.Y : -1.0f)), b);
        }

        // ================================================================== labs (game.gd:1156-1313)

        void LabDrive(double dt)
        {
            if (Lab == "da_rules")
            {
                LabRules(dt);
                return;
            }
            if (!Lab.StartsWith("da_", StringComparison.Ordinal) || Phase != RoundPhase.Play)
            {
                if (Lab == "da_hit" || Lab == "da_top")
                {
                    Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
                    foreach (int pid in _bots)
                        Game.Inputs[pid] = In(Vec2.Zero, Vec3.Zero, 0);
                }
                return;
            }
            if (!Game.PlayersByPeer.TryGetValue(1, out var host) || host == null || !Game.PlayersByPeer.TryGetValue(900, out var it) || it == null)
                return;
            bool first = _llT == 0.0;
            _llT += dt;
            switch (Lab)
            {
                case "da_hit":
                {
                    Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
                    if (first)
                    {
                        Respawn(host, R.SlopePos(0.0, 0.0) + Vec3.UnitY);
                        Respawn(it, new Vec3(0, (float)R.Rise + 1.0f, (float)R.ItZ));
                        _labZ0 = 0.0;
                    }
                    if (_llT > 4.5 && _llT < 4.55)
                    {
                        Respawn(host, R.SlopePos(0.0, 0.0) + Vec3.UnitY);
                        S.Imm.Clear();
                        S.Slide.Clear();
                        LabM["_z1"] = (double)host.Position.Z;
                    }
                    var aim = Vec3.Normalize(host.Position - (it.Position + Vec3.UnitY * 0.9f));
                    int bb = 0;
                    if (_llT > 0.4 && _llT < 0.45) bb = 4;        // bin
                    else if (_llT > 4.8 && _llT < 4.85) bb = 2;   // fridge
                    Game.Inputs[900] = In(Vec2.Zero, aim, bb);
                    break;
                }
                case "da_top":
                {
                    if (first)
                    {
                        Respawn(host, new Vec3(2.5f, (float)R.Rise + 1.0f, (float)R.ZTop + 0.6f));
                        Respawn(it, new Vec3(0, (float)R.Rise + 1.0f, (float)R.ItZ - 1.0f));
                    }
                    Game.Inputs[900] = In(Vec2.Zero, Vec3.Normalize(new Vec3(0, -0.35f, 1)), 0);
                    var to = it.Position - host.Position;
                    Game.Inputs[1] = In(Vec2.Normalize(new Vec2(to.X, to.Z)), Vec3.Zero, 16);
                    if (_llT > 6.0 && !LabDone)
                    {
                        LabM["FAIL"] = "the host never tagged the IT";
                        LabDone = true;
                    }
                    break;
                }
            }
        }

        void LabMeasure()
        {
            if (Lab != "da_hit" || LabDone || !Game.PlayersByPeer.TryGetValue(1, out var host) || !(host is PlayerBody h))
                return;
            double z = h.Position.Z;
            if (_llT < 4.5)
            {
                LabM["bin_knocked"] = (LabM.Get("bin_knocked", false) is bool bk && bk) || h.Knocked > 0.0;
                LabM["bin_slide_m"] = Math.Max((double)LabM.Get("bin_slide_m", 0.0)!, z - _labZ0);
            }
            else if (_llT > 4.6)
            {
                LabM["fridge_knocked"] = (LabM.Get("fridge_knocked", false) is bool fk && fk) || h.Knocked > 0.0;
                LabM["fridge_slide_m"] = Math.Max((double)LabM.Get("fridge_slide_m", 0.0)!, z - (double)LabM.Get("_z1", 0.0)!);
            }
            if (_llT > 4.3 && !LabM.Has("bin_back_up_s") && h.Knocked <= 0.0 && LabM.Get("bin_knocked", false) is bool b2 && b2)
                LabM["bin_back_up_s"] = Math.Round(_llT, 2);
            if (_llT > 10.0)
            {
                LabM["rolls"] = (long)S.TotRolls;
                if (!(bool)LabM["bin_knocked"]! || (double)LabM["bin_slide_m"]! < 2.0 || (long)LabM.Get("hit_bin", 0L)! < 1)
                    LabM["FAIL"] = "the bin didn't bowl the climber over and slide him back";
                else if (!(LabM.Get("fridge_knocked", false) is bool f3 && f3) || (double)LabM.Get("fridge_slide_m", 0.0)! < 2.0 || (long)LabM.Get("hit_fridge", 0L)! < 1)
                    LabM["FAIL"] = "the fridge didn't bowl the climber over";
                LabDone = true;
            }
        }

        string Names(IEnumerable<int> ids) => string.Join(", ", new List<int>(ids).ConvertAll(PNameOf));

        /// <summary>game.gd:1231-1268 _lab_round_end (after the machine has ended the round: match points counted).</summary>
        void LabRoundEnd(List<int> winners, bool itWon)
        {
            if (LabDone)
                return;
            switch (Lab)
            {
                case "da_top":
                    LabM["winner"] = itWon ? "IT" : "climbers";
                    LabM["winners"] = (long)winners.Count;
                    LabM["host_won"] = winners.Contains(1);
                    LabM["tags"] = S.Tags.Get(1, 0L);
                    LabM["t"] = Math.Round(_llT, 2);
                    if (itWon || !winners.Contains(1) || S.Tags.Get(1, 0L) != 1)
                        LabM["FAIL"] = "reaching the top and tagging didn't win the round for the climbers";
                    LabDone = true;
                    break;
                case "da_match":
                    LabM["r" + RoundN] = (itWon ? "IT " + Names(ItIds()) : "climbers") + GdFormat.F(" (%d rolls, %d hits)", (long)S.TotRolls, (long)S.TotHits);
                    if (RoundN >= RoundMachine.Rounds)
                    {
                        var w = Rounds.MatchWinners();
                        LabM["match_winners"] = Names(w);
                        LabM["climber_rounds"] = (long)S.SideWins[0];
                        LabM["top_rounds"] = (long)S.SideWins[1];
                        LabM["rolls"] = (long)S.TotRolls;
                        LabM["hits"] = (long)S.TotHits;
                        long sh = 0;
                        foreach (var v in S.Shoves.Values()) sh += v;
                        LabM["shoves"] = sh;
                        if (w.Count == 0)
                            LabM["FAIL"] = "no match winner";
                        else if (S.TotHits < 3)
                            LabM["FAIL"] = "the junk hardly hit anyone";
                        LabDone = true;
                    }
                    break;
                case "da_scale":
                {
                    double rate = R.Rate(Sync());
                    LabM["players"] = (long)Everyone().Count;
                    LabM["its"] = (long)ItIds().Count;
                    LabM["rate"] = Math.Round(rate, 2);
                    LabM["winner"] = itWon ? "IT" : "climbers";
                    LabM["rolls"] = (long)S.TotRolls;
                    LabM["hits"] = (long)S.TotHits;
                    if (ItIds().Count != 2 || rate > 0.8)
                        LabM["FAIL"] = "12 players should mean two ITs and faster junk";
                    LabDone = true;
                    break;
                }
            }
        }

        /// <summary>game.gd:1272-1313 _lab_rules: shove reach and grace, the junk rate floor, the card.</summary>
        void LabRules(double dt)
        {
            Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
            foreach (int pid in _bots)
                Game.Inputs[pid] = In(Vec2.Zero, Vec3.Zero, 0);
            if (Phase != RoundPhase.Play || LabDone)
                return;
            var ro = Sync();
            if (!ro.Bodies.TryGetValue(1, out var host) || !ro.Bodies.TryGetValue(900, out var b0) || !ro.Bodies.TryGetValue(901, out var b1))
                return;
            bool first = _llT == 0.0;
            _llT += dt;
            var at = new Vec3(0, (float)R.Rise + 1.0f, (float)R.ItZ);
            if (first)
            {
                Respawn(Game.PlayersByPeer[1]!, at);
                Respawn(Game.PlayersByPeer[900]!, at + new Vec3(0, 0, 3.0f));
                Respawn(Game.PlayersByPeer[901]!, at + new Vec3(0.3f, 0, 1.25f));
                return;
            }
            if (_llT < 0.8)
                return;
            S.Imm[901] = 1.0;
            var tImm = R.ShoveTarget(S, ro, host, GdVec.Back);
            S.Imm.Remove(901);
            var tOk = R.ShoveTarget(S, ro, host, GdVec.Back);
            double d0 = Flat(b0.Pos, host.Pos);
            LabM["far_climber_m"] = Math.Round(d0, 2);
            LabM["shove_far_or_immune"] = tImm != null;
            LabM["shove_near"] = tOk == b1;
            LabM["rate_floor"] = R.RateFor(10.0);
            LabM["rate_two"] = R.RateFor(1.0);
            LabM["card_time"] = MetaTable.Card.How[3].Contains(GdFormat.F("(%d s)", (long)R.RoundTime));
            var bad = new List<string>();
            if (tImm != null || tOk != b1 || d0 < R.ShoveR)
                bad.Add("shove range / grace");
            if (Math.Abs(R.RateFor(10.0) - 0.7) > 0.001 || Math.Abs(R.RateFor(1.0) - 1.3) > 0.001)
                bad.Add("junk rate");
            if (!(bool)LabM["card_time"]!)
                bad.Add("card");
            if (bad.Count > 0)
                LabM["FAIL"] = string.Join(", ", bad);
            LabDone = true;
        }
    }
}
