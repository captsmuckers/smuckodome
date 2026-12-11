using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:3125-3137 pest_tip (cel = _cel, the clock the client has).</summary>
        public static LtwTip PestTip(int k, double hp, long cel)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:3107-3117 tower_tip, with its inputs passed in: k / lv = _vis_kinds / _vis_lvls[li][c], mine = li == _my_lane(), selected = _sel == c, owner = _cl[li][1] (or "?").</summary>
        public static LtwTip TowerTip(int k, int lv, bool mine, bool selected, string owner)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:3275-3276 _mmss.</summary>
        public static string Mmss(long s)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:2109-2132 hud(): the base HUD's lines.</summary>
        public static LtwHudView Hud(LtwMatch m)
        {
            throw new NotImplementedException();
        }
    }
}
