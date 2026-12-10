using System;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-24: the Black Budget crate, THE AUGMENTOR, the power-up timers and the Easter egg, game.gd:2495-2729
    /// (_voice_tick 2738-2756 routes voices: engine). _box_step (3155-3170, card 26's range) runs inside the gamble tick,
    /// so its stub is here and this gate covers it. Golden: deadline_econ/sessions (tools/port_export/deadline_econ.gd,
    /// card P4-DL-21); gate: DeadlineEconTests.Sessions (with card 25).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:2495-2531 (spot -1 = the real box).</summary>
        public void UseBox(int pid, int spot = -1) => throw new NotImplementedException();

        /// <summary>game.gd:2535-2586 (one randf for the jam roll).</summary>
        public void UseCopier(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:2589-2596 a slap on a jammed copier.</summary>
        public void UnjamHit() => throw new NotImplementedException();

        /// <summary>game.gd:2599-2603</summary>
        public void CopierDone() => throw new NotImplementedException();

        /// <summary>game.gd:2606-2667 timers, boxes, the copier, drops; then traps, the egg (and the engine's voice tick).</summary>
        public void GambleTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2670-2701</summary>
        public void EggTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2704-2712</summary>
        public void OpenSafe(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:2715-2729 THE PROMOTION.</summary>
        public void Promotion() => throw new NotImplementedException();

        /// <summary>game.gd:3155-3170 one box's spin / offer timers (card P4-DL-26's range).</summary>
        public void BoxStep(DlBox bx, double dt) => throw new NotImplementedException();
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:3337 _nope(pid, text): the refusal chip (card P4-DL-26).</summary>
        public virtual void Nope(int pid, string text) => throw new NotImplementedException();
        /// <summary>game.gd:3736 _give_weapon(s, wname, up) (card P4-DL-27).</summary>
        public virtual void GiveWeapon(DlPlayer s, string wname, bool up = false) => throw new NotImplementedException();
        /// <summary>game.gd:2738 _voice_tick(dt): PA / radio routing (engine).</summary>
        public virtual void VoiceTick(double dt) { }
    }
}
