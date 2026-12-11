using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// P4-KART-07 (items half): the item names and how-tos (kart_race.gd:55-62), the yard-sale roll by place (:2047-2066,
    /// rubber banding: leaders get defensive junk, the back of the pack the good stuff; it draws the GLOBAL random),
    /// a floatie popping instead of a hit (:2354-2367) and spinning someone out (:2371-2387). The items' props and
    /// their flight are Unity's (KartRaceMode.Items).
    /// </summary>
    public partial class KartRace
    {
        public static readonly GdDict<string, string> ItemNames = new GdDict<string, string>
        {
            ["pie"] = "FLYING PIE", ["sprinkler"] = "LAWN SPRINKLER", ["gnome"] = "GARDEN GNOME", ["coupon"] = "COUPON",
            ["blower"] = "LEAF BLOWER", ["jet"] = "BLOWER JETPACK", ["cart"] = "RUNAWAY CART", ["lemonade"] = "LEMONADE SPILL",
            ["floatie"] = "POOL FLOATIE", ["horn"] = "AIR HORN", ["hoa"] = "HOA LETTER", ["decoy"] = "FAKE YARD SALE",
        };

        public static readonly GdDict<string, string> ItemHow = new GdDict<string, string>
        {
            ["pie"] = "throw ahead", ["sprinkler"] = "drop a trap", ["gnome"] = "drop a roadblock",
            ["coupon"] = "speed boost", ["blower"] = "blast karts ahead", ["jet"] = "rocket boost", ["cart"] = "bowl it ahead",
            ["lemonade"] = "slippery puddle behind", ["floatie"] = "blocks one hit", ["horn"] = "blast everyone near you",
            ["hoa"] = "fine everyone ahead", ["decoy"] = "drop a fake item box",
        };

        static GdDict<string, long> Table(params (string K, long W)[] e)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2047-2066 _roll_item: the odds by the racer's third of the field.</summary>
        public string RollItem(KartRacer r, GodotGlobalRandom g)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2354-2367 _shield_pop: a pool floatie takes the hit instead (and pops). True if it did.</summary>
        public bool ShieldPop(KartRacer o)
        {
            throw new System.NotImplementedException();
        }

        /// <summary>:2371-2387 _spin: spin someone out (half their speed, no boost, no jetpack). False if they were already
        /// spinning, have finished, or their floatie took it. `by` (the one who did it) gets the hit.</summary>
        public bool Spin(KartRacer o, double t, KartRacer? by, string how)
        {
            throw new System.NotImplementedException();
        }
    }
}
