using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>crowd.gd:50 a lure: [pos, radius, time left, kind] (mutated in place: its time runs down).</summary>
    public sealed class DlLure
    {
        public Vector2 Pos;
        public double R;
        public double T;
        public string Kind = "";
    }

    /// <summary>
    /// Card P4-DL-13: crowd.gd:264-482: pursuit, the grid / free moves, facing, separation, damage, kill, blast.
    /// Gate: DeadlineCrowdTests.Sessions (with card P4-DL-12's half).
    /// </summary>
    public sealed partial class CrowdSim
    {
        /// <summary>crowd.gd:264-334</summary>
        public void Pursue(DlZed d, double dt) => throw new NotImplementedException();

        /// <summary>crowd.gd:337-343</summary>
        public void Idle(DlZed d, double dt) => throw new NotImplementedException();

        /// <summary>crowd.gd:346-353</summary>
        public void MoveGrid(DlZed d, Vector2 dir, double spd, double dt) => throw new NotImplementedException();

        /// <summary>crowd.gd:356-365</summary>
        public void MoveFree(DlZed d, Vector2 to, double spd, double dt) => throw new NotImplementedException();

        /// <summary>crowd.gd:368-373</summary>
        public void Face(DlZed d, Vector2 dir, double dt) => throw new NotImplementedException();

        /// <summary>crowd.gd:376-399</summary>
        public void Separate(double dt) => throw new NotImplementedException();

        /// <summary>crowd.gd:402-410</summary>
        public void Nudge(DlZed d, double dx, double dz) => throw new NotImplementedException();

        /// <summary>crowd.gd:411-440 0 nothing, 1 hit, 2 killed; a blast may take an INTERN's legs (one randf).</summary>
        public int Damage(int id, double dmg, Vector2 push, int by, string how, double stun = 0.0) => throw new NotImplementedException();

        /// <summary>crowd.gd:443-465 (the death goes into the next packet).</summary>
        public void Kill(int id, Vector2 push, int by, string how, bool quiet = false) => throw new NotImplementedException();

        /// <summary>crowd.gd:468-479 the ids it touched.</summary>
        public List<int> Blast(Vector2 p, double r, double dmg, double push, int by, string how, double stun = 0.6) => throw new NotImplementedException();

        /// <summary>crowd.gd:514-516 every coworker vanishes quietly.</summary>
        public void ClearAll() => throw new NotImplementedException();
    }
}
