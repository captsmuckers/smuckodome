using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Procgen;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-04: floor.gd's pure helpers and the seeded layout picks (floor.gd:269-290, 300-415 minus style_perks,
    /// 499-503, 564-581). Golden: deadline_floor2/helpers + rules (tools/port_export/deadline_floor2.gd); gate:
    /// DeadlineFloorTests.Helpers + .Rules. Seeds draw through <see cref="Seeded"/> exactly like seeded.gd.
    /// </summary>
    public static partial class Floor
    {
        /// <summary>floor.gd:269-271</summary>
        public static Vector2 RoomCenter(int r)
        {
            var R = Rooms[r];
            double x = (R.X0 + R.X1) * 0.5;
            double z = (R.Z0 + R.Z1) * 0.5;
            return new Vector2((float)x, (float)z);
        }

        /// <summary>floor.gd:274-276</summary>
        public static Vector2 DoorCenter(DoorRow d)
        {
            double mid = ((double)d.From + (double)d.To) * 0.5;
            return d.Axis == "x" ? new Vector2((float)(double)d.Coord, (float)mid) : new Vector2((float)mid, (float)(double)d.Coord);
        }

        /// <summary>floor.gd:280-287 window geometry: [wall point, outward normal, along-wall direction].</summary>
        public static Vector2[] WindowGeo(int w)
        {
            var wd = Windows[w];
            double c = wd.Coord;
            double a = wd.Along;
            double sg = wd.Out.HasValue ? (double)wd.Out.Value : (double)Math.Sign(c);
            if (wd.Axis == "x")
                return new[] { new Vector2((float)c, (float)a), new Vector2((float)sg, 0), new Vector2(0, 1) };
            return new[] { new Vector2((float)a, (float)c), new Vector2(0, (float)sg), new Vector2(1, 0) };
        }

        /// <summary>floor.gd:300-304 the room on the far side of door d from the side whose outward normal is `sgn`.</summary>
        public static int DoorFarRoom(DoorRow d, double sgn)
        {
            var c = DoorCenter(d);
            var a = RoomCenter(d.RoomA);
            double aSide = d.Axis == "z" ? (double)Math.Sign((double)a.Y - (double)c.Y) : (double)Math.Sign((double)a.X - (double)c.X);
            return aSide == sgn ? d.RoomB : d.RoomA;
        }

        /// <summary>floor.gd:307-309</summary>
        public static string ShortName(int r)
        {
            string nm = Rooms[r].Name;
            return Short.Has(nm) ? Short[nm] : nm;
        }

        /// <summary>floor.gd:317-344 door costs from `from` (Dijkstra over DOORS' prices; -1 = can't be reached).
        /// GDScript's default max_door is <c>1 &lt;&lt; 30</c>.</summary>
        public static int[] DoorCosts(int from = (int)Room.Farm, long maxDoor = 1L << 30)
        {
            int n = Rooms.Length;
            var cost = new int[n];
            for (int i = 0; i < n; i++)
                cost[i] = -1;
            cost[from] = 0;
            var done = new bool[n];
            while (true)
            {
                int u = -1;
                for (int r = 0; r < n; r++)
                {
                    if (!done[r] && cost[r] >= 0 && (u < 0 || cost[r] < cost[u]))
                        u = r;
                }
                if (u < 0)
                    break;
                done[u] = true;
                foreach (var d in Doors)
                {
                    if ((long)d.Price > maxDoor)
                        continue;
                    int v = d.RoomA == u ? d.RoomB : (d.RoomB == u ? d.RoomA : -1);
                    if (v < 0 || done[v])
                        continue;
                    int c = cost[u] + d.Price;
                    if (cost[v] < 0 || c < cost[v])
                        cost[v] = c;
                }
            }
            return cost;
        }

        /// <summary>floor.gd:348-356</summary>
        public static List<int> BoxStartSpots()
        {
            var cost = DoorCosts();
            var outL = new List<int>();
            for (int i = 0; i < BoxSpots.Length; i++)
            {
                int r = BoxSpots[i].Room;
                if (r != (int)Room.Farm && cost[r] >= 0 && cost[r] <= BoxStartMax)
                    outL.Add(i);
            }
            return outL;
        }

        /// <summary>floor.gd:359-363 the box's first spot for a level seed (Seeded(s, ["deadline_box"]).pick).</summary>
        public static int BoxStart(long s)
        {
            if (s <= 0)
                return 0;
            var el = BoxStartSpots();
            return el.Count > 0 ? new Seeded(s, new object[] { "deadline_box" }).Pick(el) : 0;
        }

        /// <summary>floor.gd:376-380</summary>
        public static List<string> ClassicPerks()
        {
            var outL = new List<string>();
            foreach (var pk in Perks)
                outL.Add(pk.Name);
            return outL;
        }

        /// <summary>floor.gd:385-394 [names, attempts used (0 = classic)].</summary>
        public static (List<string> Names, int Tries) PerkOrder(long s, bool shuffle)
        {
            var classic = ClassicPerks();
            if (s <= 0 || !shuffle)
                return (classic, 0);
            for (int a = 0; a < PerkTries; a++)
            {
                var names = new Seeded(s, new object[] { "deadline_perks", a }).Shuffled(classic);
                if (PerkOrderOk(names) == "")
                    return (names, a + 1);
            }
            return (classic, 0);
        }

        /// <summary>floor.gd:398-413 "" if fine, else why not (texts through GdFormat).</summary>
        public static string PerkOrderOk(IReadOnlyList<string> names)
        {
            if (names.Count != Perks.Length)
                return "size";
            var cost = DoorCosts();
            var cheap = DoorCosts((int)Room.Farm, 1499);
            bool core = false;
            for (int i = 0; i < names.Count; i++)
            {
                int r = Perks[i].Room;
                if (cost[r] < 0)
                    return GdFormat.F("%s unreachable", names[i]);
                if (cheap[r] != cost[r])
                    return GdFormat.F("%s behind a $1500 door", names[i]);
                if (Array.IndexOf(PerkCore, names[i]) >= 0 && cost[r] <= PerkCoreMax)
                    core = true;
            }
            return core ? "" : GdFormat.F("no BULWARK BITTERS / TRIGGER TONIC within $%d", (long)PerkCoreMax);
        }

        /// <summary>floor.gd:501-503</summary>
        public static double CeilingY(int r)
        {
            return r == (int)Room.Farm ? FarmCeil : WallH;
        }

        /// <summary>floor.gd:564-581 the door / window / stairs gaps on one wall line, as [from, to] pairs.</summary>
        public static List<double[]> GapsFor(WallLine wl)
        {
            var gaps = new List<double[]>();
            var doors = new List<DoorRow>(Doors) { ElevatorDoor };
            foreach (var d in doors)
            {
                if (d.Axis == wl.Axis && d.Coord == wl.Coord)
                    gaps.Add(new double[] { d.From, d.To });
            }
            foreach (var w in Windows)
            {
                if (w.Axis == wl.Axis && w.Coord == wl.Coord)
                    gaps.Add(new double[] { (double)w.Along - 1.0, (double)w.Along + 1.0 });
            }
            if (wl.Axis == "z" && wl.Coord == 17)
                gaps.Add(new double[] { Stairs.X - 1.0, Stairs.X + 1.0 });
            double lo = wl.From;
            double hi = wl.To;
            var outL = new List<double[]>();
            foreach (var g in gaps)
            {
                if (g[1] > lo && g[0] < hi)
                    outL.Add(g);
            }
            return outL;
        }
    }
}
