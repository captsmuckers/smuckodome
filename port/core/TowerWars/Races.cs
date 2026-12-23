using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.TowerWars
{
    /// <summary>A builder race's pick card row (ltw_races.gd:37-48 RACES).</summary>
    public sealed record RaceInfo
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public Rgba Col { get; init; }
        public string Tag { get; init; } = "";
        public string[] Lines { get; init; } = Array.Empty<string>();
    }

    /// <summary>
    /// A race-1..4 gadget in solo units (ltw_races.gd:51-84 TOWERS rows). Arrays are per level 1-3; cost[i] = price of
    /// level i + 1. A special that is null was not a key of the GDScript Dictionary (ltw_races.gd:9-18 explains them).
    /// </summary>
    public sealed record RaceTower
    {
        public string Name { get; init; } = "";
        public string Tip { get; init; } = "";
        public long[] Cost { get; init; } = Array.Empty<long>();
        public double[] Dmg { get; init; } = Array.Empty<double>();
        public double[] Cd { get; init; } = Array.Empty<double>();
        public double[] Rng { get; init; } = Array.Empty<double>();
        /// <summary>Damage type: water, impact, fire, zap, toxic.</summary>
        public string Dt { get; init; } = "";
        public bool Air { get; init; }
        public double[]? Dot { get; init; }
        /// <summary>Splash radius (a scalar in solo units).</summary>
        public double? Splash { get; init; }
        public bool? Pulse { get; init; }
        public double[]? Slow { get; init; }
        public long[]? Gold { get; init; }
        public long[]? Chain { get; init; }
        public double[]? Amp { get; init; }
        public double[]? Aura { get; init; }
        public double[]? Haste { get; init; }
        public double[]? Stun { get; init; }
        public long[]? Back { get; init; }
        public bool? Multi { get; init; }
    }

    /// <summary>
    /// A level-4 branch (ltw_races.gd:86-137 BRANCH). Every key overrides the gadget's level-3 stat; null = the key was
    /// not in the GDScript Dictionary (Back 0 / Pulse false turn a base special off).
    /// </summary>
    public sealed record RaceBranch
    {
        public string Name { get; init; } = "";
        public string? Tip { get; init; }
        public long? Cost { get; init; }
        public double? Dmg { get; init; }
        public double? Cd { get; init; }
        public double? Rng { get; init; }
        public double? Dot { get; init; }
        public double? Splash { get; init; }
        public double? Chill { get; init; }
        public double? Slow { get; init; }
        public double? Amp { get; init; }
        public double? Aura { get; init; }
        public double? Haste { get; init; }
        public double? Stun { get; init; }
        public long? Gold { get; init; }
        public long? Chain { get; init; }
        public long? Back { get; init; }
        public bool? Multi { get; init; }
        public bool? Pulse { get; init; }
        public string? Dt { get; init; }
    }

    /// <summary>
    /// A gadget in Team units, the Dictionary team_tower() returns (ltw_races.gd:145-161): Team's TOWERS format
    /// (rate, rng scalar, blurb; splash [radius, share]). null = the key is not in the returned Dictionary.
    /// </summary>
    public sealed record TeamTowerSpec
    {
        public string Name { get; init; } = "";
        public string Blurb { get; init; } = "";
        public bool Air { get; init; }
        public string Dt { get; init; } = "";
        public long[] Cost { get; init; } = Array.Empty<long>();
        public double[] Dmg { get; init; } = Array.Empty<double>();
        /// <summary>"rate" = the solo cd array, unchanged.</summary>
        public double[] Rate { get; init; } = Array.Empty<double>();
        public double Rng { get; init; }
        public double[]? Dot { get; init; }
        /// <summary>[radius, share] (ltw_races.gd:189-190).</summary>
        public double[]? Splash { get; init; }
        public bool? Pulse { get; init; }
        public double[]? Slow { get; init; }
        public long[]? Gold { get; init; }
        public long[]? Chain { get; init; }
        public double[]? Amp { get; init; }
        public double[]? Aura { get; init; }
        public double[]? Haste { get; init; }
        public double[]? Stun { get; init; }
        public long[]? Back { get; init; }
        public bool? Multi { get; init; }
    }

    /// <summary>A level-4 branch in Team units, the Dictionary team_branch() returns (ltw_races.gd:164-180).
    /// null = the key is not in the returned Dictionary.</summary>
    public sealed record TeamBranchSpec
    {
        public string Name { get; init; } = "";
        public string? Blurb { get; init; }
        public long? Cost { get; init; }
        public double? Dmg { get; init; }
        public double? Rate { get; init; }
        public double? Rng { get; init; }
        public double? Dot { get; init; }
        /// <summary>[radius, share] (ltw_races.gd:189-190).</summary>
        public double[]? Splash { get; init; }
        public double? Chill { get; init; }
        public double? Slow { get; init; }
        public double? Amp { get; init; }
        public double? Aura { get; init; }
        public double? Haste { get; init; }
        public double? Stun { get; init; }
        public long? Gold { get; init; }
        public long? Chain { get; init; }
        public long? Back { get; init; }
        public bool? Multi { get; init; }
        public bool? Pulse { get; init; }
        public string? Dt { get; init; }
    }

    /// <summary>
    /// One gadget's stats at one level, the <c>S</c> Dictionary the modes pass to special_lines() / shoots()
    /// (line_tower_wars.gd:3360 stat(k, lv)). Only the keys those two functions read; a key missing in GDScript
    /// is 0 here (S.get(key, 0.0)).
    /// </summary>
    public sealed record RaceStats
    {
        public string Dt { get; init; } = "";
        public double Dmg { get; init; }
        public double Dot { get; init; }
        public double Stun { get; init; }
        public double Amp { get; init; }
        public double Aura { get; init; }
        public double Haste { get; init; }
        public long Gold { get; init; }
    }

    /// <summary>
    /// scripts/modes/ltw_races.gd: BUILDER RACES for Line Tower Wars and Team Line Tower Wars. Tables (data, already
    /// filled in) and the unit conversion / tooltip functions. The looks (parts, branch_parts, dt_color) are in
    /// RaceParts.cs.
    /// </summary>
    public static partial class Races
    {
        public const double DotT = 3.0;          // ltw_races.gd:20
        public const double AmpT = 3.0;          // :21
        public const double StunImmune = 1.5;    // :22 after a stun the pest can't be stunned again for this long
        public const int N = 5;                  // :23 races
        public const int Slots = 5;              // :24 gadgets per race (Team's backyard set has 4)
        public const int Random = 5;             // :25 the pick card's RANDOM choice
        public const double PickT = 20.0;        // :26 seconds to pick

        /// <summary>ltw_races.gd:142-161 team_tower(t): a race-1..4 gadget in Team units. Cost: max(10, round(v * 0.85 / 5) * 5)
        /// per level; dmg: snappedf(v * 1.55, 0.1) per level; rate = cd; rng = snappedf(rng[1] * 1.05, 0.05); every other key
        /// through _team_val (ltw_races.gd:183-191).</summary>
        public static TeamTowerSpec TeamTower(RaceTower t)
        {
            var c = new long[t.Cost.Length];
            for (int i = 0; i < c.Length; i++)
                c[i] = TeamCost(t.Cost[i]);
            var d = new double[t.Dmg.Length];
            for (int i = 0; i < d.Length; i++)
                d[i] = GdMath.Snapped(t.Dmg[i] * 1.55, 0.1);
            return new TeamTowerSpec
            {
                Name = t.Name, Blurb = t.Tip, Air = t.Air, Dt = t.Dt, Cost = c, Dmg = d, Rate = t.Cd,
                Rng = GdMath.Snapped(t.Rng[1] * 1.05, 0.05),
                Dot = t.Dot == null ? null : TeamDot(t.Dot), Splash = t.Splash == null ? null : TeamSplash(t.Splash.Value),
                Pulse = t.Pulse, Slow = t.Slow, Gold = t.Gold, Chain = t.Chain, Amp = t.Amp, Aura = t.Aura, Haste = t.Haste,
                Stun = t.Stun, Back = t.Back, Multi = t.Multi,
            };
        }

        /// <summary>ltw_races.gd:149 / :171 maxi(10, int(round(float(v) * 0.85 / 5.0)) * 5).</summary>
        static long TeamCost(long v) => Math.Max(10L, (long)GdMath.Round(v * 0.85 / 5.0) * 5);

        /// <summary>ltw_races.gd:185-188 _team_val("dot", Array).</summary>
        static double[] TeamDot(double[] v)
        {
            var o = new double[v.Length];
            for (int i = 0; i < v.Length; i++)
                o[i] = v[i] * 1.55;
            return o;
        }

        /// <summary>ltw_races.gd:189-190 _team_val("splash", v).</summary>
        static double[] TeamSplash(double v) => v > 0.0 ? new[] { v * 1.05, 0.6 } : new[] { 0.0, 0.0 };

        /// <summary>ltw_races.gd:164-180 team_branch(b): a level-4 branch in Team units (tip -> blurb, cd -> rate, the same
        /// cost / dmg / rng conversions as team_tower on scalars, other keys through _team_val).</summary>
        public static TeamBranchSpec TeamBranch(RaceBranch b) => new TeamBranchSpec
        {
            Name = b.Name, Blurb = b.Tip,
            Cost = b.Cost == null ? (long?)null : TeamCost(b.Cost.Value),
            Dmg = b.Dmg == null ? (double?)null : GdMath.Snapped(b.Dmg.Value * 1.55, 0.1),
            Rate = b.Cd,
            Rng = b.Rng == null ? (double?)null : GdMath.Snapped(b.Rng.Value * 1.05, 0.05),
            Dot = b.Dot == null ? (double?)null : b.Dot.Value * 1.55,
            Splash = b.Splash == null ? null : TeamSplash(b.Splash.Value),
            Chill = b.Chill, Slow = b.Slow, Amp = b.Amp, Aura = b.Aura, Haste = b.Haste, Stun = b.Stun, Gold = b.Gold,
            Chain = b.Chain, Back = b.Back, Multi = b.Multi, Pulse = b.Pulse, Dt = b.Dt,
        };

        /// <summary>ltw_races.gd:194-209 special_lines(S): tooltip lines for the race specials, in this order: dot, stun,
        /// amp, aura, haste, gold.</summary>
        public static List<string> SpecialLines(RaceStats s)
        {
            var o = new List<string>();
            if (s.Dot > 0.0)
                o.Add(GdFormat.F("%s: %d damage a second for %d s, any armour", s.Dt == "fire" ? "Burns" : "Poisons", (long)s.Dot, (long)DotT));
            if (s.Stun > 0.0)
                o.Add(GdFormat.F("Stuns %.1f s (heavy pests half, bosses never)", s.Stun));
            if (s.Amp > 0.0)
                o.Add(GdFormat.F("Painted pests take +%d%% damage for %d s", (long)(s.Amp * 100), (long)AmpT));
            if (s.Aura > 0.0)
                o.Add(GdFormat.F("Aura: rigs in range hit +%d%% harder", (long)(s.Aura * 100)));
            if (s.Haste > 0.0)
                o.Add(GdFormat.F("Aura: rigs in range shoot +%d%% faster", (long)(s.Haste * 100)));
            if (s.Gold > 0)
                o.Add(GdFormat.F("+$%d every income payout", s.Gold));
            return o;
        }

        /// <summary>ltw_races.gd:212-214 shoots(S): does this gadget shoot at all (auras and pure economy don't)?</summary>
        public static bool Shoots(RaceStats s) => s.Dmg > 0.0;

        // ------------------------------------------------------------------ tables (data, filled in)

        /// <summary>ltw_races.gd:29-35 MULT: damage type vs armour.</summary>
        public static readonly GdDict<string, GdDict<string, double>> Mult = new GdDict<string, GdDict<string, double>>
        {
            ["water"] = new GdDict<string, double> { ["plain"] = 1.0, ["ceramic"] = 0.8, ["fur"] = 1.0, ["metal"] = 1.4 },
            ["impact"] = new GdDict<string, double> { ["plain"] = 1.0, ["ceramic"] = 1.5, ["fur"] = 0.8, ["metal"] = 0.7 },
            ["fire"] = new GdDict<string, double> { ["plain"] = 1.2, ["ceramic"] = 0.7, ["fur"] = 1.6, ["metal"] = 0.6 },
            ["zap"] = new GdDict<string, double> { ["plain"] = 1.0, ["ceramic"] = 0.6, ["fur"] = 1.3, ["metal"] = 1.6 },
            ["toxic"] = new GdDict<string, double> { ["plain"] = 1.25, ["ceramic"] = 0.5, ["fur"] = 1.3, ["metal"] = 0.9 },
        };

        /// <summary>ltw_races.gd:37-48 RACES (index = race; 0 is each mode's original backyard set).</summary>
        public static readonly RaceInfo[] RaceInfos =
        {
            new RaceInfo { Id = "backyard", Name = "THE SUPER", Col = new Rgba(0.35f, 0.72f, 0.4f), Tag = "Fixes everything, badly",
                Lines = new[] { "Steam, spuds, fire", "Slows and throws back", "Spud guns hit flyers" } },
            new RaceInfo { Id = "garden", Name = "EXTERMINATOR", Col = new Rgba(0.55f, 0.8f, 0.25f), Tag = "Poison and invoices",
                Lines = new[] { "Poison that keeps working", "Parking meters pay gold", "Snap traps crack roaches" } },
            new RaceInfo { Id = "garage", Name = "THE MECHANIC", Col = new Rgba(0.95f, 0.6f, 0.15f), Tag = "Zaps and tools",
                Lines = new[] { "Chain zaps fry metal", "Paint: pests take more", "Workbench boosts damage" } },
            new RaceInfo { Id = "kitchen", Name = "THE COOK", Col = new Rgba(0.95f, 0.35f, 0.3f), Tag = "Burns and concussions",
                Lines = new[] { "Fire and burns roast fur", "Frying pan stuns", "Freezer slows hardest" } },
            new RaceInfo { Id = "pool", Name = "RIOT SQUAD", Col = new Rgba(0.3f, 0.7f, 1.0f), Tag = "Reach and shove",
                Lines = new[] { "Long-range water", "Shield walls shove back", "Bullhorns speed up rigs" } },
        };

        /// <summary>ltw_races.gd:50-84 TOWERS: races 1-4 (index r - 1), five gadgets each, solo units. Slot 0 cheap maze wall,
        /// 1 anti-air, 2 splash / main damage, 3 slow / control, 4 the race's special.</summary>
        public static readonly RaceTower[][] Towers =
        {
            new[]
            {
                new RaceTower { Name = "SNAP TRAP", Tip = "cheap maze wall that bites, cracks roaches", Cost = new long[] { 15, 20, 40 }, Dmg = new[] { 7.0, 16.0, 36.0 }, Cd = new[] { 0.75, 0.75, 0.75 }, Rng = new[] { 3.0, 3.3, 3.6 }, Dt = "impact", Air = false },
                new RaceTower { Name = "FUMIGATOR", Tip = "poison spray, hits FLYERS", Cost = new long[] { 35, 60, 110 }, Dmg = new[] { 13.0, 28.0, 62.0 }, Cd = new[] { 0.9, 0.9, 0.85 }, Rng = new[] { 5.2, 5.8, 6.4 }, Dt = "toxic", Air = true, Dot = new[] { 6.0, 13.0, 28.0 } },
                new RaceTower { Name = "BUG BOMB", Tip = "a cloud nobody signed for: splash poison", Cost = new long[] { 45, 80, 140 }, Dmg = new[] { 8.0, 17.0, 38.0 }, Cd = new[] { 1.5, 1.5, 1.4 }, Rng = new[] { 3.4, 3.7, 4.0 }, Dt = "toxic", Air = false, Dot = new[] { 5.0, 11.0, 24.0 }, Splash = 1.8 },
                new RaceTower { Name = "GLUE BOARD", Tip = "sticks every pest nearby (slow)", Cost = new long[] { 30, 50, 90 }, Dmg = new[] { 3.0, 7.0, 14.0 }, Cd = new[] { 0.25, 0.25, 0.25 }, Rng = new[] { 2.6, 3.0, 3.4 }, Dt = "impact", Air = false, Pulse = true, Slow = new[] { 0.32, 0.45, 0.55 } },
                new RaceTower { Name = "PARKING METER", Tip = "pays gold every payout, spits quarters (air too)", Cost = new long[] { 50, 70, 110 }, Dmg = new[] { 8.0, 16.0, 32.0 }, Cd = new[] { 1.0, 1.0, 1.0 }, Rng = new[] { 4.0, 4.4, 4.8 }, Dt = "impact", Air = true, Gold = new long[] { 3, 6, 10 } },
            },
            new[]
            {
                new RaceTower { Name = "NAIL GUN", Tip = "cheap rapid maze filler", Cost = new long[] { 15, 20, 40 }, Dmg = new[] { 4.0, 9.0, 20.0 }, Cd = new[] { 0.35, 0.35, 0.35 }, Rng = new[] { 3.0, 3.3, 3.6 }, Dt = "impact", Air = false },
                new RaceTower { Name = "JUMPER CABLES", Tip = "zaps jump between pests, hits FLYERS", Cost = new long[] { 35, 60, 110 }, Dmg = new[] { 17.0, 38.0, 84.0 }, Cd = new[] { 1.2, 1.2, 1.1 }, Rng = new[] { 5.0, 5.5, 6.0 }, Dt = "zap", Air = true, Chain = new long[] { 2, 3, 3 } },
                new RaceTower { Name = "PAINT SPRAYER", Tip = "splash paint: pests take more damage", Cost = new long[] { 45, 80, 140 }, Dmg = new[] { 8.0, 18.0, 40.0 }, Cd = new[] { 1.2, 1.2, 1.1 }, Rng = new[] { 3.6, 3.9, 4.2 }, Dt = "water", Air = false, Splash = 1.5, Amp = new[] { 0.15, 0.2, 0.25 } },
                new RaceTower { Name = "OIL SLICK", Tip = "everything nearby slips (slow)", Cost = new long[] { 30, 50, 90 }, Dmg = new[] { 2.0, 5.0, 10.0 }, Cd = new[] { 0.25, 0.25, 0.25 }, Rng = new[] { 2.6, 3.0, 3.4 }, Dt = "fire", Air = false, Pulse = true, Slow = new[] { 0.36, 0.5, 0.6 } },
                new RaceTower { Name = "WORKBENCH", Tip = "no attack: rigs nearby hit harder", Cost = new long[] { 60, 90, 140 }, Dmg = new[] { 0.0, 0.0, 0.0 }, Cd = new[] { 1.0, 1.0, 1.0 }, Rng = new[] { 2.8, 3.2, 3.6 }, Dt = "impact", Air = false, Aura = new[] { 0.15, 0.22, 0.3 } },
            },
            new[]
            {
                new RaceTower { Name = "HOT PLATE", Tip = "cheap maze filler that spits fire", Cost = new long[] { 15, 20, 40 }, Dmg = new[] { 11.0, 24.0, 52.0 }, Cd = new[] { 0.8, 0.8, 0.8 }, Rng = new[] { 3.0, 3.3, 3.6 }, Dt = "fire", Air = false },
                new RaceTower { Name = "PRESSURE COOKER", Tip = "bursts: splash, hits FLYERS", Cost = new long[] { 35, 60, 110 }, Dmg = new[] { 13.0, 28.0, 60.0 }, Cd = new[] { 0.8, 0.8, 0.75 }, Rng = new[] { 5.2, 5.8, 6.4 }, Dt = "impact", Air = true, Splash = 1.0 },
                new RaceTower { Name = "DEEP FRYER", Tip = "flung oil that keeps burning", Cost = new long[] { 45, 80, 140 }, Dmg = new[] { 12.0, 26.0, 56.0 }, Cd = new[] { 1.3, 1.3, 1.25 }, Rng = new[] { 3.6, 3.9, 4.2 }, Dt = "fire", Air = false, Dot = new[] { 7.0, 15.0, 32.0 }, Splash = 1.4 },
                new RaceTower { Name = "MEAT FREEZER", Tip = "freezes every pest nearby (strong slow)", Cost = new long[] { 30, 50, 90 }, Dmg = new[] { 2.0, 5.0, 10.0 }, Cd = new[] { 0.25, 0.25, 0.25 }, Rng = new[] { 2.4, 2.8, 3.2 }, Dt = "water", Air = false, Pulse = true, Slow = new[] { 0.4, 0.54, 0.64 } },
                new RaceTower { Name = "FRYING PAN", Tip = "a big clang that STUNS", Cost = new long[] { 45, 75, 120 }, Dmg = new[] { 22.0, 48.0, 100.0 }, Cd = new[] { 2.4, 2.1, 1.8 }, Rng = new[] { 2.6, 2.9, 3.2 }, Dt = "impact", Air = false, Stun = new[] { 0.8, 1.0, 1.2 } },
            },
            new[]
            {
                new RaceTower { Name = "BARRICADE", Tip = "cheap maze wall with a hose", Cost = new long[] { 15, 20, 40 }, Dmg = new[] { 7.0, 16.0, 36.0 }, Cd = new[] { 0.6, 0.6, 0.6 }, Rng = new[] { 3.0, 3.3, 3.6 }, Dt = "water", Air = false },
                new RaceTower { Name = "WATER CANNON", Tip = "very long range, hits FLYERS", Cost = new long[] { 35, 60, 110 }, Dmg = new[] { 30.0, 68.0, 148.0 }, Cd = new[] { 1.5, 1.5, 1.4 }, Rng = new[] { 6.2, 6.8, 7.4 }, Dt = "water", Air = true },
                new RaceTower { Name = "BEANBAG MORTAR", Tip = "non-lethal, they said: a huge splash", Cost = new long[] { 45, 80, 140 }, Dmg = new[] { 20.0, 44.0, 96.0 }, Cd = new[] { 1.8, 1.8, 1.7 }, Rng = new[] { 3.4, 3.7, 4.0 }, Dt = "impact", Air = false, Splash = 1.7 },
                new RaceTower { Name = "SHIELD WALL", Tip = "shoves every pest in range back", Cost = new long[] { 40, 70, 120 }, Dmg = new[] { 6.0, 14.0, 28.0 }, Cd = new[] { 5.0, 4.2, 3.5 }, Rng = new[] { 2.4, 2.7, 3.0 }, Dt = "water", Air = false, Back = new long[] { 1, 2, 2 }, Multi = true },
                new RaceTower { Name = "BULLHORN", Tip = "no attack: rigs nearby shoot faster", Cost = new long[] { 60, 90, 140 }, Dmg = new[] { 0.0, 0.0, 0.0 }, Cd = new[] { 1.0, 1.0, 1.0 }, Rng = new[] { 2.8, 3.2, 3.6 }, Dt = "water", Air = false, Haste = new[] { 0.1, 0.15, 0.2 } },
            },
        };

        /// <summary>ltw_races.gd:86-137 BRANCH[r - 1][slot][0 or 1]: the level-4 branches.</summary>
        public static readonly RaceBranch[][][] Branch =
        {
            new[]
            {
                new[]
                {
                    new RaceBranch { Name = "RUSTY JAWS", Tip = "tetanus: it keeps bleeding", Cost = 120, Dmg = 70.0, Cd = 0.75, Rng = 3.8, Dot = 30.0 },
                    new RaceBranch { Name = "BEAR TRAP", Tip = "one big snap at a time", Cost = 120, Dmg = 115.0, Cd = 0.8, Rng = 3.8 },
                },
                new[]
                {
                    new RaceBranch { Name = "TWIN FOGGER", Tip = "two nozzles: rapid poison, air + ground", Cost = 200, Dmg = 70.0, Cd = 0.45, Rng = 6.8, Dot = 40.0 },
                    new RaceBranch { Name = "FOAM GUN", Tip = "sticky foam slows what it hits, air too", Cost = 200, Dmg = 95.0, Cd = 0.9, Rng = 6.8, Dot = 20.0, Chill = 0.45 },
                },
                new[]
                {
                    new RaceBranch { Name = "GAS RING", Tip = "a huge ring of poison", Cost = 240, Dmg = 60.0, Cd = 1.4, Rng = 4.4, Dot = 40.0, Splash = 2.6 },
                    new RaceBranch { Name = "TOXIC DRUM", Tip = "leaks: big poison over time", Cost = 240, Dmg = 40.0, Cd = 1.2, Rng = 4.2, Dot = 95.0, Splash = 1.8 },
                },
                new[]
                {
                    new RaceBranch { Name = "FLYPAPER", Tip = "nothing nearby gets loose (big slow)", Cost = 160, Dmg = 18.0, Rng = 4.0, Slow = 0.72 },
                    new RaceBranch { Name = "LYE PIT", Tip = "slows and poisons everything nearby", Cost = 160, Dmg = 20.0, Rng = 3.6, Dot = 30.0, Slow = 0.45, Dt = "toxic" },
                },
                new[]
                {
                    new RaceBranch { Name = "METER ROW", Tip = "a whole kerb of them: lots of gold", Cost = 180, Dmg = 30.0, Gold = 14 },
                    new RaceBranch { Name = "ONE-ARMED BANDIT", Tip = "gold, and it pays out hard, air too", Cost = 180, Dmg = 110.0, Cd = 0.9, Rng = 6.0, Gold = 8 },
                },
            },
            new[]
            {
                new[]
                {
                    new RaceBranch { Name = "RIVET GUN", Tip = "heavy rivets, one at a time", Cost = 120, Dmg = 120.0, Cd = 0.9, Rng = 3.8 },
                    new RaceBranch { Name = "NAIL GATLING", Tip = "a storm of nails", Cost = 120, Dmg = 22.0, Cd = 0.18, Rng = 3.6 },
                },
                new[]
                {
                    new RaceBranch { Name = "BATTERY BANK", Tip = "zaps jump to 5 pests, air too", Cost = 200, Dmg = 110.0, Cd = 1.1, Rng = 6.4, Chain = 5 },
                    new RaceBranch { Name = "TESLA COIL", Tip = "a big crackling splash, air too", Cost = 200, Dmg = 190.0, Cd = 1.3, Rng = 5.6, Splash = 1.4, Chain = 0 },
                },
                new[]
                {
                    new RaceBranch { Name = "SPRAY BOOTH", Tip = "paints everything: +30% damage taken", Cost = 240, Dmg = 80.0, Cd = 1.1, Rng = 4.4, Splash = 2.4, Amp = 0.3 },
                    new RaceBranch { Name = "SANDBLASTER", Tip = "strips armour off a crowd", Cost = 240, Dmg = 160.0, Cd = 1.1, Rng = 4.4, Splash = 1.5, Amp = 0.2, Dt = "impact" },
                },
                new[]
                {
                    new RaceBranch { Name = "GREASE FIRE", Tip = "slows and burns everything nearby", Cost = 160, Dmg = 40.0, Rng = 3.6, Slow = 0.45 },
                    new RaceBranch { Name = "TAR PIT", Tip = "everything nearby sticks (big slow)", Cost = 160, Dmg = 12.0, Rng = 4.0, Slow = 0.75 },
                },
                new[]
                {
                    new RaceBranch { Name = "TOOL WALL", Tip = "every rig nearby hits much harder", Cost = 200, Rng = 4.4, Aura = 0.42 },
                    new RaceBranch { Name = "COMPRESSOR", Tip = "rigs nearby hit harder and faster", Cost = 200, Rng = 4.0, Aura = 0.28, Haste = 0.18 },
                },
            },
            new[]
            {
                new[]
                {
                    new RaceBranch { Name = "FLAT GRILL", Tip = "grease everywhere: small splash", Cost = 120, Dmg = 100.0, Cd = 0.8, Rng = 3.8, Splash = 0.9 },
                    new RaceBranch { Name = "BLOWTORCH", Tip = "burns that keep on cooking", Cost = 120, Dmg = 60.0, Cd = 0.8, Rng = 3.8, Dot = 35.0 },
                },
                new[]
                {
                    new RaceBranch { Name = "SHRAPNEL POT", Tip = "a big messy splash, air + ground", Cost = 200, Dmg = 90.0, Cd = 0.7, Rng = 6.8, Splash = 1.8 },
                    new RaceBranch { Name = "LIQUID NITRO", Tip = "freezes the legs off what it hits, air too", Cost = 200, Dmg = 80.0, Cd = 0.8, Rng = 6.8, Chill = 0.45, Dt = "water" },
                },
                new[]
                {
                    new RaceBranch { Name = "GHOST PEPPER", Tip = "a burn that won't quit", Cost = 240, Dmg = 60.0, Cd = 1.3, Rng = 4.4, Dot = 110.0 },
                    new RaceBranch { Name = "FLAMBE", Tip = "a whoosh of fire: huge splash", Cost = 240, Dmg = 140.0, Cd = 1.3, Rng = 4.4, Dot = 30.0, Splash = 2.4 },
                },
                new[]
                {
                    new RaceBranch { Name = "DEEP FREEZE", Tip = "nearly freezes everything nearby", Cost = 160, Dmg = 14.0, Rng = 3.4, Slow = 0.78 },
                    new RaceBranch { Name = "ICE MAKER", Tip = "slows and pelts everything nearby", Cost = 160, Dmg = 42.0, Rng = 3.6, Slow = 0.5 },
                },
                new[]
                {
                    new RaceBranch { Name = "CAST IRON", Tip = "a huge clang: long stun", Cost = 200, Dmg = 210.0, Cd = 1.8, Rng = 3.4, Stun = 1.8 },
                    new RaceBranch { Name = "WOK", Tip = "a sweeping clang: stuns a crowd", Cost = 200, Dmg = 90.0, Cd = 2.0, Rng = 3.4, Splash = 1.6, Stun = 1.0 },
                },
            },
            new[]
            {
                new[]
                {
                    new RaceBranch { Name = "STREET CLEANER", Tip = "a hard steady stream", Cost = 110, Dmg = 92.0, Cd = 0.6, Rng = 4.2 },
                    new RaceBranch { Name = "CROWD SPRAYER", Tip = "sprays a crowd", Cost = 110, Dmg = 32.0, Cd = 0.5, Rng = 4.0, Splash = 1.2 },
                },
                new[]
                {
                    new RaceBranch { Name = "HYDRO CANNON", Tip = "huge range, huge blast, air too", Cost = 200, Dmg = 280.0, Cd = 1.6, Rng = 8.4 },
                    new RaceBranch { Name = "DYE MORTAR", Tip = "lobbed dye packs: splash, air too", Cost = 200, Dmg = 140.0, Cd = 1.4, Rng = 7.8, Splash = 1.5 },
                },
                new[]
                {
                    new RaceBranch { Name = "CINDER BLOCKS", Tip = "a gigantic splash", Cost = 240, Dmg = 200.0, Cd = 1.8, Rng = 4.2, Splash = 2.8 },
                    new RaceBranch { Name = "SMOKE BATTERY", Tip = "smoke that stuns", Cost = 240, Dmg = 120.0, Cd = 1.5, Rng = 4.2, Splash = 2.0, Stun = 0.6 },
                },
                new[]
                {
                    new RaceBranch { Name = "SNOWPLOW", Tip = "shoves every pest in range far back", Cost = 200, Dmg = 40.0, Cd = 3.0, Rng = 3.2, Back = 4 },
                    new RaceBranch { Name = "SPIKE STRIP", Tip = "everything nearby limps (big slow)", Cost = 200, Dmg = 18.0, Cd = 0.25, Rng = 3.6, Slow = 0.7, Back = 0, Multi = false, Pulse = true },
                },
                new[]
                {
                    new RaceBranch { Name = "SIREN TOWER", Tip = "rigs nearby shoot much faster", Cost = 200, Rng = 4.4, Haste = 0.35 },
                    new RaceBranch { Name = "DONUT CART", Tip = "faster rigs nearby, and gold", Cost = 200, Rng = 3.6, Haste = 0.2, Gold = 6 },
                },
            },
        };

        /// <summary>ltw_races.gd:139 RESEARCH[r - 1][slot]: price of the level-4 research.</summary>
        public static readonly long[][] Research =
        {
            new long[] { 120, 180, 200, 150, 220 },
            new long[] { 120, 180, 200, 150, 200 },
            new long[] { 120, 180, 200, 150, 180 },
            new long[] { 120, 180, 200, 150, 200 },
        };

    }
}
