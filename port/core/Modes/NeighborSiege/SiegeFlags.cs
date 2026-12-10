using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Modes.NeighborSiege
{
    /// <summary>One tower bar of hud() (neighbor_siege.gd:1860).</summary>
    public sealed record SgBar(string Text, double V, Rgba C);

    /// <summary>neighbor_siege.gd:1857-1861 hud(): title, the clock and the two tower bars ("lines" is always empty).</summary>
    public sealed class SgHud
    {
        public string Title = "";
        public double Timer;
        public List<SgBar> Bars = new List<SgBar>();
    }

    /// <summary>
    /// neighbor_siege.gd net_flags and what the client reads from them (card P4-NS-04; the server side, _sync_flags
    /// 1369-1385, is SiegeRules.SyncFlags in SiegeRules.Economy.cs because every buy calls it): the client decode 1691-1729, button_lit 467-483,
    /// button_label 486-491, led_text 496-522, prompt_for 1818-1846, is_over 1849-1852, hud 1857-1861,
    /// results_text 1864-1904, _cl_role 2932-2937.
    /// </summary>
    public static class SiegeFlags
    {
        /// <summary>neighbor_siege.gd:1691-1693 _cl_flags (0 when the base is not found).</summary>
        public static int ClFlags(SgClientView v, int t) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:1696-1701 _cl_yaw: the base's turn from its basis x.</summary>
        public static double ClYaw(SgClientView v, int t) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:1704-1707 _cl_dist: the synced range (PIVOT_X + 12 until known).</summary>
        public static double ClDist(SgClientView v, int t) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:1717-1718 _cl_team</summary>
        public static int ClTeam(SgPlayer p) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:1722-1727 _cl_loaded: a rigid body within 0.95 m of the bucket.</summary>
        public static bool ClLoaded(SgClientView v, int t, double yaw) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:467-483 button_lit</summary>
        public static bool ButtonLit(SgClientView v, string bid) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:486-491 button_label ("" = the default label)</summary>
        public static string ButtonLabel(SgClientView v, string bid) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:496-522 led_text: [text, colour], or null (the server's text).</summary>
        public static (string Text, Rgba Col)? LedText(SgClientView v, string lid) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:2932-2937 _cl_role</summary>
        public static string ClRole(SgPlayer me, int t, int fl) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:1818-1846 prompt_for (the held entity is looked up in v.Entities by
        /// p.NetFlags &gt;&gt; 8).</summary>
        public static string PromptFor(SgClientView v, SgPlayer p) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:1849-1852 is_over (labSiege: Net.lab begins with "siege").</summary>
        public static bool IsOver(SgState s, bool labSiege) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:1857-1861 hud</summary>
        public static SgHud Hud(SgState s, string title) => throw new NotImplementedException("P4-NS-04");

        /// <summary>neighbor_siege.gd:1864-1904 results_text (awards and notes through scoring; team names from
        /// s.Teams, bodies from s.Players).</summary>
        public static string ResultsText(SgState s, ModeScoring scoring) => throw new NotImplementedException("P4-NS-04");
    }
}
