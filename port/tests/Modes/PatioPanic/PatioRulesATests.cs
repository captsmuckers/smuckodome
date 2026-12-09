// Card 82: games/patio_panic/game.gd pure parts, part A (the deck grid, call picking, the squeeze, bots, the light
// bump) -> port/core/Modes/PatioPanic/PatioRules.cs, against golden/patio_panic
// (tools/port_export/patio_panic.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.PatioPanic;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.PatioPanic
{
    public class PatioRulesATests
    {
        internal static List<object> Calls(PpState s)
        {
            var o = new List<object>();
            foreach (var c in s.Log)
            {
                switch (c.Kind)
                {
                    case "respawn": o.Add(new object[] { "respawn", c.A, ModeJson.V3(c.V) }); break;
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "sfx": o.Add(new object[] { "sfx", c.X }); break;
                    case "flags": o.Add(new object[] { "flags", c.A }); break;
                    case "reskin": o.Add(new object[] { "reskin", c.A, c.B, ModeJson.V3(c.V) }); break;
                    case "imp": o.Add(new object[] { "imp", c.A, ModeJson.V3(c.V) }); break;
                    case "end": o.Add(new object[] { "end", c.W! }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            s.Log.Clear();
            return o;
        }

        internal static void Deck(PpState s, JsonElement deck)
        {
            s.Grid = deck.Int("grid");
            s.TCol = deck.IntList("tcol");
            s.TState = deck.IntList("tstate");
            s.TT = s.TCol.Select(_ => 0.0).ToList();
            s.Lit = s.TCol.Select(_ => 0).ToList();
        }

        internal static List<object[]> Bumps(PpState s)
            => s.Bumps.Select(kv => new object[] { kv.Key, ModeJson.V3(kv.Value.Dir), kv.Value.T }).ToList();

        [Test]
        public void Consts() => Golden.Run("patio_panic", "consts", item => new
        {
            t = PatioRules.T, board_h = PatioRules.BoardH, pool_h = PatioRules.PoolH, water_y = PatioRules.WaterY,
            floor_y = PatioRules.FloorY, down_y = PatioRules.DownY, out_y = PatioRules.OutY, down_hold = PatioRules.DownHold,
            rise = PatioRules.Rise, fall_g = PatioRules.FallG, out_delay = PatioRules.OutDelay,
            lounge = ModeJson.V3(PatioRules.Lounge), cols = PatioRules.ColNames, slap_v = PatioRules.SlapV,
            slap_up = PatioRules.SlapUp, bump_v = PatioRules.BumpV, bump_t = PatioRules.BumpT, bump_up = PatioRules.BumpUp,
            edge_keep = PatioRules.EdgeKeep, judge_t = PatioRules.JudgeT, squeeze_at = PatioRules.SqueezeAt,
            squeeze_safe = PatioRules.SqueezeSafe, ot_warn = PatioRules.OtWarn, ot_calm = PatioRules.OtCalm,
            shapes = PatioRules.Shapes, bot_names = PatioRules.BotNames, round_time = PatioRules.RoundTime,
            kill_y = PatioRules.KillY,
        });

        [Test]
        public void Grid() => Golden.Run("patio_panic", "grid", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "grid_for": v = PatioRules.GridFor(i.Int("n")); break;
                case "headcount": v = PatioRules.Headcount(i.Bool("sd"), i.Int("round_n"), i.Int("every"), i.Int("roster")); break;
                case "tile_pos": v = ModeJson.V3(PatioRules.TilePos(i.Int("grid"), i.Int("i"))); break;
                case "tile_at": v = PatioRules.TileAt(i.Int("grid"), ModeJson.Vec(i.Get("p"))); break;
                case "spawn":
                    v = ModeJson.V3(PatioRules.RoundSpawn(i.Int("i"), i.Int("n"), PatioRules.Headcount(false, 2, i.Int("n"), 0)));
                    break;
                case "times":
                    int k = i.Int("k");
                    v = new object[] { PatioRules.ColoursNow(k), PatioRules.WarnTime(k), PatioRules.CalmTime(k) };
                    break;
                case "hash01": v = PatioRules.Hash01(i.Double("a")); break;
                case "ot_center":
                    v = ModeJson.V3(PatioRules.OvertimeCenter(new PpState { Grid = i.Int("grid"), OtBoard = i.Int("board") }));
                    break;
                default:
                    v = i.Bool("has") && PatioRules.InWater(ModeJson.Vec(i.Get("p"))) ? "muffled" : "base";
                    break;
            }
            return new { v };
        }, Tol.Float32);

        [Test]
        public void Pick() => Golden.Run("patio_panic", "pick", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var s = new PpState { Calls = item.In.Int("calls"), PrevCall = item.In.Int("prev") };
            Deck(s, item.In.Get("deck"));
            return new { call = PatioRules.PickCall(s, g) };
        });

        [Test]
        public void Squeeze() => Golden.Run("patio_panic", "squeeze", item =>
        {
            var g = new GodotGlobalRandom(item.In.Long("seed"));
            var s = new PpState { Calls = item.In.Int("calls"), CallCol = item.In.Int("call"), SqueezeMax = item.In.Int("squeeze_max") };
            Deck(s, item.In.Get("deck"));
            PatioRules.Squeeze(s, item.In.Int("keep"), g);
            return new { tcol = s.TCol, squeeze_max = s.SqueezeMax, ot_board = s.OtBoard, calls = Calls(s) };
        }, Tol.Float32);

        [Test]
        public void Bots() => Golden.Run("patio_panic", "bots", item =>
        {
            var s = new PpState { CallCol = item.In.Int("call"), Cyc = item.In.Str("cyc"), CycT = item.In.Double("cyc_t"), Calls = item.In.Int("calls") };
            var deck = item.In.Get("deck");
            if (deck.Has("grid"))
                Deck(s, deck);
            var roster = new PpRoster();
            foreach (var row in item.In.List("rows"))
            {
                int pid = row[0].GetInt32();
                roster.Bodies[pid] = new PpBody { Pid = pid, Pos = ModeJson.Vec(row[1]), SlapCd = row[2].GetDouble() };
                if (row[3].GetBoolean())
                    s.Out[pid] = true;
            }
            var f = PatioRules.BotInput(s, item.In.Int("pid"), item.In.Double("t"), item.In.Str("phase"), roster, item.In.Double("skill"));
            return new { frame = ModeJson.Frame(f) };
        }, Tol.Float32);

        [Test]
        public void Bump() => Golden.Run("patio_panic", "bump", item =>
        {
            var s = new PpState { Grid = item.In.Int("grid"), Clock = item.In.Double("clock") };
            var roster = new PpRoster();
            var rows = item.In.List("rows");
            foreach (var row in rows)
            {
                int pid = row[0].GetInt32();
                roster.Bodies[pid] = new PpBody { Pid = pid, Pos = ModeJson.Vec(row[1]), Facing = ModeJson.Vec(row[2]), Knocked = 0.8 };
            }
            int a = item.In.Int("a"), b = item.In.Int("b");
            PatioRules.OnSlap(s, roster.Bodies[a], roster.Bodies[b]);
            var steps = new List<object> { new { calls = Calls(s), bumps = Bumps(s), knocked = roster.Bodies[b].Knocked } };
            foreach (var op in item.In.List("ops"))
            {
                int k = 0;
                foreach (var e in op[1].EnumerateArray())
                {
                    if (e.ValueKind == JsonValueKind.String)
                    {
                        s.Out[b] = true;
                        continue;
                    }
                    var p = roster.Bodies[rows[k++][0].GetInt32()];
                    p.Pos = ModeJson.Vec(e[0]);
                    p.Vel = ModeJson.Vec(e[1]);
                }
                PatioRules.BumpTick(s, op[0].GetDouble(), roster);
                steps.Add(new { bumps = Bumps(s), vels = rows.Select(r => ModeJson.V3(roster.Bodies[r[0].GetInt32()].Vel)).ToList() });
            }
            return new { steps, shove = new object[] { s.LastShove[b].Shover, s.LastShove[b].Clock } };
        }, Tol.Exact);
    }
}
