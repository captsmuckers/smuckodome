using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;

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
        public DlPlayer PState(int pid)
        {
            if (!S.Pl.Has(pid))
            {
                var p = Host.Body(pid);
                var s = new DlPlayer();
                s.Slots = new List<DlWeapon> { Weapon("P9 PISTOL") };
                s.Name = p != null ? p.PName : Host.PNameOf(pid);
                S.Pl[pid] = s;
            }
            return S.Pl[pid];
        }

        /// <summary>game.gd:464-467 _weapon: a full weapon.</summary>
        public static DlWeapon Weapon(string wname, bool up = false)
        {
            var w = new DlWeapon { W = wname, Ammo = 0, Res = 0, Up = up };
            Fill(w);
            return w;
        }

        /// <summary>game.gd:470-473 mag_of: magazine size (a COPY carries twice as much).</summary>
        public static int MagOf(DlWeapon w)
        {
            var spec = DeadlineTables.Weapons.Get(w.W, DeadlineTables.Weapons["P9 PISTOL"]);
            return spec.Mag * (spec.Mag > 0 && w.Up ? 2 : 1);
        }

        /// <summary>game.gd:476-478 res_of.</summary>
        public static int ResOf(DlWeapon w)
        {
            var spec = DeadlineTables.Weapons.Get(w.W, DeadlineTables.Weapons["P9 PISTOL"]);
            return spec.Res * (w.Up ? 2 : 1);
        }

        /// <summary>game.gd:482-484 _fill: full magazine and reserve.</summary>
        public static void Fill(DlWeapon w)
        {
            w.Ammo = MagOf(w);
            w.Res = ResOf(w);
        }

        /// <summary>game.gd:487-488 _full.</summary>
        public static bool Full(DlWeapon w)
        {
            return w.Ammo >= MagOf(w) && w.Res >= ResOf(w);
        }

        /// <summary>game.gd:491-492 _nslots: 2, 3 with PACKHORSE PORTER.</summary>
        public static int NSlots(DlPlayer s)
        {
            return DeadlineTables.Slots + (s.Perks.Contains("PACKHORSE PORTER") ? 1 : 0);
        }

        /// <summary>game.gd:581-582</summary>
        public bool IsOver()
        {
            return S.Stage == "over";
        }

        /// <summary>game.gd:626-627 _is_bot (labs "smoke", "deadline_shift", "deadline_squad" drive the host too).</summary>
        public bool IsBot(int pid)
        {
            string lab = Host.Lab;
            return !Host.IsPeer(pid) || Host.IsBot(pid) || lab == "smoke" || lab == "deadline_shift" || lab == "deadline_squad";
        }

        /// <summary>game.gd:631-635</summary>
        public bool HasUpPeople()
        {
            foreach (var kv in S.Pl)
            {
                int pid = kv.Key;
                if (kv.Value.St == DlSt.Up && Host.IsPeer(pid) && !Host.IsBot(pid) && !IsBot(pid))
                    return true;
            }
            return false;
        }

        /// <summary>game.gd:638-642</summary>
        public bool HasPeople()
        {
            foreach (var kv in S.Pl)
            {
                int pid = kv.Key;
                if (!IsBot(pid) && Host.Body(pid) != null)
                    return true;
            }
            return false;
        }

        /// <summary>game.gd:645-650</summary>
        public int ShiftN()
        {
            int n = 0;
            foreach (var kv in S.Pl)
            {
                if (Host.Body(kv.Key) != null && kv.Value.St != DlSt.Out)
                    n += 1;
            }
            return Math.Max(n, 1);
        }

        /// <summary>game.gd:657-666 CoD's round size.</summary>
        public static int CountFor(int r, int n)
        {
            double mult = Math.Max(1.0, r / 5.0);
            if (r >= 10)
                mult *= r * 0.15;
            int nn = Math.Clamp(n, 1, 8);
            double extra = nn == 1 ? 3.0 : 6.0 * (nn - 1);
            int total = (int)(24.0 + extra * mult);
            if (r >= 1 && r <= DeadlineTables.RoundRamp.Length)
                total = (int)(total * DeadlineTables.RoundRamp[r - 1]);
            return Math.Max(1, total);
        }

        /// <summary>game.gd:670-671</summary>
        public static int CapFor(int n)
        {
            return Math.Min(DeadlineTables.Cap, 12 + 4 * n);
        }

        /// <summary>game.gd:675-676</summary>
        public static double SpawnDelay(int r)
        {
            return Math.Max(DeadlineTables.SpawnMin, DeadlineTables.SpawnDelay * Math.Pow(0.95, Math.Max(r - 1, 0)));
        }

        /// <summary>game.gd:679-683</summary>
        public static double HpFor(int r)
        {
            double hp = 100.0 + 60.0 * (Math.Min(r, 8) - 1);
            if (r > 8)
                hp *= Math.Pow(1.12, r - 8);
            return hp;
        }

        /// <summary>game.gd:813-814 inside the elevator car.</summary>
        public static bool InCab(Vector3 pos)
        {
            return pos.X > Floor.CabLo.X && pos.X < Floor.CabHi.X && pos.Z > Floor.CabLo.Y && pos.Z < Floor.CabHi.Y && pos.Y < 3.0;
        }

        /// <summary>game.gd:923-933 "9:00 AM" .. "MIDNIGHT", "DAY 2  1:00 AM".</summary>
        public static string ClockText(int r)
        {
            int total = 8 + r;
            int h = total % 24;
            int day = (total - 9) / 24 + 1;
            if (h == 0)
                return "MIDNIGHT";
            string ampm = h < 12 ? "AM" : "PM";
            int h12 = h % 12;
            if (h12 == 0)
                h12 = 12;
            return (day > 1 ? GdFormat.F("DAY %d  ", (long)day) : "") + GdFormat.F("%d:00 %s", (long)h12, ampm);
        }

        /// <summary>game.gd:1001-1016 one randf draw (none during a FIRE DRILL).</summary>
        public int PickKind()
        {
            if (S.FireDrill)
                return (int)ZKind.Temp;
            int r = S.RoundNo;
            double x = Rand.Randf();
            int managers = 0;
            foreach (var kv in Crowd.Z)
            {
                if (kv.Value.K == (int)ZKind.Manager)
                    managers += 1;
            }
            if (r >= 6 && x < 0.06 && managers < 2)
                return (int)ZKind.Manager;
            if (r >= 4 && x < 0.14)
                return (int)ZKind.ItGuy;
            if (r >= 3 && x < 0.25)
                return (int)ZKind.Reply;
            return (int)ZKind.Intern;
        }

        /// <summary>game.gd:1049-1050 every 4th hour from 5 PM: a CONTAINMENT BREACH.</summary>
        public static bool IsDrill(int r)
        {
            return r >= 5 && (r - 5) % 4 == 0;
        }

        /// <summary>game.gd:1056-1062</summary>
        public static double SpeedRoll(int r, double x)
        {
            double v = 6.0 * (r - 2) + x * 35.0;
            if (v < 35.0)
                return CrowdTables.Walk * (0.9 + 0.25 * GdMath.FPosMod(x * 7.3, 1.0));
            if (v < 70.0)
                return CrowdTables.Jog * (0.95 + 0.1 * GdMath.FPosMod(x * 5.1, 1.0));
            return CrowdTables.Sprint * (0.95 + 0.1 * GdMath.FPosMod(x * 3.7, 1.0));
        }

        /// <summary>game.gd:1065-1066 one randf draw.</summary>
        public double PickSpeed(int k)
        {
            return SpeedRoll(S.RoundNo, Rand.Randf());
        }

        /// <summary>game.gd:1070-1090 an open entry weighted toward the players (null = none open); one randf draw when
        /// there is a candidate.</summary>
        public DlEntry? PickEntry()
        {
            var cands = new List<(DlEntry E, double W)>();
            double total = 0.0;
            var ps = StandingPositions();
            foreach (var e in S.Entries)
            {
                if (!S.RoomOpen[e.Room])
                    continue;
                double best = 60.0;
                foreach (var q in ps)
                    best = Math.Min(best, (double)q.DistanceTo(e.Pos));
                double wgt = 1.0 / (1.0 + best / 7.0);
                cands.Add((e, wgt));
                total += wgt;
            }
            if (cands.Count == 0)
                return null;
            double x = Rand.Randf() * total;
            foreach (var c in cands)
            {
                x -= c.W;
                if (x <= 0.0)
                    return c.E;
            }
            return cands[cands.Count - 1].E;
        }

        /// <summary>game.gd:1093-1099 where the standing players are (bodies on the floor).</summary>
        public List<Vector2> StandingPositions()
        {
            var outL = new List<Vector2>();
            foreach (var kv in S.Pl)
            {
                var p = Host.Body(kv.Key);
                if (p != null && kv.Value.St == DlSt.Up && OnFloor(p.Pos))
                    outL.Add(new Vector2(p.Pos.X, p.Pos.Z));
            }
            return outL;
        }

        /// <summary>game.gd:1102-1103</summary>
        public bool OnFloor(Vector3 pos)
        {
            return pos.Y < 3.0 && Floor.CellAt(pos.X, pos.Z) >= 0 && Grid.Room[Floor.CellAt(pos.X, pos.Z)] >= 0;
        }

        /// <summary>game.gd:1324-1329 _swap (the body argument is unused).</summary>
        public void Swap(DlPlayer s)
        {
            s.Cur = (s.Cur + 1) % s.Slots.Count;
            CancelReload(s);
            var w = CurWeapon(s);
            s.Cd = Math.Max(s.Cd, WeaponFeel.Cls(WeaponFeel.Deadline, w.W).Swap);
            s.Swaps = s.Swaps + 1;
        }

        /// <summary>game.gd:1333-1334</summary>
        public static void CancelReload(DlPlayer s)
        {
            s.Rl = 0.0;
        }

        /// <summary>game.gd:1374-1379 the current slot's weapon (adds a P9 to an empty list, clamps cur).</summary>
        public static DlWeapon CurWeapon(DlPlayer s)
        {
            var slots = s.Slots;
            if (slots.Count == 0)
                slots.Add(Weapon("P9 PISTOL"));
            s.Cur = Math.Clamp(s.Cur, 0, slots.Count - 1);
            return slots[s.Cur];
        }

        /// <summary>game.gd:1387-1390 the gun in your hands: the loaner while down, else the current slot.</summary>
        public static DlWeapon Held(DlPlayer s)
        {
            if (s.St == DlSt.Down && s.Loaner != null)
                return s.Loaner;
            return CurWeapon(s);
        }

        /// <summary>game.gd:1418-1419</summary>
        public static bool CanReload(DlWeapon w)
        {
            double rl = DeadlineTables.Weapons.TryGetValue(w.W, out var spec) ? spec.Rl : 0.0;
            return MagOf(w) > 0 && w.Ammo < MagOf(w) && w.Res > 0 && rl > 0.0;
        }

        /// <summary>game.gd:6834-6837 a weapon code's full magazine (code &lt; 0: 0).</summary>
        public static int FullMag(int code)
        {
            if (code < 0)
                return 0;
            int mag = DeadlineTables.Weapons.TryGetValue(DeadlineTables.WKeys[code % 100], out var spec) ? spec.Mag : 0;
            return mag * (code >= 100 ? 2 : 1);
        }

        /// <summary>game.gd:9250-9256 unstuck_allowed: "" or why not (pid without a state: allowed unless riding).</summary>
        public string UnstuckAllowed(int pid)
        {
            bool has = S.Pl.TryGetValue(pid, out var s);
            if (has && s.St == DlSt.Down)
                return "You're down: a teammate has to revive you.";
            if (S.Stage == "elevator" && !(has && s.St != DlSt.Up))
                return "Hold on: you're riding the elevator.";
            return "";
        }
    }
}
