// Card P4-DL-27: games/deadline/game.gd buying -> port/core/Deadline/DeadlineRules.Buys.cs, against golden/deadline_buys
// (tools/port_export/deadline_buys.gd). Needs cards 03, 04, 05 (PState, Weapon, Fill, Full, NSlots, ShiftN) and 06 first.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public sealed class BuySeams : DlSeams
    {
        readonly List<object?[]> _log;
        public BuySeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }
        public override void Nope(int pid, string text) => _log.Add(new object?[] { "nope", pid, text });
        public override void DoorNode(int d, bool closed) => _log.Add(new object?[] { "door_node", d, closed });
    }

    public class DeadlineBuysTests
    {
        [Test]
        public void Sessions() => Golden.Run("deadline_buys", "sessions", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new BuySeams(r, rig.Log);
            rig.Host.Lab = "";
            s.Power = i.Bool("power");
            s.Perks = Floor.ClassicPerks();
            s.DoorPaid = Enumerable.Repeat(0, Floor.Doors.Length).ToList();
            s.RoomOpen = Enumerable.Range(0, Floor.Rooms.Length).Select(x => x == (int)Room.Farm).ToList();
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                rig.Host.AddBody(pid, new System.Numerics.Vector3(0f, 1f, 0f));
                var ps = r.PState(pid);
                ps.Money = row.Long("money");
                foreach (var w in row.Get("slots").EnumerateArray().Skip(1))
                    ps.Slots.Add(new DlWeapon { W = w.Str(0), Ammo = w.Int(1), Res = w.Int(2), Up = w[3].GetBoolean() });
                ps.Nades = row.Int("nades");
            }
            var steps = new List<object>();
            foreach (var op in i.Get("ops").EnumerateArray())
            {
                switch (op.Str(0))
                {
                    case "door": r.PayDoor(op.Int(1), op.Int(2)); break;
                    case "perk": r.BuyPerk(op.Int(1), op.Int(2)); break;
                    case "power": r.PowerOn(op.Int(1)); break;
                    case "wall": r.BuyWall(op.Int(1), op.Int(2)); break;
                    case "give": r.GiveWeapon(s.Pl[op.Int(1)], op.Str(2), op[3].GetBoolean()); break;
                    default: r.OpenDoor(op.Int(1), 0); break;
                }
                steps.Add(new Dictionary<string, object?>
                {
                    ["players"] = s.Pl.Select(kv => new object?[] { kv.Key, kv.Value.Money, kv.Value.Chipped, kv.Value.Perks.ToList(), kv.Value.Max,
                        kv.Value.Hp, kv.Value.Nades, kv.Value.Slots.Select(w => new object[] { w.W, w.Ammo, w.Res, w.Up }).ToList(), kv.Value.Cur,
                        kv.Value.Rl, kv.Value.Power }).ToList(),
                    ["door_paid"] = s.DoorPaid.ToList(), ["room_open"] = s.RoomOpen.ToList(), ["power"] = s.Power,
                    ["walkable"] = r.Grid.Open.Sum(), ["perks_bought"] = s.StatPerks, ["log"] = rig.Log.ToList(),
                });
                rig.Log.Clear();
            }
            return new Dictionary<string, object> { ["steps"] = steps };
        });
    }
}
