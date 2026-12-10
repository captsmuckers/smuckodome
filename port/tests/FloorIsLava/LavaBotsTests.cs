// Cards P4-FIL-13 (A: golden/lava_bots/nav.json) and P4-FIL-14 (B: sessions.json): the bots of games/floor_is_lava/game.gd
// -> port/core/FloorIsLava/LavaBots*.cs (tools/port_export/lava_bots.gd, card P4-FIL-03). B replays the exporter's
// scenes (_bot_session) from the recorded events.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.FloorIsLava;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.FloorIsLava
{
    public class LavaBotsATests
    {
        /// <summary>_nav_grid of every floor, _wait_i of every route, _wp_gap and _nav_sight on seeded points (5 towers).</summary>
        [Test]
        public void Nav() => Golden.Run("lava_bots", "nav", item =>
        {
            var m = LavaRulesJson.Mk(item.In.Long("s"));
            var grids = new List<object>();
            for (int k = 0; k < 8; k++)
            {
                var sb = new StringBuilder();
                foreach (var b in m.NavGrid(k))
                    sb.Append(b != 0 ? '1' : '0');
                grids.Add(sb.ToString());
            }
            var waits = new List<object>();
            for (int k = 0; k < 8; k++)
                for (int r = 0; r < m.Tower.Routes[k].Count; r++)
                    waits.Add(new object[] { k, r, LavaRules.WaitI(m.Tower.Routes[k][r]) });
            var gaps = new List<object>();
            var ge = item.Out.List("gaps");
            int gi = 0;
            for (int k = 0; k < 8; k++)
                foreach (var route in m.Tower.Routes[k])
                    foreach (var wp in route)
                    {
                        var pos = LavaBuildJson.ReadV3(ge[gi++][1]);
                        gaps.Add(new object[] { k, LavaBuildJson.V3(pos), LavaRules.WpGap(wp, pos) });
                    }
            var sights = item.Out.List("sights").Select(e => (object)new object?[] { e[0].GetInt32(), LavaRulesJson.J(LavaBuildJson.ReadV2(e[1])),
                LavaRulesJson.J(LavaBuildJson.ReadV2(e[2])), e[3].GetInt32(),
                LavaRules.NavSight(m.NavGrid(e[0].GetInt32()), LavaBuildJson.ReadV2(e[1]), LavaBuildJson.ReadV2(e[2]), e[3].GetInt32()) }).ToList();
            return new { grids, waits, gaps, sights };
        }, Tol.Float32);
    }

    public class LavaBotsBTests
    {
        static Dictionary<string, object?> Plan(LavaBotPlan p)
        {
            var d = new Dictionary<string, object?> { ["k"] = p.K, ["r"] = p.R, ["i"] = p.I, ["t"] = p.T, ["wait"] = p.Wait, ["tries"] = p.Tries };
            if (p.SkSet.HasValue) d["sk_set"] = p.SkSet.Value;
            if (p.Decoy.HasValue) d["decoy"] = LavaBuildJson.V3(p.Decoy.Value);
            if (p.DecoyT.HasValue) d["decoy_t"] = p.DecoyT.Value;
            if (p.Jd.HasValue) d["jd"] = p.Jd.Value;
            if (p.Lr.HasValue) d["lr"] = p.Lr.Value;
            if (p.Lj.HasValue) d["lj"] = p.Lj.Value;
            if (p.Lunged.HasValue) d["lunged"] = p.Lunged.Value;
            if (p.Stall.HasValue) d["stall"] = p.Stall.Value;
            if (p.Jh.HasValue) d["jh"] = p.Jh.Value;
            return d;
        }

        static object? Out(LavaInput? o) => o == null ? new Dictionary<string, object?>() : new Dictionary<string, object?>
        {
            ["m"] = new[] { o.M.X, o.M.Y }, ["a"] = o.A.HasValue ? LavaBuildJson.V3(o.A.Value) : null, ["b"] = o.B,
        };

        /// <summary>Every bot's input every 4th tick over 20 s scenes (scripted bodies, lava and toasts), the plans and
        /// the nav cache at the end.</summary>
        [Test]
        public void Sessions() => Golden.Run("lava_bots", "sessions", item =>
        {
            var m = LavaRulesJson.Mk(item.In.Long("s"));
            var skills = new Dictionary<int, double>();
            foreach (var e in item.In.List("skills"))
                skills[e[0].GetInt32()] = e[1].GetDouble();
            m.Skill = pid => skills.TryGetValue(pid, out var v) ? v : 1.0;
            var bots = new List<int>();
            int n = item.In.Int("n");
            for (int i = 0; i < n; i++)
            {
                var p = new LavaPlayer { PeerId = i + 2, Pname = "B" + (i + 2).ToString(System.Globalization.CultureInfo.InvariantCulture) };
                m.PlayersByPeer[p.PeerId] = p;
                bots.Add(p.PeerId);
            }
            m.Phase = "play";
            m.G.Seed(item.In.Long("rseed"));
            m.LavaY = item.In.Double("lava0");
            var events = item.In.List("events");
            int ei = 0;
            var outs = new List<object>();
            int ticks = item.In.Int("ticks");
            for (int t = 1; t <= ticks; t++)
            {
                m.Clock += LavaRulesJson.DT;
                m.Bt += LavaRulesJson.DT;
                while (ei < events.Count && events[ei].Int("t") == t)
                    Apply(m, events[ei++]);
                foreach (var pid in bots)
                {
                    var o = m.BotInput(pid, m.Bt);
                    if (o != null)
                        m.Inputs[pid] = o;
                    else
                        m.Inputs.Remove(pid);
                    if (t % 4 == 0)
                        outs.Add(new object?[] { t, pid, Out(o) });
                }
            }
            var plans = m.BotPlan.Keys().Select(pid => (object)new object[] { pid, Plan(m.BotPlan[pid]) }).ToList();
            var navc = m.NavC.Keys().Select(pid => (object)new object[] { pid, new Dictionary<string, object?>
            {
                ["t"] = m.NavC[pid].T, ["d"] = LavaBuildJson.V3(m.NavC[pid].D), ["k"] = m.NavC[pid].K, ["goal"] = LavaBuildJson.V3(m.NavC[pid].Goal),
            } }).ToList();
            return new { outs, plans, nav_c = navc };
        }, Tol.Float32);

        static void Apply(LavaRules m, JsonElement ev)
        {
            if (!ev.Has("pid"))
            {
                if (ev.Has("lk"))
                {
                    var lk = ev.Get("lk").IntList();
                    for (int i = 0; i < lk.Count; i++)
                        m.Lk[i] = lk[i];
                }
                m.LavaY = ev.Double("lava_y");
                if (ev.Has("toast"))
                    m.Toast[ev.Int("toast")] = true;
                return;
            }
            var p = m.PlayersByPeer[ev.Int("pid")];
            p.Pos = LavaBuildJson.ReadV3(ev.Get("pos"));
            p.LinearVelocity = LavaBuildJson.ReadV3(ev.Get("vel"));
            p.Ground = ev.Bool("gr") ? LavaPlayer.Static : null;
            p.FeetGround = ev.Bool("fg") ? LavaPlayer.Static : null;
            p.Climbing = ev.Bool("climb");
            if (p.Climbing)
                p.ClimbN = LavaBuildJson.ReadV3(ev.Get("cn"));
            p.Facing = LavaBuildJson.ReadV3(ev.Get("facing"));
            p.JumpBuf = ev.Double("jb");
            p.Mantling = ev.Bool("mant");
            p.SlapCd = ev.Double("slap_cd");
        }
    }
}
