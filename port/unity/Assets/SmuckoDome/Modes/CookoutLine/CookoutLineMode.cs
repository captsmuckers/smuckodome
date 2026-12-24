using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.CookoutLine;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.World;
using SmuckoDome.Game.World.Sets;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.CookoutLine.CookRules;
// Bots: the engine-side stand-in until Core CookBots (P4-CL-05) has bodies; then this alias becomes
// SmuckoDome.Core.Modes.CookoutLine.CookBots for the CL-05 parts (BotThink / BotInput / Fetch stay in the port: CL-06).
using Bots = SmuckoDome.Modes.CookoutLine.CookBotsPort;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.CookoutLine
{
    /// <summary>
    /// games/cookout_line/game.gd (COOKOUT LINE, here DIRTY DINER since 2026-12-23, Teams, best of 3) on RoundModeBase over Core <see cref="CookRules"/>
    /// (cards P4-CL-02..04). Cards: CL-07 (META, the level as primitives, the belt's surface velocity done here per tick:
    /// P4-S-BLD-07 isn't built), CL-08 (server wiring: the rules' state is synced from the entities before each rules call
    /// and their calls / velocity changes applied after, ingredient and tray props, board props, lab bots, filler bots),
    /// CL-09/10 (towers, carry, swipes, slaps: CookoutLineMode.Towers.cs), CL-11 (prompts, the boards' order stacks:
    /// CookoutLineMode.Client.cs), CL-12..16 (labs: CookoutLineMode.Labs.cs). Bots: <see cref="CookBotsPort"/> (engine-side
    /// stand-in for the Core CL-05 stubs, plus CL-06). No mode messages (game.gd has no @rpc): state is in props,
    /// hud() and announce.
    /// What's seen: <see cref="DinerLooks"/>, over the boxes below; they draw themselves only where nothing else does.
    /// </summary>
    public sealed partial class CookoutLineMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "cookout_line",
            Name = "DIRTY DINER",
            Type = MatchFormat.Teams,
            Music = "sporty",
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Two crews, one greasy grill: build the burgers on your order rail and push them through your hatch.",
                How = new[]
                {
                    "{grab} buns and toppings off your belt. Pink meat goes on the grill: serve it brown, not black.",
                    "Hold a piece over your tray, {use} stacks it from the bottom up, as in the picture (swapped buns don't count).",
                    "Carry or throw ({slap}) the tray into your hatch: exact order 2 points, right stuff in the wrong order 1.",
                    "Most points when the clock runs out takes the round. Best of 3.",
                },
                Tip = "Any burger in your hatch is your burger. Slap their tower, take their patties, throw the burnt ones at their heads.",
                Team = "Teams",
            },
            ShotCam = "0,21,20,0,0,0.5",
            Settings = new[]
            {
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "cookout_judge", "cookout_grill", "cookout_topple", "cookout_window", "cookout_bots", "cookout_crowd", "cookout_hands", "cookout_rules", "cookout_line_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        public string Lab => LabOverride != "" ? LabOverride : (Game != null ? Game.Roster.Lab : "");

        public readonly CkState S = new CkState();
        public readonly CkRoster Ro = new CkRoster();
        readonly CkEvents _ev = new CkEvents();
        GameSession Gs => (GameSession)Game;

        /// <summary>The tray metas game.gd keeps on the node: grab_at, held_t, snap_t, was_held, thr.</summary>
        sealed class TrayMeta
        {
            public double GrabAt = -9.0, HeldT = -9.0, SnapT = -9.0;
            public bool WasHeld;
            public int ThrPid;
            public double ThrCharge = -1.0;
            public bool ThrScripted = true;
        }
        readonly Dictionary<int, TrayMeta> _tm = new Dictionary<int, TrayMeta>();
        /// <summary>prop.gd last_v as this mode sees it (the jolt rule, prop.gd:223-235: dv over 1.2 m/s).</summary>
        readonly Dictionary<int, Vec3> _lastV = new Dictionary<int, Vec3>();
        /// <summary>What Pull read (the baseline Apply compares against to write the rules' changes back).</summary>
        readonly Dictionary<int, (Vec3 V, Vec3 W)> _pulled = new Dictionary<int, (Vec3, Vec3)>();
        readonly Dictionary<int, (Vec3 P, Quat Q)> _gonePose = new Dictionary<int, (Vec3, Quat)>();
        readonly int[] _boardProps = { -1, -1 };
        public readonly List<int> LabBots = new List<int>();
        public readonly List<int> Fillers = new List<int>();
        bool _filled;
        double _botT;
        public readonly GdDict<int, CookBotMind> Minds = new GdDict<int, CookBotMind>();
        public readonly CookBotCtx BotCtx = new CookBotCtx();
        /// <summary>game.gd:1444 bot_resets (per team).</summary>
        public readonly int[] BotResets = { 0, 0 };

        static Rgba TeamColor(int t) => SmuckoDome.Core.Teams.TeamPlanner.TeamColors[t];
        static readonly Rgba Bun = new Rgba(0.86f, 0.62f, 0.32f), Brick = new Rgba(0.62f, 0.27f, 0.2f);
        static readonly Rgba[] PattyCol = { new Rgba(0.95f, 0.55f, 0.6f), new Rgba(0.45f, 0.26f, 0.12f), new Rgba(0.1f, 0.08f, 0.07f) };
        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B, c.A);
        static List<object?> V(Vec3 v) => L(v.X, v.Y, v.Z);

        /// <summary>The kitchen's effects by their own size: steam off the meat that's cooking, a flame where a piece burns and a big one at a flare-up, small
        /// puffs: none of it hides the grill or a table. With "Reduce flashing" crumbs fly instead of flames.</summary>
        static void Kitchen()
        {
            FxTable.Rows["cookout_line:steam"] = ("steam", 0.55f);
            FxTable.Rows["cookout_line:boom"] = ("", 0f);   // (a flare-up is one flame, not a blast on top of it)
            FxTable.Rows["cookout_line:fire"] = (FxGrit.Name, 0.9f);
            FxTable.Lively["cookout_line:fire"] = ("fire_burst", 0.7f);
            FxTable.Lively["cookout_line:poof"] = ("smoke_puff", 0.4f);
        }

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundTime;
            CamDist = R.CamDist;
            CamPitch = R.CamPitch;
            SpawnCenter = R.SpawnCenter;
            AllowTape = R.AllowTape;   // so {use} while holding reaches OnUseHeld (it always returns true)
            TapeFlexDeg = R.TapeFlexDeg;
            TapeSnapLoad = R.TapeSnapLoad;
            PropsPassBarriers = true;   // Godot's props pass wall_in (thrown trays, rejected towers)
            Kitchen();
            GameSets.Table["cookout_line"] = new GameSets.Row(DinerLooks.Late, DinerLooks.Set);
            BotCtx.G = Game.Rng;
            BotCtx.TopPoint = eid => Ent(eid) is PropBody t ? TopPoint(t) : Vec3.Zero;
            BotCtx.Grab = (pid, eid) =>
            {
                if (Game.PlayersByPeer.TryGetValue(pid, out var p) && p is PlayerBody pb && Ent(eid) is PropBody e)
                {
                    pb.DoGrab(e);
                    pb.GrabMode = 2;   // bots hold by the button
                }
            };
            BotCtx.Resets = BotResets;
        }

        // ================================================================== level (every peer, game.gd:177-257)

        GameObject Box(Vec3 size, Vec3 pos, Rgba c, Vec3 rot = default, bool collide = true) => Build.Box(transform, size, pos, c, rot, collide);

        /// <summary>What DinerLooks draws over: made as ever, pieces without a collider too, and only not drawn. (Unity takes such a piece's collider away at the end of
        /// the frame it's made in: leaving some out changed how a match of the bots' went, found 2026-12-23.)</summary>
        readonly List<GameObject> _plain = new List<GameObject>();
        GameObject Plain(Vec3 size, Vec3 pos, Rgba c, Vec3 rot = default, bool collide = true)
        {
            var g = Box(size, pos, c, rot, collide);
            _plain.Add(g);
            return g;
        }

        public override void BuildStatic()
        {
            WallIn(new Vec3(-18, -3, -12), new Vec3(18, 0, 12));   // hard walls: nobody leaves the map
            Box(new Vec3(36, 1, 24), new Vec3(0, -0.5f, 0), Grass);
            Build.Surround(transform, Vec3.Zero, new Vec2(17, 11), 11);
            Plain(new Vec3(6, 0.04f, 4), new Vec3(0, 0.02f, 0), new Rgba(0.62f, 0.62f, 0.6f));
            // Fences: back and front, and the side fences with a window gap at z 4.1..5.9.
            Build.FenceWall(transform, new Vec3(30, 1.2f, 0.2f), new Vec3(0, 0.6f, -10));
            Build.FenceWall(transform, new Vec3(30, 1.2f, 0.2f), new Vec3(0, 0.6f, 10));
            for (int t = 0; t < 2; t++)
            {
                float s = (float)R.Side(t);
                Build.FenceWall(transform, new Vec3(0.2f, 1.2f, 14.1f), new Vec3(s * 15, 0.6f, -2.95f));
                Build.FenceWall(transform, new Vec3(0.2f, 1.2f, 4.1f), new Vec3(s * 15, 0.6f, 7.95f));
                Station(t, s, TeamColor(t));
            }
            Grill();
            // Order boards behind the grill, each framed in its team colour.
            float bdx = (float)R.BoardDx;
            foreach (float x in new[] { -bdx * 2f, 0f, bdx * 2f })
                Plain(new Vec3(0.15f, 3.4f, 0.15f), new Vec3(x, 1.7f, -5.1f), DarkWood);
            for (int t = 0; t < 2; t++)
            {
                float bx = (float)R.Side(t) * bdx;
                Plain(new Vec3(bdx * 2f - 0.2f, 1.9f, 0.12f), new Vec3(bx, 2.75f, -5.1f), new Rgba(0.15f, 0.2f, 0.17f));
                Plain(new Vec3(bdx * 2f, 0.14f, 0.2f), new Vec3(bx, 3.75f, -5.1f), TeamColor(t));
                Plain(new Vec3(bdx * 2f, 0.08f, 0.16f), new Vec3(bx, 1.8f, -5.1f), TeamColor(t));
            }
            // Dressing: two booths, two lamps.
            foreach (float x in new[] { -4.5f, 4.5f })
            {
                Plain(new Vec3(2.0f, 0.8f, 1.0f), new Vec3(x, 0.4f, 8.4f), Wood);
            }
            foreach (float x in new[] { -6.5f, 6.5f })
                Plain(new Vec3(0.1f, 2.6f, 0.1f), new Vec3(x, 1.3f, -9.6f), DarkWood);
            if (Build.Draws)
            {
                foreach (var g in _plain)
                    if (g.GetComponent<MeshRenderer>() is MeshRenderer mr)
                        mr.enabled = false;
                DinerLooks.Grill(transform);
                DinerLooks.Rail(transform);
                DinerLooks.Room(transform);
                DinerLooks.Grime(transform);
                DinerLooks.Neglect(transform);
                for (int t = 0; t < 2; t++)
                {
                    DinerLooks.Station(transform, t);
                    DinerLooks.Rubber(transform, t);
                }
            }
            _plain.Clear();
        }

        void Station(int t, float s, Rgba tc)
        {
            // Team mat under the station, so you always know which side is yours.
            Plain(new Vec3(7.5f, 0.03f, 13.0f), new Vec3(s * 10.6f, 0.015f, -1.5f), tc.Lerp(Grass, 0.72));
            // Window: counter in the fence gap, lintel, awning, posts, a catcher behind it.
            float wx = (float)R.WinX, wz = (float)R.WinZ;
            Plain(new Vec3(1.0f, 1.0f, 1.8f), new Vec3(s * wx, 0.5f, wz), Wood);
            Plain(new Vec3(0.3f, 0.4f, 2.2f), new Vec3(s * 15, 2.2f, wz), Wall);
            Plain(new Vec3(1.0f, 0.08f, 2.4f), new Vec3(s * 14.6f, 2.5f, wz), tc, new Vec3(0, 0, -s * 12), false);
            foreach (float z in new[] { 4.0f, 6.0f })
                Plain(new Vec3(0.12f, 2.4f, 0.12f), new Vec3(s * 14.95f, 1.2f, z), Wall, Vec3.Zero, false);
            Build.Collider(transform, new Vec3(0.2f, 2.4f, 1.8f), new Vec3(s * 15.6f, 1.2f, wz));
            // Conveyor from the kitchen hut to the end stop by the prep table (its surface velocity: BeltPush).
            float bx = (float)R.BeltX;
            var belt = Plain(new Vec3(1.0f, 0.9f, 6.0f), new Vec3(s * bx, 0.45f, -6.0f), new Rgba(0.25f, 0.25f, 0.27f));
            belt.name = "belt";
            // Its top carries things (BeltPush sets their speed), so it has no friction of its own to fight that with.
            foreach (var col in belt.GetComponentsInChildren<Collider>())
                col.sharedMaterial = BeltMat;
            for (int k = 0; k < 6; k++)
                Plain(new Vec3(0.92f, 0.01f, 0.12f), new Vec3(s * bx, 0.905f, -8.5f + k), new Rgba(0.45f, 0.45f, 0.48f), Vec3.Zero, false);
            foreach (float dx in new[] { -0.54f, 0.54f })
                Plain(new Vec3(0.08f, 0.08f, 6.0f), new Vec3(s * bx + dx, 0.94f, -6.0f), new Rgba(0.7f, 0.7f, 0.72f));
            // Low lips only: anything taller traps the end pile and rips things out of your hands.
            Plain(new Vec3(1.0f, 0.12f, 0.1f), new Vec3(s * bx, 0.96f, -2.95f), tc);
            Plain(new Vec3(2.0f, 2.2f, 1.2f), new Vec3(s * bx, 1.1f, -9.6f), Wall);
            Plain(new Vec3(1.0f, 0.7f, 0.05f), new Vec3(s * bx, 1.25f, -8.98f), new Rgba(0.1f, 0.1f, 0.1f), Vec3.Zero, false);
            Plain(new Vec3(2.2f, 0.15f, 1.4f), new Vec3(s * bx, 2.25f, -9.6f), tc);
            // Prep table where the trays sit.
            float tx = (float)R.TableX, tz = (float)R.TableZ;
            Plain(new Vec3(2.8f, 0.9f, 1.2f), new Vec3(s * tx, 0.45f, tz), Wood);
            Plain(new Vec3(2.9f, 0.04f, 1.3f), new Vec3(s * tx, 0.92f, tz), new Rgba(0.9f, 0.88f, 0.82f), Vec3.Zero, false);
        }

        static PhysicsMaterial? _beltMat;
        static PhysicsMaterial BeltMat => _beltMat ??= new PhysicsMaterial("belt")
        {
            dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum,
        };

        void Grill()
        {
            Plain(new Vec3(3.2f, 0.85f, 1.6f), new Vec3(0, 0.425f, 0), Brick);
            Plain(new Vec3(3.2f, 0.1f, 1.6f), new Vec3(0, 0.9f, 0), new Rgba(0.1f, 0.1f, 0.1f));
            for (int k = 0; k < 9; k++)
                Plain(new Vec3(0.03f, 0.012f, 1.36f), new Vec3(-1.32f + k * 0.33f, 0.956f, 0), new Rgba(0.3f, 0.3f, 0.32f), Vec3.Zero, false);
            Plain(new Vec3(0.12f, 0.012f, 1.4f), new Vec3(0, 0.956f, 0.0f), new Rgba(0.9f, 0.35f, 0.1f), new Vec3(0, 90, 0), false);
            Plain(new Vec3(0.4f, 1.4f, 0.4f), new Vec3(1.3f, 1.55f, -1.05f), new Rgba(0.2f, 0.2f, 0.22f), Vec3.Zero, false);
            Plain(new Vec3(3.2f, 0.25f, 0.06f), new Vec3(0, 1.0f, -0.83f), new Rgba(0.2f, 0.2f, 0.22f), Vec3.Zero, false);
        }

        // ================================================================== spawns and teams (game.gd:262-287)

        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(Sync(), pid, i);
        public override Vec3 SpawnPoint(int pid, int idx) => RoundSpawn(pid, idx);
        public override Vec3 HomeDir(int team, Vec3 from) => R.HomeDir(team, from);
        public override Vec3? BenchSpot(IPlayer p) => R.BenchSpot;
        public override void OnPlayerFell(IPlayer p) => Respawn(p, (p.Benched ? R.BenchSpot : RoundSpawn(p.PeerId, 0)) + new Vec3(0, 0.5f, 0));
        public override Vec3 UnstuckPoint(IPlayer p) => RoundSpawn(p.PeerId, 0);

        public override void OnPropFell(IProp prop)
        {
            Pull();
            R.OnPropFell(S, prop.Eid, _ev);
            Apply();
            if (Game.Entities.ContainsKey(prop.Eid))
                Game.Despawn(prop.Eid);   // (a prop the rules never knew: the board props)
        }

        // ================================================================== rules <-> entities

        public EntityBase? Ent(int eid) => eid >= 0 && Game.Entities.TryGetValue(eid, out var e) && e is EntityBase eb && eb.Valid ? eb : null;
        public CkEnt? Ck(int eid) => S.Ents.TryGetValue(eid, out var c) ? c : null;

        /// <summary>The roster as the rules see it: bodies in players_by_peer order, names, teams and the plan.</summary>
        public CkRoster Sync()
        {
            Ro.Teams = Teams;
            Ro.TeamPlan.Clear();
            foreach (var kv in TeamPlan)
                Ro.TeamPlan[kv.Key] = kv.Value;
            Ro.Names.Clear();
            if (Game == null)
                return Ro;
            foreach (var kv in Game.Roster.Players)
                Ro.Names[kv.Key] = kv.Value.Name;
            Ro.Bodies.Clear();
            foreach (var kv in Game.PlayersByPeer)
            {
                if (!(kv.Value is PlayerBody pb) || !pb.Valid)
                    continue;
                Ro.Bodies[kv.Key] = new CkBody { Pid = kv.Key, PName = pb.PName, GrabEnt = pb.GrabTarget != null ? pb.GrabTarget.Eid : 0, Pos = pb.Position };
            }
            return Ro;
        }

        static int MetaInt(EntityBase e, string k) => e.Meta.TryGetValue(k, out var v) ? (int)GdVar.Int(v) : 0;

        /// <summary>Entities -&gt; the rules' state: where every tray and ingredient is, how it moves, hands on it, who
        /// touched it last (an entity that's gone leaves the state: _ent() returns null for it in Godot).</summary>
        public void Pull()
        {
            Sync();
            S.RoundN = RoundN;
            _pulled.Clear();
            foreach (int eid in S.Ents.Keys())
            {
                var c = S.Ents[eid];
                var e = Ent(eid);
                if (e == null)
                {
                    S.Ents.Remove(eid);
                    continue;
                }
                c.Pos = e.Position;
                c.Vel = e.Velocity;
                c.AngVel = e.AngularVelocity;
                c.Grabbers = MetaInt(e, "grabbers");
                c.LastToucher = MetaInt(e, "last_toucher");
                _pulled[eid] = (c.Vel, c.AngVel);
            }
        }

        /// <summary>The rules' calls (in order) and announcements, then their velocity / state changes, onto the
        /// entities.</summary>
        public void Apply()
        {
            foreach (var c in _ev.Calls)
            {
                switch (c.Kind)
                {
                    case CkCallKind.Release:
                        if (Game.PlayersByPeer.TryGetValue(c.Pid, out var q) && q is PlayerBody qb)
                        {
                            qb.Release();
                            qb.GrabLock = true;
                        }
                        break;
                    case CkCallKind.Points:
                        AddPoints(c.Pid, c.F);
                        break;
                    case CkCallKind.Tray:
                        SpawnTrayEnt(c.Eid, c.Team, c.Slot);
                        break;
                    case CkCallKind.Despawn:
                        if (Ent(c.Eid) is EntityBase de)
                            _gonePose[c.Eid] = (de.Position, de.Rotation);
                        Game.Despawn(c.Eid);
                        _tm.Remove(c.Eid);
                        _lastV.Remove(c.Eid);
                        break;
                    case CkCallKind.Unjoin:
                        Unjoin(c.Eid);
                        break;
                    case CkCallKind.SpawnIng:
                    {
                        var pos = c.Pos;
                        var rot = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)c.F);
                        if (c.Keep && _gonePose.TryGetValue(c.Pid, out var pose))
                        {
                            pos = pose.P;
                            rot = pose.Q;
                        }
                        SpawnIngEnt(c.Eid, c.Text, c.Slot, pos, rot);
                        break;
                    }
                    case CkCallKind.Fx:
                        Game.Fx(c.Text, c.Pos, c.F);
                        break;
                    case CkCallKind.ResetProp:
                        if (Ent(c.Eid) is PropBody rp)
                        {
                            ResetProp(rp, c.Pos);
                            if (_tm.TryGetValue(c.Eid, out var tm))
                                tm.SnapT = S.Clock;
                        }
                        break;
                }
            }
            foreach (var (text, big) in _ev.Said)
                Game.Announce(DinerLooks.Say(text), big);
            _ev.Calls.Clear();
            _ev.Said.Clear();
            _gonePose.Clear();
            foreach (var kv in S.Ents)
            {
                var c = kv.Value;
                var e = Ent(kv.Key);
                if (e == null)
                    continue;
                if (_pulled.TryGetValue(kv.Key, out var pv))
                {
                    if (c.Vel != pv.V) e.Velocity = c.Vel;
                    if (c.AngVel != pv.W) e.AngularVelocity = c.AngVel;
                }
                if (e is PropBody pb && pb.State != c.State)
                    pb.State = c.State;
                bool ng = e.Meta.Has("nograb");
                if (c.NoGrab != ng)
                {
                    if (c.NoGrab) e.Meta["nograb"] = true;
                    else e.Meta.Remove("nograb");
                }
                _pulled[kv.Key] = (c.Vel, c.AngVel);
            }
        }

        /// <summary>game.gd:488-492 _unjoin: the layer's tape joints go without the tape poof.</summary>
        void Unjoin(int eid)
        {
            foreach (var j in Gs.TapeSys.TapeJoints())
                if (j.Has(eid))
                    Gs.TapeSys.DropJoint(j);
            if (Ent(eid) is EntityBase e)
                e.Meta["taped"] = 0L;
            if (Ck(eid) is CkEnt c)
                c.Taped = 0;
        }

        /// <summary>Set a body's velocity as the mode does with last_v (no jolt from it).</summary>
        void SetVel(EntityBase e, Vec3 v)
        {
            e.Velocity = v;
            e.LastV = v;
            _lastV[e.Eid] = v;
            if (Ck(e.Eid) is CkEnt c)
                c.Vel = v;
        }

        // ================================================================== props (game.gd:291-347)

        /// <summary>game.gd:291-322 _ing_data.</summary>
        public static GdDict<string, object?> IngData(string kind, int stage = 0)
        {
            var parts = new List<object?>();
            string nm = R.Ing[kind].Name;
            GdDict<string, object?> Cyl(double r, double h, Rgba c, Vec3 off = default, bool nocol = false)
            {
                var d = new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = r, ["height"] = h, ["color"] = C(c) };
                if (off != Vec3.Zero) d["offset"] = V(off);
                if (nocol) d["nocol"] = true;
                return d;
            }
            switch (kind)
            {
                case "bun_b":
                    parts.Add(Cyl(0.32, 0.10, Bun));
                    parts.Add(Cyl(0.29, 0.01, new Rgba(0.98f, 0.85f, 0.6f), new Vec3(0, 0.051f, 0), true));
                    break;
                case "bun_t":
                    parts.Add(Cyl(0.32, 0.10, Bun));
                    parts.Add(Cyl(0.25, 0.06, Bun, new Vec3(0, 0.08f, 0), true));
                    for (int k = 0; k < 5; k++)
                    {
                        double a = k * 1.26;
                        parts.Add(new GdDict<string, object?> { ["shape"] = "box", ["size"] = L(0.05, 0.02, 0.03),
                            ["offset"] = L(Math.Cos(a) * 0.16, 0.115, Math.Sin(a) * 0.16), ["color"] = C(new Rgba(0.98f, 0.96f, 0.88f)), ["nocol"] = true });
                    }
                    break;
                case "patty":
                    nm = R.PattyName[stage];
                    parts.Add(Cyl(0.30, 0.09, PattyCol[stage]));
                    break;
                case "cheese":
                    parts.Add(new GdDict<string, object?> { ["shape"] = "box", ["size"] = L(0.58, 0.05, 0.58), ["rot"] = L(0, 45, 0), ["color"] = C(new Rgba(1.0f, 0.8f, 0.15f)) });
                    break;
                case "lettuce":
                    parts.Add(Cyl(0.37, 0.05, new Rgba(0.4f, 0.8f, 0.25f)));
                    break;
                case "tomato":
                    parts.Add(Cyl(0.26, 0.05, new Rgba(0.9f, 0.2f, 0.15f)));
                    break;
                case "pickle":
                    parts.Add(Cyl(0.22, 0.05, new Rgba(0.3f, 0.5f, 0.15f)));
                    break;
            }
            var dd = new GdDict<string, object?>
            {
                ["name"] = nm, ["parts"] = parts, ["mass"] = R.Ing[kind].Mass, ["fragility"] = 0.0, ["adamp"] = 1.5,
                ["friction"] = 0.9, ["bounce"] = 0.05, ["kind"] = kind, ["h"] = R.Ing[kind].H, ["stage"] = (long)stage,
            };
            if (kind == "patty")
            {
                dd["status"] = new List<object?> { "", "", "BURNT!", "", "", "", "BURNT!", "" };
                dd["label_h"] = 0.3;
                if (stage == 2)
                    dd["splat"] = true;
            }
            return dd;
        }

        void SpawnIngEnt(int eid, string kind, int stage, Vec3 pos, Quat rot)
        {
            var e = (PropBody)Gs.SpawnAs(eid, "prop", pos, rot, IngData(kind, stage));
            e.State = stage;
            _lastV[eid] = Vec3.Zero;
        }

        /// <summary>game.gd:325-331 spawn_ing (labs and the engine's own spawns: the rules' SpawnIng + the entity).</summary>
        public PropBody SpawnIng(string kind, Vec3 pos, int stage = 0, int from = -1)
        {
            int eid = Gs.ReserveEid();
            R.SpawnIng(S, kind, pos, 0.0, 0, stage, from, eid, _ev);
            _ev.Calls.Clear();
            SpawnIngEnt(eid, kind, stage, pos, Quat.Identity);
            var c = S.Ents[eid];
            _pulled[eid] = (Vec3.Zero, Vec3.Zero);
            c.Pos = pos;
            return (PropBody)Ent(eid)!;
        }

        /// <summary>game.gd:334-347 spawn_tray, the entity (the rules already made the CkEnt and the slot).</summary>
        void SpawnTrayEnt(int eid, int t, int slot)
        {
            var tc = TeamColor(t);
            var parts = new List<object?> { new GdDict<string, object?> { ["shape"] = "box", ["size"] = L(0.95, 0.06, 0.95), ["color"] = C(White) } };
            foreach (double z in new[] { -0.45, 0.45 })
            {
                parts.Add(new GdDict<string, object?> { ["shape"] = "box", ["size"] = L(0.95, 0.05, 0.05), ["offset"] = L(0, 0.055, z), ["color"] = C(tc), ["nocol"] = true });
                parts.Add(new GdDict<string, object?> { ["shape"] = "box", ["size"] = L(0.05, 0.05, 0.95), ["offset"] = L(z, 0.055, 0), ["color"] = C(tc), ["nocol"] = true });
            }
            var pos = R.SlotPos(t, slot, S.Trays[t].Count);
            var e = (PropBody)Gs.SpawnAs(eid, "prop", pos, Quat.Identity, new GdDict<string, object?>
            {
                ["name"] = R.TeamNames[t] + " tray", ["parts"] = parts, ["mass"] = R.TrayMass, ["fragility"] = 0.0, ["friction"] = 1.0,
                ["bounce"] = 0.0, ["adamp"] = 1.0, ["kind"] = "tray", ["team"] = (long)t, ["slot"] = (long)slot,
            });
            // The carry code steadies held things assuming inertia ~ 0.35 * mass: give the thin tray that inertia.
            if (e.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.inertiaTensorRotation = Quaternion.identity;
                rb.inertiaTensor = Vector3.one * (float)(R.TrayMass * 0.35);
            }
            _tm[eid] = new TrayMeta();
            _lastV[eid] = Vec3.Zero;
        }

        /// <summary>game.gd:1336-1342 _update_board_prop: a frozen prop on each team's half of the sign whose status is
        /// that team's orders (re-spawned when it changes). "orders" (NEW) carries the kinds for the client's stacks.</summary>
        void UpdateBoardProp()
        {
            for (int t = 0; t < 2; t++)
            {
                if (_boardProps[t] >= 0)
                    Game.Despawn(_boardProps[t]);
                var orders = new List<object?>();
                foreach (var o in S.Boards[t])
                {
                    var k = new List<object?>();
                    if (o.HasName)
                        foreach (var x in R.FullOf(o))
                            k.Add(x);
                    orders.Add(k);
                }
                var e = Gs.SpawnAt("prop", new Vec3((float)(R.Side(t) * R.BoardDx), 2.0f, -5.0f), Quat.Identity, new GdDict<string, object?>
                {
                    ["parts"] = new List<object?> { new GdDict<string, object?> { ["shape"] = "box", ["size"] = L(0.1, 0.1, 0.1), ["color"] = C(new Rgba(0.15f, 0.2f, 0.17f)), ["nocol"] = true } },
                    ["frozen"] = true, ["nograb"] = true, ["mass"] = 1.0, ["fragility"] = 0.0, ["status"] = new List<object?> { R.BoardText(S, t) },
                    ["status_far"] = true, ["status_flat"] = true, ["label_h"] = 0.4, ["board"] = (long)t, ["orders"] = orders,
                });
                _boardProps[t] = e.Eid;
            }
            R.UseBoard(S, 0);
        }

        // ================================================================== rounds (game.gd:1209-1383)

        public override void ServerStart()
        {
            switch (Lab)
            {
                case "cookout_bots":
                case "cookout_topple":
                    LabBotsSpawn(3);
                    break;
                case "cookout_rules":
                    LabBotsSpawn(1);
                    break;
                case "cookout_crowd":
                    LabBotsSpawn(11);
                    break;
            }
            base.ServerStart();
        }

        /// <summary>game.gd:1223-1235 _lab_bots: fill the teams around the people in the team plan.</summary>
        void LabBotsSpawn(int n)
        {
            foreach (var kv in TeamPlan)
                TeamOf(kv.Key);
            for (int k = 0; k < n; k++)
            {
                int pid = 900 + k;
                int c0 = 0, c1 = 0;
                foreach (var kv in Teams)
                {
                    if (kv.Value == 0) c0++;
                    else c1++;
                }
                Teams[pid] = c1 <= c0 ? 1 : 0;
                var d = new GdDict<string, object?>();
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                d["peer"] = (long)pid;
                d["name"] = "Bot" + k;
                d["color"] = PlayerBody.ColorData(Rgba.FromHsv(k * 0.17, 0.6, 0.9));
                Gs.SpawnAt("player", SpawnPoint(pid, k + 1) + Vec3.UnitY, Quat.Identity, d);
                LabBots.Add(pid);
            }
        }

        /// <summary>bots.gd fill (filler bots, a real game or a bots_ lab with BOTS ON), driven by BotInput.</summary>
        void FillBots()
        {
            if (_filled)
                return;
            _filled = true;
            string lab = Lab;
            if (!BotsOn() || (lab != "" && !lab.StartsWith("bots_", StringComparison.Ordinal)))
                return;
            int want = Math.Min(Math.Max(BotRules.FillTo, MetaTable.MinPlayers), MetaTable.MaxPlayers);
            int have = 0;
            foreach (int pid in Game.PlayersByPeer.Keys())
                if (Game.Roster.Players.ContainsKey(pid))
                    have++;
            for (int k = 0; have < want; k++, have++)
            {
                int pid = BotRules.FirstId + k;
                while (Game.PlayersByPeer.ContainsKey(pid))
                    pid++;
                var d = new GdDict<string, object?>();
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                var (name, col) = BotRules.Filler(k);
                d["peer"] = (long)pid;
                d["name"] = name;
                d["color"] = PlayerBody.ColorData(col);
                Fillers.Add(pid);
                var p = Gs.SpawnAt("player", SpawnPoint(pid, have), Quat.Identity, d);
                if (p is IPlayer ip)
                    OnPlayerSpawned(ip);
            }
        }

        bool BotsOn()
        {
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            if (Lab.StartsWith("bots_off", StringComparison.Ordinal))
                return false;
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        public override void ServerTick(double dt)
        {
            if (!_filled && Players().Count > 0)
                FillBots();
            DriveBots(dt);
            base.ServerTick(dt);
            Jolts();
        }

        /// <summary>round_mode.gd:694-700 _drive_bots (lab bots, and then the host, play with bot_input) and bots.gd drive
        /// (fillers).</summary>
        void DriveBots(double dt)
        {
            if (Phase == RoundPhase.Done)
                return;
            _botT += dt;
            foreach (int pid in Fillers)
                if (Game.PlayersByPeer.ContainsKey(pid) && BotInput(pid, _botT) is InputFrame f)
                    Game.Inputs[pid] = f;
            if (LabBots.Count == 0)
                return;
            foreach (int pid in LabBots)
                Game.Inputs[pid] = BotInput(pid, _botT) ?? new InputFrame { CamOrigin = GdVec.Inf };
            Game.Inputs[1] = BotInput(1, _botT) ?? new InputFrame { CamOrigin = GdVec.Inf };
        }

        /// <summary>game.gd:1584-1606 bot_input ({} outside the play phase).</summary>
        public override InputFrame? BotInput(int pid, double t)
        {
            if (!Game.PlayersByPeer.TryGetValue(pid, out var p) || !(p is PlayerBody pb) || !pb.Valid || Phase != RoundPhase.Play)
                return new InputFrame { CamOrigin = GdVec.Inf };
            Pull();
            var g = pb.GrabTarget;
            var view = new CookBotView
            {
                Pid = pid, Pos = pb.Position, Vel = pb.Velocity, AimFlat = pb.AimFlat, GrabEnt = g != null && g.Valid ? g.Eid : 0,
                HoldsTray = g != null && g.Valid && Ck(g.Eid) is CkEnt ge && ge.Kind == "tray", GrabLock = pb.GrabLock, Knocked = pb.Knocked,
            };
            var f = Bots.BotInput(S, Ro, view, t, Minds, BotCtx);
            R.UseBoard(S, 0);
            return f;
        }

        public override void SetupRound(int n)
        {
            Pull();
            int connected = Game.Roster.Players.Count + LabBots.Count;
            R.SetupRound(S, Ro, connected, Gs.ReserveEid, Game.Rng, _ev);
            Apply();
            _tm.Clear();
            foreach (var kv in S.Ents)
                if (kv.Value.Kind == "tray")
                    _tm[kv.Key] = new TrayMeta();
            UpdateBoardProp();
        }

        public override void RoundTick(double dt)
        {
            S.Clock += dt;
            if (Lab.StartsWith("cookout_", StringComparison.Ordinal))
                LabTick(dt);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Pull();
            for (int t = 0; t < 2; t++)
                for (int i = 0; i < S.Boards[t].Count; i++)
                    if (S.Boards[t][i].Wait is double w && S.Clock >= w)
                        R.FillSlot(S, t, i, Game.Rng);
            R.TickBelts(S, dt, Gs.ReserveEid, Game.Rng, _ev);
            Apply();
            BeltPush(dt);
            Pull();
            R.TickGrill(S, dt, Gs.ReserveEid, _ev);
            Apply();
            TickTowers(dt);
            Pull();
            R.TickWindows(S, Ro, Game.Rng, _ev);
            Apply();
            TickSwipes(dt);
            Pull();
            R.TickTrays(S, Ro, Gs.ReserveEid, Game.Rng, _ev);
            Apply();
            R.TickCleanup(S, dt, _ev);
            Apply();
            if (!S.LastCall && RoundLeft <= R.LastCall)
            {
                S.LastCall = true;
                Game.Announce("LAST CALL!", true);
            }
            if (RoundN >= 3)
            {
                S.FlareT -= dt;
                if (S.FlareT <= 0.0)
                {
                    S.FlareT = Game.Rng.RandfRange(10.0, 14.0);
                    Pull();
                    R.FlareUp(S, Game.Rng, _ev);
                    Apply();
                }
            }
            if (S.BoardDirty)
            {
                S.BoardDirty = false;
                UpdateBoardProp();
            }
            R.UseBoard(S, 0);
            if (Lab != "")
                LabM["max_tick_ms"] = Math.Max(GdVar.Float(LabM.Get("max_tick_ms", 0.0)), sw.Elapsed.TotalMilliseconds);
        }

        /// <summary>The conveyor's surface velocity (game.gd:230 constant_linear_velocity = (0, 0, BELT_V) on a static
        /// body; PhysX has none, P4-S-BLD-07 isn't built): a loose body resting on a belt's top gets its velocity along
        /// the belt pulled to BELT_V, as Jolt's friction does.</summary>
        void BeltPush(double dt)
        {
            foreach (var kv in Game.Entities)
            {
                if (!(kv.Value is EntityBase e) || !e.Valid || e.Freeze || e.Puppet || e.Kind == "kinematic")
                    continue;
                var p = e.Position;
                if (Math.Abs(Math.Abs(p.X) - R.BeltX) > 0.5 || p.Z < -9.0 || p.Z > -2.95 || p.Y < 0.88 || p.Y > (e is PlayerBody ? 2.0 : 1.4))
                    continue;
                if (MetaInt(e, "grabbers") > 0)
                    continue;
                var v = e.Velocity;
                if (Math.Abs(v.Y) > 1.5)
                    continue;   // falling onto it / jumping off
                // Jolt's friction with a moving surface: the contact's relative speed goes to zero (a body on it
                // moves with it); a player's own walk still adds on top.
                v.Z = e is PlayerBody ? (float)GdMath.MoveToward(v.Z, R.BeltV, 9.8 * 0.8 * dt) : (float)R.BeltV;
                e.Velocity = v;
            }
        }

        /// <summary>prop.gd:223-235: every tray and stacked layer reports a velocity change over 1.2 m/s (on_prop_jolt).</summary>
        void Jolts()
        {
            var ids = new List<int>(S.Ents.Keys());
            foreach (int eid in ids)
            {
                var e = Ent(eid);
                if (e == null || !(e is PropBody pb))
                    continue;
                var v = e.Velocity;
                double dv = _lastV.TryGetValue(eid, out var lv) ? Vec3.Distance(v, lv) : 0.0;
                _lastV[eid] = v;
                if (dv > 1.2 && Ck(eid) is CkEnt c && (c.Kind == "tray" || c.OnTray))
                    OnPropJolt(pb, dv);
            }
        }

        public override List<int> TimeoutWinners() => R.TimeoutWinners(S, Sync());
        public override List<string> RoundLines() => R.RoundLines(S);

        /// <summary>game.gd:1358-1364 hud: the burger score goes first, and the rounds line says it counts rounds.</summary>
        public override HudData Hud()
        {
            var h = base.Hud();
            if (h.Lines.Count >= 3)
            {
                h.Lines[1] = h.Lines[2];
                h.Lines[2] = GdFormat.F("Rounds: RED %d  BLUE %d", (long)Rounds.TeamWins[0], (long)Rounds.TeamWins[1]);
            }
            return h;
        }

        static GdDict<int, double> D(GdDict<int, int> d)
        {
            var o = new GdDict<int, double>();
            foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        /// <summary>game.gd:1372-1382 extra_results.</summary>
        public override List<string> ExtraResults()
        {
            var lines = new List<string>();
            Award(lines, D(S.Served), "Head Chef: %s (%d burgers served)");
            Award(lines, D(S.Cooked), "Hash Slinger: %s (%d patties cooked)");
            Award(lines, D(S.Thefts), "Five-Finger Discount: %s (%d stolen burgers served)");
            Award(lines, D(S.Wrecks), "Wrecking Ball: %s (%d enemy towers knocked over)");
            Award(lines, D(S.Alleyoops), "Alley-Oop: %s (%d burgers thrown through the hatch)");
            Award(lines, D(S.Drops), "Butterfingers: %s (dropped %d of their own towers)", AwardKind.Shame);
            Award(lines, D(S.Burnt), "Arsonist: %s (%d patties burnt)", AwardKind.Shame);
            Award(lines, D(S.Poisoned), "Health Inspector's Nightmare: %s (%d raw burgers served)", AwardKind.Shame);
            return lines;
        }
    }

}
