// Card 90: games/yard_sale/game.gd pure parts, part A (the blanket ring, slots, the restock draw, blankets, steering)
// -> port/core/Modes/YardSale/YardRules.cs, against golden/yard_sale (tools/port_export/yard_sale.gd runs the real
// functions).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Modes.YardSale;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.YardSale
{
    public class YardRulesATests
    {
        [Test]
        public void Consts() => Golden.Run("yard_sale", "consts", item => new
        {
            round_t = YardRules.RoundT, half = YardRules.Half, ring_r = YardRules.RingR, ring_in = YardRules.RingIn,
            bl_gap = YardRules.BlGap, bl_r = YardRules.BlR, guard_r = YardRules.GuardR, table_size = ModeJson.V3(YardRules.TableSize),
            tables = YardRules.Tables.Select(ModeJson.V3).ToList(), slot_x = YardRules.SlotX, pedestal = ModeJson.V3(YardRules.Pedestal),
            ped_h = YardRules.PedH, corner = ModeJson.V3(YardRules.Corner), snatch_cd = YardRules.SnatchCd, settle_v = YardRules.SettleV,
            drag_per_kg = YardRules.DragPerKg, drag_max = YardRules.DragMax, restock_every = YardRules.RestockEvery,
            ev_barb = YardRules.EvBarb, ev_half = YardRules.EvHalf, ev_flamingo = YardRules.EvFlamingo, ev_rain = YardRules.EvRain,
            rain_warn = YardRules.RainWarnT, rain_len = YardRules.RainLen, soak = YardRules.Soak, barb_speed = YardRules.BarbSpeed,
            barb_buy_t = YardRules.BarbBuyT, barb_rest = YardRules.BarbRestT, gold = new[] { 1.0f, 0.78f, 0.2f },
            bot_names = YardRules.BotNames,
            kinds = YardRules.Kinds.ToDictionary(kv => kv.Key, kv => (object)new object[] { kv.Value.Name, kv.Value.Value, kv.Value.Mass,
                kv.Value.Fragility, kv.Value.Weight }),
            round_time = YardRules.RoundTime,
            half_h = YardRules.HalfH.ToDictionary(kv => kv.Key, kv => kv.Value),
        }, Tol.Float32, names: Renamed.Pawn);

        [Test]
        public void Misc() => Golden.Run("yard_sale", "misc", item =>
        {
            var i = item.In;
            object v;
            switch (i.Str("op"))
            {
                case "ring":
                    v = new object[] { ModeJson.V3(YardRules.RingPos(i.Int("i"), i.Int("n"))), ModeJson.V3(YardRules.RoundSpawn(i.Int("i"), i.Int("n"))) };
                    break;
                case "slots": v = YardRules.Slots().Select(ModeJson.V3).ToList(); break;
                case "free":
                {
                    var s = new YsState();
                    int k = 0;
                    foreach (var b in i.List("blankets"))
                        s.Blankets[10 + k++] = ModeJson.Vec(b);
                    v = ModeJson.V3(YardRules.FreeBlanketSpot(s));
                    break;
                }
                case "pick":
                {
                    var g = new GodotGlobalRandom(i.Long("seed"));
                    v = Enumerable.Range(0, 10).Select(_ => YardRules.PickKind(g)).ToList();
                    break;
                }
                case "at":
                {
                    var s = new YsState();
                    int k = 0;
                    foreach (var b in i.List("blankets"))
                        s.Blankets[10 + k++] = ModeJson.Vec(b);
                    v = YardRules.BlanketAt(s, ModeJson.Vec(i.Get("pos")));
                    break;
                }
                default:
                    v = ModeJson.V3(YardRules.Steer(ModeJson.Vec(i.Get("pos")), ModeJson.Vec(i.Get("dir")), ModeJson.Vec(i.Get("tgt"))));
                    break;
            }
            return new { v };
        }, Tol.Float32, names: Renamed.Pawn);
    }
}
