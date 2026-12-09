// Card 102: games/bumper/game.gd procedural floor, part A (layouts, seats, floor-plan geometry, ring symmetry) ->
// port/core/Modes/Bumper/BumperFloor.cs, against golden/bumper (tools/port_export/bumper.gd runs the real functions).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Modes.Bumper;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Modes.Bumper
{
    public class BumperFloorATests
    {
        [Test]
        public void Layout() => Golden.Run("bumper", "layout", item => new
        {
            tiles = BumperFloor.LayoutOf(item.In.Str("map"), item.In.Int("outer"))
                .Select(t => new object[] { t.Ring, ModeJson.V3(t.Origin), ModeJson.V3(t.BX), ModeJson.V3(t.BZ), ModeJson.V3(t.Size) }).ToList(),
        }, Tol.Float32);

        [Test]
        public void Seats() => Golden.Run("bumper", "seats", item => new
        {
            v = BumperFloor.Seats(item.In.Int("n"), item.In.Int("outer")).Select(ModeJson.V2).ToList(),
        }, Tol.Float32);

        [Test]
        public void Feet() => Golden.Run("bumper", "feet", item =>
        {
            string map = item.In.Str("map");
            var feet = BumperFloor.Feet(map, BumperFloor.LayoutOf(map, item.In.Int("outer")));
            var fo = new List<object>();
            foreach (var f in feet)
            {
                var r = new List<object> { f.Ring, ModeJson.V2(f.O), f.Kind, f.Area };
                if (f.Kind == "sector")
                    r.AddRange(new object[] { f.R0, f.R1, f.A0, f.A1 });
                else if (f.Kind == "rect")
                    r.AddRange(new object[] { ModeJson.V2(f.Rect.Position), ModeJson.V2(f.Rect.Size) });
                else
                    r.Add(f.R1);
                fo.Add(r);
            }
            var pts = new List<object>();
            foreach (var pt in item.Out.List("pts"))
            {
                Vector2 p = ModeJson.Vec2(pt[0]);
                int li = pt[1].GetInt32();
                pts.Add(new object[] { ModeJson.V2(p), li, BumperFloor.FootDist(feet[li], p) });
            }
            var bd = new List<object>();
            foreach (var b in item.Out.List("bumps"))
            {
                var bump = new BpBump { Kind = b[0].GetString()!, P = ModeJson.Vec2(b[1]), Tan = ModeJson.Vec2(b[2]) };
                Vector2 p = ModeJson.Vec2(b[3]);
                bd.Add(new object[] { bump.Kind, ModeJson.V2(bump.P), ModeJson.V2(bump.Tan), ModeJson.V2(p), BumperFloor.BumpDist(bump, p) });
            }
            return new { feet = fo, pts, bumps = bd, area = BumperFloor.Area(feet, new List<int>()), area_holes = BumperFloor.Area(feet, item.In.IntList("holes")) };
        }, Tol.Float32);

        [Test]
        public void Sym() => Golden.Run("bumper", "sym", item =>
        {
            string map = item.In.Str("map");
            var feet = BumperFloor.Feet(map, BumperFloor.LayoutOf(map, item.In.Int("outer")));
            int k = item.In.Int("k");
            var sym = BumperFloor.RingSym(feet, k, item.In.Int("n"));
            var orbit = sym.D >= 2 ? BumperFloor.Orbit(sym.Next.Keys().First(), sym) : new List<int>();
            return new { ids = BumperFloor.RingIds(feet, k), d = sym.D, next = sym.Next.Select(kv => new[] { kv.Key, kv.Value }).ToList(), orbit };
        }, Tol.Exact);
    }
}
