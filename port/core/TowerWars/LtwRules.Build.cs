using System;
using System.Numerics;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:873-880 _creep_near_cell: a walking (not flying) pest of yard i stands on cell c.</summary>
        public static bool CreepNearCell(LtwMatch m, int i, int c)
        {
            Vector2 cc = LtwGrid.CellCenter(c);
            foreach (var kv in m.Creeps)
            {
                var d = kv.Value;
                if (d.Lane == i && !LtwTables.Creeps[d.K].Fly)
                {
                    if (Math.Abs(d.X - cc.X) < LtwGrid.Cell * 0.95 && Math.Abs(d.Z - cc.Y) < LtwGrid.Cell * 0.95)
                        return true;
                }
            }
            return false;
        }

        /// <summary>line_tower_wars.gd:884-906 build_problem: why a gadget can't go on cell c of yard i ("" = it can).
        /// Player-visible text, exactly as the GDScript writes it.</summary>
        public static string BuildProblem(LtwMatch m, int i, int c)
        {
            var l = m.Lanes[i];
            if (c < 0)
                return "not in the alley";
            if (c == LtwGrid.Entry || c == LtwGrid.Exit)
                return "keep the gate path clear";
            if (l.Kinds[c] != 0)
                return "something's already here";
            if (CreepNearCell(m, i, c))
                return "a pest is in the way";
            var k2 = (byte[])l.Kinds.Clone();
            k2[c] = 1;
            var d2 = LtwGrid.ComputeDist(k2);
            if (float.IsPositiveInfinity(d2[LtwGrid.Entry]))
                return "that would BLOCK the path (pests must always get through)";
            foreach (var kv in m.Creeps)
            {
                var d = kv.Value;
                if (d.Lane != i || LtwTables.Creeps[d.K].Fly)
                    continue;
                int cc = LtwGrid.CellAt(d.X, d.Z);
                if (cc >= 0 && float.IsPositiveInfinity(d2[cc]))
                    return "that would trap a pest";
            }
            return "";
        }
    }
}
