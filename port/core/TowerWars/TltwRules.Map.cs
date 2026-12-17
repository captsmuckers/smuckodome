using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class TltwRules
    {
        public const double WalkZ = 16.0;   // team_line_tower_wars.gd:75 WALK_Z (the sidewalk)

        /// <summary>
        /// team_line_tower_wars.gd _map_data: the street, each open yard's patio and lawn (gold edge for yours, else its team
        /// colour; as wide as the furthest open yard reaches), the towers (_occ), the pests (red; the truck, kind 4, gold
        /// and bigger), the other kids (their team colour lightened 0.35), you. Null before the first state.
        /// </summary>
        public static TwMap? MapData(TltwClient v, IEnumerable<(int K, float X, float Z)> pests, IEnumerable<(long Pid, int Team, float X, float Z)> kids)
        {
            var lanes = v.Cs.Lanes;
            if (lanes == null)
                return null;
            int reach = 1;
            foreach (var kv in lanes)
                reach = Math.Max(reach, kv.Key % TltwGrid.MaxLanes + 1);
            double xm = TltwGrid.Street + TltwGrid.Pitch * reach + 0.5;
            var o = new TwMap { X = (float)-xm, Z = (float)(TltwGrid.GridTop - 1.0), W = (float)(xm * 2.0), H = (float)(WalkZ + 1.5 - TltwGrid.GridTop + 1.0) };
            o.Rects.Add(((float)(-TltwGrid.Street + 1.0), (float)(TltwGrid.GridTop - 1.0), (float)(TltwGrid.Street * 2.0 - 2.0), (float)(WalkZ + 2.5 - TltwGrid.GridTop),
                new Rgba(0.3f, 0.29f, 0.33f), null));
            double w = TltwGrid.Cols * TltwGrid.Cell;
            foreach (var kv in lanes)
            {
                int L = kv.Key;
                double lx = TltwGrid.LaneX(L);
                bool mine = kv.Value.Pid == v.MyId;
                var tc = TeamRules.TeamColors[L / TltwGrid.MaxLanes];
                o.Rects.Add(((float)(lx - w * 0.5), (float)(TltwGrid.GridBot + 0.3), (float)w, (float)(WalkZ - TltwGrid.GridBot - 1.0), new Rgba(0.72f, 0.56f, 0.44f), null));
                o.Rects.Add(((float)(lx - w * 0.5), (float)TltwGrid.GridTop, (float)w, (float)(TltwGrid.Rows * TltwGrid.Cell), new Rgba(0.36f, 0.62f, 0.28f),
                    mine ? new Rgba(1f, 0.85f, 0.25f) : tc));
            }
            foreach (var kv in v.Occ)
            {
                var tw = kv.Value;
                var p = TltwGrid.CellXz(tw[0], tw[1]);
                o.Towers.Add((p.X, p.Y, TltwTables.TowerCol[tw[2]], TltwGrid.Cell * 0.8));
            }
            foreach (var (k, x, z) in pests)
            {
                bool boss = k == 4;
                o.Dots.Add((x, z, boss ? new Rgba(1f, 0.85f, 0.2f) : new Rgba(1f, 0.3f, 0.25f), boss ? 3.0 : 1.7));
            }
            foreach (var (pid, team, x, z) in kids)
            {
                if (pid == v.MyId)
                {
                    o.Me = (x, z);
                    continue;
                }
                o.Dots.Add((x, z, TeamRules.TeamColors[Math.Clamp(team, 0, 1)].Lightened(0.35), 2.6));
            }
            return o;
        }

        /// <summary>team_line_tower_wars.gd _ui_map_hover: the open yard under a minimap x (its name, team and flamingos,
        /// pests in / at the gate). Null off the yards.</summary>
        public static LtwTip? MapHover(TltwClient v, double x)
        {
            int L = TltwGrid.LaneAt(x);
            var lanes = v.Cs.Lanes;
            if (L < 0 || lanes == null || !lanes.Has(L))
                return null;
            var ln = lanes[L];
            int t = L / TltwGrid.MaxLanes;
            var tm = v.Cs.Team;
            long fl = tm != null && t < tm.Count ? tm[t].Lives : 0;
            return new LtwTip
            {
                Title = ln.Name,
                C = TeamRules.TeamColors[t],
                Lines = new List<string> { GdFormat.F("%s team · %d flamingos", TltwTables.TeamNames[t], fl), GdFormat.F("%d pests in, %d at the gate", ln.N, ln.Q) },
                Hint = "Click: look there",
            };
        }
    }
}
