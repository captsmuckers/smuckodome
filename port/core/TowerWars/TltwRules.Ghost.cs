using System;
using System.Collections.Generic;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        /// <summary>team_line_tower_wars.gd 2781-2786 _key_at: the yard cell (L * N + ci) under a world point, or -1.</summary>
        public static int KeyAt(double x, double z)
        {
            int L = TltwGrid.LaneAt(x);
            if (L < 0)
                return -1;
            int ci = TltwGrid.CiAt(L, x, z);
            return ci >= 0 ? L * TltwGrid.N + ci : -1;
        }

        /// <summary>team_line_tower_wars.gd 2557-2569 _client_can_build: the cell is free, its yard is open and a tower
        /// there leaves the patio reachable (from what this peer sees).</summary>
        public static bool ClientCanBuild(TltwClient v, int key)
        {
            if (v.Occ.Has(key))
                return false;
            int L = key / TltwGrid.N;
            if (v.Cs.Lanes == null || !v.Cs.Lanes.Has(L))
                return false;
            var g = new byte[TltwGrid.N];
            foreach (var k2 in v.Occ.Keys())
                if (k2 / TltwGrid.N == L)
                    g[k2 % TltwGrid.N] = 1;
            return TltwGrid.EntryOpen(TltwGrid.Flow(g, key % TltwGrid.N));
        }

        /// <summary>
        /// team_line_tower_wars.gd 2826-2844 ghost_problem: why tower k can't go on key, client side ("" = fine; the
        /// server checks again): something's there, no yard, the money, the path closed, a walking pest on it (not a
        /// drone: kind 3). pests: the drawn pests (kind, world x, world z).
        /// </summary>
        public static string GhostProblem(TltwClient v, int key, int k, IEnumerable<(int K, double X, double Z)> pests)
        {
            if (v.Occ.Has(key))
                return "Something's already there";
            var mine = v.Cs.Me.Get(v.MyId, null!);
            if (mine == null)
                return "No alley";
            long cost = ((long[])TltwTables.Towers[k]["cost"]!)[0];
            if (mine.Gold < cost)
                return "Need $" + (cost - mine.Gold) + " more";
            if (!ClientCanBuild(v, key))
                return "That would close the path";
            var pos = TltwGrid.CellXz(key / TltwGrid.N, key % TltwGrid.N);
            foreach (var (pk, x, z) in pests)
                if (pk != 3 && Math.Abs(x - pos.X) < TltwGrid.Cell * 0.9 && Math.Abs(z - pos.Y) < TltwGrid.Cell * 0.9)
                    return "A pest is in the way";
            return "";
        }
    }
}
