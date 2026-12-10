// Card P4-DL-19: games/deadline/game.gd crowd callbacks -> port/core/Deadline/DeadlineRules.CrowdHooks.cs, against
// golden/deadline_hooks (tools/port_export/deadline_hooks.gd, card P4-DL-11). Needs cards 03, 04, 05, 12 (WalkCell) and
// 17 (Hurt) first.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineCrowdHookTests
    {
        [Test]
        public void Sessions() => Golden.Run("deadline_hooks", "sessions", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            rig.Host.Lab = "";
            rig.Host.Dedicated = i.Bool("dedicated");
            rig.Crowd.Grid = r.Grid;
            foreach (int d in i.IntList("doors"))
                r.Grid.SetDoor(d, true);
            s.Boards = Enumerable.Repeat(Floor.BoardsPerWindow, Floor.Windows.Length).ToList();
            foreach (var e in i.Get("open").EnumerateArray())
                s.RoomOpen.Add(e.GetBoolean());
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int(0);
                rig.Host.AddBody(pid, DlJson.ToV3(row[1])).Eliminated = row[2].GetBoolean();
                if (pid < 940)
                    rig.Host.Peers.Add(pid);
                var ps = r.PState(pid);
                ps.St = (DlSt)row.Int(3);
                ps.HitT = 9.0;
            }
            var zj = i.Get("zed");
            var z = new DlZed
            {
                Id = zj.Int("id"), K = zj.Int("k"), X = zj.Double("x"), Z = zj.Double("z"), Y = zj.Double("y"), Yaw = zj.Double("yaw"),
                R = zj.Double("r"), Tgt = zj.Int("tgt"), Max = zj.Double("max"), DmgGrab = zj.Double("dmg_grab"), Dir = DlJson.ToV2(zj.Get("dir")),
                E = new DlEntry { Kind = zj.Get("e").Str("kind"), Win = zj.Get("e").Int("w") },
            };
            rig.Crowd.Z[z.Id] = z;
            rig.Rand.Seed(i.Long("seed"));
            var steps = new List<object>();
            foreach (var op in i.Get("ops").EnumerateArray())
            {
                object? ret = null;
                switch (op.Str(0))
                {
                    case "tear_board": r.TearBoard(op.Int(2), z); break;
                    case "landed": r.CrowdLanded(z); break;
                    case "attack": r.CrowdAttack(z); break;
                    case "swipe": r.CrowdSwipe(z); break;
                    case "pop": r.CrowdPop(z, op.Int(1)); rig.Crowd.Z[z.Id] = z; break;
                    case "reply_all": r.ReplyAll(z, op.Int(1)); break;
                    case "grab_start": ret = r.CrowdGrabStart(z, op.Int(1)); break;
                    case "grab_tick":
                        var rs = new List<bool>();
                        for (int t = 0; t < 30; t++)
                            rs.Add(r.CrowdGrabTick(z, 1.0 / 10.0));
                        ret = rs;
                        break;
                    case "charge_start": r.CrowdChargeStart(z); break;
                    case "charge_hits": r.CrowdChargeHits(z); break;
                    case "crash": r.CrowdCrash(z); break;
                    default: r.CrowdLegless(z); break;
                }
                steps.Add(new Dictionary<string, object?>
                {
                    ["ret"] = ret, ["boards"] = s.Boards.ToList(),
                    ["players"] = s.Pl.Select(kv => new object[] { kv.Key, (int)kv.Value.St, kv.Value.Hp, kv.Value.GrabbedBy, kv.Value.Blame }).ToList(),
                    ["swipes"] = s.Swipes, ["hurt_kind"] = r.HurtKind,
                    ["zed"] = new Dictionary<string, object?>
                    {
                        ["x"] = z.X, ["z"] = z.Z, ["yaw"] = z.Yaw ?? 0.0, ["grab"] = z.Grab, ["dmg_grab"] = z.DmgGrab,
                        ["drag_to"] = z.DragTo.HasValue ? DlJson.V2(z.DragTo.Value) : null, ["drag_t"] = z.DragT,
                        ["hit"] = z.Hit.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value),
                    },
                    ["log"] = rig.Log.ToList(),
                });
                rig.Log.Clear();
            }
            return new Dictionary<string, object> { ["steps"] = steps, ["after"] = rig.Rand.Randi() };
        });
    }
}
