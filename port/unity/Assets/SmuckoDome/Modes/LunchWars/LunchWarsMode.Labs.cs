using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Entities;
using UnityEngine;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.LunchWars
{
    /// <summary>
    /// lunch_wars.gd 4735-6150 + 6801-6890, the labs (P4-LW-41..46): the set-up switches are Core's (LabSetup); the
    /// scripted ticks are here, run first in each server tick (LunchRules.LabTick). Ported: lunch / lunch_bots /
    /// lunch_6v6 (_lab_match), lunch_lane, lunch_endgame, lunch_siege, lunch_pick, lunch_heist, lunch_repair, lunch_tower,
    /// lunch_sends, lunch_steal, lunch_ping, lunch_walkie, lunch_pot (its pad checks report "no ui" until LW-36). The report is LabM (Godot lab_m); LabDone ends the test's loop.
    /// Not here: lunch_combat / lunch_jungle (rule-only, covered by the Core goldens), lunch_feel / lunch_sound
    /// (client fx and sounds: LW-32 / 39) and lunch_net (the wire: LW-31).
    /// </summary>
    public sealed partial class LunchWarsMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone => R.LabDone;
        int _labPhase;
        double _labClk;
        readonly GdDict<string, object?> _labX = new GdDict<string, object?>();

        static readonly string[] Ported = { "lunch", "lunch_bots", "lunch_6v6", "lunch_lane", "lunch_endgame", "lunch_siege", "lunch_pick", "lunch_heist",
            "lunch_repair", "lunch_tower", "lunch_sends", "lunch_steal", "lunch_ping", "lunch_walkie", "lunch_pot" };

        void LabStart() { }

        void LabReport()
        {
            R.LabDone = true;
            Debug.Log(GdFormat.F("LAB %s %s", Lab, GdJson.Stringify(LabM)));
        }

        IPlayer? Host => Game.PlayersByPeer.TryGetValue(1, out var p) && p != null && p.Valid ? p : null;
        bool B(string k) => LabM.TryGetValue(k, out var v) && v is bool b && b;
        static double Snap(double v, double s) => Math.Round(v / s) * s;
        static List<object?> L2(long a, long b) => new List<object?> { a, b };

        /// <summary>lunch_wars.gd 4768-4816 _lab_tick.</summary>
        void LabTick(double dt)
        {
            if (R.LabDone || Lab == "lunch_settings")
                return;
            _labClk += dt;
            var host = Host;
            switch (Lab)
            {
                case "lunch": case "lunch_bots": case "lunch_6v6": LabMatch(); break;
                case "lunch_lane": LabLane(); break;
                case "lunch_endgame": LabEndgame(); break;
                case "lunch_siege": LabSiege(); break;
                case "lunch_pick": if (host != null) LabPick(host); break;
                case "lunch_heist": if (host != null) LabHeist(host, dt); break;
                case "lunch_repair": if (host != null) LabRepair(host); break;
                case "lunch_tower": if (host != null) LabTower(host); break;
                case "lunch_sends": if (host != null) LabSends(host); break;
                case "lunch_steal": if (host != null) LabSteal(host, dt); break;
                case "lunch_ping": if (host != null) LabPing(dt); break;
                case "lunch_walkie": LabWalkie(dt); break;
                case "lunch_pot": if (host != null) LabItems(host); break;
                default:
                    LabM["ok"] = false;
                    LabM["why"] = Array.IndexOf(Ported, Lab) < 0 ? "lunch lab not ported to Unity" : "unknown lunch lab";
                    LabReport();
                    break;
            }
        }

        void SetInput(int pid, Vec2 m, Vec3 a, Buttons b)
        {
            var f = InputFrame.Of(m, b);
            f.Aim = a;
            Game.Inputs[pid] = f;
        }

        static Vec3 Flat(Vec3 v)
        {
            var o = new Vec3(v.X, 0, v.Z);
            return o.Length() > 1e-5f ? Vec3.Normalize(o) : Vec3.Zero;
        }

        static Vec2 Flat2(Vec3 v)
        {
            var o = new Vec2(v.X, v.Z);
            return o.Length() > 1e-5f ? Vec2.Normalize(o) : Vec2.Zero;
        }

        /// <summary>lunch_wars.gd 4818-4822 _lab_break_lane.</summary>
        void LabBreakLane(int t, int lane)
        {
            for (int i = 0; i < 4; i++)
                if (LunchRules.TOWERS[i].Lane == lane && R.Towers[t][i] != null)
                {
                    Game.Despawn(R.Towers[t][i]!.Eid);
                    R.Towers[t][i] = null;
                }
        }

        /// <summary>lunch_wars.gd 4825-4836 _lab_give_hero.</summary>
        void LabGiveHero(int pid, string id, int lv = 1)
        {
            var d = R.Heroes!.Kid(pid);
            d.Hero = -1;
            R.Heroes.SetHero(pid, LunchHeroes.HeroIdx(id));
            d.Lv = lv;
            d.Xp = LunchHeroes.XP_TOTAL[lv - 1];
            d.Ranks = new int[4];
            d.Ready = new double[4];
            d.En = R.Heroes.MaxEnergy(pid);
            R.KidHp[pid] = R.MaxHp(pid);
        }

        LwBody? Ent(int eid) => Game.Entities.TryGetValue(eid, out var e) && e.Valid ? Body(e) : null;

        // ------------------------------------------------------------------ whole matches

        /// <summary>lunch_wars.gd 5142-5178 _lab_match.</summary>
        void LabMatch()
        {
            if (R.TimeLeft > 0.0 && R.Winner < 0)
                return;
            LabM["t"] = (long)R.Clock;
            LabM["winner"] = (long)R.Winner;
            LabM["walls"] = L2(R.PiecesUp(0), R.PiecesUp(1));
            LabM["towers"] = L2(R.TowersUp(0), R.TowersUp(1));
            LabM["kos"] = L2(R.TeamKos[0], R.TeamKos[1]);
            LabM["made"] = new List<object?> { (long)R.ToysMade[0], (long)R.ToysMade[1], (long)R.ToysMade[2] };
            LabM["peak"] = L2(R.PeakToys[0], R.PeakToys[1]);
            LabM["first_tower"] = (long)R.FirstTowerT;
            LabM["first_broken"] = (long)R.FirstBrokenT;
            LabM["first_steal"] = (long)R.FirstStealT;
            var (casts, learned, attacks, levels) = R.Heroes!.Summary();
            LabM["heroes"] = new GdDict<string, object?> { ["casts"] = casts, ["learned"] = learned, ["attacks"] = attacks, ["levels"] = new List<object?>(levels.ConvertAll(x => (object?)x)) };
            var gold = new List<object?>();
            long items = 0;
            int picked = 0;
            for (int t = 0; t < 2; t++)
                foreach (var s in R.Slots[t])
                {
                    gold.Add((long)s.Wallet + (long)R.Spent.Get(s.Pid, 0.0));
                    items += LunchItems.Count(R.Heroes.Kid(s.Pid).Items);
                    if (R.HeroOfPid(s.Pid) >= 0)
                        picked += 1;
                }
            LabM["gold_per_kid"] = gold;
            LabM["items"] = items;
            long sends = 0;
            foreach (var kv in R.SentN)
                sends += kv.Value;
            LabM["sends"] = sends;
            LabM["pushes"] = L2(R.Push[0]?.Pushes ?? 0, R.Push[1]?.Pushes ?? 0);
            LabM["broken"] = L2(R.ToysBroken[0], R.ToysBroken[1]);
            LabM["ok"] = picked == R.Slots[0].Count + R.Slots[1].Count && casts > 0 && attacks > 0 && R.ToysBroken[0] + R.ToysBroken[1] > 0;
            LabHeroStats();
            if (Environment.GetEnvironmentVariable("LW_FULL") != null)
                LabM["ok"] = B("ok") && R.Winner >= 0;
            LabReport();
        }

        /// <summary>lunch_wars.gd 5183-5206 _lab_hero_stats.</summary>
        void LabHeroStats()
        {
            var sides = new List<object?> { new List<object?>(), new List<object?>() };
            var builds = new GdDict<string, object?>();
            var kda = new GdDict<string, object?>();
            for (int t = 0; t < 2; t++)
                foreach (var sl in R.Slots[t])
                {
                    string id = R.Heroes!.HeroOf(sl.Pid).Id;
                    ((List<object?>)sides[t]!).Add(id);
                    var its = new List<object?>();
                    foreach (var it in R.Heroes.Kid(sl.Pid).Items)
                        if (it != null)
                            its.Add(it.K);
                    builds[t + ":" + id] = its;
                    var kd = R.Heroes.Kid(sl.Pid);
                    kda[t + ":" + id] = new List<object?> { (long)kd.Kills, (long)kd.Deaths, (long)kd.Assists };
                }
            LabM["sides"] = sides;
            LabM["builds"] = builds;
            LabM["kda"] = kda;
            LabM["bell_winner"] = (long)R.BellWinner();
            LabM["steals"] = L2(R.StealTries[0], R.StealTries[1]);
            LabM["walkies"] = L2(R.Walkies[0], R.Walkies[1]);
            LabM["trucks"] = L2(R.TruckN[0], R.TruckN[1]);
            LabM["thief"] = R.ThiefPid != 0 ? R.PnameOf(R.ThiefPid) : "";
        }

        /// <summary>lunch_wars.gd 5211-5245 _lab_lane: the pace at 4:00 (levels and gold).</summary>
        void LabLane()
        {
            if (R.Clock < 240.0)
                return;
            var lvs = new List<long>();
            var gold = new List<long>();
            for (int t = 0; t < 2; t++)
                foreach (var s in R.Slots[t])
                {
                    lvs.Add(R.Heroes!.Kid(s.Pid).Lv);
                    gold.Add((long)s.Wallet + (long)R.Spent.Get(s.Pid, 0.0));
                }
            LabM["lv_4min"] = new List<object?>(lvs.ConvertAll(x => (object?)x));
            LabM["gold_4min"] = new List<object?>(gold.ConvertAll(x => (object?)x));
            long lo = 99, hi = 0, g = 0;
            foreach (var v in lvs)
            {
                lo = Math.Min(lo, v);
                hi = Math.Max(hi, v);
            }
            foreach (var v in gold)
                g += v;
            long avg = g / Math.Max(1, gold.Count);
            LabM["avg_gold"] = avg;
            LabM["ok"] = hi >= 4 && hi <= 7 && lo >= 2 && avg >= 250 && avg <= 700;
            LabM["first_tower"] = (long)R.FirstTowerT;
            LabM["towers"] = L2(R.TowersUp(0), R.TowersUp(1));
            LabM["kos"] = L2(R.TeamKos[0], R.TeamKos[1]);
            LabM["t"] = (long)R.Clock;
            LabHeroStats();
            LabReport();
        }

        /// <summary>lunch_wars.gd 5299-5330 _lab_endgame: bots at 10:00, level 10, $1500, BLUE's BACK ALLEY broken.</summary>
        void LabEndgame()
        {
            switch (_labPhase)
            {
                case 0:
                    if (_labClk > 1.0)
                    {
                        R.Clock = 600.0;
                        R.TimeLeft = LunchRules.MATCH_TIME - R.Clock;
                        R.Waves = (int)((R.Clock - LunchRules.FIRST_WAVE) / LunchRules.WAVE_EVERY);
                        R.WaveAt = LunchRules.FIRST_WAVE + R.Waves * LunchRules.WAVE_EVERY;
                        R.OpenGates();
                        for (int t = 0; t < 2; t++)
                            foreach (var sl in R.Slots[t])
                            {
                                if (R.HeroOfPid(sl.Pid) < 0)
                                    R.PickHero(t, sl.Pid, R.BotHero(t));
                                R.Heroes!.GiveXp(sl.Pid, LunchHeroes.XP_TOTAL[9] + 10.0);
                                sl.Wallet = 1500.0;
                            }
                        LabBreakLane(1, 1);
                        R.FirstBrokenT = R.Clock;
                        _labPhase = 1;
                    }
                    break;
                case 1:
                    if (R.Winner >= 0 || R.TimeLeft <= 0.0)
                    {
                        LabM["winner"] = (long)R.Winner;
                        LabM["steal_t"] = R.Winner >= 0 ? (long)R.Clock : -1L;
                        LabM["tries"] = L2(R.StealTries[0], R.StealTries[1]);
                        LabM["towers"] = L2(R.TowersUp(0), R.TowersUp(1));
                        LabM["walls"] = L2(R.PiecesUp(0), R.PiecesUp(1));
                        LabM["kos"] = L2(R.TeamKos[0], R.TeamKos[1]);
                        LabM["ok"] = R.Winner >= 0;
                        LabReport();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ the world

        /// <summary>lunch_wars.gd 5333-5359 _lab_siege: the first waves' make-up, they meet and fight, tanks on the 3rd.</summary>
        void LabSiege()
        {
            if (!LabM.Has("wave1") && R.Waves >= 1)
            {
                var n = new long[2, 2];
                foreach (var kv in R.Toys)
                    n[kv.Value.T, kv.Value.Lane] += 1;
                LabM["wave1"] = new List<object?> { L2(n[0, 0], n[0, 1]), L2(n[1, 0], n[1, 1]) };
                _labX["w1"] = n;
            }
            if (R.Clock > LunchRules.FIRST_WAVE + 40.0 && !LabM.Has("broken_by_40s"))
                LabM["broken_by_40s"] = (long)(R.ToysBroken[0] + R.ToysBroken[1]);
            if (R.Waves >= 3 && R.Clock > LunchRules.FIRST_WAVE + LunchRules.WAVE_EVERY * 2 + 1.0)
            {
                long tanks = 0;
                foreach (var kv in R.Toys)
                    if (kv.Value.U.Name == "Brick Tank")
                        tanks += 1;
                LabM["tanks"] = tanks;
                LabM["supply"] = new List<object?> { (long)R.Supply[0], (long)R.Supply[1], (long)R.Supply[2] };
                var w1 = (long[,])_labX["w1"]!;
                LabM["ok"] = w1[1, 0] == 5 && w1[1, 1] == 5 && w1[0, 0] >= 5 && w1[0, 1] == 5 && (long)LabM["broken_by_40s"]! >= 2 && tanks >= 2;
                LabReport();
            }
        }

        /// <summary>lunch_wars.gd 5362-5424 _lab_pick: HERO LOCKERS through the real button path.</summary>
        void LabPick(IPlayer host)
        {
            int kev = LunchHeroes.HeroIdx("kev"), bri = LunchHeroes.HeroIdx("bri");
            switch (_labPhase)
            {
                case 0:
                    if (R.Clock > 0.5)
                    {
                        for (int t = 0; t < 2; t++)
                            foreach (var s in R.Slots[t])
                                if (s.Pid != 1)
                                {
                                    R.Heroes!.Kid(s.Pid).Hero = -1;
                                    s.Brain.PickAt = 1e9;
                                }
                        R.Heroes!.SetHero(R.Slots[0][1].Pid, bri);
                        R.Heroes.SetHero(R.Slots[1][0].Pid, kev);
                        Respawn(host, WorldBtns.SpotFor("m|pick.0." + bri, 1.0));
                        _labPhase = 1;
                        _labClk = 0.0;
                    }
                    break;
                case 1:
                    if (_labClk > 0.4)
                    {
                        LabM["teammate_refused"] = WorldBtns.Press(1, "m", "pick.0." + bri);
                        Respawn(host, WorldBtns.SpotFor("m|pick.0." + kev, 1.0));
                        _labPhase = 2;
                        _labClk = 0.0;
                    }
                    break;
                case 2:
                    if (_labClk > 0.4)
                    {
                        LabM["enemy_same_ok"] = WorldBtns.Press(1, "m", "pick.0." + kev);
                        LabM["hero"] = R.HeroOfPid(1) >= 0 ? LunchHeroes.HEROES[R.HeroOfPid(1)].Id : "none";
                        LabM["again"] = WorldBtns.Press(1, "m", "random.0");
                        int bot2 = R.Slots[0][0].Pid;
                        if (Game.PlayersByPeer.TryGetValue(bot2, out var bp) && bp != null)
                            Respawn(bp, WorldBtns.SpotFor("m|random.0", 1.0));
                        _labX["bot2"] = bot2;
                        _labX["bw0"] = R.SlotOf(bot2)!.Wallet;
                        _labPhase = 3;
                        _labClk = 0.0;
                    }
                    break;
                case 3:
                    if (_labClk > 0.4)
                    {
                        int bot2 = (int)_labX["bot2"]!;
                        LabM["random_press"] = WorldBtns.Press(bot2, "m", "random.0");
                        LabM["random_bonus"] = (long)(R.SlotOf(bot2)!.Wallet - (double)_labX["bw0"]!);
                        LabM["random_hero"] = (long)R.HeroOfPid(bot2);
                        _labPhase = 4;
                    }
                    break;
                case 4:
                    if (R.Clock > LunchRules.PICK_TIME + 0.5)
                    {
                        bool all = true;
                        for (int t = 0; t < 2; t++)
                            foreach (var s in R.Slots[t])
                                if (R.HeroOfPid(s.Pid) < 0)
                                    all = false;
                        LabM["all_picked"] = all;
                        LabM["gates_open"] = R.GatesOpen && R.Gates.Count == 0;
                        LabM["late_pick"] = WorldBtns.Press(1, "m", "random.0");
                        LabM["ok"] = (string)LabM["teammate_refused"]! == "disabled" && (string)LabM["enemy_same_ok"]! == "" && (string)LabM["hero"]! == "kev"
                            && (string)LabM["again"]! != "" && (string)LabM["random_press"]! == "" && (long)LabM["random_bonus"]! == (long)LunchRules.RANDOM_BONUS
                            && (long)LabM["random_hero"]! >= 0 && all && B("gates_open");
                        LabReport();
                    }
                    break;
            }
        }

        /// <summary>lunch_wars.gd 5427-5470 _lab_heist: rip BLUE's door off, grab BLUE's lunch, carry it home.</summary>
        void LabHeist(IPlayer host, double dt)
        {
            var ln = R.Lunch[1]!;
            switch (_labPhase)
            {
                case 0:
                    if (_labClk > 0.5)
                    {
                        R.OpenGates();
                        LabBreakLane(1, 0);
                        for (int i = 0; i < R.Pieces[1].Count; i++)
                            if (R.Pieces[1][i].Door)
                                R.DamagePiece(1, i, 99999.0, 0);
                        Respawn(host, At(1, LunchRules.HOME + V2(-0.9, 0), 1.0));
                        ((PlayerBody)host).Facing = V(1, 0, 0);
                        _labPhase = 1;
                        _labClk = 0.0;
                    }
                    break;
                case 1:
                {
                    var to = ln.Position - host.Position;
                    SetInput(1, Vec2.Zero, Flat(to), Buttons.Grab);
                    if (host.GrabTarget != null && host.GrabTarget.Eid == ln.Eid)
                    {
                        LabM["grabbed"] = true;
                        _labPhase = 2;
                        _labClk = 0.0;
                    }
                    else if (_labClk > 3.0)
                    {
                        LabM["grabbed"] = false;
                        LabM["ok"] = false;
                        LabReport();
                    }
                    break;
                }
                case 2:
                {
                    var goal = LunchRules.BotRoute(host.Position, At(0, LunchRules.TABLE));
                    if (host.Position.X > LunchRules.HOME.X - LunchRules.CLUB - 0.5)
                        goal = At(1, V2(LunchRules.HOME.X - LunchRules.CLUB - 2.0, 0));
                    var to2 = goal - host.Position;
                    SetInput(1, Flat2(to2), Flat(to2), Buttons.Grab);
                    if (_labClk > 8.0 && _labClk < 8.0 + dt * 1.5)
                    {
                        LabM["carry_speed"] = Snap(new Vec2(host.Velocity.X, host.Velocity.Z).Length(), 0.01);
                        LabM["no_cast"] = R.Heroes!.Cast(Body(host), 0) == "busy" || R.HeroOfPid(1) < 0;
                    }
                    if (R.Winner >= 0 || _labClk > 70.0)
                    {
                        LabM["winner"] = (long)R.Winner;
                        LabM["thief"] = (long)R.ThiefPid;
                        LabM["carry_time"] = Snap(_labClk, 0.01);
                        LabM["alarm"] = (long)R.StealTries[0];
                        LabM["ok"] = R.Winner == 0 && R.ThiefPid == 1 && R.StealTries[0] >= 1;
                        LabReport();
                    }
                    break;
                }
            }
        }

        /// <summary>lunch_wars.gd 5473-5529 _lab_repair: walls locked until a lane breaks; a knocked-off wall carried back
        /// snaps in at 50%.</summary>
        void LabRepair(IPlayer host)
        {
            switch (_labPhase)
            {
                case 0:
                    if (_labClk > 0.5)
                    {
                        R.DamagePiece(0, 6, 99999.0, 1);
                        LabM["locked"] = R.Pieces[0][6].On;
                        LabBreakLane(0, 1);
                        R.DamagePiece(0, 6, 99999.0, 1);
                        _labPhase = 1;
                        _labClk = 0.0;
                    }
                    break;
                case 1:
                    if (_labClk > 2.0)
                    {
                        var e = Game.Entities[R.Pieces[0][6].Eid];
                        _labX["piece"] = e;
                        LabM["fell_dist"] = Snap(Vec3.Distance(e.Position, R.Pieces[0][6].Pos), 0.01);
                        Respawn(host, e.Position + Vec3.Normalize(e.Position - At(0, LunchRules.HOME, 1.0)) * 1.2f + Vec3.UnitY * 0.2f);
                        _labPhase = 2;
                        _labClk = 0.0;
                    }
                    break;
                case 2:
                {
                    var e = (IEntity)_labX["piece"]!;
                    if (!e.Valid)
                    {
                        _labPhase = 4;
                        return;
                    }
                    SetInput(1, Vec2.Zero, Flat(e.Position - host.Position), Buttons.Grab);
                    if (host.GrabTarget != null && host.GrabTarget.Eid == e.Eid)
                    {
                        _labPhase = 3;
                        _labClk = 0.0;
                    }
                    else if (_labClk > 3.0)
                    {
                        LabM["grabbed"] = false;
                        LabM["ok"] = false;
                        LabReport();
                    }
                    break;
                }
                case 3:
                {
                    var gap = R.Pieces[0][6].Pos;
                    var outv = gap - At(0, LunchRules.HOME, 1.1);
                    outv.Y = 0f;
                    var goal = gap + Vec3.Normalize(outv) * 0.9f;
                    var to2 = goal - host.Position;
                    SetInput(1, Flat2(to2) * (to2.Length() > 0.4f ? 1f : 0f), -Vec3.Normalize(outv), Buttons.Grab);
                    if (R.PiecesUp(0) == R.Pieces[0].Count)
                        _labPhase = 4;
                    else if (_labClk > 15.0)
                    {
                        LabM["snapped"] = false;
                        LabM["ok"] = false;
                        LabReport();
                    }
                    break;
                }
                case 4:
                    LabM["snapped"] = R.PiecesUp(0) == R.Pieces[0].Count;
                    LabM["repairs"] = R.Repairs.Get(1, 0L);
                    LabM["hp"] = Snap(R.Pieces[0][6].Hp / R.Pieces[0][6].Max, 0.01);
                    LabM["ok"] = B("locked") && B("snapped") && Math.Abs((double)LabM["hp"]! - 0.5) < 1e-6;
                    LabReport();
                    break;
            }
        }

        /// <summary>lunch_wars.gd 5532-5601 _lab_tower: target order, fortify / open / backdoor damage, the lock order.</summary>
        void LabTower(IPlayer host)
        {
            var tw = R.Towers[1][0];
            var tb = tw != null ? Ent(tw.Eid) : null;
            switch (_labPhase)
            {
                case 0:
                    if (_labClk > 0.5)
                    {
                        LabGiveHero(1, "kev", 5);
                        int victim = R.Slots[1][0].Pid;
                        LabGiveHero(victim, "bri", 5);
                        _labX["victim"] = victim;
                        var at = tb!.Position;
                        int rid = R.SpawnToy(0, 2, LunchRules.WAVE_ROBOT, at + V(-2.0, 0, -1.5), 0, 0);
                        R.Toys[rid].StunUntil = R.Clock + 999.0;
                        R.Toys[rid].Hp = 9999.0;
                        R.Toys[rid].Max = 9999.0;
                        _labX["robot"] = rid;
                        Respawn(host, at + V(-5.0, 1.0, -2.5));
                        if (Game.PlayersByPeer.TryGetValue(victim, out var vp) && vp != null)
                            Respawn(vp, at + V(-4.2, 1.0, -2.5));
                        R.KidHp[1] = 999.0;
                        _labPhase = 1;
                        _labClk = 0.0;
                    }
                    break;
                case 1:
                    if (_labClk > 2.6)
                    {
                        LabM["shoots_toy_first"] = tw!.Tgt != null && tw.Tgt.IsToy;
                        var vp = Game.PlayersByPeer[(int)_labX["victim"]!];
                        R.HitKid(Body(vp), 5.0, 0, 1);
                        _labPhase = 2;
                        _labClk = 0.0;
                    }
                    break;
                case 2:
                    if (_labClk > 1.1)
                    {
                        LabM["switched_to_kid"] = tw!.Tgt != null && tw.Tgt.IsPlayer && tw.Tgt.PeerId == 1;
                        LabM["host_hit"] = R.KidHp.Get(1, 0.0) < 999.0;
                        double hp0 = tw.Hp;
                        R.DamageTower(tb!, 100.0, 0, 1);
                        LabM["fortified_dmg"] = Snap(hp0 - tw.Hp, 0.1);
                        R.Clock = LunchRules.FORTIFY_UNTIL + 1.0;
                        hp0 = tw.Hp;
                        R.DamageTower(tb!, 100.0, 0, 1);
                        LabM["open_dmg"] = Snap(hp0 - tw.Hp, 0.1);
                        R.KillToy((int)_labX["robot"]!, -1, 0, false);
                        hp0 = tw.Hp;
                        R.DamageTower(tb!, 100.0, 0, 1);
                        LabM["backdoor_dmg"] = Snap(hp0 - tw.Hp, 0.1);
                        var inner = R.Towers[1][1]!;
                        var ib = Ent(inner.Eid)!;
                        double ih0 = inner.Hp;
                        R.DamageTower(ib, 500.0, 0, 1);
                        LabM["inner_locked"] = Math.Abs(inner.Hp - ih0) < 1e-9;
                        double ph0 = R.Pieces[1][1].Hp;
                        R.DamagePiece(1, 1, 300.0, 0, 1);
                        LabM["walls_locked"] = Math.Abs(R.Pieces[1][1].Hp - ph0) < 1e-9;
                        R.DamageTower(tb!, 99999.0, 0, 1);
                        LabM["outer_down"] = R.Towers[1][0] == null;
                        R.DamageTower(ib, 500.0, 0, 1);
                        LabM["inner_open"] = inner.Hp < ih0;
                        R.DamageTower(ib, 99999.0, 0, 1);
                        LabM["lane_broken"] = R.LaneBroken(1, 0);
                        R.DamagePiece(1, 1, 300.0, 0, 1);
                        LabM["walls_open"] = R.Pieces[1][1].Hp < ph0;
                        LabM["ok"] = B("shoots_toy_first") && B("switched_to_kid") && Math.Abs((double)LabM["fortified_dmg"]! - 50.0) < 1e-6
                            && Math.Abs((double)LabM["open_dmg"]! - 100.0) < 1e-6 && Math.Abs((double)LabM["backdoor_dmg"]! - 25.0) < 1e-6
                            && B("inner_locked") && B("walls_locked") && B("outer_down") && B("inner_open") && B("lane_broken") && B("walls_open");
                        LabReport();
                    }
                    break;
            }
        }

        /// <summary>lunch_wars.gd 5605-5651 _lab_sends: SENDS through the chest buttons.</summary>
        void LabSends(IPlayer host)
        {
            var s = R.SlotOf(1)!;
            switch (_labPhase)
            {
                case 0:
                    if (R.Clock > 0.5)
                    {
                        LabGiveHero(1, "bea", 1);
                        Respawn(host, WorldBtns.SpotFor("m|send.0.1.0", 1.0));
                        _labPhase = 1;
                        _labClk = 0.0;
                    }
                    break;
                case 1:
                    if (_labClk > 0.4)
                    {
                        LabM["before_unlock"] = WorldBtns.Press(1, "m", "send.0.1.0");
                        R.Clock = Math.Max(R.Clock, LunchRules.PICK_TIME + 1.0);
                        s.Wallet = 20.0;
                        LabM["too_poor"] = WorldBtns.Press(1, "m", "send.0.1.0");
                        s.Wallet = 200.0;
                        double inc0 = R.Income(s);
                        LabM["press"] = WorldBtns.Press(1, "m", "send.0.1.0");
                        LabM["rate"] = WorldBtns.Press(1, "m", "send.0.1.0");
                        LabM["queued"] = (long)R.ChestQ[0][1].Count;
                        LabM["planes_locked"] = WorldBtns.Press(1, "m", "send.0.1.2");
                        LabM["income_up"] = R.Income(s) - inc0;
                        LabM["wallet"] = (long)s.Wallet;
                        R.WaveAt = R.Clock + 1.0;
                        _labPhase = 2;
                        _labClk = 0.0;
                    }
                    break;
                case 2:
                    if (_labClk > 1.5)
                    {
                        long pups = 0, wrong = 0;
                        foreach (var kv in R.Toys)
                        {
                            var o = kv.Value;
                            if (!o.Sent)
                                continue;
                            if (o.T == 0 && o.Lane == 1 && o.Owner == 1)
                                pups += 1;
                            else
                                wrong += 1;
                        }
                        LabM["sent_spawned"] = pups;
                        LabM["wrong"] = wrong;
                        LabM["queue_after"] = (long)R.ChestQ[0][1].Count;
                        LabM["ok"] = (string)LabM["before_unlock"]! == "disabled" && (string)LabM["too_poor"]! == "disabled" && (string)LabM["press"]! == ""
                            && (string)LabM["rate"]! == "disabled" && (long)LabM["queued"]! == 4 && (string)LabM["planes_locked"]! == "disabled"
                            && Math.Abs((double)LabM["income_up"]! - 1.0) < 1e-6 && (long)LabM["wallet"]! == 165 && pups == 4 && wrong == 0 && (long)LabM["queue_after"]! == 0;
                        LabReport();
                    }
                    break;
            }
        }

        /// <summary>lunch_wars.gd 6039-6082 _lab_steal: the host as a bot thief through a broken base.</summary>
        void LabSteal(IPlayer host, double dt)
        {
            var s = R.SlotOf(1);
            if (s == null)
                return;
            switch (_labPhase)
            {
                case 0:
                    if (_labClk > 0.5)
                    {
                        LabGiveHero(1, "kev", 6);
                        R.OpenGates();
                        LabBreakLane(1, 0);
                        LabBreakLane(1, 1);
                        Game.Despawn(R.Towers[1][4]!.Eid);
                        R.Towers[1][4] = null;
                        for (int i = 0; i < 3; i++)
                            R.DamagePiece(1, i, 99999.0, 0);
                        _labPhase = 5;
                    }
                    break;
                case 5:
                    if (_labClk > 3.0)
                    {
                        R.Clock = Math.Max(R.Clock, LunchRules.STEAL_AT + 1.0);
                        Respawn(host, At(1, V2(41.6, 4.6), 1.0));
                        foreach (var sl in R.Slots[1])
                            R.NapUntil[sl.Pid] = R.Clock + 300.0;
                        R.Push[0] = null;
                        R.PushTick(0);
                        R.Push[0]!.On = true;
                        R.Push[0]!.Until = R.Clock + 999.0;
                        R.Push[0]!.Start = R.Clock;
                        _labPhase = 1;
                        _labClk = 0.0;
                    }
                    break;
                case 1:
                    R.PushTick(0);
                    R.Bot(0, s, dt);
                    if (R.LunchState[1] == 1 && !LabM.Has("grab_t"))
                        LabM["grab_t"] = Snap(_labClk, 0.1);
                    if (R.Winner >= 0 || _labClk > 170.0)
                    {
                        LabM["winner"] = (long)R.Winner;
                        LabM["t"] = Snap(_labClk, 0.1);
                        LabM["ok"] = R.Winner == 0 && LabM.Has("grab_t");
                        LabReport();
                    }
                    break;
            }
        }

        /// <summary>lunch_wars.gd 6085-6144 _lab_ping: GO on BLUE's outer tower, 2 RED bots answer and walk there.</summary>
        void LabPing(double dt)
        {
            switch (_labPhase)
            {
                case 0:
                    if (_labClk > 0.5)
                    {
                        var ids = new[] { "kev", "bri", "sadie" };
                        for (int t = 0; t < 2; t++)
                            for (int i = 0; i < R.Slots[t].Count; i++)
                                LabGiveHero(R.Slots[t][i].Pid, ids[i % 3], 6);
                        R.OpenGates();
                        R.Clock = Math.Max(R.Clock, LunchRules.PICK_TIME + 1.0);
                        _labPhase = 1;
                    }
                    break;
                case 1:
                    if (_labClk > 1.5)
                    {
                        var b0 = Game.Entities[R.Towers[1][0]!.Eid];
                        LabM["go"] = R.Ping(1, b0.Position + V(1.0, 0, 0.5));
                        long ans = 0, enemy = 0;
                        double d0 = 0.0;
                        foreach (var sl in R.Slots[0])
                            if (sl.Pid != 1 && sl.Brain.HasPing && sl.Brain.Ping != null)
                            {
                                ans += 1;
                                d0 += Vec3.Distance(Game.PlayersByPeer[sl.Pid].Position, b0.Position);
                            }
                        foreach (var sl in R.Slots[1])
                            if (sl.Brain.HasPing && sl.Brain.Ping != null)
                                enemy += 1;
                        LabM["answered"] = ans;
                        LabM["d0"] = Snap(d0, 0.1);
                        LabM["enemy_answered"] = enemy;
                        _labPhase = 2;
                        _labClk = 0.0;
                    }
                    break;
                case 2:
                    foreach (var sl in R.Slots[0])
                        if (sl.Pid != 1)
                            R.Bot(0, sl, dt);
                    if (_labClk > 12.0)
                    {
                        var b0 = Game.Entities[R.Towers[1][0]!.Eid];
                        double d1 = 0.0;
                        foreach (var sl in R.Slots[0])
                            if (sl.Pid != 1)
                                d1 += Vec3.Distance(Game.PlayersByPeer[sl.Pid].Position, b0.Position);
                        LabM["d1"] = Snap(d1, 0.1);
                        long omw = 0;
                        foreach (var ps in R.PingsSent)
                            if (ps.Kind == "omw" && ps.T == 0)
                                omw += 1;
                        LabM["omw"] = omw;
                        R.PingLog.Clear();
                        var inner = Game.Entities[R.Towers[0][1]!.Eid];
                        LabM["defend"] = R.Ping(1, inner.Position);
                        LabM["here"] = R.Ping(1, V(0, 0, -9.5));
                        LabM["third"] = R.Ping(1, V(-5, 0, -9.5));
                        LabM["rate"] = R.Ping(1, V(-6, 0, -9.5));
                        LabM["ok"] = (string)LabM["go"]! == "go" && (long)LabM["answered"]! == 2 && (long)LabM["enemy_answered"]! == 0
                            && (double)LabM["d1"]! < (double)LabM["d0"]! - 10.0 && omw == 1 && (string)LabM["defend"]! == "defend"
                            && (string)LabM["here"]! == "here" && (string)LabM["rate"]! == "rate";
                        LabReport();
                    }
                    break;
            }
        }

        /// <summary>lunch_wars.gd 6147-6183 _lab_walkie: a RED bot with a WALKIE-TALKIE at home jumps to its job.</summary>
        void LabWalkie(double dt)
        {
            switch (_labPhase)
            {
                case 0:
                    if (_labClk > 0.5)
                    {
                        var ids = new[] { "kev", "bri", "bo" };
                        for (int t = 0; t < 2; t++)
                            for (int i = 0; i < R.Slots[t].Count; i++)
                                LabGiveHero(R.Slots[t][i].Pid, ids[i % 3], 8);
                        R.OpenGates();
                        R.Clock = Math.Max(R.Clock, LunchRules.PICK_TIME + 1.0);
                        var sl = R.Slots[0][2];
                        var d = R.Heroes!.Kid(sl.Pid);
                        d.Items[0] = new ItemSlot { K = "walkie", Cd = 0.0 };
                        for (int k = 0; k < 4; k++)
                            R.SpawnToy(0, 2, LunchRules.WAVE_ROBOT, At(0, V2(-8.0 - k * 0.8, 1.0)), 0, 0);
                        Respawn(Game.PlayersByPeer[sl.Pid], At(0, V2(44.0, 8.0), 1.0));
                        sl.Brain = new LunchBrain();
                        sl.Wallet = 0.0;
                        _labPhase = 1;
                        _labClk = 0.0;
                    }
                    break;
                case 1:
                {
                    var sl = R.Slots[0][2];
                    R.Bot(0, sl, dt);
                    var q = Game.PlayersByPeer[sl.Pid];
                    foreach (var kv in R.Toys)
                        kv.Value.B.Velocity = Vec3.Zero;
                    if (sl.Brain.Do == "walkie" && !LabM.Has("walkie_t"))
                    {
                        LabM["walkie_t"] = Snap(_labClk, 0.1);
                        LabM["from_x"] = Snap(q.Position.X * LunchRules.F(0), 0.1);
                    }
                    if (LabM.Has("walkie_t") && !LabM.Has("landed_x") && R.Heroes!.Kid(sl.Pid).Chan == null && _labClk > (double)LabM["walkie_t"]! + 0.5)
                    {
                        LabM["landed_x"] = Snap(q.Position.X * LunchRules.F(0), 0.1);
                        LabM["landed_t"] = Snap(_labClk, 0.1);
                        var it = R.Heroes.Kid(sl.Pid).Items[0];
                        LabM["cd_set"] = it != null && R.Clock < it.Cd;
                    }
                    if (_labClk > 12.0)
                    {
                        LabM["walkies"] = (long)R.Walkies[0];
                        LabM["ok"] = LabM.Has("landed_x") && (double)LabM["from_x"]! < -30.0 && (double)LabM["landed_x"]! > 0.0 && (double)LabM["landed_x"]! < 15.0
                            && (double)LabM["landed_t"]! - (double)LabM["walkie_t"]! >= 2.9 && B("cd_set") && (long)LabM["walkies"]! == 1;
                        LabReport();
                    }
                    break;
                }
            }
        }
        /// <summary>lunch_wars.gd 5654-5711 _lab_items (lunch_pot): the SNACK SHACK through act(): parts, a finished item for its
        /// fee, sell for half, BRACE and its cooldown, 6 slots, home only; the bots' builds (_lab_bot_builds).</summary>
        void LabItems(IPlayer host)
        {
            var s = R.SlotOf(1)!;
            switch (_labPhase)
            {
                case 0:
                    if (R.Clock > 0.5)
                    {
                        LabGiveHero(1, "kev", 3);
                        Respawn(host, At(0, LunchRules.SHOP + V2(0, -1.5), 1.0));
                        _labPhase = 1;
                        _labClk = 0.0;
                    }
                    break;
                case 1:
                    if (_labClk > 0.3)
                    {
                        var h = R.Heroes!;
                        s.Wallet = 100.0;
                        LabM["candy"] = R.Act(1, 4, LunchItems.Idx("candy"));
                        LabM["candy2"] = R.Act(1, 4, LunchItems.Idx("candy"));
                        LabM["dmg_2candy"] = Snap(h.AttackDmg(1) - (22.0 + 2.0 * 2), 0.1);
                        s.Wallet = 70.0;
                        LabM["bat"] = R.Act(1, 4, LunchItems.Idx("bat"));
                        LabM["bat_wallet"] = (long)s.Wallet;
                        LabM["bat_slots"] = (long)LunchItems.Count(h.Kid(1).Items);
                        LabM["dmg_bat"] = Snap(h.AttackDmg(1) - (22.0 + 2.0 * 2), 0.1);
                        s.Wallet = 1000.0;
                        double hp0 = R.MaxHp(1);
                        LabM["pads"] = R.Act(1, 4, LunchItems.Idx("pads"));
                        LabM["pads_hp"] = (long)(R.MaxHp(1) - hp0);
                        foreach (var key in new[] { "skates", "glass", "firstaid", "walkie" })
                            R.Act(1, 4, LunchItems.Idx(key));
                        LabM["seventh"] = R.Act(1, 4, LunchItems.Idx("squirt"));
                        LabM["slots"] = (long)LunchItems.Count(h.Kid(1).Items);
                        double w0 = s.Wallet;
                        LabM["sell"] = R.Act(1, 5, LunchItems.Has(h.Kid(1).Items, "skates"));
                        LabM["sell_back"] = (long)(s.Wallet - w0);
                        int pj = LunchItems.Has(h.Kid(1).Items, "pads");
                        LabM["brace"] = R.Act(1, 2, pj);
                        LabM["brace_again"] = R.Act(1, 2, pj);
                        double hp1 = R.KidHp[1];
                        R.HurtKid(Body(host), 100.0, 1, 0);
                        LabM["braced_dmg"] = Snap(hp1 - R.KidHp[1], 0.1);
                        LabM["bot_builds"] = LabBotBuilds();
                        LabM["pad_sell"] = "no ui";
                        LabM["pad_y"] = "no ui";
                        Respawn(host, V(0, 1.0, 0));
                        _labPhase = 2;
                        _labClk = 0.0;
                    }
                    break;
                case 2:
                    if (_labClk > 0.3)
                    {
                        LabM["away"] = R.Act(1, 4, LunchItems.Idx("bandaids"));
                        bool Str(string k, string v) => LabM[k] as string == v;
                        bool Dbl(string k, double v) => Math.Abs((double)LabM[k]! - v) < 1e-6;
                        LabM["ok"] = Str("candy", "") && Str("candy2", "") && Dbl("dmg_2candy", 16.0) && Str("bat", "") && (long)LabM["bat_wallet"]! == 0
                            && (long)LabM["bat_slots"]! == 1 && Dbl("dmg_bat", 22.0) && Str("pads", "") && (long)LabM["pads_hp"]! == 180 && Str("seventh", "slots full")
                            && (long)LabM["slots"]! == 6 && Str("sell", "") && (long)LabM["sell_back"]! == 80 && Str("brace", "") && Str("brace_again", "cooldown")
                            && Math.Abs((double)LabM["braced_dmg"]! - Snap(100.0 * 0.88 * 0.5, 0.1)) < 1e-6 && Str("away", "not home") && Str("bot_builds", "ok");
                        LabReport();
                    }
                    break;
            }
        }

        /// <summary>lunch_wars.gd 5717-5751 _lab_bot_builds: every hero's bot shops step by step to its six finished items.</summary>
        string LabBotBuilds()
        {
            var s = R.SlotOf(1)!;
            foreach (bool fed in new[] { false, true })
                foreach (var id in LunchHeroes.PLAYABLE)
                {
                    LabGiveHero(1, id, 10);
                    var d = R.Heroes!.Kid(1);
                    d.Items = new List<ItemSlot?> { null, null, null, null, null, null };
                    s.Wallet = 150.0;
                    var buys = new List<string>();
                    var fin = new List<string>();
                    for (int stepN = 0; stepN < 200; stepN++)
                    {
                        var st = LunchItems.BotStep(d.Items, id, s.Wallet, fed);
                        if (st.Action == "")
                        {
                            if (LunchItems.BotNext(d.Items, id, fed) == "")
                                break;
                            s.Wallet += 60.0;
                            continue;
                        }
                        string why = st.Action == "sell" ? R.Act(1, 5, st.Slot) : R.Act(1, 4, LunchItems.Idx(st.Key));
                        if (why != "")
                            return id + " " + st.Action + " " + st.Key + ": " + why;
                        if (st.Action == "buy")
                        {
                            buys.Add(st.Key);
                            if (LunchItems.Items[st.Key].Parts.Length > 0)
                                fin.Add(st.Key);
                        }
                    }
                    var have = new List<string>();
                    foreach (var sl in d.Items)
                        if (sl != null)
                            have.Add(sl.K);
                    var plan = LunchItems.BotPlan(id, fed);
                    have.Sort(StringComparer.Ordinal);
                    plan.Sort(StringComparer.Ordinal);
                    if (string.Join(",", have) != string.Join(",", plan))
                        return id + " fed=" + fed + " ends with " + string.Join(",", have);
                    if (!buys.GetRange(0, Math.Min(2, buys.Count)).Contains("sneakers") && !fin.GetRange(0, Math.Min(1, fin.Count)).Contains("walkie"))
                        return id + ": no early boots";
                    if (fed && !fin.GetRange(0, Math.Min(3, fin.Count)).Contains("pads"))
                        return id + ": pads late vs fed";
                }
            return "ok";
        }
    }
}

