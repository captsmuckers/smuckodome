using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Yard;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-YARD-09, scripts/bots_lab.gd:106-157 --lab=bots_box: the yard's BOTS box through the real world-button path.
    /// The host presses OFF (the setting, the LED and the vote's player range follow), a guest's ON is refused, the
    /// host's ON turns it back on; set_bots_mode_by refuses a guest. Same steps, same asserts. (The lab's per-match
    /// override lines are the pre-match screen's, not ported here.)
    /// </summary>
    public class YardBotsBoxTests
    {
        const int Guest = 902;

        [UnityTest]
        public IEnumerator BotsBox()
        {
            using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new LobbyLabModes());
            srv.Manual = true;
            srv.Session.ServerLoadMode("lobby");
            var gs = srv.Session;
            var lob = (LobbyMode)gs.Mode!;
            var ro = (Roster)gs.Roster;
            ro.BotsMode = "on";
            var m = new Dictionary<string, object?>();
            int ticks = 0;
            while (!gs.PlayersByPeer.ContainsKey(1) && ticks < 300)
            {
                gs.Tick();
                ticks++;
                if (ticks % 60 == 0) yield return null;
            }
            var at = BotsBoard.Spot + new Vec3(0.6f, 0.9f, 1.4f);
            gs.SpawnAt("player", at + new Vec3(0.6f, 0, 0), Quat.Identity, new GdDict<string, object?> { ["peer"] = (long)Guest, ["name"] = "Guest" });
            ((GdDict<int, RosterEntry>)gs.Roster.Players)[Guest] = new RosterEntry { Name = "Guest" };
            lob.Respawn(gs.PlayersByPeer[1], at);
            for (int i = 0; i < 30; i++) gs.Tick();
            yield return null;
            var B = gs.Buttons!;
            string Led() => B.LedShown("bots|state");

            m["start_on"] = lob.BotsOn;
            m["host_off"] = B.Press(1, "bots", "off");
            m["after_off"] = ro.BotsMode;
            for (int i = 0; i < 40; i++) gs.Tick();   // (past the LED's 0.5 s sync)
            m["led_off"] = Led();
            m["solo_tug_fits_off"] = lob.Fits("tug", 1);
            B.LabResetRate(Guest);
            m["guest_on"] = B.Press(Guest, "bots", "on");
            m["after_guest"] = ro.BotsMode;
            B.LabResetRate(1);
            for (int i = 0; i < 60; i++) gs.Tick();
            m["host_on"] = B.Press(1, "bots", "on");
            m["after_on"] = ro.BotsMode;
            for (int i = 0; i < 40; i++) gs.Tick();
            m["led_on"] = Led();
            m["solo_tug_fits_on"] = lob.Fits("tug", 1);
            m["api_guest"] = ro.SetBotsModeBy(Guest, "off");
            m["api_value"] = ro.SetBotsModeBy(1, "maybe");
            m["api_mode"] = ro.BotsMode;
            var bb = lob.Bots!;
            m["host_lit_off"] = bb.ButtonLit("off") && !bb.ButtonLit("on");
            m["host_chip"] = bb.ButtonChip("off", true);
            var parts = new List<string>();
            foreach (var kv in m) parts.Add(kv.Key + "=" + kv.Value);
            Debug.Log("PCLAB bots_box " + string.Join(" ", parts));

            Assert.AreEqual(true, m["start_on"]);
            Assert.AreEqual("", m["host_off"]);
            Assert.AreEqual("off", m["after_off"]);
            Assert.AreEqual("BOTS OFF", m["led_off"]);
            Assert.AreEqual(false, m["solo_tug_fits_off"], "BOTS OFF: tug needs its minimum of people");
            Assert.AreNotEqual("", m["guest_on"], "a guest is refused");
            Assert.AreEqual("off", m["after_guest"]);
            Assert.AreEqual("", m["host_on"]);
            Assert.AreEqual("on", m["after_on"]);
            Assert.AreEqual("BOTS ON", m["led_on"]);
            Assert.AreEqual(true, m["solo_tug_fits_on"]);
            Assert.AreEqual("host", m["api_guest"]);
            Assert.AreEqual("value", m["api_value"]);
            Assert.AreEqual("on", m["api_mode"]);
            Assert.AreEqual(true, m["host_lit_off"], "the host sees the cap that would change something lit");
            Assert.AreEqual("", m["host_chip"]);
        }
    }
}
