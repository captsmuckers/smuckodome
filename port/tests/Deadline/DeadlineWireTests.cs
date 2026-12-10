// Card P4-DL-07: games/deadline/game.gd state packet -> port/core/Deadline/DeadlineWire.cs, against golden/deadline_wire
// (tools/port_export/deadline_wire.gd, card P4-DL-02).
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineWireTests
    {
        static object[] Box(DlBoxWire b) => new object[] { b.Spot, b.State, b.Item, b.Owner, b.T };

        static DlBox BoxIn(JsonElement e) => new DlBox
        {
            Spot = e.Int("spot"), State = e.Str("state"), T = e.Double("t"), Owner = e.Int("owner"), Item = e.Str("item"),
            Uses = e.Int("uses"), Limit = e.Int("limit"), Paid = e.Has("paid") ? e.Int("paid") : (int?)null,
        };

        [Test]
        public void Codes() => Golden.Run("deadline_wire", "codes", item =>
        {
            var i = item.In;
            if (i.Has("perks"))
            {
                int bits = DeadlineWire.PerkBits(i.StrList("perks"));
                return new Dictionary<string, object> { ["bits"] = bits, ["list"] = DeadlineWire.PerkList(bits) };
            }
            if (i.Has("list"))
                return new Dictionary<string, object> { ["list"] = i.StrList("list") };   // (an Array passes through: typed away in C#)
            if (i.Has("code"))
                return new Dictionary<string, object> { ["decode"] = DeadlineWire.WDecode(i.Int("code")) };
            var w = new DlWeapon { W = i.Str("w"), Up = i.Has("up") && i.Bool("up") };
            int code = DeadlineWire.WCode(w);
            if (!i.Has("up"))
                return new Dictionary<string, object> { ["code"] = code, ["name"] = DeadlineWire.WName(w) };
            return new Dictionary<string, object> { ["code"] = code, ["decode"] = DeadlineWire.WDecode(code), ["name"] = DeadlineWire.WName(w) };
        }, Tol.Exact);

        [Test]
        public void Pack() => Golden.Run("deadline_wire", "pack", item =>
        {
            var ps = new GdDict<int, int[]>();
            foreach (var row in item.In.Get("rows").EnumerateArray())
                ps[row.Int(0)] = row[1].IntList().ToArray();
            var packed = DeadlineWire.PackPlayers(ps);
            var un = DeadlineWire.UnpackPlayers(packed);
            var dec = DeadlineWire.DecodePlayers(un);
            return new Dictionary<string, object> { ["packed"] = packed,
                ["unpacked"] = un.Select(kv => new object[] { kv.Key, kv.Value }).ToList(),
                ["decoded"] = dec.Select(kv => new object[] { kv.Key, kv.Value }).ToList() };
        }, Tol.Exact);

        /// <summary>The exporter's server state, from "in".</summary>
        static DlRig Rig(JsonElement i)
        {
            var rig = new DlRig();
            rig.Host.Lab = "";
            rig.Host.Dedicated = i.Bool("dedicated");
            rig.Host.Peers.AddRange(i.IntList("peers"));
            var s = rig.S;
            s.Stage = i.Str("stage");
            s.StageT = i.Double("stage_t");
            s.RoundNo = i.Int("round");
            s.Queue = i.Int("queue");
            for (int k = 0; k < i.Int("alive"); k++)
                rig.Crowd.Z[k] = new DlZed { Id = k };
            s.Boards = i.IntList("boards");
            s.DoorPaid = i.IntList("door_paid");
            s.Power = i.Bool("power");
            s.Box = BoxIn(i.Get("box"));
            foreach (var e in i.Get("sale").EnumerateArray())
                s.Sale[e.Int("spot")] = BoxIn(e);
            var cp = i.Get("copier");
            s.Copier = new DlCopier { State = cp.Str("state"), T = cp.Double("t"), Owner = cp.Int("owner"), Slaps = cp.Int("slaps"),
                W = cp.Get("w").Has("w") ? DlJson.Weapon(cp.Get("w")) : null };
            s.Traps = i.Get("traps").EnumerateArray().Select(t => new DlTrap { State = t.Str("state"), T = t.Double("t"), By = t.Int("by") }).ToArray();
            s.Drops = i.Get("drops").EnumerateArray().Select(d => new DlDrop { K = d.Int("k"), Pos = DlJson.ToV2(d.Get("pos")), T = d.Double("t") }).ToList();
            s.Wet = i.Bool("wet");
            s.ElevatorT = i.Double("elevator_t");
            s.ShiftEnd = i.Int("shift_end");
            var egg = i.Get("egg");
            s.Egg = new DlEgg { Cards = egg.Int("cards"), Dropped = egg.Int("dropped"), Safe = egg.Bool("safe"), Upload = egg.Double("upload"), Done = egg.Bool("done") };
            s.DoubleT = i.Double("double_t");
            s.PinkT = i.Double("pink_t");
            s.SurplusT = i.Double("surplus_t");
            foreach (var row in i.Get("players").EnumerateArray())
            {
                s.Pl[row.Int("pid")] = new DlPlayer
                {
                    Name = "P" + row.Int("pid"), Money = row.Long("$"), Hp = row.Int("hp"), Max = row.Int("max"), St = (DlSt)row.Int("st"),
                    Bleed = row.Double("bleed"), Rev = row.Double("rev"), Cur = row.Int("cur"), Perks = row.StrList("perks"), Earn = row.Long("earn"),
                    Slots = row.Get("slots").EnumerateArray().Select(DlJson.Weapon).ToList(),
                    Rl = DlJson.IsNull(row, "rl") ? 0.0 : row.Double("rl"),
                    Nades = DlJson.IsNull(row, "nades") ? 0 : row.Int("nades"),   // (a missing "nades" reads as 0)
                    Loaner = DlJson.IsNull(row, "loaner") ? null : DlJson.Weapon(row.Get("loaner")),
                };
            }
            return rig;
        }

        internal static Dictionary<string, object?> St(DlStateMsg m)
        {
            var d = new Dictionary<string, object?>
            {
                ["s"] = m.S, ["r"] = m.R, ["t"] = m.T, ["q"] = m.Q, ["b"] = m.B.Select(x => (int)x).ToList(), ["d"] = m.D, ["p"] = m.P,
                ["pw"] = m.Pw, ["bx"] = Box(m.Bx),
            };
            if (m.Sx != null)
                d["sx"] = m.Sx.Select(Box).ToList();
            d["cp"] = m.Cp;
            d["tr"] = m.Tr;
            d["dr"] = m.Dr;
            d["wet"] = m.Wet;
            d["el"] = m.El;
            d["se"] = m.Se;
            d["egg"] = m.Egg;
            d["fx"] = m.Fx;
            return d;
        }

        [Test]
        public void State() => Golden.Run("deadline_wire", "state", item =>
        {
            var rig = Rig(item.In);
            var st = DeadlineWire.BuildState(rig.R);
            var calls = new List<object?>();
            foreach (var (pid, n) in DeadlineWire.TakeEarns(rig.R))
            {
                if (pid == 1 && !rig.Host.Dedicated)
                    calls.Add(new object[] { "c_earn", n });
                else if (pid != 1 && rig.Host.Peers.Contains(pid))
                    calls.Add(new object?[] { "rpc", pid, "_c_earn", n, null, null });
            }
            return new Dictionary<string, object> { ["st"] = St(st), ["calls"] = calls,
                ["earn_after"] = rig.S.Pl.Select(kv => new object[] { kv.Key, kv.Value.Earn }).ToList() };
        });

        [Test]
        public void ClBox() => Golden.Run("deadline_wire", "clbox", item =>
        {
            DlBoxWire Wire(JsonElement a) => new DlBoxWire(a.Int(0), a.Str(1), a.Str(2), a.Int(3), a.Double(4));
            var cl = new DlStateMsg { Bx = Wire(item.In.Get("bx")) };
            var sx = item.In.Get("sx").EnumerateArray().ToList();
            if (sx.Count > 0)
                cl.Sx = sx.Select(Wire).ToList();
            var at = Enumerable.Range(0, 8).Select(i => { var b = DeadlineWire.ClBox(cl, i); return b == null ? new object[0] : Box(b); }).ToList();
            return new Dictionary<string, object> { ["at"] = at, ["spots"] = DeadlineWire.ClBoxSpots(cl) };
        }, Tol.Exact);
    }
}
