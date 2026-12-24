// scripts/modes/line_tower_wars.gd:1596-1902 the bots -> port/core/TowerWars/LtwBots.cs, as the Godot labs ltw_bots /
// ltw_bots8 (:3841-3845, :3884-3933): a whole bot match at 60 Hz ends with a winner in 8-35 simulated minutes, no clock,
// last alley standing. No speed-up: one LtwRules.Sim(1/60) per server tick (the lab's _sim_mult only packs 6 of these
// into one Godot frame). Card P4-TW-11.
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Rng;
using SmuckoDome.Core.TowerWars;

namespace SmuckoDome.Core.Tests.TowerWars
{
    public class LtwBotsTests
    {
        const double Dt = 1.0 / 60.0;

        internal sealed class Result
        {
            public int Winner;
            public string Why = "";
            public double Minutes;
            public int Outs;
            public long[] TierSent = new long[3];
            public double TimeLeft;
            public List<int> Races = new List<int>();
            public List<int> Towers = new List<int>();
            public long Kills;
        }

        /// <summary>The lab's set-up: n bot yards, no pick (bots get a race each), every walk instant (no bodies).</summary>
        internal static Result Play(int n, long seed, double maxMinutes = 40.0)
        {
            var m = LtwSetup.NewMatch(n, new GodotGlobalRandom(seed), picking: false, botsPickRaces: true);
            new LtwBots(m).Attach();
            var r = new Result();
            foreach (var l in m.Lanes)
                r.Races.Add(l.Race);
            while (m.Winner < 0 && m.Clock < maxMinutes * 60.0)
            {
                if (m.Picking)
                    LtwRules.PickTick(m, Dt);
                else
                    LtwRules.Sim(m, Dt);
                LtwRules.CheckEnd(m);
            }
            r.Winner = m.Winner;
            r.Why = m.OverWhy;
            r.Minutes = m.Clock / 60.0;
            r.Outs = m.OutOrder.Count;
            r.TierSent = (long[])m.TierSent.Clone();
            r.TimeLeft = m.TimeLeft;
            foreach (var l in m.Lanes)
                r.Towers.Add(l.Towers.Count);
            foreach (var kv in m.Kills)
                r.Kills += kv.Value;
            return r;
        }

        static string Show(Result r) =>
            $"winner {r.Winner} ({r.Why}) at {r.Minutes:F1} min, outs {r.Outs}, tier sends [{string.Join(",", r.TierSent)}], " +
            $"races [{string.Join(",", r.Races)}], towers [{string.Join(",", r.Towers)}], kills {r.Kills}";

        static void AssertLab(Result r, int n)
        {
            TestContext.Out.WriteLine(Show(r));
            Assert.That(r.Winner, Is.GreaterThanOrEqualTo(0), Show(r));
            Assert.That(r.Minutes, Is.InRange(8.0, 35.0), Show(r));
            Assert.That(r.TimeLeft, Is.LessThan(0.0), "no clock");
            Assert.That(r.Why, Is.EqualTo("last alley standing"), Show(r));
            Assert.That(r.Outs, Is.EqualTo(n - 1), Show(r));
            Assert.That(r.TierSent[1], Is.GreaterThan(0), Show(r));
        }

        [Test, Category("Slow")]
        public void FourBotYards() => AssertLab(Play(4, 1), 4);

        [Test, Category("Slow")]
        public void EightBotYards() => AssertLab(Play(8, 2), 8);

        [Test]
        public void SameSeedSameMatch()
        {
            // 6 simulated minutes twice from one seed: the same towers, kills and sends; another seed differs.
            string a = Show(Play(4, 11, 6.0)), b = Show(Play(4, 11, 6.0)), c = Show(Play(4, 12, 6.0));
            Assert.That(b, Is.EqualTo(a));
            Assert.That(c, Is.Not.EqualTo(a));
        }

        [Test]
        public void BodiesWalkToTheirErrands()
        {
            // With bodies (ltw_walk): the bots steer to each tile / the send board before acting, and still build.
            var m = LtwSetup.NewMatch(2, new GodotGlobalRandom(5), picking: false, botsPickRaces: true);
            var w = new TwWalkers();
            foreach (var l in m.Lanes)
                w.Pos[l.Pid] = LtwSetup.W(m, l.I, new System.Numerics.Vector2(0f, (float)(LtwGrid.HalfL + 1.4)), 1.2);
            new LtwBots(m, w).Attach();
            for (int s = 0; s < 3 * 60 * 60; s++)
            {
                LtwRules.Sim(m, Dt);
                LtwRules.CheckEnd(m);
                w.Step(Dt);
            }
            Assert.That(w.Steers, Is.GreaterThan(100));
            foreach (var l in m.Lanes)
                Assert.That(l.Towers.Count, Is.GreaterThan(5));
        }

        [Test]
        public void PlanIsTheSerpentine()
        {
            var m = LtwSetup.NewMatch(2, new GodotGlobalRandom(3), picking: false);
            var plan = LtwBots.BotPlan(m, 0);
            // 8 walls of 10 cells (11 columns, one gap each), every cell once, gate and door never in it.
            Assert.That(plan.Count, Is.EqualTo(80));
            var seen = new HashSet<int>();
            foreach (var e in plan)
            {
                Assert.That(seen.Add(e.Cell), Is.True);
                Assert.That(e.Cell, Is.Not.EqualTo(LtwGrid.Entry).And.Not.EqualTo(LtwGrid.Exit));
                Assert.That(LtwRules.RaceOfKind(e.Kind), Is.EqualTo(0));
            }
            Assert.That(plan[0], Is.EqualTo((8 * LtwGrid.Cols + 5, LtwBots.TPool)));
        }
    }
}
