using System;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>
    /// Line Tower Wars' pure rules (scripts/modes/line_tower_wars.gd), one partial file per card. Data: LtwTables.cs.
    /// Golden: port/golden/ltw_rules (tools/port_export/ltw_rules.gd). This file: card P4-TW-03 (stats and kinds).
    /// </summary>
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:674-690 stat: a gadget's stats at grid level byte lv (1-3 = levels, 4 / 5 = branch
        /// 0 / 1). Values: string, bool, double or long (never an array).</summary>
        public static GdDict<string, object?> Stat(int k, int lv)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:738-744 spent_at: gold put into a gadget at level byte lv.</summary>
        public static long SpentAt(int k, int lv)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:713-714 kind_for: race r's gadget in slot s (0-4).</summary>
        public static int KindFor(int r, int s)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:717-718 race_of_kind.</summary>
        public static int RaceOfKind(int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:721-722 slot_of.</summary>
        public static int SlotOf(int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:139-140 vis_of: the tier-I pest a send is drawn as.</summary>
        public static int VisOf(int k)
        {
            throw new NotImplementedException();
        }

        /// <summary>line_tower_wars.gd:1159-1163 bold_at: pest HP factor at match time t.</summary>
        public static double BoldAt(double t)
        {
            throw new NotImplementedException();
        }
    }
}
