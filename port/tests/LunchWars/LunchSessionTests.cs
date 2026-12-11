// P4-LW-26: the session (LunchRules.Session.cs / .Host.cs): the rules as the heroes' host, the server tick in Godot's
// order over the first 70 s of a 3 v 3 (the pick, the gates, the first wave), the client state, the falls, the bell and
// unstuck. No golden: the parts it calls are the golden-checked ones (LunchWorldTests, LunchBotsTests); this checks the
// order and the plumbing on the lunch_world fake engine.
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.LunchWars
{
    public class LunchSessionTests
    {
        static (LunchRules R, LunchWorldTests.WEngine G) Start(long seed)
        {
            var g = new LunchWorldTests.WEngine();
            var rng = new GodotGlobalRandom(0);
            rng.Seed(seed);
            var r = new LunchRules(g, rng);
            g.R = r;
            r.UseSelfAsHost();
            g.NetPlayers[1] = "P1";
            r.TeamSize = 3;
            r.ServerStart();
            r.SpawnData(1);
            LunchWorldTests.Body(r, g, 1);
            g.Flush();
            return (r, g);
        }

        [Test]
        public void Sessions()
        {
            var (r, g) = Start(7);
            Assert.AreSame(r, r.HeroHost);
            Assert.AreEqual(3, r.Slots[0].Count);
            Assert.AreEqual(3, r.Slots[1].Count);
            Assert.AreEqual(4, r.Gates.Count);
            double dt = 1.0 / 60.0;
            for (int i = 0; i < 70 * 60; i++)
            {
                r.ServerTick(dt);
                g.Flush();
            }
            // the pick is over: everyone has a hero (bots on their role order, the person at random at PICK_TIME)
            foreach (var sl in r.Slots)
                foreach (var s in sl)
                    Assert.GreaterOrEqual(r.HeroOfPid(s.Pid), 0, "slot " + s.Pid + " picked");
            Assert.IsTrue(r.GatesOpen);
            Assert.AreEqual(0, r.Gates.Count);
            Assert.GreaterOrEqual(r.Waves, 1, "the first wave at 1:00");
            Assert.Greater(r.ToysMade[0], 0);
            Assert.Greater(r.ToysMade[1], 0);
            Assert.AreEqual(LunchRules.MATCH_TIME - 70.0, r.TimeLeft, 0.05);
            Assert.IsFalse(r.Recess);
            Assert.IsFalse(r.IsOver());
            Assert.AreEqual(1, r.LvAt.Get(0, 0));
            // the client state the LEDs read
            Assert.IsNotNull(r.Cs);
            Assert.IsFalse(r.Cs!.Pick);
            Assert.AreEqual(6, r.Cs.Kids.Count);
            Assert.AreEqual((long)r.SlotOf(1)!.Wallet, r.ClientState(1).MeW);
            Assert.IsTrue(r.CsDue);
            // HUD
            Assert.AreEqual("", r.HudCenter());
            var bars = r.HudBars();
            Assert.AreEqual(2, bars.Count);
            Assert.AreEqual("RED clubhouse 12/12", bars[0].Text);
            // the bell: nothing between the teams yet but KOs (none in 70 s of a still world)
            Assert.AreEqual(-1, r.BellWinner());
            Assert.AreEqual("THE BELL! A DRAW. Everyone eats their own sad lunch.", r.ResultsHead().Lines[0]);
            r.TeamKos[1] = 2;
            Assert.AreEqual(1, r.BellWinner());
            // the falls: a toy breaks (no bounty), a lunch goes home, a kid goes to the nap tent
            int toy = -1;
            foreach (var kv in r.Toys)
            {
                toy = kv.Key;
                break;
            }
            int made = r.Toys.Count;
            Assert.IsTrue(r.OnPropFell(toy));
            Assert.AreEqual(made - 1, r.Toys.Count);
            r.LunchState[0] = 2;
            Assert.IsTrue(r.OnPropFell(r.Lunch[0]!.Eid));
            Assert.AreEqual(0, r.LunchState[0]);
            Assert.IsFalse(r.OnPropFell(99999));
            var me = g.ByPeer[1];
            r.OnPlayerFell(me);
            Assert.AreEqual(LunchRules.At(r.Teams[1], LunchRules.NAP_TENT, 1.2), me.Position);
            // unstuck
            Assert.AreEqual("", r.UnstuckAllowed(1));
            r.KidHurt[1] = r.Clock - 1.0;
            Assert.AreEqual("You just got hit: no free trips home.", r.UnstuckAllowed(1));
            Assert.AreEqual(4, r.UnstuckSpots(1).Count);
            // the kid flags: a shield
            var d = r.Heroes!.Kid(1);
            d.Shield = 10.0;
            d.ShieldT = r.Clock + 5.0;
            Assert.AreEqual(1, r.KidFlags(1) & 1);
        }

        /// <summary>The bell runs the clock out: is_over, the recess at 4:00 left.</summary>
        [Test]
        public void Bell()
        {
            var (r, g) = Start(3);
            r.Quiet = true;
            r.TimeLeft = LunchRules.RECESS_LEFT + 0.05;
            for (int i = 0; i < 10; i++)
                r.ServerTick(1.0 / 60.0);
            Assert.IsTrue(r.Recess);
            r.TimeLeft = 0.01;
            r.ServerTick(1.0 / 60.0);
            Assert.AreEqual(0.0, r.TimeLeft);
            Assert.IsTrue(r.IsOver());
        }
    }
}
