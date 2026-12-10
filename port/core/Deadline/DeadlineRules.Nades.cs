using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// One live throwable, game.gd:_nades entries: a grenade from _throw_nade 1732 {id, pos, vel, t, kind, by, up, rest}
    /// (+ "lured" / "booms" for the CAKE decoy) or a FAX from _throw_fax 2415 (+ dir, dmg, hit).
    /// </summary>
    public sealed class DlNade
    {
        public int Id;
        public Vector3 Pos;
        public Vector3 Vel;
        public double T;
        /// <summary>"toner", "cake" or "fax".</summary>
        public string Kind = "";
        public int By;
        public bool Up;
        public bool Rest;
        /// <summary>"lured": when the cake came to rest and drew the crowd (null = the key is missing).</summary>
        public double? Lured;
        /// <summary>"booms": frosting blasts so far (s.get("booms", 0)).</summary>
        public int Booms;
        /// <summary>FAX: the flat throw direction.</summary>
        public Vector2 Dir;
        /// <summary>FAX: damage per hit.</summary>
        public double Dmg;
        /// <summary>FAX: "id_half" keys already hit.</summary>
        public HashSet<string> Hit = new HashSet<string>();
    }

    /// <summary>
    /// Grenades in flight (the part of card P4-DL-23 its golden left to the engine labs): game.gd:1736-1774 _nade_tick
    /// (gravity, one ray per step through <see cref="IDeadlineHost.Ray"/>, bounce, the floor), 1777-1803 _nade_done (TONER
    /// fuse, the CAKE decoy's lure and frosting), 1806-1817 _boom, 1820-1831 _knock_players. The FAX's flight (_fax_step
    /// 2420) is the engine's (card 40): <see cref="DlSeams.FaxStep"/>; the crowd's lures go through
    /// <see cref="DlSeams.CrowdLures"/>. Golden: deadline_nades/sessions (tools/port_export/deadline_nades.gd); gate:
    /// DeadlineNadesTests.Sessions.
    /// </summary>
    public sealed partial class DeadlineRules
    {
        /// <summary>game.gd:204 _nades: live grenades / faxes.</summary>
        public readonly List<DlNade> Nades = new List<DlNade>();

        /// <summary>game.gd:1736-1774</summary>
        public void NadeTick(double dt) => throw new NotImplementedException();

        /// <summary>game.gd:1777-1803 true = it went off (removed).</summary>
        public bool NadeDone(DlNade nd) => throw new NotImplementedException();

        /// <summary>game.gd:1806-1817</summary>
        public void Boom(DlNade nd, Vector3 pos, double r, double dmg, double push, bool last = true) => throw new NotImplementedException();

        /// <summary>game.gd:1820-1831 friendly fire is knockback only (counts for the blame award).</summary>
        public void KnockPlayers(Vector2 at, double r, double push, int by) => throw new NotImplementedException();
    }

    public partial class DlSeams
    {
        /// <summary>game.gd:2420 _fax_step(nd): the FAX flies out and home, hitting what it passes (engine, card 40);
        /// true = done.</summary>
        public virtual bool FaxStep(DlNade nd) => throw new NotImplementedException();
        /// <summary>crowd.lures (crowd.gd:50): the engine hands the crowd sim's list (CrowdSim.Lures).</summary>
        public virtual List<DlLure> CrowdLures() => throw new NotImplementedException();
    }
}
