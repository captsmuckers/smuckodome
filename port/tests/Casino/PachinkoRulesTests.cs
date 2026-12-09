// Card L1-39 pachinko: scripts/lobby/casino/pachinko.gd rules -> port/core/Casino/PachinkoRules.cs,
// against golden/casino_pachinko (tools/port_export/casino_pachinko.gd).
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Casino
{
    public class PachinkoRulesTests
    {
        [Test]
        public void Consts() => Golden.Run("casino_pachinko", "consts", item => new
        {
            n = PachinkoRules.N,
            p_tulip = PachinkoRules.PTulip,
            p_start = PachinkoRules.PStart,
            p_fever = PachinkoRules.PFever,
            tulip_pay = PachinkoRules.TulipPay,
            fever_pay = PachinkoRules.FeverPay,
            fever_time = PachinkoRules.FeverTime,
            sweet = PachinkoRules.Sweet,
            tilt_slaps = PachinkoRules.TiltSlaps,
            tilt_time = PachinkoRules.TiltTime,
            balls_max = PachinkoRules.BallsMax,
            balls_start = PachinkoRules.BallsStart,
            power_step = PachinkoRules.PowerStep,
            launch_t = PachinkoRules.LaunchT,
            bins = PachinkoRules.Bins,
            pocket_code = new[] { PachinkoRules.PocketCode("out"), PachinkoRules.PocketCode("tulip"), PachinkoRules.PocketCode("start"), PachinkoRules.PocketCode("fever") },
        });

        [Test]
        public void Knob() => Golden.Run("casino_pachinko", "knob", item =>
        {
            double p = item.In.Double("power");
            return new { knob = PachinkoRules.Knob(p), pp = PachinkoRules.PowerAfter(p, true), pm = PachinkoRules.PowerAfter(p, false) };
        }, Tol.Exact);

        [Test]
        public void Drop() => Golden.Run("casino_pachinko", "drop", item =>
        {
            var rng = new GodotRng(item.In.Long("seed"));
            var pockets = new List<string>();
            for (int i = 0; i < item.In.Int("n"); i++)
                pockets.Add(PachinkoRules.Drop(rng, item.In.Double("power"), item.In.Bool("fever")));
            return new { pockets, state = rng.State };
        });

        [Test]
        public void Pins() => Golden.Run("casino_pachinko", "pins", item =>
        {
            if (item.In.Has("s"))
            {
                var seq = new List<long>();
                long x = item.In.Long("s");
                for (int m = 0; m < 20; m++)
                {
                    x = PachinkoRules.Lcg(x);
                    seq.Add(x);
                }
                return (object)new { seq };
            }
            var rows = new List<object>();
            foreach (var r in PachinkoRules.PinRows())
                rows.Add(new object[] { r.V, r.Pins });
            return new { pins = V2s(PachinkoRules.Pins()), rows, guards = PachinkoRules.Guards() };
        }, Tol.Exact);

        [Test]
        public void Sim() => Golden.Run("casino_pachinko", "sim", item =>
        {
            int lu = item.In.Int("lu"), lv = item.In.Int("lv"), sd = item.In.Int("seed");
            var r = PachinkoRules.Sim(lu, lv, sd, true);
            var r2 = PachinkoRules.Sim(lu, lv, sd, false);
            return new
            {
                pocket = r.Pocket,
                t = r.T,
                end = new[] { r.End.X, r.End.Y },
                path = V2s(r.Path),
                nopath_pocket = r2.Pocket,
                nopath_t = r2.T,
                nopath_len = r2.Path.Count,
            };
        }, Tol.Exact);

        [Test]
        public void Pack() => Golden.Run("casino_pachinko", "pack", item =>
        {
            var a = item.In.Get("a");
            long code = PachinkoRules.Pack(a.Int(0), a.Int(1), a.Int(2), a.Int(3), a.Int(4), a.Double(5));
            return new { code, unpack = PachinkoRules.Unpack(code) };
        }, Tol.Exact);

        [Test]
        public void Nudge() => Golden.Run("casino_pachinko", "nudge", item =>
        {
            var slaps = new List<double>();
            double tilt = 0.0, fever = 9.0;
            int queue = 7;
            var steps = new List<object>();
            foreach (double now in item.In.DoubleList("times"))
            {
                if (PachinkoRules.Nudge(slaps, now))
                {
                    tilt = PachinkoRules.TiltTime;
                    fever = 0.0;
                    queue = 0;
                }
                steps.Add(new object[] { new List<double>(slaps), tilt, fever, queue });
            }
            return new { steps };
        });

        static List<float[]> V2s(List<Vector2> l)
        {
            var o = new List<float[]>();
            foreach (var v in l)
                o.Add(new[] { v.X, v.Y });
            return o;
        }
    }
}
