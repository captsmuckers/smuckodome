// Card 84: scripts/modes/tug_of_war.gd pure parts, part A (win lines, mallet, slots, anchors, yanks, crews, tapes)
// -> port/core/Modes/TugOfWar/TugRules.cs, against golden/tug_of_war (tools/port_export/tug_of_war.gd runs the
// real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.TugOfWar;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.TugOfWar
{
    public class TugRulesATests
    {
        /// <summary>The calls as the exporter writes them: a run of impulses becomes ["imps", segments, segment x,
        /// [[pid, x], ...]] when every segment got the same x (tools/port_export/tug_of_war.gd _drain).</summary>
        internal static List<object> Calls(TgState s)
        {
            var o = new List<object>();
            var run = new List<TgCall>();
            void Flush()
            {
                if (run.Count == 0)
                    return;
                var segs = run.Where(r => r.B == 0).ToList();
                bool same = segs.All(r => r.X == segs[0].X);
                if (same)
                    o.Add(new object?[] { "imps", segs.Count, segs.Count > 0 ? (object)segs[0].X : null,
                        run.Where(r => r.B == 1).Select(r => new object[] { r.A, r.X }).ToList() });
                else
                    foreach (var r in run)
                        o.Add(new object[] { "imp", r.B == 0 ? "seg" : "p", r.A, r.X, 0.0, 0.0 });
                run.Clear();
            }
            foreach (var c in s.Log)
            {
                if (c.Kind == "imp")
                {
                    run.Add(c);
                    continue;
                }
                Flush();
                switch (c.Kind)
                {
                    case "say": o.Add(new object[] { "say", c.Text, c.Big }); break;
                    case "respawn": o.Add(new object[] { "respawn", c.A, ModeJson.V3(c.V) }); break;
                    case "freeze": o.Add(new object[] { "freeze", c.Big }); break;
                    case "rope": o.Add(new object[] { "rope" }); break;
                    case "tape": o.Add(new object[] { "tape", c.A, c.B, c.C }); break;
                    case "untape": o.Add(new object[] { "untape", c.A, c.C }); break;
                    default: o.Add(new object[] { "?" + c.Kind }); break;
                }
            }
            Flush();
            s.Log.Clear();
            return o;
        }

        internal static List<object[]> Pairs<T>(GdDict<int, T> d) => d.Select(kv => new object[] { kv.Key, kv.Value! }).ToList();

        internal static List<object[]> YanksOf(TgState s) => s.Yanks.Select(y => new object[] { y.Power, y.Left }).ToList();

        internal static TgRope Rope(double shift)
        {
            var r = new TgRope();
            double x0 = -(TugRules.Segs - 1) * TugRules.SegLen * 0.5;
            for (int i = 0; i < TugRules.Segs; i++)
            {
                r.Pos.Add(new Vector3((float)(x0 + i * TugRules.SegLen + shift), 0.15f, 0f));
                r.Mass.Add(4.0);
            }
            return r;
        }

        static List<TgBody> Rows(JsonElement rows)
            => rows.EnumerateArray().Select(r => new TgBody { Pid = r[0].GetInt32(), Team = r[1].GetInt32() }).ToList();

        [Test]
        public void Consts() => Golden.Run("tug_of_war", "consts", item => new
        {
            segs = TugRules.Segs, seg_len = TugRules.SegLen, win_x = TugRules.WinX0, sd_win_x = TugRules.SdWinX,
            sd_from = TugRules.SdFrom, round_time = TugRules.RoundTime, countdown = TugRules.Countdown,
            tape_reach = TugRules.TapeReach, mud_half = TugRules.MudHalf,
            stumps = TugRules.Stumps.Select(ModeJson.V3).ToList(), drum = ModeJson.V3(TugRules.Drum),
            beat = TugRules.Beat, early = TugRules.Early, late = TugRules.Late, heave_now = TugRules.HeaveNow,
            off_beat = TugRules.OffBeat, full_crew = TugRules.FullCrew, yank = TugRules.Yank0, yank_time = TugRules.YankTime,
            leg_damp = TugRules.LegDamp, leash_k = TugRules.LeashK, leash_slack = TugRules.LeashSlack, grip = TugRules.Grip,
            big_crew = TugRules.BigCrew, tape_hp = TugRules.TapeHp, balloons = TugRules.Balloons, splash = TugRules.Splash,
            mallet_up = TugRules.MalletUp, flag_idx = TugRules.FlagIdx,
        });

        [Test]
        public void Misc() => Golden.Run("tug_of_war", "misc", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "win_x": v = TugRules.WinX(i.Double("x")); break;
                case "mallet": v = TugRules.MalletAngle(i.Double("x")); break;
                case "side": v = TugRules.Side(i.Int("t")); break;
                case "pile": v = ModeJson.V3(TugRules.PileSpot(i.Int("t"), i.Int("n"))); break;
                case "spawn": v = ModeJson.V3(TugRules.SpawnPoint(i.Int("t"), i.Int("idx"), new GodotGlobalRandom(i.Long("seed")))); break;
                case "slot":
                {
                    var ps = Rows(i.Get("rows"));
                    v = TugRules.SlotOf(ps, ps.First(p => p.Pid == i.Int("pid")));
                    break;
                }
                default: v = TugRules.AnchorNear(i.Int("t"), ModeJson.Vec(i.Get("at")), i.Int("stumps")); break;
            }
            return new { v };
        }, Tol.Float32);

        [Test]
        public void Yanks() => Golden.Run("tug_of_war", "yanks", item =>
        {
            var rope = new TgRope();
            foreach (double m in item.In.DoubleList("masses"))
            {
                rope.Pos.Add(Vector3.Zero);
                rope.Mass.Add(m);
            }
            int j = 0;
            var players = item.In.List("holders").Select(h => new TgBody { Pid = h[0].GetInt32(), Team = j++ % 2, Mass = h[1].GetDouble(),
                HeldSeg = h[2].GetBoolean() ? 0 : -1 }).ToList();
            var s = new TgState();
            foreach (var y in item.In.List("yanks"))
                TugRules.Yank(s, y[0].GetInt32(), y[1].GetDouble());
            var steps = new List<object>();
            foreach (double dt in item.In.DoubleList("dts"))
            {
                TugRules.ApplyYanks(s, dt, rope, players);
                steps.Add(new { calls = Calls(s), yanks = YanksOf(s) });
            }
            return new { steps };
        }, Tol.Exact);

        [Test]
        public void Crews() => Golden.Run("tug_of_war", "crews", item =>
        {
            var players = Rows(item.In.Get("rows"));
            var ann = item.In.DoubleList("crew_ann");
            var s = new TgState { Clock = item.In.Double("clock"), CrewAnn = new[] { ann[0], ann[1] } };
            var crew = item.In.List("crew");
            for (int t = 0; t < 2; t++)
                foreach (var b in crew[t].EnumerateArray())
                {
                    var on = new GdDict<int, double>();
                    foreach (var pw in b[1].EnumerateArray())
                        on[pw[0].GetInt32()] = pw[1].GetDouble();
                    s.Crew[t][b[0].GetInt64()] = on;
                }
            var tapes = item.In.List("tapes");
            for (int t = 0; t < 2; t++)
                if (tapes[t].ValueKind != JsonValueKind.Null)
                    s.Tape[t] = new TgTape { Seg = tapes[t][0].GetInt32(), Anchor = 0, Hp = tapes[t][1].GetInt32() };
            TugRules.ResolveCrews(s, players);
            return new
            {
                calls = Calls(s),
                crew_left = s.Crew.Select(c => c.Keys()).ToList(),
                crew_last = s.CrewLast,
                crew_ann = s.CrewAnn,
                yanks = YanksOf(s),
                tape_hp = s.Tape.Select(tp => tp != null ? tp.Hp : -1).ToList(),
                crews = Pairs(s.Crews),
                rips = Pairs(s.Rips),
            };
        }, Tol.Exact);

        [Test]
        public void Use() => Golden.Run("tug_of_war", "use", item =>
        {
            var players = Rows(item.In.Get("rows"));
            var p = players.First(b => b.Pid == 40);
            p.Pos = ModeJson.Vec(item.In.Get("pos"));
            var rope = Rope(item.In.Double("shift"));
            var s = new TgState();
            var tapes = item.In.List("tapes");
            for (int t = 0; t < 2; t++)
                if (tapes[t].ValueKind != JsonValueKind.Null)
                    s.Tape[t] = new TgTape { Seg = tapes[t][0].GetInt32(), Anchor = t, Hp = tapes[t][1].GetInt32() };
            int seg = item.In.Int("seg");
            TugRules.Use(s, p, seg, rope.Pos[seg], players, 2);
            return new
            {
                calls = Calls(s),
                tapes = s.Tape.Select(tp => tp != null ? new object[] { tp.Seg, tp.Anchor, tp.Hp } : null).ToList(),
            };
        });
    }
}
