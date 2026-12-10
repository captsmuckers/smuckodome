using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// game.gd WEAPONS row (game.gd:91-121): dmg, cd (cooldown), mag (-1 = never runs out), res (reserve; 0 = no
    /// reloads), rl (reload seconds), kind, push; the optional keys are null when the row has no such key (GDScript
    /// reads them with <c>.get(key, default)</c>; keep that default at the call site).
    /// </summary>
    public sealed record WeaponSpec
    {
        public double Dmg { get; init; }
        public double Cd { get; init; }
        public int Mag { get; init; }
        public int Res { get; init; }
        public double Rl { get; init; }
        public string Kind { get; init; } = "line";
        public double Push { get; init; }
        /// <summary>"rng": hitscan reach (callers default 26 m).</summary>
        public double? Rng { get; init; }
        /// <summary>"price": wall price (wall guns, frags, machete).</summary>
        public int? Price { get; init; }
        /// <summary>"refill": ammo at the same wall.</summary>
        public int? Refill { get; init; }
        public int? Pierce { get; init; }
        public int? Pellets { get; init; }
    }

    /// <summary>game.gd GUN_SFX row: [event, pitch, size].</summary>
    public sealed record GunSfx(string Event, double Pitch, double Size);

    /// <summary>game.gd DROPS row: [name, model, line].</summary>
    public sealed record DropRow(string Name, string Model, string Line);

    /// <summary>game.gd PERK_INFO row: price, model, look (bottle / pills / shot), what.</summary>
    public sealed record PerkInfo(int Price, string Model, string Look, string What);

    /// <summary>
    /// The tuning tables of games/deadline/game.gd: lines 69-247 (consts, enums) plus the other pure consts of the
    /// file, each with its line (card P4-DL-01). Numbers as written. Colours, preloads and engine-only consts
    /// (BTN_* colours, AWAY, shaders, lab tables) stay with the mode.
    /// </summary>
    public static class DeadlineTables
    {
        // ------------------------------------------------------------------ tuning (game.gd:70-89)
        /// <summary>game.gd:70</summary>
        public const int StartMoney = 500;
        /// <summary>game.gd:71 hits before you go down.</summary>
        public const int Hits = 3;
        /// <summary>game.gd:72 no hits for this long = health back.</summary>
        public const double RegenT = 4.0;
        /// <summary>game.gd:73</summary>
        public const double BleedT = 30.0;
        /// <summary>game.gd:74</summary>
        public const double ReviveT = 4.0;
        /// <summary>game.gd:75</summary>
        public const double ReviveR = 1.6;
        /// <summary>game.gd:76 (owner 2026-12-06: "minimum 60 seconds between deadline levels"; was 22 s).</summary>
        public const double BreakT = 60.0;
        /// <summary>game.gd:78 (owner 2026-12-06: 30 s before the first round).</summary>
        public const double FirstBreak = 30.0;
        /// <summary>game.gd:79 a squad of only bots starts the next hour this far into it.</summary>
        public const double BotReadyT = 6.0;
        /// <summary>game.gd:80 (CoD: 2 s between spawns in round 1, x0.95 a round, never under SPAWN_MIN).</summary>
        public const double SpawnDelay = 2.0;
        /// <summary>game.gd:81</summary>
        public const double SpawnMin = 0.1;
        /// <summary>game.gd:82</summary>
        public const int Cap = 24;
        /// <summary>game.gd:83 seconds per board you put back.</summary>
        public const double BoardT = 0.9;
        /// <summary>game.gd:84 $ per round per player from boards.</summary>
        public const int BoardCap = 200;
        /// <summary>game.gd:85</summary>
        public const int HitPay = 10;
        /// <summary>game.gd:86-87 CoD: a kill pays 50 (body), 100 (headshot), 130 (melee). Thrown junk pays 100.</summary>
        public static readonly GdDict<string, int> KillPay = new GdDict<string, int>
        {
            ["gun"] = 50, ["head"] = 100, ["prop"] = 100, ["melee"] = 130, ["trap"] = 50, ["boom"] = 50,
        };
        /// <summary>game.gd:88 headshot damage.</summary>
        public const double HeadX = 2.0;
        /// <summary>game.gd:89 bots (no camera): this share of their shots are headshots.</summary>
        public const double BotHead = 0.2;

        // ------------------------------------------------------------------ weapons (game.gd:93-121)
        /// <summary>game.gd:98-121 WEAPONS, in file order.</summary>
        public static readonly GdDict<string, WeaponSpec> Weapons = new GdDict<string, WeaponSpec>
        {
            ["P9 PISTOL"] = new WeaponSpec { Dmg = 34.0, Cd = 0.22, Mag = 12, Res = 84, Rl = 1.3, Kind = "line", Push = 1.5 },
            // wall guns
            ["KR-45 SMG"] = new WeaponSpec { Dmg = 38.0, Cd = 0.075, Mag = 30, Res = 180, Rl = 1.9, Kind = "line", Push = 1.0, Rng = 22.0, Price = 500, Refill = 250 },
            ["BR-3 BURST"] = new WeaponSpec { Dmg = 70.0, Cd = 0.42, Mag = 30, Res = 180, Rl = 2.2, Kind = "burst", Push = 1.5, Price = 750, Refill = 375 },
            ["12G PUMP"] = new WeaponSpec { Dmg = 55.0, Cd = 0.85, Mag = 6, Res = 42, Rl = 3.0, Kind = "pellets", Push = 3.5, Pellets = 8, Price = 1000, Refill = 500 },
            ["AR-7 RIFLE"] = new WeaponSpec { Dmg = 80.0, Cd = 0.11, Mag = 30, Res = 210, Rl = 2.2, Kind = "line", Push = 1.6, Pierce = 2, Price = 1200, Refill = 600 },
            ["DMR-14 MARKSMAN"] = new WeaponSpec { Dmg = 260.0, Cd = 0.45, Mag = 10, Res = 60, Rl = 2.6, Kind = "line", Push = 4.0, Pierce = 4, Rng = 45.0, Price = 1500, Refill = 750 },
            ["MK-40 LMG"] = new WeaponSpec { Dmg = 85.0, Cd = 0.09, Mag = 100, Res = 300, Rl = 4.5, Kind = "line", Push = 1.8, Pierce = 2, Price = 1750, Refill = 875 },
            // (round 3: not a gun any more, see _nade_press: the wall in Reception sells a full pack at "price")
            ["FRAG GRENADES"] = new WeaponSpec { Dmg = 380.0, Cd = 0.8, Mag = 3, Res = 0, Rl = 0.0, Kind = "nade", Push = 9.0, Price = 250, Refill = 250 },
            ["MACHETE"] = new WeaponSpec { Dmg = 520.0, Cd = 0.55, Mag = -1, Res = 0, Rl = 0.0, Kind = "club", Push = 11.0, Price = 1500, Refill = 0 },
            // Black Budget crate rolls (box only)
            [".50 HAND CANNON"] = new WeaponSpec { Dmg = 300.0, Cd = 0.5, Mag = 6, Res = 36, Rl = 2.4, Kind = "line", Push = 8.0, Pierce = 3 },
            ["FLAMETHROWER"] = new WeaponSpec { Dmg = 22.0, Cd = 0.08, Mag = 120, Res = 240, Rl = 3.0, Kind = "cone", Push = 2.5 },
            ["MINIGUN"] = new WeaponSpec { Dmg = 70.0, Cd = 0.05, Mag = 150, Res = 450, Rl = 5.0, Kind = "line", Push = 1.6, Pierce = 2 },
            ["ROCKET LAUNCHER"] = new WeaponSpec { Dmg = 900.0, Cd = 1.1, Mag = 1, Res = 12, Rl = 2.4, Kind = "rocket", Push = 12.0 },
            ["CHAINSAW"] = new WeaponSpec { Dmg = 45.0, Cd = 0.1, Mag = -1, Res = 0, Rl = 0.0, Kind = "shred", Push = 2.0 },
            ["BEEPER DECOY"] = new WeaponSpec { Dmg = 520.0, Cd = 1.0, Mag = 1, Res = 2, Rl = 1.0, Kind = "nade", Push = 10.0 },
            ["SONIC CANNON"] = new WeaponSpec { Dmg = 3.0, Cd = 0.1, Mag = 80, Res = 160, Rl = 2.0, Kind = "speaker", Push = 8.5 },
            ["FLARE GUN"] = new WeaponSpec { Dmg = 0.0, Cd = 0.1, Mag = 150, Res = 300, Rl = 1.5, Kind = "laser", Push = 0.0 },
            ["DUD GRENADE"] = new WeaponSpec { Dmg = 1.0, Cd = 0.5, Mag = 1, Res = 0, Rl = 0.0, Kind = "trophy", Push = 0.5 },
            // the wonder weapons (CoD's Ray Gun / Thundergun spot): lab prototypes
            ["THE MELTDOWN"] = new WeaponSpec { Dmg = 450.0, Cd = 0.7, Mag = 20, Res = 60, Rl = 2.6, Kind = "coffee", Push = 6.0 },
            ["RIPSAW DISC"] = new WeaponSpec { Dmg = 260.0, Cd = 1.7, Mag = 4, Res = 8, Rl = 1.6, Kind = "fax", Push = 7.0 },
        };

        /// <summary>game.gd:126-129 gunshots by weapon: [event, pitch, size]. An upgrade fires lower and louder.</summary>
        public static readonly GdDict<string, GunSfx> GunSfxTable = new GdDict<string, GunSfx>
        {
            ["P9 PISTOL"] = new GunSfx("dl_pistol", 1.0, 0.9), ["KR-45 SMG"] = new GunSfx("dl_smg", 1.0, 0.8), ["MINIGUN"] = new GunSfx("dl_minigun", 1.0, 0.95),
            ["BR-3 BURST"] = new GunSfx("dl_rifle", 1.08, 0.95), ["AR-7 RIFLE"] = new GunSfx("dl_rifle", 1.0, 1.0), ["MK-40 LMG"] = new GunSfx("dl_rifle", 0.86, 1.15),
            ["DMR-14 MARKSMAN"] = new GunSfx("dl_sniper", 1.0, 1.3), ["12G PUMP"] = new GunSfx("dl_shotgun", 1.0, 1.15), [".50 HAND CANNON"] = new GunSfx("dl_magnum", 1.0, 1.2),
            ["ROCKET LAUNCHER"] = new GunSfx("dl_rocket", 1.0, 1.3), ["THE MELTDOWN"] = new GunSfx("dl_launcher", 0.8, 1.2),
            ["DUD GRENADE"] = new GunSfx("click", 1.2, 0.5),
        };

        /// <summary>game.gd:132-134 Black Budget crate: roll, weight (never one you're holding).</summary>
        public static readonly (string Name, int Weight)[] Rolls =
        {
            (".50 HAND CANNON", 14), ("MINIGUN", 9), ("ROCKET LAUNCHER", 7), ("FLAMETHROWER", 9), ("CHAINSAW", 7),
            ("BEEPER DECOY", 11), ("SONIC CANNON", 8), ("FLARE GUN", 7), ("DUD GRENADE", 7), ("THE MELTDOWN", 5), ("RIPSAW DISC", 6),
            ("12G PUMP", 8), ("AR-7 RIFLE", 6), ("MK-40 LMG", 6), ("DMR-14 MARKSMAN", 6), ("KR-45 SMG", 5), ("BR-3 BURST", 5), ("MACHETE", 4),
        };
        /// <summary>game.gd:135 ammo for an upgrade at its wall.</summary>
        public const int CopyRefill = 1500;
        /// <summary>game.gd:136 CoD: two guns (PACKHORSE PORTER makes it three).</summary>
        public const int Slots = 2;
        /// <summary>game.gd:137</summary>
        public const int BoxPrice = 950;
        /// <summary>game.gd:138 THE AUGMENTOR (CoD's Pack-a-Punch; the code still calls it the copier).</summary>
        public const int CopierPrice = 3000;
        /// <summary>game.gd:139</summary>
        public const int TrapPrice = 1000;
        /// <summary>game.gd:140</summary>
        public const double TrapOn = 25.0;
        /// <summary>game.gd:141</summary>
        public const double TrapCool = 60.0;
        /// <summary>game.gd:143-146 what THE AUGMENTOR makes of each weapon.</summary>
        public static readonly GdDict<string, string> CopyNames = new GdDict<string, string>
        {
            ["P9 PISTOL"] = "MERCY KILLER", ["KR-45 SMG"] = "BULLET HOSE", ["BR-3 BURST"] = "TRIPLE TAP", ["12G PUMP"] = "MEAT GRINDER",
            ["AR-7 RIFLE"] = "AR-7 REAPER", ["DMR-14 MARKSMAN"] = "HEADHUNTER", ["MK-40 LMG"] = "DEATH METAL", ["FRAG GRENADES"] = "CLUSTER FRAGS",
            ["MACHETE"] = "BUTCHER'S BILL", [".50 HAND CANNON"] = "JUDGE AND JURY", ["FLAMETHROWER"] = "DRAGON'S BREATH", ["MINIGUN"] = "LEAD STORM",
            ["ROCKET LAUNCHER"] = "WARHEAD", ["CHAINSAW"] = "THE DISMEMBERER", ["BEEPER DECOY"] = "DINNER BELL", ["SONIC CANNON"] = "BANSHEE",
            ["FLARE GUN"] = "SIGNAL FIRE", ["DUD GRENADE"] = "STILL A DUD", ["THE MELTDOWN"] = "CRITICAL MASS", ["RIPSAW DISC"] = "WIDOWMAKER",
        };
        /// <summary>game.gd:150-152 power-up drops: name, model, line (CoD: Max Ammo, Double Points, Insta-Kill,
        /// Nuke, Carpenter, Fire Sale).</summary>
        public static readonly DropRow[] Drops =
        {
            new DropRow("AMMO CACHE", "survival/box", "FULL AMMO"), new DropRow("HAZARD PAY", "", "2x $"),
            new DropRow("KILL ORDER", "", "1-HIT KILLS"), new DropRow("AIRSTRIKE", "", "EVERYONE DROPS"),
            new DropRow("LOCKDOWN", "wear/hardhat", "WINDOWS FIXED"), new DropRow("LIQUIDATION", "survival/box-large", "CRATE $10"),
        };
        /// <summary>game.gd:153 per kill.</summary>
        public const double DropChance = 0.025;
        /// <summary>game.gd:154 CoD's cap.</summary>
        public const int DropsPerRound = 4;
        /// <summary>game.gd:155</summary>
        public const int SurplusPrice = 10;
        /// <summary>game.gd:157 new-type callouts (one each, the first time).</summary>
        public static readonly GdDict<int, string> Callouts = new GdDict<int, string>
        {
            [1] = "BLOATER: HE POPS", [2] = "CHARGER: SIDESTEP HIM", [3] = "DRAGGER: HE DRAGS YOU OFF", [5] = "PATIENT ZERO",
        };

        /// <summary>game.gd:161-169 perks (CoD's perk-a-colas), in file order.</summary>
        public static readonly GdDict<string, PerkInfo> PerkInfos = new GdDict<string, PerkInfo>
        {
            ["BULWARK BITTERS"] = new PerkInfo(2500, "", "bottle", "take 5 hits instead of 3"),
            ["TRIGGER TONIC"] = new PerkInfo(2000, "", "bottle", "+30% fire rate"),
            ["LAZARUS PILLS"] = new PerkInfo(1500, "", "pills", "revive twice as fast (solo: pick yourself up, 3 times)"),
            ["SHOCKWAVE SCHNAPPS"] = new PerkInfo(2000, "", "bottle", "a shockwave when you go down or reload an empty magazine"),
            ["PACKHORSE PORTER"] = new PerkInfo(4000, "", "bottle", "a third weapon slot ({rotate|vote} swaps)"),
            ["QUICKDRAW RYE"] = new PerkInfo(3000, "", "bottle", "reload twice as fast"),
            ["ADRENAL SHOT"] = new PerkInfo(2000, "", "shot", "run faster"),
        };
        /// <summary>game.gd:170</summary>
        public const int MaxPerks = 4;
        /// <summary>game.gd:172-173 HUD perk icons: a letter on the perk's colour.</summary>
        public static readonly GdDict<string, string> PerkLetter = new GdDict<string, string>
        {
            ["BULWARK BITTERS"] = "B", ["TRIGGER TONIC"] = "T", ["LAZARUS PILLS"] = "L", ["SHOCKWAVE SCHNAPPS"] = "S", ["PACKHORSE PORTER"] = "P",
            ["QUICKDRAW RYE"] = "Q", ["ADRENAL SHOT"] = "A",
        };

        /// <summary>game.gd:176 ST_NAMES, indexed by <see cref="DlSt"/>.</summary>
        public static readonly string[] StNames = { "", "OUT COLD", "balcony", "clocked out", "new hire" };

        /// <summary>game.gd:208 the shift's seed prefix (scripts/procgen/level_seed.gd).</summary>
        public const string SeedPrefix = "deadline";
        /// <summary>game.gd:209</summary>
        public static readonly string[] SeedLabs = { "deadline_box_start", "deadline_perk_shuffle", "deadline_perk_fixed" };
        /// <summary>game.gd:227</summary>
        public const double DropLife = 26.0;
        /// <summary>game.gd:228</summary>
        public const double ElevatorT = 60.0;
        /// <summary>game.gd:229</summary>
        public const int Midnight = 16;
        /// <summary>game.gd:242 the Corner Office safe (the Easter egg).</summary>
        public static readonly Vector2 Safe = new Vector2(-18.0f, -10.3f);
        /// <summary>game.gd:243 the IT Closet "data upload".</summary>
        public static readonly Vector2 Upload = new Vector2(17.0f, -12.5f);
        /// <summary>game.gd:244</summary>
        public const double UploadT = 45.0;
        /// <summary>game.gd:245 the 3 desk radios.</summary>
        public static readonly Vector2[] Radios = { new Vector2(-22.6f, -15.6f), new Vector2(11.4f, -8.0f), new Vector2(23.0f, 15.8f) };

        // ------------------------------------------------------------------ consts further down game.gd
        /// <summary>game.gd:588 a CoD squad is 4.</summary>
        public const int Squad = 4;
        /// <summary>game.gd:589</summary>
        public static readonly string[] FillerNames = { "Gary", "Linda", "Doug", "Trish", "Marv", "Deb", "Stu", "Rhonda" };
        /// <summary>game.gd:656 rounds 1-5 are 25/30/50/70/90% of the CoD round size.</summary>
        public static readonly double[] RoundRamp = { 0.25, 0.3, 0.5, 0.7, 0.9 };
        /// <summary>game.gd:817 the leaving chime this long before the doors shut.</summary>
        public const double ElWarn = 10.0;
        /// <summary>game.gd:818 a CLOCK OUT press inside the car: the doors shut this soon.</summary>
        public const double ElClockout = 5.0;
        /// <summary>game.gd:1264</summary>
        public const double AdrenalK = 1.1;
        /// <summary>game.gd:1265</summary>
        public const double StinkK = 0.8;
        /// <summary>game.gd:1288 Profiles.MOVE.shooter.ads (scripts/feel/profiles.gd; read it from Feel.Profiles).</summary>
        public const string AdsSpeedFrom = "Profiles.MOVE.shooter.ads";
        /// <summary>game.gd:1342 radians, ~1 degree.</summary>
        public const double HipSpread = 0.018;
        /// <summary>game.gd:1356</summary>
        public const int NadeMax = 4;
        /// <summary>game.gd:1357</summary>
        public const int NadeStart = 2;
        /// <summary>game.gd:1358</summary>
        public const double NadeCd = 0.9;
        /// <summary>game.gd:1382 last stand: the loaner P9 does half damage...</summary>
        public const double DownDmg = 0.5;
        /// <summary>game.gd:1383 ...with one magazine and this many spare rounds.</summary>
        public const int DownRes = 12;
        /// <summary>game.gd:1471 weapon kinds the shooter's client predicts.</summary>
        public static readonly string[] LocalKinds = { "line", "burst", "pellets", "rocket", "coffee" };
        /// <summary>game.gd:1986</summary>
        public const double MuzzleBlock = 1.2;
        /// <summary>game.gd:1987 head sphere radius (x the type's scale).</summary>
        public const double HeadR = 0.26;
        /// <summary>game.gd:2080 coworker position history kept for lag rewind.</summary>
        public const double ZhistT = 0.5;
        /// <summary>game.gd:2129</summary>
        public const double CamTrust = 4.5;
        /// <summary>game.gd:2208</summary>
        public const double BlastHigh = 2.7;
        /// <summary>game.gd:2585 copy tray time.</summary>
        public const double TrayT = 15.0;
        /// <summary>game.gd:3300</summary>
        public const double RebuildR = 2.0;
        /// <summary>game.gd:4227 (1 hit &lt; 4 headshot &lt; 2 kill &lt; 3 headshot kill).</summary>
        public static readonly int[] MarkRank = { 0, 1, 3, 4, 2 };
        /// <summary>game.gd:4485-4487 weapon codes on the wire (append only: codes are indices).</summary>
        public static readonly string[] WKeys =
        {
            "P9 PISTOL", "KR-45 SMG", "FLAMETHROWER", "FRAG GRENADES", "MACHETE", ".50 HAND CANNON", "RIPSAW DISC",
            "BEEPER DECOY", "SONIC CANNON", "FLARE GUN", "CHAINSAW", "THE MELTDOWN", "DUD GRENADE", "12G PUMP",
            "MINIGUN", "AR-7 RIFLE", "BR-3 BURST", "DMR-14 MARKSMAN", "MK-40 LMG", "ROCKET LAUNCHER",
        };
        /// <summary>game.gd:5597</summary>
        public const int MeleeBit = 512;
        /// <summary>game.gd:5598 aim down sights.</summary>
        public const int AdsBit = 1024;
        /// <summary>game.gd:5599 throw a grenade.</summary>
        public const int NadeBit = 2048;
    }
}
