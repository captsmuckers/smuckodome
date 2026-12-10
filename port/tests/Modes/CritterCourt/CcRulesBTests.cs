// games/critter_court/game.gd groups B1-B6 + animals.gd:1-69 (port/PHASE4.md P4-CC-07..12) ->
// port/core/Modes/CritterCourt/CourtRules.*.cs + CcAnimals.cs, against golden/cc_animals (tools/port_export/cc_animals.gd).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Modes.CritterCourt;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;
using SmuckoDome.Core.Tests.Modes;
using C = SmuckoDome.Core.Modes.CritterCourt.CourtRules;

namespace SmuckoDome.Core.Tests.Modes.CritterCourt
{
    public class CcRulesBTests
    {
        static double[] V(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        static double? ND(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetDouble();
        static int? NI(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : e.GetInt32();

        /// <summary>A ps row (_cc_src.gd _st_row) back into a CcPlayer.</summary>
        internal static CcPlayer PsFromRow(JsonElement r) => new CcPlayer
        {
            Form = r[0].GetInt32(), Kind = r[1].GetInt32(), Cone = r[2].GetBoolean(), Tube = r[3].GetInt32(), Spare = r[4].GetInt32(),
            Gold = r[5].GetInt32(), Reload = r[6].GetDouble(), Prot = r[7].GetDouble(), Beat = r[8].GetDouble(), GrabT = r[9].GetDouble(),
            DiveCd = r[10].GetDouble(), DiveT = r[11].GetDouble(), Refill = r[12].GetDouble(), LastKind = r[13].GetInt32(),
            InPen = r[14].GetBoolean(), LastShove = r[15].GetInt32(), LastShoveT = r[16].GetDouble(), MudT = r[17].GetDouble(),
            OutT = r[18].GetDouble(), Ticket = r[19].GetBoolean(), LaunchT = r[20].GetDouble(), LandT = r[21].GetDouble(),
            Flying = r[22].GetBoolean(), RootT = r[23].GetDouble(), DizzyT = r[24].GetDouble(), ChargeT = r[25].GetDouble(),
            ChargeDir = ModeJson.Vec(r[26]), ChargeV = r[27].GetDouble(), ChargeK = r[28].GetDouble(), Wind = r[29].GetDouble(),
            DashT = r[30].GetDouble(), DashDir = ModeJson.Vec(r[31]), Shell = r[32].GetBoolean(), ShellT = r[33].GetDouble(),
            AtkCd = r[34].GetDouble(), Flaps = r[35].GetInt32(), Hover = r[36].GetDouble(), Cling = r[37].GetDouble(),
            Flop = r[38].GetBoolean(), PeckN = r[39].GetInt32(), PeckT = r[40].GetDouble(), DeniedT = r[41].GetDouble(),
            YankBy = r[42].GetInt32(), SlimeT = r[43].GetDouble(), Ball = NI(r[44]), BallT = r[45].GetDouble(), RefillQ = NI(r[46]),
            FfBy = NI(r[47]), FfT = ND(r[48]), SlimeDrop = ND(r[49]),
        };

        /// <summary>Rebuilds cc_animals.gd _pop's set-up (+ the extras some cases add) and the initial world.</summary>
        internal static CcCtx Build(JsonElement i, ReplayWorld w)
        {
            var su = i.Get("setup");
            var s = new CcState { SizeI = su.Int("size_i"), Lab = su.Str("lab"), Clock = su.Double("clock"), PenT = su.Double("pen_t") };
            var r = new CcRoster();
            var c = new CcCtx(s, r, w.Ev, w, new GodotGlobalRandom(i.Long("seed")));
            foreach (var b in su.List("bodies"))
            {
                int pid = b[0].GetInt32();
                r.Bodies[pid] = new CcBody { Pid = pid, Team = b[1].GetInt32(), PName = b[2].GetString()!, Mass = b[3].GetDouble(),
                    AnimalShape = b[4].GetBoolean(), AxisLockX = b[5].GetBoolean(), AxisLockZ = b[5].GetBoolean(), FeelOff = b[6].GetBoolean() };
                r.Teams[pid] = b[1].GetInt32();
            }
            foreach (var p in su.Get("ps").EnumerateObject())
                s.Ps[int.Parse(p.Name)] = PsFromRow(p.Value);
            foreach (var pr in su.List("props"))
                s.Props[pr[0].GetInt32()] = new CcProp { Eid = pr[0].GetInt32(), Kind = pr[1].GetString()!, Mass = pr[2].GetDouble() };
            foreach (var b in su.List("balls"))
                s.Balls[b[0].GetInt32()] = b[1].GetInt32();
            var pete = su.Get("pete");
            if (pete.ValueKind != JsonValueKind.Null)
            {
                s.Pete = s.Props[pete[0].GetInt32()];
                var q = pete[1];
                s.PeteSt = new CcPeteSt { LastShove = q[0].GetInt32(), LastShoveT = q[1].GetDouble(), MudT = q[2].GetDouble(), Cd = q[3].GetDouble(),
                    DeadT = q[4].GetDouble(), DeadCd = q[5].GetDouble(), RootT = q[6].GetDouble(), YankBy = q[7].GetInt32() };
            }
            if (su.Has("last_out"))
                s.LastOut = su.Double("last_out");
            if (su.Has("golds"))
                foreach (var g in su.List("golds"))
                    s.Golds.Add((ModeJson.Vec(g[0]), g[1].GetInt32()));
            if (su.Has("net"))
                foreach (var n in su.List("net"))
                {
                    r.NetNames[n[0].GetInt32()] = "Net" + n[0].GetInt32();
                    if (n[1].GetBoolean())
                        r.NetBots.Add(n[0].GetInt32());
                }
            if (su.Has("stats"))
            {
                var ds = new[] { s.Zookeeper, s.Catches, s.RocketJumps, s.Butterfingers, s.ShieldHolder, s.ShieldTaken, s.FriendlyFire, s.Apex,
                    s.ComebackKid, s.Denied, s.SelfFalls, s.Trampled, s.Soaked };
                var st = su.List("stats");
                for (int k = 0; k < ds.Length; k++)
                    foreach (var kv in st[k].EnumerateArray())
                        ds[k][kv[0].GetInt32()] = kv[1].GetInt64();
            }
            if (su.Has("round"))
            {
                var rd = su.Get("round");
                s.RoundN = rd[0].GetInt32();
                s.RoundT = rd[1].GetDouble();
                s.RoundLeft = rd[2].GetDouble();
                s.LevelSeed = rd[3].GetInt32();
                s.Phase = rd[4].GetString()!;
                s.CcOt = rd[5].GetBoolean();
            }
            CcSession.ApplyWorld(c, i.Get("w0"));
            return c;
        }

        static object? Bid(CcCtx c, CcThing? b) => b == null ? null : b is CcBody p ? p.Pid : 1000000 + ((CcProp)b).Eid;

        // ------------------------------------------------------------ B1 (P4-CC-07)

        [Test]
        public void Kit() => Golden.Run("cc_animals", "kit", item =>
        {
            var i = item.In;
            switch (i.Str("kind"))
            {
                case "stats":
                {
                    var stats = Enumerable.Range(-1, 11).Select(k =>
                    {
                        var a = CcAnimals.StatsOf(k);
                        return new object[] { a.Name, a.Weight, a.Speed, a.Cd, a.Top, a.Keys, a.Line, CcAnimals.Label(k) };
                    }).ToList();
                    return (object)new { stats, kinds = CcAnimals.Kinds, pete = CcAnimals.Pete, voices = CcAnimals.Voices };
                }
                case "move":
                {
                    var st = PsFromRow(i.Get("st"));
                    var p = new CcBody { Pid = 30, AimFlat = ModeJson.Vec(i.Get("aim_flat")), Vel = ModeJson.Vec(i.Get("vel")) };
                    var m = C.AnimalMove(p, st, ModeJson.Vec2(i.Get("m")));
                    return new { m = new double[] { m.X, m.Y }, b = C.AnimalButtons(st, i.Int("b")), atk = C.AttacksAllowed(st) };
                }
                default:
                {
                    var c = Build(i, new ReplayWorld());
                    var fighters = C.Fighters(c);
                    var all = fighters.ToList();
                    foreach (var p in c.R.Bodies.Values())
                        if (!all.Contains(p))
                            all.Add(p);
                    var exp = item.Out.List("res");
                    var res = new List<object?>();
                    for (int k = 0; k < all.Count; k++)
                    {
                        var b = all[k];
                        var prm = k < exp.Count ? exp[k][8] : default;
                        var dir = ModeJson.Vec(prm[0]);
                        double reach = prm[1].GetDouble(), cone = prm[2].GetDouble(), rr = prm[3].GetDouble(), spd = prm[4].GetDouble();
                        res.Add(new object?[] { Bid(c, b), C.TeamOfBody(c, b), C.Enemies(c, b).Select(e => Bid(c, e)).ToList(),
                            Bid(c, C.NearestEnemy(c, b, rr)), Bid(c, C.Contact(c, b, reach, dir)),
                            C.InFront(c, b, reach, dir, cone).Select(e => Bid(c, e)).ToList(), C.Near(c, b, rr).Select(e => Bid(c, e)).ToList(),
                            V(C.HomePull(b, spd)), CcSession.Conv(prm.ToObject()) });
                    }
                    return new { fighters = fighters.Select(e => Bid(c, e)).ToList(), res };
                }
            }
        }, Tol.Exact);

        static object RunB(GoldenItem item) => CcSession.Run(item, ExecB, (it, w) => Build(it.In, w));

        /// <summary>The B ops (each card adds its own).</summary>
        static void ExecB(CcCtx c, JsonElement op)
        {
            var s = c.S;
            switch (op.Str("k"))
            {
                // B3 (P4-CC-09)
                case "shove":
                {
                    int bi = op.Int("b"), by = op.Int("by");
                    CcThing? b = bi == -1 ? s.Pete : c.R.Body(bi);
                    CcThing? byb = by == 0 ? null : by == -1 ? s.Pete : c.R.Body(by);
                    if (b != null)
                        C.Shove(c, b, ModeJson.Vec(op.Get("dir")), op.Double("spd"), op.Double("up"), byb);
                    break;
                }
                case "mud":
                {
                    int pid = op.Int("pid");
                    C.FellInMud(c, c.R.Bodies[pid], C.Ensure(s, pid));
                    break;
                }
                case "ringout":
                {
                    int vic = op.Int("vic");
                    C.Ringout(c, op.Int("who"), vic == -1 ? s.Pete! : c.R.Bodies[vic]);
                    break;
                }
                case "comeback":
                    C.Comeback(c, c.R.Bodies[op.Int("pid")], C.Ensure(s, op.Int("pid")));
                    break;
                case "fire_back":
                    C.FireBack(c, c.R.Bodies[op.Int("pid")], C.Ensure(s, op.Int("pid")));
                    break;
                case "landing":
                    C.TickLanding(c, c.R.Bodies[op.Int("pid")], C.Ensure(s, op.Int("pid")));
                    break;
                case "give_ball":
                    C.GiveBall(c, c.R.Bodies[op.Int("pid")], C.Ensure(s, op.Int("pid")));
                    break;
                case "drop_ball":
                    C.DropBall(c, C.Ensure(s, op.Int("pid")));
                    break;
                case "to_pen":
                    C.ToPen(c, c.R.Bodies[op.Int("pid")]);
                    break;
                case "make_human":
                    C.MakeHuman(c, c.R.Bodies[op.Int("pid")]);
                    break;
                case "make_animal":
                    C.MakeAnimal(c, c.R.Bodies[op.Int("pid")], op.Int("kind"));
                    break;
                case "balls":
                    s.Clock += op.Double("dt");
                    C.TickBalls(c, op.Double("dt"));
                    break;
                default:
                    ExecB2(c, op);
                    break;
            }
        }

        /// <summary>cc_animals.gd _set_rp: raw buttons and this tick's presses per animal.</summary>
        static void SetRp(CcCtx c, JsonElement op)
        {
            foreach (var r in op.List("rp"))
            {
                c.S.Raw[r[0].GetInt32()] = new CcInput { B = r[1].GetInt32() };
                c.S.Press[r[0].GetInt32()] = r[2].GetInt32();
            }
        }

        /// <summary>cc_animals.gd _tick_animals.</summary>
        static void TickAnimals(CcCtx c, double dt)
        {
            foreach (var p in c.R.Bodies.Values())
            {
                var st = C.Ensure(c.S, p.Pid);
                if (st.Form != 0)
                    C.TickAnimal(c, p, st, dt);
            }
        }

        static void ExecB2(CcCtx c, JsonElement op)
        {
            switch (op.Str("k"))
            {
                // B2 (P4-CC-08)
                case "atick":
                    SetRp(c, op);
                    c.S.Clock += op.Double("dt");
                    TickAnimals(c, op.Double("dt"));
                    break;
                default:
                    ExecB3(c, op);
                    break;
            }
        }

        static void ExecB3(CcCtx c, JsonElement op)
        {
            switch (op.Str("k"))
            {
                // B4 (P4-CC-10)
                case "ptick":
                    SetRp(c, op);
                    c.S.Clock += op.Double("dt");
                    TickAnimals(c, op.Double("dt"));
                    C.TickPen(c, op.Double("dt"));
                    break;
                case "fell":
                    C.OnPlayerFell(c, c.R.Bodies[op.Int("pid")]);
                    break;
                default:
                    ExecB4(c, op);
                    break;
            }
        }

        static void ExecB4(CcCtx c, JsonElement op)
        {
            var s = c.S;
            switch (op.Str("k"))
            {
                // B5 (P4-CC-11)
                case "etick":
                {
                    double dt = op.Double("dt");
                    s.Clock += dt;
                    s.RoundT += dt;
                    s.RoundLeft -= dt;
                    C.TickEvent(c, dt);
                    C.TickRockets(c, dt);
                    break;
                }
                case "query":
                {
                    var v = new List<object?>();
                    foreach (var p in c.R.Bodies.Values())
                        v.Add(new object?[] { p.Pid, C.VoiceFx(s, p.Pid), V(C.UnstuckPoint(c, p) ?? new Vector3(0, -99, 0)), C.UnstuckAllowed(c, p) });
                    v.Add(new object?[] { 99, C.VoiceFx(s, 99), null, null });
                    var sc = new ModeScoring(new CcRosterView(c.R, s));
                    var lines = C.ExtraResults(c, sc, "COURT " + s.LevelSeed);
                    c.Ev.Add("q", v, lines, sc.Awarded.Select(a => new object[] { a.Peer, a.Title, a.Kind }).ToList(),
                        sc.AwardDetail.Select(kv => new object[] { kv.Key, kv.Value }).ToList());
                    C.Sync(c);
                    break;
                }
                default:
                    ExecB5(c, op);
                    break;
            }
        }

        static void ExecB5(CcCtx c, JsonElement op)
        {
            var s = c.S;
            switch (op.Str("k"))
            {
                // B6 (P4-CC-12)
                case "launch":
                    C.Launch(c, op.Int("by"), ModeJson.Vec(op.Get("pos")), ModeJson.Vec(op.Get("vel")), op.Int("team"), op.Bool("gold"),
                        op.Bool("soft"));
                    break;
                case "set":
                    CcSession.Set(c, op);
                    break;
                case "bots":
                {
                    double dt = op.Double("dt");
                    s.Clock += dt;
                    s.Bt += dt;
                    var outs = new List<object?>();
                    foreach (var p in c.R.Bodies.Values())
                    {
                        var inp = C.BotInput(c, p.Pid, s.Bt);
                        s.Inputs[p.Pid] = inp ?? new CcInput();
                        outs.Add(new object?[] { p.Pid, inp == null ? null : new object?[] { p.Pid, inp.M, inp.B, inp.A, false } });
                    }
                    c.Ev.Add("q", outs);
                    C.TickRockets(c, dt);
                    break;
                }
                default:
                    throw new System.ArgumentException("op " + op.Str("k"));
            }
        }

        // ------------------------------------------------------------ B6 (P4-CC-12)

        [Test]
        public void Bots() => Golden.Run("cc_animals", "bots", RunB, Tol.Exact);

        // ------------------------------------------------------------ B5 (P4-CC-11)

        [Test]
        public void Events() => Golden.Run("cc_animals", "events", RunB, Tol.Exact);

        // ------------------------------------------------------------ B4 (P4-CC-10)

        [Test]
        public void Pen() => Golden.Run("cc_animals", "pen", RunB, Tol.Exact);

        // ------------------------------------------------------------ B2 (P4-CC-08)

        [Test]
        public void Tick() => Golden.Run("cc_animals", "tick", RunB, Tol.Exact);

        // ------------------------------------------------------------ B3 (P4-CC-09)

        [Test]
        public void Shove() => Golden.Run("cc_animals", "shove", RunB, Tol.Exact);
    }
}
