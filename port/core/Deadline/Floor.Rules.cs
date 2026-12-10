using System;
using System.Collections.Generic;
using System.Numerics;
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
        public static Vector2 RoomCenter(int r) => throw new NotImplementedException();

        /// <summary>floor.gd:274-276</summary>
        public static Vector2 DoorCenter(DoorRow d) => throw new NotImplementedException();

        /// <summary>floor.gd:280-287 window geometry: [wall point, outward normal, along-wall direction].</summary>
        public static Vector2[] WindowGeo(int w) => throw new NotImplementedException();

        /// <summary>floor.gd:300-304 the room on the far side of door d from the side whose outward normal is `sgn`.</summary>
        public static int DoorFarRoom(DoorRow d, double sgn) => throw new NotImplementedException();

        /// <summary>floor.gd:307-309</summary>
        public static string ShortName(int r) => throw new NotImplementedException();

        /// <summary>floor.gd:317-344 door costs from `from` (Dijkstra over DOORS' prices; -1 = can't be reached).
        /// GDScript's default max_door is <c>1 &lt;&lt; 30</c>.</summary>
        public static int[] DoorCosts(int from = (int)Room.Farm, long maxDoor = 1L << 30) => throw new NotImplementedException();

        /// <summary>floor.gd:348-356</summary>
        public static List<int> BoxStartSpots() => throw new NotImplementedException();

        /// <summary>floor.gd:359-363 the box's first spot for a level seed (Seeded(s, ["deadline_box"]).pick).</summary>
        public static int BoxStart(long s) => throw new NotImplementedException();

        /// <summary>floor.gd:376-380</summary>
        public static List<string> ClassicPerks() => throw new NotImplementedException();

        /// <summary>floor.gd:385-394 [names, attempts used (0 = classic)].</summary>
        public static (List<string> Names, int Tries) PerkOrder(long s, bool shuffle) => throw new NotImplementedException();

        /// <summary>floor.gd:398-413 "" if fine, else why not (texts through GdFormat).</summary>
        public static string PerkOrderOk(IReadOnlyList<string> names) => throw new NotImplementedException();

        /// <summary>floor.gd:501-503</summary>
        public static double CeilingY(int r) => throw new NotImplementedException();

        /// <summary>floor.gd:564-581 the door / window / stairs gaps on one wall line, as [from, to] pairs.</summary>
        public static List<double[]> GapsFor(WallLine wl) => throw new NotImplementedException();
    }
}
