using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-S-AIM-03 / 04 (player.gd:2041-2092 _send_hand / _c_hand, hand_fx.gd) through a real client: holding a box and
    /// winding up a throw sends the arc (the dots on its flight curve, the ring at the landing); tapping to keep it sends
    /// the place ghost (the box's size, green or red with the reason); letting go sends one "off"; nothing while the
    /// hands are empty, and a bot gets nothing.
    /// </summary>
    public class HandNetTests
    {
        [UnityTest]
        public IEnumerator HandStateReachesTheHolder()
        {
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(4), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var cl = DeadlineLabTests.Join(LabPort.At(4), "Carrier", kids);
                int pid = 0;
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                        if (kv.Value.Name == "Carrier") pid = kv.Key;
                    return pid != 0 && gs.PlayersByPeer.ContainsKey(pid) && cl.Session.PlayersByPeer.ContainsKey(pid);
                }, 30, "Carrier in the yard");
                var body = (PlayerBody)gs.PlayersByPeer[pid];
                // Carrier's own input (the client's --bot hook): nothing held, or the throw button held (winding up)
                var held = SmuckoDome.Core.Net.Buttons.None;
                var aimDir = new Vec3(0, -0.2f, -1);
                cl.Session.LocalBot = (p, t) => { var f = SmuckoDome.Core.Net.InputFrame.Of(System.Numerics.Vector2.Zero, held); f.Aim = Vec3.Normalize(aimDir); f.CamOrigin = SmuckoDome.Core.Gd.GdVec.Inf; return f; };
                var mine = (PlayerBody)cl.Session.PlayersByPeer[pid];
                yield return srv.WaitTicks(0.5);   // (where the yard put Carrier: everything is placed from there)
                int sent0 = body.HandsSent;
                yield return srv.WaitTicks(0.5);
                m["quiet_when_empty"] = body.HandsSent == sent0;
                var box = gs.SpawnAt("prop", body.Position + new Vec3(0, 0.2f, -0.8f), Quat.Identity, new GdDict<string, object?>
                {
                    ["size"] = new List<object?> { 0.6, 0.4, 0.5 }, ["mass"] = 4.0, ["fragility"] = 0.0,
                });
                yield return srv.WaitTicks(0.3);
                // 1) a tap of grab (well under TAP 0.35 s): picked up and kept (tap-to-keep, mode 3): the place ghost, the box's size
                held = SmuckoDome.Core.Net.Buttons.Grab;
                yield return srv.UntilTicks(() => body.GrabTarget == box, 2, "picked up");
                yield return srv.WaitTicks(3.0 / 60.0);
                held = SmuckoDome.Core.Net.Buttons.None;
                yield return srv.UntilTicks(() => body.GrabTarget == box && body.GrabMode == 3, 3, "the box kept");
                m["grab"] = true;
                m["one_grabber"] = box.Meta.TryGetValue("grabbers", out var gr) && Convert.ToInt64(gr) == 1;
                m["kept"] = true;
                yield return srv.UntilTicks(() => mine.Hand != null && mine.Hand.HasGhost, 5, "the ghost on Carrier's screen");
                m["ghost_size"] = mine.Hand!.BoxSize.X.ToString("F2") + "," + mine.Hand.BoxSize.Y.ToString("F2") + "," + mine.Hand.BoxSize.Z.ToString("F2");
                m["ghost_shown"] = mine.Fx!.GhostShown && !mine.Fx.ArcShown;
                m["ghost_red_has_why"] = mine.Hand.GhostOk || mine.Hand.Why != "";
                // 2) let go: one "off", then nothing
                body.Release();
                yield return srv.UntilTicks(() => mine.Hand != null && mine.Hand.Gm == 0 && !mine.Hand.HasGhost && !mine.Hand.HasArc, 5, "the off");
                int sent1 = body.HandsSent;
                yield return srv.WaitTicks(0.5);
                m["one_off"] = body.HandsSent == sent1 && !mine.Fx.GhostShown && !mine.Fx.ArcShown;
                // 3) held (grab down picks it up), then winding up a throw: the arc
                yield return srv.WaitTicks(0.3);
                held = SmuckoDome.Core.Net.Buttons.Grab;
                yield return srv.UntilTicks(() => body.GrabTarget == box, 3, "held again");
                yield return srv.WaitTicks(0.5);
                held = SmuckoDome.Core.Net.Buttons.Grab | SmuckoDome.Core.Net.Buttons.Slap;
                yield return srv.UntilTicks(() => mine.Hand != null && mine.Hand.HasArc, 5, "the arc on Carrier's screen");
                var h = mine.Hand!;
                var fx = mine.Fx!;
                fx.Step(0.0);
                double worst = 0.0;
                double hv = new System.Numerics.Vector2(h.ArcV0.X, h.ArcV0.Z).Length();
                double tt = Math.Max(hv > 0.5 ? new System.Numerics.Vector2(h.ArcLand.X - h.ArcP0.X, h.ArcLand.Z - h.ArcP0.Z).Length() / hv : 1.0, 0.05);
                for (int i = 0; i < HandFx.DotN; i++)
                {
                    double s = (i + 1.0) / (HandFx.DotN + 1.0) * tt;
                    var want = h.ArcP0 + h.ArcV0 * (float)s + new Vec3(0, (float)(-4.9 * s * s), 0);
                    worst = Math.Max(worst, Vec3.Distance(fx.Dots[i], want));
                }
                m["arc_dots_err"] = Math.Round(worst, 4);
                m["arc_ring_at_landing"] = Vec3.Distance(fx.Ring, h.ArcLand + new Vec3(0, 0.05f, 0)) < 0.001f;
                m["arc_charge"] = Math.Round(h.ArcC, 2);
                m["arc_from_the_box"] = Vec3.Distance(h.ArcP0, box.Position) < 0.6f;
                m["arc_not_ghost"] = fx.ArcShown && !fx.GhostShown;
                held = SmuckoDome.Core.Net.Buttons.None;   // (the throw)
                yield return srv.WaitTicks(0.5);
                // a bot holding something: nothing sent
                var bot = gs.SpawnAt("player", body.Position + new Vec3(4, 0.2f, 0), Quat.Identity, new GdDict<string, object?> { ["peer"] = (long)901, ["name"] = "Bot901" }) as PlayerBody;
                yield return srv.WaitTicks(0.3);
                var box2 = gs.SpawnAt("prop", bot!.Position + new Vec3(0, 0.2f, -0.8f), Quat.Identity, new GdDict<string, object?> { ["size"] = new List<object?> { 0.4, 0.4, 0.4 }, ["mass"] = 2.0 });
                yield return srv.WaitTicks(0.3);
                bot.Grab(box2);
                bot.Charge = 0.2;
                yield return srv.WaitTicks(0.5);
                m["bot_none"] = bot.HandsSent == 0;

                bool ok = (bool)m["quiet_when_empty"]! && (bool)m["grab"]! && (double)m["arc_dots_err"]! < 0.01 && (bool)m["arc_ring_at_landing"]! && (bool)m["arc_from_the_box"]! && (bool)m["arc_not_ghost"]!
                    && (bool)m["one_grabber"]! && (bool)m["kept"]! && (bool)m["ghost_shown"]! && (string)m["ghost_size"]! == "0.60,0.40,0.50" && (bool)m["ghost_red_has_why"]! && (bool)m["one_off"]! && (bool)m["bot_none"]!;
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB hand_state " + GdJson.Stringify(d) + "   (Godot player.gd _send_hand: every 3rd tick while holding, one off; hand_fx.gd: 18 dots, the ring, the ghost)");
                Assert.IsTrue(ok, "hand_state: " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }

        static LobbyMode y(GameSession gs) => (LobbyMode)gs.Mode!;
    }
}
