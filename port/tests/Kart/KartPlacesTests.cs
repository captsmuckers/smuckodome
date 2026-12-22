using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Modes;

namespace SmuckoDome.Core.Tests.Kart
{
    /// <summary>The results card after a race says who came where (2026-12-22: everyone but the winner stood there as 2nd).</summary>
    public class KartPlacesTests
    {
        const int Me = 1;

        /// <summary>Eight karts: three CPUs home before me, one just after, the other three still driving, 906 the furthest of them.</summary>
        static KartRace Race(KartCupState? cup = null)
        {
            var o = new KartRace(new KartSim.Host(), KartTracks.Make("court")!, "court") { Cup = cup };
            for (int i = 0; i < 8; i++)
                o.Add(new KartRacer { Pid = i == 0 ? Me : 900 + i, Name = i == 0 ? "Smucko" : "Cpu " + i, Cpu = i != 0 });
            void Home(int pid, double t) { var r = o.ByPid[pid]; r.Fin = true; r.FinT = t; r.Laps = 3; }
            Home(903, 95); Home(901, 96); Home(905, 97); Home(Me, 98); Home(902, 99);
            o.ByPid[904].Prog = 900; o.ByPid[906].Prog = 1400; o.ByPid[907].Prog = 1100;
            o.State = "done";
            return o;
        }

        static readonly int[] Order = { 903, 901, 905, Me, 902, 906, 907, 904 };

        static ResultsCard Card(KartRace o)
        {
            string txt = o.ResultsText();
            var src = new ResultsSource { ModeId = "kart", Title = "KARTS", ResultsFormat = "FFA", Places = o.Places(), Awarded = o.Awarded };
            foreach (var r in o.Racers)
            {
                src.Bodies[r.Pid] = new ResultsBody { PName = r.Name };
                src.PlayTime[r.Pid] = 100;
            }
            return Results.Build(src, txt, new GdDict<int, long>(), 10);
        }

        [Test]
        public void FourthIsFourth()
        {
            var card = Card(Race());
            CollectionAssert.AreEqual(Order, card.Rows.Select(r => r.Pid));
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, card.Rows.Select(r => r.Rank));
            Assert.AreEqual(4, card.Rows.Single(r => r.Pid == Me).Rank);
            CollectionAssert.AreEqual(new[] { 903 }, card.Rows.Where(r => r.Win).Select(r => r.Pid), "whoever came first");
            Assert.AreEqual("WINNER", card.Head);
        }

        [Test]
        public void TheBestPersonIsPaidButReadsTheirPlace()
        {
            var o = Race();
            o.ByPid[902].Cpu = false;   // (a friend, 5th)
            var card = Card(o);
            CollectionAssert.AreEqual(Order, card.Rows.Select(r => r.Pid));
            Assert.AreEqual((4, false), (card.Rows[3].Rank, card.Rows[3].Win));
            Assert.AreEqual((5, false), (card.Rows[4].Rank, card.Rows[4].Win));
            Assert.IsTrue(card.Rows[0].Win);
            CollectionAssert.AreEqual(new[] { Me }, o.Awarded.Where(a => a.Kind == "win").Select(a => a.Peer), "the win on record");
        }

        [Test]
        public void ACupGoesByPoints()
        {
            var cup = new KartCupState { Id = KartRace.Cups[0].Id };
            cup.Race = KartRace.CupRaces(cup.Id) - 1;
            cup.Pts["904"] = 45;   // (last today, far ahead before)
            var card = Card(Race(cup));
            Assert.AreEqual(904, card.Rows[0].Pid);
            Assert.AreEqual(5, card.Rows.Single(r => r.Pid == Me).Rank);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, card.Rows.Select(r => r.Rank));
        }

        [Test]
        public void WithoutAnOrderItsAsItWas()
        {
            var src = new ResultsSource { ModeId = "x", Rank = new GdDict<int, double> { [1] = 5, [2] = 9, [3] = 5 } };
            foreach (int p in new[] { 1, 2, 3 })
            {
                src.Bodies[p] = new ResultsBody { PName = "p" + p };
                src.PlayTime[p] = 100;
            }
            var card = Results.Build(src, "", new GdDict<int, long>(), 10);
            CollectionAssert.AreEqual(new[] { 1, 2, 2 }, card.Rows.Select(r => r.Rank));
            Assert.AreEqual(2, card.Rows[0].Pid);
        }
    }
}
