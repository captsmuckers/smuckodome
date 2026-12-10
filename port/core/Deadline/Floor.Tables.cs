using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>floor.gd:103-112 WINDOWS row: room, wall axis, wall coord, centre along the wall, outward sign (null =
    /// away from the middle: the sign of the wall coord).</summary>
    public sealed record WindowRow(int Room, string Axis, int Coord, int Along, int? Out = null);

    /// <summary>A room and a floor-plan spot: floor.gd VENTS / STAIRS (room, x, z) and BOX_SPOTS rows.</summary>
    public sealed record SpotRow(int Room, double X, double Z);

    /// <summary>floor.gd:138-145 TALL row: x0, x1, z0, z1, height, colour.</summary>
    public sealed record TallRow(int X0, int X1, int Z0, int Z1, double Height, Rgba Color);

    /// <summary>floor.gd:147-168 WALLBUYS / PERKS row: weapon or perk name, room, x, z, yaw (degrees, facing into
    /// the room).</summary>
    public sealed record BuyRow(string Name, int Room, double X, double Z, double Yaw);

    /// <summary>floor.gd:188-192 TRAPS row: name, room, panel x, z, zone centre x, z, zone radius.</summary>
    public sealed record TrapRow(string Name, int Room, double PanelX, double PanelZ, double ZoneX, double ZoneZ, double ZoneR);

    /// <summary>floor.gd:206-247 JUNK row: name, model ("" = none), size, mass, room, x, z.</summary>
    public sealed record JunkRow(string Name, string Model, Vector3 Size, double Mass, int Room, double X, double Z);

    /// <summary>
    /// Card P4-DL-03: the rest of floor.gd's tables (floor.gd:23-26, 54-56, 82, 103-247, 347, 369-372, 496), data
    /// copied as written (colours as <see cref="Rgba"/>, Vector2 / Vector3 as System.Numerics). Golden:
    /// deadline_floor2/tables (tools/port_export/deadline_floor2.gd); gate: DeadlineFloorTests.Tables.
    /// Each member is a stub property: the card replaces it with a <c>static readonly</c> field or a <c>const</c> of the
    /// same name and type (a const where the type allows it).
    /// </summary>
    public static partial class Floor
    {
        /// <summary>floor.gd:23 the floor's bounds (wall_in, labs).</summary>
        public static Vector2 Lo => throw new NotImplementedException();
        /// <summary>floor.gd:24</summary>
        public static Vector2 Hi => throw new NotImplementedException();
        /// <summary>floor.gd:25</summary>
        public static double WallH => throw new NotImplementedException();
        /// <summary>floor.gd:26 how deep a debris heap is.</summary>
        public static double DebrisD => throw new NotImplementedException();
        /// <summary>floor.gd:54-55 short names for door signs.</summary>
        public static GdDict<string, string> Short => throw new NotImplementedException();
        /// <summary>floor.gd:103-112</summary>
        public static WindowRow[] Windows => throw new NotImplementedException();
        /// <summary>floor.gd:114 BOARDS: boards per window.</summary>
        public static int BoardsPerWindow => throw new NotImplementedException();
        /// <summary>floor.gd:117-118 ceiling vents: room, x, z.</summary>
        public static SpotRow[] Vents => throw new NotImplementedException();
        /// <summary>floor.gd:119 the stairwell door: room, x, z.</summary>
        public static SpotRow Stairs => throw new NotImplementedException();
        /// <summary>floor.gd:138-145 TALL with heights and colours (Floor.Tall keeps the cells only).</summary>
        public static TallRow[] TallRows => throw new NotImplementedException();
        /// <summary>floor.gd:147-158</summary>
        public static BuyRow[] WallBuys => throw new NotImplementedException();
        /// <summary>floor.gd:161-169</summary>
        public static BuyRow[] Perks => throw new NotImplementedException();
        /// <summary>floor.gd:170-172</summary>
        public static GdDict<string, string> PerkShort => throw new NotImplementedException();
        /// <summary>floor.gd:173-175</summary>
        public static GdDict<string, string> GunShort => throw new NotImplementedException();
        /// <summary>floor.gd:176</summary>
        public static string[] TrapShort => throw new NotImplementedException();
        /// <summary>floor.gd:180-182 perk machine colours.</summary>
        public static GdDict<string, Rgba> PerkCol => throw new NotImplementedException();
        /// <summary>floor.gd:183</summary>
        public static Vector2 Breaker => throw new NotImplementedException();
        /// <summary>floor.gd:184 where you stand to use it.</summary>
        public static Vector2 Copier => throw new NotImplementedException();
        /// <summary>floor.gd:185-186</summary>
        public static SpotRow[] BoxSpots => throw new NotImplementedException();
        /// <summary>floor.gd:188-192</summary>
        public static TrapRow[] Traps => throw new NotImplementedException();
        /// <summary>floor.gd:193</summary>
        public static Vector2 ShaftLo => throw new NotImplementedException();
        /// <summary>floor.gd:194</summary>
        public static Vector2 ShaftHi => throw new NotImplementedException();
        /// <summary>floor.gd:195</summary>
        public static Vector2 PaMic => throw new NotImplementedException();
        /// <summary>floor.gd:196</summary>
        public static Vector2 CabLo => throw new NotImplementedException();
        /// <summary>floor.gd:197</summary>
        public static Vector2 CabHi => throw new NotImplementedException();
        /// <summary>floor.gd:198</summary>
        public static double BalconyY => throw new NotImplementedException();
        /// <summary>floor.gd:199</summary>
        public static Vector2 BalconyLo => throw new NotImplementedException();
        /// <summary>floor.gd:200</summary>
        public static Vector2 BalconyHi => throw new NotImplementedException();
        /// <summary>floor.gd:201 the security office the riders watch from.</summary>
        public static Vector3 Security => throw new NotImplementedException();
        /// <summary>floor.gd:202 where the shaft drops you back in.</summary>
        public static Vector3 Lobby => throw new NotImplementedException();
        /// <summary>floor.gd:203 the Cubicle Farm, between the cubicle rows.</summary>
        public static Vector3 Start => throw new NotImplementedException();
        /// <summary>floor.gd:206-247</summary>
        public static JunkRow[] Junk => throw new NotImplementedException();
        /// <summary>floor.gd:347</summary>
        public static int BoxStartMax => throw new NotImplementedException();
        /// <summary>floor.gd:369</summary>
        public static bool PerkShuffle => throw new NotImplementedException();
        /// <summary>floor.gd:370 one of them within $1000 of doors.</summary>
        public static string[] PerkCore => throw new NotImplementedException();
        /// <summary>floor.gd:371</summary>
        public static int PerkCoreMax => throw new NotImplementedException();
        /// <summary>floor.gd:372</summary>
        public static int PerkTries => throw new NotImplementedException();
        /// <summary>floor.gd:496 the Cubicle Farm is the atrium.</summary>
        public static double FarmCeil => throw new NotImplementedException();
    }
}
