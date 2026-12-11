using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// SMUCKO'S with real clients: casino_area_net (P4-CAS-10, the client half of the area) and casino_buttons_client
    /// (P4-CAS-14 / 15, the client half of the machine buttons).
    /// AreaNet (P4-CAS-10): casino_area_net (casino_area_lab.gd:315-432).
    /// A host and two clients in the yard. Yardie stays up; Gambler goes down through the doors. Gambler's client builds
    /// the casino behind the fade and says so; Yardie's never does. Neither gets the other's bodies: Yardie moves while
    /// Gambler is down, and Gambler's copy of Yardie stays put and is hidden; Yardie sees Gambler hidden and never inside.
    /// The casino's messages go to Gambler only. Then (beyond Godot's lab, which goes on to a match) Gambler walks back
    /// up: the copy leaves the screen at once and memory UNLOAD_GRACE s later, the yard is drawn again; the server
    /// closes the empty casino; and the doors' LED counts an 86'd time down on Gambler's screen. LabPort +17 (as the
    /// other casino labs).
    /// </summary>
    public class CasinoNetTests
    {
        static readonly ushort Port = LabPort.At(17);

        static IEnumerator Until(Func<bool> c, float s, string what) => NetHandshakeTests.Until(c, s, what);

        sealed class LabTable : CasinoTable
        {
            public override string Id => "lab";
            public override bool BettingOpen() => true;
            public override bool InRange(IPlayer p) => true;
            public override bool Legal(string kind) => true;
        }

        static int PidOf(SessionPeer srv, string name)
        {
            foreach (var kv in srv.Roster.Players)
                if (kv.Value.Name == name)
                    return kv.Key;
            return 0;
        }

        static CasinoArea AreaOf(SessionPeer p) => ((LobbyMode)p.Session.Mode!).Area;

        static IEnumerator Wait(double s)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < s)
                yield return null;
        }

        [UnityTest]
        public IEnumerator AreaNet()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return Until(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var yc = DeadlineLabTests.Join(Port, "Yardie", kids);
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int yid = 0, gid = 0;
                yield return Until(() =>
                {
                    yid = PidOf(srv, "Yardie");
                    gid = PidOf(srv, "Gambler");
                    return yid != 0 && gid != 0 && gs.PlayersByPeer.ContainsKey(yid) && gs.PlayersByPeer.ContainsKey(gid)
                        && yc.Session.Mode is LobbyMode && gc.Session.Mode is LobbyMode
                        && gc.Session.PlayersByPeer.ContainsKey(yid) && yc.Session.PlayersByPeer.ContainsKey(gid);
                }, 30, "both clients in the yard with each other's bodies");
                var ga = AreaOf(gc);
                var ya = AreaOf(yc);
                m["yard_at_start"] = ga.Casino == null && ya.Casino == null && !ga.YardHidden;
                var far = new Vec3(12f, 1.0f, 22f);

                // Gambler goes down through the doors (what the client's click runs on the server).
                y.Respawn(gs.PlayersByPeer[gid], CasinoArea.DoorSpot());
                yield return Wait(0.5);
                m["press_in"] = y.WorldBtns.Press(gid, CasinoArea.HandlerId, "enter");
                yield return Until(() => A.Loaded.ContainsKey(gid), 15, "Gambler's casino built and ready");
                m["gambler_faded"] = ga.Fades == 1;
                m["ready_sends"] = ga.ReadySends;
                var c = y.Casino!;
                c.AddTable(new LabTable());
                c.WalletOf(gid)!.Chips = 400;
                m["bet"] = c.TryBet(gid, "lab", "red", 25) + c.TryBet(gid, "lab", "red", 25);
                m["held"] = c.HeldAll();
                // Yardie moves in the yard while Gambler is down there: Gambler's client must not hear of it.
                y.Respawn(gs.PlayersByPeer[yid], far);
                yield return Wait(2.0);
                m["rpc_to_gambler"] = A.PeerOk(gid);
                m["rpc_to_yardie"] = A.PeerOk(yid);
                m["snap_zones"] = y.PeerZone(gid) + "," + y.PeerZone(yid);
                var gy = gc.Session.PlayersByPeer[yid];
                var yg = yc.Session.PlayersByPeer[gid];
                int gyEid = ((IEntity)gy).Eid, ygEid = ((IEntity)yg).Eid;
                m["gambler_has_casino"] = ga.Casino != null && ga.Loads == 1 && ga.ReadyOk;
                m["gambler_load_ms"] = Math.Round(ga.LoadMs, 1);
                m["gambler_fade_lifted"] = ga.FadeAlpha == 0.0;
                m["gambler_yard_hidden"] = ga.YardHidden;
                m["gambler_no_yard_updates"] = Vec3.Distance(gy.Position, far) > 3.0f && !ga.Shown(gyEid);
                m["yardie_no_casino"] = ya.Casino == null && ya.Loads == 0 && ya.Fades == 0 && !ya.YardHidden;
                m["yardie_no_casino_updates"] = !L.Inside(yg.Position) && !ya.Shown(ygEid);
                m["yardie_sees_yardie_move"] = Vec3.Distance(yc.Session.PlayersByPeer[yid].Position, far) < 2.0f;

                // 86'd: the doors' LED counts it down on Gambler's screen, and the handle is dark there.
                Store.Banned[gid] = 30.0;
                A.SendBan(gid);
                yield return Until(() => ga.MyBan > 0.0, 5, "the ban reaches Gambler");
                var led = ga.LedTextFor("door");
                m["ban_led"] = led?.Text;
                m["ban_unlit"] = !ga.ButtonLit("enter") && ya.ButtonLit("enter") && ya.LedTextFor("door")?.Text == "OPEN";
                Store.Banned.Remove(gid);

                // Back up the push bar: the copy leaves at once, memory UNLOAD_GRACE s later; the yard is drawn again.
                A.IdleFree = 1.0;
                A.IdleMax = 2.0;
                var copy = ga.Casino!;
                y.Area.GoOut(gs.PlayersByPeer[gid]);
                yield return Until(() => ga.Casino == null, 5, "Gambler's copy off the screen");
                m["left_at_once"] = !copy.Root.gameObject.activeSelf && copy.ClientLeaves == 1 && ga.Unloads == 1;
                yield return Wait(CasinoArea.UnloadGrace + 0.5);
                m["copy_freed"] = copy.Root == null;
                m["gambler_yard_back"] = !ga.YardHidden && ga.Shown(gyEid) && ga.FadeAlpha < 1.0;
                yield return Until(() => y.Casino == null, 10, "the server closes the empty casino");
                m["refund"] = c.ChipsOf(gid);
                m["server_closed"] = A.Zones.Count == 0 && A.Loaded.Count == 0;

                bool ok = (bool)m["yard_at_start"]! && (string)m["press_in"]! == "" && (bool)m["gambler_faded"]! && (string)m["bet"]! == ""
                    && (long)m["held"]! == 50 && (bool)m["rpc_to_gambler"]! && !(bool)m["rpc_to_yardie"]! && (string)m["snap_zones"]! == "casino,yard"
                    && (bool)m["gambler_has_casino"]! && (bool)m["gambler_fade_lifted"]! && (bool)m["gambler_yard_hidden"]! && (bool)m["gambler_no_yard_updates"]!
                    && (bool)m["yardie_no_casino"]! && (bool)m["yardie_no_casino_updates"]! && (bool)m["yardie_sees_yardie_move"]!
                    && m["ban_led"] as string == "86'D  30" && (bool)m["ban_unlit"]! && (bool)m["left_at_once"]! && (bool)m["copy_freed"]!
                    && (bool)m["gambler_yard_back"]! && (long)m["refund"]! == 400 && (bool)m["server_closed"]!;
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB casino_area_net " + GdJson.Stringify(d) + "   (Godot: press_in \"\", bet \"\", held 50, rpc_to_gambler, not rpc_to_yardie, "
                    + "snap_zones [casino, yard], gambler_has_casino, gambler_no_yard_updates, yardie_no_casino, yardie_no_casino_updates, yardie_sees_yardie_move, ok)");
                Assert.IsTrue(ok, "casino_area_net: " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }

        /// <summary>casino_buttons, the client's half (casino_lab.gd:2072-2196 hover pick + enter-to-play, through a real
        /// client): Gambler at blackjack seat 2 aims at the console from his head. Outside a game the PLAY zone picks
        /// (one prompt) and the server hears it; a click asks to enter; in, only my place's buttons pick (seat 3's
        /// don't); clicks on the keypad dip at once and press on the server (15 typed, mirrored to the LED, no double dip
        /// from the echo); a flash shows on my LED; a refused enter clunks with the reason; walking away lets go (the
        /// server hears it); the server taking me out tells me. Yardie's client gets none of it.</summary>
        [UnityTest]
        public IEnumerator ButtonsClient()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return Until(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var yc = DeadlineLabTests.Join(Port, "Yardie", kids);
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int yid = 0, gid = 0;
                yield return Until(() =>
                {
                    yid = PidOf(srv, "Yardie");
                    gid = PidOf(srv, "Gambler");
                    return yid != 0 && gid != 0 && gs.PlayersByPeer.ContainsKey(gid) && gc.Session.Mode is LobbyMode && yc.Session.Mode is LobbyMode
                        && gc.Session.PlayersByPeer.ContainsKey(gid);
                }, 30, "both clients in the yard");
                var gb = gs.PlayersByPeer[gid];
                y.Respawn(gb, CasinoArea.DoorSpot());
                yield return Wait(0.3);
                A.GoIn(gb);
                yield return Until(() => A.Loaded.ContainsKey(gid) && AreaOf(gc).Casino != null, 15, "Gambler's casino built and ready");
                var c = y.Casino!;
                c.WalletOf(gid)!.Chips = 1000;
                c.Blackjack.T.Rng = new SmuckoDome.Core.Rng.GodotRng(7);
                c.Blackjack.T.Shoe = BlackjackRules.NewShoe(c.Blackjack.T.Rng);
                y.Respawn(gb, BjSeats.SeatPos(2) + Vec3.UnitY);
                var gcas = AreaOf(gc).Casino!;
                var B = gcas.Btn;
                B.LabDrive = true;
                int outs = 0;
                B.OnOut = () => outs++;
                var me = gc.Session.PlayersByPeer[gid];
                yield return Until(() => Vec3.Distance(me.Position, BjSeats.SeatPos(2) + Vec3.UnitY) < 0.3f, 5, "Gambler's client sees him at seat 2");
                Vec3 Eye() => me.Position + new Vec3(0, (float)CasinoButtons.Eye, 0);
                void Aim(string key, bool click = false, bool use = false, bool holding = false)
                {
                    var at = B.PosOf(key);
                    B.LocalTick(me, Eye(), at - Eye(), click, use, holding);
                }
                void Idle(string key) => Aim(key);

                // 4 m from seat 2's buttons: its PLAY zone is in pick reach (5 m) but the place is out of enter reach: nothing
                var outw = BjSeats.SeatPos(2) - L.At(BjSeats.Bj);
                outw.Y = 0;
                outw = Vec3.Normalize(outw);
                var farAt = BjSeats.SeatPos(2) + Vec3.UnitY;
                for (float t = 0f; t < 6f && c.Btn.PlaceDist("blackjack|s2", farAt) < 4.0; t += 0.05f)
                    farAt = BjSeats.SeatPos(2) + Vec3.UnitY + outw * t;
                y.Respawn(gb, farAt);
                yield return Until(() => Vec3.Distance(me.Position, farAt) < 0.3f, 5, "Gambler 4 m back");
                Idle("blackjack|s2.k5");
                m["hover_4m"] = B.Hover;
                m["place_dist_4m"] = Math.Round(c.Btn.PlaceDist("blackjack|s2", farAt), 2);
                y.Respawn(gb, BjSeats.SeatPos(2) + Vec3.UnitY);
                yield return Until(() => Vec3.Distance(me.Position, BjSeats.SeatPos(2) + Vec3.UnitY) < 0.3f, 5, "back at seat 2");
                // outside a game: the PLAY zone picks; one prompt; the server hears what I aim at
                Aim("blackjack|s2.k5");
                m["zones_built"] = B.PlayZones.Count;
                m["hover_out"] = B.Hover;
                m["card_out"] = B.HoverCard(false)?.Chip;
                yield return Until(() => c.Btn.Hovering(gid), 5, "the server hears the hover");
                m["server_hover"] = true;
                Aim("blackjack|s2.k5", use: true, holding: true);   // ({use} with a mug in hand is the mug's)
                m["use_holding_asks"] = B.EnterAsks;
                Idle("blackjack|s2.k5");
                Aim("blackjack|s2.k5", click: true);
                m["enter_asks"] = B.EnterAsks;
                yield return Until(() => B.At != null, 5, "the server put me in");
                m["at"] = B.At!.Value.Tid + "|" + B.At.Value.Place;
                m["server_in"] = c.Btn.InOf(gid)?.Place;
                // in a game: only my place's buttons
                Idle("blackjack|s2.k5");
                m["hover_in"] = B.Hover;
                m["card_in"] = B.HoverCard(false)?.Name + " / " + B.HoverCard(false)?.Chip;
                Idle("blackjack|s3.k5");
                m["hover_other_place"] = B.Hover;
                // the keypad: clear, 1, 5 (each click dips once: the server's echo doesn't dip it again)
                int a0 = B.Anims;
                foreach (var k in new[] { "blackjack|s2.kC", "blackjack|s2.k1", "blackjack|s2.k5" })
                {
                    Idle(k);
                    Aim(k, click: true);
                    yield return Wait(0.15);
                }
                yield return Until(() => c.Blackjack.Kps[2].K.Value(gid) == 15 && gcas.Blackjack.Kps[2].LedText == "15", 5, "15 typed, on my LED");
                yield return Wait(0.3);
                m["typed"] = c.Blackjack.Kps[2].K.Value(gid);
                m["led"] = gcas.Blackjack.Kps[2].LedText;
                m["dips"] = B.Anims - a0;
                m["client_presses"] = B.ClientPresses;
                m["last_press"] = B.LastPress?.Bid;
                c.Blackjack.Kps[2].Flash(gid, "NOT ENOUGH CHIPS");
                yield return Until(() => gcas.Blackjack.Kps[2].LedText == "NOT ENOUGH CHIPS", 5, "the flash on my LED");
                m["flash"] = gcas.Blackjack.Kps[2].LedText;
                // walking away lets go; the server hears it
                y.Respawn(gb, BjSeats.SeatPos(2) + new Vec3(0, 1, 7f));
                yield return Until(() => Vec3.Distance(me.Position, BjSeats.SeatPos(2) + new Vec3(0, 1, 7f)) < 0.5f, 5, "Gambler's client sees him walk off");
                Idle("blackjack|s2.k5");
                m["walked_off_at"] = B.At == null;
                m["walk_outs"] = outs;
                yield return Until(() => c.Btn.InOf(gid) == null, 5, "the server lets go of me");
                m["server_out"] = true;
                // a refused enter: asked from 7 m off (a client's enter takes the nearest free place in reach: none)
                B.AskEnter("@blackjack|s2");
                yield return Until(() => B.LastNope != null, 5, "the refusal");
                m["nope"] = B.LastNope!.Why;
                // back in, then the server takes me out (UNSTUCK, a teleport): it tells me
                y.Respawn(gb, BjSeats.SeatPos(2) + Vec3.UnitY);
                yield return Until(() => Vec3.Distance(me.Position, BjSeats.SeatPos(2) + Vec3.UnitY) < 0.3f, 5, "back at seat 2");
                Idle("blackjack|s2.k5");
                yield return Wait(0.5);
                Aim("blackjack|s2.k5", click: true);
                yield return Until(() => B.At != null, 5, "in again");
                c.Btn.Drop(gid, true);
                yield return Until(() => B.At == null, 5, "told I'm out");
                m["server_took_out"] = B.Outs == 1 && outs == 2;
                m["yardie_none"] = AreaOf(yc).Casino == null;

                bool ok = (int)m["zones_built"]! == 6 && (string)m["hover_out"]! == "@blackjack|s2" && (string)m["hover_4m"]! == "" && m["card_out"] as string == "[LMB] Play  BLACKJACK"
                    && (int)m["use_holding_asks"]! == 0 && (int)m["enter_asks"]! == 1 && (string)m["at"]! == "blackjack|s2" && m["server_in"] as string == "s2"
                    && (string)m["hover_in"]! == "blackjack|s2.k5" && (string)m["card_in"]! == "KEY 5 / [LMB] press" && (string)m["hover_other_place"]! == ""
                    && (long)m["typed"]! == 15 && (string)m["led"]! == "15" && (int)m["dips"]! == 3 && (int)m["client_presses"]! == 3 && m["last_press"] as string == "s2.k5"
                    && (string)m["flash"]! == "NOT ENOUGH CHIPS" && (string)m["nope"]! == "range" && (bool)m["walked_off_at"]! && (int)m["walk_outs"]! == 1
                    && (bool)m["server_took_out"]! && (bool)m["yardie_none"]!;
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB casino_buttons_client " + GdJson.Stringify(d) + "   (Godot casino_buttons: hover pick, enter-to-play, only my place's buttons, keypad typed_15 15, "
                    + "refused range; buttons.gd client half)");
                Assert.IsTrue(ok, "casino_buttons_client: " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }
    }
}
