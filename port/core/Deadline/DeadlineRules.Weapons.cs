using System;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-22: weapon handling, game.gd:1343-1371, 1397-1548 (spread, frag press, reload, the fire tick, local
    /// prediction, refusals, melee press), plus the ADS / sprint ticks of card 18's range (1289-1319) that the players'
    /// tick runs. Golden: deadline_weapons/sessions (tools/port_export/deadline_weapons.gd, card P4-DL-21): every frame
    /// runs PlayersTick for real, so this gate (DeadlineWeaponTests.Sessions) also covers PlayersTick, UseTick, DownTick and
    /// card 23's Fire.cs. The ray-cast half of shooting is engine (cards 39 / 40) behind <see cref="DlSeams"/>.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:1343-1354</summary>
        public double Spread(DlBody p, DlPlayer s, string kind) => throw new NotImplementedException();

        /// <summary>game.gd:1359-1371</summary>
        public void NadePress(DlBody p, DlPlayer s) => throw new NotImplementedException();

        /// <summary>game.gd:1397-1415</summary>
        public void ReloadTick(DlBody p, DlPlayer s, int pressed, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:1422-1439</summary>
        public void StartReload(DlBody p, DlPlayer s, DlWeapon w) => throw new NotImplementedException();

        /// <summary>game.gd:1442-1466</summary>
        public void FireTick(DlBody p, DlPlayer s, int b, int pressed, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:1477-1484 does this shooter's client draw its own shots?</summary>
        public bool Predicts(int pid) => throw new NotImplementedException();

        /// <summary>game.gd:1509-1519 the shot count to the shooter on release.</summary>
        public void TellCount(DlBody p, DlPlayer s) => throw new NotImplementedException();

        /// <summary>game.gd:1522-1534 a refused press (Host.Refuse).</summary>
        public void Refuse(DlBody p, DlPlayer s, int why) => throw new NotImplementedException();

        /// <summary>game.gd:1537-1548</summary>
        public bool MeleePress(DlBody p, DlPlayer s) => throw new NotImplementedException();

        /// <summary>game.gd:1289-1301 aim down sights (body.FaceAim / SpeedMod).</summary>
        public void AdsTick(DlBody p, DlPlayer s, int b, double dt = 0.0) => throw new NotImplementedException();

        /// <summary>game.gd:1302-1319</summary>
        public void SprintTick(DlBody p, DlPlayer s, int b, double dt) => throw new NotImplementedException();
    }

    /// <summary>The engine half of shooting and the level helpers the weapon rules call (game.gd ranges of cards 26, 36,
    /// 39, 40). The engine mode fills them; the weapon test logs them like the exporter's shims.</summary>
    public partial class DlSeams
    {
        public virtual void OobTick(double dt) { }
        public virtual int MeleeTarget(DlBody p) => throw new NotImplementedException();
        public virtual void Melee(DlBody p, DlPlayer s, int id) => throw new NotImplementedException();
        public virtual Vector3 Muzzle(DlBody p) => throw new NotImplementedException();
        public virtual Vector3 ShootLine(DlBody p, double dmg, double push, int pierce, int vis, double rng = 26.0, double spread = 0.0) => throw new NotImplementedException();
        public virtual void ShotBlast(DlBody p, Vector3 end, double r, double dmg, double push, string how, double stun) => throw new NotImplementedException();
        public virtual void Cone(DlBody p, double rng, double deg, double dmg, double push, double stun, string how, int vis) => throw new NotImplementedException();
        public virtual void Club(DlBody p, double dmg, double push) => throw new NotImplementedException();
        public virtual void Laser(DlBody p) => throw new NotImplementedException();
        public virtual void Shred(DlBody p, DlPlayer s, double dmg, double push) => throw new NotImplementedException();
        public virtual void ThrowFax(DlBody p, double dmg, bool up) => throw new NotImplementedException();
        public virtual void BoardTick(int pid, DlPlayer s, int w, double dt) => throw new NotImplementedException();
        public virtual int WindowNear(Vector3 pos) => throw new NotImplementedException();
    }
}
