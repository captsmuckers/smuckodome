using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.BucketBrigade;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using SmuckoDome.Net;
using UnityEngine;
using R = SmuckoDome.Core.Modes.BucketBrigade.BucketRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.BucketBrigade
{
    /// <summary>game.gd:735-753 _c_state(d) as a typed message (MessageIds.BucketBrigade, unreliable ordered, 10 Hz):
    /// both pools (L), the pool cap, every bucket's level (eid -&gt; L, 0.1 steps) and the two pool wobbles.</summary>
    public sealed class BbStateMsg : INetMessage
    {
        public float P0, P1, Cap = 120f, W0, W1;
        public readonly List<(int Eid, float L)> Levels = new List<(int, float)>();

        public void Write(NetWriter w)
        {
            w.Float(P0);
            w.Float(P1);
            w.Float(Cap);
            w.Float(W0);
            w.Float(W1);
            w.VarInt(Levels.Count);
            foreach (var (e, l) in Levels)
            {
                w.VarInt(e);
                w.Float(l);
            }
        }

        public void Read(NetReader r)
        {
            P0 = r.Float();
            P1 = r.Float();
            Cap = r.Float();
            W0 = r.Float();
            W1 = r.Float();
            Levels.Clear();
            long n = r.VarInt();
            for (long i = 0; i < n; i++)
            {
                int e = (int)r.VarInt();
                Levels.Add((e, r.Float()));
            }
        }
    }

    /// <summary>
    /// games/bucket_brigade/game.gd on RoundModeBase (port/PHASE4.md P4-BB-03..09). The rules are Core BucketRules
    /// (cards 86/87); this class builds the yard (placeholder primitives), keeps the bucket props (a cylinder part,
    /// mass following the water, carried by the HANDLE), feeds the rules the bodies and buckets and applies their
    /// calls (release, force, imp, knock, reset, mass, sfx, say, end), balances filler bots, streams the pool and
    /// bucket levels to clients (BbStateMsg) and draws them there (pool water, gauges, a water disc in every bucket),
    /// and runs the labs (bucket_deliver, bucket_spill, bucket_rules, bucket_bots; Lab = Net.lab).
    /// The small pure parts Core doesn't have yet (P4-BB-01/02: the filler-bot decision, cap and bucket count,
    /// prompt text, award lines) live here, engine side.
    /// TODO-L2: models (bucket, trees), board/banner text, fx/sfx (IGame.Fx/Sfx are stubs), the screenshot fill levels.
    /// </summary>
    public sealed class BucketBrigadeMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "bucket_brigade",
            Name = "BUCKET BRIGADE",
            Type = MatchFormat.Teams,
            Music = "sporty",
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Fill your team's kiddie pool with water from the spigot in the middle.",
                How = new[]
                {
                    "{grab} a bucket, hold it under a tap, carry it home: any bucket over any pool pours into it.",
                    "{sprint} is faster but spills. {slap} throws it: a splash that knocks people over.",
                    "Grab buckets out of enemy hands, slap carriers, {slap} their pool to slosh a little out.",
                    "Fill your pool to the brim, or have the fuller pool after 60 s, to take the round. Best of 3.",
                },
                Tip = "Spilt water lands somewhere. Trip a carrier over your own pool and say thank you.",
                Team = "Teams",
            },
            ShotCam = "0,13,13.5,0,0,0.5",
            Settings = new[]   // game.gd META "settings"
            {
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "bucket_deliver", "bucket_spill", "bucket_bots", "bucket_rules", "bucket_brigade_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : Game.Roster.Lab;
        bool QuietLab => Lab == "bucket_deliver" || Lab == "bucket_spill" || Lab == "bucket_rules";

        public readonly BbState S = new BbState();
        readonly BbRoster _r = new BbRoster();
        /// <summary>The bucket props, parallel to S.Buckets.</summary>
        public readonly List<IProp> Buckets = new List<IProp>();
        public List<int> MyBots => _r.MyBots;
        double _syncT;
        IDisposable? _sub;
        readonly BbStateMsg _out = new BbStateMsg();

        // client state (_cl) and visuals
        public bool ClHas;
        public readonly double[] ClPools = { 0.0, 0.0 };
        public double ClCap = 120.0;
        public readonly double[] ClWob = { 0.0, 0.0 };
        public readonly Dictionary<int, double> ClLevels = new Dictionary<int, double>();
        public readonly GameObject?[] PoolWater = { null, null };
        public readonly GameObject?[] Gauge = { null, null };
        public readonly Dictionary<int, GameObject> Discs = new Dictionary<int, GameObject>();

        // labs
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        readonly GdDict<string, object?> _lab = new GdDict<string, object?>();
        int _labStep;
        double _labT;
        bool _labOn;
        int _foe;

        static Rgba TeamColor(int t) => SmuckoDome.Core.Teams.TeamPlanner.TeamColors[t];
        static readonly Rgba Concrete = new Rgba(0.72f, 0.72f, 0.7f);
        static readonly Rgba Pipe = new Rgba(0.62f, 0.64f, 0.68f);

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundT;
            CamDist = 9.5;
            CamPitch = -34.0;
            SpawnCenter = new Vec3(0, 1.0f, 0);
            Game.Net.Register<BbStateMsg>(MessageIds.BucketBrigade);
            _sub = Game.Net.OnClient<BbStateMsg>(OnState);
        }

        void OnDestroy()
        {
            _sub?.Dispose();
            _sub = null;
        }

        // ------------------------------------------------------------------ level (every peer, game.gd:170-225)

        public override void BuildStatic()
        {
            WallIn(new Vec3(-40, -3, -40), new Vec3(40, 0, 40));   // hard walls: nobody leaves the map
            var t = transform;
            float hx = (float)R.HX, hz = (float)R.HZ;
            Build.Box(t, new Vec3(80, 1, 80), new Vec3(0, -0.5f, 0), Grass);
            Build.Surround(t, Vec3.Zero, new Vec2(hx + 1f, hz + 1f), 33);
            foreach (float x in new[] { -hx, hx })
                Build.FenceWall(t, new Vec3(0.2f, 1.2f, hz * 2f), new Vec3(x, 0.6f, 0));
            foreach (float z in new[] { -hz, hz })
                Build.FenceWall(t, new Vec3(hx * 2f, 1.2f, 0.2f), new Vec3(0, 0.6f, z));
            for (int k = 0; k < 2; k++)
            {
                var tc = TeamColor(k);
                Build.Box(t, new Vec3(hx - 0.2f, 0.01f, hz * 2f - 0.3f), new Vec3((float)(R.Side(k) * (hx * 0.5 + 0.1)), 0.005f, 0), Grass.Lerp(tc, 0.12), Vec3.Zero, false);
                Pool(k, tc);
            }
            // The spigot: a concrete pad, a pipe with a cap, four taps with their water running.
            float ny = (float)R.NozY, ph = (float)R.PostH;
            Build.Cyl(t, 1.9, 0.04, new Vec3(0, 0.02f, 0), Concrete, Vec3.Zero, false);
            Build.Box(t, new Vec3(0.22f, ph, 0.22f), new Vec3(0, ph * 0.5f, 0), new Rgba(0.55f, 0.42f, 0.3f)).name = "post";
            Build.Cyl(t, 0.16, 0.08, new Vec3(0, ph + 0.04f, 0), Pipe, Vec3.Zero, false);
            for (int k = 0; k < 4; k++)
            {
                var s = R.Noz(k);
                var dir = Vec3.Normalize(s);
                float yaw = (float)(Math.Atan2(dir.X, dir.Z) * 180.0 / Math.PI);
                Build.Cyl(t, 0.045, R.NozR, new Vec3(s.X * 0.5f, ny + 0.08f, s.Z * 0.5f), Pipe, new Vec3(90, yaw, 0), false);
                Build.Cyl(t, 0.05, 0.14, new Vec3(s.X, ny + 0.03f, s.Z), Pipe, Vec3.Zero, false);
                Build.Cyl(t, 0.08, 0.03, new Vec3(s.X * 0.8f, ny + 0.2f, s.Z * 0.8f), new Rgba(0.85f, 0.15f, 0.12f), Vec3.Zero, false);
                Build.Cyl(t, 0.03, ny - 0.04, new Vec3(s.X, (ny - 0.04f) * 0.5f, s.Z), Water, Vec3.Zero, false).name = "stream";
                Build.Cyl(t, R.NozFillR, 0.01, new Vec3(s.X, 0.045f, s.Z), new Rgba(0.35f, 0.6f, 0.9f, 0.55f), Vec3.Zero, false);
            }
            Build.Board(t, "SPIGOT", new Vec3(0, 0, -2.4f), 0.0, 40);
            // Trees (suburban/tree-large / tree-small): placeholder trunks and crowns, looks only.
            if (Build.Draws)
            {
                foreach (var (at, h) in new[] { (new Vec3(-4.0f, 0, hz + 3.5f), 6.0f), (new Vec3(5.0f, 0, -hz - 3.0f), 4.0f) })
                {
                    Build.Cyl(t, 0.18, h * 0.45, at + new Vec3(0, h * 0.225f, 0), DarkWood, Vec3.Zero, false);
                    Build.Cyl(t, h * 0.28, h * 0.6, at + new Vec3(0, h * 0.7f, 0), new Rgba(0.28f, 0.52f, 0.25f), Vec3.Zero, false);
                }
            }
        }

        /// <summary>game.gd:204-225 _pool: the inflatable rim (16 solid segments you can hop over), the floor, the water
        /// (scaled by the client from the pool level), the gauge behind it and the team banner (a board for now).</summary>
        void Pool(int k, Rgba tc)
        {
            var t = transform;
            var c = R.PoolC(k);
            float pr = (float)R.PoolR, rh = (float)R.RimH, gh = (float)R.GaugeH;
            var plastic = tc.Lerp(Rgba.White, 0.35);
            Build.Cyl(t, pr, 0.04, c + new Vec3(0, 0.02f, 0), tc.Lerp(Rgba.White, 0.6), Vec3.Zero, false);
            const int n = 16;
            float seg = (float)(Math.PI * 2.0 * pr / n + 0.05);
            for (int i = 0; i < n; i++)
            {
                double a = Math.PI * 2.0 * i / n;
                var pos = c + new Vec3((float)Math.Cos(a), 0, (float)Math.Sin(a)) * pr + new Vec3(0, rh * 0.5f, 0);
                Build.Box(t, new Vec3(seg, rh, 0.2f), pos, i % 2 == 0 ? plastic : plastic.Lerp(Rgba.White, 0.45), new Vec3(0, (float)(90.0 - a * 180.0 / Math.PI), 0)).name = "rim";
            }
            var w = Build.Cyl(t, pr - 0.08, 0.99, c + new Vec3(0, 0.05f, 0), Water, Vec3.Zero, false);
            w.name = "pool_water";
            var ws = w.transform.localScale;
            w.transform.localScale = new Vector3(ws.x, ws.y * 0.02f, ws.z);
            PoolWater[k] = w;
            var gp = c + new Vec3(0, 0, -(pr + 0.55f));
            Build.Box(t, new Vec3(0.62f, gh + 0.16f, 0.12f), gp + new Vec3(0, (gh + 0.16f) * 0.5f, -0.05f), new Rgba(0.96f, 0.96f, 0.94f));
            for (int q = 0; q < 5; q++)
                Build.Box(t, new Vec3(q % 2 == 0 ? 0.64f : 0.4f, 0.04f, 0.14f), gp + new Vec3(0, 0.08f + gh * q / 4f, -0.05f), new Rgba(0.2f, 0.2f, 0.22f), Vec3.Zero, false);
            var g = Build.Box(t, new Vec3(0.46f, 1.0f, 0.13f), gp + new Vec3(0, 0.6f, 0), tc, Vec3.Zero, false);
            g.name = "gauge";
            var gs = g.transform.localScale;
            g.transform.localScale = new Vector3(gs.x, 0.01f, gs.z);
            Gauge[k] = g;
            // Build.banner (TODO-L2): a board in the team colour for now
            Build.Board(t, TeamRules.TeamNames[k] + " POOL", c + new Vec3((float)R.Side(k) * 2.9f, 0, 0), k == 0 ? 90.0 : -90.0, 72);
        }

        // ------------------------------------------------------------------ the match (server, game.gd:229-337)

        public override void ServerStart()
        {
            if (Game.Roster.ShortRounds)
                RoundTime = Math.Min(RoundTime, 12.0);
            if (QuietLab)
                RoundTime = 999.0;
            Balance();
            base.ServerStart();
        }

        /// <summary>game.gd:241-260 _balance: filler bots, at least 2 v 2 (4 v 4 in bucket_bots) and even teams; a
        /// human who joins takes a bot's place.</summary>
        void Balance()
        {
            if (!BotsOn() || QuietLab)
                return;
            int perTeam = Lab == "bucket_bots" ? 4 : 2;
            for (int k = 0; k < 12; k++)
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
                if (a0 + a1 >= R.MaxPlayers)
                    return;
                AddBot(asm < ab ? small : 0);
            }
        }

        /// <summary>bots.gd on(): the pre-match BOTS row ("on" / "off"), else the yard's BOTS box (and lab bots_off*).</summary>
        bool BotsOn()
        {
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            if (Lab.StartsWith("bots_off", StringComparison.Ordinal))
                return false;
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        int FillerOn(int t)
        {
            foreach (int pid in _r.MyBots)
                if (Teams.Get(pid, -1) == t && Game.PlayersByPeer.ContainsKey(pid))
                    return pid;
            return 0;
        }

        /// <summary>game.gd:270-282 _add_bot.</summary>
        int AddBot(int t)
        {
            int pid = 940;
            while (Game.PlayersByPeer.ContainsKey(pid) || _r.MyBots.Contains(pid))
                pid += 1;
            int k = pid - 940;
            Teams[pid] = t;
            var d = new GdDict<string, object?>();
            foreach (var kv in SpawnData(pid).Values)
                d[kv.Key] = kv.Value;
            d["peer"] = (long)pid;
            d["name"] = "Bot " + R.BotNames[k % R.BotNames.Length];
            d["color"] = PlayerBody.ColorData(Rgba.FromHsv(GdMath.FMod(k * 0.17 + 0.1, 1.0), 0.55, 0.9));
            _r.MyBots.Add(pid);
            ((GameSession)Game).SpawnAt("player", R.RoundSpawn(Sync(), pid) + Vec3.UnitY, Quat.Identity, d);
            Game.Inputs[pid] = new InputFrame { Held = Buttons.Jump, Aim = GdVec.Forward };   // bots are "ready" on the card
            return pid;
        }

        /// <summary>game.gd:285-293 _remove_bot.</summary>
        void RemoveBot(int pid)
        {
            Game.PlayersByPeer.TryGetValue(pid, out var b);
            _r.MyBots.Remove(pid);
            Teams.Remove(pid);
            Game.Inputs.Remove(pid);
            S.BState.Remove(pid);
            if (b != null && b.Valid)
                Game.Despawn(b.Eid);
        }

        /// <summary>game.gd:296-302 spawn_data: a human with no team joins the first present filler bot's team.</summary>
        public override SpawnData SpawnData(int pid)
        {
            R.SpawnTeam(Sync(), pid, Game.Roster.Players.ContainsKey(pid) && !_r.MyBots.Contains(pid));
            return TeamSpawnData(pid);
        }

        public override void OnPlayerSpawned(IPlayer p)
        {
            if (_r.MyBots.Contains(p.PeerId) || RoundN == 0)
                return;
            Balance();
            if (InRound(p.PeerId))
                Respawn(p, R.RoundSpawn(Sync(), p.PeerId) + new Vec3(0, 0.5f, 0));
        }

        public override Vec3? BenchSpot(IPlayer p) => R.BenchSpot();
        public override Vec3 HomeDir(int team, Vec3 from) => R.HomeDir(team, from);
        public override Vec3 SpawnPoint(int pid, int idx) => R.RoundSpawn(Sync(), pid);
        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(Sync(), pid);
        public override List<int> TimeoutWinners() => R.TimeoutWinners(S, Sync());
        public override List<string> RoundLines() => new List<string>();   // the two pool bars say it

        /// <summary>game.gd:338-358 setup_round: empty pools, the cap from the biggest team, a fresh ring of buckets.</summary>
        public override void SetupRound(int n)
        {
            S.Pool[0] = S.Pool[1] = 0.0;
            S.Wob[0] = S.Wob[1] = 0.0;
            S.PoolQ[0] = S.PoolQ[1] = 0;
            int biggest = Math.Max(TeamIds(0).Count, TeamIds(1).Count);
            S.Cap = R.PoolCapBase + R.PoolCapPer * Math.Max(biggest, 1);
            foreach (var b in Buckets)
                if (b != null && b.Valid)
                    Game.Despawn(b.Eid);
            Buckets.Clear();
            S.Buckets.Clear();
            S.Lvl.Clear(); S.Holder.Clear(); S.Thrower.Clear(); S.FlyT.Clear(); S.Pv.Clear();
            S.RelT.Clear(); S.RelBy.Clear(); S.Idle.Clear(); S.FxAcc.Clear(); S.FxT.Clear();
            int count = Math.Clamp(Players().Count + 2, 4, 12);
            if (Lab == "bucket_deliver" || Lab == "bucket_spill")
                count = 2;
            var gs = (GameSession)Game;
            for (int i = 0; i < count; i++)
            {
                var at = R.BucketHome(i, count);
                var b = (IProp)gs.SpawnAt("prop", at, Quat.Identity, new GdDict<string, object?>
                {
                    ["name"] = R.BName,
                    ["parts"] = new List<object?>
                    {
                        new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = R.BR, ["height"] = R.BH, ["color"] = new List<object?> { 0.7, 0.72, 0.76, 1.0 } },
                    },
                    ["mass"] = 1.5, ["fragility"] = 0.0, ["friction"] = 0.8, ["adamp"] = 1.0, ["model"] = "survival/bucket",
                });
                SetInertia(b, 1.5);
                Buckets.Add(b);
                S.Buckets.Add(new BbBucket { Eid = b.Eid, Pos = at, Mass = 1.5 });
                S.Lvl[b.Eid] = 0.0;
            }
        }

        /// <summary>b.inertia = ONE * mass * 0.35 (what player.gd's carry torque assumes).</summary>
        static void SetInertia(IEntity e, double mass)
        {
            if (e is Component c && c.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.inertiaTensorRotation = Quaternion.identity;
                rb.inertiaTensor = Vector3.one * (float)(mass * 0.35);
            }
        }

        // ------------------------------------------------------------------ rules wiring (server)

        string PhaseName => Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Post ? "post" : "done";

        /// <summary>The rules' view of the players: bodies in players_by_peer order, what each holds (an index into
        /// S.Buckets), teams (the mode's own dictionaries), names, filler bots.</summary>
        BbRoster Sync()
        {
            _r.Teams = Teams;
            _r.TeamPlan = TeamPlan;
            _r.Bodies.Clear();
            foreach (var kv in Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null || !p.Valid)
                    continue;
                int held = -1;
                if (p.GrabTarget is IEntity g && g.Valid)
                    for (int i = 0; i < Buckets.Count; i++)
                        if (ReferenceEquals(Buckets[i], g) && S.Lvl.Has(g.Eid))
                            held = i;
                _r.Bodies[kv.Key] = new BbBody
                {
                    Pid = kv.Key, PName = p.PName, Pos = p.Position, Vel = p.Velocity, AimFlat = p.AimFlat, Knocked = p.Knocked,
                    Benched = p.Benched, Mass = p.Mass, Held = held, GrabLock = p is PlayerBody pb && pb.GrabLock,
                };
            }
            _r.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _r.Names[kv.Key] = kv.Value.Name;
            return _r;
        }

        /// <summary>The buckets as the rules see them (position, velocity, upright-ness, mass, last toucher).</summary>
        void SyncBuckets()
        {
            for (int i = 0; i < Buckets.Count && i < S.Buckets.Count; i++)
            {
                var e = Buckets[i];
                var b = S.Buckets[i];
                if (e == null || !e.Valid)
                    continue;
                b.Pos = e.Position;
                b.Vel = e.Velocity;
                b.UpY = Vec3.Transform(Vec3.UnitY, e.Rotation).Y;
                b.Mass = e.Mass;
                b.LastToucher = e.Meta.TryGetValue("last_toucher", out var lt) ? (int)GdVar.Int(lt) : 0;
            }
        }

        (int B, Vec2 M) InputOf(int pid)
            => Game.Inputs.TryGetValue(pid, out var f) ? ((int)f.Held, f.Move) : (0, Vec2.Zero);

        IProp? BucketOf(int eid)
        {
            foreach (var b in Buckets)
                if (b != null && b.Valid && b.Eid == eid)
                    return b;
            return null;
        }

        /// <summary>Write back grab locks and do the logged engine calls in order; then every carrier holds its bucket
        /// by the HANDLE (game.gd:508-509).</summary>
        void Apply()
        {
            foreach (var b in _r.Bodies.Values())
                if (b.GrabLock && Game.PlayersByPeer.TryGetValue(b.Pid, out var bp) && bp is PlayerBody pbl && !pbl.GrabLock)
                    pbl.GrabLock = true;
            if (S.Log.Count > 0)
            {
                var log = new List<BbCall>(S.Log);
                S.Log.Clear();
                foreach (var c in log)
                {
                    Game.PlayersByPeer.TryGetValue(c.A, out var p);
                    bool pv = p != null && p.Valid;
                    switch (c.Kind)
                    {
                        case "release":
                            if (pv) p!.Release();
                            break;
                        case "force":
                            if (pv) p!.ApplyCentralForce(c.V);
                            break;
                        case "imp":
                            if (pv) p!.ApplyCentralImpulse(c.V);
                            break;
                        case "knock":
                            if (pv && p is PlayerBody pk) pk.Knock(c.X);
                            if (Lab == "bucket_spill") _lab["splash_hits"] = (long)GdVar.Int(_lab.Get("splash_hits", 0L)) + 1;
                            break;
                        case "reset":
                            if (BucketOf(c.A) is IProp rp)
                            {
                                ResetProp(rp, c.V);
                                rp.LastV = Vec3.Zero;
                                Game.Fx("poof", c.V, 0.5);
                            }
                            break;
                        case "mass":
                            if (BucketOf(c.A) is IProp mp)
                            {
                                mp.Mass = (float)c.X;
                                SetInertia(mp, c.X);
                            }
                            break;
                        case "sfx":
                            Game.Sfx(c.Text, Vec3.Zero, c.Text == "ding" ? 0.9 : 0.8, c.X);
                            break;
                        case "say":
                            Game.Announce(c.Text, c.Big);
                            break;
                        case "end":
                            EndRound(c.W ?? new List<int>());
                            break;
                    }
                }
            }
            foreach (var p in Players())
                if (p is PlayerBody pb && pb.Valid && pb.GrabTarget is IEntity g && g.Valid && S.Lvl.Has(g.Eid))
                    pb.GrabLocal = R.Handle;   // carried by the handle: hangs level at the hold point, low enough for the taps
        }

        public override InputFrame? BotInput(int pid, double t) => R.BotInput(S, Sync(), pid, t, PhaseName, Game.Rng);

        public override void ServerTick(double dt)
        {
            S.Bt += dt;
            SyncBuckets();
            if (GdMath.FMod(S.Bt, 0.5) < dt)
                Balance();
            foreach (int pid in new List<int>(_r.MyBots))
                Game.Inputs[pid] = R.BotInput(S, Sync(), pid, S.Bt, PhaseName, Game.Rng);
            if (Lab == "bucket_bots")
                Game.Inputs[1] = R.BotInput(S, Sync(), 1, S.Bt, PhaseName, Game.Rng);
            if (Phase == RoundPhase.Play && QuietLab)
                LabTick(dt);   // sets the host's input for this tick
            base.ServerTick(dt);
            _syncT += dt;
            if (_syncT >= 0.1)
            {
                _syncT = 0.0;
                Broadcast();
            }
            if (Phase == RoundPhase.Done && Lab == "bucket_bots" && !LabDone)
                BotsVerdict();
        }

        public override void RoundTick(double dt)
        {
            SyncBuckets();
            var r = Sync();
            R.RoundTick(S, r, dt, InputOf);
            Apply();
        }

        /// <summary>game.gd:711-719 on_slap: slapping a carrier spills some of their bucket.</summary>
        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (!(b is IPlayer bp))
                return;
            SyncBuckets();
            var r = Sync();
            if (r.Bodies.TryGetValue(bp.PeerId, out var body))
                R.OnSlap(S, r, body, PhaseName);
            Apply();
        }

        /// <summary>game.gd:722-724 on_prop_fell: a bucket off the map goes home (others: the default).</summary>
        public override void OnPropFell(IProp prop)
        {
            int i = Buckets.IndexOf(prop);
            if (i < 0)
            {
                base.OnPropFell(prop);
                return;
            }
            R.OnPropFell(S, S.Buckets[i]);
            Apply();
        }

        // ------------------------------------------------------------------ sync + client side (game.gd:735-806)

        void Broadcast()
        {
            _out.P0 = (float)GdMath.Snapped(S.Pool[0], 0.1);
            _out.P1 = (float)GdMath.Snapped(S.Pool[1], 0.1);
            _out.Cap = (float)S.Cap;
            _out.W0 = (float)S.Wob[0];
            _out.W1 = (float)S.Wob[1];
            _out.Levels.Clear();
            foreach (var b in Buckets)
                if (b != null && b.Valid)
                    _out.Levels.Add((b.Eid, (float)GdMath.Snapped(S.Lvl.Get(b.Eid, 0.0), 0.1)));
            Game.Net.ToAll(_out, Delivery.UnreliableOrdered, 1);   // (+ the host's own copy when it plays)
        }

        void OnState(BbStateMsg m)
        {
            ClHas = true;
            ClPools[0] = m.P0;
            ClPools[1] = m.P1;
            ClCap = m.Cap;
            ClWob[0] = m.W0;
            ClWob[1] = m.W1;
            ClLevels.Clear();
            foreach (var (e, l) in m.Levels)
                ClLevels[e] = l;
        }

        void Update()
        {
            if (Game != null && !Game.Roster.Dedicated)
                ClientFrame(Time.deltaTime);
        }

        /// <summary>game.gd:756-801 _process: pool water and gauge heights from the state, the wobble tilt, and a water
        /// disc inside every bucket at its level.</summary>
        public override void ClientFrame(double dt)
        {
            if (!ClHas)
                return;
            double c = Math.Max(ClCap, 1.0);
            double tm = Time.realtimeSinceStartupAsDouble;
            for (int k = 0; k < 2; k++)
            {
                var node = PoolWater[k];
                if (node == null)
                    continue;
                double f = GdMath.Clamp(ClPools[k] / c, 0.0, 1.0);
                double h = f * (R.RimH - 0.08) + 0.02;
                var s = node.transform.localScale;
                node.transform.localScale = new Vector3(s.x, (float)(h * 0.5), s.z);   // (a Unity cylinder is 2 m tall)
                var lp = node.transform.localPosition;
                node.transform.localPosition = new Vector3(lp.x, (float)(0.04 + h * 0.5), lp.z);
                double wb = ClWob[k];
                node.transform.localRotation = Quat.CreateFromYawPitchRoll(0f, (float)(Math.Sin(tm * 17.0) * wb * 7.0 * Math.PI / 180.0),
                    (float)(Math.Cos(tm * 13.0) * wb * 7.0 * Math.PI / 180.0)).ToUnity();
                var g = Gauge[k];
                if (g != null)
                {
                    double gh = Math.Max(f * R.GaugeH, 0.01);
                    var gs = g.transform.localScale;
                    g.transform.localScale = new Vector3(gs.x, (float)gh, gs.z);
                    var gp = g.transform.localPosition;
                    g.transform.localPosition = new Vector3(gp.x, (float)(0.08 + gh * 0.5), gp.z);
                }
            }
            foreach (var e in new List<int>(Discs.Keys))
            {
                if (!ClLevels.ContainsKey(e) || Discs[e] == null || !Game.Entities.ContainsKey(e))
                {
                    if (Discs[e] != null)
                        Destroy(Discs[e]);
                    Discs.Remove(e);
                }
            }
            foreach (var kv in ClLevels)
            {
                if (!Game.Entities.TryGetValue(kv.Key, out var ent) || !(ent is Component ec) || !ent.Valid)
                    continue;
                if (!Discs.TryGetValue(kv.Key, out var disc) || disc == null)
                {
                    disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    disc.name = "water_disc";
                    DestroyImmediate(disc.GetComponent<Collider>());
                    if (!Build.Draws)
                        Destroy(disc.GetComponent<Renderer>());
                    else
                        disc.GetComponent<Renderer>().material.color = Water.ToUnity();
                    disc.transform.SetParent(ec.transform, false);
                    disc.transform.localScale = new Vector3((float)(R.BR * 0.81 * 2.0), 0.01f, (float)(R.BR * 0.81 * 2.0));
                    Discs[kv.Key] = disc;
                }
                double fl = GdMath.Clamp(kv.Value / R.BucketL, 0.0, 1.0);
                disc.SetActive(fl > 0.02);
                disc.transform.localPosition = new Vector3(0, (float)(-R.BH * 0.5 + 0.05 + fl * (R.BH - 0.1)), 0);
            }
        }

        double BucketLevel(int eid) => ClLevels.TryGetValue(eid, out var l) ? l : 0.0;

        public override HudData Hud()
        {
            var h = base.Hud();
            var bars = new List<object?>();
            var hb = R.HudBars(S);
            for (int k = 0; k < 2; k++)
            {
                var c = TeamColor(k);
                bars.Add(new GdDict<string, object?> { ["text"] = hb[k].Text, ["v"] = hb[k].V, ["c"] = new List<object?> { (double)c.R, (double)c.G, (double)c.B, (double)c.A } });
            }
            h.Extra["bars"] = bars;
            return h;
        }

        /// <summary>game.gd:821-840 prompt_for (reads the held bucket's level from the client state).</summary>
        public override string PromptFor(IPlayer p)
        {
            int t = p.Team;
            if (t < 0 || t > 1)
                return "";
            IEntity? held = null;
            if ((p.NetFlags & 1) != 0)
                Game.Entities.TryGetValue(p.NetFlags >> 8, out held);
            if (held != null && held.Valid && held is IProp hp && hp.PName == R.BName)
            {
                double L = BucketLevel(held.Eid);
                string amt = GdFormat.F("bucket %d/%d L", GdMath.RoundI(L), GdMath.RoundI(R.BucketL));
                if (R.Flat(p.Position, R.PoolC(t)) < R.PoolR + 1.6)
                    return "pour    " + amt;
                if (R.Flat(p.Position, R.PoolC(1 - t)) < R.PoolR + 1.6)
                    return "WRONG POOL    " + amt;
                if (L < R.BucketL - 0.5 && R.Flat(p.Position, Vec3.Zero) < 2.2)
                    return "fill at a tap    " + amt;
                if (L < 1.0)
                    return "EMPTY";
                return "{sprint} run (spills)    {slap} SPLASH    " + amt;
            }
            if (R.Flat(p.Position, R.PoolC(1 - t)) < R.PoolR + 1.1)
                return "{slap} slosh";
            return "";
        }

        /// <summary>game.gd:843-849 extra_results.</summary>
        public override List<string> ExtraResults()
        {
            var lines = new List<string> { GdFormat.F("Water poured this match: RED %d L, BLUE %d L", GdMath.RoundI(S.Total[0]), GdMath.RoundI(S.Total[1])) };
            Scoring.AwardTop(lines, R.Rounded(S.Poured), "Bucket Brigadier: %s (%d L poured)");
            var stolen = new GdDict<int, double>();
            foreach (var kv in S.Stolen) stolen[kv.Key] = kv.Value;
            Scoring.AwardTop(lines, R.Rounded(stolen), "Pickpocket: %s (%d buckets stolen)");
            Scoring.AwardTop(lines, R.Rounded(S.Sloshed), "Pool Shark: %s (%d L sloshed out)");
            Scoring.AwardTop(lines, R.Rounded(S.Spilled), "Leaky Bucket: %s (%d L on the lawn)", AwardKind.Shame);
            return lines;
        }

        // ------------------------------------------------------------------ labs (game.gd:395-406, 1004-1287)

        static double Sum<T>(GdDict<int, T> d) { double s = 0; foreach (var v in d.Values()) s += Convert.ToDouble(v); return s; }
        static double Snap(double v, double step) => GdMath.Snapped(v, step);
        IPlayer? Body(int pid) => Game.PlayersByPeer.TryGetValue(pid, out var p) && p != null && p.Valid ? p : null;
        void Fail(string why) => LabM["FAIL"] = why;
        double Lvl(IProp b) => S.Lvl.Get(b.Eid, 0.0);
        void SetLvl(IProp b, double v) => S.Lvl[b.Eid] = v;

        /// <summary>bucket_bots (game.gd:395-406): the match finishes with a winner and &gt;= 60 L delivered.</summary>
        void BotsVerdict()
        {
            LabDone = true;
            var w = Rounds.MatchWinners();
            LabM["rounds"] = (long)RoundN;
            LabM["team_wins"] = Rounds.TeamWins[0] + "," + Rounds.TeamWins[1];
            LabM["litres"] = GdMath.RoundI(S.Total[0]) + "," + GdMath.RoundI(S.Total[1]);
            LabM["total_L"] = S.Total[0] + S.Total[1];
            LabM["poured"] = GdMath.RoundI(Sum(S.Poured));
            LabM["spilled"] = GdMath.RoundI(Sum(S.Spilled));
            LabM["steals"] = GdMath.RoundI(Sum(S.Stolen));
            LabM["sloshed"] = GdMath.RoundI(Sum(S.Sloshed));
            LabM["splashes"] = GdMath.RoundI(Sum(S.Splashed));
            LabM["players"] = (long)Players().Count;
            LabM["winner"] = w.Count > 0 ? TeamRules.TeamNames[TeamOf(w[0])] : "none";
            if (w.Count == 0 || S.Total[0] + S.Total[1] < 60.0)
                Fail("no winner or too little water delivered");
        }

        void LabTick(double dt)
        {
            if (LabDone)
                return;
            var host = Body(1);
            if (host == null || Buckets.Count == 0)
                return;
            if (!_labOn)
            {
                _labOn = true;
                _labStep = 0;
                _labT = 0.0;
            }
            _labT += dt;
            if (Lab == "bucket_deliver") LabDeliver(host);
            else if (Lab == "bucket_rules") LabRules(host);
            else LabSpill(host);
        }

        void Next(int step)
        {
            _labStep = step;
            _labT = 0.0;
        }

        void SetIn(int pid, Vec2 m, Vec3 aim, int b) => Game.Inputs[pid] = new InputFrame { Move = m, Aim = aim, Held = (Buttons)b };

        /// <summary>game.gd:1022-1027 _hold: the host holds bucket b (the mode grabs it for them).</summary>
        void Hold(IPlayer host, IProp b, Vec3 aim, Vec2 m = default, int extra = 0)
        {
            SetIn(1, m, aim, 2 | extra);
            if (!ReferenceEquals(host.GrabTarget, b))
            {
                if (host.GrabTarget != null)
                    host.Release();
                host.Grab(b);
            }
        }

        /// <summary>game.gd:1282-1287 _once: true on the first tick at or after `at` s into the step.</summary>
        bool Once(string key, double at)
        {
            string k = "once_" + _labStep + "_" + key;
            if (_labT >= at && !_lab.Has(k))
            {
                _lab[k] = true;
                return true;
            }
            return false;
        }

        static Vec3 Flat3(Vec3 v) => new Vec3(v.X, 0, v.Z);
        static Vec3 Norm(Vec3 v) => v.Length() > 1e-6f ? Vec3.Normalize(v) : Vec3.Zero;
        static Vec2 Limit(Vec2 v, double len) => v.Length() > len ? v * (float)(len / v.Length()) : v;

        /// <summary>bucket_deliver (game.gd:1032-1075): fill under a tap, walk it home, the pool rises by what poured.</summary>
        void LabDeliver(IPlayer host)
        {
            int tm = TeamOf(1);
            var b = Buckets[0];
            var own = R.PoolC(tm);
            int k = tm == 0 ? 1 : 0;   // a tap on our side
            var s = R.Noz(k);
            var d = Norm(s);
            if (_labStep == 0)
            {
                if (_labT < 0.05)
                {
                    Respawn(host, s + d * 0.9f + Vec3.UnitY);
                    ResetProp(b, s + new Vec3(0, 1.2f, 0));
                }
                Hold(host, b, -d);
                if (Lvl(b) >= R.BucketL - 0.01 || _labT > 5.0)
                {
                    LabM["filled_L"] = Snap(Lvl(b), 0.1);
                    LabM["fill_s"] = Snap(_labT, 0.1);
                    Next(1);
                }
            }
            else
            {
                var to = Norm(new Vec3(-own.X, 0, -own.Z));
                var dest = own + to * (float)(R.PoolR + 0.45);
                var mv = new Vec3(dest.X - host.Position.X, 0, dest.Z - host.Position.Z);
                var aim = Norm(Flat3(own - host.Position));
                if (!_lab.Has("arrived") && R.PoolAt(b.Position) == tm)
                {
                    _lab["arrived"] = Lvl(b);
                    _lab["pool0"] = S.Pool[tm];
                }
                Hold(host, b, aim, mv.Length() > 0.25f ? Limit(new Vec2(mv.X, mv.Z), 1.0) : Vec2.Zero);
                if ((_lab.Has("arrived") && Lvl(b) < 0.05) || _labT > 8.0)
                {
                    double arrived = GdVar.Float(_lab.Get("arrived", -1.0));
                    double filled = (double)LabM["filled_L"]!;
                    LabM["arrived_L"] = Snap(arrived, 0.1);
                    LabM["walk_spilt_L"] = Snap(filled - arrived, 0.1);
                    LabM["pool_L"] = Snap(S.Pool[tm], 0.1);
                    LabM["other_pool_L"] = Snap(S.Pool[1 - tm], 0.1);
                    LabM["poured_credit"] = Snap(S.Poured.Get(1, 0.0), 0.1);
                    LabM["seconds"] = Snap(_labT, 0.1);
                    if (filled < R.BucketL - 0.1)
                        Fail("the bucket didn't fill under the tap");
                    else if (arrived < 6.0)
                        Fail(GdFormat.F("arrived with only %.1f L", arrived));
                    else if (S.Pool[tm] < arrived * 0.95 + GdVar.Float(_lab.Get("pool0", 0.0)) - 0.01 || S.Pool[1 - tm] > 0.0)
                        Fail("the pool didn't rise by what was poured");
                    LabDone = true;
                }
            }
        }

        /// <summary>bucket_spill (game.gd:1081-1184): tipped / walked / sprinted / slapped / thrown buckets.</summary>
        void LabSpill(IPlayer host)
        {
            int tm = TeamOf(1);
            var b = Buckets[0];
            var start = new Vec3(-4.0f, 1.0f, 5.0f);
            if (_foe == 0)
                _foe = AddBot(1 - tm);
            var foe = Body(_foe);
            SetIn(_foe, Vec2.Zero, new Vec3(-1, 0, 0), 0);
            var right = new Vec3(1, 0, 0);
            switch (_labStep)
            {
                case 0:
                    SetIn(1, Vec2.Zero, right, 0);
                    if (_labT < 0.05)
                    {
                        Respawn(host, new Vec3(-6, 1, -5));
                        if (foe != null) Respawn(foe, new Vec3(6, 1, -5));
                        b.Position = new Vec3(0, (float)(R.BR + 0.05), 5.0f);
                        b.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitX, (float)(Math.PI * 0.5));
                        b.Velocity = Vec3.Zero;
                        b.AngularVelocity = Vec3.Zero;
                        SetLvl(b, R.BucketL);
                    }
                    if (_labT > 1.5)
                    {
                        LabM["tipped_left_L"] = Snap(Lvl(b), 0.1);
                        if (Lvl(b) > 2.0)
                            Fail("a bucket on its side kept its water");
                        Next(1);
                    }
                    break;
                case 1:
                case 2:
                {
                    bool sprint = _labStep == 2;
                    if (_labT < 0.05)
                    {
                        Respawn(host, start);
                        ResetProp(b, start + new Vec3(0.9f, 0.3f, 0));
                        _lab.Remove("go");
                    }
                    Hold(host, b, right, _labT < 0.5 ? Vec2.Zero : new Vec2(1, 0), sprint && _labT >= 0.5 ? 16 : 0);
                    if (_labT < 0.5)
                        SetLvl(b, R.BucketL);
                    else if (!_lab.Has("go"))
                        _lab["go"] = _labT;
                    if (_lab.Has("go") && host.Position.X - start.X >= 6.0)
                    {
                        string key = sprint ? "sprint" : "walk";
                        LabM[key + "_spilt_L"] = Snap(R.BucketL - Lvl(b), 0.1);
                        LabM[key + "_s"] = Snap(_labT - GdVar.Float(_lab["go"]), 0.01);
                        if (!sprint && R.BucketL - Lvl(b) > 3.0)
                            Fail("walking spilled too much");
                        if (sprint)
                        {
                            double ss = (double)LabM["sprint_spilt_L"]!, ws = (double)LabM.Get("walk_spilt_L", 0.0)!;
                            if (ss <= ws + 0.3 || ss > ws + 3.0 || (double)LabM["sprint_s"]! >= (double)LabM.Get("walk_s", 99.0)!)
                                Fail("sprinting should be faster and spill more");
                        }
                        Next(_labStep + 1);
                    }
                    else if (_labT > 6.0)
                    {
                        Fail(GdFormat.F("carry step %d never got 6 m", (long)_labStep));
                        Next(_labStep + 1);
                    }
                    break;
                }
                case 3:
                    // The enemy carries a full bucket; the host slaps them.
                    if (_labT < 0.05)
                    {
                        host.Release();
                        Respawn(host, new Vec3(0, 1, 5));
                        if (foe != null)
                        {
                            Respawn(foe, new Vec3(0.9f, 1, 5));
                            ResetProp(b, new Vec3(1.8f, 1.3f, 5));
                        }
                    }
                    SetIn(1, Vec2.Zero, right, Math.Abs(_labT - 0.7) < 0.01 ? 4 : 0);
                    if (foe != null)
                    {
                        SetIn(foe.PeerId, Vec2.Zero, right, 2);
                        if (_labT < 0.6)
                        {
                            if (!ReferenceEquals(foe.GrabTarget, b))
                                foe.Grab(b);
                            SetLvl(b, R.BucketL);
                        }
                    }
                    if (_labT > 1.6)
                    {
                        LabM["slapped_left_L"] = Snap(Lvl(b), 0.1);
                        if (Lvl(b) > R.BucketL * (1.0 - R.HitSpill) + 0.3)
                            Fail("slapping a carrier didn't spill");
                        Next(4);
                    }
                    break;
                case 4:
                    // The host throws a full bucket at the enemy standing 6 m away.
                    if (_labT < 0.05)
                    {
                        if (foe != null)
                        {
                            foe.Release();
                            Respawn(foe, new Vec3(2.4f, 1, -3));
                        }
                        Respawn(host, new Vec3(-4.0f, 1, -3));
                        ResetProp(b, new Vec3(-3.1f, 1.3f, -3));
                        _lab["splash_hits"] = 0L;
                        _lab.Remove("thrown");
                    }
                    if (_labT < 0.8)
                    {
                        Hold(host, b, right);
                        SetLvl(b, R.BucketL);
                    }
                    else if (!_lab.Has("thrown"))
                    {
                        _lab["thrown"] = true;
                        SetIn(1, Vec2.Zero, right, 2 | 4);
                    }
                    else
                        SetIn(1, Vec2.Zero, right, 0);
                    if (foe != null && foe.Knocked > 0.0)
                        _lab["foe_knocked"] = true;
                    if (_labT > 3.2)
                    {
                        long hits = GdVar.Int(_lab.Get("splash_hits", 0L));
                        LabM["thrown_left_L"] = Snap(Lvl(b), 0.1);
                        LabM["splash_knocked"] = hits;
                        LabM["splashes"] = S.Splashed.Get(1, 0L);
                        if (Lvl(b) > 0.05 || S.Splashed.Get(1, 0L) < 1)
                            Fail("a thrown bucket didn't splash");
                        else if (hits < 1)
                            Fail("the splash didn't knock the enemy over");
                        LabDone = true;
                    }
                    break;
            }
        }

        /// <summary>bucket_rules (game.gd:1190-1278): slosh amount and cooldown, the steal lock, a fast release over your
        /// own pool pours, the card's round time.</summary>
        void LabRules(IPlayer host)
        {
            int tm = TeamOf(1);
            int et = 1 - tm;
            var b = Buckets[0];
            if (_foe == 0)
                _foe = AddBot(et);
            var foe = Body(_foe);
            SetIn(_foe, Vec2.Zero, new Vec3(-1, 0, 0), 0);
            SetIn(1, Vec2.Zero, new Vec3(1, 0, 0), 0);
            switch (_labStep)
            {
                case 0:
                {
                    var c = R.PoolC(et);
                    var at = c - new Vec3((float)R.Side(et), 0, 0) * (float)(R.PoolR + 0.5);
                    var aim = new Vec3((float)R.Side(et), 0, 0);
                    if (_labT < 0.05)
                    {
                        Respawn(host, at + Vec3.UnitY);
                        if (foe != null) Respawn(foe, new Vec3(0, 1, 6));
                        S.Pool[et] = 20.0;
                    }
                    bool press = Once("p1", 0.5) || Once("p2", 1.0) || Once("p3", 0.6 + R.SloshCd);
                    SetIn(1, Vec2.Zero, aim, press ? 4 : 0);
                    if (Once("s1", 1.3))
                        LabM["slosh_after_2_presses_L"] = Snap(20.0 - S.Pool[et], 0.01);
                    if (_labT > 0.6 + R.SloshCd + 0.3)
                    {
                        LabM["slosh_after_cd_L"] = Snap(20.0 - S.Pool[et], 0.01);
                        if (Math.Abs((double)LabM["slosh_after_2_presses_L"]! - R.SloshL) > 0.01 || Math.Abs((double)LabM["slosh_after_cd_L"]! - 2.0 * R.SloshL) > 0.01)
                            Fail("slosh amount / cooldown");
                        Next(1);
                    }
                    break;
                }
                case 1:
                    if (_labT < 0.05)
                    {
                        Respawn(host, new Vec3(-1.0f, 1, -5));
                        if (foe != null) Respawn(foe, new Vec3(0.0f, 1, -5));
                        ResetProp(b, new Vec3(-0.5f, 1.2f, -5));
                        SetLvl(b, 4.0);
                    }
                    if (Once("g1", 0.3) && foe != null)
                        foe.Grab(b);
                    if (Once("g2", 0.6))
                        host.Grab(b);   // the steal
                    if (Once("g3", 0.9) && foe != null)
                        foe.Grab(b);   // straight back: locked
                    // (No {grab} input: a mode-given grab stays in hand, and a fresh press would let go.)
                    if (Once("c1", 0.8))
                        LabM["steal_holder_is_host"] = S.Holder.Get(b.Eid, 0) == 1;
                    if (Once("c2", 1.2))
                    {
                        LabM["steal_back_refused"] = S.Holder.Get(b.Eid, 0) == 1;
                        LabM["steals"] = S.Stolen.Get(1, 0L) + S.Stolen.Get(_foe, 0L);
                        if (!(bool)LabM["steal_holder_is_host"]! || !(bool)LabM["steal_back_refused"]! || (long)LabM["steals"]! != 1L)
                            Fail("steal lock");
                    }
                    if (_labT > 2.1)
                    {
                        host.Release();
                        foe?.Release();
                        Next(2);
                    }
                    break;
                case 2:
                {
                    var own = R.PoolC(tm);
                    if (_labT < 0.05)
                    {
                        Respawn(host, own - new Vec3((float)R.Side(tm), 0, 0) * (float)(R.PoolR + 0.4) + Vec3.UnitY);
                        if (foe != null) Respawn(foe, new Vec3(0, 1, 6));
                        S.Pool[tm] = 0.0;
                        S.Splashed.Remove(1);
                        ResetProp(b, own + new Vec3(0, 1.3f, 0));
                        SetLvl(b, R.BucketL);
                    }
                    if (_labT > 0.1 && _labT < 0.2)
                    {
                        SetLvl(b, R.BucketL);
                        Hold(host, b, new Vec3((float)R.Side(tm), 0, 0));
                    }
                    else if (Once("flick", 0.2))
                    {
                        S.Pool[tm] = 0.0;
                        SetLvl(b, R.BucketL);
                        b.Position = own + new Vec3(0, 1.0f, 0);
                        host.Release();
                        b.Velocity = new Vec3(0, 6.0f, 0);   // a hard flick upward, right over the pool
                    }
                    if (_labT > 2.5)
                    {
                        LabM["own_pool_release_splashes"] = S.Splashed.Get(1, 0L);
                        LabM["own_pool_got_L"] = Snap(S.Pool[tm], 0.1);
                        if (S.Splashed.Get(1, 0L) > 0 || S.Pool[tm] < R.BucketL * 0.9)
                            Fail("a release over your own pool should pour");
                        LabM["card_round_time"] = Meta.Card.How[3].Contains(GdFormat.F("%d s", (long)R.RoundT));
                        if (!(bool)LabM["card_round_time"]!)
                            Fail("card round time");
                        LabDone = true;
                    }
                    break;
                }
            }
        }
    }
}
