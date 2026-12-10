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
        public static readonly Vector2 Lo = new Vector2(-40, -31);
        /// <summary>floor.gd:24</summary>
        public static readonly Vector2 Hi = new Vector2(40, 17);
        /// <summary>floor.gd:25</summary>
        public const double WallH = 2.6;
        /// <summary>floor.gd:26 how deep a debris heap is.</summary>
        public const double DebrisD = 0.66;
        /// <summary>floor.gd:54-55 short names for door signs.</summary>
        public static readonly GdDict<string, string> Short = new GdDict<string, string> { ["CUBICLE FARM"] = "FARM", ["CONFERENCE ROOM"] = "CONFERENCE", ["CORNER OFFICE"] = "CORNER OFFICE", ["QUARANTINE"] = "HR", ["EXECUTIVE SUITE"] = "EXEC SUITE" };
        /// <summary>floor.gd:103-112</summary>
        public static readonly WindowRow[] Windows = new WindowRow[]
        {
            new WindowRow((int)Room.Farm, "x", -24, -4),
            new WindowRow((int)Room.Farm, "x", -24, 2),
            new WindowRow((int)Room.Farm, "x", 24, -4),
            new WindowRow((int)Room.Farm, "x", 24, 2),
            new WindowRow((int)Room.Break, "z", 17, -15),
            new WindowRow((int)Room.Accounting, "x", -40, -12),
            new WindowRow((int)Room.Accounting, "z", -7, -32, 1),
            new WindowRow((int)Room.Hr, "x", -40, 11),
            new WindowRow((int)Room.Hr, "z", 5, -32, -1),
            new WindowRow((int)Room.Archives, "z", -31, -34),
            new WindowRow((int)Room.Archives, "z", -31, -18),
            new WindowRow((int)Room.Archives, "x", -40, -24),
            new WindowRow((int)Room.Exec, "z", -31, -6),
            new WindowRow((int)Room.Exec, "z", -31, 6),
            new WindowRow((int)Room.Server, "z", -31, 18),
            new WindowRow((int)Room.Sales, "x", 40, -26),
            new WindowRow((int)Room.Sales, "x", 40, -14),
            new WindowRow((int)Room.Sales, "z", -31, 32),
            new WindowRow((int)Room.Sales, "z", -7, 32, 1),
            new WindowRow((int)Room.Mail, "x", 40, 11),
            new WindowRow((int)Room.Mail, "z", 17, 32),
            new WindowRow((int)Room.Mail, "z", 5, 32, -1),
        };
        /// <summary>floor.gd:114 BOARDS: boards per window.</summary>
        public const int BoardsPerWindow = 5;
        /// <summary>floor.gd:117-118 ceiling vents: room, x, z.</summary>
        public static readonly SpotRow[] Vents = new SpotRow[]
        {
            new SpotRow((int)Room.Break, -15.5, 15.5),
            new SpotRow((int)Room.Restrooms, 21.5, 15.5),
            new SpotRow((int)Room.It, 15.5, -9.5),
            new SpotRow((int)Room.Restrooms, 14.5, 6.5),
            new SpotRow((int)Room.Copy, 2.5, -9.5),
            new SpotRow((int)Room.Conference, -10.5, -8.5),
            new SpotRow((int)Room.Corner, -22.5, -8.5),
        };
        /// <summary>floor.gd:119 the stairwell door: room, x, z.</summary>
        public static readonly SpotRow Stairs = new SpotRow((int)Room.Reception, 8.0, 16.2);
        /// <summary>floor.gd:138-145 TALL with heights and colours (Floor.Tall keeps the cells only).</summary>
        public static readonly TallRow[] TallRows = new TallRow[]
        {
            new TallRow(-36, -30, -27, -26, 2.2, new Rgba(0.5f, 0.4f, 0.3f)),
            new TallRow(-36, -30, -22, -21, 2.2, new Rgba(0.5f, 0.4f, 0.3f)),
            new TallRow(-26, -18, -27, -26, 2.2, new Rgba(0.5f, 0.4f, 0.3f)),
            new TallRow(-26, -18, -22, -21, 2.2, new Rgba(0.5f, 0.4f, 0.3f)),
            new TallRow(-4, 4, -26, -24, 0.8, new Rgba(0.3f, 0.2f, 0.14f)),
            new TallRow(14, 22, -28, -27, 2.1, new Rgba(0.15f, 0.16f, 0.2f)),
            new TallRow(14, 22, -24, -23, 2.1, new Rgba(0.15f, 0.16f, 0.2f)),
            new TallRow(29, 35, 9, 11, 0.95, new Rgba(0.6f, 0.55f, 0.45f)),
        };
        /// <summary>floor.gd:147-158</summary>
        public static readonly BuyRow[] WallBuys = new BuyRow[]
        {
            new BuyRow("KR-45 SMG", (int)Room.Farm, -15.0, -6.75, 0.0),
            new BuyRow("BR-3 BURST", (int)Room.Farm, 15.0, -6.75, 0.0),
            new BuyRow("FRAG GRENADES", (int)Room.Reception, -11.75, 8.0, 90.0),
            new BuyRow("MACHETE", (int)Room.Corner, -23.75, -9.5, 90.0),
            new BuyRow("12G PUMP", (int)Room.Break, -14.5, 5.25, 0.0),
            new BuyRow("DMR-14 MARKSMAN", (int)Room.Hr, -30.0, 16.75, 180.0),
            new BuyRow("AR-7 RIFLE", (int)Room.Exec, -10.0, -30.75, 0.0),
            new BuyRow("MK-40 LMG", (int)Room.Sales, 39.75, -20.0, -90.0),
            new BuyRow("KR-45 SMG", (int)Room.Mail, 39.75, 14.0, -90.0),
            new BuyRow("FRAG GRENADES", (int)Room.Accounting, -39.75, -9.0, 90.0),
        };
        /// <summary>floor.gd:161-169</summary>
        public static readonly BuyRow[] Perks = new BuyRow[]
        {
            new BuyRow("BULWARK BITTERS", (int)Room.Break, -23.3, 7.5, 90.0),
            new BuyRow("TRIGGER TONIC", (int)Room.Break, -23.0, 14.5, 90.0),
            new BuyRow("LAZARUS PILLS", (int)Room.Break, -12.7, 9.0, -90.0),
            new BuyRow("SHOCKWAVE SCHNAPPS", (int)Room.Break, -18.5, 16.6, 180.0),
            new BuyRow("PACKHORSE PORTER", (int)Room.It, 14.5, -16.5, 0.0),
            new BuyRow("QUICKDRAW RYE", (int)Room.Restrooms, 16.5, 16.3, 180.0),
            new BuyRow("ADRENAL SHOT", (int)Room.Conference, -0.7, -9.5, -90.0),
        };
        /// <summary>floor.gd:170-172</summary>
        public static readonly GdDict<string, string> PerkShort = new GdDict<string, string> { ["BULWARK BITTERS"] = "TAKE 5 HITS", ["TRIGGER TONIC"] = "SHOOT 30% FASTER", ["LAZARUS PILLS"] = "REVIVE 2X FASTER", ["SHOCKWAVE SCHNAPPS"] = "SHOCKWAVE WHEN DOWN", ["PACKHORSE PORTER"] = "CARRY 3 GUNS", ["QUICKDRAW RYE"] = "RELOAD 2X FASTER", ["ADRENAL SHOT"] = "RUN FASTER" };
        /// <summary>floor.gd:173-175</summary>
        public static readonly GdDict<string, string> GunShort = new GdDict<string, string> { ["KR-45 SMG"] = "SMG, FULL AUTO", ["BR-3 BURST"] = "3-ROUND BURST", ["FRAG GRENADES"] = "4 GRENADES", ["MACHETE"] = "1-HIT SWING", ["12G PUMP"] = "PUMP SHOTGUN", ["AR-7 RIFLE"] = "ASSAULT RIFLE", ["DMR-14 MARKSMAN"] = "MARKSMAN, PIERCES", ["MK-40 LMG"] = "100-ROUND LMG" };
        /// <summary>floor.gd:176</summary>
        public static readonly string[] TrapShort = { "SOAKS THE FLOOR", "GAS CLOUD", "OPENS THE SHAFT" };
        /// <summary>floor.gd:180-182 perk machine colours.</summary>
        public static readonly GdDict<string, Rgba> PerkCol = new GdDict<string, Rgba> { ["BULWARK BITTERS"] = new Rgba(0.62f, 0.1f, 0.08f), ["TRIGGER TONIC"] = new Rgba(0.88f, 0.58f, 0.12f), ["LAZARUS PILLS"] = new Rgba(0.25f, 0.7f, 0.4f), ["SHOCKWAVE SCHNAPPS"] = new Rgba(0.2f, 0.45f, 0.88f), ["PACKHORSE PORTER"] = new Rgba(0.38f, 0.24f, 0.13f), ["QUICKDRAW RYE"] = new Rgba(0.1f, 0.62f, 0.62f), ["ADRENAL SHOT"] = new Rgba(0.58f, 0.25f, 0.8f) };
        /// <summary>floor.gd:183</summary>
        public static readonly Vector2 Breaker = new Vector2(23.6f, -12.5f);
        /// <summary>floor.gd:184 where you stand to use it.</summary>
        public static readonly Vector2 Copier = new Vector2(8.5f, -14.3f);
        /// <summary>floor.gd:185-186</summary>
        public static readonly SpotRow[] BoxSpots = new SpotRow[]
        {
            new SpotRow((int)Room.Conference, -10.5, -15.8),
            new SpotRow((int)Room.Corner, -14.0, -15.8),
            new SpotRow((int)Room.Break, -16.5, 7.0),
            new SpotRow((int)Room.Restrooms, 19.5, 7.2),
            new SpotRow((int)Room.Archives, -26.0, -29.8),
            new SpotRow((int)Room.Exec, 0.0, -29.8),
            new SpotRow((int)Room.Sales, 28.0, -29.8),
            new SpotRow((int)Room.Hr, -37.0, 6.2),
        };
        /// <summary>floor.gd:188-192</summary>
        public static readonly TrapRow[] Traps = new TrapRow[]
        {
            new TrapRow("DECON SHOWERS", (int)Room.Farm, 23.65, -0.5, 0.0, -1.0, 0.0),
            new TrapRow("NERVE GAS", (int)Room.Break, -21.0, 12.4, -18.0, 5.0, 2.6),
            new TrapRow("SHAFT DOORS", (int)Room.Reception, -9.5, 16.6, -7.0, 15.9, 0.0),
        };
        /// <summary>floor.gd:193</summary>
        public static readonly Vector2 ShaftLo = new Vector2(-8.4f, 14.9f);
        /// <summary>floor.gd:194</summary>
        public static readonly Vector2 ShaftHi = new Vector2(-5.6f, 17.0f);
        /// <summary>floor.gd:195</summary>
        public static readonly Vector2 PaMic = new Vector2(0.0f, 10.6f);
        /// <summary>floor.gd:196</summary>
        public static readonly Vector2 CabLo = new Vector2(-1.8f, 17.2f);
        /// <summary>floor.gd:197</summary>
        public static readonly Vector2 CabHi = new Vector2(1.8f, 20.8f);
        /// <summary>floor.gd:198</summary>
        public const double BalconyY = 5.0;
        /// <summary>floor.gd:199</summary>
        public static readonly Vector2 BalconyLo = new Vector2(-9.0f, -7.0f);
        /// <summary>floor.gd:200</summary>
        public static readonly Vector2 BalconyHi = new Vector2(9.0f, -4.0f);
        /// <summary>floor.gd:201 the security office the riders watch from.</summary>
        public static readonly Vector3 Security = new Vector3(0.0f, 0.0f, 26.0f);
        /// <summary>floor.gd:202 where the shaft drops you back in.</summary>
        public static readonly Vector3 Lobby = new Vector3(4.0f, 1.0f, 13.0f);
        /// <summary>floor.gd:203 the Cubicle Farm, between the cubicle rows.</summary>
        public static readonly Vector3 Start = new Vector3(0.0f, 1.0f, -0.5f);
        /// <summary>floor.gd:206-247</summary>
        public static readonly JunkRow[] Junk = new JunkRow[]
        {
            new JunkRow("Monitor", "furniture/computerScreen", new Vector3(0.55f, 0.4f, 0.2f), 5.0, (int)Room.Farm, -10.0, -1.5),
            new JunkRow("Monitor", "furniture/computerScreen", new Vector3(0.55f, 0.4f, 0.2f), 5.0, (int)Room.Farm, 0.5, -1.4),
            new JunkRow("Monitor", "furniture/computerScreen", new Vector3(0.55f, 0.4f, 0.2f), 5.0, (int)Room.Farm, 10.0, 0.0),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Farm, -14.0, 0.0),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Farm, 5.0, -5.5),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Farm, 14.0, 4.0),
            new JunkRow("Potted plant", "furniture/pottedPlant", new Vector3(0.45f, 0.8f, 0.45f), 6.0, (int)Room.Farm, -22.5, -6.0),
            new JunkRow("Potted plant", "furniture/pottedPlant", new Vector3(0.45f, 0.8f, 0.45f), 6.0, (int)Room.Farm, 22.5, 4.0),
            new JunkRow("Water-cooler jug", "", new Vector3(0.36f, 0.5f, 0.36f), 18.0, (int)Room.Farm, -20.0, 4.0),
            new JunkRow("Trash can", "furniture/trashcan", new Vector3(0.4f, 0.5f, 0.4f), 4.0, (int)Room.Farm, 4.0, 0.0),
            new JunkRow("Stapler", "", new Vector3(0.3f, 0.12f, 0.1f), 0.8, (int)Room.Farm, -6.0, -0.5),
            new JunkRow("Keyboard", "", new Vector3(0.5f, 0.05f, 0.18f), 1.2, (int)Room.Farm, 7.0, -0.8),
            new JunkRow("Box of files", "furniture/cardboardBoxClosed", new Vector3(0.5f, 0.4f, 0.4f), 6.0, (int)Room.Farm, 18.0, -5.0),
            new JunkRow("Coffee pot", "", new Vector3(0.2f, 0.3f, 0.2f), 2.0, (int)Room.Break, -22.0, 9.0),
            new JunkRow("Fridge", "furniture/kitchenFridge", new Vector3(0.8f, 1.7f, 0.8f), 60.0, (int)Room.Break, -14.5, 12.5),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Break, -18.0, 10.0),
            new JunkRow("Potted plant", "furniture/pottedPlant", new Vector3(0.45f, 0.8f, 0.45f), 6.0, (int)Room.Reception, -10.5, 15.5),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Reception, 0.0, 11.5),
            new JunkRow("Monitor", "furniture/computerScreen", new Vector3(0.55f, 0.4f, 0.2f), 5.0, (int)Room.Reception, 2.0, 8.3),
            new JunkRow("Paper ream", "", new Vector3(0.3f, 0.12f, 0.22f), 2.5, (int)Room.Copy, 3.0, -12.0),
            new JunkRow("Paper ream", "", new Vector3(0.3f, 0.12f, 0.22f), 2.5, (int)Room.Copy, 4.0, -9.0),
            new JunkRow("Paper ream", "", new Vector3(0.3f, 0.12f, 0.22f), 2.5, (int)Room.Copy, 10.0, -9.0),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Conference, -6.0, -9.5),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Conference, -6.0, -14.5),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Conference, -2.0, -12.0),
            new JunkRow("Trophy", "", new Vector3(0.2f, 0.4f, 0.2f), 3.0, (int)Room.Corner, -22.5, -15.5),
            new JunkRow("Monitor", "furniture/computerScreen", new Vector3(0.55f, 0.4f, 0.2f), 5.0, (int)Room.It, 17.0, -12.5),
            new JunkRow("Box of cables", "furniture/cardboardBoxOpen", new Vector3(0.5f, 0.4f, 0.4f), 5.0, (int)Room.It, 22.0, -8.5),
            new JunkRow("Plunger", "", new Vector3(0.15f, 0.6f, 0.15f), 1.5, (int)Room.Restrooms, 16.0, 12.0),
            new JunkRow("Trash can", "furniture/trashcan", new Vector3(0.4f, 0.5f, 0.4f), 4.0, (int)Room.Restrooms, 18.0, 15.0),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Accounting, -31.0, -10.0),
            new JunkRow("Box of files", "furniture/cardboardBoxClosed", new Vector3(0.5f, 0.4f, 0.4f), 6.0, (int)Room.Archives, -28.0, -24.0),
            new JunkRow("Monitor", "furniture/computerScreen", new Vector3(0.55f, 0.4f, 0.2f), 5.0, (int)Room.Sales, 32.0, -20.0),
            new JunkRow("Desk chair", "furniture/chairDesk", new Vector3(0.6f, 0.9f, 0.6f), 10.0, (int)Room.Sales, 26.5, -10.0),
            new JunkRow("Potted plant", "furniture/pottedPlant", new Vector3(0.45f, 0.8f, 0.45f), 6.0, (int)Room.Exec, 10.5, -19.0),
            new JunkRow("Trash can", "furniture/trashcan", new Vector3(0.4f, 0.5f, 0.4f), 4.0, (int)Room.Hr, -26.0, 7.0),
        };
        /// <summary>floor.gd:347</summary>
        public const int BoxStartMax = 1250;
        /// <summary>floor.gd:369</summary>
        public const bool PerkShuffle = true;
        /// <summary>floor.gd:370 one of them within $1000 of doors.</summary>
        public static readonly string[] PerkCore = { "BULWARK BITTERS", "TRIGGER TONIC" };
        /// <summary>floor.gd:371</summary>
        public const int PerkCoreMax = 1000;
        /// <summary>floor.gd:372</summary>
        public const int PerkTries = 20;
        /// <summary>floor.gd:496 the Cubicle Farm is the atrium.</summary>
        public const double FarmCeil = 7.0;
    }
}
