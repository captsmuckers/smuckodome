// Cards P4-DL-03 (Tables) and P4-DL-04 (Helpers, Rules): the rest of games/deadline/floor.gd -> port/core/Deadline/
// Floor.Tables.cs, Floor.Rules.cs, against golden/deadline_floor2 (tools/port_export/deadline_floor2.gd, card P4-DL-02).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineFloorTests
    {
        internal static float[] V2(Vector2 v) => new[] { v.X, v.Y };
        internal static float[] V3(Vector3 v) => new[] { v.X, v.Y, v.Z };
        static float[] C(Rgba c) => new[] { c.R, c.G, c.B, c.A };

        static List<object> Window(WindowRow w)
        {
            var o = new List<object> { w.Room, w.Axis, w.Coord, w.Along };
            if (w.Out.HasValue)
                o.Add(w.Out.Value);
            return o;
        }

        static object[] Spot(SpotRow s) => new object[] { s.Room, s.X, s.Z };
        static object[] Buy(BuyRow b) => new object[] { b.Name, b.Room, b.X, b.Z, b.Yaw };

        static Dictionary<string, T> Dict<T>(GdDict<string, T> d)
        {
            var o = new Dictionary<string, T>();
            foreach (var kv in d)
                o[kv.Key] = kv.Value;
            return o;
        }

        [Test]
        public void Tables() => Golden.Run("deadline_floor2", "tables", item => new Dictionary<string, object>
        {
            ["SHORT"] = Dict(Floor.Short),
            ["WINDOWS"] = Floor.Windows.Select(Window).ToList(),
            ["BOARDS"] = Floor.BoardsPerWindow,
            ["VENTS"] = Floor.Vents.Select(Spot).ToList(),
            ["STAIRS"] = Spot(Floor.Stairs),
            ["CUBES"] = Floor.Cubes,
            ["TALL"] = Floor.TallRows.Select(t => new object[] { t.X0, t.X1, t.Z0, t.Z1, t.Height, C(t.Color) }).ToList(),
            ["WALLBUYS"] = Floor.WallBuys.Select(Buy).ToList(),
            ["PERKS"] = Floor.Perks.Select(Buy).ToList(),
            ["PERK_SHORT"] = Dict(Floor.PerkShort),
            ["GUN_SHORT"] = Dict(Floor.GunShort),
            ["TRAP_SHORT"] = Floor.TrapShort,
            ["PERK_COL"] = Floor.PerkCol.ToDictionary(kv => kv.Key, kv => C(kv.Value)),
            ["BREAKER"] = V2(Floor.Breaker),
            ["COPIER"] = V2(Floor.Copier),
            ["BOX_SPOTS"] = Floor.BoxSpots.Select(Spot).ToList(),
            ["TRAPS"] = Floor.Traps.Select(t => new object[] { t.Name, t.Room, t.PanelX, t.PanelZ, t.ZoneX, t.ZoneZ, t.ZoneR }).ToList(),
            ["SHAFT_LO"] = V2(Floor.ShaftLo),
            ["SHAFT_HI"] = V2(Floor.ShaftHi),
            ["PA_MIC"] = V2(Floor.PaMic),
            ["CAB_LO"] = V2(Floor.CabLo),
            ["CAB_HI"] = V2(Floor.CabHi),
            ["BALCONY_Y"] = Floor.BalconyY,
            ["BALCONY_LO"] = V2(Floor.BalconyLo),
            ["BALCONY_HI"] = V2(Floor.BalconyHi),
            ["SECURITY"] = V3(Floor.Security),
            ["LOBBY"] = V3(Floor.Lobby),
            ["START"] = V3(Floor.Start),
            ["JUNK"] = Floor.Junk.Select(j => new object[] { j.Name, j.Model, V3(j.Size), j.Mass, j.Room, j.X, j.Z }).ToList(),
            ["ELEVATOR_DOOR"] = new object[] { Floor.ElevatorDoor.Name, Floor.ElevatorDoor.Price, Floor.ElevatorDoor.RoomA,
                Floor.ElevatorDoor.RoomB, Floor.ElevatorDoor.Axis, Floor.ElevatorDoor.Coord, Floor.ElevatorDoor.From, Floor.ElevatorDoor.To },
            ["FARM_CEIL"] = Floor.FarmCeil,
            ["WALL_H"] = Floor.WallH,
            ["DEBRIS_D"] = Floor.DebrisD,
            ["LO"] = V2(Floor.Lo),
            ["HI"] = V2(Floor.Hi),
            ["BOX_START_MAX"] = Floor.BoxStartMax,
            ["PERK_SHUFFLE"] = Floor.PerkShuffle,
            ["PERK_CORE"] = Floor.PerkCore,
            ["PERK_CORE_MAX"] = Floor.PerkCoreMax,
            ["PERK_TRIES"] = Floor.PerkTries,
        }, Tol.Exact);

        [Test]
        public void Helpers() => Golden.Run("deadline_floor2", "helpers", item =>
        {
            if (item.In.Has("room"))
            {
                int r = item.In.Int("room");
                return new Dictionary<string, object> { ["center"] = V2(Floor.RoomCenter(r)), ["short"] = Floor.ShortName(r), ["ceiling"] = Floor.CeilingY(r) };
            }
            if (item.In.Has("door"))
            {
                int d = item.In.Int("door");
                var row = d < Floor.Doors.Length ? Floor.Doors[d] : Floor.ElevatorDoor;
                return new Dictionary<string, object> { ["center"] = V2(Floor.DoorCenter(row)), ["far_pos"] = Floor.DoorFarRoom(row, 1.0),
                    ["far_neg"] = Floor.DoorFarRoom(row, -1.0) };
            }
            if (item.In.Has("window"))
                return new Dictionary<string, object> { ["geo"] = Floor.WindowGeo(item.In.Int("window")).Select(V2).ToList() };
            int k = item.In.Int("line");
            var line = k < Floor.Walls.Length ? Floor.Walls[k] : Floor.Outer[k - Floor.Walls.Length];
            return new Dictionary<string, object> { ["gaps"] = Floor.GapsFor(line) };
        }, Tol.Exact);

        [Test]
        public void Rules() => Golden.Run("deadline_floor2", "rules", item =>
        {
            if (item.In.Has("from"))
            {
                int mx = item.In.Int("max");
                var c = mx < 0 ? Floor.DoorCosts(item.In.Int("from")) : Floor.DoorCosts(item.In.Int("from"), mx);
                return new Dictionary<string, object> { ["costs"] = c };
            }
            if (item.In.Has("spots"))
                return new Dictionary<string, object> { ["spots"] = Floor.BoxStartSpots(), ["classic"] = Floor.ClassicPerks() };
            if (item.In.Has("seed"))
            {
                long s = item.In.Long("seed");
                var po = Floor.PerkOrder(s, true);
                var pf = Floor.PerkOrder(s, false);
                return new Dictionary<string, object> { ["box"] = Floor.BoxStart(s), ["perks"] = po.Names, ["tries"] = po.Tries,
                    ["fixed"] = pf.Names, ["fixed_tries"] = pf.Tries };
            }
            return new Dictionary<string, object> { ["why"] = Floor.PerkOrderOk(item.In.StrList("names")) };
        }, Tol.Exact);
    }
}
