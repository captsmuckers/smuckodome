using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-05 (part 1): player state, weapons and the small round maths of game.gd (451-491, 580-582,
    /// 626-683, 813-814, 923-933, 1001-1016, 1049-1102, 1324-1334, 1374-1390, 1418-1419, 6834-6837, 9250-9256).
    /// Golden: deadline_rules/statics, players, picks (tools/port_export/deadline_rules.gd); gate: DeadlineBasicsTests.
    /// prof_text (571-578, profiling) and unstuck_point (9241-9247, needs mode.gd's safe_spot) stay engine side.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:451-461 _pstate: the state of pid, made fresh (START_MONEY, a P9) on first use. The name is
        /// the body's pname, or pname_of(pid) without a body.</summary>
        public DlPlayer PState(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:464-467 _weapon: a full weapon.</summary>
        public static DlWeapon Weapon(string wname, bool up = false) => throw new NotImplementedException();

        /// <summary>game.gd:470-473 mag_of: magazine size (a COPY carries twice as much).</summary>
        public static int MagOf(DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:476-478 res_of.</summary>
        public static int ResOf(DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:482-484 _fill: full magazine and reserve.</summary>
        public static void Fill(DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:487-488 _full.</summary>
        public static bool Full(DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:491-492 _nslots: 2, 3 with PACKHORSE PORTER.</summary>
        public static int NSlots(DlPlayer s) => throw new NotImplementedException();

        /// <summary>game.gd:581-582</summary>
        public bool IsOver() => throw new NotImplementedException();

        /// <summary>game.gd:626-627 _is_bot (labs "smoke", "deadline_shift", "deadline_squad" drive the host too).</summary>
        public bool IsBot(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:631-635</summary>
        public bool HasUpPeople() => throw new NotImplementedException();

        /// <summary>game.gd:638-642</summary>
        public bool HasPeople() => throw new NotImplementedException();

        /// <summary>game.gd:645-650</summary>
        public int ShiftN() => throw new NotImplementedException();

        /// <summary>game.gd:657-666 CoD's round size.</summary>
        public static int CountFor(int r, int n) => throw new NotImplementedException();

        /// <summary>game.gd:670-671</summary>
        public static int CapFor(int n) => throw new NotImplementedException();

        /// <summary>game.gd:675-676</summary>
        public static double SpawnDelay(int r) => throw new NotImplementedException();

        /// <summary>game.gd:679-683</summary>
        public static double HpFor(int r) => throw new NotImplementedException();

        /// <summary>game.gd:813-814 inside the elevator car.</summary>
        public static bool InCab(Vector3 pos) => throw new NotImplementedException();

        /// <summary>game.gd:923-933 "9:00 AM" .. "MIDNIGHT", "DAY 2  1:00 AM".</summary>
        public static string ClockText(int r) => throw new NotImplementedException();

        /// <summary>game.gd:1001-1016 one randf draw (none during a FIRE DRILL).</summary>
        public int PickKind() => throw new NotImplementedException();

        /// <summary>game.gd:1049-1050 every 4th hour from 5 PM: a CONTAINMENT BREACH.</summary>
        public static bool IsDrill(int r) => throw new NotImplementedException();

        /// <summary>game.gd:1056-1062</summary>
        public static double SpeedRoll(int r, double x) => throw new NotImplementedException();

        /// <summary>game.gd:1065-1066 one randf draw.</summary>
        public double PickSpeed(int k) => throw new NotImplementedException();

        /// <summary>game.gd:1070-1090 an open entry weighted toward the players (null = none open); one randf draw when
        /// there is a candidate.</summary>
        public DlEntry? PickEntry() => throw new NotImplementedException();

        /// <summary>game.gd:1093-1099 where the standing players are (bodies on the floor).</summary>
        public List<Vector2> StandingPositions() => throw new NotImplementedException();

        /// <summary>game.gd:1102-1103</summary>
        public bool OnFloor(Vector3 pos) => throw new NotImplementedException();

        /// <summary>game.gd:1324-1329 _swap (the body argument is unused).</summary>
        public void Swap(DlPlayer s) => throw new NotImplementedException();

        /// <summary>game.gd:1333-1334</summary>
        public static void CancelReload(DlPlayer s) => throw new NotImplementedException();

        /// <summary>game.gd:1374-1379 the current slot's weapon (adds a P9 to an empty list, clamps cur).</summary>
        public static DlWeapon CurWeapon(DlPlayer s) => throw new NotImplementedException();

        /// <summary>game.gd:1387-1390 the gun in your hands: the loaner while down, else the current slot.</summary>
        public static DlWeapon Held(DlPlayer s) => throw new NotImplementedException();

        /// <summary>game.gd:1418-1419</summary>
        public static bool CanReload(DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:6834-6837 a weapon code's full magazine (code &lt; 0: 0).</summary>
        public static int FullMag(int code) => throw new NotImplementedException();

        /// <summary>game.gd:9250-9256 unstuck_allowed: "" or why not (pid without a state: allowed unless riding).</summary>
        public string UnstuckAllowed(int pid) => throw new NotImplementedException();
    }
}
