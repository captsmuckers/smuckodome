using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.UI;
using SmuckoDome.Modes.Paintball;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// S-UI-HUD (game.gd:397-421 / 1178 _c_hud, hud.gd set_hud) and the team sync: a server and a real client in-process.
    /// The mode's hud() reaches the client at 5 Hz with its mode keys (Siege's tower bars, Tug's chips, Paintball's "pb"
    /// that its own top bar reads), and a body's team change reaches the client's copy of the body.
    /// </summary>
    public class ModeHudNetTests
    {
        static IEnumerator Boot(ushort port, string mode, List<SessionPeer> kids, Action<SessionPeer, SessionPeer> then)
        {
            var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
            kids.Add(srv);
            srv.Session.RequestMode(mode);
            yield return NetHandshakeTests.Until(() => srv.Session.ModeId == mode && srv.Session.Mode != null, 10, "the mode loaded");
            var cl = DeadlineLabTests.Join(port, "Watcher", kids);
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == mode && cl.Session.Mode != null && cl.Session.HudGot >= 3, 30, "HUD packets on the client");
            then(srv, cl);
        }

        static string Show(ModeHudView.Shown s)
        {
            var b = new List<string>();
            foreach (var x in s.Bars) b.Add(GdFormat.F("%s %.2f", x.Text, x.V));
            return GdFormat.F("title '%s' clock '%s' center '%s' chips '%s' bars [%s]", s.Title, s.Clock, s.Center.Replace("\n", " | "), s.Chips, string.Join("; ", b));
        }

        /// <summary>Siege: the clock and a bar per tower (neighbor_siege.gd:1857-1861) on the client as on the host.</summary>
        [UnityTest]
        public IEnumerator SiegeBars()
        {
            var kids = new List<SessionPeer>();
            try
            {
                SessionPeer? s = null, c = null;
                yield return Boot(LabPort.At(1), "siege", kids, (a, b) => { s = a; c = b; });
                yield return new WaitForSecondsRealtime(0.6f);
                var host = ModeHudView.Describe(s!.Session.LastHud);
                var cl = ModeHudView.Describe(c!.Session.LastHud);
                Debug.Log("PCLAB hud_siege host " + Show(host) + " / client " + Show(cl));
                Assert.AreEqual(2, cl.Bars.Count, "a bar per tower");
                Assert.AreEqual(host.Bars[0].Text, cl.Bars[0].Text);
                Assert.AreEqual(1.0, cl.Bars[0].V, 1e-6, "full towers");
                if (s.Session.State == "play") Assert.AreNotEqual("", cl.Clock, "the clock");
                Assert.AreEqual(host.Title, cl.Title);
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }

        /// <summary>Tug of War: the center text and the chips (tug_of_war.gd hud) on the client.</summary>
        [UnityTest]
        public IEnumerator TugChips()
        {
            var kids = new List<SessionPeer>();
            try
            {
                SessionPeer? s = null, c = null;
                yield return Boot(LabPort.At(2), "tug", kids, (a, b) => { s = a; c = b; });
                yield return new WaitForSecondsRealtime(0.6f);
                var host = ModeHudView.Describe(s!.Session.LastHud);
                var cl = ModeHudView.Describe(c!.Session.LastHud);
                Debug.Log("PCLAB hud_tug host " + Show(host) + " / client " + Show(cl));
                Assert.AreEqual(host.Title, cl.Title);
                Assert.AreEqual(host.Chips, cl.Chips);
                Assert.IsTrue(c.Session.LastHud!.Extra.Has("chips"), "the mode's chips key arrived");
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }

        /// <summary>Paintball: the client's own top bar reads the hud() packet (round, clock, team counts), and the server's
        /// team assignment reaches the client's bodies (Godot synced player.team).</summary>
        [UnityTest]
        public IEnumerator PaintballTopAndTeams()
        {
            var kids = new List<SessionPeer>();
            try
            {
                SessionPeer? s = null, c = null;
                yield return Boot(LabPort.At(3), "paintball", kids, (a, b) => { s = a; c = b; });
                var m = (PaintballMode)s!.Session.Mode!;
                var cm = (PaintballMode)c!.Session.Mode!;
                int pid = c.Net.MyId;
                yield return NetHandshakeTests.Until(() => m.S.RoundN >= 1 && cm.PlayerOf(pid) != null && cm.PlayerOf(1) != null, 20, "round 1 and both bodies");
                yield return new WaitForSecondsRealtime(0.6f);
                cm.UiUpdate();
                var h = cm.HudModel;
                Debug.Log(GdFormat.F("PCLAB hud_paintball client round '%s' clock '%s' teams %d/%d alive %d/%d", h.RoundText, h.Clock, (long)h.TeamN[0], (long)h.TeamN[1], (long)h.AliveN[0], (long)h.AliveN[1]));
                Assert.AreEqual("ROUND 1", h.RoundText);
                Assert.AreNotEqual("", h.Clock);
                Assert.AreEqual(2, h.TeamN[0] + h.TeamN[1], "two players on the hud");
                // teams: what the server says, then a change
                var sp = m.PlayerOf(pid)!;
                Assert.AreEqual(sp.Team, cm.PlayerOf(pid)!.Team, "the client's body has the server's team");
                int was = sp.Team;
                sp.Team = 1 - was;
                yield return NetHandshakeTests.Until(() => cm.PlayerOf(pid)!.Team == 1 - was, 5, "the team change on the client");
                Debug.Log(GdFormat.F("PCLAB teams_sync %d -> %d on the client", (long)was, (long)cm.PlayerOf(pid)!.Team));
            }
            finally
            {
                foreach (var k in kids) k.Dispose();
            }
        }
    }
}
