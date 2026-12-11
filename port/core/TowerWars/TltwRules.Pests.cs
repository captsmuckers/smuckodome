using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd:802-806 _slot_of: pid's slot, or null.</summary>
        public static TltwSlot? SlotOfPid(TltwMatch m, long pid)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1175-1176 _queue.</summary>
        public static void Queue(TltwMatch m, int L, int k, int st, long from, double hpm = 1.0)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1179-1209 _spawn_creep (global random: m.Rand).</summary>
        public static void SpawnCreep(TltwMatch m, int L, int k, int st, long from, double hpm)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1357-1360 _remove_creep.</summary>
        public static void RemoveCreep(TltwMatch m, TltwCreep cr, bool leak)
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1363-1380 _hurt.</summary>
        public static void Hurt(TltwMatch m, TltwCreep cr, double dmg, long byPid, string dt = "")
        {
            throw new NotImplementedException();
        }

        /// <summary>team_line_tower_wars.gd:1384-1407 _on_hit: the race specials a hit leaves (chill, poison / burn, paint, stun). The Net.lab block is left out.</summary>
        public static void OnHit(TltwMatch m, TltwCreep cr, GdDict<string, object?> u, double mul, long who)
        {
            throw new NotImplementedException();
        }
    }
}
