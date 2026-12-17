using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    public static partial class LtwRules
    {
        /// <summary>line_tower_wars.gd:240-246 lane_of_pos: the yard whose x a world x is nearest (round half away
        /// from zero, as GDScript's round), or -1.</summary>
        public static int LaneOfPos(double x, int nLanes)
        {
            if (nLanes <= 0)
                return -1;
            int i = (int)Math.Round(x / LtwSetup.Spacing + (nLanes - 1) * 0.5, MidpointRounding.AwayFromZero);
            return i < 0 || i >= nLanes ? -1 : i;
        }

        /// <summary>
        /// line_tower_wars.gd _map_data: every yard (grey board strip to its right, the lawn green or grey when overrun, a
        /// gold edge for yours, else its lane colour), the gadgets, the pests (red, a boss gold and bigger), the other
        /// kids (their lane colour lightened 0.3, white with no yard), you. Null with no yards. pests: (kind, x, z);
        /// kids: (pid, x, z) of everyone drawn; laneOfPid: the yard of a pid (or -1).
        /// </summary>
        public static TwMap? MapData(LtwClient v, int nLanes, long myPid, Func<long, int> laneOfPid, IEnumerable<(int K, float X, float Z)> pests,
            IEnumerable<(long Pid, float X, float Z)> kids)
        {
            if (nLanes <= 0 || v.Cl.Count == 0)
                return null;
            double x0 = LtwSetup.LaneX(0, nLanes) - LtwGrid.HalfW - 1.0;
            double x1 = LtwSetup.LaneX(nLanes - 1, nLanes) + LtwBots.DriveX + 2.0;
            var o = new TwMap { X = (float)x0, Z = (float)(LtwTables.GateZ - 0.5), W = (float)(x1 - x0), H = (float)(LtwTables.DoorZ - LtwTables.GateZ + 1.0) };
            int li = laneOfPid(myPid);
            for (int i = 0; i < nLanes; i++)
            {
                double lx = LtwSetup.LaneX(i, nLanes);
                bool alive = i < v.Cl.Count && v.Cl[i].Alive;
                var lc = LtwTables.LaneColors[i % LtwTables.LaneColors.Length];
                o.Rects.Add(((float)(lx + LtwGrid.HalfW + 0.6), (float)-LtwGrid.HalfL, 3.2f, (float)(LtwGrid.HalfL * 2.0), new Rgba(0.6f, 0.58f, 0.56f), null));
                o.Rects.Add(((float)(lx - LtwGrid.HalfW), (float)-LtwGrid.HalfL, (float)(LtwGrid.HalfW * 2.0), (float)(LtwGrid.HalfL * 2.0),
                    alive ? new Rgba(0.36f, 0.62f, 0.28f) : new Rgba(0.3f, 0.3f, 0.3f), i == li ? new Rgba(1f, 0.85f, 0.25f) : lc));
                var kinds = v.VisKinds[i];
                for (int c = 0; c < kinds.Length; c++)
                    if (kinds[c] != 0)
                    {
                        var cc = LtwGrid.CellCenter(c);
                        o.Towers.Add(((float)(lx + cc.X), cc.Y, LtwTables.TowerCol[kinds[c]], LtwGrid.Cell * 0.8));
                    }
            }
            foreach (var (k, x, z) in pests)
            {
                bool boss = LtwTables.Creeps[k].Boss;
                o.Dots.Add((x, z, boss ? new Rgba(1f, 0.85f, 0.2f) : new Rgba(1f, 0.3f, 0.25f), boss ? 3.0 : 1.7));
            }
            foreach (var (pid, x, z) in kids)
            {
                if (pid == myPid)
                {
                    o.Me = (x, z);
                    continue;
                }
                int pl = laneOfPid(pid);
                o.Dots.Add((x, z, pl >= 0 ? LtwTables.LaneColors[pl % LtwTables.LaneColors.Length].Lightened(0.3) : Rgba.White, 2.6));
            }
            return o;
        }

        /// <summary>line_tower_wars.gd _ui_map_hover: the yard under a minimap point (its name, "(you)", lives and income or
        /// Overrun, pests on the way, its target). Null off the yards.</summary>
        public static LtwTip? MapHover(LtwClient v, int nLanes, double x)
        {
            int i = LaneOfPos(x, nLanes);
            if (i < 0 || i >= v.Cl.Count)
                return null;
            var r = v.Cl[i];
            long coming = 0;
            if (i < v.Cc.Count)
                foreach (var n in v.Cc[i])
                    coming += n;
            int t = r.Target;
            return new LtwTip
            {
                Title = r.Name + (i == v.MyLane ? "  (you)" : ""),
                C = LtwTables.LaneColors[i % LtwTables.LaneColors.Length],
                Lines = new List<string>
                {
                    r.Alive ? GdFormat.F("%d lives · income +%d", r.Lives, r.Inc) : "Overrun",
                    GdFormat.F("%d pests on the way", coming),
                    "Sends to " + (t >= 0 ? v.Cl[t].Name : "-"),
                },
                Hint = "Click: look there",
            };
        }
    }
}
