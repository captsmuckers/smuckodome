// scripts/modes/kart_race.gd rule parts -> port/core/Kart/KartRace.cs (P4-KART-06), KartItems.cs + KartCup.cs (07),
// KartResults.cs (09), against golden/kart_rules (tools/port_export/kart_rules.gd: the real functions cut into one
// flat script; races, effects and cups replayed here step by step with the same fake karts and recorded events).
// 2026-12-21: the items were redesigned in the port (the hooks). RETIRED: golden/kart_rules/roll.json (the yard-sale odds; the new
// odds: KartItemTests). Still compared, through Old() where only a word changed: everything else.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Modes;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartRulesTests
    {
        sealed class Body : IKartBody
        {
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public Vector3 BasisZ { get; set; } = Vector3.UnitZ;
        }

        /// <summary>The exporter's shims, recording the same way.</summary>
        sealed class Host : IKartRaceHost
        {
            public readonly List<object> Ann = new List<object>(), Snds = new List<object>(), Log = new List<object>(), Fxs = new List<object>();
            public readonly HashSet<int> Roster = new HashSet<int>(), Bots = new HashSet<int>();
            public string Lab => "";
            public void Announce(string text, bool big) => Ann.Add(new List<object> { text, big });
            // (a shield popping is a clang now, where the pool floatie popped)
            public void Snd(string ev, Vector3 pos, double size, double pitch) => Snds.Add(new List<object> { "all", ev == "veh_crash_metal" ? "kart_pop" : ev, V3(pos), size, pitch });
            public void SndTo(int pid, string ev, double vol) => Snds.Add(new List<object> { "to", pid, ev, vol });
            public void SndX(string ev, Vector3 pos, double size, double pitch, int skip) => Snds.Add(new List<object> { "x", ev, V3(pos), size, pitch, skip });
            public void Fx(string kind, Vector3 pos, double size) => Fxs.Add(new List<object> { kind, size });
            public void LogLine(string line) => Log.Add(line);
            public bool IsBot(int pid) => Bots.Contains(pid);
            public bool InRoster(int pid) => Roster.Contains(pid);
            public bool HasBody(int pid) => false;
            public void RecordStats() { }
            public double BotSkill(int pid) => 0.75;
        }

        static double[] V3(Vector3 v) => new double[] { v.X, v.Y, v.Z };
        static double[] V2(Vector2 v) => new double[] { v.X, v.Y };

        static (KartRace Race, Host Host) Fresh(string track, KartCupState? cup = null)
        {
            var h = new Host();
            var race = new KartRace(h, GoldenTracks.Make(track), track) { Cup = cup };
            race.SetTune(KartTune.Old);   // (the golden data is the Godot game's: its boosts, pads, slipstream, bumps)
            return (race, h);
        }

        static KartRacer Racer(KartRace o, Host h, int pid, string name, bool cpu, int idx)
        {
            var r = new KartRacer { Pid = pid, Name = name, Cpu = cpu, Rank = idx, LapT0 = o.RaceT };
            r.Kart = new Body { Position = o.T.GridPos(idx) };
            o.Add(r);
            if (!cpu)
                h.Roster.Add(pid);
            return r;
        }

        static Dictionary<string, object?> SnapR(KartRacer r) => new Dictionary<string, object?>
        {
            ["pid"] = r.Pid, ["laps"] = r.Laps, ["next_cp"] = r.NextCp, ["last_cp"] = r.LastCp, ["s"] = r.S, ["prog"] = r.Prog,
            ["fin"] = r.Fin, ["fin_t"] = r.FinT, ["lap_t0"] = r.LapT0, ["best_lap"] = r.BestLap, ["lap_times"] = new List<double>(r.LapTimes), ["rank"] = r.Rank,
            ["item"] = r.Item, ["spin_t"] = r.SpinT, ["shield_t"] = r.ShieldT, ["jet_t"] = r.JetT, ["slick_t"] = r.SlickT,
            ["fined_t"] = r.SlowT, ["spun"] = r.Spun, ["pies_hit"] = r.Hits, ["draft"] = r.Draft, ["pad_cd"] = r.C.PadT, ["gas_t"] = r.GasT,
            ["boost_t"] = r.C.BoostT, ["boost_pow"] = r.C.BoostPow, ["bog_t"] = r.C.BogT, ["rocket"] = r.Rocket, ["vel"] = V3(r.Kart!.Velocity),
        };

        static Dictionary<string, object?> SnapLap(KartRacer r) => new Dictionary<string, object?>
        {
            ["pid"] = r.Pid, ["laps"] = r.Laps, ["next_cp"] = r.NextCp, ["last_cp"] = r.LastCp, ["s"] = r.S, ["prog"] = r.Prog,
            ["fin"] = r.Fin, ["fin_t"] = r.FinT, ["best_lap"] = r.BestLap, ["lap_times"] = new List<double>(r.LapTimes), ["rank"] = r.Rank,
        };

        static Dictionary<string, object?> Snap(KartRace o, Host h, bool lap = false)
        {
            var rs = new List<object>();
            foreach (var r in o.Racers) rs.Add(lap ? SnapLap(r) : SnapR(r));
            var fo = new List<object>();
            foreach (var r in o.FinOrder) fo.Add(r.Pid);
            var d = new Dictionary<string, object?>
            {
                ["racers"] = rs, ["first_fin_t"] = o.FirstFinT, ["any_fin"] = o.AnyFin, ["fin_order"] = fo,
                ["ann"] = new List<object>(h.Ann), ["snd"] = new List<object>(h.Snds), ["log"] = new List<object>(h.Log),
                ["lab_m"] = new GdDict<string, object?>(o.LabM), ["snd_log"] = new GdDict<string, long>(o.SndLog), ["fx"] = new List<object>(h.Fxs),
            };
            h.Ann.Clear();
            h.Snds.Clear();
            h.Log.Clear();
            h.Fxs.Clear();
            return d;
        }

        /// <summary>The results' words that went with the yard sale, put back for the comparison.</summary>
        static string Old(string s) => s.Replace("Classic hooks", "Classic yard sales").Replace("Hooks", "Yard sales").Replace("Crash test dummy", "Gnome magnet");

        static List<object> Awards(List<Award> a)
        {
            var o = new List<object>();
            foreach (var x in a) o.Add(new List<object> { x.Peer, Old(x.Title), x.Kind });
            return o;
        }

        static Dictionary<string, object?> Hud(KartRace o)
        {
            var hd = o.Hud();
            return new Dictionary<string, object?> { ["title"] = hd.Title, ["timer"] = hd.Timer, ["lines"] = new List<object>(), ["center"] = hd.Center };
        }

        static Dictionary<string, object?> Records(KartRace o)
        {
            var rs = o.RecordsStats();
            Dictionary<string, object?> By<T>(GdDict<int, T> d)
            {
                var x = new Dictionary<string, object?>();
                foreach (var kv in d) x[kv.Key.ToString()] = kv.Value;
                return x;
            }
            return new Dictionary<string, object?>
            {
                ["lap"] = new Dictionary<string, object?> { ["label"] = "Fastest lap", ["fmt"] = "time", ["low"] = true, ["by"] = By(rs.Lap), ["notes"] = By(rs.Notes) },
                ["race"] = new Dictionary<string, object?> { ["label"] = "Best race time", ["fmt"] = "time", ["low"] = true, ["level"] = rs.Level, ["by"] = By(rs.Race) },
            };
        }

        /// <summary>The exporter's _at_s: s metres along the lap, lat to the right.</summary>
        static Vector2 AtS(KartTrack t, double s, double lat)
        {
            int n = t.Wp.Count;
            double ss = GdMath.FPosMod(s, t.LapLen);
            int i = 0;
            while (i < n - 1 && t.Cum[i + 1] <= ss)
                i++;
            Vector2 a = t.Wp[i], b = t.Wp[(i + 1) % n];
            double f = (ss - t.Cum[i]) / Math.Max(t.Cum[i + 1] - t.Cum[i], 0.001);
            var d = (b - a).Normalized();
            return a.Lerp(b, f) + new Vector2(-d.Y, d.X) * (float)lat;
        }

        [Test]
        public void Tables() => Golden.Run("kart_rules", "tables", item =>
        {
            switch (item.Id)
            {
                case "ctl_from":
                {
                    var o = new List<object>();
                    foreach (var x in new[] { -1.0, -0.7071, -0.5, -0.2, 0.0, 0.004, 0.3, 0.7071, 1.0 })
                        foreach (var y in new[] { -1.0, -0.7071, -0.4, 0.0, 0.2, 0.7071, 1.0 })
                            foreach (int b in new[] { 0, 1, 2, 16, 32, 34, 17 })
                                foreach (int pr in new[] { 0, 1, 16 })
                                {
                                    var raw = new Vector2((float)x, (float)y);
                                    var c = KartRace.CtlFrom(raw, b, pr, KartTune.Old);
                                    o.Add(new Dictionary<string, object?>
                                    {
                                        ["raw"] = V2(raw), ["b"] = b, ["pressed"] = pr,
                                        ["out"] = new Dictionary<string, object?> { ["steer"] = c.Steer, ["thr"] = c.Thr, ["drift"] = c.Drift, ["drift_p"] = c.DriftP },
                                    });
                                }
                    return o;
                }
                case "flags":
                {
                    var o = new List<object>();
                    foreach (bool drift in new[] { false, true })
                        foreach (int lvl in new[] { 0, 1, 2, 3 })
                            foreach (double dir in new[] { -1.0, 1.0 })
                                foreach (double bt in new[] { 0.0, 0.4 })
                                    foreach (bool gnd in new[] { false, true })
                                        foreach (double top in new[] { 13.5, 11.0 })
                                        {
                                            var c = new KartBoostState(13.5) { Drift = drift, Lvl = lvl, Dir = dir, BoostT = bt, Gnd = gnd, Top = top };
                                            foreach (bool driven in new[] { false, true })
                                                foreach (bool dr in new[] { false, true })
                                                    o.Add(new Dictionary<string, object?>
                                                    {
                                                        ["in"] = new List<object> { drift, lvl, dir, bt, gnd, top, driven, dr }, ["out"] = KartRace.Flags(c, driven, dr),
                                                    });
                                        }
                    return o;
                }
                case "ord":
                {
                    var o = new List<string>();
                    for (int n = 0; n < 131; n++) o.Add(KartRace.Ord(n));
                    return o;
                }
                default:
                {
                    var o = new List<object>();
                    foreach (var t in new[] { 0.0, 0.04, 0.05, 9.96, 59.94, 59.96, 60.0, 61.25, 125.55, 599.99, 3600.5 })
                        o.Add(new List<object> { t, KartRace.ClockStr(t) });
                    return o;
                }
            }
        });

        [Test]
        public void Race() => Golden.Run("kart_rules", "race", item =>
        {
            string track = item.In.Str("track");
            var (o, h) = Fresh(track);
            o.Laps = item.In.Int("laps");
            var speeds = new Dictionary<int, double>();
            var lanes = new Dictionary<int, double>();
            int idx = 0;
            foreach (var rr in item.In.List("racers"))
            {
                int pid = rr.Int(0);
                Racer(o, h, pid, rr.Str(1), rr[2].GetBoolean(), idx++);
                speeds[pid] = rr.Double(3);
                lanes[pid] = rr.Double(4);
            }
            double dt = item.In.Double("dt");
            var steps = new List<object>();
            for (int tick = 0; tick < item.In.Int("ticks"); tick++)
            {
                o.RaceT += dt;
                o.Clock += dt;
                foreach (var r in o.Racers)
                {
                    if (r.Fin)
                        continue;
                    double s = -6.0 + speeds[r.Pid] * o.RaceT;
                    var pos = AtS(o.T, s, lanes[r.Pid]);
                    ((Body)r.Kart!).Position = new Vector3(pos.X, 0.5f, pos.Y);
                    o.Progress(r, pos);
                }
                o.Rank();
                steps.Add(Snap(o, h, true));
            }
            if (item.In.Bool("timeout"))
                o.TimedOut = true;
            o.Awarded.Clear();
            string res = o.RaceResultsText();
            return new Dictionary<string, object?>
            {
                ["steps"] = steps, ["results"] = Old(res), ["awarded"] = Awards(o.Awarded), ["winner"] = o.WinnerPid, ["hud"] = Hud(o), ["records"] = Records(o),
            };
        }, names: Renamed.Kart);

        [Test]
        public void Effects() => Golden.Run("kart_rules", "effects", item =>
        {
            string id = item.Id;
            if (id == "give_boost")
            {
                var (o, h) = Fresh("court");
                var r = Racer(o, h, 1, "Ann", false, 0);
                var steps = new List<object>();
                foreach (var g in new[] { (1.0, 1.38), (0.5, 1.25), (2.0, 1.1), (0.0, 2.0) })
                {
                    KartRace.GiveBoost(r, g.Item1, g.Item2);
                    steps.Add(SnapR(r));
                }
                r.C.BoostT = 0.0;
                KartRace.GiveBoost(r, 0.3, 1.05);
                steps.Add(SnapR(r));
                return steps;
            }
            if (id.StartsWith("pads "))
            {
                var (o, h) = Fresh(item.In.Str("track"));
                var r = Racer(o, h, 1, "Ann", false, 0);
                var steps = new List<object>();
                var dts = item.In.DoubleList("dts");
                int k = 0;
                foreach (var op in item.In.List("ops"))
                {
                    var pl = op[0];
                    var p = new Vector2((float)pl.Double(0), (float)pl.Double(1));
                    ((Body)r.Kart!).Position = new Vector3(p.X, (float)op.Double(1), p.Y);
                    o.Pads(r, p, dts[k++]);
                    steps.Add(new Dictionary<string, object?> { ["r"] = SnapR(r), ["ev"] = Snap(o, h) });
                }
                return steps;
            }
            if (id == "draft")
            {
                var (o, h) = Fresh("court");
                var a = Racer(o, h, 1, "Ann", false, 0);
                var b = Racer(o, h, 901, "Gary Next Door", true, 1);
                var steps = new List<object>();
                foreach (var op in item.In.List("ops"))
                {
                    var ka = (Body)a.Kart!;
                    var kb = (Body)b.Kart!;
                    ka.Position = new Vector3(0, 0.5f, 0);
                    ka.BasisZ = Vector3.UnitZ;
                    ka.Velocity = new Vector3(0, 0, (float)-op.Double(2));
                    a.C.Gnd = true;
                    kb.Position = new Vector3((float)op.Double(1), 0.5f, (float)-op.Double(0));
                    double yaw = op.Double(3);
                    kb.BasisZ = new Vector3((float)Math.Sin(yaw), 0, (float)Math.Cos(yaw));
                    o.Draft(a, item.In.Double("dt"));
                    steps.Add(new Dictionary<string, object?> { ["r"] = SnapR(a), ["ev"] = Snap(o, h) });
                }
                return steps;
            }
            if (id == "bumps")
            {
                var (o, h) = Fresh("court");
                var a = Racer(o, h, 1, "Ann", false, 0);
                var b = Racer(o, h, 2, "Bob", false, 1);
                var steps = new List<object>();
                Vector3 P(JsonElement e) => new Vector3((float)e.Double(0), (float)e.Double(1), (float)e.Double(2));
                foreach (var op in item.In.List("ops"))
                {
                    var ka = (Body)a.Kart!;
                    var kb = (Body)b.Kart!;
                    ka.Position = P(op[0]);
                    kb.Position = P(op[1]);
                    ka.Velocity = P(op[2]);
                    kb.Velocity = P(op[3]);
                    a.C.BoostT = op.Double(4);
                    b.JetT = op.Double(5);
                    o.Clock = op.Double(6);
                    o.Bumps();
                    steps.Add(new Dictionary<string, object?> { ["a"] = V3(ka.Velocity), ["b"] = V3(kb.Velocity), ["ev"] = Snap(o, h) });
                }
                return steps;
            }
            if (id == "spin")
            {
                var (o, h) = Fresh("court");
                var a = Racer(o, h, 1, "Ann", false, 0);
                var b = Racer(o, h, 901, "Gary Next Door", true, 1);
                ((Body)a.Kart!).Velocity = new Vector3(0, 0, -12);
                a.C.BoostT = 0.6;
                a.JetT = 1.0;
                var steps = new List<object>();
                foreach (var op in item.In.List("ops"))
                {
                    object? res = null;
                    foreach (var x in o.Racers)
                        x.HazT = 0.0;   // (the peace after a hit is the port's own: KartItemTests)
                    switch (op.Str(0))
                    {
                        case "spin":
                            o.ByPid.TryGetValue(op.Int(2), out var by);
                            res = o.Spin(o.ByPid[op.Int(1)], op.Double(3), by, "test");
                            break;
                        case "clear": o.ByPid[op.Int(1)].SpinT = 0.0; break;
                        case "shield": o.ByPid[op.Int(1)].ShieldT = op.Double(2); break;
                        case "fin": o.ByPid[op.Int(1)].Fin = true; break;
                    }
                    steps.Add(new Dictionary<string, object?> { ["res"] = res, ["a"] = SnapR(a), ["b"] = SnapR(b), ["ev"] = Snap(o, h) });
                }
                return steps;
            }
            if (id == "grid")
            {
                var (o, h) = Fresh("court");
                int gi = 0;
                foreach (var g in item.In.List("racers"))
                {
                    var rr = Racer(o, h, g.Int(0), GdFormat.F("R%d", (long)gi), g[1].GetBoolean(), gi);
                    rr.BotGas = g.Double(2);
                    gi++;
                }
                o.ByPid[1].KinT = 0.0;
                o.ByPid[2].KinT = 0.0;
                var humanGas = new Dictionary<int, double>();
                foreach (var hg in item.In.List("human_gas")) humanGas[hg.Int(0)] = hg.Double(1);
                var gas = new List<object>();
                o.GridT = item.In.Double("grid_t");
                o.Clock = 0.1;
                while (o.GridT > 0.0)
                {
                    o.GridT -= item.In.Double("dt");
                    foreach (var rr in o.Racers)
                    {
                        if (!rr.Cpu)
                        {
                            rr.KinRaw = o.GridT <= humanGas[rr.Pid] ? new Vector2(0, -1) : Vector2.Zero;
                            rr.KinB = 0;
                        }
                        o.GridGas(rr);
                    }
                    var row = new List<double>();
                    foreach (var rr in o.Racers) row.Add(rr.GasT);
                    gas.Add(row);
                }
                o.StartBoosts();
                var after = new List<object>();
                foreach (var rr in o.Racers) after.Add(SnapR(rr));
                return new Dictionary<string, object?> { ["gas"] = gas, ["after"] = after, ["ev"] = Snap(o, h) };
            }
            // cpu_band
            {
                var (o, h) = Fresh("court");
                int gi = 0;
                foreach (var g in item.In.List("racers"))
                {
                    var rr = Racer(o, h, g.Int(0), GdFormat.F("R%d", (long)gi), g[1].GetBoolean(), gi);
                    rr.Prog = g.Double(2);
                    gi++;
                }
                var band = new List<double>();
                h.Bots.Add(2);
                foreach (var rr in o.Racers) band.Add(o.CpuBand(rr));
                h.Bots.Clear();
                foreach (var rr in o.Racers) band.Add(o.CpuBand(rr));
                return band;
            }
        });

        static Dictionary<string, object?> CupD(KartCupState c)
        {
            Dictionary<string, object?> D<T>(GdDict<string, T> d)
            {
                var x = new Dictionary<string, object?>();
                foreach (var kv in d) x[kv.Key] = kv.Value is List<long> l ? new List<long>(l) : (object?)kv.Value;
                return x;
            }
            var o = new Dictionary<string, object?>
            {
                ["id"] = c.Id, ["race"] = c.Race, ["pts"] = D(c.Pts), ["names"] = D(c.Names), ["cpu"] = D(c.Cpu), ["places"] = D(c.Places), ["play"] = D(c.Play),
            };
            foreach (int k in c.Scored) o["scored_" + k] = true;
            return o;
        }

        static Dictionary<string, object?> StandD(KartStandings? s)
        {
            var o = new Dictionary<string, object?>();
            if (s == null)
                return o;
            var rows = new List<object>();
            foreach (var r in s.Rows)
                rows.Add(new Dictionary<string, object?> { ["pid"] = r.Pid, ["name"] = r.Name, ["cpu"] = r.Cpu, ["pts"] = r.Pts, ["got"] = r.Got, ["places"] = new List<long>(r.Places) });
            o["cup"] = s.Cup;
            o["race"] = s.Race;
            o["track"] = s.Track;
            o["next"] = s.Next;
            o["next_title"] = s.NextTitle;
            o["rows"] = rows;
            o["final"] = s.Final;
            return o;
        }

        [Test]
        public void Cup() => Golden.Run("kart_rules", "cup", item =>
        {
            if (item.Id.StartsWith("cup cup_"))
            {
                var cd = KartRace.CupOf(item.In.Str("cup"))!;
                var cup = new KartCupState { Id = cd.Id };
                var who = item.In.List("who");
                var places = item.In.List("places");
                var races = new List<object>();
                for (int k = 0; k < 4; k++)
                {
                    var (o, h) = Fresh(cd.Tracks[k], cup);
                    cup.Race = k;
                    for (int i = 0; i < who.Count; i++)
                    {
                        var rr = Racer(o, h, who[i].Int(0), who[i].Str(1), who[i][2].GetBoolean(), i);
                        int pl = places[k][i].GetInt32();
                        rr.Fin = true;
                        rr.FinT = 60.0 + pl * 3.5;
                        rr.BestLap = 19.5 + pl * 1.1 + i * 0.05;
                        rr.Laps = 3;
                        rr.Drifts = (i * 3 + k) % 5;
                        rr.Hits = (i + k) % 3;
                        rr.Spun = (i * 2 + k) % 4;
                        rr.Respawns = i % 2;
                        rr.Shortcuts = (i + k) % 4;
                    }
                    o.PlayTime = new GdDict<int, double> { [1] = 120.0 + k, [2] = 118.0 + k };
                    o.State = "done";
                    o.Awarded.Clear();
                    o.CupRaceOver();
                    var st = k < 3 ? o.Standings(new GdDict<string, long>()) : null;
                    string res = k == 3 ? GoldenTracks.OldTitles(o.ResultsText()) : "";
                    races.Add(new Dictionary<string, object?>
                    {
                        ["cup"] = CupD(cup), ["state"] = o.State, ["stand_t"] = o.StandT, ["last_standings"] = StandD(o.LastStandings),
                        ["standings"] = StandD(st), ["label"] = o.CupLabel(), ["results"] = Old(res), ["awarded"] = Awards(o.Awarded), ["winner"] = o.WinnerPid,
                        ["hud"] = Hud(o), ["ev"] = Snap(o, h),
                    });
                }
                return races;
            }
            if (item.Id == "cup cpu wins")
            {
                var cup = new KartCupState { Id = "cup_picnic", Race = 3 };
                foreach (var (k, p, nm, cpu, pl) in new[] { ("901", 40L, "Gary Next Door", true, new long[] { 1, 1, 2 }), ("1", 30L, "Solo", false, new long[] { 2, 3, 1 }), ("902", 12L, "Coach Dave", true, new long[] { 3, 2, 3 }) })
                {
                    cup.Pts[k] = p;
                    cup.Names[k] = nm;
                    cup.Cpu[k] = cpu;
                    cup.Places[k] = new List<long>(pl);
                }
                var (o, h) = Fresh("factory", cup);
                var pids = new[] { 901, 1, 902 };
                var names = new[] { "Gary Next Door", "Solo", "Coach Dave" };
                for (int i = 0; i < 3; i++)
                {
                    var rr = Racer(o, h, pids[i], names[i], i != 1, i);
                    rr.Fin = true;
                    rr.FinT = 70.0 + i;
                    rr.BestLap = 22.0 + i;
                }
                o.Awarded.Clear();
                string res = GoldenTracks.OldTitles(o.ResultsText());
                return new Dictionary<string, object?> { ["results"] = Old(res), ["awarded"] = Awards(o.Awarded), ["winner"] = o.WinnerPid, ["cup"] = CupD(cup) };
            }
            if (item.Id == "prompts")
            {
                // (the item's name, "? ? ?", FLOATIE ON and FINED left the line: only the button stays, KartItemTests.ThePrompt)
                string Now(string t, string item)
                {
                    foreach (var w in new[] { "FLYING PIE", "LAWN SPRINKLER", "GARDEN GNOME", "COUPON", "LEAF BLOWER", "BLOWER JETPACK", "RUNAWAY CART", "LEMONADE SPILL",
                        "POOL FLOATIE", "AIR HORN", "HOA LETTER", "FAKE YARD SALE" })
                        t = t.Replace("{slap} " + w, "{slap}");
                    return t.Replace("    ? ? ?", item != "" ? "    {slap}" : "").Replace("    FLOATIE ON", "").Replace("    FINED", "    {sprint} drift");
                }
                var o = new List<object>();
                foreach (var e in item.Out.EnumerateArray())
                {
                    var me = e[0];
                    KartMe? km = null;
                    if (me.EnumerateObject().GetEnumerator().MoveNext())
                        km = new KartMe
                        {
                            Pos = me.Long("pos"), N = me.Long("n"), Lap = me.Long("lap"), Laps = me.Long("laps"), Item = me.Str("item"),
                            Roll = me.Bool("roll"), Fin = me.Bool("fin"), Drift = me.Long("drift"), State = me.Str("state"), Jet = me.Bool("jet"),
                            Spin = me.Bool("spin"), Shield = me.Bool("shield"), Slowed = me.Bool("fined"), Slick = me.Bool("slick"),
                        };
                    string was = e[1].GetString()!, got = KartRace.DrivePromptFor(km);
                    o.Add(new List<object?> { me.ToObject(), km != null && Now(was, km.Item) == got ? was : got });
                }
                return o;
            }
            // hud
            {
                var huds = new List<object>();
                foreach (var cupid in new[] { "", "cup_inferno" })
                {
                    var (o, h) = Fresh("alley", cupid == "" ? null : new KartCupState { Id = cupid, Race = 2 });
                    foreach (var st in new[] { "grid", "race", "standings" })
                        foreach (var gt in new[] { 5.0, 2.0 })
                        {
                            o.State = st;
                            o.GridT = gt;
                            o.TimeLeft = 123.5;
                            huds.Add(new List<object> { st, gt, cupid, Hud(o) });
                        }
                }
                return huds;
            }
        }, names: Renamed.Kart);
    }
}
