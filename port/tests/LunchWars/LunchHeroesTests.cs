// scripts/modes/lunch_heroes.gd -> port/core/LunchWars/LunchHeroData.cs + LunchHeroes.Stats / .Tick / .Cast / .Attack.cs
// (P4-LW-02..06), against golden/lunch_heroes (tools/port_export/lunch_heroes.gd: the real script against a fake mode
// that records every call; LunchScenario.cs replays it).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Tests.Harness;

namespace SmuckoDome.Core.Tests.LunchWars
{
    public class LunchHeroesTests
    {
        static Dictionary<string, object?> Ab(LunchAbility a)
        {
            var o = new Dictionary<string, object?> { ["name"] = a.Name, ["icon"] = a.Icon, ["aim"] = a.Aim, ["r"] = a.R, ["cd"] = a.Cd, ["en"] = a.En, ["pow"] = a.Pow, ["tip"] = a.Tip };
            if (a.Ar != null) o["ar"] = a.Ar.Value;
            return o;
        }

        static Dictionary<string, object?> Hero(LunchHero h)
        {
            var o = new Dictionary<string, object?>
            {
                ["id"] = h.Id, ["name"] = h.Name, ["role"] = h.Role, ["c"] = new List<double> { h.C.R, h.C.G, h.C.B, h.C.A },
                ["hp"] = h.Hp, ["hpl"] = h.Hpl, ["dmg"] = h.Dmg, ["dmgl"] = h.Dmgl, ["rng"] = h.Rng, ["acd"] = h.Acd, ["spd"] = h.Spd, ["reg"] = h.Reg,
                ["ranged"] = h.Ranged, ["sig"] = h.Sig, ["learn"] = h.Learn, ["order"] = h.Order,
                ["q"] = Ab(h.Q), ["e"] = Ab(h.E), ["r"] = Ab(h.R), ["f"] = Ab(h.F),
            };
            if (h.Passive != null) o["passive"] = h.Passive;
            if (h.Shot != null) o["shot"] = h.Shot;
            if (h.Bldg != null) o["bldg"] = h.Bldg.Value;
            return o;
        }

        [Test]
        public void Data() => Golden.Run("lunch_heroes", "data", item =>
        {
            switch (item.Id)
            {
                case "tables":
                    return new Dictionary<string, object?>
                    {
                        ["HEROES"] = LunchHeroes.HEROES.Select(Hero).ToList(), ["XP_TOTAL"] = LunchHeroes.XP_TOTAL, ["SLOTS"] = LunchHeroes.SLOTS,
                        ["PLAYABLE"] = LunchHeroes.PLAYABLE, ["ROLE_ORDER"] = LunchHeroes.ROLE_ORDER,
                        ["ATTACK_SFX"] = LunchHeroes.ATTACK_SFX.ToDictionary(kv => kv.Key, kv => (object?)new List<object?> { kv.Value.Ev, kv.Value.Pitch, kv.Value.Size }),
                        ["MAX_LV"] = LunchHeroes.MAX_LV, ["ENERGY"] = LunchHeroes.ENERGY, ["ENERGY_LV"] = LunchHeroes.ENERGY_LV, ["REGEN_HP"] = LunchHeroes.REGEN_HP,
                        ["BOT_DMG"] = LunchHeroes.BOT_DMG, ["BOT_BLDG"] = LunchHeroes.BOT_BLDG, ["ABIL_BLDG"] = LunchHeroes.ABIL_BLDG, ["SLAP_BLDG"] = LunchHeroes.SLAP_BLDG,
                        ["WIND_MELEE"] = LunchHeroes.WIND_MELEE, ["WIND_RANGED"] = LunchHeroes.WIND_RANGED, ["LUNGE"] = LunchHeroes.LUNGE, ["CRIT_MUL"] = LunchHeroes.CRIT_MUL,
                        ["TAUNT_T"] = LunchHeroes.TAUNT_T, ["CARRY_SPEED"] = LunchHeroes.CARRY_SPEED, ["CARRY_RECESS"] = LunchHeroes.CARRY_RECESS,
                    };
                case "idx":
                    return new Dictionary<string, object?>
                    {
                        ["hero_idx"] = new[] { "kev", "bri", "sadie", "pip", "finn", "bea", "bo", "wes", "", "nobody", "KEV" }
                            .Select(id => (object?)new List<object?> { id, LunchHeroes.HeroIdx(id) }).ToList(),
                        ["playable_idx"] = LunchHeroes.PlayableIdx(),
                    };
                default:
                {
                    var o = new List<object?>();
                    foreach (var h in LunchHeroes.HEROES)
                        for (int slot = 0; slot < 4; slot++)
                            for (int lv = 0; lv < 17; lv++)
                                o.Add(new List<object?> { h.Id, slot, lv, LunchHeroes.RankCap(h, slot, lv) });
                    return o;
                }
            }
        });

        [Test]
        public void Stats() => Golden.Run("lunch_heroes", "stats", item => LunchScenario.Run(item));

        [Test]
        public void Tick() => Golden.Run("lunch_heroes", "tick", item => LunchScenario.Run(item));

        [Test]
        public void Attack() => Golden.Run("lunch_heroes", "attack", item => LunchScenario.Run(item));

        [Test]
        public void Cast() => Golden.Run("lunch_heroes", "cast", item => LunchScenario.Run(item));
    }
}
