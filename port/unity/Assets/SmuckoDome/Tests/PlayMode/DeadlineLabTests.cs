using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Deadline;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Deadline;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// DEADLINE (cards P4-DL-32..65): the mode boots on a server and runs its own round machine over Core. LabPort +12 (the DEADLINE classes share the 20 lab ports; they run one after another).
    /// </summary>
    public partial class DeadlineLabTests
    {
        [TearDown]
        public void Clean()
        {
            DeadlineMode.LabOverride = "";
            DeadlineMode.LabStartHook = null;
        }

        internal static SessionPeer Join(ushort port, string name, List<SessionPeer> kids, int relay = 0)
        {
            var node = SmuckoDome.Net.NetNode.Client("cl_" + name, allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = name };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", relay > 0 ? (ushort)relay : port);
            kids.Add(cl);
            return cl;
        }

        /// <summary>Card 32 + S-SMOKE: a dedicated server loads DEADLINE, a real client joins; the squad is topped up to 4
        /// with filler bots, the client gets the seed, the state and the crowd packets, and the bots kill coworkers in the
        /// first hour. (With nobody but fillers the shift ends at once: game.gd _check_wipe, as Godot.)</summary>
        [UnityTest]
        public IEnumerator Boots()
        {
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(12), dedicated: true, modes: new ModeRegistry());
                srv.Session.RequestMode("deadline");
                yield return NetHandshakeTests.Until(() => srv.Session.Mode is DeadlineMode, 10, "the mode loaded");
                var m = (DeadlineMode)srv.Session.Mode!;
                var cl = Join(LabPort.At(12), "Worker", kids);
                yield return NetHandshakeTests.Until(() => cl.Session.Mode is DeadlineMode cm && cm.LevelSeed >= 0, 20, "the client loaded the mode and got the seed");
                var c = (DeadlineMode)cl.Session.Mode!;
                yield return NetHandshakeTests.Until(() => m.S.Pl.Count >= 4 && c.Cl != null, 20, "the squad and the client's state");
                Debug.Log("PCLAB deadline_boots fillers " + m.S.Fillers.Count + " stage " + m.S.Stage + " box " + m.S.Box.Spot + " seed " + m.LevelSeed + " perks " + string.Join(",", m.S.Perks));
                Assert.AreEqual(4, m.S.Fillers.Count, "4 filler bots from the start (the client joined after)");
                Assert.AreEqual("break", m.S.Stage);
                Assert.AreEqual(m.LevelSeed, c.LevelSeed, "the client's seed");
                CollectionAssert.AreEqual(m.S.Perks, c.S.Perks, "the client's perk machines");
                m.S.StageT = 0.5;
                yield return NetHandshakeTests.Until(() => m.S.Stage == "wave" && m.Crowd.Alive() > 0, 20, "the first hour's coworkers");
                Assert.AreEqual(3, m.S.Fillers.Count, "the round start sent the newest filler home: a client + 3");
                yield return NetHandshakeTests.Until(() => c.ClZeds.Count > 0, 10, "the client draws the coworkers");
                yield return NetHandshakeTests.Until(() => m.S.StatKills > 0, 90, "the bots kill a coworker");
                Debug.Log("PCLAB deadline_boots round " + m.S.RoundNo + " shots " + m.S.StatShots + " kills " + m.S.StatKills + " alive " + m.Crowd.Alive()
                    + " unwedges " + m.Unwedges + " client states " + c.StatesGot + " crowd packets " + c.CrowdGot + " client zeds " + c.ClZeds.Count);
                Assert.Greater(c.StatesGot, 2);
                Assert.Greater(c.CrowdGot, 5);
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }
    }
}
