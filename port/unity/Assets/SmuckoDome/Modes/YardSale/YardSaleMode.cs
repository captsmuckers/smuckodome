using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.YardSale;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.World;
using UnityEngine;
using R = SmuckoDome.Core.Modes.YardSale.YardRules;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Modes.YardSale
{
    /// <summary>
    /// games/yard_sale/game.gd on RoundModeBase (wave 2, Free-for-all). The rules are Core YardRules; this class builds
    /// the yard (tables, pedestal, fence), feeds the rules the bodies, the items and Barb, applies what they ask (item,
    /// blanket and Barb props with reserved eids, despawns, releases and grabs, the carry drag, Barb's walk, respawns,
    /// calls, end_round), writes back what they changed (an item's settle damping, "nograb", a snatched hand's grab
    /// lock, Barb's turn), runs the bots (bot_input / _bot_pick, engine side) and the labs (ys_bank, ys_steal, ys_check,
    /// ys_overtime, ys_match, ys_big). The round machine's round_points are the rules' RoundPoints (one dictionary).
    /// TODO-L2: models (tables, items, Barb, signpost, boxes), price labels and blanket names, sounds, rain fx,
    /// on_prop_damaged's Butterfingers (props don't break yet), prompts, voice_fx, unstuck_point.
        /// </summary>
    public sealed class YardSaleMode : RoundModeBase
    {
        public static readonly ModeMeta MetaTable = new ModeMeta
        {
            Id = "yard_sale",
            Name = "PAWN SHOP",
            Type = MatchFormat.FreeForAll,
            Quick = true,
            MinPlayers = 2,
            MaxPlayers = 16,
            Author = "Claude",
            Card = new ModeCard
            {
                Goal = "Have the most valuable loot on your own mat when the clock runs out.",
                How = new[]
                {
                    "{grab} anything with a price tag and drop it on your coloured mat. Heavy stuff is slow to carry.",
                    "{grab} it out of someone's hands, {slap} carriers, raid mats nobody is standing on.",
                    "Watch for HALF PRICE, Vinnie the Fence buying off the counters, and the sprinklers (wet loot is worth less).",
                    GdFormat.F("Best of 3, %d s rounds. Level at the buzzer: overtime, the next piece on a mat wins it.", (long)R.RoundT),
                },
                Tip = "It's not stealing. It's a very aggressive negotiation.",
                Team = "Free-for-all",
            },
            ShotCam = "0,15,15,0,0,1",
            Settings = new[]   // game.gd META "settings"
            {
                new GdDict<string, object?> { ["use"] = "rounds" },
                new GdDict<string, object?> { ["use"] = "bots" },
            },
            Labs = new[] { "ys_bank", "ys_steal", "ys_match", "ys_check", "ys_overtime", "ys_big", "yard_sale_settings" },
        };

        public override ModeMeta Meta => MetaTable;

        static readonly Rgba Gold = new Rgba(1.0f, 0.8f, 0.2f);

        /// <summary>Labs: Net.lab for this mode (tests set it; a build reads --lab through the roster).</summary>
        public static string LabOverride = "";
        string Lab => LabOverride != "" ? LabOverride : Game.Roster.Lab;
        bool UnitLab => Lab == "ys_bank" || Lab == "ys_steal" || Lab == "ys_check";

        public readonly YsState S = new YsState();
        readonly YsRoster _r = new YsRoster();
        readonly List<int> _myBots = new List<int>();
        readonly GdDict<int, Mem> _bot = new GdDict<int, Mem>();
        double _bt;
        // labs
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;
        int _labPhase;
        double _ysT;
        int _labObj;
        bool _endedInOt;
        double _otLen;

        sealed class Mem
        {
            public int Tgt;
            public double Think, Since, Steal;
        }

        public override void Configure()
        {
            base.Configure();
            RoundTime = R.RoundT;
            SpawnCenter = new Vec3(0, 1.0f, 5.0f);
            KillY = -6.0;
            MoveProfile = "party";
            Rounds.MatchWinnersAfter = MatchWinnersAfter;
            PropBody.DrawnBy = PawnProps.Draw;
        }

        void OnDestroy()
        {
            if (PropBody.DrawnBy == PawnProps.Draw)
                PropBody.DrawnBy = null;
        }

        // ------------------------------------------------------------------ level (every peer, game.gd:156-180)

        public override void BuildStatic()
        {
            float H = (float)R.Half;
            for (int i = 0; i < 4; i++)   // wall_in(-HALF-4 .. HALF+4)
            {
                bool x = i < 2;
                float sgn = i % 2 == 0 ? -1f : 1f;
                Build.Barrier(transform, x ? new Vec3(1, 45, (H + 4) * 2 + 2) : new Vec3((H + 4) * 2 + 2, 45, 1),
                    x ? new Vec3(sgn * (H + 4.5f), 19.5f, 0) : new Vec3(0, 19.5f, sgn * (H + 4.5f)));
            }
            Build.Box(transform, new Vec3(H * 2 + 8, 1, H * 2 + 8), new Vec3(0, -0.5f, 0), new Rgba(0.36f, 0.62f, 0.28f));
            Build.Surround(transform, Vec3.Zero, new Vec2(H + 1.0f, H + 1.0f), 11, "nwe");
            foreach (float s in new[] { -1f, 1f })
            {
                Build.FenceWall(transform, new Vec3(H * 2, 1.2f, 0.2f), new Vec3(0, 0.6f, s * H));
                Build.FenceWall(transform, new Vec3(0.2f, 1.2f, H * 2), new Vec3(s * H, 0.6f, 0));
            }
            foreach (var tp in R.Tables)
                Build.Box(transform, R.TableSize, tp + new Vec3(0, R.TableSize.Y * 0.5f, 0), new Rgba(0.92f, 0.9f, 0.84f));
            Build.Cyl(transform, 0.45, R.PedH, R.Pedestal + new Vec3(0, (float)(R.PedH * 0.5), 0), new Rgba(0.92f, 0.92f, 0.95f));
            Build.Cyl(transform, 0.55, 0.08, R.Pedestal + new Vec3(0, 0.04f, 0), new Rgba(0.75f, 0.2f, 0.2f), default, false);
            Build.Board(transform, "YARD SALE", new Vec3(0, 0, -H + 0.7f), 0.0, 60);
            Build.Board(transform, "EVERYTHING MUST GO", new Vec3(-6.5f, 0, -H + 0.7f), 0.0, 32);
            Build.Board(transform, "NO REFUNDS", new Vec3(6.5f, 0, -H + 0.7f), 0.0, 32);
        }

        // ------------------------------------------------------------------ the rules' view (server)

        YsRoster Sync()
        {
            _r.Everyone = Everyone();
            var seen = new HashSet<int>();
            foreach (var kv in Game.PlayersByPeer)
            {
                var p = kv.Value;
                if (p == null) continue;
                seen.Add(kv.Key);
                if (!_r.Bodies.TryGetValue(kv.Key, out var b))
                    _r.Bodies[kv.Key] = b = new YsBody { Pid = kv.Key };
                b.PName = p.PName;
                b.Pos = p.Position;
                b.Vel = p.Velocity;
                b.Mass = p.Mass;
                if (p is PlayerBody pb)
                {
                    b.Knocked = pb.Knocked;
                    b.Grab = pb.GrabTarget is IEntity ge ? ge.Eid : 0;
                    b.GrabTime = pb.GrabTime;
                    b.GrabLock = pb.GrabLock;
                }
            }
            foreach (var k in _r.Bodies.Keys())
                if (!seen.Contains(k))
                    _r.Bodies.Remove(k);
            _r.Names.Clear();
            foreach (var kv in Game.Roster.Players)
                _r.Names[kv.Key] = kv.Value.Name;
            foreach (var it in S.Items)
            {
                if (Game.Entities.TryGetValue(it.Eid, out var e) && e is PropBody pr && pr.Valid && !pr.Dead)
                {
                    it.Pos = pr.Position;
                    it.Vel = pr.Velocity;
                    it.Health = pr.Health;
                    it.Dead = false;
                }
                else
                    it.Dead = true;
            }
            if (S.Barb != null && Game.Entities.TryGetValue(S.Barb.Eid, out var be) && be is EntityBase bb && bb.Valid)
            {
                S.Barb.Pos = bb.Position;
                S.Barb.Vel = bb.Velocity;
                var f = Vec3.Transform(-Vec3.UnitZ, bb.Rotation);
                S.Barb.Yaw = Math.Atan2(-f.X, -f.Z);
                S.Barb.Grabbers = bb.Meta.TryGetValue("grabbers", out var g) ? (int)GdVar.Int(g) : -1;
            }
            return _r;
        }

        sealed class Before
        {
            public readonly GdDict<int, (Vec3 V, bool NoGrab)> Items = new GdDict<int, (Vec3, bool)>();
            public readonly GdDict<int, bool> Locks = new GdDict<int, bool>();
            public Vec3 BarbW;
        }

        Before Snap()
        {
            var b = new Before();
            foreach (var it in S.Items) b.Items[it.Eid] = (it.Vel, it.NoGrab);
            foreach (var p in _r.Bodies.Values()) b.Locks[p.Pid] = p.GrabLock;
            b.BarbW = S.Barb?.AngVel ?? Vec3.Zero;
            return b;
        }

        /// <summary>Write back what the rules changed, then do the engine calls in order.</summary>
        void Apply(Before? before = null)
        {
            var gs = (GameSession)Game;
            if (before != null)
            {
                foreach (var it in S.Items)
                {
                    if (!before.Items.TryGetValue(it.Eid, out var o) || !(Game.Entities.TryGetValue(it.Eid, out var e) && e is EntityBase eb && eb.Valid))
                        continue;
                    if (it.Vel != o.V) eb.Velocity = it.Vel;
                    if (it.NoGrab != o.NoGrab) eb.Meta["nograb"] = it.NoGrab;
                }
                foreach (var p in _r.Bodies.Values())
                    if (before.Locks.TryGetValue(p.Pid, out var l) && l != p.GrabLock && Game.PlayersByPeer.TryGetValue(p.Pid, out var pl) && pl is PlayerBody pb)
                        pb.GrabLock = p.GrabLock;
                if (S.Barb != null && S.Barb.AngVel != before.BarbW && Game.Entities.TryGetValue(S.Barb.Eid, out var be) && be is EntityBase bb && bb.Valid)
                    bb.AngularVelocity = S.Barb.AngVel;
            }
            var log = new List<YsCall>(S.Log);
            S.Log.Clear();
            foreach (var c in log)
            {
                Game.PlayersByPeer.TryGetValue(c.A, out var p);
                switch (c.Kind)
                {
                    case "spawn":
                    {
                        var it = S.Items.Find(x => x.Eid == c.A);
                        var d = ItemData(c.Text);
                        d["value"] = (long)c.X;
                        d["name"] = c.Name;
                        var e = (EntityBase)gs.SpawnAs(c.A, "prop", c.V, Quat.CreateFromAxisAngle(Vec3.UnitY, (float)(it?.Yaw ?? 0.0)), d);
                        e.Meta["no_puff"] = true;   // (things change hands all the time here: the smoke hid the shop)
                        if (it != null)
                        {
                            if (it.Vel != Vec3.Zero) e.Velocity = it.Vel;
                            if (e is PropBody pr) pr.Health = it.Health;
                        }
                        break;
                    }
                    case "blanket":
                    {
                        int owner = 0;
                        foreach (var kv in S.BlanketOf)
                            if (kv.Value == c.A) owner = kv.Key;
                        gs.SpawnAs(c.A, "prop", c.V, Quat.Identity, new GdDict<string, object?>
                        {
                            ["name"] = "",
                            ["parts"] = new List<object?> { P(("shape", "cyl"), ("radius", R.BlR), ("height", 0.02), ("color", C(ColorOf(owner))), ("nocol", true)) },
                            ["frozen"] = true, ["nograb"] = true, ["fragility"] = 0.0,
                        });
                        break;
                    }
                    case "barb":
                        gs.SpawnAs(c.A, "prop", c.V, Quat.Identity, new GdDict<string, object?>
                        {
                            ["name"] = PawnProps.Buyer,
                            ["parts"] = new List<object?>
                            {
                                P(("shape", "cyl"), ("radius", 0.26), ("height", 1.1), ("offset", L(0, 0.2, 0)), ("color", L(0.8, 0.4, 0.6))),
                                P(("shape", "sphere"), ("radius", 0.26), ("offset", L(0, -0.54, 0)), ("color", L(0.8, 0.4, 0.6))),
                            },
                            ["mass"] = 45.0, ["fragility"] = 0.0, ["lock_tilt"] = true, ["damp"] = 0.5,
                        });
                        break;
                    case "despawn":
                        gs.Despawn(c.A);
                        break;
                    case "release":
                        if (p is PlayerBody rb) rb.Release();
                        break;
                    case "grab":
                        if (p is PlayerBody gb && Game.Entities.TryGetValue(c.B, out var t) && t != null) gb.Grab(t);
                        break;
                    case "force":
                        if (p is EntityBase fe) fe.ApplyCentralForce(c.V);
                        break;
                    case "barb_force":
                        if (S.Barb != null && Game.Entities.TryGetValue(S.Barb.Eid, out var bf) && bf is EntityBase bfe && bfe.Valid)
                            bfe.ApplyCentralForce(c.V);
                        break;
                    case "respawn":
                        if (p != null) Respawn(p, c.V);
                        break;
                    case "say":
                        Game.Announce(c.Text, c.Big);
                        break;
                    case "end":
                        if (Phase == RoundPhase.Play)
                        {
                            _endedInOt = Overtime;
                            _otLen = Overtime ? Rounds.OvertimeT : 0.0;
                        }
                        EndRound(c.W ?? new List<int>());
                        break;
                }
            }
        }

        Rgba ColorOf(int pid)
        {
            if (Game.Roster.Players.TryGetValue(pid, out var e))
                return e.Color;
            return Rgba.FromHsv((pid * 0.13 + 0.05) % 1.0, 0.65, 0.95);
        }

        static List<object?> L(params double[] v) { var o = new List<object?>(); foreach (var x in v) o.Add(x); return o; }
        static List<object?> C(Rgba c) => L(c.R, c.G, c.B);
        static GdDict<string, object?> P(params (string K, object? V)[] kv) { var d = new GdDict<string, object?>(); foreach (var (k, v) in kv) d[k] = v; return d; }
        static List<object?> Parts(params GdDict<string, object?>[] ps) => new List<object?>(ps);

        /// <summary>game.gd:319-367 _item_data (the collision parts and their looks; models: TODO-L2).</summary>
        static GdDict<string, object?> ItemData(string kind)
        {
            var k = R.Kinds[kind];
            var d = P(("name", k.Name), ("value", k.Value), ("mass", k.Mass), ("fragility", k.Fragility), ("kind", kind), ("base", k.Name), ("adamp", 2.0));
            switch (kind)
            {
                case "radio": d["parts"] = Parts(P(("shape", "box"), ("size", L(0.45, 0.28, 0.22)), ("color", L(0.6, 0.3, 0.2)))); break;
                case "plant": d["parts"] = Parts(P(("shape", "box"), ("size", L(0.35, 0.6, 0.35)), ("color", L(0.3, 0.6, 0.3)))); break;
                case "lamp": d["parts"] = Parts(P(("shape", "box"), ("size", L(0.35, 1.1, 0.35)), ("color", L(0.95, 0.9, 0.7)))); break;
                case "speaker": d["parts"] = Parts(P(("shape", "box"), ("size", L(0.4, 0.6, 0.4)), ("color", L(0.15, 0.15, 0.17)))); break;
                case "tv": d["parts"] = Parts(P(("shape", "box"), ("size", L(0.75, 0.55, 0.5)), ("color", L(0.35, 0.3, 0.28)))); break;
                case "gnome":
                    d["parts"] = Parts(
                        P(("shape", "cyl"), ("radius", 0.17), ("height", 0.32), ("offset", L(0, -0.08, 0)), ("color", L(0.2, 0.35, 0.8))),
                        P(("shape", "box"), ("size", L(0.38, 0.06, 0.38)), ("offset", L(0, -0.25, 0)), ("color", L(0.35, 0.25, 0.15))),
                        P(("shape", "sphere"), ("radius", 0.13), ("offset", L(0, 0.14, 0)), ("color", L(1.0, 0.8, 0.65))),
                        P(("shape", "cyl"), ("radius", 0.1), ("height", 0.24), ("offset", L(0, 0.33, 0)), ("color", L(0.9, 0.15, 0.12))));
                    break;
                case "guitar":
                    d["parts"] = Parts(
                        P(("shape", "box"), ("size", L(0.42, 0.12, 0.5)), ("color", L(0.85, 0.45, 0.15))),
                        P(("shape", "box"), ("size", L(0.09, 0.06, 0.65)), ("offset", L(0, 0, -0.57)), ("color", L(0.32, 0.2, 0.12))),
                        P(("shape", "box"), ("size", L(0.13, 0.06, 0.16)), ("offset", L(0, 0, -0.96)), ("color", L(0.2, 0.12, 0.08))));
                    break;
                case "balloon":
                    d["parts"] = Parts(
                        P(("shape", "box"), ("size", L(0.16, 0.12, 0.16)), ("offset", L(0, -0.4, 0)), ("color", L(0.55, 0.55, 0.6))),
                        P(("shape", "sphere"), ("radius", 0.26), ("offset", L(0, 0.44, 0)), ("color", L(1.0, 0.3, 0.55))));
                    break;
                case "flamingo":
                    d["parts"] = Parts(
                        P(("shape", "sphere"), ("radius", 0.28), ("color", C(Gold))),
                        P(("shape", "cyl"), ("radius", 0.05), ("height", 0.5), ("offset", L(0, 0.38, -0.15)), ("color", C(Gold))),
                        P(("shape", "sphere"), ("radius", 0.1), ("offset", L(0, 0.66, -0.2)), ("color", C(Gold))),
                        P(("shape", "box"), ("size", L(0.34, 0.05, 0.34)), ("offset", L(0, -0.74, 0)), ("color", C(Gold))));
                    break;
            }
            return d;
        }

        YsItem? Item(int eid) => S.Items.Find(x => x.Eid == eid);
        IEntity? Ent(int eid) => eid != 0 && Game.Entities.TryGetValue(eid, out var e) && e != null && e.Valid ? e : null;

        /// <summary>game.gd:387-394 spawn_item (labs): the rules' item, made now.</summary>
        int SpawnItem(string kind, Vec3 posOn, double yaw = 0.0)
        {
            var it = R.SpawnItem(S, kind, posOn, yaw, ((GameSession)Game).ReserveEid);
            Apply();
            return it.Eid;
        }

        // ------------------------------------------------------------------ rounds (server, game.gd:184-306)

        /// <summary>game.gd:1322-1324 unstuck_point: in front of your blanket, else the round default.</summary>
        public override Vec3 UnstuckPoint(IPlayer p)
        {
            var c = S.Blankets.Get(p.PeerId, new Vec3(0, 0, 5));
            return SafeSpot(p, new List<Vec3> { c * 0.8f + Vec3.UnitY, c * 0.7f + Vec3.UnitY, base.UnstuckPoint(p) });
        }

        public override Vec3 RoundSpawn(int pid, int i) => R.RoundSpawn(i, Everyone().Count);
        public override Vec3 SpawnPoint(int pid, int idx) => RoundSpawn(pid, idx);
        public override Vec3 OvertimeCenter() => R.Pedestal;

        public override void SetupRound(int n)
        {
            if (n == 1 && _myBots.Count == 0)
            {
                switch (Lab)
                {
                    case "ys_match": SpawnMyBots(7); break;
                    case "ys_steal": SpawnMyBots(1); break;
                    case "ys_check": SpawnMyBots(14); break;
                    case "ys_overtime": SpawnMyBots(2); RoundTime = 3.0; break;   // the buzzer before anyone has banked a thing
                    case "ys_big": SpawnMyBots(15); break;   // 16 players: the lobby cap
                }
            }
            _bot.Clear();
            S.RoundPoints = RoundPoints;   // (round_mode's round_points: the rules write the machine's own)
            R.SetupRound(S, Sync(), RoundTime, Game.Rng, ((GameSession)Game).ReserveEid);
            if (UnitLab)
            {
                RoundTime = 999.0;
                S.Log.RemoveAll(c => c.Kind == "spawn");   // (the labs set their own items: no restock)
                S.Items.Clear();
            }
            Apply();
        }

        void SpawnMyBots(int n)
        {
            var gs = (GameSession)Game;
            for (int k = 0; k < n; k++)
            {
                int pid = 940 + k;
                var d = new GdDict<string, object?> { ["peer"] = (long)pid, ["name"] = R.BotNames[k] };
                foreach (var kv in SpawnData(pid).Values)
                    d[kv.Key] = kv.Value;
                gs.SpawnAt("player", new Vec3(k, 1.0f, 5.0f), Quat.Identity, d);
                _myBots.Add(pid);
            }
        }

        /// <summary>game.gd:262-267 on_player_spawned: someone who joined during the countdown gets a blanket.</summary>
        public override void OnPlayerSpawned(IPlayer p)
        {
            if (RoundN <= 0 || S.Blankets.Has(p.PeerId) || Phase == RoundPhase.Play)
                return;
            var ro = Sync();
            if (ro.Bodies.TryGetValue(p.PeerId, out var b))
                R.GiveBlanket(S, b, R.FreeBlanketSpot(S), ((GameSession)Game).ReserveEid);
            Apply();
        }

        /// <summary>game.gd:289-303 recompute_target: a leaver's blanket goes; what was on it is anyone's.</summary>
        public override void RecomputeTarget()
        {
            foreach (int pid in S.Blankets.Keys())
            {
                if (Game.PlayersByPeer.ContainsKey(pid) && InRound(pid))
                    continue;
                S.Blankets.Remove(pid);
                S.Stash.Remove(pid);
                if (S.BlanketOf.TryGetValue(pid, out int be))
                {
                    S.BlanketOf.Remove(pid);
                    Game.Despawn(be);
                }
                foreach (var it in S.Items)
                    if (it.Bank == pid)
                    {
                        it.Bank = 0;
                        it.NoGrab = false;
                        if (Ent(it.Eid) is IEntity e) e.Meta["nograb"] = false;
                    }
            }
        }

        public override void OnPlayerFell(IPlayer p)
        {
            var ro = Sync();
            if (ro.Bodies.TryGetValue(p.PeerId, out var b))
                R.OnPlayerFell(S, b);
            Apply();
        }

        public override bool OvertimeBegin(List<int> tied)
        {
            S.OtTied = new List<int>(tied);
            R.OvertimeBegin(S, Sync(), Game.Rng, ((GameSession)Game).ReserveEid);
            Apply();
            return true;
        }

        public override List<int> OvertimePick(List<int> tied)
        {
            _endedInOt = true;
            _otLen = Rounds.OvertimeT;
            return R.OvertimePick(S, Sync(), tied);
        }

        public override List<int> TimeoutWinners() => R.TimeoutWinners(S, Sync());

        public override List<string> RoundLines() => R.RoundLines(S, Sync(), Phase == RoundPhase.Countdown ? "countdown" : Phase == RoundPhase.Play ? "play" : Phase == RoundPhase.Post ? "post" : "done");

        int _rawWinners;

        /// <summary>game.gd:918-929 match_winners (RoundMachine.MatchWinnersAfter: the tie round, the results, the pay):
        /// a tie on rounds goes to the most banked over the match.</summary>
        List<int> MatchWinnersAfter(List<int> w)
        {
            _rawWinners = w.Count;
            if (w.Count < 2)
                return w;
            long best = -1;
            foreach (int pid in w) best = Math.Max(best, S.MatchBanked.Get(pid, 0));
            return w.FindAll(pid => S.MatchBanked.Get(pid, 0) == best);
        }

        public override List<string> ExtraResults()
        {
            static GdDict<int, double> D(GdDict<int, long> d) { var o = new GdDict<int, double>(); foreach (var kv in d) o[kv.Key] = kv.Value; return o; }
            var lines = new List<string>();
            var mw = Rounds.MatchWinners();
            if (_rawWinners > 1 && mw.Count == 1)
                lines.Add(GdFormat.F("Tie on rounds: %s banked the most over the match ($%d).", R.NameOf(_r, mw[0]), S.MatchBanked.Get(mw[0], 0)));
            Award(lines, D(S.BestHaul), "Biggest haul: %s ($%d on one mat)");
            Award(lines, S.Stolen, "Five-finger discount: %s ($%d stolen off mats)");
            Award(lines, S.Snatches, "Snatch artist: %s (%d things out of people's hands)");
            if (S.BarbBought > 0)
                lines.Add(GdFormat.F("Vinnie the Fence went home with %d things.", (long)S.BarbBought));
            return lines;
        }

        // ------------------------------------------------------------------ ticks (game.gd:526-567)

        public override void ServerTick(double dt)
        {
            _bt += dt;
            R.CleanupItems(S);
            foreach (int pid in _myBots)
                if (!UnitLab && BotInput(pid, _bt) is InputFrame f) Game.Inputs[pid] = f;
            if ((Lab == "ys_match" || Lab == "ys_big") && BotInput(1, _bt) is InputFrame hf)
                Game.Inputs[1] = hf;
            if (Lab == "ys_overtime")
            {
                foreach (int pid in new List<int>(_myBots) { 1 })
                    Game.Inputs[pid] = Overtime && BotInput(pid, _bt) is InputFrame of ? of : In(Vec2.Zero, Vec3.Zero, 0);
                if (Phase == RoundPhase.Post && !LabDone)
                {
                    LabM["winners"] = (long)Rounds.LastWinners.Count;
                    LabM["overtimes"] = (long)S.OtRounds;
                    LabM["ended_in_overtime"] = _endedInOt;
                    LabM["overtime_s"] = Math.Round(_otLen, 1);
                    LabM["stash"] = string.Join(",", S.Stash.Values());
                    if (S.OtRounds < 1 || Rounds.LastWinners.Count != 1)
                        LabM["FAIL"] = "a level buzzer didn't go to overtime and one winner";
                    LabDone = true;
                }
            }
            base.ServerTick(dt);
        }

        public override void RoundTick(double dt)
        {
            var ro = Sync();
            var before = Snap();
            if (UnitLab)
            {
                S.Clock += dt;
                R.CleanupItems(S);
                R.SnatchTick(S, ro);
                R.DragTick(S, ro);
                R.BankTick(S, ro);
                R.BoundsTick(S, ro);
                Apply(before);
                LabTick(dt);
                return;
            }
            R.RoundTick(S, ro, dt, Overtime, Game.Rng, ((GameSession)Game).ReserveEid);
            Apply(before);
        }

        public override bool IsOver()
        {
            bool over = base.IsOver();
            if (over && (Lab == "ys_match" || Lab == "ys_big") && !LabDone)
            {
                var mw = Rounds.MatchWinners();
                long Sum(GdDict<int, double> d) { double s = 0; foreach (var v in d.Values()) s += v; return (long)s; }
                LabM["rounds"] = (long)RoundN;
                LabM["winners"] = (long)mw.Count;
                LabM["round_winners"] = string.Join(",", S.RoundWinners);
                LabM["banked_total"] = S.BankedTotal;
                LabM["stolen"] = Sum(S.Stolen);
                LabM["snatches"] = Sum(S.Snatches);
                LabM["barb_bought"] = (long)S.BarbBought;
                LabM["halved"] = (long)S.Halved;
                LabM["rains"] = (long)S.Rains;
                LabM["soaked"] = (long)S.Soaked;
                LabM["players"] = (long)Players().Count;
                LabM["overtimes"] = (long)S.OtRounds;
                if (mw.Count != 1)
                    LabM["FAIL"] = "the match should end with one winner";
                else if (S.BankedTotal < 100)
                    LabM["FAIL"] = "bots hardly banked anything";
                else if (S.Halved == 0 || S.Rains < RoundN)
                    LabM["FAIL"] = "the HALF PRICE / rain twists didn't happen";
                LabDone = true;
            }
            return over;
        }

        // ------------------------------------------------------------------ bots (game.gd:947-1067, engine side)

        static InputFrame In(Vec2 m, Vec3 a, int b) => new InputFrame { Move = m, Aim = a, Held = (Buttons)b, CamOrigin = GdVec.Inf };

        public override InputFrame? BotInput(int pid, double t)
        {
            var ro = Sync();
            if (!ro.Bodies.TryGetValue(pid, out var p))
                return null;
            if (Phase != RoundPhase.Play)
                return In(Vec2.Zero, Vec3.Zero, 0);
            if (!_bot.TryGetValue(pid, out var mem))
                _bot[pid] = mem = new Mem { Steal = GdMath.FMod(pid * 0.618, 1.0) * 0.8 + 0.2 };
            var pos = p.Pos;
            var home = S.Blankets.Get(pid, new Vec3(0, 0, 5));
            if (p.Grab != 0 && Ent(p.Grab) is IEntity held)
            {
                if (Item(p.Grab) == null)
                    return In(Vec2.Zero, Vec3.Zero, 0);   // grabbed a person or Barb by mistake: let go
                var toHome = home - held.Position;
                toHome.Y = 0;
                if (toHome.LengthGd() < 0.7f)
                {
                    mem.Tgt = 0;
                    mem.Think = t + 0.4;
                    return In(Vec2.Zero, Vec3.Zero, 0);   // over the blanket: drop it
                }
                var d = home - pos;
                d.Y = 0;
                var dir = d.LengthGd() > 0.05f ? Vec3.Normalize(d) : Vec3.Normalize(toHome);
                var mvd = R.Steer(pos, dir, home);
                return In(new Vec2(mvd.X, mvd.Z), mvd, 2);
            }
            if (RoundLeft < 7.0 && S.Stash.Get(pid, 0) > 0 && mem.Steal < 0.5)   // end of the round: guard the pile
            {
                var dh = home - pos;
                dh.Y = 0;
                return In(dh.LengthGd() > 0.4f ? new Vec2(dh.X, dh.Z).LimitLength(1.0) : Vec2.Zero, Vec3.Zero, 0);
            }
            var tgt = mem.Tgt != 0 ? Item(mem.Tgt) : null;
            if (tgt != null && (Ent(tgt.Eid) == null || tgt.NoGrab || tgt.Bank == pid))
                tgt = null;
            if (tgt == null || t >= mem.Think)
            {
                var nt = BotPick(ro, p, mem.Steal);
                if (nt != tgt)
                    mem.Since = t;
                tgt = nt;
                mem.Think = t + 0.6;
                if (tgt != null && t - mem.Since > 6.0)
                {
                    mem.Since = t;   // stuck on one thing for too long: try something else for a bit
                    tgt = S.Items.Count > 0 ? S.Items[(int)(Game.Rng.Randi() % (uint)S.Items.Count)] : null;
                }
            }
            mem.Tgt = tgt?.Eid ?? 0;
            if (tgt == null)
            {
                var dh = home - pos;
                return In(new Vec2(dh.X, dh.Z).LimitLength(1.0) * 0.5f, Vec3.Zero, 0);
            }
            var to = tgt.Pos - pos;
            to.Y = 0;
            var dir2 = to.LengthGd() > 0.05f ? Vec3.Normalize(to) : GdVec.Forward;
            int b = to.LengthGd() < 1.4f ? 2 : 0;
            var hs = R.Holders(ro, tgt);
            if (hs.Count > 0 && hs[0] != p && Vec3.Distance(hs[0].Pos, pos) < 1.2f
                && Game.PlayersByPeer.TryGetValue(pid, out var me) && me is PlayerBody mb && mb.SlapCooldown <= 0.0 && GdMath.FMod(t * 2.3 + pid, 1.0) < 0.3)
                b = 4;   // somebody carrying the thing I want: slap them so they drop it
            var sd = to.LengthGd() > 1.3f ? R.Steer(pos, dir2, tgt.Pos) : dir2;
            var mv = new Vec2(sd.X, sd.Z);
            if (to.LengthGd() < 0.6f)
                mv *= 0.3f;
            return In(mv, dir2, b);
        }

        /// <summary>game.gd:1040-1067 _bot_pick.</summary>
        YsItem? BotPick(YsRoster ro, YsBody p, double steal)
        {
            YsItem? best = null;
            double bs = 0.0;
            foreach (var it in S.Items)
            {
                if (it.Dead || Ent(it.Eid) == null || it.NoGrab || it.Bank == p.Pid)
                    continue;
                double f = 1.0;
                var hs = R.Holders(ro, it);
                if (hs.Count > 0)
                {
                    if (hs.Contains(p))
                        continue;
                    f = steal * 0.6;
                }
                else if (it.Bank != 0)
                    f = steal * 0.8;
                double d = new Vec2(it.Pos.X - p.Pos.X, it.Pos.Z - p.Pos.Z).Length();
                if (hs.Count > 0 && d > 5.0)
                    continue;
                double s = R.Worth(it) * f / ((d + 4.0) * (1.0 + it.Mass * 0.03));
                if (s > bs)
                {
                    bs = s;
                    best = it;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ labs (game.gd:1081-1292)

        void LabTick(double dt)
        {
            if (LabDone)
                return;
            _ysT += dt;
            switch (Lab)
            {
                case "ys_bank": LabBank(); break;
                case "ys_steal": LabSteal(); break;
                case "ys_check": LabCheck(); break;
            }
            if (_ysT > 60.0 && !LabDone)
                Fail(GdFormat.F("timeout in phase %d", (long)_labPhase));
        }

        void Fail(string why)
        {
            LabM["FAIL"] = why;
            LabDone = true;
        }

        void Next(int ph)
        {
            _labPhase = ph;
            _ysT = 0.0;
        }

        static double HSpeed(IEntity p) => new Vec2(p.Velocity.X, p.Velocity.Z).Length();

        /// <summary>game.gd:1097-1123 _lab_check: a full ring, a late spot, Barb and the flamingo, a leaver's blanket.</summary>
        void LabCheck()
        {
            if (_labPhase != 0 || _ysT < 0.5)
                return;
            _labPhase = 1;
            LabM["blankets"] = (long)S.Blankets.Count;
            var spot = R.FreeBlanketSpot(S);
            double d = 1e9;
            foreach (var o in S.Blankets.Values())
                d = Math.Min(d, Vec3.Distance(spot, o));
            LabM["late_spot_gap"] = Math.Round(d, 2);
            var ro = Sync();
            var f = Item(SpawnItem("flamingo", R.Pedestal + new Vec3(0, (float)R.PedH, 0)))!;
            var tv = Item(SpawnItem("tv", R.Tables[0] + new Vec3(0, R.TableSize.Y, 0)))!;
            LabM["barb_wants_flamingo"] = R.OnTable(ro, f);
            LabM["barb_wants_tv"] = R.OnTable(ro, tv);
            int leaver = _myBots[0];
            var on = Item(SpawnItem("radio", S.Blankets[leaver]))!;
            on.Bank = leaver;
            if (Game.PlayersByPeer.TryGetValue(leaver, out var body) && body != null)
                Game.Despawn(body.Eid);
            OnPlayerLeft(leaver);
            LabM["leaver_blanket"] = S.Blankets.Has(leaver);
            LabM["leaver_stash"] = S.Stash.Has(leaver);
            LabM["left_item_free"] = on.Bank == 0;
            if (d < R.BlGap - 0.01 || (bool)LabM["barb_wants_flamingo"]! || !(bool)LabM["barb_wants_tv"]! || (bool)LabM["leaver_blanket"]!
                || (bool)LabM["leaver_stash"]! || !(bool)LabM["left_item_free"]!)
                LabM["FAIL"] = "late blanket overlap / Barb buys the flamingo / a leaver's blanket stayed";
            LabDone = true;
        }

        /// <summary>game.gd:1136-1197 _lab_bank: carrying a TV slows you; dropping it on your blanket banks it.</summary>
        void LabBank()
        {
            if (!Game.PlayersByPeer.TryGetValue(1, out var hp) || !(hp is PlayerBody host))
                return;
            var home = S.Blankets[1];
            var obj = Ent(_labObj);
            switch (_labPhase)
            {
                case 0:
                    Respawn(host, new Vec3(-4, 1, 5));
                    Next(1);
                    break;
                case 1:
                    Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
                    if (_ysT > 0.6) Next(2);
                    break;
                case 2:   // walk empty along +X; measure the last 0.8 s
                    Game.Inputs[1] = In(new Vec2(1, 0), Vec3.Zero, 0);
                    if (_ysT > 0.7)
                    {
                        LabM["_se"] = (double)LabM.Get("_se", 0.0)! + HSpeed(host);
                        LabM["_sn"] = (long)LabM.Get("_sn", 0L)! + 1;
                    }
                    if (_ysT > 1.5)
                    {
                        LabM["speed_empty"] = (double)LabM["_se"]! / (long)LabM["_sn"]!;
                        Next(3);
                    }
                    break;
                case 3:   // stop, put a TV in front (facing -X), grab it
                    if (_ysT < 0.05 && _labObj == 0)
                        _labObj = SpawnItem("tv", host.Position + new Vec3(-1.0f, -0.85f, 0));
                    Game.Inputs[1] = In(Vec2.Zero, new Vec3(-1, 0, 0), _ysT > 0.6 ? 2 : 0);
                    if (obj != null && host.GrabTarget == obj && _ysT > 0.9) Next(4);
                    else if (_ysT > 2.5) Fail("couldn't pick up the TV");
                    break;
                case 4:   // walk with it along -X
                    Game.Inputs[1] = In(new Vec2(-1, 0), new Vec3(-1, 0, 0), 2);
                    if (_ysT > 0.7)
                    {
                        LabM["_st"] = (double)LabM.Get("_st", 0.0)! + HSpeed(host);
                        LabM["_stn"] = (long)LabM.Get("_stn", 0L)! + 1;
                    }
                    if (_ysT > 1.5)
                    {
                        LabM["speed_tv"] = (double)LabM["_st"]! / (long)LabM["_stn"]!;
                        Next(5);
                    }
                    break;
                case 5:   // carry it home and drop it on the blanket
                {
                    if (obj == null) { Fail("the TV went away"); break; }
                    var toHome = home - obj.Position;
                    toHome.Y = 0;
                    var d = home - host.Position;
                    d.Y = 0;
                    if (toHome.LengthGd() < 0.5f || host.GrabTarget != obj)
                    {
                        Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
                        Next(6);
                    }
                    else
                    {
                        var dir = R.Steer(host.Position, Vec3.Normalize(d), home);
                        Game.Inputs[1] = In(new Vec2(dir.X, dir.Z), dir, 2);
                    }
                    break;
                }
                case 6:
                    Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
                    if (_ysT > 1.5)
                    {
                        double se = (double)LabM["speed_empty"]!, st = (double)LabM["speed_tv"]!;
                        double ratio = st / Math.Max(se, 0.01);
                        LabM["ratio"] = Math.Round(ratio, 3);
                        var it = Item(_labObj);
                        long worth = it != null ? R.Worth(it) : -1;
                        LabM["tv_worth"] = worth;
                        long banked = (long)RoundPoints.Get(1, 0.0);
                        LabM["banked"] = banked;
                        if (banked != worth || banked <= 0)
                            LabM["FAIL"] = "banking didn't score the TV's value";
                        else if (ratio > 0.6)
                            LabM["FAIL"] = "the TV didn't slow the carrier down enough";
                        LabDone = true;
                    }
                    break;
            }
        }

        /// <summary>game.gd:1202-1292 _lab_steal: a guarded blanket can't be raided, an unguarded one can, snatching.</summary>
        void LabSteal()
        {
            if (!Game.PlayersByPeer.TryGetValue(1, out var hp) || !(hp is PlayerBody host) || !Game.PlayersByPeer.TryGetValue(940, out var bp) || !(bp is PlayerBody bot))
                return;
            var hb = S.Blankets[1];
            var bb = S.Blankets[940];
            var obj = Ent(_labObj);
            switch (_labPhase)
            {
                case 0:
                    _labObj = SpawnItem("gnome", bb + new Vec3(0.6f, 0, 0));
                    Respawn(bot, bb + new Vec3(-0.5f, 1, 0));
                    Respawn(host, bb + new Vec3(2.4f, 1, 0));
                    Next(1);
                    break;
                case 1:   // bot guards; host keeps trying to grab the gnome
                    Game.Inputs[940] = In(Vec2.Zero, Vec3.Zero, 0);
                    if (_ysT > 0.8 && obj != null)
                    {
                        LabM["bot_stash_before"] = S.Stash.Get(940, 0);
                        var to = obj.Position - host.Position;
                        to.Y = 0;
                        var dir = Vec3.Normalize(to);
                        Game.Inputs[1] = In(new Vec2(dir.X, dir.Z) * (to.LengthGd() > 1.0f ? 0.4f : 0f), dir, 2);
                        if (host.GrabTarget == obj) { Fail("grabbed from a guarded blanket"); break; }
                    }
                    else
                        Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
                    if (_ysT > 2.6)
                    {
                        LabM["guard_held"] = true;
                        Next(2);
                    }
                    break;
                case 2:   // bot wanders off; host grabs the gnome
                {
                    var away = new Vec3(-7, 0, -5) - bot.Position;
                    Game.Inputs[940] = In(new Vec2(away.X, away.Z).LimitLength(1.0), Vec3.Zero, 0);
                    if (obj == null) { Fail("the gnome went away"); break; }
                    var to = obj.Position - host.Position;
                    to.Y = 0;
                    var dir = Vec3.Normalize(to);
                    Game.Inputs[1] = In(new Vec2(dir.X, dir.Z) * (to.LengthGd() > 1.0f ? 0.4f : 0f), dir, _ysT > 1.2 ? 2 : 0);
                    if (host.GrabTarget == obj) Next(3);
                    else if (_ysT > 5.0) Fail("couldn't grab from an unguarded blanket");
                    break;
                }
                case 3:   // carry it home
                {
                    Game.Inputs[940] = In(Vec2.Zero, Vec3.Zero, 0);
                    if (obj == null) { Fail("the gnome went away"); break; }
                    var toHome = hb - obj.Position;
                    toHome.Y = 0;
                    var d = hb - host.Position;
                    d.Y = 0;
                    if (toHome.LengthGd() < 0.5f || host.GrabTarget != obj)
                    {
                        Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
                        Next(4);
                    }
                    else
                    {
                        var dir = R.Steer(host.Position, Vec3.Normalize(d), hb);
                        Game.Inputs[1] = In(new Vec2(dir.X, dir.Z), dir, 2);
                    }
                    break;
                }
                case 4:
                    Game.Inputs[1] = In(Vec2.Zero, Vec3.Zero, 0);
                    if (_ysT > 1.5)
                    {
                        LabM["bot_stash_after"] = S.Stash.Get(940, 0);
                        LabM["host_stash"] = S.Stash.Get(1, 0);
                        LabM["stolen"] = (long)S.Stolen.Get(1, 0.0);
                        if ((long)LabM["bot_stash_before"]! != 20 || (long)LabM["bot_stash_after"]! != 0 || (long)LabM["host_stash"]! != 20 || (long)LabM["stolen"]! != 20)
                        {
                            Fail("raiding didn't move the value");
                            break;
                        }
                        // Snatch: the bot holds a radio, the host grabs it from the other side.
                        Respawn(bot, new Vec3(2.0f, 1.0f, 4.0f));
                        Respawn(host, new Vec3(-0.3f, 1.0f, 4.0f));
                        _labObj = SpawnItem("radio", new Vec3(1.0f, 0, 4.0f));
                        Next(5);
                    }
                    break;
                case 5:
                    Game.Inputs[1] = In(Vec2.Zero, new Vec3(1, 0, 0), 0);
                    Game.Inputs[940] = In(Vec2.Zero, new Vec3(-1, 0, 0), _ysT > 0.3 ? 2 : 0);
                    if (obj != null && bot.GrabTarget == obj && _ysT > 1.0) Next(6);
                    else if (_ysT > 3.0) Fail("the bot couldn't pick up the radio");
                    break;
                case 6:
                {
                    Game.Inputs[940] = In(Vec2.Zero, new Vec3(-1, 0, 0), 2);
                    if (obj == null) { Fail("the radio went away"); break; }
                    var to = obj.Position - host.Position;
                    to.Y = 0;
                    var dir = Vec3.Normalize(to);
                    Game.Inputs[1] = In(new Vec2(dir.X, dir.Z) * (to.LengthGd() > 1.0f ? 0.5f : 0f), dir, 2);
                    if (_ysT > 1.5)
                    {
                        bool snatched = host.GrabTarget == obj && bot.GrabTarget != obj;
                        LabM["snatched"] = snatched;
                        LabM["snatches"] = (long)S.Snatches.Get(1, 0.0);
                        if (!snatched)
                            LabM["FAIL"] = "snatching out of hands didn't work";
                        LabDone = true;
                    }
                    break;
                }
            }
        }
    }
}
