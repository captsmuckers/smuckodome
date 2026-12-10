using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>games/deadline/floor.gd:33 the room enum (indices into <see cref="Floor.Rooms"/>).</summary>
    public enum Room
    {
        Farm, Break, Reception, Restrooms, Copy, It, Conference, Corner, Cab, Accounting, Hr, Archives, Exec, Server, Sales, Mail,
    }

    /// <summary>floor.gd:34 ROOMS row: name, x0, x1, z0, z1.</summary>
    public sealed record RoomRow(string Name, int X0, int X1, int Z0, int Z1);

    /// <summary>floor.gd:57-82 DOORS row: name, price, room a, room b, wall axis ("z" = the wall runs along x at
    /// constant z), wall coord, gap from, gap to, debris.</summary>
    public sealed record DoorRow(string Name, int Price, int RoomA, int RoomB, string Axis, int Coord, int From, int To, bool Debris = false);

    /// <summary>floor.gd:85-98 WALLS / OUTER row: axis, coord, from, to.</summary>
    public sealed record WallLine(string Axis, int Coord, int From, int To);

    /// <summary>
    /// The layout data and grid helpers of games/deadline/floor.gd that the walk grid (grid.gd) needs: lines 19-24,
    /// 33-98, 122-145 (data) and 249-298 (cell_at, center, room_at, blocks). The rest of floor.gd (building,
    /// windows, wall buys, perks) is ported with the Deadline mode. Data copied as written; colours left out.
    /// </summary>
    public static partial class Floor
    {
        public const int X0 = -40;   // floor.gd:19
        public const int Z0 = -31;   // :20
        public const int W = 80;     // :21 grid cells along x
        public const int H = 52;     // :22 grid cells along z (48 for the floor + 4 for the elevator cab)

        /// <summary>floor.gd:34-52.</summary>
        public static readonly RoomRow[] Rooms =
        {
            new RoomRow("CUBICLE FARM", -24, 24, -7, 5),
            new RoomRow("BREAK ROOM", -24, -12, 5, 17),
            new RoomRow("RECEPTION", -12, 12, 5, 17),
            new RoomRow("RESTROOMS", 12, 24, 5, 17),
            new RoomRow("PROTOTYPE LAB", 0, 12, -17, -7),
            new RoomRow("IT CLOSET", 12, 24, -17, -7),
            new RoomRow("CONFERENCE ROOM", -12, 0, -17, -7),
            new RoomRow("CORNER OFFICE", -24, -12, -17, -7),
            new RoomRow("ELEVATOR", -2, 2, 17, 21),
            // round 4: the wings and the north band
            new RoomRow("PHARMACY", -40, -24, -17, -7),
            new RoomRow("QUARANTINE", -40, -24, 5, 17),
            new RoomRow("SPECIMEN VAULT", -40, -12, -31, -17),
            new RoomRow("EXECUTIVE SUITE", -12, 12, -31, -17),
            new RoomRow("SERVER ROOM", 12, 24, -31, -17),
            new RoomRow("SALES FLOOR", 24, 40, -31, -7),
            new RoomRow("MAILROOM", 24, 40, 5, 17),
        };

        /// <summary>floor.gd:60-81.</summary>
        public static readonly DoorRow[] Doors =
        {
            new DoorRow("CONFERENCE ROOM", 1000, (int)Room.Farm, (int)Room.Conference, "z", -7, -7, -5),
            new DoorRow("PROTOTYPE LAB", 1000, (int)Room.Farm, (int)Room.Copy, "z", -7, 5, 7),
            new DoorRow("CORNER OFFICE", 1250, (int)Room.Conference, (int)Room.Corner, "x", -12, -13, -11),
            new DoorRow("IT CLOSET", 1250, (int)Room.Copy, (int)Room.It, "x", 12, -13, -11),
            new DoorRow("BREAK ROOM", 750, (int)Room.Farm, (int)Room.Break, "z", 5, -19, -17),
            new DoorRow("RECEPTION", 750, (int)Room.Farm, (int)Room.Reception, "z", 5, -1, 1),
            new DoorRow("RESTROOMS", 750, (int)Room.Reception, (int)Room.Restrooms, "x", 12, 10, 12),
            // round 4
            new DoorRow("PHARMACY", 1250, (int)Room.Corner, (int)Room.Accounting, "x", -24, -13, -11, true),
            new DoorRow("QUARANTINE", 1000, (int)Room.Break, (int)Room.Hr, "x", -24, 10, 12),
            new DoorRow("SPECIMEN VAULT", 1000, (int)Room.Accounting, (int)Room.Archives, "z", -17, -33, -31),
            new DoorRow("SPECIMEN VAULT", 1250, (int)Room.Corner, (int)Room.Archives, "z", -17, -19, -17, true),
            new DoorRow("EXECUTIVE SUITE", 1500, (int)Room.Conference, (int)Room.Exec, "z", -17, -4, -2),
            new DoorRow("EXECUTIVE SUITE", 1500, (int)Room.Copy, (int)Room.Exec, "z", -17, 2, 4),
            new DoorRow("EXECUTIVE SUITE", 1250, (int)Room.Archives, (int)Room.Exec, "x", -12, -25, -23, true),
            new DoorRow("SERVER ROOM", 1250, (int)Room.It, (int)Room.Server, "z", -17, 16, 18),
            new DoorRow("SERVER ROOM", 1250, (int)Room.Exec, (int)Room.Server, "x", 12, -25, -23),
            new DoorRow("SALES FLOOR", 1250, (int)Room.Server, (int)Room.Sales, "x", 24, -25, -23, true),
            new DoorRow("SALES FLOOR", 1250, (int)Room.It, (int)Room.Sales, "x", 24, -10, -8),
            new DoorRow("MAILROOM", 1000, (int)Room.Restrooms, (int)Room.Mail, "x", 24, 14, 16),
        };

        /// <summary>floor.gd:82.</summary>
        public static readonly DoorRow ElevatorDoor = new DoorRow("ELEVATOR", 0, (int)Room.Reception, (int)Room.Cab, "z", 17, -2, 2);

        /// <summary>floor.gd:85-94 interior walls (full lines; door gaps are closed edges that open with the door).</summary>
        public static readonly WallLine[] Walls =
        {
            new WallLine("z", -7, -24, 24), new WallLine("z", 5, -24, 24),
            new WallLine("x", -12, -17, -7), new WallLine("x", 0, -17, -7), new WallLine("x", 12, -17, -7),
            new WallLine("x", -12, 5, 17), new WallLine("x", 12, 5, 17),
            new WallLine("x", -2, 17, 21), new WallLine("x", 2, 17, 21), new WallLine("z", 21, -2, 2),
            // round 4: the old outer walls that are inside now, and the new rooms' walls
            new WallLine("z", -17, -40, 24),
            new WallLine("x", -24, -17, -7), new WallLine("x", -24, 5, 17), new WallLine("x", 24, -31, -7), new WallLine("x", 24, 5, 17),
            new WallLine("x", -12, -31, -17), new WallLine("x", 12, -31, -17),
        };

        /// <summary>floor.gd:95-98.</summary>
        public static readonly WallLine[] Outer =
        {
            new WallLine("z", -31, -40, 40), new WallLine("z", 17, -40, 40), new WallLine("x", -40, -31, -7), new WallLine("x", -40, 5, 17),
            new WallLine("x", 40, -31, -7), new WallLine("x", 40, 5, 17),
            // the two light wells beside the Cubicle Farm
            new WallLine("z", -7, -40, -24), new WallLine("z", 5, -40, -24), new WallLine("x", -24, -7, 5),
            new WallLine("z", -7, 24, 40), new WallLine("z", 5, 24, 40), new WallLine("x", 24, -7, 5),
        };

        /// <summary>floor.gd:122-133 blocked cells (furniture you can't walk through): x0, x1, z0, z1 (whole metres).</summary>
        public static readonly int[][] Blocks =
        {
            // cubicle islands (the training loop)
            new[] { -12, -8, -4, -2 }, new[] { -2, 2, -4, -2 }, new[] { 8, 12, -4, -2 }, new[] { -12, -8, 1, 3 }, new[] { -2, 2, 1, 3 }, new[] { 8, 12, 1, 3 },
            new[] { -9, -3, -13, -11 },      // conference table
            new[] { 7, 10, -17, -15 },       // the Big Copier
            new[] { 19, 23, -11, -10 }, new[] { 19, 23, -15, -14 },   // server racks
            new[] { -20, -16, -13, -11 },    // the boss's desk
            new[] { -24, -22, 13, 16 },      // break-room counter
            new[] { -3, 3, 9, 10 },          // reception desk
            new[] { 22, 24, 9, 13 },         // restroom stalls
        };

        /// <summary>floor.gd:135-136 cubicle islands.</summary>
        public static readonly int[][] Cubes =
        {
            new[] { 28, 31, -27, -24 }, new[] { 33, 36, -27, -24 }, new[] { 28, 31, -15, -12 }, new[] { 33, 36, -15, -12 },
            new[] { -36, -32, -14, -12 }, new[] { -30, -26, -14, -12 }, new[] { -36, -33, 10, 12 }, new[] { -30, -27, 10, 12 },
        };

        /// <summary>floor.gd:138-145 tall furniture: x0, x1, z0, z1 (height and colour are visual: left out here).</summary>
        public static readonly int[][] Tall =
        {
            new[] { -36, -30, -27, -26 }, new[] { -36, -30, -22, -21 },    // archive shelves
            new[] { -26, -18, -27, -26 }, new[] { -26, -18, -22, -21 },
            new[] { -4, 4, -26, -24 },                                     // the boardroom table
            new[] { 14, 22, -28, -27 }, new[] { 14, 22, -24, -23 },        // server racks
            new[] { 29, 35, 9, 11 },                                       // mail sorting table
        };

        /// <summary>floor.gd:249-254 cell_at: the cell index of a point, -1 off the grid.</summary>
        public static int CellAt(double x, double z)
        {
            int i = (int)Math.Floor(x - X0);
            int j = (int)Math.Floor(z - Z0);
            if (i < 0 || j < 0 || i >= W || j >= H)
                return -1;
            return j * W + i;
        }

        /// <summary>floor.gd:257-258 center (Vector2: float).</summary>
        public static Vector2 Center(int c) => new Vector2((float)(X0 + (c % W) + 0.5), (float)(Z0 + (c / W) + 0.5));

        /// <summary>floor.gd:261-266 room_at: the first room whose rectangle (edges included) holds the point, or -1.</summary>
        public static int RoomAt(double x, double z)
        {
            for (int r = 0; r < Rooms.Length; r++)
            {
                var R = Rooms[r];
                if (x >= R.X0 && x <= R.X1 && z >= R.Z0 && z <= R.Z1)
                    return r;
            }
            return -1;
        }

        /// <summary>floor.gd:291-296 blocks(): every blocked rectangle (BLOCKS, then CUBES, then TALL).</summary>
        public static List<int[]> AllBlocks()
        {
            var output = new List<int[]>(Blocks);
            output.AddRange(Cubes);
            output.AddRange(Tall);
            return output;
        }
    }
}
