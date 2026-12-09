// Card 88: games/driveway_avalanche/game.gd pure parts, part A (the hill, spawns, rate, roll direction, shove target,
// rolling junk) -> port/core/Modes/DrivewayAvalanche/AvalancheRules.cs, against golden/driveway_avalanche
// (tools/port_export/driveway_avalanche.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.DrivewayAvalanche;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.DrivewayAvalanche
{
    public class AvalancheRulesATests
    {
        internal static List<object> Calls(DaState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "spawn": o.Add(new object[] { "spawn", c.A, ModeJson.V3(c.V), ModeJson.V3(c.V2) }); break;
                    case "despawn": o.Add(new object[] { "despawn", c.A }); break;
                    case "sound": o.Add(new object[] { "sound", c.Text, c.X }); break;
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "knock": o.Add(new object[] { "knock", c.A, c.X }); break;
                    case "force": o.Add(new object[] { "force", c.A, ModeJson.V3(c.V) }); break;
                    case "imp": o.Add(new object[] { "imp", c.A, ModeJson.V3(c.V) }); break;
                    case "respawn": o.Add(new object[] { "respawn", c.A, ModeJson.V3(c.V) }); break;
                    case "end": o.Add(new object[] { "end", c.W! }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        [Test]
        public void Consts() => Golden.Run("driveway_avalanche", "consts", item => new
        {
            round_time = AvalancheRules.RoundTime,
            junk = AvalancheRules.Junk.ToDictionary(kv => kv.Key, kv => (object)new
            {
                label = kv.Value.Label, cd = kv.Value.Cd, r = kv.Value.R, ko = kv.Value.Ko, push = kv.Value.Push, speed = kv.Value.Speed,
            }),
            menu = AvalancheRules.Menu,
            hit_speed = AvalancheRules.HitSpeed, slide_f = AvalancheRules.SlideF, slide_max = AvalancheRules.SlideMax,
            immune = AvalancheRules.Immune, spread_deg = AvalancheRules.SpreadDeg, shove_r = AvalancheRules.ShoveR,
            shove_cd = AvalancheRules.ShoveCd, shove_ko = AvalancheRules.ShoveKo, up_walk = AvalancheRules.UpWalk,
            up_sprint = AvalancheRules.UpSprint, tag_r = AvalancheRules.TagR, tag_slap_r = AvalancheRules.TagSlapR,
            max_junk = AvalancheRules.MaxJunk, junk_life = AvalancheRules.JunkLife, half_x = AvalancheRules.HalfX,
            len = AvalancheRules.Len, rise = AvalancheRules.Rise, z_bot = AvalancheRules.ZBot, z_top = AvalancheRules.ZTop,
            land_back = AvalancheRules.LandBack, street_z = AvalancheRules.StreetZ, pen_z = AvalancheRules.PenZ,
            drive_half = AvalancheRules.DriveHalf, fence_x = AvalancheRules.FenceX, it_slots = AvalancheRules.ItSlots,
            it_z = AvalancheRules.ItZ, bin_cols = AvalancheRules.BinCols, ball_cols = AvalancheRules.BallCols,
            round_time_var = AvalancheRules.RoundTime,
        });

        [Test]
        public void Hill() => Golden.Run("driveway_avalanche", "hill", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "ang": v = new object[] { AvalancheRules.Ang(), ModeJson.V3(AvalancheRules.Downhill()), ModeJson.V3(AvalancheRules.BenchSpot()) }; break;
                case "z":
                    v = new object[] { AvalancheRules.SurfaceY(i.Double("z")), ModeJson.V3(AvalancheRules.SlopePos(i.Double("x"), i.Double("z"))),
                        AvalancheRules.Lz(i.Double("z")) };
                    break;
                case "rate": v = AvalancheRules.RateFor(i.Double("x")); break;
                case "roll_dir": v = ModeJson.V3(AvalancheRules.RollDir(ModeJson.Vec(i.Get("from")), ModeJson.Vec(i.Get("to")))); break;
                case "street": v = ModeJson.V3(AvalancheRules.StreetSpot(i.Int("i"))); break;
                default:
                {
                    var r = new DaRoster { Its = i.IntList("its") };
                    v = ModeJson.V3(AvalancheRules.RoundSpawn(r, i.Int("pid"), i.Int("i")));
                    break;
                }
            }
            return new { v };
        }, Tol.Float32);

        [Test]
        public void Shove() => Golden.Run("driveway_avalanche", "shove", item =>
        {
            var r = new DaRoster { Its = new List<int> { 1 } };
            var s = new DaState();
            var it = new DaBody { Pid = 1, Pos = ModeJson.Vec(item.In.Get("it")) };
            r.Bodies[1] = it;
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                r.Bodies[pid] = new DaBody { Pid = pid, Pos = ModeJson.Vec(row[1]), Knocked = row[2].GetDouble() };
                if (row[3].GetDouble() > 0.0)
                    s.Imm[pid] = row[3].GetDouble();
                if (row[4].GetBoolean())
                    r.Benched.Add(pid);
            }
            var best = AvalancheRules.ShoveTarget(s, r, it, ModeJson.Vec(item.In.Get("a")));
            return new { v = best != null ? best.Pid : 0 };
        });

        [Test]
        public void Roll() => Golden.Run("driveway_avalanche", "roll", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var s = new DaState();
            bool hasP = item.In.Bool("has_p");
            var from = ModeJson.Vec(item.In.Get("from"));
            DaBody? it = hasP ? new DaBody { Pid = 1, Pos = from } : null;
            for (int j = 0; j < item.In.Int("pre"); j++)
                s.Junk.Add(500 + j);
            int next = 1000;
            var o = AvalancheRules.Roll(s, hasP ? 1 : 0, it, item.In.Str("kind"), ModeJson.Vec(item.In.Get("target")), from, g, () => next++);
            return new
            {
                calls = Calls(s),
                junk = s.Junk.ToList(),
                spin = ModeJson.V3(o.Spin),
                meta = new object[] { o.Kind, o.By },
                it = it != null ? new object[] { ModeJson.V3(it.Facing), it.SlapAnim } : null,
                rolls = s.TotRolls,
            };
        }, Tol.Exact);
    }
}
