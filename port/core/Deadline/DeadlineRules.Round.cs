using System;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// The calls the round machine makes into other cards' rules (and one engine node). DeadlineRules calls them through
    /// <see cref="DeadlineRules.Seams"/> so the round's golden test can log them exactly like the exporter's shims
    /// (tools/port_export/deadline_round.gd EXTRA). Each default body is filled when its card lands: FillSquad,
    /// Midnight, PastMidnight (P4-DL-16), BackToWork (P4-DL-18), SetWet (P4-DL-24), DropEffect (P4-DL-25), OpenDoor
    /// (P4-DL-27), Note (the round machine's note(): Host.Award), ElevatorNode (engine: the mode's elevator doors).
    /// </summary>
    public class DlSeams
    {
        protected readonly DeadlineRules R;

        public DlSeams(DeadlineRules r) { R = r; }

        /// <summary>game.gd:593 _fill_squad(force).</summary>
        public virtual void FillSquad(bool force) => throw new NotImplementedException();
        /// <summary>game.gd:3991 _back_to_work(pid).</summary>
        public virtual void BackToWork(int pid) => throw new NotImplementedException();
        /// <summary>game.gd:3613 _open_door(d, by).</summary>
        public virtual void OpenDoor(int d, int by) => throw new NotImplementedException();
        /// <summary>game.gd _set_wet(on) (the DECON SHOWERS trap).</summary>
        public virtual void SetWet(bool on) => throw new NotImplementedException();
        /// <summary>mode.gd note(pid, title, kind): a results line.</summary>
        public virtual void Note(int pid, string title, string kind) => R.Host.Award(pid, title, kind);
        /// <summary>game.gd _drop_effect(k, by).</summary>
        public virtual void DropEffect(int k, int by) => throw new NotImplementedException();
        /// <summary>game.gd:907 _midnight().</summary>
        public virtual void Midnight() => throw new NotImplementedException();
        /// <summary>game.gd:898 _past_midnight().</summary>
        public virtual void PastMidnight() => throw new NotImplementedException();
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
        public void StartRound() => throw new NotImplementedException();

        /// <summary>game.gd:746-769</summary>
        public void EndRound() => throw new NotImplementedException();

        /// <summary>game.gd:772-773</summary>
        public void ShiftOver() => throw new NotImplementedException();

        /// <summary>game.gd:777-780</summary>
        public bool ElevatorDue() => throw new NotImplementedException();

        /// <summary>game.gd:783-800</summary>
        public void ElevatorArrives() => throw new NotImplementedException();

        /// <summary>game.gd:936-976 (one randf_range per normal spawn).</summary>
        public void WaveTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:979-998</summary>
        public void SpawnOne() => throw new NotImplementedException();

        /// <summary>game.gd:1019-1022</summary>
        public bool BossRound(int r) => throw new NotImplementedException();

        /// <summary>game.gd:1028-1045</summary>
        public void SpawnCeo() => throw new NotImplementedException();
    }
}
