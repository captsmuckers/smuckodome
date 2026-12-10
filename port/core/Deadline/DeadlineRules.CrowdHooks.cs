using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-19: the crowd's callbacks into the mode, game.gd:4009-4219 (the rules are the crowd's <see cref="ICrowdMode"/>).
    /// Golden: deadline_hooks/sessions (tools/port_export/deadline_hooks.gd, card P4-DL-11); gate:
    /// DeadlineCrowdHookTests.Sessions. CrowdSees (a ray: Host.Ray) and CrowdBoss (throws desk props) have no golden: the
    /// engine mode's labs cover them (P4-DL-32, 54).
    /// </summary>
    public sealed partial class DeadlineRules : ICrowdMode
    {
        /// <summary>mode.boards for the crowd (plumbing).</summary>
        public IList<int> Boards => S.Boards;

        /// <summary>game.gd:4009-4011</summary>
        public void TearBoard(int w, DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:4014-4015</summary>
        public void CrowdLanded(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:4018-4027</summary>
        public void CrowdAttack(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:4031-4039</summary>
        public void CrowdSwipe(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:4042-4043</summary>
        public void CrowdPop(DlZed d, int pid) => throw new NotImplementedException();

        /// <summary>game.gd:4047-4066 REPLY-ALL's paper blast (DlBody.Eliminated bodies are skipped).</summary>
        public void ReplyAll(DlZed d, int by) => throw new NotImplementedException();

        /// <summary>game.gd:4070-4096</summary>
        public bool CrowdGrabStart(DlZed d, int tgt) => throw new NotImplementedException();

        /// <summary>game.gd:4099-4134</summary>
        public bool CrowdGrabTick(DlZed d, double dt) => throw new NotImplementedException();

        /// <summary>game.gd:4137-4143 a ray at waist height from the coworker to the target (Host.Ray).</summary>
        public bool CrowdSees(DlZed d, int tgt) => throw new NotImplementedException();

        /// <summary>game.gd:4146-4147</summary>
        public void CrowdChargeStart(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:4151-4161</summary>
        public void CrowdChargeHits(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:4164-4165</summary>
        public void CrowdCrash(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:4169-4170</summary>
        public void CrowdLegless(DlZed d) => throw new NotImplementedException();

        /// <summary>game.gd:4174-4219 PATIENT ZERO's stomps, thrown desks and calls.</summary>
        public void CrowdBoss(DlZed d, int tgt, double td, double dt) => throw new NotImplementedException();
    }
}
