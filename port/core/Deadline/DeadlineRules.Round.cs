using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// The calls the round machine makes into other cards' rules (and one engine node). DeadlineRules calls them through
    /// <see cref="DeadlineRules.Seams"/> so the round's golden test can log them exactly like the exporter's shims
    /// (tools/port_export/deadline_round.gd EXTRA). Each default body is filled when its card lands: FillSquad,
    /// Midnight, PastMidnight (P4-DL-16), BackToWork (P4-DL-18), SetWet (P4-DL-24), DropEffect (P4-DL-25), OpenDoor
    /// (P4-DL-27), Note (the round machine's note(): Host.Award), ElevatorNode (engine: the mode's elevator doors).
    /// </summary>
    public partial class DlSeams
    {
        protected readonly DeadlineRules R;

        public DlSeams(DeadlineRules r) { R = r; }

        /// <summary>game.gd:593 _fill_squad(force).</summary>
        public virtual void FillSquad(bool force) => throw new NotImplementedException();
        /// <summary>game.gd:3991 _back_to_work(pid).</summary>
        public virtual void BackToWork(int pid) => R.BackToWork(pid);
        /// <summary>game.gd:3613 _open_door(d, by).</summary>
        public virtual void OpenDoor(int d, int by) => R.OpenDoor(d, by);
        /// <summary>game.gd _set_wet(on) (the DECON SHOWERS trap).</summary>
        public virtual void SetWet(bool on) => R.SetWet(on);
        /// <summary>mode.gd note(pid, title, kind): a results line.</summary>
        public virtual void Note(int pid, string title, string kind) => R.Host.Award(pid, title, kind);
        /// <summary>game.gd _drop_effect(k, by).</summary>
        public virtual void DropEffect(int k, int by) => R.DropEffect(k, by);
        /// <summary>game.gd:907 _midnight().</summary>
        public virtual void Midnight() => R.Midnight();
        /// <summary>game.gd:898 _past_midnight().</summary>
        public virtual void PastMidnight() => R.PastMidnight();
        /// <summary>game.gd:803 _elevator_node(closed) (engine).</summary>
        public virtual void ElevatorNode(bool closed) { }
    }

    /// <summary>
    /// Card P4-DL-15: the round machine, game.gd:686-800 (start / end round, the elevator's arrival), 936-998 (wave tick,
    /// spawn one), 1019-1045 (boss rounds, the CEO). Golden: deadline_round/sessions (tools/port_export/deadline_round.gd,
    /// card P4-DL-11); gate: DeadlineRoundTests.Sessions. The lab print in _start_round (labs only) is left out.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>Calls into other cards' rules (see <see cref="DlSeams"/>); tests replace it.</summary>
        public DlSeams Seams = null!;

        /// <summary>round_mode.gd round_n (the kit's round counter, mirrored).</summary>
        public int RoundN;
        /// <summary>game.gd:1025 _ceo_t.</summary>
        public double CeoT;
        /// <summary>game.gd _el_warned.</summary>
        public bool ElWarned;

        /// <summary>game.gd:686-743 (one randi when the workaholic is picked from the bots).</summary>
        public void StartRound()
        {
            S.RoundNo += 1;
            RoundN = S.RoundNo;
            int n = ShiftN();
            // (the labs' ROUND print is left out)
            if (S.WorkaholicBot == -1)
            {
                var bots = new List<int>();
                foreach (var kv in S.Pl)
                {
                    int pid = kv.Key;
                    if (!Host.IsPeer(pid) || Host.IsBot(pid))
                        bots.Add(pid);
                }
                S.WorkaholicBot = bots.Count > 0 ? bots[(int)(Rand.Randi() % (uint)bots.Count)] : 0;
            }
            S.FireDrill = IsDrill(S.RoundNo);
            Seams.FillSquad(false);
            n = ShiftN();
            S.RoundTotal = CountFor(S.RoundNo, n);
            if (S.FireDrill)
                S.RoundTotal = (int)GdMath.RoundI(S.RoundTotal * 0.6);
            S.Queue = S.RoundTotal;
            S.SpawnedRound = 0;
            S.DropsRound = 0;
            S.LastT = 0.0;
            S.SpawnT = 2.0;
            S.Stage = "wave";
            foreach (int pid in S.Pl.Keys())
            {
                var s = S.Pl[pid];
                s.BoardCash = 0;
                if (s.St == DlSt.Bench || s.St == DlSt.Hire)
                    Seams.BackToWork(pid);
                s.Nades = Math.Min(DeadlineTables.NadeMax, s.Nades + 2);
                if (s.St == DlSt.Up)
                    s.Rounds += 1;
                if (s.St == DlSt.Up || s.St == DlSt.Down)
                    s.Best = S.RoundNo;
            }
            Host.Announce(GdFormat.F("%s  ·  ROUND %d", ClockText(S.RoundNo), (long)S.RoundNo), true);
            Host.Sting("round_start", null, 0.0);
            if (S.RoundNo == 1 && n >= 9)
            {
                Seams.OpenDoor(4, 0);
                Seams.OpenDoor(5, 0);
            }
            if (S.FireDrill)
            {
                Host.Announce("CONTAINMENT BREACH!", true);
                Seams.SetWet(true);
            }
            if (S.RoundNo == 4 && !S.LunchPaid)
            {
                S.LunchPaid = true;
                foreach (var kv in S.Pl)
                {
                    if (Host.Body(kv.Key) != null && kv.Value.St != DlSt.Out)
                        Seams.Note(kv.Key, "MADE IT TO LUNCH", "fame");
                }
                Host.Announce("MADE IT TO LUNCH!", false);
            }
            if (BossRound(S.RoundNo))
            {
                S.RoundTotal = (int)GdMath.RoundI(CountFor(S.RoundNo, n) * 0.5);
                S.Queue = S.RoundTotal;
                S.CeoId = 0;
                CeoT = 6.0;
            }
        }

        /// <summary>game.gd:746-769</summary>
        public void EndRound()
        {
            if (S.FireDrill)
            {
                S.FireDrill = false;
                Seams.SetWet(S.Traps[0].State == "on");
                if (Floor.RoomAt(S.LastKill.X, S.LastKill.Y) >= 0)
                    S.Drops.Add(new DlDrop { K = 0, Pos = S.LastKill, T = DeadlineTables.DropLife });
                else
                    Seams.DropEffect(0, 0);
            }
            S.Stage = "break";
            S.StageT = DeadlineTables.BreakT;
            if (Host.ShortRounds || Host.Lab == "smoke")
                S.StageT = 3.0;
            if ((Host.Lab == "smoke" || Host.ShortRounds) && S.RoundNo >= S.ShiftEnd + 2)
            {
                Seams.Midnight();
                return;
            }
            if (S.RoundNo == DeadlineTables.Midnight)
                Seams.PastMidnight();
            if (ElevatorDue())
            {
                ShiftOver();
                return;
            }
            Host.Sting("round_end", null, -2.0);
        }

        /// <summary>game.gd:772-773</summary>
        public void ShiftOver()
        {
            ElevatorArrives();
        }

        /// <summary>game.gd:777-780</summary>
        public bool ElevatorDue()
        {
            if (S.RoundNo == S.ShiftEnd)
                return true;
            return S.RoundNo > S.ShiftEnd && (S.RoundNo - S.ShiftEnd) % 2 == 0;
        }

        /// <summary>game.gd:783-800</summary>
        public void ElevatorArrives()
        {
            S.Stage = "elevator";
            S.ElevatorT = !(Host.Lab == "smoke" || Host.ShortRounds) ? DeadlineTables.ElevatorT : 15.0;
            S.Queue = 9999;
            S.SpawnT = 2.0;
            if (S.DoorPaid[5] >= 0)
                Seams.OpenDoor(5, 0);
            Grid.SetDoor(Floor.Doors.Length, true);
            Seams.ElevatorNode(false);
            if (S.Rides == 0)
                Host.Announce("5:00 PM  ·  THE ELEVATOR", true);
            else
                Host.Announce(GdFormat.F("%s  ·  THE ELEVATOR", ClockText(S.RoundNo + 1)), true);
            Host.Sound("dl_el_arrive", new Vector3(0, 2.5f, 17), 1.6, 1.0);
            Host.Sound("dl_el_doors", new Vector3(0, 1.5f, 17), 1.2, 1.0);
            ElWarned = false;
        }

        /// <summary>game.gd:936-976 (one randf_range per normal spawn).</summary>
        public void WaveTick(double dt)
        {
            int n = ShiftN();
            if (BossRound(S.RoundNo) && S.CeoId == 0)
            {
                CeoT -= dt;
                if (CeoT <= 0.0)
                {
                    SpawnCeo();
                    if (S.CeoId == 0)
                        CeoT = 2.0;
                }
            }
            S.SpawnT -= dt;
            if (S.FireDrill)
            {
                if (S.Queue > 0 && S.SpawnT <= 0.0)
                {
                    S.SpawnT = 7.0;
                    foreach (var e in S.Entries)
                    {
                        if (S.Queue > 0 && S.RoomOpen[e.Room] && Crowd.Alive() < CapFor(n))
                        {
                            Crowd.Spawn((int)ZKind.Temp, e, HpFor(S.RoundNo) * 0.5, CrowdTables.Sprint * 0.92);
                            S.Queue -= 1;
                            S.SpawnedRound += 1;
                        }
                    }
                }
            }
            else if (S.Queue > 0 && Crowd.Alive() < CapFor(n) && S.SpawnT <= 0.0)
            {
                S.SpawnT = SpawnDelay(S.RoundNo) * Rand.RandfRange(0.85, 1.15);
                if (Host.Lab == "deadline_scale")
                    S.SpawnT = Math.Min(S.SpawnT, 0.3);
                SpawnOne();
            }
            foreach (int id in Crowd.Z.Keys())
            {
                var d = Crowd.Z[id];
                if ((d.Stuck > 6.0 || d.Far > 5.0) && d.K != (int)ZKind.Ceo)
                {
                    Crowd.Kill(id, Vector2.Zero, 0, "", true);
                    S.Queue += 1;
                    S.SpawnedRound -= 1;
                }
            }
            int left = S.Queue + Crowd.Alive();
            if (BossRound(S.RoundNo) && S.CeoId == 0)
                left += 1;
            if (left == 1)
            {
                S.LastT += dt;
                if (S.LastT > 60.0)
                {
                    foreach (var d in Crowd.Z.Values())
                    {
                        if (d.K != (int)ZKind.Ceo && d.Spd < CrowdTables.Sprint)
                            d.Spd = CrowdTables.Sprint;
                    }
                }
            }
            if (left == 0)
                EndRound();
        }

        /// <summary>game.gd:979-998</summary>
        public void SpawnOne()
        {
            var e = PickEntry();
            if (e == null)
                return;
            int k = PickKind();
            double hp = HpFor(S.RoundNo) * CrowdTables.Kinds[k].Hp;
            double spd = PickSpeed(k);
            switch (k)
            {
                case (int)ZKind.Temp:
                    spd = CrowdTables.Sprint * 0.92;
                    break;
                case (int)ZKind.Manager:
                    spd = 1.15;
                    break;
                case (int)ZKind.Reply:
                    spd = Math.Min(spd, CrowdTables.Jog);
                    break;
            }
            Crowd.Spawn(k, e, hp, spd);
            S.Queue -= 1;
            S.SpawnedRound += 1;
            if (!S.SeenKinds.Has(k) && DeadlineTables.Callouts.Has(k))
            {
                S.SeenKinds[k] = true;
                Host.Announce(DeadlineTables.Callouts[k], true);
            }
        }

        /// <summary>game.gd:1019-1022</summary>
        public bool BossRound(int r)
        {
            if (Host.Lab == "deadline_scale")
                return false;
            return r == S.ShiftEnd || (r > S.ShiftEnd && r % 2 == 0 && r - S.ShiftEnd >= 2);
        }

        /// <summary>game.gd:1028-1045</summary>
        public void SpawnCeo()
        {
            DlEntry? e = null;
            foreach (var en in S.Entries)
            {
                if (en.Kind == "stairs" && S.RoomOpen[en.Room])
                    e = en;
            }
            if (e == null)
                e = PickEntry();
            if (e == null)
                return;
            int n = ShiftN();
            double hp = HpFor(S.RoundNo) * (8.0 + 3.0 * n);
            if (Host.Lab == "smoke" || Host.Lab == "deadline_shift" || Host.ShortRounds)
                hp = HpFor(S.RoundNo) * 4.0;
            S.CeoId = Crowd.Spawn((int)ZKind.Ceo, e, hp, 1.35);
            Crowd.Z[S.CeoId].Boss = new GdDict<string, object?> { ["stomp"] = 4.0, ["throw"] = 5.0, ["call"] = 12.0 };
            if (!S.SeenKinds.Has((int)ZKind.Ceo))
                S.SeenKinds[(int)ZKind.Ceo] = true;
            Host.Announce(S.RoundNo == S.ShiftEnd ? "4:00 PM  ·  PATIENT ZERO" : "PATIENT ZERO IS BACK", true);
        }
    }
}
