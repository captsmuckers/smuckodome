// games/artillery/bot.gd -> port/core/Artillery/Bot.cs (card P4-ART-01), against golden/artillery_match/bot_think.json:
// one bot's first turn on the test map and generated islands (weapon filters, skills): its decision (best shot,
// prediction, aim point, power, candidates searched) and every tick's controls. The search budget runs on the fake
// clock (250 us a read), global randf/randfn are seeded per item.
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Artillery;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Artillery
{
    public class BotTests
    {
        static Dictionary<string, object?> BestOf(BotShot b)
        {
            var d = new Dictionary<string, object?>();
            if (b.Wi == null)
            {
                d["score"] = null;   // {"score": -INF}
                return d;
            }
            d["wi"] = b.Wi.Value;
            d["dir"] = MatchFakes.V2(b.Dir);
            d["p"] = b.P;
            d["fuse"] = b.Fuse;
            d["at"] = MatchFakes.V2(b.At);
            d["tx"] = b.Tx;
            if (b.Target != null)
                d["target"] = b.Target.Value;
            if (b.Strike != null)
                d["strike"] = MatchFakes.V2(b.Strike.Value);
            d["score"] = double.IsFinite(b.Score) ? b.Score : (double?)null;
            return d;
        }

        static object View(Bot b) => new Dictionary<string, object?>
        {
            ["st"] = b.St, ["skill"] = b.Skill, ["think_min"] = b.ThinkMin, ["cands"] = b.Cands.Count, ["ci"] = b.Ci,
            ["coarse"] = b.CoarseHits.Count, ["refining"] = b.Refining, ["best"] = BestOf(b.Best),
            ["pred"] = float.IsFinite(b.Pred.X) && float.IsFinite(b.Pred.Y) ? MatchFakes.V2(b.Pred) : null,
            ["aim_pt"] = MatchFakes.V2(b.AimPt), ["power"] = b.Power, ["walk_dir"] = b.WalkDir, ["walk_t"] = b.WalkT,
            ["walked"] = b.Walked, ["aim_wait"] = b.AimWait, ["total"] = b.Total,
        };

        [Test]
        public void Think() => Golden.Run("artillery_match", "bot_think", item =>
        {
            var host = new FakeMatchHost();
            host.Rand.Seed(item.In.Long("seed"));
            var pids = item.In.IntList("pids");
            var m = MatchFakes.Make(item.In.Get("cfg"), pids, pids, "art_x", false, host);
            var trace = new List<object?[]>();
            int ticks = 0;
            object dec = new Dictionary<string, object?>();
            bool have = false;
            for (int t = 0; t < 1200; t++)
            {
                m.RoundTick(1.0 / 60.0);
                ticks += 1;
                var b = m.CurrentBot;
                if (b != null)
                {
                    if (trace.Count < 400)
                    {
                        var cc = m.Ctl.Get(m.Squads[m.ActiveSq].Pid, null!) ?? new ArtCtl();
                        trace.Add(new object?[] { ticks, b.St, b.Ci, cc.Dir, cc.B, MatchFakes.V2(cc.Aim ?? Vector2.Zero) });
                    }
                    if (!have && b.St != "think" && b.St != "walk")
                    {
                        dec = View(b);
                        have = true;
                    }
                }
                if (m.TPhase == "settle" && have)
                    break;
            }
            return new { ticks, decision = dec, trace, events = host.Events, final = MatchFakes.State(m, true) };
        });
    }
}
