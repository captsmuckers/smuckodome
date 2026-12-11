using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:3587-3588 _n_of: "5 " for tier-I groups.</summary>
        public static string NOf(int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:3593-3603 _tier_tabs: the send-tier tabs.</summary>
        public static List<GdDict<string, object?>> TierTabs(LtwClient v)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:3606-3648 _card_sends: the bottom row (items[6..10]); returns the portrait ({} unless a pad's card cursor is on a send).</summary>
        public static GdDict<string, object?> CardSends(LtwClient v, GdDict<string, object?>?[] items, long gold, int tgt, LtwClRow me)
        {
            throw new NotImplementedException();
        }
    }
}
