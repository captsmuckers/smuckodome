// scripts/modes/ltw_races.gd (tables, team_tower, team_branch, special_lines, shoots) -> port/core/TowerWars/Races.cs,
// against golden/tower_wars (tools/port_export/tower_wars.gd). Card L1-11a.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class RacesTests
    {
        internal static List<double> Col(Rgba c) => new List<double> { c.R, c.G, c.B, c.A };

        static void Put(Dictionary<string, object?> d, string key, object? v)
        {
            if (v != null) d[key] = v;
        }

        static double[] D3(JsonElement e, string k) => e.DoubleList(k).ToArray();
        static long[] L3(JsonElement e, string k) => e.LongList(k).ToArray();
        static double? OptD(JsonElement e, string k) => e.Has(k) ? e.Double(k) : (double?)null;
        static long? OptL(JsonElement e, string k) => e.Has(k) ? e.Long(k) : (long?)null;
        static bool? OptB(JsonElement e, string k) => e.Has(k) ? e.Bool(k) : (bool?)null;
        static double[]? OptD3(JsonElement e, string k) => e.Has(k) ? D3(e, k) : null;
        static long[]? OptL3(JsonElement e, string k) => e.Has(k) ? L3(e, k) : null;

        static RaceTower TowerFrom(JsonElement e) => new RaceTower
        {
            Name = e.Str("name"), Tip = e.Str("tip"), Cost = L3(e, "cost"), Dmg = D3(e, "dmg"), Cd = D3(e, "cd"), Rng = D3(e, "rng"),
            Dt = e.Str("dt"), Air = e.Bool("air"), Dot = OptD3(e, "dot"), Splash = OptD(e, "splash"), Pulse = OptB(e, "pulse"),
            Slow = OptD3(e, "slow"), Gold = OptL3(e, "gold"), Chain = OptL3(e, "chain"), Amp = OptD3(e, "amp"), Aura = OptD3(e, "aura"),
            Haste = OptD3(e, "haste"), Stun = OptD3(e, "stun"), Back = OptL3(e, "back"), Multi = OptB(e, "multi"),
        };

        static RaceBranch BranchFrom(JsonElement e) => new RaceBranch
        {
            Name = e.Str("name"), Tip = e.Has("tip") ? e.Str("tip") : null, Cost = OptL(e, "cost"), Dmg = OptD(e, "dmg"),
            Cd = OptD(e, "cd"), Rng = OptD(e, "rng"), Dot = OptD(e, "dot"), Splash = OptD(e, "splash"), Chill = OptD(e, "chill"),
            Slow = OptD(e, "slow"), Amp = OptD(e, "amp"), Aura = OptD(e, "aura"), Haste = OptD(e, "haste"), Stun = OptD(e, "stun"),
            Gold = OptL(e, "gold"), Chain = OptL(e, "chain"), Back = OptL(e, "back"), Multi = OptB(e, "multi"), Pulse = OptB(e, "pulse"),
            Dt = e.Has("dt") ? e.Str("dt") : null,
        };

        static Dictionary<string, object?> TowerRow(RaceTower t)
        {
            var d = new Dictionary<string, object?>
            {
                ["name"] = t.Name, ["tip"] = t.Tip, ["cost"] = t.Cost, ["dmg"] = t.Dmg, ["cd"] = t.Cd, ["rng"] = t.Rng, ["dt"] = t.Dt, ["air"] = t.Air,
            };
            Put(d, "dot", t.Dot); Put(d, "splash", t.Splash); Put(d, "pulse", t.Pulse); Put(d, "slow", t.Slow); Put(d, "gold", t.Gold);
            Put(d, "chain", t.Chain); Put(d, "amp", t.Amp); Put(d, "aura", t.Aura); Put(d, "haste", t.Haste); Put(d, "stun", t.Stun);
            Put(d, "back", t.Back); Put(d, "multi", t.Multi);
            return d;
        }

        static Dictionary<string, object?> BranchRow(RaceBranch b)
        {
            var d = new Dictionary<string, object?> { ["name"] = b.Name };
            Put(d, "tip", b.Tip); Put(d, "cost", b.Cost); Put(d, "dmg", b.Dmg); Put(d, "cd", b.Cd); Put(d, "rng", b.Rng); Put(d, "dot", b.Dot);
            Put(d, "splash", b.Splash); Put(d, "chill", b.Chill); Put(d, "slow", b.Slow); Put(d, "amp", b.Amp); Put(d, "aura", b.Aura);
            Put(d, "haste", b.Haste); Put(d, "stun", b.Stun); Put(d, "gold", b.Gold); Put(d, "chain", b.Chain); Put(d, "back", b.Back);
            Put(d, "multi", b.Multi); Put(d, "pulse", b.Pulse); Put(d, "dt", b.Dt);
            return d;
        }

        static Dictionary<string, object?> TeamTowerRow(TeamTowerSpec t)
        {
            var d = new Dictionary<string, object?>
            {
                ["name"] = t.Name, ["blurb"] = t.Blurb, ["air"] = t.Air, ["dt"] = t.Dt, ["cost"] = t.Cost, ["dmg"] = t.Dmg, ["rate"] = t.Rate, ["rng"] = t.Rng,
            };
            Put(d, "dot", t.Dot); Put(d, "splash", t.Splash); Put(d, "pulse", t.Pulse); Put(d, "slow", t.Slow); Put(d, "gold", t.Gold);
            Put(d, "chain", t.Chain); Put(d, "amp", t.Amp); Put(d, "aura", t.Aura); Put(d, "haste", t.Haste); Put(d, "stun", t.Stun);
            Put(d, "back", t.Back); Put(d, "multi", t.Multi);
            return d;
        }

        static Dictionary<string, object?> TeamBranchRow(TeamBranchSpec b)
        {
            var d = new Dictionary<string, object?> { ["name"] = b.Name };
            Put(d, "blurb", b.Blurb); Put(d, "cost", b.Cost); Put(d, "dmg", b.Dmg); Put(d, "rate", b.Rate); Put(d, "rng", b.Rng); Put(d, "dot", b.Dot);
            Put(d, "splash", b.Splash); Put(d, "chill", b.Chill); Put(d, "slow", b.Slow); Put(d, "amp", b.Amp); Put(d, "aura", b.Aura);
            Put(d, "haste", b.Haste); Put(d, "stun", b.Stun); Put(d, "gold", b.Gold); Put(d, "chain", b.Chain); Put(d, "back", b.Back);
            Put(d, "multi", b.Multi); Put(d, "pulse", b.Pulse); Put(d, "dt", b.Dt);
            return d;
        }

        [Test]
        public void Tables() => Golden.Run("tower_wars", "tables", item => new
        {
            DOT_T = Races.DotT, AMP_T = Races.AmpT, STUN_IMMUNE = Races.StunImmune, N = Races.N, SLOTS = Races.Slots,
            RANDOM = Races.Random, PICK_T = Races.PickT,
            mult = Races.Mult.Select(kv => new List<object?> { kv.Key, kv.Value.Select(a => new List<object?> { a.Key, a.Value }).ToList() }).ToList(),
            races = Races.RaceInfos.Select(r => new { id = r.Id, name = r.Name, col = Col(r.Col), tag = r.Tag, lines = r.Lines }).ToList(),
            research = Races.Research,
        }, names: RatRaceNames.Ltw);

        [Test]
        public void Towers() => Golden.Run("tower_wars", "towers", item =>
            TowerRow(Races.Towers[item.In.Int("r")][item.In.Int("s")]), names: RatRaceNames.Ltw);

        [Test]
        public void TowerShape() => Assert.That(Races.Towers.Select(r => r.Length), Is.EqualTo(new[] { 5, 5, 5, 5 }));

        [Test]
        public void Branch() => Golden.Run("tower_wars", "branch", item =>
            BranchRow(Races.Branch[item.In.Int("r")][item.In.Int("s")][item.In.Int("b")]), names: RatRaceNames.Ltw);

        [Test]
        public void TeamTower() => Golden.Run("tower_wars", "team_tower", item =>
            TeamTowerRow(Races.TeamTower(TowerFrom(item.In))));

        [Test]
        public void TeamBranch() => Golden.Run("tower_wars", "team_branch", item =>
            TeamBranchRow(Races.TeamBranch(BranchFrom(item.In))));

        [Test]
        public void SpecialLines() => Golden.Run("tower_wars", "special_lines", item =>
        {
            var s = new RaceStats
            {
                Dt = item.In.Str("dt"), Dmg = item.In.Double("dmg"), Dot = item.In.Double("dot"), Stun = item.In.Double("stun"),
                Amp = item.In.Double("amp"), Aura = item.In.Double("aura"), Haste = item.In.Double("haste"), Gold = item.In.Long("gold"),
            };
            return new { special_lines = Races.SpecialLines(s), shoots = Races.Shoots(s) };
        }, names: RatRaceNames.Ltw);
    }
}
