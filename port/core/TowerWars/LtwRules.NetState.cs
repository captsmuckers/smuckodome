using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:2070-2106 _shared_state: the shared per-yard state every client gets.</summary>
        public static GdDict<string, object?> SharedState(LtwMatch m)
        {
            var rows = new List<object?>();
            var comings = new List<long[]>();
            foreach (var l in m.Lanes)
            {
                // What is coming at this yard: the gate queue, then the rush-hour queue.
                var coming = new long[LtwTables.Creeps.Length];   // coming.resize(CREEPS.size()); coming.fill(0)
                foreach (var e in l.Queue)
                    coming[e.K] += 1;
                foreach (var e in l.Rq)
                    coming[e.K] += 1;
                comings.Add(coming);

                // Stock, refill %, research state and seconds left, gadget count: one packed array (ltw_net budget).
                var pk = new List<byte>();
                for (int k = 0; k < LtwTables.Creeps.Length; k++)
                    pk.Add((byte)GdMath.ClampI(l.Stock[k], 0, 255));
                for (int k = 0; k < LtwTables.Creeps.Length; k++)
                    pk.Add((byte)GdMath.ClampI((long)(l.StT[k] / LtwTables.Creeps[k].Rs * 100.0), 0, 100));
                for (int s = 0; s < Races.Slots; s++)
                    pk.Add((byte)l.Res[KindFor(Math.Max(0, l.Race), s)]);
                foreach (var v in ResLeft(l))
                    pk.Add((byte)GdMath.ClampI(v, 0, 255));
                pk.Add((byte)Math.Min(l.Towers.Count, 255));
                pk.Add((byte)(RaceShown(m, l) + 1));

                rows.Add(new List<object?>
                {
                    l.Pid, l.Name, l.Lives, l.Alive,
                    (long)l.Gold,
                    (long)(LtwTables.BaseIncome + l.Inc + l.Tgold),
                    (long)TargetOf(m, l.I),
                    (long)(LtwGrid.PathLen(l.Dist) * 10.0),
                    pk.ToArray(),
                });
            }
            foreach (var kv in m.Creeps)   // every pest on the lawn counts as coming at its yard
                comings[kv.Value.Lane][kv.Value.K] += 1;
            var c = new List<byte[]>();
            foreach (var coming in comings)   // (18 kinds per yard: bytes keep ltw_net in budget)
            {
                var pb = new List<byte>();
                foreach (var x in coming)
                    pb.Add((byte)Math.Min(x, 255));
                c.Add(pb.ToArray());
            }
            var st = new GdDict<string, object?>();
            st["l"] = rows;
            st["c"] = c;
            st["it"] = (long)Math.Ceiling(m.IncomeT);
            st["el"] = (long)m.Clock;
            st["rush"] = m.Clock >= LtwTables.RushAt;
            if (m.Picking)
                st["pick"] = (long)Math.Ceiling(m.PickT);
            return st;
        }
    }
}
