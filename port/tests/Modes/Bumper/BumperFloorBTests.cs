// Card 103: games/bumper/game.gd procedural floor, part B (the seeded generator and the validator) ->
// port/core/Modes/Bumper/BumperFloor.cs, against golden/bumper variants.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Bumper;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.Bumper
{
    public class BumperFloorBTests
    {
        static object V(BpVariant? v)
        {
            if (v == null)
                return new { holes = new List<int>(), bumps = new List<object>(), order = new List<object>(), pattern = new List<object>(), d = new List<object>() };
            return new
            {
                holes = v.Holes.ToList(),
                bumps = v.Bumps.Select(b => new object[] { b.Kind, b.Tile, ModeJson.V2(b.P), ModeJson.V2(b.Tan), b.D }).ToList(),
                order = v.Order.Select(kv => new object[] { kv.Key, kv.Value.ToList() }).ToList(),
                pattern = v.Pattern.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                d = v.D.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
            };
        }

        /// <summary>A variant from its golden form (the mutated ones the exporter checked).</summary>
        static BpVariant FromJson(JsonElement e)
        {
            var v = new BpVariant { Holes = e.IntList("holes") };
            foreach (var b in e.List("bumps"))
                v.Bumps.Add(new BpBump { Kind = b[0].GetString()!, Tile = b[1].GetInt32(), P = ModeJson.Vec2(b[2]), Tan = ModeJson.Vec2(b[3]), D = b[4].GetInt32() });
            foreach (var o in e.List("order"))
                v.Order[o[0].GetInt32()] = o[1].IntList();
            foreach (var o in e.List("pattern"))
                v.Pattern[o[0].GetInt32()] = o[1].GetString()!;
            foreach (var o in e.List("d"))
                v.D[o[0].GetInt32()] = o[1].GetInt32();
            return v;
        }

        [Test]
        public void Variants() => Golden.Run("bumper", "variants", item =>
        {
            var i = item.In;
            string map = i.Str("map");
            int n = i.Int("n");
            int outer = i.Int("outer");
            var lay = BumperFloor.LayoutOf(map, outer);
            var res = BumperFloor.Variant(i.Long("seed"), map, i.Int("round"), n, outer, lay);
            var feet = BumperFloor.Feet(map, lay);
            var seats = BumperFloor.Seats(n, outer);
            var muts = i.List("muts").Select(m => BumperFloor.Check(FromJson(m), feet, seats, n, outer)).ToList();
            if (res.V == null)
                return (object)new { tries = res.Tries, fallback = res.Fallback, why = res.Why, v = V(null) };
            return new { tries = res.Tries, fallback = res.Fallback, why = res.Why, v = V(res.V), muts };
        }, Tol.Float32);
    }
}
