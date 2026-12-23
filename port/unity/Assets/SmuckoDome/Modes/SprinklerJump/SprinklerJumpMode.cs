using System;
using System.Collections.Generic;
using SmuckoDome.Core.Bots;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.SprinklerJump;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.SprinklerJump.SprinklerJumpRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.SprinklerJump
{
    /// <summary>
    /// MEAT GRINDER since 2026-12-23 (GrinderLooks draws it; the rules' words are still a garden's).
    /// games/sprinkler_jump/game.gd on RoundModeBase (PHASE2 step 9). The rules are Core SprinklerJumpRules; this class
    /// builds the yard, spins the arm entity, feeds the rules the bodies and applies what they ask (respawn to the
    /// porch, knock-outs, end_round, announcements), drives its filler bots, and runs the game's labs (sj_jump, sj_hit,
    /// sj_grace, sj_duck, sj_match, sj_overtime; Lab = Net.lab).
    /// TODO-L2: prompts, the results extras.
    /// </summary>
    public sealed class SprinklerJumpMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "sprinkler_jump",
            Name = "MEAT GRINDER",
            Type = MatchFormat.FreeForAll,
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Jump the steel arm every time it comes round. Last one standing wins the round.",
                How = new[]
                {
                    "{jump} the yellow arm: it comes at shin height. The motor lets off steam before it speeds up or turns back.",
                    "{slap} shoves people into its path. The oil is slippery.",
                    "Round 2: two arms. Round 3: a high blue arm too: stay DOWN for that one.",
                    GdFormat.F("Best of 3. After %d s it speeds up every %.1f s; at the buzzer it's two arms, flat out, until one is left.", (long)R.Overtime, R.OtStep),
                },
                Tip = "Stand next to someone slower than you. Then stand behind them.",
                Team = "Free-for-all",
            },
            ShotCam = "0,11,13,0,0,0",
            Settings = new[]   // game.gd META "settings"
            {
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "sj_jump", "sj_hit", "sj_duck", "sj_match", "sj_grace", "sj_overtime", "sj_big" },
        };

        public override ModeMeta Meta => MetaTable;

        static readonly string[] BotNames = { "Gristle", "Sprocket", "Lugnut", "Rusty", "Shank", "Diesel", "Flange", "Gasket", "Mallet", "Dent", "Scrap", "Piston", "Hubcap", "Ratchet", "Sludge" };
        static readonly double[][] Puddles = { new[] { 3.2, 0.4, 1.0 }, new[] { 5.4, 1.9, 1.2 }, new[] { 2.4, 2.9, 0.8 }, new[] { 4.8, 3.9, 1.1 }, new[] { 5.6, 5.2, 0.9 }, new[] { 3.8, 5.9, 1.0 } };

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : Game.Roster.Lab;

        public readonly SjState S = new SjState();
        readonly SjRoster _roster = new SjRoster();
        readonly SjEvents _ev = new SjEvents();
        readonly List<int> _myBots = new List<int>();
        IEntity? _arm;
        double _bt;
        // labs
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        int _labPhase;
        double _sjT, _feet;
        readonly List<double> _roundLens = new List<double>();
        readonly List<long> _timeouts = new List<long>();
        bool _endedInOt;
        double _otLen;

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundTime;
            SpawnCenter = new Vec3(0, 1.0f, 4.5f);
            MoveProfile = "party";
        }

        // ------------------------------------------------------------------ level (every peer)

        public override void BuildStatic()
        {
            // hard walls (wall_in(-13..13)): four tall player-only barriers
            for (int i = 0; i < 4; i++)
            {
                var w = new GameObject("wall" + i);
                w.layer = PhysicsLayers.Barrier;
                w.transform.SetParent(transform, false);
                bool x = i < 2;
                float sgn = i % 2 == 0 ? -1f : 1f;
                w.transform.localPosition = new Vector3(x ? sgn * 13.5f : 0, 19.5f, x ? 0 : sgn * 13.5f);
                w.AddComponent<BoxCollider>().size = x ? new Vector3(1, 45, 28) : new Vector3(28, 45, 1);
            }
            Box("grass", new Vec3(26, 1, 26), new Vec3(0, -0.5f, 0), new Color(0.35f, 0.6f, 0.3f), true);
            Bare(Cyl("hub", R.HubR, R.HubH, new Vec3(0, (float)(R.HubH * 0.5), 0), Color.grey, true, null));   // (the motor and the oil: GrinderLooks)
            int n = 28;
            for (int i = 0; i < n; i++)
            {
                double a0 = Math.PI * 2 * i / n, a1 = Math.PI * 2 * (i + 1) / n;
                var p0 = new Vec3((float)Math.Cos(a0), 0, (float)Math.Sin(a0)) * (float)R.YardR;
                var p1 = new Vec3((float)Math.Cos(a1), 0, (float)Math.Sin(a1)) * (float)R.YardR;
                var d = p1 - p0;
                float yaw = (float)Math.Atan2(-d.Z, d.X);
                var c = new GameObject("fence" + i);
                c.transform.SetParent(transform, false);
                c.transform.localPosition = ((p0 + p1) * 0.5f + new Vec3(0, 1.3f, 0)).ToUnity();
                c.transform.localRotation = Quat.CreateFromAxisAngle(Vec3.UnitY, yaw).ToUnity();
                c.AddComponent<BoxCollider>().size = new Vector3(d.Length() + 0.05f, 2.6f, 0.3f);
                if (!Application.isBatchMode)
                {
                    var v = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cube);
                    DestroyImmediate(v.GetComponent<Collider>());
                    v.transform.SetParent(c.transform, false);
                    v.transform.localPosition = new Vector3(0, -0.85f, 0);
                    v.transform.localScale = new Vector3(d.Length(), 0.9f, 0.12f);
                }
            }
            var slick = new PhysicsMaterial("puddle") { dynamicFriction = 0.05f, staticFriction = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };
            foreach (var pd in Puddles)
                Bare(Cyl("puddle", pd[2], 0.04, new Vec3((float)(Math.Cos(pd[1]) * pd[0]), 0.02f, (float)(Math.Sin(pd[1]) * pd[0])), Color.black, true, slick));
            Box("porch", new Vec3(9, 0.3f, 3.2f), R.Porch + new Vec3(0, 0.15f, 0.4f), new Color(0.55f, 0.4f, 0.25f), true);
        }

        void Box(string name, Vec3 size, Vec3 pos, Color col, bool collide)
        {
            var g = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(transform, false);
            g.transform.localPosition = pos.ToUnity();
            g.transform.localScale = new Vector3(size.X, size.Y, size.Z);
            if (!collide) DestroyImmediate(g.GetComponent<Collider>());
            if (Application.isBatchMode) Destroy(g.GetComponent<Renderer>());
            else g.GetComponent<Renderer>().material.color = col;
        }

        /// <summary>Solid, but not drawn.</summary>
        static void Bare(GameObject g)
        {
            if (!Application.isBatchMode)
                g.GetComponent<Renderer>().enabled = false;
        }

        readonly GrinderLooks _looks = new GrinderLooks();

        public override void ClientFrame(double dt)
        {
            base.ClientFrame(dt);
            _looks.Frame(Game, transform, (float)dt);
        }

        GameObject Cyl(string name, double r, double h, Vec3 pos, Color col, bool collide, PhysicsMaterial? mat)
        {
            var g = SmuckoDome.Game.World.Mats.Prim(PrimitiveType.Cylinder);
            g.name = name;
            g.transform.SetParent(transform, false);
            g.transform.localPosition = pos.ToUnity();
            g.transform.localScale = new Vector3((float)r * 2f, (float)h * 0.5f, (float)r * 2f);
            DestroyImmediate(g.GetComponent<Collider>());
            if (collide)
            {
                var mc = g.AddComponent<MeshCollider>();
                mc.sharedMesh = g.GetComponent<MeshFilter>().sharedMesh;
                mc.convex = true;
                if (mat != null) mc.sharedMaterial = mat;
            }
            if (Application.isBatchMode) Destroy(g.GetComponent<Renderer>());
            else g.GetComponent<Renderer>().material.color = col;
            return g;
        }

        // ------------------------------------------------------------------ rounds (server)

        /// <summary>game.gd:789-792 unstuck_point: out of the round: the porch.</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            if (S.Out.Has(p.PeerId) || p.Eliminated)
                return SafeSpot(p, new List<Vec3> { R.Porch + new Vec3(0, 1.2f, 0), R.Porch + new Vec3(1.5f, 1.2f, 0) });
            return base.UnstuckPoint(p);
        }

        /// <summary>game.gd:795-802 unstuck_allowed.</summary>
        public override string UnstuckAllowed(IPlayer p)
            => R.UnstuckAllowed(S, p.PeerId, p.Eliminated, PhaseName) is var why && why.StartsWith("You're soaked", StringComparison.Ordinal) ? "You're out: off to the seats!" : why;

        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(i, Everyone().Count);
        public override Vec3? BenchSpot(IPlayer p) => R.PorchSpot(Game.Rng);
        public override Vec3 OvertimeCenter() => Vec3.Zero;
        public override string RoundBanner() => R.RoundBanner(RoundN, S.Cfg.Name);
        public override List<int> AliveIds() => R.AliveIds(S, Sync());
        public override List<int> TimeoutWinners()
        {
            var a = R.AliveIds(S, Sync());
            _timeouts.Add(a.Count);
            return a;
        }

        public override bool OvertimeBegin(List<int> tied)
        {
            if (R.OvertimeBegin(S))
                SpawnArm();
            return true;
        }

        /// <summary>The rules' view of the round: everyone, the bodies (positions now), the roster names.</summary>
        SjRoster Sync()
        {
            _roster.Everyone = Everyone();
            var seen = new HashSet<int>();
            foreach (var kv in Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null) continue;
                seen.Add(kv.Key);
                if (!_roster.Bodies.TryGetValue(kv.Key, out var b))
                    _roster.Bodies[kv.Key] = b = new SjBody { Pid = kv.Key };
                b.PName = p.PName;
                b.Pos = p.Position;
                b.Eliminated = p.Eliminated;
            }
            foreach (var k in _roster.Bodies.Keys())
                if (!seen.Contains(k))
                    _roster.Bodies.Remove(k);
            _roster.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _roster.Names[kv.Key] = kv.Value.Name;
            return _roster;
        }

        /// <summary>Do what a rules call asked, in order.</summary>
        void Apply()
        {
            foreach (var b in _roster.Bodies.Values())
                if (Game.PlayersByPeer.TryGetValue(b.Pid, out var p) && p != null)
                    p.Eliminated = b.Eliminated;
            foreach (var c in _ev.Calls)
            {
                Game.PlayersByPeer.TryGetValue(c.Pid, out var p);
                switch (c.Kind)
                {
                    case SjCallKind.Respawn:
                        if (p != null) Respawn(p, c.Pos);
                        break;
                    case SjCallKind.Knock:
                        if (p != null)
                        {
                            p.ApplyCentralImpulse(c.Pos * p.Mass);
                            p.Knock(Vec3.Zero, 3.0);
                            Game.Sfx("impact_heavy", p.Position, 1.1, 0.8);
                        }
                        break;
                    case SjCallKind.End:
                        if (Phase == RoundPhase.Play)
                        {
                            _roundLens.Add(Math.Round(S.Clock, 1));
                            _endedInOt = Overtime;
                            _otLen = Overtime ? Rounds.OvertimeT : 0.0;
                        }
                        EndRound(c.Winners ?? new List<int>());
                        break;
                }
            }
            foreach (var (text, big) in _ev.Said)
                if (GrinderLooks.Say(text) is { Length: > 0 } line)
                    Game.Announce(line, big);
            _ev.Calls.Clear();
            _ev.Said.Clear();
        }

        public override void SetupRound(int n)
        {
            string lab = Lab;
            if (n == 1 && _myBots.Count == 0)
            {
                if (lab == "sj_match") SpawnMyBots(7);
                else if (lab == "sj_big") SpawnMyBots(15);
                else if (lab == "sj_overtime") SpawnMyBots(2);
            }
            R.SetupRound(S, n, Sync(), Game.Rng);
            if (lab == "sj_duck")
                S.Cfg = new SjCfg { Arms = "high", W0 = 2.0, Step = 0.0, Cap = 2.0, Rev = false, Name = "HIGH ARM ONLY" };
            else if (lab == "sj_jump" || lab == "sj_hit" || lab == "sj_grace")
                S.Cfg = new SjCfg { Arms = "low", W0 = 2.0, Step = 0.0, Cap = 2.0, Rev = false, Name = "LAB" };
            if (lab == "sj_jump" || lab == "sj_hit" || lab == "sj_duck" || lab == "sj_grace")
            {
                S.Ang = 0.0;
                RoundTime = 999.0;
                if (Game.PlayersByPeer.TryGetValue(1, out var host) && host != null)
                {
                    double a = lab == "sj_grace" ? 0.3 : 3.2;
                    Respawn(host, new Vec3((float)(Math.Cos(a) * 4.0), 1.0f, (float)(-Math.Sin(a) * 4.0)));
                }
            }
            else if (lab == "sj_overtime")
                RoundTime = 7.0;
            S.PrevAng = S.Ang;
            S.TargetW = S.Cfg.W0;
            if (lab != "")
                S.SpinDir = 1.0;   // (game.gd:223: randf() < 0.5 or Net.lab != "")
            Apply();
            SpawnArm();
        }

        void SpawnArm()
        {
            if (_arm != null)
                Game.Despawn(_arm.Eid);
            var parts = new List<object?>();
            foreach (var (off, high) in R.Arms(S.Cfg.Arms))
                parts.AddRange(ArmParts(high, off == 0.0 ? 1.0 : -1.0));
            _arm = ((GameSession)Game).SpawnAt("kinematic", Vec3.Zero, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)S.Ang),
                new GdDict<string, object?> { ["parts"] = parts, ["arms"] = S.Cfg.Arms });   // ("arms": what GrinderLooks draws)
            _arm.NetFlags = 0;
        }

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }

        /// <summary>game.gd:259-272 _arm_parts (looks only: "nocol").</summary>
        static List<object?> ArmParts(bool high, double side)
        {
            double y = high ? R.HighY : R.LowY;
            var col = high ? L(0.25, 0.5, 0.95) : L(1.0, 0.82, 0.1);
            var tip = L(0.9, 0.2, 0.15);
            var parts = new List<object?>
            {
                new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = R.PipeR, ["height"] = R.ArmR - R.HubR, ["offset"] = L(side * (R.ArmR + R.HubR) * 0.5, y, 0), ["rot"] = L(0, 0, 90), ["color"] = col, ["nocol"] = true },
                new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.26, ["offset"] = L(side * R.ArmR, y, 0), ["color"] = tip, ["nocol"] = true },
            };
            for (int k = 0; k < 3; k++)
                parts.Add(new GdDict<string, object?> { ["shape"] = "sphere", ["radius"] = 0.21, ["offset"] = L(side * (2.0 + k * 1.6), y, 0), ["color"] = tip, ["nocol"] = true });
            if (high)
                parts.Add(new GdDict<string, object?> { ["shape"] = "cyl", ["radius"] = 0.12, ["height"] = 0.5, ["offset"] = L(0, R.HubH + 0.25, 0), ["color"] = col, ["nocol"] = true });
            return parts;
        }

        void SpawnMyBots(int count)
        {
            var gs = (GameSession)Game;
            for (int k = 0; k < count; k++)
            {
                int pid = 930 + k;
                var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = BotNames[k] };
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                var p = gs.SpawnAt("player", RoundSpawn(pid, k + 1), Quat.Identity, d);
                if (p is IPlayer ip) OnPlayerSpawned(ip);
                _myBots.Add(pid);
            }
            int i = 0;
            foreach (var p in Game.PlayersByPeer.Values())
                Respawn(p, RoundSpawn(p.PeerId, i++) + new Vec3(0, 0.5f, 0));
        }

        string PhaseName => Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Post ? "post" : "done";

        public override InputFrame? BotInput(int pid, double t)
        {
            var sk = BotRules.Skill(pid, PNameOf(pid), null, Game.Rng);
            return R.BotInput(S, pid, t, PhaseName, Sync(), sk, R.BotPerfect(Lab, Overtime));
        }

        public override void ServerTick(double dt)
        {
            _bt += dt;
            string lab = Lab;
            foreach (int pid in _myBots)
                if (BotInput(pid, _bt) is InputFrame f) Game.Inputs[pid] = f;
            if ((lab == "sj_match" || lab == "sj_big" || lab == "sj_overtime") && BotInput(1, _bt) is InputFrame hf)
                Game.Inputs[1] = hf;
            if (lab == "sj_overtime" && Phase == RoundPhase.Post && !LabM.Has("_done"))
            {
                LabM["_done"] = true;
                LabM["winners"] = (long)Rounds.LastWinners.Count;
                LabM["overtimes"] = (long)S.OtRounds;
                LabM["ended_in_overtime"] = _endedInOt;
                LabM["overtime_s"] = Math.Round(_otLen, 1);
                LabM["omega"] = Math.Round(Math.Abs(S.Omega), 1);
                LabM["hits"] = (long)S.HitsTotal;
                if (S.OtRounds < 1 || !_endedInOt || Rounds.LastWinners.Count != 1 || _otLen >= RoundMachine.OvertimeMax - 0.5)
                    LabM["FAIL"] = "a buzzer with three dry didn't end in overtime with one winner (before the 20 s cap)";
                LabDone = true;
            }
            base.ServerTick(dt);
            if (R.SpinTick(S, PhaseName, dt) && Math.Abs(S.Omega) > 1.2)   // (a boom's end goes by)
                foreach (var (off, high) in R.Arms(S.Cfg.Arms))
                    Game.Sfx("whoosh", new Vec3((float)(Math.Cos(S.Ang + off) * R.ArmR * 0.7), (float)(high ? R.HighY : R.LowY), (float)(-Math.Sin(S.Ang + off) * R.ArmR * 0.7)), 0.4, GdMath.Clamp(0.55 + Math.Abs(S.Omega) * 0.08, 0.55, 1.1));
            WarnTick();
            if (_arm is EntityBase ab)
                ab.Rotation = Quat.CreateFromAxisAngle(Vec3.UnitY, (float)S.Ang);
            R.PendingTick(S, dt, Sync(), Game.Rng, _ev);
            Apply();
        }

        /// <summary>A change is coming: the motor lets off steam and a ring is pushed up it (the arm's flag, for every screen).</summary>
        void WarnTick()
        {
            if (_arm == null || !_arm.Valid)
                return;
            int f = Phase == RoundPhase.Play && !Overtime && S.Warned && S.NextKind != "none" ? GrinderLooks.Warned : 0;
            if (f == _arm.NetFlags)
                return;
            _arm.NetFlags = f;
            if (f == 0)
                return;
            var at = new Vec3(0, (float)R.HubH + 0.2f, 0);
            Game.Fx("steam", at, 1.2);
            Game.Sfx("steam", at, 1.2, 0.8);
        }

        public override void RoundTick(double dt)
        {
            string lab = Lab;
            var ro = Sync();
            if (lab == "sj_jump" || lab == "sj_hit" || lab == "sj_duck" || lab == "sj_grace")
            {
                S.Clock += dt;
                S.TickDt = dt;
                S.HitThisTick.Clear();
                R.ScheduleTick(S, Overtime, _ev);
                R.HitsTick(S, ro, _ev);
                R.EscapeTick(S, ro, Game.Rng, _ev);
                Apply();
                SjLabTick(dt);
                return;
            }
            R.RoundTick(S, dt, Overtime, ro, Game.Rng, _ev);
            Apply();
        }

        public override void OnPlayerFell(IPlayer p)
        {
            var ro = Sync();
            if (ro.Bodies.TryGetValue(p.PeerId, out var b))
                R.OnPlayerFell(S, b, PhaseName, Game.Rng, _ev);
            Apply();
        }

        public override void OnPlayerSpawned(IPlayer p)
        {
            var ro = Sync();
            if (ro.Bodies.TryGetValue(p.PeerId, out var b))
                R.OnPlayerSpawned(S, b, RoundN, PhaseName, Game.Rng, _ev);
            Apply();
        }

        public override void OnSlap(IPlayer a, IEntity b)
        {
            if (b is IPlayer bp)
                R.OnSlap(S, a.PeerId, bp.PeerId);
        }

        public override bool IsOver()
        {
            bool over = base.IsOver();
            string lab = Lab;
            if (over && (lab == "sj_match" || lab == "sj_big") && !LabM.Has("_done"))
            {
                long Sum(GdDict<int, double> d) { double s = 0; foreach (var v in d.Values()) s += v; return (long)s; }
                var mw = Rounds.MatchWinners();
                LabM["_done"] = true;
                LabM["rounds"] = (long)RoundN;
                LabM["winners"] = (long)mw.Count;
                LabM["round_lens"] = string.Join(",", _roundLens);
                LabM["timeout_survivors"] = string.Join(",", _timeouts);
                LabM["cleared"] = Sum(S.Cleared);
                LabM["hits"] = (long)S.HitsTotal;
                LabM["shoved_in"] = Sum(S.ShovesIn);
                LabM["players"] = (long)Game.PlayersByPeer.Count;
                LabM["overtimes"] = (long)S.OtRounds;
                LabM["start_clear"] = string.Join(",", S.StartClear);
                if (mw.Count != 1)
                    LabM["FAIL"] = "the match should end with one winner";
                else if (Sum(S.Cleared) < 10)
                    LabM["FAIL"] = "bots hardly jumped anything";
                LabDone = true;
            }
            return over;
        }

        // ------------------------------------------------------------------ labs (game.gd:676-760 _sj_tick)

        void Report() => LabDone = true;

        void SjLabTick(double dt)
        {
            if (LabDone || !Game.PlayersByPeer.TryGetValue(1, out var host) || host == null)
                return;
            _sjT += dt;
            long c = (long)S.Cleared.Get(1, 0.0);
            switch (Lab)
            {
                case "sj_jump":
                    if (BotInput(1, _bt) is InputFrame f) Game.Inputs[1] = f;
                    _feet = Math.Max(_feet, host.Position.Y - R.HalfH);
                    if (c >= 3 && _labPhase == 0)
                    {
                        _labPhase = 1;
                        S.TargetW = 3.6;
                    }
                    if (S.Out.Has(1)) { LabM["cleared"] = c; LabM["omega"] = Math.Abs(S.Omega); LabM["t"] = _sjT; LabM["FAIL"] = "a timed jump got hit"; Report(); }
                    else if (c >= 7) { LabM["cleared"] = c; LabM["omega"] = Math.Round(Math.Abs(S.Omega), 2); LabM["t"] = Math.Round(_sjT, 2); LabM["jump_feet"] = Math.Round(_feet, 2); Report(); }
                    else if (_sjT > 40.0) { LabM["cleared"] = c; LabM["FAIL"] = "too few passes"; Report(); }
                    break;
                case "sj_grace":
                    Game.Inputs[1] = new InputFrame { Aim = GdVec.Forward };
                    if (_labPhase == 0)
                    {
                        _labPhase = 1;
                        double a0 = S.Ang + 0.3 * Math.Sign(S.SpinDir);
                        Respawn(host, new Vec3((float)(Math.Cos(a0) * 4.0), 1.0f, (float)(-Math.Sin(a0) * 4.0)));
                        LabM["travel_at_go"] = Math.Round(S.Travel, 2);
                    }
                    else if (S.Out.Has(1))
                    {
                        LabM["travel_at_hit"] = Math.Round(S.Travel, 2);
                        LabM["grace"] = Math.Round(R.Grace, 2);
                        LabM["t"] = Math.Round(_sjT, 2);
                        if (S.Travel < R.Grace) LabM["FAIL"] = "soaked inside the grace";
                        Report();
                    }
                    else if (_sjT > 12.0) { LabM["FAIL"] = "never soaked after the grace"; Report(); }
                    break;
                case "sj_hit":
                    Game.Inputs[1] = new InputFrame { Aim = GdVec.Forward };
                    if (S.Out.Has(1) && _labPhase == 0)
                    {
                        _labPhase = 1;
                        LabM["hit_at"] = Math.Round(_sjT, 2);
                        LabM["knocked"] = host is PlayerBody pb && pb.Knocked > 0.0;
                        LabM["fling"] = 0.0;
                        _sjT = 0.0;
                    }
                    else if (_labPhase == 1 && _sjT < 0.3)
                        LabM["fling"] = Math.Max((double)LabM["fling"]!, host.Velocity.Length());
                    else if (_labPhase == 1 && _sjT > R.OutDelay + 0.3)
                    {
                        LabM["fling"] = Math.Round((double)LabM["fling"]!, 2);
                        LabM["on_porch"] = Vec3.Distance(host.Position, R.Porch) < 6.0f;
                        LabM["eliminated"] = host.Eliminated;
                        if (!((bool)LabM["knocked"]! && (bool)LabM["on_porch"]! && (bool)LabM["eliminated"]! && (double)LabM["fling"]! > 3.0))
                            LabM["FAIL"] = "hit didn't knock out properly";
                        Report();
                    }
                    else if (_labPhase == 0 && _sjT > 8.0) { LabM["FAIL"] = "standing still never got hit"; Report(); }
                    break;
                case "sj_duck":
                    if (_labPhase == 0)
                    {
                        Game.Inputs[1] = new InputFrame { Aim = GdVec.Forward };
                        if (S.Out.Has(1)) { LabM["ducked"] = (long)S.Ducked; LabM["FAIL"] = "standing still got hit by the high arm"; Report(); }
                        else if (S.Ducked >= 3) { _labPhase = 1; LabM["ducked"] = (long)S.Ducked; }
                    }
                    else
                    {
                        var pos = host.Position;
                        double e = R.Eta(S, Math.Atan2(-pos.Z, pos.X), 0.0);
                        Game.Inputs[1] = new InputFrame { Aim = GdVec.Forward, Held = Math.Abs(e - 0.45) < 0.035 ? (Buttons)1 : 0 };
                        if (S.Out.Has(1)) { LabM["jump_into_high"] = "hit"; Report(); }
                        else if (S.Ducked >= 6) { LabM["FAIL"] = "jumping into the high arm didn't hit"; Report(); }
                    }
                    if (_sjT > 40.0 && !LabDone) { LabM["FAIL"] = "timeout"; Report(); }
                    break;
            }
        }
    }
}
