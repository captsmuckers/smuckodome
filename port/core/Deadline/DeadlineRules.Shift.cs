using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-16: the shift's end, midnight and the wipe: game.gd:822-919 (_elevator_tick, _past_midnight, _midnight),
    /// 1105-1152 (_set_targets, _check_wipe), 370-371 (spawn_point). The seed functions of the card's range (299-357:
    /// _perks_shuffled, perk_shuffle_on, _set_seed, _send_seed, level_key) read settings, the command line and the
    /// machines' nodes: they stay with the engine mode (P4-DL-32), Floor.PerkOrder holds their pure part. _fill_squad
    /// (593-622) spawns bot bodies: engine too (P4-DL-51), behind DlSeams.FillSquad.
    /// Golden: deadline_shift/sessions (tools/port_export/deadline_shift.gd, card P4-DL-11); gate: DeadlineShiftTests.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:822-893 the elevator's countdown, spawns while it waits, the ride, overtime or the end.</summary>
        public void ElevatorTick(double dt)
        {
            S.ElevatorT -= dt;
            if (S.ElevatorT <= DeadlineTables.ElWarn && !ElWarned)
            {
                ElWarned = true;
                Host.Sound("dl_el_leave", new Vector3(0f, 2.5f, 17f), 1.6, 1.0);
            }
            int n = ShiftN();
            S.SpawnT -= dt;
            if (Crowd.Alive() < CapFor(n) && S.SpawnT <= 0.0)
            {
                S.SpawnT = Rand.RandfRange(0.5, 1.0);
                SpawnOne();
                S.Queue = 9999;
            }
            if (S.ElevatorT > 0.0)
                return;
            string when = ClockText(S.RoundNo + 1);
            var riders = new List<int>();
            foreach (var kv in S.Pl)
            {
                var p = Host.Body(kv.Key);
                var st = kv.Value.St;
                if (p != null && (st == DlSt.Up || st == DlSt.Down) && InCab(p.Pos))
                    riders.Add(kv.Key);
            }
            Host.Sound("dl_el_doors", new Vector3(0f, 1.5f, 17f), 1.4, 0.9);
            foreach (int pid in riders)
            {
                var s = S.Pl[pid];
                s.St = DlSt.Out;
                s.RodeAt = S.RoundNo;
                S.Rode[pid] = when;
                Seams.Note(pid, "CLOCKED OUT", "win");
                for (int k = 0; k < S.Rides; k++)
                    Seams.Note(pid, "OVERTIME", "fame");
                var p = Host.Body(pid);
                if (p != null)
                {
                    Host.SetEliminated(pid, true);
                    double rx = Rand.RandfRange(-4, 4);
                    double rz = Rand.RandfRange(-1.5, 1.5);
                    Host.Respawn(pid, Floor.Security + new Vector3((float)rx, 1.0f, (float)rz));
                }
            }
            foreach (int id in Crowd.Z.Keys())
            {
                var d = Crowd.Z[id];
                if (Floor.RoomAt(d.X, d.Z) == (int)Room.Cab)
                    Crowd.Kill(id, new Vector2(0f, 1f), 0, "", true);
            }
            Grid.SetDoor(Floor.Doors.Length, false);
            Seams.ElevatorNode(true);
            S.Rides += 1;
            var stayers = new List<int>();
            foreach (var kv in S.Pl)
            {
                var st = kv.Value.St;
                if (Host.Body(kv.Key) != null && (st == DlSt.Up || st == DlSt.Down || st == DlSt.Bench || st == DlSt.Hire))
                    stayers.Add(kv.Key);
            }
            if (S.Rides == 1)
            {
                S.OtCrew.Clear();
                foreach (int pid in stayers)
                    if (S.Pl[pid].St == DlSt.Up)
                        S.OtCrew.Add(pid);
            }
            var names = new List<string>();
            foreach (int pid in riders)
                names.Add(S.Pl[pid].Name);
            bool peopleStay = false;
            foreach (int pid in stayers)
                if (!IsBot(pid))
                    peopleStay = true;
            if (stayers.Count == 0 || (HasPeople() && !peopleStay))
            {
                Host.Announce(GdFormat.F("CLOCKED OUT: %d", names.Count), true);
                S.Stage = "wait";
                S.StageT = 3.0;
                return;
            }
            S.Queue = 0;
            Host.Announce("OVERTIME", true);
            S.Stage = "break";
            S.StageT = DeadlineTables.BreakT;
            if (Host.ShortRounds || Host.Lab == "smoke")
                S.StageT = 3.0;
        }

        /// <summary>game.gd:898-904</summary>
        public void PastMidnight()
        {
            foreach (var kv in S.Pl)
            {
                if (Host.Body(kv.Key) != null && (kv.Value.St == DlSt.Up || kv.Value.St == DlSt.Down))
                {
                    Seams.Note(kv.Key, "WORKAHOLIC", "shame");
                    kv.Value.Workaholic = true;
                }
            }
            Host.Announce("MIDNIGHT", true);
        }

        /// <summary>game.gd:907-919</summary>
        public void Midnight()
        {
            foreach (var kv in S.Pl)
            {
                int pid = kv.Key;
                if (Host.Body(pid) != null && (kv.Value.St == DlSt.Up || kv.Value.St == DlSt.Down))
                {
                    kv.Value.St = DlSt.Out;
                    S.Rode[pid] = "MIDNIGHT";
                    Seams.Note(pid, "CLOCKED OUT", "win");
                    for (int k = 0; k < S.Rides; k++)
                        Seams.Note(pid, "OVERTIME", "fame");
                    Seams.Note(pid, "WORKAHOLIC", "shame");
                    kv.Value.Workaholic = true;
                }
            }
            Host.Announce("MIDNIGHT", true);
            S.Stage = "wait";
            S.StageT = 3.0;
        }

        /// <summary>game.gd:1105-1111 crowd.targets = standing players on the floor (the list is cleared and refilled:
        /// CrowdSim.Targets in the mode).</summary>
        public void SetTargets(List<(int Pid, Vector2 Pos)> targets)
        {
            targets.Clear();
            foreach (var kv in S.Pl)
            {
                var p = Host.Body(kv.Key);
                if (p != null && kv.Value.St == DlSt.Up && OnFloor(p.Pos))
                    targets.Add((kv.Key, new Vector2(p.Pos.X, p.Pos.Z)));
            }
        }

        /// <summary>game.gd:1114-1152 (the deadline_down lab's lab_m flag is left to the lab).</summary>
        public void CheckWipe()
        {
            if (S.Stage == "wait" || S.Stage == "over" || S.RoundNo < 1)
                return;
            if (S.Fillers.Count > 0)
            {
                bool clients = false;
                foreach (var b in Host.Players())
                    if (Host.IsPeer(b.Pid) && !S.Fillers.Contains(b.Pid))
                        clients = true;
                if (!clients)
                {
                    S.Stage = "wait";
                    S.StageT = 1.0;
                    return;
                }
            }
            int present = 0;
            int standing = 0;
            foreach (var kv in S.Pl)
            {
                if (Host.Body(kv.Key) == null)
                    continue;
                var st = kv.Value.St;
                if (st == DlSt.Out)
                    continue;
                present += 1;
                if (st == DlSt.Up)
                    standing += 1;
            }
            if (present > 0 && standing == 0)
            {
                S.LaidOff = true;
                if (S.Rides > 0)
                {
                    foreach (int pid in S.OtCrew)
                        if (S.Pl.Has(pid) && S.Pl[pid].St != DlSt.Out)
                            Seams.Note(pid, "LEFT BEHIND", "shame");
                    if (S.LastDown != 0 && S.Pl.Has(S.LastDown))
                    {
                        Seams.Note(S.LastDown, "WORKAHOLIC", "shame");
                        S.Pl[S.LastDown].Workaholic = true;
                    }
                }
                Host.Announce("LAID OFF", true);
                S.Stage = "wait";
                S.StageT = 4.0;
            }
        }

        /// <summary>game.gd:370-371</summary>
        public static Vector3 SpawnPoint(int pid, int idx)
            => Floor.Start + new Vector3((float)((idx % 8) * 1.2 - 4.2), 0.2f, (float)(-0.7 + ((idx / 8) % 2) * 1.2));
    }
}
