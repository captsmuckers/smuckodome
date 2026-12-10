using System;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-25: power-up drops, traps, the shaft and money: game.gd:2758-2925 (_set_wet's floor slabs are the
    /// engine's: DlSeams.WetFloors). Golden: deadline_econ/sessions (tools/port_export/deadline_econ.gd, card P4-DL-21);
    /// gate: DeadlineEconTests.Sessions (with card 24).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:2758-2788 a power-up's effect for everyone (by = who took it).</summary>
        public void DropEffect(int k, int by) => throw new NotImplementedException();

        /// <summary>game.gd:2791-2796 a kill may leave a power-up (randf, capped per round).</summary>
        public void MaybeDrop(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:2799-2815</summary>
        public void UseTrap(int pid, int i) => throw new NotImplementedException();

        /// <summary>game.gd:2818-2830</summary>
        public void SetWet(bool on) => throw new NotImplementedException();

        /// <summary>game.gd:2833-2847</summary>
        public void TrapTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2850-2884</summary>
        public void TrapEffect(int i, int by, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:2887-2888</summary>
        public static bool InRect(Vector2 v, Vector2 lo, Vector2 hi) => throw new NotImplementedException();

        /// <summary>game.gd:2891-2893</summary>
        public void HitTrap(int by, int id, double dmg, Vector2 push) => throw new NotImplementedException();

        /// <summary>game.gd:2896-2907 a player shoved down the shaft.</summary>
        public void Shafted(int pid, int by) => throw new NotImplementedException();

        /// <summary>game.gd:2920-2925</summary>
        public bool Spend(int pid, int n) => throw new NotImplementedException();
    }

    public partial class DlSeams
    {
        /// <summary>_set_wet's floor slabs (engine, game.gd:2819-2829).</summary>
        public virtual void WetFloors(bool on) { }
    }
}
