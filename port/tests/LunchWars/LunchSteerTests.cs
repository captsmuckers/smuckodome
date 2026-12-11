// scripts/modes/lunch_wars.gd 1424-1545 (_toys_tick, the pure half of the toys' steering) -> port/core/LunchWars/
// LunchRules.ToysTick.cs, against golden/lunch_steer (tools/port_export/lunch_steer.gd: lunch_world.gd's fake world,
// forces / impulses / the yaw rate recorded, the toys walked along by the sessions). The world replay is LunchWorldTests'.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Tests.Harness;
using W = SmuckoDome.Core.Tests.LunchWars.LunchWorldTests;

namespace SmuckoDome.Core.Tests.LunchWars
{
    public class LunchSteerTests
    {
        static (bool, object?) ExtraOp(LunchRules r, W.WEngine g, JsonElement op)
        {
            switch (op[0].GetString())
            {
                case "toys_tick":
                    r.Clock += op[1].GetDouble();
                    r.ToysTick(op[1].GetDouble());
                    r.LaterTick();
                    return (true, null);
                case "face":
                    ((W.WEnt)W.By(r, g, op[1])!).Yaw = (float)op[2].GetDouble();
                    return (true, null);
                case "glue":
                    r.Toys[W.By(r, g, op[1])!.Eid].GluedUntil = op[2].GetDouble();
                    return (true, null);
                case "toy_set" when op[2].GetString() == "hop":
                    r.Toys[W.ToyId(r, op[1].GetInt32())].Hop = op[3].GetDouble();
                    return (true, null);
                case "near_wp":
                {
                    var d0 = r.Toys[W.ToyId(r, op[1].GetInt32())];
                    var p0 = d0.Pts[d0.Wp];
                    d0.B.Position = new Vector3((float)(p0.X + op[2].GetDouble()), d0.B.Position.Y, p0.Z);
                    return (true, null);
                }
                case "walk":
                    foreach (var kv in r.Toys)
                    {
                        var d = kv.Value;
                        if (!d.B.Valid || d.U.Turret)
                            continue;
                        Vector3 goal = d.Wp < d.Pts.Count ? d.Pts[d.Wp] : LunchRules.At(1 - d.T, LunchRules.HOME);
                        Vector3 to = goal - d.B.Position;
                        to.Y = 0f;
                        if (to.LengthGd() > 0.05)
                            d.B.Position += to.Normalized() * (float)Math.Min(0.4, to.LengthGd());
                    }
                    return (true, null);
            }
            return (false, null);
        }

        [Test] public void Steer() => Golden.Run("lunch_steer", "steer", item => W.Session(item, ExtraOp, null));
    }
}
