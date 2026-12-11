using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:809-813 pname_of (a person's name: m.Names, as mode.pname_of).</summary>
        public static string PnameOf(TltwMatch m, long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1669-1686 _income_tick.</summary>
        public static void IncomeTick(TltwMatch m, double dt)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1689-1723 _waves_tick: the neighborhood's waves into every yard.</summary>
        public static void WavesTick(TltwMatch m, double dt)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1727-1755 _hoa: HOA board item k for team t. game.sfx is left out.</summary>
        public static string Hoa(TltwMatch m, TltwSlot s, int t, int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1759-1760 hoa_price.</summary>
        public static long HoaPrice(long baseCost, long ts)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1763-1803 _chip: s chips in for HOA item k.</summary>
        public static string Chip(TltwMatch m, TltwSlot s, int t, int k, long cost)
        {
            throw new NotImplementedException();
        }
    }
}
