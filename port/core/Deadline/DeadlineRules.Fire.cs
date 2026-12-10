using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-23: firing and throwables, game.gd:1579-1679, 1727-1733. Gate: DeadlineWeaponTests.Sessions
    /// (`deadline_weapons`, with card 22). Grenades in flight (_nade_tick, _nade_done, _boom, _knock_players 1736-1831) are
    /// DeadlineRules.Nades.cs, gated by their own ray-scripted area (`deadline_nades`, DeadlineNadesTests).
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:1579-1614</summary>
        public void Fire(DlBody p, DlPlayer s, DlWeapon w, int pressed) => throw new NotImplementedException();

        /// <summary>game.gd:1617-1673</summary>
        public void FireKind(DlBody p, DlPlayer s, DlWeapon w, WeaponSpec spec, string kind, bool up, double dmg) => throw new NotImplementedException();

        /// <summary>game.gd:1676-1680</summary>
        public void GunSound(DlBody p, string wname, bool up) => throw new NotImplementedException();

        /// <summary>game.gd:1727-1733 (appends a <see cref="DlNade"/> to <see cref="Nades"/>).</summary>
        public void ThrowNade(DlBody p, string kind, bool up) => throw new NotImplementedException();
    }
}
