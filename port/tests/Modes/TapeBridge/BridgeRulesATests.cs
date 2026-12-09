// Card 92: scripts/modes/tape_bridge.gd pure parts, part A (spawns, homes, the snap planner) ->
// port/core/Modes/TapeBridge/BridgeRules.cs, against golden/tape_bridge (tools/port_export/tape_bridge.gd runs the
// real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Modes.TapeBridge;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.TapeBridge
{
    public class BridgeRulesATests
    {
        internal static void SetBasis(TbEnt e, JsonElement b)
        {
            e.BX = ModeJson.Vec(b[0]);
            e.BY = ModeJson.Vec(b[1]);
            e.BZ = ModeJson.Vec(b[2]);
        }

        [Test]
        public void Consts() => Golden.Run("tape_bridge", "consts", item => new
        {
            canal = BridgeRules.Canal, lanes = BridgeRules.Lanes, stake_dx = BridgeRules.StakeDx, pier_depth = BridgeRules.PierDepth,
            round = BridgeRules.Round, flood_at = BridgeRules.FloodAt, open_max_v = BridgeRules.OpenMaxV, grill_big = BridgeRules.GrillBig,
            grill_small = BridgeRules.GrillSmall, water_start = BridgeRules.WaterStart, zone_half = ModeJson.V3(BridgeRules.ZoneHalf),
            wall_closed = BridgeRules.WallClosed, wall_open = BridgeRules.WallOpenT, wall_warn = BridgeRules.WallWarn,
            wall_h = BridgeRules.WallH, wall_thick = BridgeRules.WallThick, wall_down_y = BridgeRules.WallDownY,
            wall_clear = BridgeRules.WallClear,
        });

        [Test]
        public void Misc() => Golden.Run("tape_bridge", "misc", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "spawn": v = ModeJson.V3(BridgeRules.SpawnPoint(i.Int("t"), i.Int("idx"))); break;
                case "zone":
                {
                    int t = i.Int("t");
                    v = new object[] { ModeJson.V3(BridgeRules.Zone(t)), BridgeRules.PileX(t), ModeJson.V3(BridgeRules.BbqHome(t, false)),
                        ModeJson.V3(BridgeRules.BbqHome(t, true)) };
                    break;
                }
                case "home": v = ModeJson.V3(BridgeRules.Home(i.Int("t"), new GodotGlobalRandom(i.Long("seed")))); break;
                case "kg": v = BridgeRules.GrillKg(i.Int("n")); break;
                case "side": v = BridgeRules.SideOf(ModeJson.Vec(i.Get("p"))); break;
                default:
                    v = BridgeRules.Taken(i.List("taken").Select(ModeJson.Vec).ToList(), ModeJson.Vec(i.Get("c")));
                    break;
            }
            return new { v };
        }, Tol.Float32);

        [Test]
        public void Plan() => Golden.Run("tape_bridge", "plan", item =>
        {
            var ents = new List<TbEnt>();
            foreach (var row in item.In.List("ents"))
            {
                var e = new TbEnt { Eid = row[1].GetInt32(), Pos = ModeJson.Vec(row[2]) };
                if (row[0].GetString() == "sock")
                    e.Sock = row[3].EnumerateArray().Select(ModeJson.Vec).ToList();
                else
                {
                    e.Span = ModeJson.Vec(row[3]);
                    SetBasis(e, row[4]);
                    e.State = row[5].GetInt32();
                }
                ents.Add(e);
            }
            var piece = new TbEnt { Eid = 999, Span = ModeJson.Vec(item.In.Get("span")), Pos = new Vector3(0, 1, 5) };
            ents.Add(piece);
            var pl = BridgeRules.Plan(ModeJson.Vec(item.In.Get("pos")), ModeJson.Vec(item.In.Get("aim")), item.In.Bool("piece") ? piece : null, ents);
            object? plan = pl == null ? null : (object)new
            {
                a = new object[] { ModeJson.V3(pl.A.P), pl.A.B.Eid, pl.A.Junk },
                b = pl.B != null ? new object[] { ModeJson.V3(pl.B.P), pl.B.B.Eid, pl.B.Junk } : null,
                basis = new[] { ModeJson.V3(pl.X), ModeJson.V3(pl.Y), ModeJson.V3(pl.Z) },
                origin = ModeJson.V3(pl.Origin),
                solid = pl.Solid,
            };
            var sockets = BridgeRules.Sockets(ents, piece).Select(s => new object[] { ModeJson.V3(s.P), s.B.Eid, s.Junk }).ToList();
            return new { plan, sockets };
        }, Tol.Exact);
    }
}
