using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>One send (pest) kind: team_line_tower_wars.gd:99-116 CREEPS. Optional keys: Armor 0 / Air / Boss / Heavy /
    /// Crown false, Vis -1 and Sc / Col null when the row has no such key.</summary>
    public sealed record TltwCreepKind
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public long N { get; init; }
        public long Cost { get; init; }
        public long Inc { get; init; }
        public double Hp { get; init; }
        public double Spd { get; init; }
        public long Bounty { get; init; }
        public long Lives { get; init; }
        public double At { get; init; }          // unlock time (clock seconds)
        public string Arm { get; init; } = "";
        public long Stock { get; init; }
        public double Rs { get; init; }
        public double Armor { get; init; }       // u.get("armor", 0.0)
        public bool Air { get; init; }
        public bool Boss { get; init; }
        public bool Heavy { get; init; }
        public bool Crown { get; init; }
        public int Vis { get; init; } = -1;
        public double? Sc { get; init; }
        public Rgba? Col { get; init; }
    }

    /// <summary>
    /// Team Line Tower Wars' data tables (scripts/modes/team_line_tower_wars.gd:42-160): the constants, TOWERS / BRANCH over
    /// every race (index = kind: 0-3 the backyard race, then 5 per race; rows are the GDScript Dictionaries, races 1-4 in
    /// Team units through Races.TeamTower / TeamBranch), RESEARCH_COST and CREEPS. Data only (checked by
    /// TltwTablesTests.Rows against golden tltw_rules/rows). The rules over them are TltwRules.*.cs.
    /// A row value is a string, bool, double, long, double[] or long[].
    /// </summary>
    public static class TltwTables
    {
        public const double PartyAt = 840.0;          // :42 PARTY_AT
        public const double OvertimeAt = 1200.0;      // :43 OVERTIME_AT
        public const double IncomeT = 12.0;           // :46 INCOME_T
        public const long BaseIncome = 10;            // :47 BASE_INCOME
        public const long StartGold = 80;             // :48 START_GOLD
        public const double WaveT = 45.0;             // :49 WAVE_T
        public const double WaveTParty = 25.0;        // :50 WAVE_T_PARTY
        public const double FirstWave = 60.0;         // :51 FIRST_WAVE
        public const int LaneCap = 40;                // :54 LANE_CAP
        public const double SpawnGap = 0.45;          // :55 SPAWN_GAP
        public const double SellBack = 0.75;          // :57 SELL_BACK
        public const double BuildT = 1.5;             // :61 BUILD_T
        public static readonly double[] UpT = { 0.0, 0.0, 2.0, 3.0, 4.0 };   // :62 UP_T
        public const int TierN = 5;                   // :118 TIER_N
        public const double ResearchT = 20.0;         // :147 RESEARCH_T
        public static readonly long[] PressureCost = { 120, 220, 360 };      // :151 PRESSURE_COST
        public const double PressureBonus = 0.15;     // :152 PRESSURE_BONUS
        public const long FlamingoCost = 140;         // :153 FLAMINGO_COST
        public const long FlamingoAdd = 6;            // :154 FLAMINGO_ADD
        public const long FlamingoMax = 3;            // :155 FLAMINGO_MAX
        public const long PartyCost = 180;            // :156 PARTY_COST
        public const double PartyAtUnlock = 180.0;    // :157 PARTY_AT_UNLOCK
        public const long Chip = 40;                  // :158 CHIP
        public const long Gift = 25;                  // :159 GIFT
        public static readonly string[] TeamNames = { "RED", "BLUE" };       // mode.gd:71 TEAM_NAMES

        static GdDict<string, object?> D(params (string Key, object? Value)[] kv)
        {
            var d = new GdDict<string, object?>();
            foreach (var (k, v) in kv)
                d[k] = v;
            return d;
        }

        /// <summary>:88-97 TOWERS0 (the backyard race, kinds 0-3) and :131-140 BRANCH0.</summary>
        static readonly GdDict<string, object?>[] Towers0 =
        {
            D(("id", "hose"), ("name", "GARDEN HOSE"), ("cost", new long[] { 10L, 15L, 30L }), ("dmg", new double[] { 7.0, 14.0, 26.0 }), ("rate", 0.55), ("rng", 3.2), ("air", true), ("dt", "water"), ("blurb", "cheap blocker, hits drones")),
            D(("id", "sprinkler"), ("name", "SPRINKLER"), ("cost", new long[] { 30L, 35L, 70L }), ("dmg", new double[] { 4.0, 8.0, 14.0 }), ("rate", 1.1), ("rng", 2.6), ("air", true), ("dt", "water"), ("slow", new double[] { 0.35, 0.45, 0.55 }), ("soak", true), ("blurb", "soaks everything near (slow)")),
            D(("id", "bbq"), ("name", "BBQ GRILL"), ("cost", new long[] { 45L, 50L, 100L }), ("dmg", new double[] { 32.0, 66.0, 125.0 }), ("rate", 1.25), ("rng", 4.2), ("air", false), ("dt", "fire"), ("splash", new double[] { 0.9, 0.4 }), ("blurb", "big damage, ground only")),
            D(("id", "tramp"), ("name", "TRAMPOLINE"), ("cost", new long[] { 35L, 40L, 80L }), ("dmg", new double[] { 8.0, 14.0, 22.0 }), ("rate", new double[] { 4.0, 3.2, 2.4 }), ("rng", 1.75), ("air", false), ("dt", "impact"), ("back", new long[] { 2L, 3L, 4L }), ("blurb", "bounces pests back up the yard")),
        };

        static readonly GdDict<string, object?>[][] Branch0 =
        {
            new[] { D(("name", "FIRE HOSE"), ("cost", 110L), ("dmg", 70.0), ("rate", 0.6), ("rng", 3.6), ("air", true), ("dt", "water"), ("blurb", "big single blasts, hits drones")), D(("name", "SOAKER CANNON"), ("cost", 110L), ("dmg", 38.0), ("rate", 0.5), ("rng", 3.4), ("air", true), ("dt", "water"), ("chill", 0.35), ("blurb", "chills what it hits (slow), hits drones")) },
            new[] { D(("name", "IMPACT SPRINKLER"), ("cost", 130L), ("dmg", 30.0), ("rate", 1.0), ("rng", 3.2), ("air", true), ("dt", "water"), ("slow", 0.55), ("soak", true), ("blurb", "soaks everything near harder")), D(("name", "ICE MISTER"), ("cost", 130L), ("dmg", 14.0), ("rate", 1.0), ("rng", 3.4), ("air", true), ("dt", "water"), ("slow", 0.72), ("soak", true), ("blurb", "slows everything near a lot")) },
            new[] { D(("name", "SMOKER"), ("cost", 220L), ("dmg", 190.0), ("rate", 1.3), ("rng", 4.2), ("air", false), ("dt", "fire"), ("splash", new double[] { 1.8, 0.7 }), ("blurb", "huge smoky splash, ground only")), D(("name", "BUG ZAPPER"), ("cost", 220L), ("dmg", 150.0), ("rate", 1.0), ("rng", 4.4), ("air", true), ("dt", "zap"), ("chain", 3L), ("blurb", "zaps jump to 3 pests, drones too")) },
            new[] { D(("name", "BOUNCE HOUSE"), ("cost", 160L), ("dmg", 20.0), ("rate", 3.0), ("rng", 2.0), ("air", false), ("dt", "impact"), ("back", 4L), ("multi", true), ("blurb", "bounces EVERY pest in range")), D(("name", "SUPER TRAMPOLINE"), ("cost", 160L), ("dmg", 50.0), ("rate", 2.2), ("rng", 1.9), ("air", false), ("dt", "impact"), ("back", 7L), ("blurb", "bounces one pest a long way back")) },
        };

        /// <summary>:99-116 CREEPS (kinds 0-14: tier I 0-4, II 5-9, III 10-14).</summary>
        public static readonly TltwCreepKind[] Creeps =
        {
            new TltwCreepKind { Id = "gnome", Name = "GARDEN GNOMES", N = 3, Cost = 10, Inc = 1, Hp = 55.0, Spd = 1.7, Bounty = 2, Lives = 1, At = 0.0, Arm = "ceramic", Stock = 15, Rs = 1.0 },
            new TltwCreepKind { Id = "raccoon", Name = "RACCOONS", N = 2, Cost = 20, Inc = 2, Hp = 80.0, Spd = 3.0, Bounty = 3, Lives = 1, At = 0.0, Arm = "fur", Stock = 10, Rs = 1.5 },
            new TltwCreepKind { Id = "mower", Name = "RIDING MOWER", N = 1, Cost = 40, Inc = 3, Hp = 520.0, Spd = 1.25, Bounty = 9, Lives = 2, At = 120.0, Armor = 0.1, Arm = "metal", Stock = 6, Rs = 3.0 },
            new TltwCreepKind { Id = "drone", Name = "DELIVERY DRONES", N = 2, Cost = 55, Inc = 4, Hp = 170.0, Spd = 2.1, Bounty = 7, Lives = 2, At = 240.0, Air = true, Arm = "metal", Stock = 5, Rs = 4.0 },
            new TltwCreepKind { Id = "hoa", Name = "HOA PRESIDENT", N = 1, Cost = 130, Inc = 8, Hp = 3000.0, Spd = 1.0, Bounty = 40, Lives = 5, At = 420.0, Boss = true, Arm = "plain", Stock = 2, Rs = 30.0 },
            new TltwCreepKind { Id = "gnome2", Name = "GNOME KINGS", N = 2, Cost = 70, Inc = 5, Hp = 520.0, Spd = 1.6, Bounty = 5, Lives = 2, At = 420.0, Arm = "ceramic", Stock = 8, Rs = 3.0, Vis = 0, Sc = 1.4, Crown = true },
            new TltwCreepKind { Id = "raccoon2", Name = "RACCOON GANG", N = 4, Cost = 120, Inc = 8, Hp = 300.0, Spd = 3.0, Bounty = 4, Lives = 1, At = 450.0, Arm = "fur", Stock = 6, Rs = 4.0, Vis = 1, Sc = 1.2 },
            new TltwCreepKind { Id = "mower2", Name = "LAWN TRACTOR", N = 1, Cost = 200, Inc = 12, Hp = 3400.0, Spd = 1.1, Bounty = 14, Lives = 3, At = 480.0, Armor = 0.15, Arm = "metal", Stock = 5, Rs = 6.0, Vis = 2, Sc = 1.3, Heavy = true },
            new TltwCreepKind { Id = "drone2", Name = "CARGO DRONES", N = 2, Cost = 220, Inc = 13, Hp = 850.0, Spd = 1.9, Bounty = 10, Lives = 2, At = 510.0, Air = true, Arm = "metal", Stock = 4, Rs = 6.0, Vis = 3, Sc = 1.4 },
            new TltwCreepKind { Id = "hoa2", Name = "CODE INSPECTOR", N = 1, Cost = 650, Inc = 36, Hp = 15000.0, Spd = 1.0, Bounty = 60, Lives = 8, At = 540.0, Boss = true, Arm = "plain", Stock = 2, Rs = 30.0, Vis = 4, Sc = 1.25, Col = new Rgba(0.25f, 0.25f, 0.30000001192092896f) },
            new TltwCreepKind { Id = "gnome3", Name = "GARDEN GIANT", N = 1, Cost = 350, Inc = 18, Hp = 5500.0, Spd = 1.5, Bounty = 20, Lives = 3, At = 600.0, Arm = "ceramic", Stock = 6, Rs = 4.0, Vis = 0, Sc = 2.2, Crown = true, Heavy = true },
            new TltwCreepKind { Id = "raccoon3", Name = "BLACK BEAR", N = 1, Cost = 500, Inc = 25, Hp = 7000.0, Spd = 2.4, Bounty = 26, Lives = 4, At = 630.0, Arm = "fur", Stock = 5, Rs = 5.0, Vis = 1, Sc = 2.0, Col = new Rgba(0.1599999964237213f, 0.12999999523162842f, 0.11999999731779099f), Heavy = true },
            new TltwCreepKind { Id = "mower3", Name = "COMBINE HARVESTER", N = 1, Cost = 900, Inc = 42, Hp = 21000.0, Spd = 0.9, Bounty = 45, Lives = 5, At = 660.0, Armor = 0.2, Arm = "metal", Stock = 4, Rs = 8.0, Vis = 2, Sc = 1.8, Heavy = true },
            new TltwCreepKind { Id = "drone3", Name = "BLIMP", N = 1, Cost = 800, Inc = 38, Hp = 9500.0, Spd = 1.3, Bounty = 40, Lives = 4, At = 690.0, Air = true, Arm = "metal", Stock = 3, Rs = 9.0, Vis = 3, Sc = 2.4 },
            new TltwCreepKind { Id = "hoa3", Name = "THE WHOLE HOA BOARD", N = 1, Cost = 2600, Inc = 110, Hp = 65000.0, Spd = 0.9, Bounty = 150, Lives = 12, At = 720.0, Boss = true, Arm = "plain", Stock = 2, Rs = 30.0, Vis = 4, Sc = 1.5, Col = new Rgba(0.550000011920929f, 0.15000000596046448f, 0.20000000298023224f) },
        };

        /// <summary>:141 RESEARCH0.</summary>
        static readonly long[] Research0 = { 120, 150, 200, 160 };

        /// <summary>:142 static var TOWERS: every race in one table (index = kind).</summary>
        public static readonly List<GdDict<string, object?>> Towers = BuildTowers();

        /// <summary>:143 static var BRANCH: [branch 0, branch 1] per kind.</summary>
        public static readonly List<GdDict<string, object?>[]> Branch = BuildBranch();

        /// <summary>:144 static var RESEARCH_COST (index = kind).</summary>
        public static readonly long[] ResearchCost = BuildResearch();

        static List<GdDict<string, object?>> BuildTowers()
        {
            var out_ = new List<GdDict<string, object?>>(Towers0);
            for (int r = 1; r < Races.N; r++)
                for (int s = 0; s < Races.Slots; s++)
                    out_.Add(Row(Races.TeamTower(Races.Towers[r - 1][s])));
            return out_;
        }

        static List<GdDict<string, object?>[]> BuildBranch()
        {
            var out_ = new List<GdDict<string, object?>[]>(Branch0);
            for (int r = 1; r < Races.N; r++)
                for (int s = 0; s < Races.Slots; s++)
                    out_.Add(new[] { Row(Races.TeamBranch(Races.Branch[r - 1][s][0])), Row(Races.TeamBranch(Races.Branch[r - 1][s][1])) });
            return out_;
        }

        static long[] BuildResearch()
        {
            var out_ = new List<long>(Research0);
            for (int r = 1; r < Races.N; r++)
                for (int s = 0; s < Races.Slots; s++)
                    out_.Add(Races.Research[r - 1][s]);
            return out_.ToArray();
        }

        static void Put(GdDict<string, object?> d, string key, object? v)
        {
            if (v != null)
                d[key] = v;
        }

        static GdDict<string, object?> Row(TeamTowerSpec t)
        {
            var d = D(("name", t.Name), ("blurb", t.Blurb), ("air", t.Air), ("dt", t.Dt), ("cost", t.Cost), ("dmg", t.Dmg), ("rate", t.Rate), ("rng", t.Rng));
            Put(d, "dot", t.Dot); Put(d, "splash", t.Splash); Put(d, "pulse", t.Pulse); Put(d, "slow", t.Slow); Put(d, "gold", t.Gold);
            Put(d, "chain", t.Chain); Put(d, "amp", t.Amp); Put(d, "aura", t.Aura); Put(d, "haste", t.Haste); Put(d, "stun", t.Stun);
            Put(d, "back", t.Back); Put(d, "multi", t.Multi);
            return d;
        }

        static GdDict<string, object?> Row(TeamBranchSpec b)
        {
            var d = D(("name", b.Name));
            Put(d, "blurb", b.Blurb); Put(d, "cost", b.Cost); Put(d, "dmg", b.Dmg); Put(d, "rate", b.Rate); Put(d, "rng", b.Rng); Put(d, "dot", b.Dot);
            Put(d, "splash", b.Splash); Put(d, "chill", b.Chill); Put(d, "slow", b.Slow); Put(d, "amp", b.Amp); Put(d, "aura", b.Aura);
            Put(d, "haste", b.Haste); Put(d, "stun", b.Stun); Put(d, "gold", b.Gold); Put(d, "chain", b.Chain); Put(d, "back", b.Back);
            Put(d, "multi", b.Multi); Put(d, "pulse", b.Pulse); Put(d, "dt", b.Dt);
            return d;
        }

        // batch 4 (P4-TW-23 / 24): the view tables
        /// <summary>:165 CREEP_COL (by vis_of).</summary>
        public static readonly Rgba[] CreepCol =
            { new Rgba(0.95f, 0.3f, 0.25f), new Rgba(0.62f, 0.64f, 0.7f), new Rgba(0.35f, 0.8f, 0.3f), new Rgba(0.35f, 0.75f, 1.0f), new Rgba(1.0f, 0.78f, 0.2f) };

        /// <summary>:166 HOA_COL.</summary>
        public static readonly Rgba[] HoaCol =
            { new Rgba(0.4f, 0.75f, 1.0f), new Rgba(1.0f, 0.5f, 0.75f), new Rgba(1.0f, 0.85f, 0.3f), new Rgba(0.55f, 0.95f, 0.5f) };

        static readonly Rgba[] TowerCol0 =
            { new Rgba(0.3f, 0.72f, 1.0f), new Rgba(0.3f, 0.9f, 0.85f), new Rgba(1.0f, 0.45f, 0.2f), new Rgba(0.78f, 0.5f, 1.0f) };   // :164 TOWER_COL0

        /// <summary>:145 static var TOWER_COL (index = kind): races 1-4 are dt_color(dt).lerp(race colour, 0.45).</summary>
        public static readonly List<Rgba> TowerCol = BuildTowerCol();

        static List<Rgba> BuildTowerCol()
        {
            var out_ = new List<Rgba>(TowerCol0);
            for (int r = 1; r < Races.N; r++)
                for (int s = 0; s < Races.Slots; s++)
                    out_.Add(Races.DtColor(Races.Towers[r - 1][s].Dt).Lerp(Races.RaceInfos[r].Col, 0.45));
            return out_;
        }

        /// <summary>A row value as a number (GDScript float(v)): long or double.</summary>
        public static double Num(object? v) => v is long l ? l : (double)v!;
    }
}
