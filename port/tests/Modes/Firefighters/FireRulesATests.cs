// Card 98: scripts/modes/firefighters.gd pure parts, part A (the street's geometry, throws) ->
// port/core/Modes/Firefighters/FireRules.cs, against golden/firefighters (tools/port_export/firefighters.gd).
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Modes.Firefighters;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.Firefighters
{
    public class FireRulesATests
    {
        [Test]
        public void Consts() => Golden.Run("firefighters", "consts", item => new
        {
            round_time = FireRules.RoundTime, hp_max = FireRules.HpMax, drain_min = FireRules.DrainMin, drain_max = FireRules.DrainMax,
            front_z = FireRules.FrontZ0, depth = FireRules.Depth, width = FireRules.Width, wall_h = FireRules.WallH, fence_h = 2.6,
            room_x = FireRules.RoomX, room_y = FireRules.RoomY, neighbors = FireRules.Neighbors, hydrant_x = FireRules.HydrantX,
            hydrant_z = FireRules.HydrantZ, crate_x = FireRules.CrateX, crate_z = FireRules.CrateZ, tether = 15.0, spray_r = FireRules.SprayR,
            cat_lady_x = -17.0, basket = new[] { -17.0f, 1.25f, 0.0f }, basket_r = 0.75, cat_repair = 3.0, spray_rate = FireRules.SprayRate,
            soak_enemy = 0.8, soak_mate = 0.9, ammo_max = 3, refill_t = 0.45, throw_cd = 0.5, throw_flat = FireRules.ThrowFlat,
            throw_up = FireRules.ThrowUp, throw_aim = FireRules.ThrowAim, grow = FireRules.Grow, spread_t = FireRules.SpreadT0,
            time_left = FireRules.RoundTime,
        });

        [Test]
        public void Geo() => Golden.Run("firefighters", "geo", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "team":
                {
                    int t = i.Int("t");
                    v = new object[] { FireRules.F(t), FireRules.FrontZ(t), Enumerable.Range(0, 6).Select(k => ModeJson.V3(FireRules.Slot(t, k))).ToList(),
                        ModeJson.V3(FireRules.CratePos(t)),
                        ModeJson.V3(FireRules.HoseHome(new Vector3((float)FireRules.HydrantX[t], 0f, (float)(-FireRules.F(t) * FireRules.HydrantZ)), t)),
                        ModeJson.V3(FireRules.HomeDir(t, new Vector3(1, 1, 2))) };
                    break;
                }
                case "spawn": v = ModeJson.V3(FireRules.SpawnPoint(i.Int("t"), i.Int("idx"))); break;
                case "hoses": v = FireRules.HoseCount(i.Int("n")); break;
                default:
                {
                    var aim = ModeJson.Vec(i.Get("aim"));
                    v = new object[] { ModeJson.V3(FireRules.ThrowVel(aim)), ModeJson.V3(FireRules.HandPos(ModeJson.Vec(i.Get("pos")), aim)) };
                    break;
                }
            }
            return new { v };
        }, Tol.Float32);
    }
}
