// Cards P4-DL-30 / 31: games/deadline/game.gd bot helpers -> port/core/Deadline/DeadlineBots.Wants.cs, DeadlineBots.Goals.cs,
// against golden/deadline_bots (tools/port_export/deadline_bots.gd, card P4-DL-21). Needs cards 03, 04, 05 and 12 (WalkCell).
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public sealed class BotSpotSeams : DlSeams
    {
        readonly List<object?[]> _log;
        public BotSpotSeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }
        public override Vector2 BotSpot(string bid)
        {
            _log.Add(new object?[] { "bot_spot", bid });
            return new Vector2(bid.Length - 10f, -2f);
        }
    }

    public class DeadlineBotTests
    {
        static object Goal(BotGoal? g) => g.HasValue ? new object[] { DlJson.V2(g.Value.Spot), g.Value.Bid } : new object[0];

        [Test]
        public void Helpers() => Golden.Run("deadline_bots", "helpers", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new BotSpotSeams(r, rig.Log);
            rig.Host.Lab = "";
            rig.Crowd.Grid = r.Grid;
            s.RoundNo = i.Int("round");
            s.Power = i.Bool("power");
            s.Box.Spot = i.Int("box_spot");
            s.Perks = Floor.ClassicPerks();
            var doors = i.IntList("doors");
            s.DoorPaid = Enumerable.Range(0, Floor.Doors.Length).Select(d => doors.Contains(d) ? -1 : 0).ToList();
            s.RoomOpen = Enumerable.Range(0, Floor.Rooms.Length).Select(x => x == (int)Room.Farm).ToList();
            foreach (int d in doors)
            {
                r.Grid.SetDoor(d, true);
                s.RoomOpen[Floor.Doors[d].RoomA] = true;
                s.RoomOpen[Floor.Doors[d].RoomB] = true;
            }
            s.Boards = Enumerable.Repeat(i.Int("boards"), Floor.Windows.Length).ToList();
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                rig.Host.AddBody(pid, DlJson.ToV3(row.Get("pos")));
                if (pid < 940)
                    rig.Host.Peers.Add(pid);
                var ps = r.PState(pid);
                ps.Money = row.Long("money");
                foreach (var w in row.Get("slots").EnumerateArray().Skip(1))
                    ps.Slots.Add(new DlWeapon { W = w.Str(0), Ammo = w.Int(1), Res = w.Int(2), Up = w[3].GetBoolean() });
                ps.Perks = row.StrList("perks");
            }
            var zeds = new List<DlZed>();
            foreach (var e in i.Get("zeds").EnumerateArray())
            {
                var z = new DlZed { Id = e.Int("id"), K = e.Int("k"), X = e.Double("x"), Z = e.Double("z"), Y = e.Double("y"), St = e.Int("st"),
                    E = new DlEntry { Kind = e.Get("e").Str("kind"), Win = e.Get("e").Int("w") } };
                rig.Crowd.Z[z.Id] = z;
                zeds.Add(z);
            }
            var pts = i.Get("points").EnumerateArray().Select(DlJson.ToV2).ToList();
            var s0 = s.Pl.Values()[0];
            var W = DeadlineTables.Weapons.Keys();
            var PK = DeadlineTables.PerkInfos.Keys();
            var o = new Dictionary<string, object>
            {
                ["gun_score"] = s0.Slots.Select(DeadlineRules.GunScore).ToList(),
                ["dry"] = s0.Slots.Select(DeadlineRules.Dry).ToList(),
                ["owns"] = W.Select(w => DeadlineRules.Owns(s0, w)).ToList(),
                ["wants"] = W.Concat(PK).Concat(new[] { "BOX", "COPIER" }).Select(x => r.BotWants(s0, x)).ToList(),
                ["perk_index"] = PK.Concat(new[] { "NOPE" }).Select(r.PerkIndex).ToList(),
                ["room_of_pos"] = pts.Select(r.RoomOfPos).ToList(),
                ["bot_window"] = pts.Select(r.BotWindow).ToList(),
                ["nearest_z"] = pts.Select(v => new[] { r.NearestZ(v, 8.0), r.NearestZ(v, 30.0, true) }).ToList(),
                ["z_spot"] = zeds.Select(z => DlJson.V2(DeadlineRules.ZSpot(z))).ToList(),
                ["door_side"] = Enumerable.Range(0, Floor.Doors.Length).Select(d => new object[] { DlJson.V2(r.DoorSide(d, Floor.Doors[d].RoomA)),
                    DlJson.V2(r.DoorSide(d, Floor.Doors[d].RoomB)), Goal(r.BotDoor(d)) }).ToList(),
                ["box_door"] = r.BotBoxDoor(),
                ["go"] = Enumerable.Range(0, 8).Select(j => DlJson.V2(r.BotGo(pts[j], pts[(j + 3) % 12]))).ToList(),
                ["flee"] = new[] { DlJson.V2(r.BotFlee(pts[0], pts[1])), DlJson.V2(r.BotFlee(pts[2], pts[2])) },
                ["nade_ok"] = new[] { r.BotNadeOk(pts[0], pts[1]), r.BotNadeOk(pts[3], pts[3] + new Vector2(3f, 0f)) },
            };
            o["spend_goal"] = s.Pl.Select(kv => new object[] { kv.Key, Goal(r.BotSpendGoal(kv.Key, kv.Value)) }).ToList();
            o["train"] = s.Pl.Keys().Select(pid => new object[] { pid, r.BotRides(pid), DlJson.V2(r.BotTrain(pid, r.BotPos(pid))) }).ToList();
            o["log"] = rig.Log.ToList();
            return o;
        });
    }
}
