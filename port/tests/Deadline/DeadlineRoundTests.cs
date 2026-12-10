// Card P4-DL-15: games/deadline/game.gd round machine -> port/core/Deadline/DeadlineRules.Round.cs, against
// golden/deadline_round (tools/port_export/deadline_round.gd, card P4-DL-11). Needs cards 04 (entries) and 05 (PState,
// counts, picks) first.
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.Deadline
{
    /// <summary>The exporter's EXTRA shims: every call logged in its spelling.</summary>
    public sealed class LoggingSeams : DlSeams
    {
        readonly List<object?[]> _log;

        public LoggingSeams(DeadlineRules r, List<object?[]> log) : base(r) { _log = log; }

        public override void FillSquad(bool force) => _log.Add(new object?[] { "fill_squad", force });
        public override void BackToWork(int pid) { _log.Add(new object?[] { "back_to_work", pid }); R.S.Pl[pid].St = DlSt.Up; }
        public override void OpenDoor(int d, int by) => _log.Add(new object?[] { "open_door", d, by });
        public override void SetWet(bool on) => _log.Add(new object?[] { "set_wet", on });
        public override void Note(int pid, string title, string kind) => _log.Add(new object?[] { "note", pid, title, kind });
        public override void DropEffect(int k, int by) => _log.Add(new object?[] { "drop_effect", k, by });
        public override void Midnight() => _log.Add(new object?[] { "midnight" });
        public override void PastMidnight() => _log.Add(new object?[] { "past_midnight" });
        public override void ElevatorNode(bool closed) => _log.Add(new object?[] { "elevator_node", closed });
    }

    public class DeadlineRoundTests
    {
        [Test]
        public void Sessions() => Golden.Run("deadline_round", "sessions", item =>
        {
            var i = item.In;
            var rig = new DlRig();
            var r = rig.R;
            var s = rig.S;
            r.Seams = new LoggingSeams(r, rig.Log);
            rig.Host.Lab = "";
            rig.Host.ShortRounds = i.Bool("short_rounds");
            s.ShiftEnd = i.Int("shift_end");
            s.RoundNo = i.Int("round");
            s.WorkaholicBot = i.Int("workaholic");
            s.DoorPaid = Enumerable.Repeat(0, Floor.Doors.Length).ToList();
            foreach (var row in i.Get("players").EnumerateArray())
            {
                int pid = row.Int(0);
                rig.Host.AddBody(pid, DlJson.ToV3(row[2]));
                if (pid < 940)
                    rig.Host.Peers.Add(pid);
                r.PState(pid).St = (DlSt)row.Int(1);
            }
            DeadlineBasicsTests.Entries(s);
            foreach (var e in i.Get("open").EnumerateArray())
                s.RoomOpen.Add(e.GetBoolean());
            rig.Rand.Seed(i.Long("seed"));
            var rounds = new List<object>();
            for (int rr = 0; rr < 3; rr++)
            {
                r.StartRound();
                var start = new Dictionary<string, object> { ["round"] = s.RoundNo, ["stage"] = s.Stage, ["queue"] = s.Queue, ["total"] = s.RoundTotal,
                    ["fire_drill"] = s.FireDrill, ["workaholic"] = s.WorkaholicBot, ["ceo_t"] = r.CeoT, ["boss"] = r.BossRound(s.RoundNo), ["due"] = r.ElevatorDue() };
                int ticks = 0;
                while (s.Stage == "wave" && ticks < 1800)
                {
                    s.Now += 1.0 / 60.0;
                    ticks++;
                    if (ticks % 10 == 0 && rig.Crowd.Z.Count > 0)
                    {
                        s.LastKill = new Vector2(1.5f, -2.5f);
                        rig.Crowd.Kill(rig.Crowd.Z.Keys()[0], Vector2.Zero, 1, "gun");
                    }
                    if (ticks % 170 == 0 && rig.Crowd.Z.Count > 0)
                        rig.Crowd.Z.Values().Last().Stuck = 7.0;
                    r.WaveTick(1.0 / 60.0);
                }
                var pst = s.Pl.Select(kv => new object[] { kv.Key, (int)kv.Value.St, kv.Value.Nades, kv.Value.Rounds,
                    kv.Value.Best == 0 ? -1 : kv.Value.Best, kv.Value.BoardCash }).ToList();
                rounds.Add(new Dictionary<string, object>
                {
                    ["start"] = start, ["ticks"] = ticks, ["stage"] = s.Stage, ["stage_t"] = s.StageT, ["queue"] = s.Queue, ["spawned"] = s.SpawnedRound,
                    ["last_t"] = s.LastT, ["ceo"] = s.CeoId, ["elevator_t"] = s.ElevatorT, ["alive"] = rig.Crowd.Z.Count, ["seen"] = s.SeenKinds.Keys(),
                    ["drops"] = s.Drops.Select(d => new Dictionary<string, object> { ["k"] = d.K, ["pos"] = DlJson.V2(d.Pos), ["t"] = d.T }).ToList(),
                    ["players"] = pst, ["log"] = rig.Log.ToList(),
                });
                rig.Log.Clear();
                if (s.Stage != "wave")
                    s.Stage = "break";
            }
            return new Dictionary<string, object> { ["rounds"] = rounds, ["after"] = rig.Rand.Randi() };
        });
    }
}
