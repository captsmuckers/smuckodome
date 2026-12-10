using System;
using System.Numerics;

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
        public void ElevatorTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:898-904</summary>
        public void PastMidnight() => throw new NotImplementedException();

        /// <summary>game.gd:907-919</summary>
        public void Midnight() => throw new NotImplementedException();

        /// <summary>game.gd:1105-1111 crowd.targets = standing players on the floor (the list is cleared and refilled:
        /// CrowdSim.Targets in the mode).</summary>
        public void SetTargets(System.Collections.Generic.List<(int Pid, Vector2 Pos)> targets) => throw new NotImplementedException();

        /// <summary>game.gd:1114-1152 (the deadline_down lab's lab_m flag is left to the lab).</summary>
        public void CheckWipe() => throw new NotImplementedException();

        /// <summary>game.gd:370-371</summary>
        public static Vector3 SpawnPoint(int pid, int idx) => throw new NotImplementedException();
    }
}
