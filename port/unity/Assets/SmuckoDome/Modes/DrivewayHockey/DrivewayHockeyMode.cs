using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.DrivewayHockey;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.DrivewayHockey.HockeyRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.DrivewayHockey
{
    /// <summary>
    /// games/driveway_hockey/game.gd on RoundModeBase (wave 2). The rules are Core HockeyRules (engine-free); this class
    /// builds the rink and its goals, spawns the puck (the rules' can), the keepers (their bins), the oil and the car (their Gary), feeds the rules
    /// the bodies and the can and applies what they ask (respawns, can resets and stick-handling forces, knocks, calls,
    /// end_round), runs the bin goalies (_bins_tick, engine side), the filler bots (_balance) and the game's labs
    /// (hockey_shot, hockey_goal, hockey_rules, hockey_bots; Lab = Net.lab).
    /// GARAGE HOCKEY since 2026-12-23: its looks and words are HockeyLooks.cs. TODO-L2: the slippery oil for
    /// players (PlayerBody has no "slippery" ground yet: the oil only makes the can slide), prompts, HOCKEY_LOG.
    /// </summary>
    public sealed class DrivewayHockeyMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "driveway_hockey",
            Name = "GARAGE HOCKEY",
            Type = MatchFormat.Teams,
            Music = "sporty",
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Shoot the glowing puck into the other team's roller door.",
                How = new[]
                {
                    "{slap} near the puck: shoot where you look (aim at a teammate to pass).",
                    "Hold {grab} by the puck: keep it at your feet. {sprint} to get there first.",
                    "Get past the drum in goal and the oil. When headlights light up the middle lane, get out of it.",
                    "First to 3 goals takes the round; tied at the clock, next goal wins. Best of 3.",
                },
                Tip = "The car never brakes. Pass across its lane and let them run after it.",
                Team = "Teams",
            },
            ShotCam = "0,17,15,0,0,0.5",
            Settings = new[]   // game.gd META "settings"
            {
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "hockey_shot", "hockey_goal", "hockey_bots", "hockey_rules", "driveway_hockey_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        static readonly Rgba[] TeamCol = Core.Teams.TeamPlanner.TeamColors;
        static readonly Vec3[] LabAims = { new Vec3(1, 0, 0), new Vec3(0, 0, 1), new Vec3(-0.7071f, 0, -0.7071f), new Vec3(0.5f, 0, -0.866f) };

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : Game.Roster.Lab;
        bool QuietLab => Lab == "hockey_shot" || Lab == "hockey_goal" || Lab == "hockey_rules";

        public readonly HkState S = new HkState();
        readonly HkRoster _r = new HkRoster();
        public IProp? Puck;
        readonly IProp?[] _bins = new IProp?[2];
        readonly double[] _binDown = new double[2];
        IEntity? _car;
        readonly List<IProp> _oils = new List<IProp>();
        double _bt;
        // labs
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        readonly GdDict<string, object?> _lab = new GdDict<string, object?>();
        int _labStep;
        double _labT;

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundT;
            SpawnCenter = new Vec3(0, 1.0f, 0);
            MoveProfile = "party";
            _r.Teams = Teams;
            _r.MyBots = new List<int>();
        }

        // ------------------------------------------------------------------ level (every peer, game.gd:154-230)

        public override void BuildStatic()
        {
            // wall_in(-40..40): four tall player-only barriers
            for (int i = 0; i < 4; i++)
            {
                var w = new GameObject("wall" + i);
                w.layer = PhysicsLayers.Barrier;
                w.transform.SetParent(transform, false);
                bool x = i < 2;
                float sgn = i % 2 == 0 ? -1f : 1f;
                w.transform.localPosition = new Vector3(x ? sgn * 40.5f : 0, 19.5f, x ? 0 : sgn * 40.5f);
                w.AddComponent<BoxCollider>().size = x ? new Vector3(1, 45, 82) : new Vector3(82, 45, 1);
            }
            float HX = (float)R.HX, HZ = (float)R.HZ, GD = (float)R.GD, LW = (float)R.LaneW;
            var concrete = new Color(0.72f, 0.72f, 0.7f);
            Box("grass", new Vec3(80, 1, 80), new Vec3(0, -0.5f, 0), new Color(0.36f, 0.62f, 0.28f), true);
            Box("driveway", new Vec3((HX + GD + 1.0f) * 2.0f, 0.04f, HZ * 2.0f), new Vec3(0, 0.02f, 0), concrete, true);
            for (int t = 0; t < 2; t++)
            {
                float s = (float)R.Side(t);
                var tc = C(TeamCol[t]);
                Box("half" + t, new Vec3(HX, 0.01f, HZ * 2.0f - 0.1f), new Vec3(s * HX * 0.5f, 0.045f, 0), Color.Lerp(tc, concrete, 0.5f), false);
                Box("goal_line" + t, new Vec3(0.12f, 0.01f, HZ * 2.0f - 0.1f), new Vec3(s * HX, 0.052f, 0), Color.white, false);
                Garage(t, s, tc);
            }
            Box("centre_line", new Vec3(0.18f, 0.01f, HZ * 2.0f - 0.1f), new Vec3(0, 0.05f, 0), Color.white, false);
            // Side fences with Gary's lane through the middle (an invisible thicker wall behind keeps the can in).
            float seg = HX - LW * 0.5f;
            foreach (float sz in new[] { -1f, 1f })
                foreach (float sx in new[] { -1f, 1f })
                {
                    float cx = sx * (LW * 0.5f + seg * 0.5f);
                    Box("fence", new Vec3(seg, 1.2f, 0.2f), new Vec3(cx, 0.6f, sz * (HZ + 0.1f)), new Color(0.85f, 0.85f, 0.82f), true);
                    Box("fence_back", new Vec3(seg, 3.0f, 1.0f), new Vec3(cx, 1.5f, sz * (HZ + 0.7f)), Color.clear, true, invisible: true);
                }
            Box("garys_drive", new Vec3(LW + 0.6f, 0.03f, (float)R.CarPark + 3.0f - HZ), new Vec3(0, 0.015f, (HZ + (float)R.CarPark + 3.0f) * 0.5f), new Color(0.62f, 0.62f, 0.6f), false);
            Box("street", new Vec3(70, 0.03f, 9.0f), new Vec3(0, 0.015f, -HZ - 5.5f), new Color(0.22f, 0.22f, 0.24f), false);
            Box("garys_house", new Vec3(9.0f, 4.2f, 6.0f), new Vec3(0, 2.1f, (float)R.CarPark + 6.0f), new Color(0.82f, 0.78f, 0.68f), true);
        }

        /// <summary>game.gd:200-230 _garage: a house end with its open garage (the goal).</summary>
        void Garage(int t, float s, Color tc)
        {
            float HX = (float)R.HX, HZ = (float)R.HZ, GD = (float)R.GD, GW = (float)R.GW, GH = (float)R.GH;
            float front = HX + 0.25f, depth = 8.0f, top = 5.0f;
            var wallc = Color.Lerp(tc, new Color(0.95f, 0.92f, 0.85f), 0.55f);
            var wall = new Color(0.93f, 0.88f, 0.78f);
            float x0 = HX + 0.5f, xb = HX + 0.5f + GD, zs = GW * 0.5f + 0.5f, halfSide = (HZ + 0.6f - GW * 0.5f) * 0.5f;
            foreach (float sz in new[] { -1f, 1f })
                Box("front", new Vec3(0.5f, top, halfSide * 2.0f), new Vec3(s * front, top * 0.5f, sz * (GW * 0.5f + halfSide)), wallc, true);
            Box("lintel", new Vec3(0.5f, top - GH, GW), new Vec3(s * front, GH + (top - GH) * 0.5f, 0), wallc, true);
            foreach (float sz in new[] { -1f, 1f })
            {
                Box("house", new Vec3(depth - 0.5f, top, HZ + 0.6f - zs + 0.01f), new Vec3(s * (x0 + (depth - 0.5f) * 0.5f), top * 0.5f, sz * (zs + (HZ + 0.6f - zs) * 0.5f)), wall, true);
                Box("garage_side", new Vec3(GD, GH + 0.6f, 0.5f), new Vec3(s * (x0 + GD * 0.5f), (GH + 0.6f) * 0.5f, sz * (GW * 0.5f + 0.25f)), Color.Lerp(tc, Color.white, 0.15f), true);
            }
            Box("garage_top", new Vec3(depth - 0.5f, top - GH, GW + 1.0f), new Vec3(s * (x0 + (depth - 0.5f) * 0.5f), GH + (top - GH) * 0.5f, 0), wall, true);
            Box("house_back", new Vec3(HX + depth - xb, GH, GW + 1.0f), new Vec3(s * (xb + (HX + depth - xb) * 0.5f), GH * 0.5f, 0), wall, true);
            Box("garage_back", new Vec3(0.1f, GH, GW), new Vec3(s * (xb - 0.05f), GH * 0.5f, 0), tc, true);
        }

        static Color C(Rgba c) => new Color(c.R, c.G, c.B, c.A);

        void Box(string name, Vec3 size, Vec3 pos, Color col, bool collide, bool invisible = false)
        {
            var g = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(transform, false);
            g.transform.localPosition = pos.ToUnity();
            g.transform.localScale = new Vector3(size.X, size.Y, size.Z);
            if (!collide) DestroyImmediate(g.GetComponent<Collider>());
            if (Application.isBatchMode || invisible) Destroy(g.GetComponent<Renderer>());
            else g.GetComponent<Renderer>().material.color = col;
        }

        // ------------------------------------------------------------------ the rules' view (server)

        /// <summary>The bodies, the can and the teams as the rules see them (positions now).</summary>
        HkRoster Sync()
        {
            _r.Teams = Teams;
            _r.TeamPlan = TeamPlan;
            var seen = new HashSet<int>();
            foreach (var kv in Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null) continue;
                seen.Add(kv.Key);
                if (!_r.Bodies.TryGetValue(kv.Key, out var b))
                    _r.Bodies[kv.Key] = b = new HkBody { Pid = kv.Key };
                b.PName = p.PName;
                b.Pos = p.Position;
                b.Vel = p.Velocity;
                b.Eliminated = p.Eliminated;
                if (p is PlayerBody pb)
                {
                    b.AimFlat = pb.AimFlat;
                    b.Facing = pb.Facing;
                    b.Benched = pb.Benched;
                    b.Knocked = pb.Knocked;
                    b.Frozen = pb.Frozen;
                    b.Grabbing = pb.GrabTarget != null;
                }
            }
            foreach (var k in _r.Bodies.Keys())
                if (!seen.Contains(k))
                    _r.Bodies.Remove(k);
            _r.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _r.Names[kv.Key] = kv.Value.Name;
            if (Puck != null && Puck.Valid)
            {
                S.Puck.Pos = Puck.Position;
                S.Puck.Vel = Puck.Velocity;
                S.Puck.AngVel = Puck.AngularVelocity;
                S.Puck.Mass = Puck.Mass;
            }
            return _r;
        }

        /// <summary>Do what the rules asked, in order; then the can's velocity if a shot set it, the shooters' facing.</summary>
        void Apply(Vec3 puckV0, GdDict<int, Vec3>? facing0 = null)
        {
            bool reset = false;
            foreach (var c in S.Calls)
            {
                Game.PlayersByPeer.TryGetValue(c.Pid, out var p);
                switch (c.Kind)
                {
                    case "respawn":
                        if (p != null) Respawn(p, c.V);
                        break;
                    case "reset":
                        if (Puck != null && Puck.Valid) ResetProp(Puck, c.V);
                        reset = true;
                        break;
                    case "force":
                        if (Puck is EntityBase pe && pe.Valid) pe.ApplyCentralForce(c.V);
                        break;
                    case "knock":
                        if (p is PlayerBody pb && _r.Bodies.TryGetValue(c.Pid, out var hb))
                        {
                            pb.Velocity = hb.Vel;   // (the car's fling: game.gd:726)
                            pb.Knock(c.X);
                        }
                        break;
                    case "say":
                        string said = HockeyLooks.Say(c.Text);
                        if (said != "")
                            Game.Announce(said, c.Big);
                        break;
                    case "end":
                        EndRound(c.Winners ?? new List<int>());
                        break;
                }
            }
            S.Calls.Clear();
            if (!reset && Puck != null && Puck.Valid && S.Puck.Vel != puckV0)
            {
                Puck.Velocity = S.Puck.Vel;
                Puck.AngularVelocity = S.Puck.AngVel;
            }
            if (facing0 != null)
                foreach (var b in _r.Bodies.Values())
                    if (facing0.TryGetValue(b.Pid, out var f0) && b.Facing != f0 && Game.PlayersByPeer.TryGetValue(b.Pid, out var p) && p is PlayerBody pb)
                        pb.Facing = b.Facing;   // (a shot turns the shooter: _shoot p.facing = dir)
        }

        // ------------------------------------------------------------------ the match (server, game.gd:233-330)

        public override void ServerStart()
        {
            if (Game.Roster.ShortRounds)
                RoundTime = Math.Min(RoundTime, 12.0);
            if (QuietLab)
                RoundTime = 999.0;
            S.Lab = Lab;   // (game.gd:618-619: the face-off in hockey_shot / hockey_goal only puts the can back)
            base.ServerStart();
            Balance();
        }

        /// <summary>game.gd:247-266 _balance: filler bots, at least 2 v 2 (4 v 4 in hockey_bots) and even teams.</summary>
        void Balance()
        {
            if (!BotsOn() || QuietLab)
                return;
            int perTeam = Lab == "hockey_bots" ? 4 : 2;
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

        /// <summary>bots.gd on(): the pre-match BOTS row ("on" / "off"), else the yard's BOTS box.</summary>
        bool BotsOn()
        {
            var v = Setting("bots") as string;
            if (v == "on" || v == "off")
                return v == "on";
            return !(Game.Roster is Roster ro) || ro.BotsMode != "off";
        }

        int FillerOn(int t)
        {
            foreach (int pid in _r.MyBots)
                if (Teams.Get(pid, -1) == t && Game.PlayersByPeer.ContainsKey(pid))
                    return pid;
            return 0;
        }

        /// <summary>game.gd:276-287 _add_bot.</summary>
        void AddBot(int t)
        {
            int pid = 940;
            while (Game.PlayersByPeer.ContainsKey(pid) || _r.MyBots.Contains(pid))
                pid += 1;
            int k = pid - 940;
            Teams[pid] = t;
            var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = "Bot " + R.BotNames[k % R.BotNames.Length] };
            foreach (var kv in SpawnData(pid).Values)
                d[kv.Key] = kv.Value;
            _r.MyBots.Add(pid);
            var p = ((GameSession)Game).SpawnAt("player", R.RoundSpawn(Sync(), pid) + Vec3.UnitY, Quat.Identity, d);
            if (p is IPlayer ip) OnPlayerSpawned(ip);
            Game.Inputs[pid] = new InputFrame { Held = Buttons.Jump, Aim = GdVec.Forward };   // bots are "ready" on the card
        }

        /// <summary>game.gd:290-298 _remove_bot.</summary>
        void RemoveBot(int pid)
        {
            Game.PlayersByPeer.TryGetValue(pid, out var b);
            _r.MyBots.Remove(pid);
            Teams.Remove(pid);
            Game.Inputs.Remove(pid);
            if (b != null)
                Game.Despawn(b.Eid);
        }

        /// <summary>game.gd:301-318 spawn_data: a human takes the planned team, else the side with fewer humans.</summary>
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
        public override List<string> RoundLines() => R.RoundLines(S);

        /// <summary>game.gd:736-742 hud(): the goals line moves right under ROUND and the base's round-wins line becomes
        /// "Rounds: RED n  BLUE n" (section 7 item #5: the top-left showed "RED 0   BLUE 0" over "RED 1  -  0 BLUE").</summary>
        public override HudData Hud()
        {
            var h = base.Hud();
            R.HudLines(h.Lines, new long[] { Rounds.TeamWins[0], Rounds.TeamWins[1] });
            return h;
        }

        public override List<string> ExtraResults()
        {
            static GdDict<int, double> D(GdDict<int, long> d) { var o = new GdDict<int, double>(); foreach (var kv in d) o[kv.Key] = kv.Value; return o; }
            var lines = new List<string> { GdFormat.F("Goals this match: RED %d, BLUE %d", (long)S.TotalGoals[0], (long)S.TotalGoals[1]) };
            Award(lines, D(S.GoalsBy), "Sniper: %s (%d goals)");
            Award(lines, D(S.OwnGoals), "Wrong Door: %s (%d own goals)", AwardKind.Shame);
            Award(lines, D(S.CarHits), "Speed Bump: %s (hit %d times)", AwardKind.Shame);
            return lines;
        }

        /// <summary>game.gd:354-405 setup_round: the rules' state, then a new can, the bins, the oil, Gary.</summary>
        public override void SetupRound(int n)
        {
            var gs = (GameSession)Game;
            bool hadCar = S.HasCar;
            var c = R.SetupRound(S, Game.Rng);
            if (Puck != null && Puck.Valid)
                Game.Despawn(Puck.Eid);
            Puck = (IProp)gs.SpawnAt("prop", S.Puck.Pos, Quat.Identity, new GdDict<string, object?>
            {
                ["name"] = "PUCK", ["look"] = "puck",
                ["parts"] = new List<object?>
                {
                    new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = R.CanR, ["height"] = R.CanH, ["color"] = L(0.96, 0.75, 0.12) },
                    new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = R.CanR + 0.01, ["height"] = R.CanH * 0.45, ["color"] = L(0.97, 0.95, 0.88), ["nocol"] = true },
                },
                ["mass"] = 1.2, ["fragility"] = 0.0, ["nograb"] = true, ["lock_tilt"] = true, ["ccd"] = true,
                ["friction"] = 0.12, ["bounce"] = 0.55, ["damp"] = 0.35, ["adamp"] = 1.5,
            });
            for (int t = 0; t < 2; t++)
            {
                if (_bins[t] != null && _bins[t]!.Valid)
                    Game.Despawn(_bins[t]!.Eid);
                var tc = TeamCol[t];
                _bins[t] = (IProp)gs.SpawnAt("prop", R.BinHome(t) + Vec3.UnitY * 0.6f, Quat.Identity, new GdDict<string, object?>
                {
                    ["name"] = "", ["look"] = "keeper" + t,
                    ["parts"] = new List<object?>
                    {
                        new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.42, ["height"] = 1.05, ["color"] = L(0.2, 0.55, 0.3) },
                        new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.47, ["height"] = 0.1, ["offset"] = L(0, 0.56, 0), ["color"] = L(tc.R, tc.G, tc.B) },
                    },
                    ["mass"] = 18.0, ["fragility"] = 0.0, ["nograb"] = true, ["friction"] = 0.4, ["bounce"] = 0.3, ["adamp"] = 0.5,
                });
                _binDown[t] = 0.0;
            }
            foreach (var o in _oils)
                if (o.Valid) Game.Despawn(o.Eid);
            _oils.Clear();
            if (!QuietLab)
            {
                foreach (float k in new[] { -1f, 1f })   // mirrored through the middle: fair for both teams
                {
                    var o = (IProp)gs.SpawnAt("prop", new Vec3(c.X * k, 0.055f, c.Z * k), Quat.Identity, new GdDict<string, object?>
                    {
                        ["name"] = "", ["look"] = "oil",
                        ["parts"] = new List<object?> { new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = R.OilR, ["height"] = 0.03, ["color"] = L(0.07, 0.06, 0.09) } },
                        ["frozen"] = true, ["nograb"] = true, ["friction"] = 0.02, ["fragility"] = 0.0,
                    });
                    o.Meta["slippery"] = true;
                    _oils.Add(o);
                }
            }
            if (!hadCar || _car == null || !_car.Valid)
                _car = gs.SpawnAt("kinematic", new Vec3(0, 0, (float)R.CarPark), Quat.Identity, new GdDict<string, object?>
                {
                    ["parts"] = new List<object?>
                    {
                        new GdDict<string, object?> { ["size"] = L(R.CarBody.X, R.CarBody.Y, R.CarBody.Z), ["offset"] = L(0, 0.65, 0), ["color"] = L(0.85, 0.85, 0.8) },
                        new GdDict<string, object?> { ["size"] = L(1.7, 0.6, 2.2), ["offset"] = L(0, 1.3, -0.2), ["color"] = L(0.4, 0.55, 0.65) },
                    },
                });
            if (_car is EntityBase ce)
                CarAt(ce);
            if (QuietLab)
                S.CarT = 99999.0;
        }

        void CarAt(EntityBase car)
        {
            car.Position = new Vec3(0, 0, S.CarZ);
            car.NetFlags = HockeyLooks.CarStage(S.CarState, S.CarT);
        }

        HockeyLooks? _looks;

        public override void ClientFrame(double dt)
        {
            _looks ??= new HockeyLooks(transform, C(TeamCol[0]), C(TeamCol[1]));
            _looks.Frame(Game, (float)dt);
        }

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }

        string PhaseName => Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Post ? "post" : "done";

        /// <summary>game.gd:411-439 server_tick.</summary>
        public override void ServerTick(double dt)
        {
            _bt += dt;
            if (GdMath.FMod(_bt, 0.5) < dt)
                Balance();
            foreach (int pid in _r.MyBots)
                if (BotInput(pid, _bt) is InputFrame f) Game.Inputs[pid] = f;
            if (Lab == "hockey_bots" && BotInput(1, _bt) is InputFrame hf)
                Game.Inputs[1] = hf;
            if (Lab == "hockey_rules")
                foreach (int pid in _r.MyBots)
                    Game.Inputs[pid] = new InputFrame { Aim = GdVec.Forward };   // a dummy to grab at
            if ((Phase == RoundPhase.Play || Phase == RoundPhase.Post) && Puck != null && Puck.Valid)
                LabTick(dt);   // before the round tick: it sets the host's input for this tick
            base.ServerTick(dt);
            if (Phase == RoundPhase.Countdown && Puck != null && Puck.Valid)
                ResetProp(Puck, new Vec3(0, (float)(R.CanH * 0.5 + 0.1), 0));   // nobody gets a head start
            if (Phase == RoundPhase.Play && S.FreezeT > 0.0)
                foreach (var p in Players())
                    if (p is PlayerBody pb) pb.Frozen = true;   // (after base: the machine's bench tick clears it)
            if (_car is EntityBase ce && ce.Valid)
                CarAt(ce);
            if (Phase == RoundPhase.Done && Lab == "hockey_bots" && !LabDone)
            {
                LabDone = true;
                var w = Rounds.MatchWinners();
                LabM["rounds"] = (long)RoundN;
                LabM["team_wins"] = Rounds.TeamWins[0] + "," + Rounds.TeamWins[1];
                LabM["goals"] = S.TotalGoals[0] + "," + S.TotalGoals[1];
                long shots = 0;
                foreach (var v in S.Shots.Values()) shots += v;
                LabM["shots"] = shots;
                LabM["crossings"] = (long)S.Crossings;
                LabM["players"] = (long)Players().Count;
                LabM["winner"] = w.Count > 0 ? TeamRules.TeamNames[TeamOf(w[0])] : "none";
                if ((RoundN < 3 && w.Count == 0) || S.TotalGoals[0] + S.TotalGoals[1] < 3)
                    LabM["FAIL"] = "match didn't finish or too few goals";
            }
        }

        /// <summary>game.gd:442-467 round_tick: the rules' tick (Core RoundTick, with the clock's stop / overtime on
        /// round_left), the bins (engine side), Gary's position.</summary>
        public override void RoundTick(double dt)
        {
            if (Puck == null || !Puck.Valid)
                return;
            var ro = Sync();
            var v0 = S.Puck.Vel;
            var f0 = new GdDict<int, Vec3>();
            foreach (var b in ro.Bodies.Values()) f0[b.Pid] = b.Facing;
            double left = RoundLeft;
            R.RoundTick(S, ro, dt, PhaseName, ref left, pid => Game.Inputs.TryGetValue(pid, out var i) ? (int)i.Held : 0, Game.Rng);
            if (left != RoundLeft)
                RoundLeft = left;
            Apply(v0, f0);
            BinsTick(dt);
        }

        /// <summary>game.gd:659-687 _bins_tick: each bin drifts toward the can's side of its garage mouth, wobbles, and
        /// is set back up when it has been tipped over 2.5 s.</summary>
        void BinsTick(double dt)
        {
            for (int t = 0; t < 2; t++)
            {
                if (!(_bins[t] is EntityBase bn) || !bn.Valid)
                    continue;
                var home = R.BinHome(t);
                double watch = Puck != null && Puck.Valid ? Puck.Position.Z * 0.6 : 0.0;
                var tgt = home + new Vec3(0, 0, (float)GdMath.Clamp(watch + Math.Sin(S.Clock * R.BinW + t * 1.9) * R.BinZ * 0.6, -R.BinZ, R.BinZ));
                if (_lab.Get("bins_off", false) is bool bo && bo)
                    tgt = home + new Vec3((float)(R.Side(t) * -3.0), 0, 5.5f);
                var pos = bn.Position;
                var up = Vec3.Transform(Vec3.UnitY, bn.Rotation);
                if (up.Y < 0.45f)
                {
                    _binDown[t] += dt;
                    if (_binDown[t] > 2.5)
                    {
                        _binDown[t] = 0.0;
                        ResetProp((IProp)bn, tgt + Vec3.UnitY * 0.6f);
                    }
                    continue;
                }
                _binDown[t] = 0.0;
                var err = new Vec3(tgt.X - pos.X, 0, tgt.Z - pos.Z);
                var v = bn.Velocity;
                bn.ApplyCentralForce((err.LimitLength(1.5) * 60.0f - new Vec3(v.X, 0, v.Z) * 9.0f) * bn.Mass);
                var lean = Vec3.Normalize(new Vec3((float)(Math.Sin(S.Clock * 6.0 + t) * 0.22), 1.0f, (float)(Math.Cos(S.Clock * 4.3 + t * 2.0) * 0.12)));
                var av = bn.AngularVelocity;
                bn.ApplyTorque((Vec3.Cross(up, lean) * 40.0f - av * 4.0f) * bn.Mass * 0.15f);
            }
        }

        /// <summary>game.gd:630-636 on_grab: players aren't grabbable here (the {grab} button stick-handles).</summary>
        public override void OnGrab(IPlayer p, IEntity t)
        {
            if (t is IPlayer tp && p is PlayerBody pb)
            {
                pb.Release();
                if (tp is PlayerBody tb)
                    tb.GrabImmune = 0.5;   // (and don't re-pick them every tick while {grab} is held)
                if (Lab == "hockey_rules")
                    LabM["player_grabs_dropped"] = (long)LabM.Get("player_grabs_dropped", 0L)! + 1;
            }
        }

        public override InputFrame? BotInput(int pid, double t) => R.BotInput(S, Sync(), pid, t, Puck != null && Puck.Valid);

        // ------------------------------------------------------------------ labs (game.gd:871-1068)

        void LabTick(double dt)
        {
            if (LabDone || !QuietLab)
                return;
            if (!Game.PlayersByPeer.TryGetValue(1, out var host) || !(host is PlayerBody hb))
                return;
            if (!_lab.Has("on"))
            {
                _lab["on"] = true;
                _lab["bins_off"] = Lab == "hockey_goal";
                _labStep = 0;
                _labT = 0.0;
            }
            _labT += dt;
            if (Lab == "hockey_shot") LabShot(hb);
            else if (Lab == "hockey_rules") LabRules(hb);
            else LabGoal(hb);
        }

        static InputFrame In(Vec2 m, Vec3 aim, int b) => new InputFrame { Move = m, Aim = aim, Held = (Buttons)b, CamOrigin = GdVec.Inf };

        double R2(double v, double step) => Math.Round(v / step) * step;

        /// <summary>game.gd:895-948 hockey_shot.</summary>
        void LabShot(PlayerBody host)
        {
            int i = _labStep;
            var puck = Puck!;
            if (i < LabAims.Length)
            {
                var aim = LabAims[i];
                var start = new Vec3(0, 1.0f, 0) - aim * 3.0f;
                if (_labT < 0.05)
                {
                    Respawn(host, start);
                    ResetProp(puck, start + aim * 1.0f + new Vec3(0, (float)(R.CanH * 0.5 - 0.95), 0));
                    _lab.Remove("p0");
                }
                Game.Inputs[1] = In(Vec2.Zero, aim, 0);
                if (_labT > 0.6 && !_lab.Has("p0"))
                {
                    _lab["p0"] = puck.Position;
                    Game.Inputs[1] = In(Vec2.Zero, aim, 4);
                }
                if (_lab.Has("p0") && _labT > 0.85)
                {
                    var dv = puck.Position - (Vec3)_lab["p0"]!;
                    var flat = new Vec3(dv.X, 0, dv.Z);
                    double ang = flat.Length() > 0.01 ? GdMath.RadToDeg(flat.AngleTo(aim)) : 180.0;
                    LabM["aim" + i + "_deg"] = R2(ang, 0.1);
                    LabM["aim" + i + "_m"] = R2(flat.Length(), 0.01);
                    if (ang > 10.0 || flat.Length() < 2.5)
                        LabM["FAIL"] = GdFormat.F("aim %d went %.1f deg off, %.2f m", (long)i, ang, (double)flat.Length());
                    _labStep = i + 1;
                    _labT = 0.0;
                }
            }
            else if (i == LabAims.Length)
            {
                if (_labT < 0.05)
                {
                    Respawn(host, new Vec3(0, 1.0f, 0));
                    ResetProp(puck, new Vec3(-2.5f, (float)(R.CanH * 0.5 + 0.05), 0));
                }
                Game.Inputs[1] = In(Vec2.Zero, new Vec3(1, 0, 0), Math.Abs(_labT - 0.6) < 0.01 ? 4 : 0);
                if (_labT > 1.0)
                {
                    double moved = new Vec2(puck.Position.X + 2.5f, puck.Position.Z).Length();
                    LabM["behind_moved_m"] = R2(moved, 0.01);
                    if (moved > 0.3)
                        LabM["FAIL"] = "a can behind you got shot";
                    _labStep = i + 1;
                    _labT = 0.0;
                }
            }
            else
            {
                if (_labT < 0.05)
                {
                    Respawn(host, new Vec3(-6.0f, 1.0f, -2.0f));
                    ResetProp(puck, new Vec3(-5.1f, (float)(R.CanH * 0.5 + 0.05), -2.0f));
                }
                Game.Inputs[1] = In(_labT > 0.3 ? new Vec2(1, 0) : Vec2.Zero, new Vec3(1, 0, 0), 2);
                if (_labT > 2.3)
                {
                    double gap = new Vec2(puck.Position.X - host.Position.X, puck.Position.Z - host.Position.Z).Length();
                    LabM["dribble_carried_m"] = R2(puck.Position.X + 5.1, 0.01);
                    LabM["dribble_gap_m"] = R2(gap, 0.01);
                    if (gap > R.DribR || puck.Position.X + 5.1 < 3.0)
                        LabM["FAIL"] = "the can didn't stay with the stick-handler";
                    LabDone = true;
                }
            }
        }

        static readonly int[][] GoalWant = { new[] { 1, 0 }, new[] { 1, 1 }, new[] { 2, 1 }, new[] { 3, 1 } };

        /// <summary>game.gd:951-1001 hockey_goal.</summary>
        void LabGoal(PlayerBody host)
        {
            int i = _labStep;
            var puck = Puck!;
            Game.Inputs[1] = In(Vec2.Zero, new Vec3(1, 0, 0), 0);
            if (S.Pause > 0.0)
                return;
            float cy = (float)(R.CanH * 0.5 + 0.05);
            if (_labT < 0.05)
            {
                _lab["g0"] = S.Goals[0];
                for (int t = 0; t < 2; t++)
                    if (_bins[t] != null) ResetProp(_bins[t]!, R.BinHome(t) + new Vec3((float)(R.Side(t) * -3.0), 0.6f, 5.5f));
                switch (i)
                {
                    case 0:
                        Respawn(host, new Vec3(0, 1.0f, 5.0f));
                        ResetProp(puck, new Vec3((float)R.HX - 3.0f, cy, 0.5f));
                        puck.Velocity = new Vec3(12, 0, 0);
                        S.LastTouch = 1;
                        break;
                    case 1:
                        ResetProp(puck, new Vec3(-(float)R.HX + 3.0f, cy, -0.8f));
                        puck.Velocity = new Vec3(-12, 0, 0);
                        S.LastTouch = 1;
                        break;
                    default:
                        Respawn(host, new Vec3((float)R.HX - 6.0f, 1.0f, 0.3f));
                        ResetProp(puck, new Vec3((float)R.HX - 5.0f, cy, 0.3f));
                        S.LastTouch = 0;
                        break;
                }
            }
            if (i >= 2 && Math.Abs(_labT - 0.6) < 0.01)
                Game.Inputs[1] = In(Vec2.Zero, Vec3.Normalize(new Vec3(0.995f, 0, 0.1f)), 4);
            bool scored = S.Goals[0] + S.Goals[1] > GoalWant[i][0] + GoalWant[i][1] - 1;
            if (scored || _labT > 3.0)
            {
                LabM["step" + i] = GdFormat.F("%s %d-%d", scored ? TeamRules.TeamNames[S.Goals[0] > (int)_lab["g0"]! ? 0 : 1] : "none", (long)S.Goals[0], (long)S.Goals[1]);
                if (S.Goals[0] != GoalWant[i][0] || S.Goals[1] != GoalWant[i][1])
                    LabM["FAIL"] = GdFormat.F("step %d score %d-%d, wanted %d-%d", (long)i, (long)S.Goals[0], (long)S.Goals[1], (long)GoalWant[i][0], (long)GoalWant[i][1]);
                if (i == 1)
                {
                    LabM["own_goals_by_host"] = S.OwnGoals.Get(1, 0L);
                    if (S.OwnGoals.Get(1, 0L) != 1)
                        LabM["FAIL"] = "own goal not counted";
                }
                if (i == 3)
                {
                    LabM["round_over"] = Phase == RoundPhase.Post;
                    LabM["team_wins"] = Rounds.TeamWins[0] + "," + Rounds.TeamWins[1];
                    if (Phase != RoundPhase.Post || Rounds.TeamWins[0] != 1)
                        LabM["FAIL"] = "3 goals didn't end the round for RED";
                    LabM["sniper_goals"] = S.GoalsBy.Get(1, 0L);
                    LabDone = true;
                    return;
                }
                _labStep = i + 1;
                _labT = 0.0;
            }
        }

        /// <summary>game.gd:1004-1068 hockey_rules.</summary>
        void LabRules(PlayerBody host)
        {
            int i = _labStep;
            Game.Inputs[1] = In(Vec2.Zero, new Vec3(1, 0, 0), 0);
            switch (i)
            {
                case 0:
                    if (_labT < 0.05)
                    {
                        if (_r.MyBots.Count == 0)
                            AddBot(1);
                        Respawn(host, new Vec3(-4.0f, 1.0f, 0));
                        if (Game.PlayersByPeer.TryGetValue(_r.MyBots[0], out var bot) && bot != null)
                            Respawn(bot, new Vec3(-3.1f, 1.0f, 0));
                        ResetProp(Puck!, new Vec3(0, (float)(R.CanH * 0.5 + 0.05), 6.0f));
                    }
                    else if (_labT > 0.3 && _labT < 1.0)
                    {
                        Game.Inputs[1] = In(Vec2.Zero, Vec3.Normalize(new Vec3(1, -0.3f, 0)), 2);
                        if (host.GrabTarget is IPlayer)
                            LabM["held_a_player"] = true;
                    }
                    else if (_labT >= 1.0)
                    {
                        if (LabM.Get("held_a_player", false) is bool held && held)
                            LabM["FAIL"] = "a player was held";
                        _labStep = 1;
                        _labT = 0.0;
                    }
                    break;
                case 1:
                {
                    float gx = (float)R.HX;
                    var wide = new Vec3(gx, 0.3f, (float)(R.GW * 0.5 + 0.7));
                    var nearFrom = new Vec3(gx - 6.0f, 0.3f, 0.0f);
                    var farFrom = new Vec3(gx - 12.0f, 0.3f, 0.0f);
                    var nd = Vec3.Normalize(wide - nearFrom);
                    var fd = Vec3.Normalize(wide - farFrom);
                    bool nearPulled = Vec3.Distance(R.GoalAssist(0, nearFrom, nd), nd) > 1e-5f;
                    bool farPulled = Vec3.Distance(R.GoalAssist(0, farFrom, fd), fd) > 1e-5f;
                    LabM["assist_near_pulled"] = nearPulled;
                    LabM["assist_far_pulled"] = farPulled;
                    if (!nearPulled || farPulled)
                        LabM["FAIL"] = "goal assist range";
                    _labStep = 2;
                    _labT = 0.0;
                    break;
                }
                case 2:
                    if (_labT < 0.05)
                    {
                        S.LastTouch = 0;
                        R.Goal(S, Sync(), 0);
                        Apply(S.Puck.Vel);
                        _lab["fo"] = -1.0;
                    }
                    if (S.Pause <= 0.0 && (double)_lab["fo"]! < 0.0)
                    {
                        _lab["fo"] = _labT;
                        _lab["p0"] = host.Position;
                        LabM["frozen_at_faceoff"] = host.Frozen;
                    }
                    if ((double)_lab["fo"]! >= 0.0)
                    {
                        Game.Inputs[1] = In(new Vec2(1, 0), new Vec3(1, 0, 0), 16);
                        double since = _labT - (double)_lab["fo"]!;
                        var p0 = (Vec3)_lab["p0"]!;
                        double moved = new Vec2(host.Position.X - p0.X, host.Position.Z - p0.Z).Length();
                        if (since > R.FaceoffFreeze - 0.2 && !_lab.Has("moved_frozen"))
                        {
                            _lab["moved_frozen"] = moved;
                            LabM["moved_while_frozen_m"] = R2(moved, 0.01);
                        }
                        if (since > R.FaceoffFreeze + 1.0)
                        {
                            LabM["moved_after_m"] = R2(moved, 0.01);
                            if (!(bool)LabM["frozen_at_faceoff"]! || (double)_lab["moved_frozen"]! > 0.3 || moved < 1.5)
                                LabM["FAIL"] = "face-off freeze";
                            _labStep = 3;
                            _labT = 0.0;
                        }
                    }
                    break;
                case 3:
                {
                    TeamPlan[777] = 1;
                    LabM["plan_team"] = (long)R.SpawnTeam(Sync(), 777, true);
                    Teams.Remove(777);
                    TeamPlan.Remove(777);
                    if ((long)LabM["plan_team"]! != 1)
                        LabM["FAIL"] = "the team plan wasn't used";
                    var how = MetaTable.Card.How;
                    LabM["card_goals"] = how[how.Count - 1].Contains(GdFormat.F("%d goals", (long)R.WinGoals));
                    if (!(bool)LabM["card_goals"]!)
                        LabM["FAIL"] = "the card's goal count isn't WIN_GOALS";
                    LabDone = true;
                    break;
                }
            }
        }
    }
}
