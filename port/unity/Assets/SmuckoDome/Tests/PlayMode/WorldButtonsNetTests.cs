using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Yard;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.WorldButtons;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// world_buttons.gd:592-700 over a real client (the yard's BOTS box): the host's press animates on the host at once
    /// and on Ann's client by _c_press; Ann, joining after the host switched bots OFF, gets the LED text from her hello
    /// (s_hello / _c_leds); Ann's hover reaches the server (s_hover); her refused press comes back as _c_nope; the cap
    /// dip follows the tween (0.05 s down by size.y * 0.7, back-out over 0.16 s).
    /// </summary>
    public class WorldButtonsNetTests
    {
        [UnityTest]
        public IEnumerator PressHoverHelloNope()
        {
            var kids = new List<SessionPeer>();
            var m = new GdDict<string, object?>();
            try
            {
                ushort port = LabPort.At(10);
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode && gs.PlayersByPeer.ContainsKey(1), 10, "the yard");
                var lob = (LobbyMode)gs.Mode!;
                var at = BotsBoard.Spot + new Vec3(0.6f, 0.9f, 1.4f);
                lob.Respawn(gs.PlayersByPeer[1], at);
                yield return srv.WaitTicks(0.3);
                var B = gs.Buttons!;
                m["host_off"] = B.Press(1, "bots", "off");
                m["host_anim"] = B.Animated.TryGetValue("bots|off", out var ha) ? ha : 0;
                yield return srv.WaitTicks(0.8);   // (the box's LED follows the setting)
                var ann = DeadlineLabTests.Join(port, "Ann", kids);
                int aid = 0;
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                        if (kv.Value.Name == "Ann") aid = kv.Key;
                    return aid != 0 && ann.Session.Mode is LobbyMode && ann.Session.Buttons != null && ann.Session.PlayersByPeer.ContainsKey(aid);
                }, 30, "Ann in the yard");
                var AB = ann.Session.Buttons!;
                yield return srv.UntilTicks(() => AB.LedShown("bots|state") == "BOTS OFF", 5, "Ann's LED from her hello");
                m["ann_led"] = AB.LedShown("bots|state");
                B.LabResetRate(1);
                yield return srv.WaitTicks(1.2);   // (past the button's cooldown, if any)
                m["host_on"] = B.Press(1, "bots", "on");
                yield return srv.UntilTicks(() => AB.Animated.TryGetValue("bots|on", out var n) && n >= 1, 5, "Ann sees the host's press");
                lob.Respawn(gs.PlayersByPeer[aid], at + new Vec3(0.4f, 0, 0));
                yield return srv.WaitTicks(0.3);
                ann.Session.Net.ToServer(new ButtonMsg { Kind = 1, A = "bots|off" }, Delivery.Reliable);
                yield return srv.UntilTicks(() => B.HoverOf(aid) == "bots|off", 5, "Ann's hover on the server");
                ann.Session.Net.ToServer(new ButtonMsg { Kind = 0, A = "bots", B = "off" }, Delivery.Reliable);
                yield return srv.UntilTicks(() => AB.Nopes >= 1, 5, "Ann's refused press comes back");
                m["ann_nopes"] = AB.Nopes;
                m["ann_anim_off"] = AB.Animated.TryGetValue("bots|off", out var ao) ? ao : 0;
                m["mode"] = srv.Roster.BotsMode;
                m["dip_mid"] = WorldButtonsNode.DipAt(0.05, 0.07f);
                m["dip_end"] = WorldButtonsNode.DipAt(0.21, 0.07f);
                m["dip_over"] = WorldButtonsNode.DipAt(0.15, 0.07f) > 0f;
                Debug.Log("PCLAB wbtn_net " + GdJson.Stringify(m));
                Assert.AreEqual("", m["host_off"]);
                Assert.AreEqual(1, m["host_anim"], "the host animates its own press once");
                Assert.AreEqual("", m["host_on"]);
                Assert.AreEqual("on", m["mode"], "Ann (a guest) can't switch it");
                Assert.AreEqual(0, m["ann_anim_off"], "a refused press doesn't animate");
                Assert.AreEqual(-0.07f, (float)m["dip_mid"]!, 1e-5f);
                Assert.AreEqual(0f, (float)m["dip_end"]!, 1e-5f);
                Assert.AreEqual(true, m["dip_over"], "back-out overshoots above rest");
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }
    }
}
