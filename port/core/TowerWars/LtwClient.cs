using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>One yard's row on a client (line_tower_wars.gd _cl[i] after _c_state unpacked it: [pid, name, lives, alive, gold,
    /// income, target, path length x 10, stock[], refill %[], gadgets, research per card slot[], research s left[], race]).</summary>
    public sealed class LtwClRow
    {
        public long Pid;
        public string Name = "";
        public long Lives;
        public bool Alive;
        public long Gold;
        public long Inc;
        public int Target;
        public long Path10;
        public List<long> Stock = new List<long>();
        public List<long> Refill = new List<long>();
        public long Towers;
        public List<long> Res = new List<long>();
        public List<long> ResLeft = new List<long>();
        public int Race;
    }

    /// <summary>
    /// What a Line Tower Wars client knows for its command card (line_tower_wars.gd client vars :2198-2210, :2799-2808): the
    /// yard rows, the grids it draws, its own yard, the HUD's placing, the selection, the card page and send tier, the pad.
    /// The card methods are LtwRules.Card*.cs. A card item / portrait is a GdDict&lt;string, object?&gt; with the GDScript's keys
    /// (colors are Rgba, lists are List&lt;string&gt; / List&lt;object?&gt;); an empty portrait is an empty GdDict.
    /// </summary>
    public sealed class LtwClient
    {
        public List<LtwClRow> Cl = new List<LtwClRow>();         // _cl
        public List<byte[]> VisKinds = new List<byte[]>();       // _vis_kinds
        public List<byte[]> VisLvls = new List<byte[]>();        // _vis_lvls
        public List<byte[]> VisBusy = new List<byte[]>();        // _vis_busy
        public int MyLane = -1;                                  // _my_lane()
        public int Placing = -1;                                 // _hud.placing
        public int Sel = -1;                                     // _sel
        public List<int> Many = new List<int>();                 // _many
        public int Page;                                         // _page
        public int Tier;                                         // _tier
        public GdDict<int, bool> TierSeen = new GdDict<int, bool> { [0] = true };   // _tier_seen
        public int CurView = -1;                                 // _cur_view
        public bool UsingPad;                                    // LtwHud.Controls.using_pad
        public long Cel;                                         // _cel (the clock the server sent)
        public long Cit;                                         // _cit (seconds to the next income)
        public bool Crush;                                       // _crush (rush hour now)
        /// <summary>_cc: per yard, the pests coming at it per kind.</summary>
        public List<long[]> Cc = new List<long[]>();
        public long MyLives = -1;                                // _my_lives (what the HUD last showed; -1 none)
        /// <summary>The HUD's flash lines _view asked for (_hud.flash: "-N" when your lives drop).</summary>
        public List<string> Flashes = new List<string>();
        /// <summary>work_left(li, c): seconds of work left (the client times it with the engine clock).</summary>
        public Func<int, int, double> WorkLeft = (li, c) => 0.0;

        /// <summary>line_tower_wars.gd:726-729 race_of (the client half). Written, not a card.</summary>
        public int RaceOf(int li) => li >= 0 && li < Cl.Count ? Cl[li].Race : 0;

        /// <summary>line_tower_wars.gd:733-734 card_kind. Written, not a card.</summary>
        public int CardKind(int li, int slot1) => LtwRules.KindFor(Math.Clamp(RaceOf(li), 0, Races.N - 1), slot1 - 1);
    }

    /// <summary>scripts/ui/ltw_hud.gd's card actions and colours (the parts the card methods use).</summary>
    public static class LtwHudIds
    {
        static Rgba Hex(int rgb) => new Rgba(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);   // Color("rrggbb")
        public static readonly Rgba Cream = Hex(0xfff6e0), Gold = Hex(0xffd23f), Green = Hex(0x7ee081), Red = Hex(0xff6b6b), Muted = Hex(0xa99fc0);   // :57-61
        public const int ABuild = 16, AUpgrade = 32, ASell = 33, ASend = 48, ADeselect = 34, AAll = 36, APage = 80;   // :75-83
        public const int ABranchB = 35;      // line_tower_wars.gd:2805 A_BRANCH_B
        public const int AResearch = 64;     // line_tower_wars.gd:101 A_RESEARCH
        public static readonly string[] TierNames = { "I", "II", "III" };   // line_tower_wars.gd:135 TIER_NAMES
    }
}
