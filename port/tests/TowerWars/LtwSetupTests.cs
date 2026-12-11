// scripts/modes/line_tower_wars.gd:460-507, 656-671, 747-758 server_start / start_gold_x / _new_lane / _full_stock / _zeros
// -> port/core/TowerWars/LtwSetup.cs. Card P4-TW-LTW-SETUP (no golden: the values are read off the GDScript).
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwSetupTests
    {
        [Test]
        public void NewLaneIsABotYard()
        {
            var m = LtwSetup.NewMatch(4, new GodotGlobalRandom(1), picking: true);
            Assert.That(m.NLanes, Is.EqualTo(4));
            Assert.That(m.PickT, Is.EqualTo(Races.PickT));
            for (int i = 0; i < 4; i++)
            {
                var l = m.Lanes[i];
                Assert.That(l.I, Is.EqualTo(i));
                Assert.That(l.Pid, Is.EqualTo(-(i + 1)));
                Assert.That(l.Bot, Is.True);
                Assert.That(l.Name, Is.EqualTo("Bot " + LtwSetup.BotNames[i]));
                Assert.That(l.Gold, Is.EqualTo(60.0));
                Assert.That(l.Lives, Is.EqualTo(20));
                Assert.That(l.Race, Is.EqualTo(-1));
                Assert.That(l.Stock.Count, Is.EqualTo(LtwTables.Creeps.Length));
                Assert.That(l.Stock[0], Is.EqualTo(20));
                Assert.That(l.Res.Count, Is.EqualTo(LtwTables.Towers.Count));
                Assert.That(l.ResT.Count, Is.EqualTo(LtwTables.Towers.Count));
                Assert.That(l.StT.Count, Is.EqualTo(LtwTables.Creeps.Length));
                Assert.That(l.LostAt, Is.EqualTo(-100.0));
                Assert.That(l.OutAt, Is.EqualTo(-1.0));
                Assert.That(LtwGrid.PathCells(l.Nxt).Count, Is.GreaterThan(0));
            }
        }

        [Test]
        public void RacesWithoutThePick()
        {
            var m = LtwSetup.NewMatch(4, new GodotGlobalRandom(1), picking: false, botsPickRaces: false, startGoldX: LtwSetup.StartGoldX("rich"));
            foreach (var l in m.Lanes)
            {
                Assert.That(l.Race, Is.EqualTo(0));
                Assert.That(l.Gold, Is.EqualTo(120.0));
            }
            var m2 = LtwSetup.NewMatch(8, new GodotGlobalRandom(7), picking: false, botsPickRaces: true);
            foreach (var l in m2.Lanes)
                Assert.That(l.Race, Is.InRange(0, Races.N - 1));
            Assert.That(m2.Picking, Is.False);
        }

        [Test]
        public void LaneCount()
        {
            Assert.That(LtwSetup.LaneCount(1), Is.EqualTo(4));
            Assert.That(LtwSetup.LaneCount(6), Is.EqualTo(6));
            Assert.That(LtwSetup.LaneCount(30), Is.EqualTo(16));
            Assert.That(LtwSetup.LaneCount(1, 4, botsOn: false), Is.EqualTo(2));
            Assert.That(LtwSetup.LaneCount(3, 4, botsOn: false), Is.EqualTo(3));
            Assert.That(LtwSetup.LaneX(0, 4), Is.EqualTo(-31.5));
        }
    }
}
