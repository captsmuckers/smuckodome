// Card P4-DL-29: games/deadline/game.gd bot_input / _bot_input_raw -> port/core/Deadline/DeadlineBots.Input.cs, against
// golden/deadline_botinput (tools/port_export/deadline_botinput.gd). The engine half (world-button presses, the pie
// pile, buttons.aim_at, button spots) is logged by BotInputSeams exactly as the exporter's shims log it; the bot brain's
// skill is 0.5. Needs cards 03, 04, 05, 12 (WalkCell), 30 and 31 first.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public sealed class BotInputSeams : DlSeams
    {
        readonly List<object?[]> _log;
        public BotInputSeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }

        public override Vector2 BotSpot(string bid)
        {
            _log.Add(new object?[] { "bot_spot", bid });
            return new Vector2(bid.Length - 10f, -2f);
        }

        public override void BotPress(int pid, DlPlayer s, string bid) => _log.Add(new object?[] { "press", pid, bid });

        public override DlBotInput BotHeckle(DlBody p, double t)
        {
            _log.Add(new object?[] { "heckle", p.Pid });
            R.BWhy = "heckle";
            return new DlBotInput { M = new Vector2(0.5f, 0f), A = new Vector3(0f, 0f, 1f), B = 2 };
        }

        public override void AimAt(int pid, string key) => _log.Add(new object?[] { "aim_at", pid, key });
        public override double BotSkill(int pid) => 0.5;
        public override bool LabStays(int pid) => false;
    }

    public class DeadlineBotInputTests
    {
        [Test]
        public void Sessions() => Golden.Run("deadline_botinput", "sessions", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new BotInputSeams(r, rig.Log);
            rig.Host.Lab = i.Str("lab");
            rig.Crowd.Grid = r.Grid;
            s.RoundNo = i.Int("round");
            s.Power = i.Bool("power");
            s.Box.Spot = i.Int("box_spot");
            s.Box.State = i.Get("box").Str("state");
            s.Box.Owner = i.Get("box").Int("owner");
            s.Box.Item = i.Get("box").Str("item");
            s.Copier.State = i.Get("copier").Str("state");
            s.Copier.Owner = i.Get("copier").Int("owner");
            s.Stage = i.Str("stage");
            s.WorkaholicBot = i.Int("workaholic");
            s.Now = i.Double("now");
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
            s.Traps[0].State = i.Str("trap0");
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int("pid");
                var b = rig.Host.AddBody(pid, DlJson.ToV3(row.Get("pos")));
                b.AimFlat = DlJson.ToV3(row.Get("aim"));
                if (pid < 940)
                    rig.Host.Peers.Add(pid);
                else
                    rig.Host.Bots.Add(pid);
                var ps = r.PState(pid);
                ps.St = (DlSt)row.Int("st");
                ps.Money = row.Long("money");
                ps.Slots.Clear();
                foreach (var w in row.Get("slots").EnumerateArray())
                    ps.Slots.Add(new DlWeapon { W = w.Str(0), Ammo = w.Int(1), Res = w.Int(2), Up = w[3].GetBoolean() });
                ps.Cur = row.Int("cur");
                ps.Perks = row.StrList("perks");
                ps.Nades = row.Int("nades");
                ps.NadeCd = row.Double("nade_cd");
                ps.Rl = row.Double("rl");
                ps.Spins = row.Int("spins");
                ps.FreeSpin = row.Int("free_spin");
            }
            foreach (var dr in i.Get("drops").EnumerateArray())
                s.Drops.Add(new DlDrop { K = dr.Int("k"), Pos = DlJson.ToV2(dr.Get("pos")), T = 20.0 });
            foreach (var e in i.Get("zeds").EnumerateArray())
            {
                var z = new DlZed { Id = e.Int("id"), K = e.Int("k"), X = e.Double("x"), Z = e.Double("z"), Y = e.Double("y"), St = e.Int("st"),
                    E = new DlEntry { Kind = e.Get("e").Str("kind"), Win = e.Get("e").Int("w") } };
                rig.Crowd.Z[z.Id] = z;
            }
            var pids = s.Pl.Keys();
            var steps = new List<object>();
            for (int step = 0; step < 8; step++)
            {
                s.Now += 0.37;
                double t = 3.0 + step * 0.37 + (item.Index % 5) * 0.11;
                foreach (int pid in pids)
                {
                    var o = r.BotInput(pid, t);
                    object?[] row = o == null ? new object?[] { pid, null }
                        : new object?[] { pid, DlJson.V2(o.M), DlJson.V3(o.A), o.B };
                    var mem = r.BotMem.TryGetValue(pid, out var bm) ? bm.ToDictionary(kv => kv.Key, kv => (object)kv.Value) : new Dictionary<string, object>();
                    steps.Add(new Dictionary<string, object?>
                    {
                        ["step"] = step, ["in"] = row, ["why"] = r.BWhy, ["cur"] = s.Pl[pid].Cur, ["mem"] = mem, ["log"] = rig.Log.ToList(),
                    });
                    rig.Log.Clear();
                }
            }
            return new Dictionary<string, object> { ["steps"] = steps };
        });
    }
}
