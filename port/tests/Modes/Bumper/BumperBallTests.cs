// Card P4-BUM-03: games/bumper/game.gd vehicle_step (683-749) and _punch (780-822) -> port/core/Modes/Bumper/BumperBall.cs,
// against golden/bumper_ball (tools/port_export/bumper_ball.gd runs the real functions on a fake ball).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Bumper;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.Bumper
{
    public class BumperBallTests
    {
        static object St(BallState s) => new
        {
            mass = s.Mass, jump_cd = s.JumpCd, dash_cd = s.DashCd, dash_t = s.DashT, prev_b = s.PrevB, yaw = s.Yaw,
            brace = s.Brace, soak_t = s.SoakT, soak_cap = s.SoakCap,
        };

        static List<object> Fx(IEnumerable<BallFx> fx) => fx.Select(f => (object)new object[] { f.Kind, ModeJson.V3(f.Pos), f.Size }).ToList();

        [Test]
        public void BallStep() => Golden.Run("bumper_ball", "ball_step", item =>
        {
            JsonElement i0 = item.In.Get("st");
            int pid = item.In.Int("pid");
            var st = new BallState
            {
                Pid = pid, Mass = i0.Double("mass"), JumpCd = i0.Double("jump_cd"), DashCd = i0.Double("dash_cd"),
                DashT = i0.Double("dash_t"), PrevB = i0.Int("prev_b"), Yaw = i0.Double("yaw"), Brace = i0.Bool("brace"),
                SoakT = i0.Double("soak_t"), SoakCap = i0.Double("soak_cap"),
            };
            var body = new BallBody { Pos = ModeJson.Vec(item.In.Get("pos")), Mass = st.Mass };
            bool driver = item.In.Bool("driver");
            double jump = item.In.Double("jump");
            var dashes = new GdDict<int, int>();
            var outs = new List<object>();
            foreach (JsonElement s in item.In.List("steps"))
            {
                body.Vel = ModeJson.Vec(s.Get("vel"));
                var r = BumperBall.VehicleStep(st, body, driver, s.Bool("has_input"), ModeJson.Vec2(s.Get("m")), s.Int("b"),
                    s.Str("phase") == "countdown", s.Bool("ground"), jump, s.Double("dt"), s.Double("bt"), dashes);
                object seat = Array.Empty<object>();
                if (r.Seat)
                {
                    float y = (float)r.SeatYaw;
                    float c = MathF.Cos(y), sn = MathF.Sin(y);
                    seat = new object[] { ModeJson.V3(r.SeatPos), new[] { c, 0f, -sn }, new[] { sn, 0f, c } };
                }
                outs.Add(new
                {
                    ret = r.Handled,
                    forces = r.Forces.Select(ModeJson.V3).ToList(),
                    vel = ModeJson.V3(body.Vel),
                    mass = body.Mass,
                    damp = body.LinearDamp,
                    net_flags = r.NetFlags,
                    action_cd = 1.0,
                    st = St(st),
                    fx = Fx(r.Fx),
                    seat,
                    dashes = dashes.TryGetValue(pid, out int n) ? n : 0,
                });
            }
            return new { steps = outs };
        }, Tol.Float32);

        [Test]
        public void Punch() => Golden.Run("bumper_ball", "punch", item =>
        {
            var a = new BallBody { Pos = ModeJson.Vec(item.In.Get("pa")), Vel = ModeJson.Vec(item.In.Get("va")) };
            var b = new BallBody { Pos = ModeJson.Vec(item.In.Get("pb")), Vel = ModeJson.Vec(item.In.Get("vb")) };
            JsonElement ja = item.In.Get("sa"), jb = item.In.Get("sb");
            var sa = new BallState { Pid = 10, DashT = ja.Double("dash_t"), Brace = ja.Bool("brace") };
            var sb = new BallState { Pid = 11, DashT = jb.Double("dash_t"), Brace = jb.Bool("brace") };
            var lastHit = new GdDict<int, BumperHit>();
            if (item.In.Bool("prior_hit"))
                lastHit[10] = new BumperHit { By = 11, At = 1.0, Kind = "pie" };
            var fx = BumperBall.PunchHit(a, sa, b, sb, ModeJson.Vec(item.In.Get("n")), item.In.Double("rel"), item.In.Double("ca"),
                item.In.Double("cb"), item.In.Double("clock"), lastHit);
            return new
            {
                va = ModeJson.V3(a.Vel),
                vb = ModeJson.V3(b.Vel),
                soak_a = new[] { sa.SoakT, sa.SoakCap },
                soak_b = new[] { sb.SoakT, sb.SoakCap },
                last_hit = lastHit.Select(kv => (object)new object[] { kv.Key, kv.Value.By, kv.Value.At, kv.Value.Kind }).ToList(),
                fx = Fx(new[] { fx }),
            };
        }, Tol.Float32);
    }
}
