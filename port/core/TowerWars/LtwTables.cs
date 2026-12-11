using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>One send (pest) kind: line_tower_wars.gd:110-132 CREEPS. Vis = -1 when the row has no "vis" key.</summary>
    public sealed record LtwCreepKind
    {
        public string Name { get; init; } = "";
        public long Cost { get; init; }
        public long Inc { get; init; }
        public double Hp { get; init; }
        public double Spd { get; init; }
        public string Arm { get; init; } = "";
        public long Lives { get; init; }
        public long Bounty { get; init; }
        public double Unlock { get; init; }
        public long N { get; init; }
        public long Stock { get; init; }
        public double Rs { get; init; }
        public bool Fly { get; init; }
        public bool Boss { get; init; }
        public bool Heavy { get; init; }
        public bool Crown { get; init; }
        public int Vis { get; init; } = -1;
        public double? Sc { get; init; }
        public Rgba? Col { get; init; }
        public string Tip { get; init; } = "";
    }

    /// <summary>
    /// Line Tower Wars' data tables (scripts/modes/line_tower_wars.gd:68-133, 693-712): TOWERS / BRANCH over every race
    /// (index = kind: 0 = nothing, then 5 gadgets per race) as the GDScript Dictionaries, and CREEPS. Data only (checked
    /// by LtwTablesTests.Rows against golden ltw_rules/rows). The rules over them are LtwRules.*.cs.
    /// A row value is a string, bool, double, long, double[] (a GDScript Array of floats) or long[] (of ints).
    /// </summary>
    public static class LtwTables
    {
        public const int TierN = 6;                 // :133 TIER_N sends per tier
        public const double OvertimeAt = 1200.0;    // :45 OVERTIME_AT
        public const double OvertimeT = 300.0;      // :46 OVERTIME_T
        public const double BoldT = 300.0;          // :52 BOLD_T
        public const int MaxQueue = 40;             // :53 MAX_QUEUE
        public const double BounceImmune = 3.0;     // :54 BOUNCE_IMMUNE
        // batch 2 (P4-TW-06 / 07 / 08)
        public const double GateZ = -LtwGrid.HalfL - 1.0;   // :30 GATE_Z: pests appear here
        public const double DoorZ = LtwGrid.HalfL + 2.8;    // :31 DOOR_Z: ...and get in here
        public const double SpawnGap = 0.4;         // :48 SPAWN_GAP
        public const int MaxInLane = 70;            // :49 MAX_IN_LANE
        public const double SellBack = 0.75;        // :50 SELL_BACK
        public const long MaxLives = 40;            // :55 MAX_LIVES
        public const double BuildT = 1.5;           // :59 BUILD_T
        public static readonly double[] UpT = { 0.0, 0.0, 2.0, 3.0, 4.0 };   // :60 UP_T
        public const double ResearchT = 20.0;       // :100 RESEARCH_T
        public const int CFlamingo = 4;             // :145 C_FLAMINGO
        // batch 3 (P4-TW-10)
        public const double BaseIncome = 10.0;      // :38 BASE_INCOME
        public const double IncomeT = 12.0;         // :39 INCOME_T
        public const double RushAt = 780.0;         // :44 RUSH_AT
        public const double RushT = 20.0;           // :47 RUSH_T
        public const int CGnome = 0, CRaccoon = 1, CMower = 2, CDrone = 3, CTruck = 5;   // :141-146

        /// <summary>:93 RESEARCH0 + :97 RESEARCH_COST (index = kind): price of a kind's level-4 research.</summary>
        public static readonly long[] ResearchCost = BuildResearch();

        static long[] BuildResearch()
        {
            var out_ = new List<long> { 0, 120, 180, 200, 150, 180 };
            for (int r = 1; r < Races.N; r++)
                for (int s = 0; s < Races.Slots; s++)
                    out_.Add(Races.Research[r - 1][s]);
            return out_.ToArray();
        }

        static GdDict<string, object?> D(params (string Key, object? Value)[] kv)
        {
            var d = new GdDict<string, object?>();
            foreach (var (k, v) in kv)
                d[k] = v;
            return d;
        }

        /// <summary>:68-75 TOWERS0 (the backyard race, kinds 0-5).</summary>
        static readonly GdDict<string, object?>[] Towers0 =
        {
            D(),
            D(("name", "SPRINKLER"), ("tip", "cheap: build your maze with these"), ("cost", new long[] { 15L, 20L, 40L }), ("dmg", new double[] { 8.0, 18.0, 40.0 }), ("cd", new double[] { 0.7, 0.7, 0.7 }), ("rng", new double[] { 3.2, 3.5, 3.9 }), ("dt", "water"), ("air", false)),
            D(("name", "BALL LAUNCHER"), ("tip", "long range, the only thing that hits DRONES"), ("cost", new long[] { 35L, 60L, 110L }), ("dmg", new double[] { 26.0, 58.0, 125.0 }), ("cd", new double[] { 1.1, 1.1, 1.0 }), ("rng", new double[] { 6.0, 6.6, 7.2 }), ("dt", "impact"), ("air", true)),
            D(("name", "BBQ GRILL"), ("tip", "splash fire, roasts raccoons"), ("cost", new long[] { 45L, 80L, 140L }), ("dmg", new double[] { 15.0, 32.0, 70.0 }), ("cd", new double[] { 1.4, 1.4, 1.3 }), ("rng", new double[] { 3.4, 3.7, 4.0 }), ("dt", "fire"), ("air", false), ("splash", 1.6)),
            D(("name", "KIDDIE POOL"), ("tip", "slows every pest nearby"), ("cost", new long[] { 30L, 50L, 90L }), ("dmg", new double[] { 3.0, 7.0, 14.0 }), ("cd", new double[] { 0.25, 0.25, 0.25 }), ("rng", new double[] { 2.6, 3.0, 3.4 }), ("dt", "water"), ("air", false), ("slow", new double[] { 0.35, 0.5, 0.6 }), ("pulse", true)),
            D(("name", "TRAMPOLINE"), ("tip", "bounces a pest back up the path"), ("cost", new long[] { 40L, 70L, 120L }), ("dmg", new double[] { 8.0, 18.0, 36.0 }), ("cd", new double[] { 4.0, 3.2, 2.5 }), ("rng", new double[] { 2.4, 2.7, 3.0 }), ("dt", "impact"), ("air", false), ("back", new long[] { 2L, 3L, 4L })),
        };

        /// <summary>:80-92 BRANCH0.</summary>
        static readonly GdDict<string, object?>[][] Branch0 =
        {
            new GdDict<string, object?>[0],
            new[] { D(("name", "PRESSURE WASHER"), ("cost", 120L), ("dmg", 110.0), ("cd", 0.8), ("rng", 3.8), ("dt", "water"), ("air", false), ("tip", "one hard blast at a time")), D(("name", "SNOW CONE MACHINE"), ("cost", 120L), ("dmg", 45.0), ("cd", 0.7), ("rng", 4.0), ("dt", "water"), ("air", false), ("chill", 0.4), ("tip", "chills what it hits (slow)")) },
            new[] { D(("name", "PITCHING MACHINE"), ("cost", 200L), ("dmg", 105.0), ("cd", 0.45), ("rng", 7.4), ("dt", "impact"), ("air", true), ("tip", "rapid fire, air + ground")), D(("name", "BALLOON CANNON"), ("cost", 200L), ("dmg", 160.0), ("cd", 1.2), ("rng", 7.6), ("dt", "water"), ("air", true), ("splash", 1.8), ("tip", "water balloons: splash, air + ground")) },
            new[] { D(("name", "SMOKER"), ("cost", 240L), ("dmg", 130.0), ("cd", 1.3), ("rng", 4.2), ("dt", "fire"), ("air", false), ("splash", 2.4), ("tip", "huge smoky splash")), D(("name", "BUG ZAPPER"), ("cost", 240L), ("dmg", 140.0), ("cd", 1.0), ("rng", 4.6), ("dt", "zap"), ("air", true), ("chain", 3L), ("tip", "zaps jump to 3 pests, drones too")) },
            new[] { D(("name", "WAVE POOL"), ("cost", 160L), ("dmg", 20.0), ("cd", 0.25), ("rng", 4.0), ("dt", "water"), ("air", false), ("slow", 0.75), ("pulse", true), ("tip", "slows everything nearby a lot")), D(("name", "HOT TUB"), ("cost", 160L), ("dmg", 45.0), ("cd", 0.25), ("rng", 3.6), ("dt", "fire"), ("air", false), ("slow", 0.45), ("pulse", true), ("tip", "slows and cooks everything nearby")) },
            new[] { D(("name", "BOUNCE HOUSE"), ("cost", 200L), ("dmg", 30.0), ("cd", 3.0), ("rng", 3.0), ("dt", "impact"), ("air", false), ("back", 4L), ("multi", true), ("tip", "bounces EVERY pest in range")), D(("name", "SUPER TRAMPOLINE"), ("cost", 200L), ("dmg", 90.0), ("cd", 2.2), ("rng", 3.2), ("dt", "impact"), ("air", false), ("back", 7L), ("tip", "bounces one pest a long way back")) },
        };

        /// <summary>:110-132 CREEPS (kinds 0-17: tier I 0-5, II 6-11, III 12-17).</summary>
        public static readonly LtwCreepKind[] Creeps =
        {
            new LtwCreepKind { Name = "GARDEN GNOME", Cost = 6, Inc = 1, Hp = 45.0, Spd = 1.5, Arm = "ceramic", Lives = 1, Bounty = 1, Unlock = 0.0, N = 1, Stock = 20, Rs = 0.5, Tip = "slow, ceramic" },
            new LtwCreepKind { Name = "RACCOON", Cost = 12, Inc = 2, Hp = 60.0, Spd = 2.6, Arm = "fur", Lives = 1, Bounty = 2, Unlock = 45.0, N = 1, Stock = 12, Rs = 1.0, Tip = "fast, furry" },
            new LtwCreepKind { Name = "ROBO MOWER", Cost = 25, Inc = 3, Hp = 260.0, Spd = 1.0, Arm = "metal", Lives = 2, Bounty = 4, Unlock = 150.0, N = 1, Stock = 8, Rs = 2.0, Tip = "tank, metal" },
            new LtwCreepKind { Name = "DELIVERY DRONE", Cost = 30, Inc = 3, Hp = 100.0, Spd = 1.8, Arm = "metal", Lives = 1, Bounty = 5, Unlock = 240.0, N = 1, Stock = 6, Rs = 2.5, Fly = true, Tip = "FLIES over the maze" },
            new LtwCreepKind { Name = "FLAMINGO FLOCK", Cost = 45, Inc = 4, Hp = 40.0, Spd = 2.1, Arm = "plain", Lives = 1, Bounty = 1, Unlock = 330.0, N = 5, Stock = 5, Rs = 3.0, Tip = "5 plastic flamingos" },
            new LtwCreepKind { Name = "ICE CREAM TRUCK", Cost = 200, Inc = 12, Hp = 2200.0, Spd = 0.75, Arm = "metal", Lives = 5, Bounty = 20, Unlock = 540.0, N = 1, Stock = 3, Rs = 12.0, Boss = true, Tip = "BOSS: 5 lives, won't bounce" },
            new LtwCreepKind { Name = "GNOME KING", Cost = 70, Inc = 5, Hp = 1000.0, Spd = 1.4, Arm = "ceramic", Lives = 2, Bounty = 4, Unlock = 420.0, N = 1, Stock = 10, Rs = 2.0, Crown = true, Vis = 0, Sc = 1.6, Tip = "a crowned gnome, ceramic" },
            new LtwCreepKind { Name = "RACCOON GANG", Cost = 110, Inc = 8, Hp = 340.0, Spd = 2.7, Arm = "fur", Lives = 1, Bounty = 3, Unlock = 450.0, N = 4, Stock = 6, Rs = 3.0, Vis = 1, Sc = 1.2, Tip = "4 big raccoons, fast, furry" },
            new LtwCreepKind { Name = "RIDING MOWER", Cost = 180, Inc = 12, Hp = 3600.0, Spd = 1.0, Arm = "metal", Lives = 3, Bounty = 10, Unlock = 480.0, N = 1, Stock = 6, Rs = 4.0, Heavy = true, Vis = 2, Sc = 1.4, Col = new Rgba(0.25f, 0.6000000238418579f, 0.30000001192092896f), Tip = "HEAVY tank, metal: won't bounce, half slow" },
            new LtwCreepKind { Name = "CARGO DRONE", Cost = 170, Inc = 11, Hp = 1400.0, Spd = 1.7, Arm = "metal", Lives = 2, Bounty = 9, Unlock = 510.0, N = 1, Stock = 5, Rs = 4.0, Fly = true, Vis = 3, Sc = 1.6, Tip = "FLIES, carries 2 lives" },
            new LtwCreepKind { Name = "FLAMINGO PARADE", Cost = 220, Inc = 14, Hp = 320.0, Spd = 2.2, Arm = "plain", Lives = 1, Bounty = 2, Unlock = 540.0, N = 6, Stock = 4, Rs = 6.0, Vis = 4, Sc = 1.3, Tip = "6 big flamingos" },
            new LtwCreepKind { Name = "GARBAGE TRUCK", Cost = 650, Inc = 36, Hp = 14000.0, Spd = 0.7, Arm = "metal", Lives = 8, Bounty = 40, Unlock = 600.0, N = 1, Stock = 3, Rs = 15.0, Boss = true, Heavy = true, Vis = 5, Sc = 1.15, Col = new Rgba(0.3499999940395355f, 0.550000011920929f, 0.30000001192092896f), Tip = "BOSS: 8 lives, won't bounce" },
            new LtwCreepKind { Name = "GARDEN GIANT", Cost = 320, Inc = 18, Hp = 8500.0, Spd = 1.3, Arm = "ceramic", Lives = 3, Bounty = 16, Unlock = 600.0, N = 1, Stock = 8, Rs = 3.0, Heavy = true, Crown = true, Vis = 0, Sc = 2.3, Tip = "HEAVY ceramic giant: won't bounce" },
            new LtwCreepKind { Name = "BLACK BEAR", Cost = 480, Inc = 26, Hp = 10500.0, Spd = 2.1, Arm = "fur", Lives = 4, Bounty = 24, Unlock = 630.0, N = 1, Stock = 6, Rs = 4.0, Heavy = true, Vis = 1, Sc = 2.1, Col = new Rgba(0.1599999964237213f, 0.12999999523162842f, 0.11999999731779099f), Tip = "HEAVY, fast and furry, 4 lives" },
            new LtwCreepKind { Name = "TRACTOR", Cost = 800, Inc = 40, Hp = 28000.0, Spd = 0.85, Arm = "metal", Lives = 5, Bounty = 40, Unlock = 660.0, N = 1, Stock = 5, Rs = 6.0, Heavy = true, Vis = 2, Sc = 2.0, Col = new Rgba(0.20000000298023224f, 0.550000011920929f, 0.25f), Tip = "HEAVY metal wall on wheels" },
            new LtwCreepKind { Name = "BLIMP", Cost = 750, Inc = 38, Hp = 13000.0, Spd = 1.2, Arm = "metal", Lives = 4, Bounty = 36, Unlock = 690.0, N = 1, Stock = 4, Rs = 7.0, Fly = true, Vis = 3, Sc = 2.5, Col = new Rgba(0.75f, 0.800000011920929f, 0.949999988079071f), Tip = "FLIES, 4 lives" },
            new LtwCreepKind { Name = "FLAMINGO STAMPEDE", Cost = 900, Inc = 44, Hp = 1900.0, Spd = 2.4, Arm = "plain", Lives = 1, Bounty = 6, Unlock = 720.0, N = 8, Stock = 3, Rs = 9.0, Vis = 4, Sc = 1.6, Tip = "8 giant flamingos" },
            new LtwCreepKind { Name = "MONSTER TRUCK", Cost = 2600, Inc = 110, Hp = 110000.0, Spd = 0.6, Arm = "metal", Lives = 12, Bounty = 150, Unlock = 780.0, N = 1, Stock = 2, Rs = 25.0, Boss = true, Heavy = true, Vis = 5, Sc = 1.35, Col = new Rgba(0.8999999761581421f, 0.25f, 0.20000000298023224f), Tip = "BOSS: 12 lives, won't bounce" },
        };

        /// <summary>:95 static var TOWERS: every race in one table (index = kind).</summary>
        public static readonly List<GdDict<string, object?>> Towers = BuildTowers();

        /// <summary>:96 static var BRANCH: [branch 0, branch 1] per kind (kind 0: empty).</summary>
        public static readonly List<GdDict<string, object?>[]> Branch = BuildBranch();

        static List<GdDict<string, object?>> BuildTowers()
        {
            var out_ = new List<GdDict<string, object?>>(Towers0);
            for (int r = 1; r < Races.N; r++)
                for (int s = 0; s < Races.Slots; s++)
                    out_.Add(Row(Races.Towers[r - 1][s]));
            return out_;
        }

        static List<GdDict<string, object?>[]> BuildBranch()
        {
            var out_ = new List<GdDict<string, object?>[]>(Branch0);
            for (int r = 1; r < Races.N; r++)
                for (int s = 0; s < Races.Slots; s++)
                    out_.Add(new[] { Row(Races.Branch[r - 1][s][0]), Row(Races.Branch[r - 1][s][1]) });
            return out_;
        }

        static void Put(GdDict<string, object?> d, string key, object? v)
        {
            if (v != null)
                d[key] = v;
        }

        static GdDict<string, object?> Row(RaceTower t)
        {
            var d = D(("name", t.Name), ("tip", t.Tip), ("cost", t.Cost), ("dmg", t.Dmg), ("cd", t.Cd), ("rng", t.Rng), ("dt", t.Dt), ("air", t.Air));
            Put(d, "dot", t.Dot); Put(d, "splash", t.Splash); Put(d, "pulse", t.Pulse); Put(d, "slow", t.Slow); Put(d, "gold", t.Gold);
            Put(d, "chain", t.Chain); Put(d, "amp", t.Amp); Put(d, "aura", t.Aura); Put(d, "haste", t.Haste); Put(d, "stun", t.Stun);
            Put(d, "back", t.Back); Put(d, "multi", t.Multi);
            return d;
        }

        static GdDict<string, object?> Row(RaceBranch b)
        {
            var d = D(("name", b.Name));
            Put(d, "tip", b.Tip); Put(d, "cost", b.Cost); Put(d, "dmg", b.Dmg); Put(d, "cd", b.Cd); Put(d, "rng", b.Rng); Put(d, "dot", b.Dot);
            Put(d, "splash", b.Splash); Put(d, "chill", b.Chill); Put(d, "slow", b.Slow); Put(d, "amp", b.Amp); Put(d, "aura", b.Aura);
            Put(d, "haste", b.Haste); Put(d, "stun", b.Stun); Put(d, "gold", b.Gold); Put(d, "chain", b.Chain); Put(d, "back", b.Back);
            Put(d, "multi", b.Multi); Put(d, "pulse", b.Pulse); Put(d, "dt", b.Dt);
            return d;
        }

        // batch 4 (P4-TW-13 / 14): the view tables
        public const int Tiers = 3;                 // :134 TIERS
        /// <summary>:149-152 LANE_COLORS.</summary>
        public static readonly Rgba[] LaneColors =
        {
            new Rgba(0.95f, 0.3f, 0.25f), new Rgba(0.25f, 0.55f, 1.0f), new Rgba(0.3f, 0.85f, 0.35f), new Rgba(1.0f, 0.8f, 0.2f),
            new Rgba(0.75f, 0.4f, 0.95f), new Rgba(1.0f, 0.55f, 0.15f), new Rgba(0.2f, 0.85f, 0.85f), new Rgba(1.0f, 0.45f, 0.7f),
            new Rgba(0.6f, 0.6f, 0.6f), new Rgba(0.55f, 0.35f, 0.2f), new Rgba(0.7f, 0.95f, 0.4f), new Rgba(0.3f, 0.3f, 0.75f),
            new Rgba(0.9f, 0.9f, 0.55f), new Rgba(0.45f, 0.75f, 0.6f), new Rgba(0.85f, 0.3f, 0.55f), new Rgba(0.4f, 0.6f, 0.9f),
        };

        /// <summary>:2796 CREEP_COL (by vis_of).</summary>
        public static readonly Rgba[] CreepCol =
        {
            new Rgba(0.95f, 0.3f, 0.25f), new Rgba(0.62f, 0.64f, 0.7f), new Rgba(0.9f, 0.3f, 0.2f), new Rgba(0.35f, 0.75f, 1.0f),
            new Rgba(1.0f, 0.5f, 0.7f), new Rgba(1.0f, 0.85f, 0.5f),
        };

        static readonly Rgba[] TowerCol0 =
        {
            new Rgba(1f, 1f, 1f), new Rgba(0.3f, 0.72f, 1.0f), new Rgba(0.95f, 0.9f, 0.3f), new Rgba(1.0f, 0.45f, 0.2f), new Rgba(1.0f, 0.55f, 0.8f),
            new Rgba(0.55f, 0.55f, 1.0f),
        };   // :2795 TOWER_COL0

        static readonly string[] Role0 = { "", "Cheap maze filler", "Long range; the only anti-air", "Splash fire; roasts raccoons",
            "Slows every pest nearby", "Bounces a pest back up the path" };   // :2797 ROLE0

        /// <summary>:98 static var TOWER_COL (index = kind): races 1-4 are dt_color(dt).lerp(race colour, 0.45).</summary>
        public static readonly List<Rgba> TowerCol = BuildTowerCol();

        /// <summary>:99 static var ROLE (index = kind): races 1-4 are _cap1(tip).</summary>
        public static readonly List<string> Role = BuildRole();

        static List<Rgba> BuildTowerCol()
        {
            var out_ = new List<Rgba>(TowerCol0);
            for (int r = 1; r < Races.N; r++)
                for (int s = 0; s < Races.Slots; s++)
                    out_.Add(Races.DtColor(Races.Towers[r - 1][s].Dt).Lerp(Races.RaceInfos[r].Col, 0.45));
            return out_;
        }

        static List<string> BuildRole()
        {
            var out_ = new List<string>(Role0);
            for (int r = 1; r < Races.N; r++)
                for (int s = 0; s < Races.Slots; s++)
                {
                    string t = Races.Towers[r - 1][s].Tip;
                    out_.Add(t == "" ? t : t.Substring(0, 1).ToUpperInvariant() + t.Substring(1));
                }
            return out_;
        }

        /// <summary>A row value as a number (GDScript float(v)): long or double.</summary>
        public static double Num(object? v) => v is long l ? l : (double)v!;
    }
}
