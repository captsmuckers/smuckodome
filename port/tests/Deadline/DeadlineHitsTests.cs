// Card P4-DL-06: games/deadline/game.gd hit geometry, lag rewind, headshots and hits -> port/core/Deadline/DeadlineHits.cs,
// DeadlineRules.Hits.cs, against golden/deadline_rules (tools/port_export/deadline_rules.gd, card P4-DL-02).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineHitsTests
    {
        [Test]
        public void Rays() => Golden.Run("deadline_rules", "rays", item =>
        {
            var i = item.In;
            var o = DlJson.ToV3(i.Get("o"));
            var a = DlJson.ToV3(i.Get("a"));
            if (i.Has("zed"))
            {
                var d = DlJson.Zed(i.Get("zed"));
                var hit = DeadlineHits.RayZombie(o, a, d);
                return new Dictionary<string, object> { ["head"] = DlJson.V3(DeadlineHits.HeadPos(d)),
                    ["hit"] = hit.HasValue ? new List<object> { hit.Value.T, hit.Value.Head } : new List<object>() };
            }
            if (i.Has("t0"))
                return new Dictionary<string, object> { ["t"] = DeadlineHits.CeilClip(o, a, i.Double("t0"), i.Double("t1")) };
            var c = DlJson.ToV3(i.Get("c"));
            return new Dictionary<string, object> { ["sphere"] = DeadlineHits.RaySphere(o, a, c, i.Double("r")),
                ["cyl"] = DeadlineHits.RayCyl(o, a, new Vector2(c.X, c.Z), i.Double("r"), i.Double("y0"), i.Double("y1")) };
        }, Tol.Float32);

        [Test]
        public void Wobble() => Golden.Run("deadline_rules", "wobble", item =>
        {
            var a = DlJson.ToV3(item.In.Get("a"));
            double spread = item.In.Double("spread");
            long sd = item.In.Long("seed");
            var rng = new GodotRng(sd);
            var g = new GodotGlobalRandom(0);
            var outR = DeadlineHits.Wobble(a, spread, rng, g);
            g.Seed(sd);
            var outG = DeadlineHits.Wobble(a, spread, null, g);
            return new Dictionary<string, object> { ["rng"] = DlJson.V3(outR), ["rng_state"] = rng.State, ["global"] = DlJson.V3(outG),
                ["after"] = g.Randi() };
        }, Tol.Float32);

        [Test]
        public void Seen() => Golden.Run("deadline_rules", "seen", item =>
        {
            var z = new SmuckoDome.Core.Gd.GdDict<int, DlZed>();
            foreach (var e in item.In.Get("start").EnumerateArray())
            {
                var d = DlJson.Zed(e);
                z[d.Id] = d;
            }
            var ops = item.In.Get("ops").EnumerateArray().ToList();
            var h = new ZHistory();
            double now = 0.0;
            var outs = new List<object?>();
            int oi = 0;
            for (int step = 0; step < 80; step++)
            {
                now += 1.0 / 60.0;
                foreach (var kv in z)
                {
                    kv.Value.X += 0.05;
                    kv.Value.Z -= 0.03;
                }
                if (step == 40 && z.Count > 1)
                    z.Remove(z.Keys()[0]);
                if (step == 50)
                    z[99] = DlJson.Zed(item.In.Get("added"));
                h.Push(now, z);
                while (oi < ops.Count && ops[oi].Int(0) == step)
                {
                    var c = h.Seen(z[ops[oi].Int(1)], ops[oi].Double(2), now);
                    outs.Add(new object?[] { c.X, c.Y, c.Z, c.Yaw, c.K });
                    oi++;
                }
            }
            var hist = h.Hist.Select(x => new object[] { x.Time, x.Snap.Count }).ToList();
            return new Dictionary<string, object> { ["seen"] = outs, ["hist"] = hist };
        });

        [Test]
        public void Hits() => Golden.Run("deadline_rules", "hits", item =>
        {
            // The export process had already drawn bot_brain's once-per-process salt before these items, so no item
            // draws it. Do the same here (with a throwaway generator) so the class passes alone, not just in suite order.
            if (SmuckoDome.Core.Bots.BotRules.Salt < 0)
                SmuckoDome.Core.Bots.BotRules.Skill(0, "", null, new GodotGlobalRandom(0));
            var i = item.In;
            var rig = new DlRig();
            rig.Host.Lab = i.Str("lab");
            int pid = i.Int("pid");
            var p = rig.Host.AddBody(pid, new Vector3(0, 1, 0));
            if (i.Bool("peer"))
                rig.Host.Peers.Add(pid);
            if (i.Bool("bot"))
                rig.Host.Bots.Add(pid);
            rig.S.Pl[pid] = new DlPlayer { Name = "P" + pid, Slots = new List<DlWeapon> { new DlWeapon { W = "P9 PISTOL", Ammo = 12, Res = 84 } } };
            var d = DlJson.Zed(i.Get("zed"));
            rig.Crowd.Z[d.Id] = d;
            p.Cam = i.Bool("has_cam") ? DlJson.ToV3(i.Get("cam_o")) : (Vector3?)null;
            p.Aim = DlJson.ToV3(i.Get("aim"));
            rig.Rand.Seed(i.Long("seed"));
            bool hs = rig.R.Headshot(p, d);
            uint after = rig.Rand.Randi();
            rig.S.PinkT = i.Double("pink_t");
            rig.S.DoubleT = i.Double("double_t");
            rig.Crowd.Results.AddRange(i.IntList("results"));
            var hows = new[] { "gun", "head", "melee" };
            // the exporter's damage values are in the log (it drew them from its own RNG): replay them
            var dmgs = item.Out.Get("log").EnumerateArray().Where(c => c[0].GetString() == "damage").Select(c => c[2].GetDouble()).ToList();
            var pids = item.Out.Get("log").EnumerateArray().Where(c => c[0].GetString() == "damage").Select(c => c[4].GetInt32()).ToList();
            for (int j = 0; j < 3; j++)
                rig.R.Hit(pids[j], d.Id, dmgs[j], new Vector2(0.5f, -0.5f), hows[j], 0.25 * j);
            var marks = rig.S.MarksOut.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value);
            var p0 = rig.S.Pl[pid];
            return new Dictionary<string, object> { ["headshot"] = hs, ["after"] = after, ["log"] = rig.Log, ["money"] = p0.Money,
                ["earn"] = p0.Earn, ["marks"] = marks };
        });
    }
}
