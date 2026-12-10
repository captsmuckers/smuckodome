// Card P4-DL-16: games/deadline/game.gd shift end / midnight / wipe -> port/core/Deadline/DeadlineRules.Shift.cs, against
// golden/deadline_shift (tools/port_export/deadline_shift.gd, card P4-DL-11). Needs cards 04, 05 and 15 (SpawnOne) first.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    public class DeadlineShiftTests
    {
        [Test]
        public void Sessions() => Golden.Run("deadline_shift", "sessions", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new LoggingSeams(r, rig.Log);
            rig.Host.Lab = "";
            s.RoundNo = i.Int("round");
            s.Rides = i.Int("rides");
            s.Stage = "elevator";
            s.ElevatorT = 12.0;
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int(0);
                if (row[1].GetBoolean())
                    rig.Host.AddBody(pid, DlJson.ToV3(row[2]));
                if (row[3].GetBoolean())
                    rig.Host.Peers.Add(pid);
                if (row[4].GetBoolean())
                    s.Fillers.Add(pid);
                r.PState(pid).St = (DlSt)row.Int(5);
            }
            s.LastDown = i.Int("last_down");
            DeadlineBasicsTests.Entries(s);
            foreach (var e in i.Get("open").EnumerateArray())
                s.RoomOpen.Add(e.GetBoolean());
            if (i.Bool("cab_zed"))
                rig.Crowd.Z[500] = new DlZed { Id = 500, K = 0, X = 0.5, Z = 19.0 };
            var targets = new List<(int Pid, Vector2 Pos)>();
            rig.Rand.Seed(i.Long("seed"));
            var steps = new List<object>();
            foreach (var op in i.Get("ops").EnumerateArray())
            {
                switch (op.Str(0))
                {
                    case "elevator":
                        s.Stage = "elevator";
                        double t = 0.0;
                        while (t < op.Double(1) && s.Stage == "elevator")
                        {
                            s.Now += 1.0 / 60.0;
                            t += 1.0 / 60.0;
                            r.ElevatorTick(1.0 / 60.0);
                        }
                        break;
                    case "midnight": r.Midnight(); break;
                    case "past_midnight": r.PastMidnight(); break;
                    case "wipe": r.CheckWipe(); break;
                    case "targets": r.SetTargets(targets); break;
                    default: s.Pl[op.Int(1)].St = (DlSt)op.Int(2); break;
                }
                steps.Add(new Dictionary<string, object>
                {
                    ["stage"] = s.Stage, ["stage_t"] = s.StageT, ["queue"] = s.Queue, ["rides"] = s.Rides, ["elevator_t"] = s.ElevatorT,
                    ["rode"] = s.Rode.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value), ["ot_crew"] = s.OtCrew.ToList(),
                    ["laid_off"] = s.LaidOff,
                    ["players"] = s.Pl.Select(kv => new object[] { kv.Key, (int)kv.Value.St, kv.Value.RodeAt == 0 ? -1 : kv.Value.RodeAt, kv.Value.Workaholic }).ToList(),
                    ["targets"] = targets.Select(x => new object[] { x.Pid, DlJson.V2(x.Pos) }).ToList(), ["log"] = rig.Log.ToList(),
                });
                rig.Log.Clear();
            }
            var pts = Enumerable.Range(0, 21).Select(idx => DlJson.V3(DeadlineRules.SpawnPoint(1, idx))).ToList();
            return new Dictionary<string, object> { ["steps"] = steps, ["spawn_points"] = pts, ["after"] = rig.Rand.Randi() };
        });
    }
}
