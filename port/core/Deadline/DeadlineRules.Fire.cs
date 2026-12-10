using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-23: firing and throwables, game.gd:1579-1679, 1727-1831. Gate: DeadlineWeaponTests.Sessions
    /// (`deadline_weapons`, with card 22). _nade_tick / _nade_done (1736-1803) bounce grenades with physics rays:
    /// stubbed here, covered by the engine labs (cod / gunfeel) until a ray-scripted area is added.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:_nades: live grenades / faxes (free-form until _nade_tick is ported).</summary>
        public readonly List<Dictionary<string, object?>> Nades = new List<Dictionary<string, object?>>();

        /// <summary>game.gd:1579-1614</summary>
        public void Fire(DlBody p, DlPlayer s, DlWeapon w, int pressed) => throw new NotImplementedException();

        /// <summary>game.gd:1617-1673</summary>
        public void FireKind(DlBody p, DlPlayer s, DlWeapon w, WeaponSpec spec, string kind, bool up, double dmg) => throw new NotImplementedException();

        /// <summary>game.gd:1676-1680</summary>
        public void GunSound(DlBody p, string wname, bool up) => throw new NotImplementedException();

        /// <summary>game.gd:1727-1733</summary>
        public void ThrowNade(DlBody p, string kind, bool up) => throw new NotImplementedException();

        /// <summary>game.gd:1736-1774 (rays: engine-gated).</summary>
        public void NadeTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:1806-1817</summary>
        public void Boom(Dictionary<string, object?> nd, Vector3 pos, double r, double dmg, double push, bool last = true) => throw new NotImplementedException();

        /// <summary>game.gd:1820-1831</summary>
        public void KnockPlayers(Vector2 at, double r, double push, int by) => throw new NotImplementedException();
    }
}
