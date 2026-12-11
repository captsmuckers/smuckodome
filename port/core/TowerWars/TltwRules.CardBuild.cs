using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:3367-3370 _my_race.</summary>
        public static int MyRace(TltwClient v)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:3373-3377 _card_kind.</summary>
        public static int CardKind(TltwClient v, int j)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:3380-3384 _my_res (mine null = []).</summary>
        public static int MyRes(TltwMeRow? mine, int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:3387-3404 _card_build; returns the portrait ({} = none).</summary>
        public static GdDict<string, object?> CardBuild(TltwClient v, GdDict<string, object?>?[] items, long gold)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:3407-3431 _card_research; returns the portrait.</summary>
        public static GdDict<string, object?> CardResearch(TltwClient v, GdDict<string, object?>?[] items, long gold, TltwMeRow? mine)
        {
            throw new NotImplementedException();
        }
    }
}
