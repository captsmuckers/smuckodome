using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.LunchWars
{
    /// <summary>lunch_wars.gd 23-158 + 243-316 (P4-LW-09): the constants, the map geometry, settings().</summary>
    public sealed partial class LunchRules
    {
        public const double MATCH_TIME = 1200.0;
        public const double PICK_TIME = 45.0;
        public const double FIRST_WAVE = 60.0;
        public const double WAVE_EVERY = 30.0;
        public const double RECESS_LEFT = 240.0;
        public const double FORTIFY_UNTIL = 180.0;
        public const double SCALE_FROM = 300.0;
        public const double TICK = 10.0;
        public const double ALLOWANCE = 6.0;
        public const double START_MONEY = 150.0;
        public const double RANDOM_BONUS = 50.0;
        public const int SEND_CAP = 24;
        public const double SEND_RATE = 3.0;
        public const double BOSS_CD = 90.0;
        public const int SUPPLY_MAX = 130;
        public const double PIECE_HP = 500.0;
        public const double LUNCH_BACK = 10.0;
        public const double LUNCH_BACK_LATE = 20.0;
        public const double BOUNTY_R = 12.0;
        public const double XP_R = 14.0;
        public const double LAST_HIT = 0.25;
        public const double SENT_BOUNTY = 0.4;
        public const double ASSIST_T = 10.0;
        public const double ASSIST_R = 15.0;
        public const double PASSIVE_XP = 5.0;
        public const double BUYBACK_CD = 180.0;
        public const double RECALL_T = 3.0;
        public const double FOUNTAIN = 0.08;
        public const double FOUNTAIN_R = 9.5;
        public const double TOY_KID_MUL = 0.6;
        public const double NAP_BASE = 4.0;
        public const double NAP_LV = 1.4;
        public const double NAP_TEAM = 0.1;
        public const double NAP_LATE = 3.5;
        public static readonly Vector2 HOME = new Vector2(45f, 0f);
        public const double CLUB = 3.0;
        public static readonly Vector2 TABLE = new Vector2(39f, 5.5f);
        public static readonly Vector2 NAP_TENT = new Vector2(50f, 12f);
        public const double ROAD_Z = 6.0;
        public const double ALLEY_Z = -16.25;
        public static readonly Vector2 POOL = new Vector2(0f, -12.0f);
        public const double POOL_R = 1.6;
        public static readonly Vector2 SANDBOX = new Vector2(4.0f, 5.0f);
        public static readonly string[] LANES = { "MAIN ROAD", "BACK ALLEY" };
        public static readonly Vector2[] CHEST = { new Vector2(35.6f, 9.7f), new Vector2(35.6f, -12.1f) };
        public const double CHEST_W = 3.1;
        public static readonly LunchTowerDef[] TOWERS =
        {
            new LunchTowerDef(new Vector2(16.0f, 4.2f), 0, "outer"), new LunchTowerDef(new Vector2(28.5f, 4.6f), 0, "inner"),
            new LunchTowerDef(new Vector2(16.0f, -17.75f), 1, "outer"), new LunchTowerDef(new Vector2(27.5f, -17.75f), 1, "inner"),
            new LunchTowerDef(new Vector2(49.8f, 0.0f), -1, "roof"),
        };
        public static readonly GdDict<string, double> TOWER_HP = new GdDict<string, double> { ["outer"] = 1400.0, ["inner"] = 1800.0, ["roof"] = 1800.0 };
        public const double XP_BIG_TEAM = 0.1;
        public const double TOWER_PER_KID = 0.2;
        public static readonly GdDict<string, double> TOWER_RANGE = new GdDict<string, double> { ["outer"] = 9.0, ["inner"] = 9.0, ["roof"] = 10.0 };
        public const double TOWER_KIDS_YARD = 17.0;
        public const double LOCKER_X = 53.7;
        public const double LOCKER_Z0 = -6.3;
        public const double LOCKER_DZ = 1.8;
        public static readonly Vector2 SHOP = new Vector2(42.0f, 10.6f);
        public static readonly Rgba[] TREE_COLORS = { new Rgba(0.98f, 0.78f, 0.2f), new Rgba(1.0f, 0.6f, 0.82f), new Rgba(0.4f, 0.9f, 0.62f), new Rgba(0.62f, 0.78f, 1.0f) };
        /// <summary>Send toys and bosses by look (0 blocks, 1 plushies, 2 science, 3 arts) and tier.</summary>
        public static readonly LunchUnit[][] UNITS =
        {
            new[]
            {
                new LunchUnit { Name = "Brick Buddy", Hp = 60, Dmg = 8, Atk = "bonk", Arm = "hard", Spd = 2.2, Rng = 1.2, Cd = 1.0, Mass = 14, Size = new Vector3(0.6f, 0.6f, 0.6f), Sup = 1, Gold = 9, Xp = 10 },
                new LunchUnit { Name = "Brick Lobber", Hp = 70, Dmg = 9, Atk = "smash", Arm = "hard", Spd = 2.0, Rng = 6.0, Cd = 2.0, Mass = 16, Size = new Vector3(0.65f, 0.8f, 0.65f), Sup = 2, Gold = 9, Xp = 12, Ranged = true },
                new LunchUnit { Name = "Brick Tank", Hp = 230, Dmg = 16, Atk = "smash", Arm = "hard", Spd = 1.5, Rng = 1.4, Cd = 1.4, Mass = 40, Size = new Vector3(1.0f, 0.8f, 1.2f), Sup = 3, Gold = 25, Xp = 30 },
                new LunchUnit { Name = "BRICK GOLEM", Hp = 700, Dmg = 40, Atk = "smash", Arm = "hard", Spd = 1.4, Rng = 1.8, Cd = 1.6, Mass = 80, Size = new Vector3(1.3f, 2.0f, 1.3f), Sup = 6, Gold = 60, Xp = 80, Boss = true },
            },
            new[]
            {
                new LunchUnit { Name = "Fluff Pup", Hp = 30, Dmg = 5, Atk = "bonk", Arm = "soft", Spd = 3.0, Rng = 1.0, Cd = 0.7, Mass = 6, Size = new Vector3(0.5f, 0.5f, 0.5f), Sup = 1, Gold = 5, Xp = 6, Small = true },
                new LunchUnit { Name = "Bouncy Bunny", Hp = 70, Dmg = 9, Atk = "bonk", Arm = "soft", Spd = 2.8, Rng = 1.1, Cd = 0.9, Mass = 9, Size = new Vector3(0.6f, 0.7f, 0.6f), Sup = 2, Gold = 9, Xp = 10, Hop = true },
                new LunchUnit { Name = "Healing Teddy", Hp = 130, Dmg = 4, Atk = "bonk", Arm = "soft", Spd = 2.0, Rng = 1.2, Cd = 1.0, Mass = 16, Size = new Vector3(0.8f, 0.9f, 0.8f), Sup = 3, Gold = 16, Xp = 18, Heal = 7.0 },
                new LunchUnit { Name = "MEGA TEDDY", Hp = 900, Dmg = 25, Atk = "bonk", Arm = "soft", Spd = 1.5, Rng = 1.9, Cd = 1.4, Mass = 70, Size = new Vector3(1.6f, 1.9f, 1.6f), Sup = 6, Gold = 60, Xp = 80, Boss = true, Hug = true },
            },
            new[]
            {
                new LunchUnit { Name = "Wind-up Robot", Hp = 55, Dmg = 9, Atk = "bonk", Arm = "elec", Spd = 2.2, Rng = 1.2, Cd = 0.9, Mass = 12, Size = new Vector3(0.55f, 0.75f, 0.5f), Sup = 1, Gold = 8, Xp = 14, Small = true },
                new LunchUnit { Name = "Soda Rocket", Hp = 45, Dmg = 45, Atk = "smash", Arm = "hard", Spd = 3.2, Rng = 7.0, Cd = 1.0, Mass = 8, Size = new Vector3(0.4f, 0.9f, 0.4f), Sup = 2, Gold = 8, Xp = 10, Ranged = true, Once = true },
                new LunchUnit { Name = "Magnet Tank", Hp = 210, Dmg = 12, Atk = "bonk", Arm = "elec", Spd = 1.6, Rng = 1.4, Cd = 1.2, Mass = 40, Size = new Vector3(1.0f, 0.7f, 1.1f), Sup = 3, Gold = 25, Xp = 30, Magnet = true },
                new LunchUnit { Name = "MECHA-DINO", Hp = 750, Dmg = 30, Atk = "smash", Arm = "elec", Spd = 1.5, Rng = 2.0, Cd = 1.8, Mass = 80, Size = new Vector3(1.2f, 1.8f, 2.0f), Sup = 6, Gold = 60, Xp = 80, Boss = true, Stomp = true },
            },
            new[]
            {
                new LunchUnit { Name = "Paper Plane", Hp = 28, Dmg = 6, Atk = "pop", Arm = "fly", Spd = 4.0, Rng = 1.2, Cd = 0.8, Mass = 3, Size = new Vector3(0.5f, 0.25f, 0.7f), Sup = 1, Gold = 5, Xp = 6, Small = true, Fly = 1.3 },
                new LunchUnit { Name = "Glue Gunner", Hp = 80, Dmg = 7, Atk = "squirt", Arm = "soft", Spd = 2.2, Rng = 5.0, Cd = 1.5, Mass = 12, Size = new Vector3(0.6f, 0.8f, 0.6f), Sup = 2, Gold = 10, Xp = 12, Ranged = true, Glue = true },
                new LunchUnit { Name = "Paper Crane", Hp = 40, Dmg = 8, Atk = "pop", Arm = "fly", Spd = 3.4, Rng = 1.5, Cd = 0.9, Mass = 3, Size = new Vector3(0.5f, 0.3f, 0.6f), Sup = 1, Gold = 6, Xp = 8, Fly = 2.4 },
                new LunchUnit { Name = "ORIGAMI DRAGON", Hp = 600, Dmg = 30, Atk = "smash", Arm = "fly", Spd = 1.8, Rng = 4.0, Cd = 1.8, Mass = 40, Size = new Vector3(1.4f, 0.8f, 2.2f), Sup = 6, Gold = 60, Xp = 80, Ranged = true, Boss = true, Fly = 3.2 },
            }
,
        };
        public static readonly LunchUnit WAVE_ROBOT = new LunchUnit { Name = "Wind-up Robot", Hp = 55, Dmg = 9, Atk = "bonk", Arm = "elec", Spd = 2.2, Rng = 1.2, Cd = 0.9, Mass = 12, Size = new Vector3(0.55f, 0.75f, 0.5f), Sup = 1, Gold = 8, Xp = 14 };
        public static readonly LunchUnit WAVE_LOBBER = new LunchUnit { Name = "Brick Lobber", Hp = 70, Dmg = 9, Atk = "smash", Arm = "hard", Spd = 2.0, Rng = 6.0, Cd = 2.0, Mass = 16, Size = new Vector3(0.65f, 0.8f, 0.65f), Sup = 1, Gold = 9, Xp = 12, Ranged = true };
        public static readonly LunchUnit WAVE_TANK = new LunchUnit { Name = "Brick Tank", Hp = 230, Dmg = 16, Atk = "smash", Arm = "hard", Spd = 1.5, Rng = 1.4, Cd = 1.4, Mass = 40, Size = new Vector3(1.0f, 0.8f, 1.2f), Sup = 2, Gold = 25, Xp = 30 };
        public static readonly LunchUnit WAVE_MEGA = new LunchUnit { Name = "MEGA ROBOT", Hp = 700, Dmg = 30, Atk = "smash", Arm = "hard", Spd = 1.8, Rng = 1.6, Cd = 1.2, Mass = 70, Size = new Vector3(1.0f, 1.4f, 0.9f), Sup = 2, Gold = 45, Xp = 45, Mega = true };
        public static readonly LunchUnit TURRET = new LunchUnit { Name = "Block Turret", Hp = 300, Dmg = 0, Atk = "smash", Arm = "hard", Spd = 0.0, Rng = 6.0, Cd = 0.5, Mass = 30, Size = new Vector3(0.7f, 0.9f, 0.7f), Sup = 0, Gold = 20, Xp = 20, Turret = true };
        public const double MEGA_RALLY = 0.25;
        public const double MEGA_RALLY_R = 6.0;
        public const double MEGA_WAVE = 1.5;
        public const double RUSH_T = 120.0;
        public const double RUSH_DMG = 1.4;
        public const double RUSH_TAKEN = 0.65;
        public const double RUSH_SPD = 1.2;
        public const double GUARD_R = 6.0;
        public static readonly LunchSend[] SENDS =
        {
            new LunchSend { Key = "pups", Name = "FLUFF PUPS", Units = new int[][] { new[] { 1, 1, 4 } }, Cost = 35, Inc = 1, At = 45.0 },
            new LunchSend { Key = "bricks", Name = "BRICK BUDDIES", Units = new int[][] { new[] { 0, 1, 3 } }, Cost = 70, Inc = 2, At = 45.0 },
            new LunchSend { Key = "planes", Name = "PAPER PLANES", Units = new int[][] { new[] { 3, 1, 4 } }, Cost = 70, Inc = 2, At = 180.0 },
            new LunchSend { Key = "gunners", Name = "GLUE GUNNERS", Units = new int[][] { new[] { 3, 2, 2 } }, Cost = 105, Inc = 3, At = 300.0 },
            new LunchSend { Key = "teddy", Name = "HEALING TEDDY", Units = new int[][] { new[] { 1, 3, 1 }, new[] { 1, 1, 2 } }, Cost = 140, Inc = 4, At = 420.0 },
            new LunchSend { Key = "magnet", Name = "MAGNET TANK", Units = new int[][] { new[] { 2, 3, 1 } }, Cost = 175, Inc = 5, At = 540.0 },
            new LunchSend { Key = "boss", Name = "BOSS", Units = new int[][] {  }, Cost = 400, Inc = 8, At = 720.0 },
        };
        public static readonly int[] BOSS_LOOKS = { 0, 1, 2, 3 };
        /// <summary>Damage multiplier: attack type -> armour type ("bldg" = walls and towers, "kid" = players).</summary>
        public static readonly GdDict<string, GdDict<string, double>> MULT = new GdDict<string, GdDict<string, double>>
        {
            ["bonk"] = new GdDict<string, double> { ["hard"] = 1.4, ["soft"] = 1.0, ["elec"] = 1.0, ["fly"] = 0.25, ["bldg"] = 0.5, ["kid"] = 1.0 },
            ["squirt"] = new GdDict<string, double> { ["hard"] = 0.6, ["soft"] = 1.5, ["elec"] = 1.8, ["fly"] = 1.0, ["bldg"] = 0.3, ["kid"] = 0.8 },
            ["pop"] = new GdDict<string, double> { ["hard"] = 0.5, ["soft"] = 1.0, ["elec"] = 0.8, ["fly"] = 2.0, ["bldg"] = 0.3, ["kid"] = 0.8 },
            ["smash"] = new GdDict<string, double> { ["hard"] = 0.7, ["soft"] = 0.6, ["elec"] = 0.7, ["fly"] = 0.4, ["bldg"] = 2.0, ["kid"] = 0.8 },
            ["slap"] = new GdDict<string, double> { ["hard"] = 0.8, ["soft"] = 1.2, ["elec"] = 1.0, ["fly"] = 1.2, ["bldg"] = 0.4, ["kid"] = 1.0 },
        };
        public static readonly string[] HP_TEXT = { "", "[####-]", "[###--]", "[##---]", "[#----]" };
        public static readonly string[] BOT_NAMES = { "Timmy", "Ava", "Bobby", "Zoe", "Max", "Lily", "Gus", "Ruby", "Ollie", "Mia", "Finn", "Ivy" };
        public static readonly string[] SAD_ADJ = { "a soggy", "a squashed", "a lukewarm", "a suspicious", "a crustless", "a slightly licked", "a damp", "a very sad" };
        public static readonly string[] SAD_FOOD = { "tuna sandwich", "PB&J", "banana", "juice box", "cheese stick", "pudding cup", "fish-stick wrap", "egg salad sandwich" };
        public static readonly string[] SAD_DETAIL = { "and a damp napkin", "that has seen things", "and three cold fries", "and a note from Mom", "crushed flat", "and a yogurt that exploded in transit", "with the crusts cut off wrong", "and half a carrot" };
        // mode.gd
        public static readonly Rgba WHITE = new Rgba(0.95f, 0.95f, 0.95f);
        public static readonly Rgba BLACK = new Rgba(0.08f, 0.08f, 0.08f);
        public static readonly string[] TEAM_NAMES = { "RED", "BLUE" };
        public static readonly Rgba[] TEAM_COLORS = { new Rgba(0.95f, 0.25f, 0.2f), new Rgba(0.25f, 0.5f, 1.0f) };

        // ------------------------------------------------------------------ geometry (same on every peer)

        /// <summary>RED (team 0) lives on -x and attacks toward +x.</summary>
        public static double F(int t) => t == 0 ? 1.0 : -1.0;

        public static Vector3 At(int t, Vector2 v, double y = 0.0) => new Vector3((float)(-F(t) * v.X), (float)y, v.Y);

        public static bool Near2(Vector3 a, Vector3 b, double r) => new Vector2(a.X - b.X, a.Z - b.Z).LengthSquared() < r * r;

        /// <summary>Which half a point is in: 0 = RED's side, 1 = BLUE's.</summary>
        public static int Side(Vector3 pos) => pos.X < 0.0 ? 0 : 1;

        public static bool InYard(Vector3 pos, int t) => Side(pos) == t && Math.Abs(pos.X) > 30.6;

        /// <summary>Clubhouse wall slots: 3 per side. Front faces the road (the middle one is the door).</summary>
        public static List<LunchWallSlot> WallLayout()
        {
            var o = new List<LunchWallSlot>();
            double fx = HOME.X - CLUB;
            double bx = HOME.X + CLUB;
            foreach (double z in new[] { -2.0, 0.0, 2.0 })
                o.Add(new LunchWallSlot(new Vector2((float)fx, (float)z), new Vector3(0.3f, 2.2f, 2.0f), z == 0.0));
            foreach (double z in new[] { -2.0, 0.0, 2.0 })
                o.Add(new LunchWallSlot(new Vector2((float)bx, (float)z), new Vector3(0.3f, 2.2f, 2.0f), false));
            foreach (double x in new[] { HOME.X - 2.0, HOME.X, HOME.X + 2.0 })
            {
                o.Add(new LunchWallSlot(new Vector2((float)x, (float)CLUB), new Vector3(2.0f, 2.2f, 0.3f), false));
                o.Add(new LunchWallSlot(new Vector2((float)x, (float)-CLUB), new Vector3(2.0f, 2.2f, 0.3f), false));
            }
            return o;
        }

        public static List<Vector3> LanePts(int t, int lane, double off)
        {
            int e = 1 - t;
            if (lane == 0)
                return new List<Vector3> { At(t, V2(31, off * 0.5)), new Vector3(0, 0, (float)off), At(e, V2(33, off * 0.5)), At(e, V2(HOME.X - CLUB - 1.5, off * 0.4)) };
            return new List<Vector3> { At(t, V2(32, ALLEY_Z + off * 0.3)), At(e, V2(33, ALLEY_Z + off * 0.3)), At(e, V2(40, -7)), At(e, V2(HOME.X, -CLUB - 1.3)) };
        }

        static Vector2 V2(double x, double y) => new Vector2((float)x, (float)y);

        /// <summary>Where a lane's wave leaves its chest (in front of the console, on the lane side).</summary>
        public static Vector3 ChestOut(int t, int lane)
        {
            var c = CHEST[lane];
            return At(t, V2(c.X - 2.2, c.Y - 1.9));
        }

        public static Vector3 LockerPos(int t, int i) => At(t, V2(LOCKER_X, LOCKER_Z0 + i * LOCKER_DZ));

        public Vector3 SpawnPoint(int pid, int idx)
        {
            int t = Teams.Get(pid, idx % 2);
            return At(t, NAP_TENT + V2((idx % 3) * 1.3 - 1.3, (idx / 3 % 3) * 1.1 - 1.1), 1.2);
        }

        /// <summary>Pre-match SETTINGS (prematch_screen.md 4.2).</summary>
        public static List<GdDict<string, object?>> Settings()
        {
            return new List<GdDict<string, object?>>
            {
                new GdDict<string, object?>
                {
                    ["id"] = "match_time", ["label"] = "MATCH LENGTH", ["default"] = (long)MATCH_TIME, ["applies"] = "level",
                    ["choices"] = new List<object?> { new List<object?> { 900L, "15 MIN" }, new List<object?> { 1200L, "20 MIN" }, new List<object?> { 1800L, "30 MIN" } },
                    ["help"] = "When the bell rings. No LUNCH BOX stolen by then: more walls, then more towers, then more KOs win.",
                },
                new GdDict<string, object?> { ["use"] = "bots" },
            };
        }

        /// <summary>"m:ss".</summary>
        public static string Mmss(long s) => $"{s / 60}:{s % 60:00}";
    }
}
