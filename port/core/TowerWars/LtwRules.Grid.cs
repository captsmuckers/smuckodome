namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1073-1085 _grid_changed, the server half (written, not a card): a new path when
        /// a tile changed, the auras always; the client sync becomes a log entry (m.GridLog).</summary>
        public static void GridChanged(LtwMatch m, int i, bool path = true)
        {
            LtwLane l = m.Lanes[i];
            if (path)
            {
                l.Dist = LtwGrid.ComputeDist(l.Kinds);
                l.Nxt = LtwGrid.ComputeNext(l.Kinds, l.Dist);
            }
            Auras(l);
            m.GridLog.Add((i, path));
        }
    }
}
