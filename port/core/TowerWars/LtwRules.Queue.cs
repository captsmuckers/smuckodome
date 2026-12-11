namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:1154-1155 boldness: bold_at(_clock).</summary>
        public static double Boldness(LtwMatch m)
        {
            return BoldAt(m.Clock);
        }

        /// <summary>line_tower_wars.gd:1166-1174 _spawn_creep: a pest of kind k (sent by yard `from`, -1 = rush hour)
        /// appears at yard i's gate. Draws m.Rand once (the global randf_range).</summary>
        public static void SpawnCreep(LtwMatch m, int i, int k, int from)
        {
            var cd = LtwTables.Creeps[k];
            double hp = cd.Hp * Boldness(m);
            int id = m.NextCid;
            m.NextCid = (m.NextCid % 65000) + 1;
            m.Creeps[id] = new LtwPest
            {
                Id = id,
                Lane = i,
                K = k,
                X = m.Rand.RandfRange(-0.5, 0.5),   // the only random draw
                Z = LtwTables.GateZ,
                Hp = hp,
                Max = hp,
                From = from,
                DotBy = i,                          // dot_by is the yard, not the sender
            };
            m.Lanes[i].Count += 1;
        }

        /// <summary>line_tower_wars.gd:1177-1191 _queue_tick: each yard's gate lets the next queued pest in.</summary>
        public static void QueueTick(LtwMatch m, double dt)
        {
            foreach (var l in m.Lanes)
            {
                if (!l.Alive)
                {
                    l.Queue.Clear();
                    l.Rq.Clear();
                    continue;
                }
                l.QT -= dt;
                if (l.QT > 0.0 || (l.Queue.Count == 0 && l.Rq.Count == 0) || l.Count >= LtwTables.MaxInLane)
                    continue;
                // Player sends and rush-hour pests take turns at the gate (rush hour never blocks a send).
                bool fromRush = l.Queue.Count == 0 || (l.Rq.Count > 0 && l.RushTurn);
                l.RushTurn = !fromRush;
                var e = fromRush ? l.Rq[0] : l.Queue[0];
                if (fromRush) l.Rq.RemoveAt(0); else l.Queue.RemoveAt(0);
                SpawnCreep(m, l.I, e.K, e.From);
                l.QT = LtwTables.SpawnGap * (VisOf(e.K) == LtwTables.CFlamingo ? 0.5 : 1.0);
            }
        }
    }
}