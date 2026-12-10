// Cards P4-DL-08 (DeadlineStingsTests) and P4-DL-09 (DeadlineMapTests): games/deadline/stings.gd and minimap.gd's pure
// parts -> port/core/Deadline/Stings.cs, MinimapPlan.cs, against golden/deadline_stings and deadline_map (card P4-DL-02).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineStingsTests
    {
        [Test]
        public void Sounds() => Golden.Run("deadline_stings", "sounds", item =>
        {
            var g = new GodotGlobalRandom(0);
            g.Seed(item.In.Long("seed"));
            var data = Stings.GetSound(item.In.Str("name"), g);
            long total = 0, tabs = 0, weighted = 0;
            int peak = 0;
            var picks = new List<int>();
            for (int i = 0; i < data.Length; i++)
            {
                int v = data[i];
                total += v;
                tabs += Math.Abs(v);
                weighted = (weighted * 31 + v + 40000) % 1000000007;
                peak = Math.Max(peak, Math.Abs(v));
                if (i % 251 == 0)
                    picks.Add(v);
            }
            return new Dictionary<string, object> { ["n"] = data.Length, ["rate"] = Stings.Rate, ["sum"] = total, ["sum_abs"] = tabs,
                ["check"] = weighted, ["peak"] = peak, ["picks"] = picks, ["after"] = g.Randi() };
        }, Tol.Exact);
    }

    public class DeadlineMapTests
    {
        static byte[]? _plan;

        [Test]
        public void Plan() => Golden.Run("deadline_map", "plan", item =>
        {
            int w = Floor.W * MinimapPlan.Px, h = Floor.H * MinimapPlan.Px;
            if (item.In.Has("size"))
                return new Dictionary<string, object> { ["w"] = w, ["h"] = h };
            _plan ??= MinimapPlan.BakePlan();
            int y = item.In.Int("y");
            var runs = new List<int[]>();
            for (int x = 0; x < w; x++)
            {
                int k = _plan[y * w + x];
                if (runs.Count > 0 && runs[runs.Count - 1][0] == k)
                    runs[runs.Count - 1][1]++;
                else
                    runs.Add(new[] { k, 1 });
            }
            return new Dictionary<string, object> { ["runs"] = runs };
        }, Tol.Exact);

        [Test]
        public void Xform() => Golden.Run("deadline_map", "xform", item =>
        {
            int view = item.In.Int("view");
            var c = DlJson.ToV2(item.In.Get("center"));
            double yaw = item.In.Double("yaw");
            var size = DlJson.ToV2(item.In.Get("size"));
            var pts = item.In.Get("points").EnumerateArray().Select(p =>
            {
                var v = DlJson.ToV2(p);
                var q = MinimapPlan.ToMap(view, c, yaw, size, v);
                return new object[] { q.X, q.Y, MinimapPlan.OnDisc(view, c, yaw, size, v) };
            }).ToList();
            return new Dictionary<string, object> { ["xform"] = MinimapPlan.Xform(view, c, yaw, size), ["points"] = pts };
        }, Tol.Float32);

        [Test]
        public void Zeds() => Golden.Run("deadline_map", "zeds", item =>
        {
            var z = new GdDict<int, DlZed>();
            foreach (var e in item.In.Get("z").EnumerateArray())
                z[e.Int(0)] = new DlZed { Id = e.Int(0), X = e.Double(1), Z = e.Double(2) };
            return new Dictionary<string, object> { ["pos"] = MinimapPlan.ZedPositions(z).Select(DlJson.V2).ToList() };
        }, Tol.Exact);
    }
}
