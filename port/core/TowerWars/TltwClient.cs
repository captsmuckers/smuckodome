using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// What a Team Line Tower Wars client knows for its tooltips and command card (team_line_tower_wars.gd client vars:
    /// _cs, _occ :2514, _sel / _many / _tier / _tier_seen / _cur_view, _ui.placing, the body _me()). The card methods are
    /// TltwRules.Card*.cs / View*.cs; a card item or portrait is a GdDict&lt;string, object?&gt; with the GDScript's keys
    /// (colors are Rgba), an empty portrait an empty GdDict.
    /// </summary>
    public sealed class TltwClient
    {
        public TltwClientState Cs = new TltwClientState();       // _cs (the unpacked client state)
        public GdDict<int, int[]> Occ = new GdDict<int, int[]>(); // _occ: L * N + ci -> [L, ci, k, lvl, owner yard, busy]
        public long MyId;                                        // Net.my_id()
        public bool HasBody;                                     // _me() != null
        public long BodyPid;                                     // _me().peer_id
        public int BodyTeam;                                     // _me().team
        public int Placing = -1;                                 // _ui.placing
        public int Sel = -1;                                     // _sel
        public List<int> Many = new List<int>();                 // _many
        public int Tier;                                         // _tier
        public GdDict<int, bool> TierSeen = new GdDict<int, bool> { [0] = true };   // _tier_seen
        public int CurView = -1;                                 // _cur_view
        public int Page;                                         // _page (1: the HOA board on the bottom row)
        public int TPage;                                        // _tpage (1: research on the top row)
        /// <summary>pname_of(pid): a player's name (the reliable text's names).</summary>
        public Func<long, string> PnameOf = pid => "someone";
        public bool UsingPad;                                    // LtwHud.Controls.using_pad
        /// <summary>work_left(key): seconds of work left on the tower at key (the client times it).</summary>
        public Func<int, double> WorkLeft = key => 0.0;

        /// <summary>team_line_tower_wars.gd:2544-2546 _busy. Written, not a card.</summary>
        public int Busy(int key) => Occ.Has(key) && Occ[key].Length > 5 ? Occ[key][5] : 0;
    }

    /// <summary>Team Line Tower Wars' own card action ids (team_line_tower_wars.gd:120, 148-149; the rest are LtwHudIds').</summary>
    public static class TltwIds
    {
        public const int AResearch = 96;    // :148 A_RESEARCH (research tower slot j: A_RESEARCH + j)
        public const int ABranchB = 35;     // :149 A_BRANCH_B
        public const int AHoa = 64;         // ltw_hud.gd:79 A_HOA
        public static readonly string[] TierNames = { "I", "II", "III" };   // :120 TIER_NAMES
    }

    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3306-3322 _armor_line: the same text as Line Tower Wars'. Written, not a card.</summary>
        public static string ArmorLine(string arm) => LtwRules.ArmorLine(arm);

        /// <summary>team_line_tower_wars.gd:3325-3339 _dmg_line: the same text as Line Tower Wars'. Written, not a card.</summary>
        public static string DmgLine(string dt) => LtwRules.DmgLine(dt);

        /// <summary>team_line_tower_wars.gd:3206-3207 _mmss: the same as Line Tower Wars'. Written, not a card.</summary>
        public static string Mmss(long s) => LtwRules.Mmss(s);
    }
}
