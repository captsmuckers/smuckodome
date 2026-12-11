// scripts/modes/team_line_tower_wars.gd:1845-2124 the bots -> port/core/TowerWars/TltwBots.cs, as the Godot lab tltw_3v3
// (:4034, :4084-4124): a 3v3 bot match ends with a winning team, more than 10 towers a side and more than 50 pests
// stopped. Bodies are TwWalkers (walk straight where steered; no physics). One TltwRules.Step(1/60) per server tick. Card P4-TW-21.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class TltwBotsTests
    {
        const double Dt = 1.0 / 60.0;

        internal sealed class Result
        {
            public int Winner;
            public double Minutes;
            public long[] Towers = new long[2];
            public long[] Kills = new long[2];
            public long[] Lives = new long[2];
            public List<int> Races = new List<int>();
            public bool PickDone;
            public double TimeLeft;
            public int Presses;
        }

        internal static Result Play(int teamSize, long seed, double pace = 1.0, double maxMinutes = 60.0)
        {
            var m = TltwSetup.NewMatch(teamSize, new GodotGlobalRandom(seed), picking: true);
            m.Pace = pace;
            m.WaveT = TltwTables.FirstWave / pace;   // (as the lab's _lab_setup does with a pace)
            m.IncT = TltwTables.IncomeT / pace;
            var w = new TwWalkers();
            foreach (var s in m.Slots)
                if (s != null)
                    w.Pos[s.Pid] = new System.Numerics.Vector3((float)TltwGrid.LaneX(s.L), 1.2f, (float)(TltwSetup.PatioZ + 1.4));
            new TltwBots(m, w).Attach();
            var r = new Result();
            while (!TltwRules.IsOver(m) && m.Clock * m.Pace < maxMinutes * 60.0)
            {
                TltwRules.Step(m, Dt);
                w.Step(Dt);
                if (!m.Picking && !r.PickDone)
                {
                    r.PickDone = true;
                    foreach (var s in m.Slots)
                        if (s != null)
                            r.Races.Add(s.Race);
                }
            }
            r.Winner = m.Winner;
            r.Minutes = m.Clock * m.Pace / 60.0;
            foreach (var kv in m.Towers)
                r.Towers[kv.Value.L / TltwGrid.MaxLanes] += 1;
            r.Kills = (long[])m.TeamKills.Clone();
            r.Lives = (long[])m.Tlives.Clone();
            r.TimeLeft = m.TimeLeft;
            r.Presses = w.Presses;
            return r;
        }

        static string Show(Result r) =>
            $"winner {r.Winner} at {r.Minutes:F1} game min, towers [{r.Towers[0]},{r.Towers[1]}], kills [{r.Kills[0]},{r.Kills[1]}], " +
            $"lives [{r.Lives[0]},{r.Lives[1]}], races [{string.Join(",", r.Races)}]";

        [Test, Category("Slow")]
        public void ThreeVThree()
        {
            var r = Play(3, 1);
            TestContext.Out.WriteLine(Show(r));
            Assert.That(r.PickDone, Is.True);
            Assert.That(r.Races.Count, Is.EqualTo(6));
            foreach (int race in r.Races)
                Assert.That(race, Is.InRange(0, Races.N - 1), "the pick ends with every slot raced");
            Assert.That(r.Winner, Is.InRange(0, 1), Show(r));
            Assert.That(r.Towers[0], Is.GreaterThan(10), Show(r));
            Assert.That(r.Towers[1], Is.GreaterThan(10), Show(r));
            Assert.That(r.Kills[0] + r.Kills[1], Is.GreaterThan(50), Show(r));
            Assert.That(r.Minutes, Is.LessThanOrEqualTo(40.0), Show(r));
            Assert.That(r.TimeLeft, Is.LessThan(0.0), "no clock");
        }

        [Test]
        public void SameSeedSameMatch()
        {
            string a = Show(Play(2, 7, 1.0, 5.0)), b = Show(Play(2, 7, 1.0, 5.0)), c = Show(Play(2, 8, 1.0, 5.0));
            Assert.That(b, Is.EqualTo(a));
            Assert.That(c, Is.Not.EqualTo(a));
        }

        [Test]
        public void NoBodyNoBot()
        {
            // team_line_tower_wars.gd:1874-1876: a bot without a body does nothing (it builds nothing, sends nothing).
            var m = TltwSetup.NewMatch(1, new GodotGlobalRandom(3), picking: false, botsPickRaces: true);
            new TltwBots(m, null).Attach();
            for (int i = 0; i < 60 * 60; i++)
                TltwRules.Step(m, Dt);
            Assert.That(m.Towers.Count, Is.EqualTo(0));
        }

        [Test]
        public void WalkNextGoesRoundTowers()
        {
            var m = TltwSetup.NewMatch(1, new GodotGlobalRandom(3), picking: false);
            var bots = new TltwBots(m, null);
            // From the patio to a cell in row 5, col 3: the first step is a cell (or the patio square) next to the body.
            var from = new System.Numerics.Vector3((float)TltwGrid.LaneX(0), 0f, (float)(TltwSetup.PatioZ + 1.0));
            var next = bots.WalkNext(0, from, 5 * TltwGrid.Cols + 3);
            Assert.That(next.Z, Is.LessThanOrEqualTo(TltwGrid.GridBot + 1.0f));
            // Standing next to the goal: walk to where it stands (d == 0).
            var cp = TltwGrid.CellXz(0, 6 * TltwGrid.Cols + 3);
            var at = bots.WalkNext(0, new System.Numerics.Vector3(cp.X, 0f, cp.Y), 5 * TltwGrid.Cols + 3);
            Assert.That(at.Z, Is.EqualTo(cp.Y).Within(1e-4));
        }
    }
}
