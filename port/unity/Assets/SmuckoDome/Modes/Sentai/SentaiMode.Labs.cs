using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes.Sentai;
using SR = SmuckoDome.Core.Modes.Sentai.SentaiRules;

namespace SmuckoDome.Modes.Sentai
{
    /// <summary>games/sentai/labs.gd (cards P4-SEN-24..28): the hooks the server calls (filled in with the labs).</summary>
    public sealed partial class SentaiMode
    {
        public readonly GdDict<string, object?> LabM = new GdDict<string, object?>();
        public bool LabDone;

        /// <summary>game.gd:628-646 server_start's lab part; false = no match (sentai_procgen).</summary>
        bool LabServerStart()
        {
            FillTo(SR.FillTo);
            return true;
        }

        bool LabServerHold(double dt) => false;
        void LabServerAfter(double dt) { }
        partial void LabAfterSetupImpl() { }
        void OnLabReport(int pid, SentaiLabRepMsg m) { }
    }
}
