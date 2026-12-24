using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Blackjack;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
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
    public partial class CasinoNetTests
    {
        static readonly ushort Port = LabPort.At(17);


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
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var yc = DeadlineLabTests.Join(Port, "Yardie", kids);
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int yid = 0, gid = 0;
                yield return srv.UntilTicks(() =>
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
                yield return srv.WaitTicks(0.5);
                m["press_in"] = y.WorldBtns.Press(gid, CasinoArea.HandlerId, "enter");
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(gid), 15, "Gambler's casino built and ready");
                m["gambler_faded"] = ga.Fades == 1;
                m["ready_sends"] = ga.ReadySends;
                var c = y.Casino!;
                c.AddTable(new LabTable());
                c.WalletOf(gid)!.Chips = 400;
                m["bet"] = c.TryBet(gid, "lab", "red", 25) + c.TryBet(gid, "lab", "red", 25);
                m["held"] = c.HeldAll();
                // Yardie moves in the yard while Gambler is down there: Gambler's client must not hear of it.
                y.Respawn(gs.PlayersByPeer[yid], far);
                yield return srv.WaitTicks(2.0);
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
                yield return srv.UntilTicks(() => ga.MyBan > 0.0, 5, "the ban reaches Gambler");
                var led = ga.LedTextFor("door");
                m["ban_led"] = led?.Text;
                m["ban_unlit"] = !ga.ButtonLit("enter") && ya.ButtonLit("enter") && ya.LedTextFor("door")?.Text == "OPEN";
                Store.Banned.Remove(gid);

                // Back up the push bar: the copy leaves at once, memory UNLOAD_GRACE s later; the yard is drawn again.
                A.IdleFree = 1.0;
                A.IdleMax = 2.0;
                var copy = ga.Casino!;
                y.Area.GoOut(gs.PlayersByPeer[gid]);
                yield return srv.UntilTicks(() => ga.Casino == null, 5, "Gambler's copy off the screen");
                m["left_at_once"] = !copy.Root.gameObject.activeSelf && copy.ClientLeaves == 1 && ga.Unloads == 1;
                yield return srv.WaitTicks(CasinoArea.UnloadGrace + 0.5);
                m["copy_freed"] = copy.Root == null;
                m["gambler_yard_back"] = !ga.YardHidden && ga.Shown(gyEid) && ga.FadeAlpha < 1.0;
                yield return srv.UntilTicks(() => y.Casino == null, 10, "the server closes the empty casino");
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
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var yc = DeadlineLabTests.Join(Port, "Yardie", kids);
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int yid = 0, gid = 0;
                yield return srv.UntilTicks(() =>
                {
                    yid = PidOf(srv, "Yardie");
                    gid = PidOf(srv, "Gambler");
                    return yid != 0 && gid != 0 && gs.PlayersByPeer.ContainsKey(gid) && gc.Session.Mode is LobbyMode && yc.Session.Mode is LobbyMode
                        && gc.Session.PlayersByPeer.ContainsKey(gid);
                }, 30, "both clients in the yard");
                var gb = gs.PlayersByPeer[gid];
                y.Respawn(gb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(gb);
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(gid) && AreaOf(gc).Casino != null, 15, "Gambler's casino built and ready");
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
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, BjSeats.SeatPos(2) + Vec3.UnitY) < 0.3f, 5, "Gambler's client sees him at seat 2");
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
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, farAt) < 0.3f, 5, "Gambler 4 m back");
                Idle("blackjack|s2.k5");
                m["hover_4m"] = B.Hover;
                m["place_dist_4m"] = Math.Round(c.Btn.PlaceDist("blackjack|s2", farAt), 2);
                y.Respawn(gb, BjSeats.SeatPos(2) + Vec3.UnitY);
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, BjSeats.SeatPos(2) + Vec3.UnitY) < 0.3f, 5, "back at seat 2");
                // outside a game: the PLAY zone picks; one prompt; the server hears what I aim at
                Aim("blackjack|s2.k5");
                m["zones_built"] = B.PlayZones.Count;
                m["places"] = c.Btn.Places.Count;   // (a PLAY zone per place of every table built: blackjack 6, poker 6, slots 4 ...)
                m["hover_out"] = B.Hover;
                m["card_out"] = B.HoverCard(false)?.Chip;
                yield return srv.UntilTicks(() => c.Btn.Hovering(gid), 5, "the server hears the hover");
                m["server_hover"] = true;
                Aim("blackjack|s2.k5", use: true, holding: true);   // ({use} with a mug in hand is the mug's)
                m["use_holding_asks"] = B.EnterAsks;
                Idle("blackjack|s2.k5");
                Aim("blackjack|s2.k5", click: true);
                m["enter_asks"] = B.EnterAsks;
                yield return srv.UntilTicks(() => B.At != null, 5, "the server put me in");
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
                    yield return srv.WaitTicks(0.15);
                }
                yield return srv.UntilTicks(() => c.Blackjack.Kps[2].K.Value(gid) == 15 && gcas.Blackjack.Kps[2].LedText == "15", 5, "15 typed, on my LED");
                yield return srv.WaitTicks(0.3);
                m["typed"] = c.Blackjack.Kps[2].K.Value(gid);
                m["led"] = gcas.Blackjack.Kps[2].LedText;
                m["dips"] = B.Anims - a0;
                m["client_presses"] = B.ClientPresses;
                m["last_press"] = B.LastPress?.Bid;
                c.Blackjack.Kps[2].Flash(gid, "NOT ENOUGH CHIPS");
                yield return srv.UntilTicks(() => gcas.Blackjack.Kps[2].LedText == "NOT ENOUGH CHIPS", 5, "the flash on my LED");
                m["flash"] = gcas.Blackjack.Kps[2].LedText;
                // walking away lets go; the server hears it. 5.1 m from the place's buttons: past the client's AWAY (4.6 m) but
                // inside the server's AWAY_SERVER (5.6 m), so it is my client that lets go (at 7 m the server's own drop could
                // land first under load and count as a second "out")
                var offW = BjSeats.SeatPos(2) - L.At(BjSeats.Bj);
                offW.Y = 0;
                offW = Vec3.Normalize(offW);
                var off = BjSeats.SeatPos(2) + Vec3.UnitY;
                for (float t = 0f; t < 8f && c.Btn.PlaceDist("blackjack|s2", off) < 5.1; t += 0.05f)
                    off = BjSeats.SeatPos(2) + Vec3.UnitY + offW * t;
                m["walk_off_dist"] = Math.Round(c.Btn.PlaceDist("blackjack|s2", off), 2);
                y.Respawn(gb, off);
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, off) < 0.5f, 5, "Gambler's client sees him walk off");
                Idle("blackjack|s2.k5");
                m["walked_off_at"] = B.At == null;
                m["walk_outs"] = outs;
                m["walk_server_outs"] = B.Outs;   // (my client let go; the server didn't take me out)
                yield return srv.UntilTicks(() => c.Btn.InOf(gid) == null, 5, "the server lets go of me");
                m["server_out"] = true;
                // a refused enter: asked from 5.1 m off (a client's enter takes the nearest free place in reach: none)
                B.AskEnter("@blackjack|s2");
                yield return srv.UntilTicks(() => B.LastNope != null, 5, "the refusal");
                m["nope"] = B.LastNope!.Why;
                // back in, then the server takes me out (UNSTUCK, a teleport): it tells me
                y.Respawn(gb, BjSeats.SeatPos(2) + Vec3.UnitY);
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, BjSeats.SeatPos(2) + Vec3.UnitY) < 0.3f, 5, "back at seat 2");
                Idle("blackjack|s2.k5");
                yield return srv.WaitTicks(0.5);
                Aim("blackjack|s2.k5", click: true);
                yield return srv.UntilTicks(() => B.At != null, 5, "in again");
                c.Btn.Drop(gid, true);
                yield return srv.UntilTicks(() => B.At == null, 5, "told I'm out");
                m["server_took_out"] = B.Outs == 1 && outs == 2;
                m["yardie_none"] = AreaOf(yc).Casino == null;

                bool ok = (int)m["zones_built"]! == (int)m["places"]! && (int)m["places"]! >= 12 && (string)m["hover_out"]! == "@blackjack|s2" && (string)m["hover_4m"]! == "" && m["card_out"] as string == "[LMB] Play  BLACKJACK"
                    && (int)m["use_holding_asks"]! == 0 && (int)m["enter_asks"]! == 1 && (string)m["at"]! == "blackjack|s2" && m["server_in"] as string == "s2"
                    && (string)m["hover_in"]! == "blackjack|s2.k5" && (string)m["card_in"]! == "KEY 5 / [LMB] press" && (string)m["hover_other_place"]! == ""
                    && (long)m["typed"]! == 15 && (string)m["led"]! == "15" && (int)m["dips"]! == 3 && (int)m["client_presses"]! == 3 && m["last_press"] as string == "s2.k5"
                    && (string)m["flash"]! == "NOT ENOUGH CHIPS" && (string)m["nope"]! == "range" && (bool)m["walked_off_at"]! && (int)m["walk_outs"]! == 1 && (int)m["walk_server_outs"]! == 0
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

        sealed class BatchTable : CasinoTable
        {
            readonly string _id;
            readonly double _batch;
            readonly bool _own, _quiet;
            public BatchTable(string id, double batch, bool own, bool quiet) { _id = id; _batch = batch; _own = own; _quiet = quiet; }
            public override string Id => _id;
            public override double FxBatch => _batch;
            public override bool OwnFx => _own;
            public override bool QuietPush => _quiet;
        }

        /// <summary>casino_quiet / the results path (P4-CAS-19; casino.gd:557-616, 780-842) through a real client: a win, a
        /// loss and a push reach Gambler as his own (a loss and a push only he sees: the host's copy plays the win only);
        /// Yardie up in the yard gets none. A batched table shows one result for two bets after its FxBatch; an OwnFx
        /// table and a QuietPush push show nothing. A result pops just above the button Gambler pressed last. Pops: his
        /// own GRANDMA over his head, a word to everyone down here; LAST CALL! when the yard's vote counts down. A second
        /// callout inside CALLOUT_GAP is dropped; the board's line is in Core Store.</summary>
        [UnityTest]
        public IEnumerator Results()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            Store.Hot = "";
            Store.HotUntil = 0.0;
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var yc = DeadlineLabTests.Join(Port, "Yardie", kids);
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int yid = 0, gid = 0;
                yield return srv.UntilTicks(() =>
                {
                    yid = PidOf(srv, "Yardie");
                    gid = PidOf(srv, "Gambler");
                    return yid != 0 && gid != 0 && gs.PlayersByPeer.ContainsKey(gid) && gc.Session.Mode is LobbyMode && yc.Session.Mode is LobbyMode;
                }, 30, "both clients in the yard");
                var gb = gs.PlayersByPeer[gid];
                y.Respawn(gb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(gb);
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(gid) && AreaOf(gc).Casino != null, 15, "Gambler's casino built and ready");
                var c = y.Casino!;
                var gcas = AreaOf(gc).Casino!;
                var host = c;   // (the host's view is the server's own casino)
                foreach (var t in new[] { new BatchTable("batch", 1.0, false, false), new BatchTable("own", 0.0, true, false), new BatchTable("quiet", 0.0, false, true) })
                    c.AddTable(t);

                // a win, a loss, a push: Gambler's own; the host's copy sees the win only; Yardie nothing
                int h0 = host.FxLog.Count;
                c.ResultFx("lab", gid, 25, 75);
                yield return srv.UntilTicks(() => gcas.ResultsSeen >= 1, 5, "the win");
                m["win"] = gcas.LastResult != null && gcas.LastResult.Pay == 75 && gcas.FxLog.Count == 1 && gcas.FxLog[0].Kind == WinFx.Kind.Win && gcas.FxLog[0].Mine
                    && gcas.FxLog[0].Text == "+50" && !gcas.FxLog[0].Big;
                c.ResultFx("lab", gid, 50, 0);
                yield return srv.UntilTicks(() => gcas.ResultsSeen >= 2, 5, "the loss");
                c.ResultFx("lab", gid, 25, 25);
                yield return srv.UntilTicks(() => gcas.ResultsSeen >= 3, 5, "the push");
                c.ResultFx("lab", gid, 200, 750);   // (BIG: 500+ net)
                yield return srv.UntilTicks(() => gcas.ResultsSeen >= 4, 5, "the big win");
                c.ResultFx("lab", gid, 10, 60);     // (BIG: 5x the stake)
                yield return srv.UntilTicks(() => gcas.ResultsSeen >= 5, 5, "the 5x win");
                c.ResultFx("lab", gid, 100, 590);   // (not big: 490 net, under 5x)
                yield return srv.UntilTicks(() => gcas.ResultsSeen >= 6, 5, "a plain win");
                m["kinds"] = string.Join(",", gcas.FxLog.ConvertAll(f => f.Kind + " " + f.Text + (f.Big ? " BIG" : "")));
                yield return srv.WaitTicks(0.3);
                var hk = host.FxLog.GetRange(h0, host.FxLog.Count - h0);
                m["host_sees"] = string.Join(",", hk.ConvertAll(f => f.Kind + " " + f.Text + (f.Mine ? " mine" : "")));
                m["yardie_none"] = AreaOf(yc).Casino == null;

                // batched: two bets 0.3 s apart are one result, after the table's 1 s; own fx / a quiet push: nothing
                int n0 = gcas.ResultsSeen;
                c.ResultFx("batch", gid, 10, 0);
                yield return srv.WaitTicks(0.6);
                c.ResultFx("batch", gid, 10, 0);
                yield return srv.WaitTicks(0.3);
                m["batch_waits"] = gcas.ResultsSeen == n0;
                yield return srv.WaitTicks(0.35);
                m["batch_on_time"] = gcas.ResultsSeen > n0;   // (1 s from the FIRST bet, not the last)
                yield return srv.UntilTicks(() => gcas.ResultsSeen > n0, 5, "the batched result");
                m["batch_one"] = gcas.LastResult!.Tid == "batch" && gcas.LastResult.Stake == 20;
                c.ResultFx("own", gid, 10, 30);
                c.ResultFx("quiet", gid, 10, 10);
                yield return srv.WaitTicks(0.3);
                c.ResultFx("quiet", gid, 10, 30);   // (a quiet table's win still shows)
                yield return srv.UntilTicks(() => gcas.ResultsSeen > n0 + 1, 5, "the quiet table's win");
                yield return srv.WaitTicks(0.4);
                m["own_and_quiet_push_hidden"] = gcas.ResultsSeen == n0 + 2 && gcas.LastResult.Tid == "quiet" && gcas.LastResult.Pay == 30;

                // where it pops: just above the button I pressed last at that table
                y.Respawn(gb, BjSeats.SeatPos(2) + Vec3.UnitY);
                yield return srv.WaitTicks(0.5);
                m["enter"] = c.Btn.Enter(gid, "blackjack", "s2");
                c.Btn.LabResetRate(gid);
                m["press"] = c.Btn.Press(gid, "blackjack", "s2.k5");
                yield return srv.UntilTicks(() => gcas.Btn.LastBy.ContainsKey(gid), 5, "the press echo");
                c.ResultFx("blackjack", gid, 10, 30);
                int f0 = gcas.FxLog.Count;
                yield return srv.UntilTicks(() => gcas.FxLog.Count > f0, 5, "the blackjack win");
                var want = gcas.Btn.PosOf("blackjack|s2.k5") + Vec3.UnitY * 0.55f;
                m["pos_err"] = Math.Round(Vec3.Distance(gcas.FxLog[gcas.FxLog.Count - 1].Pos, want), 3);
                m["fx_pos_head"] = Vec3.Distance(c.FxPos("nowhere", gid), gb.Position + Vec3.UnitY * 1.9f) < 0.01f;

                // pops: his own over his head; one to everyone down here
                c.PopHead(gid, "THE COUNTESS", Casino.PopPink, 1.1);
                c.Pop(-1, L.At(new Vec3(CasinoRoom.BarX, 3, 3)), "CHEERS");
                yield return srv.UntilTicks(() => gcas.PopsSeen.Count >= 2, 5, "the pops");
                m["pops_gambler"] = string.Join(",", gcas.PopsSeen.ConvertAll(p => p.Text));
                m["grandma_over_head"] = Vec3.Distance(gcas.PopsSeen[0].At, gb.Position + Vec3.UnitY * 2.1f) < 0.05f;
                m["host_pops"] = string.Join(",", host.PopsSeen.ConvertAll(p => p.Text));
                m["words"] = gcas.FxLog.FindAll(f => f.Kind == WinFx.Kind.Word).Count;

                // LAST CALL!: everyone votes, the countdown starts; then the votes go (no match)
                int p0 = gcas.PopsSeen.Count;
                foreach (var pid in new[] { 1, yid, gid })
                    y.Cast(pid, "bridge");
                yield return srv.UntilTicks(() => gcas.PopsSeen.Count >= p0 + 2, 5, "LAST CALL!");
                y.Vote.Votes.Clear();
                m["last_call"] = string.Join(",", gcas.PopsSeen.GetRange(p0, gcas.PopsSeen.Count - p0).ConvertAll(p => p.Text));
                yield return srv.WaitTicks(0.5);
                m["still_yard"] = gs.ModeId == "lobby";

                // callouts: one, a second inside the gap dropped; the line kept in Core Store
                c.Callout("BIG WIN AT BLACKJACK");
                c.Callout("ANOTHER");
                m["callout"] = c.Hot + " / " + c.Callouts + " / " + Store.Hot + " / " + c.BoardDirty;
                // Welcome on a wallet that has never played: PLAY A MATCH FIRST, then Grandma's pity stack (whatever earlier
                // labs left in Gambler's wallet file)
                var gw = c.WalletOf(gid)!;
                gw.Chips = 0;
                gw.Earned = 0;
                gw.ChipsDay = "";
                gw.PityT = 0;
                int ps0 = c.PopsSent.Count;
                c.Welcome(gid);
                m["welcome_pops"] = string.Join(",", c.PopsSent.GetRange(ps0, c.PopsSent.Count - ps0).ConvertAll(p => p.Text));

                bool ok = (bool)m["win"]! && (string)m["kinds"]! == "Win +50,Lose -50,Push PUSH,Win +550 BIG,Win +50 BIG,Win +490" && (string)m["host_sees"]! == "Win +50,Win +550,Win +50,Win +490"
                    && (string)m["welcome_pops"]! == "PLAY A MATCH FIRST,THE COUNTESS"
                    && (bool)m["yardie_none"]! && (bool)m["batch_waits"]! && (bool)m["batch_on_time"]! && (bool)m["batch_one"]! && (bool)m["own_and_quiet_push_hidden"]!
                    && (string)m["enter"]! == "" && (string)m["press"]! == "" && (double)m["pos_err"]! < 0.01 && (bool)m["fx_pos_head"]!
                    && (string)m["pops_gambler"]! == "THE COUNTESS,CHEERS" && (bool)m["grandma_over_head"]! && (string)m["host_pops"]! == "CHEERS" && (int)m["words"]! == 2
                    && (string)m["last_call"]! == "LAST CALL!,LAST CALL!" && (bool)m["still_yard"]!
                    && (string)m["callout"]! == "BIG WIN AT BLACKJACK / 1 / BIG WIN AT BLACKJACK / True";
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB casino_results " + GdJson.Stringify(d) + "   (Godot: a win for everyone in the room, a loss / push only yours; fx_pos = last button + 0.55; "
                    + "pops by word; LAST CALL! at the bar and on each head; one callout per 10 s)");
                Assert.IsTrue(ok, "casino_results: " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
                Store.Hot = "";
                Store.HotUntil = 0.0;
            }
        }

        /// <summary>casino_camera / casino_leave (P4-CAS-23; casino.gd:1466-1700, blackjack.gd:715-726) through a real client
        /// with a camera rig: Gambler enters blackjack seat 2 and presses a key: the camera stands at his eyes over the
        /// console (2.75 m out, 2 m up), turned once to the felt, his body off his own screen, and "SPACE: LEAVE" on his
        /// console's LED (the other seats' LEDs keep their limits). {jump} leaves: the orbit camera back, out on the server,
        /// the hint gone; the table keeps its camera to itself until he enters again. A teleport (> 1.5 m), UNSTUCK
        /// (CasinoLetGoMsg) and the server taking him out each let go too.</summary>
        [UnityTest]
        public IEnumerator Camera()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            GameObject? rigGo = null;
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int gid = 0;
                yield return srv.UntilTicks(() => (gid = PidOf(srv, "Gambler")) != 0 && gs.PlayersByPeer.ContainsKey(gid) && gc.Session.Mode is LobbyMode
                    && gc.Session.PlayersByPeer.ContainsKey(gid), 30, "Gambler in the yard");
                var rig = SmuckoDome.Game.Camera.CameraRig.Create(gc.Session, null);
                rigGo = rig.gameObject;
                gc.Session.RigImpl = rig;
                var gb = gs.PlayersByPeer[gid];
                y.Respawn(gb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(gb);
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(gid) && AreaOf(gc).Casino != null, 15, "Gambler's casino built and ready");
                var c = y.Casino!;
                var gcas = AreaOf(gc).Casino!;
                var B = gcas.Btn;
                B.LabDrive = true;
                var me = gc.Session.PlayersByPeer[gid];
                var seat = BjSeats.SeatPos(2) + Vec3.UnitY;
                Vec3 Eye() => me.Position + new Vec3(0, (float)CasinoButtons.Eye, 0);
                void Aim(string key, bool click = false) => B.LocalTick(me, Eye(), B.PosOf(key) - Eye(), click, false, false);
                IEnumerator EnterAndPress()
                {
                    yield return srv.WaitTicks(0.5);   // (clicks on a PLAY zone: one ask per 0.4 s)
                    Aim("blackjack|s2.k5");
                    Aim("blackjack|s2.k5", click: true);
                    yield return srv.UntilTicks(() => B.At != null, 5, "in s2");
                    Aim("blackjack|s2.k5");
                    c.Btn.LabResetRate(gid);
                    Aim("blackjack|s2.k5", click: true);
                    yield return srv.WaitTicks(0.3);
                }
                y.Respawn(gb, seat);
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, seat) < 0.3f, 5, "at seat 2");
                gcas.CamTick(false);
                m["no_cam_before"] = gcas.CamBy == "";
                yield return EnterAndPress();
                gcas.CamTick(false);
                yield return null;   // (the rig's frame)
                var bj = L.At(BjSeats.Bj);
                double ang = BjSeats.Ang(2);
                var outw = new Vec3((float)Math.Cos(ang), 0, (float)Math.Sin(ang));
                var wantPos = bj + outw * 2.75f + new Vec3(0, 2, 0);
                var wantFw = Vec3.Normalize(bj + outw + new Vec3(0, (float)BjSeats.Top, 0) - wantPos);
                m["cam_by"] = gcas.CamBy;
                m["cam_pos_err"] = Math.Round(Vec3.Distance(rig.CamPosition, wantPos), 3);
                m["cam_aim_err"] = Math.Round(Vec3.Distance(Vec3.Normalize(rig.Aim()), wantFw), 3);
                m["look"] = rig.OverrideLook;
                m["self_hidden"] = gcas.SelfHidden && (rig.Cam.cullingMask & (1 << Casino.SelfLayer)) == 0;
                var kps = gcas.Blackjack.Kps;
                m["led_hint"] = kps[2].LimShown;
                m["other_led"] = kps[3].LimShown;
                // {jump}: leave
                gcas.CamTick(true);
                yield return null;
                m["jump_left"] = gcas.CamBy == "" && rig.Override == null && B.At == null && !gcas.SelfHidden && (rig.Cam.cullingMask & (1 << Casino.SelfLayer)) != 0
                    && kps[2].LimShown == kps[2].LimText;
                yield return srv.UntilTicks(() => c.Btn.InOf(gid) == null, 5, "the server hears I left");
                gcas.CamTick(false);
                m["left_table_stays_off"] = gcas.CamBy == "";
                // in again: the camera is wanted again
                yield return EnterAndPress();
                gcas.CamTick(false);
                m["back_in"] = gcas.CamBy == "blackjack";
                // a teleport lets go
                int l0 = gcas.Leaves;
                var near = seat + new Vec3(0, 0, 2.2f);
                y.Respawn(gb, near);
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, near) < 0.3f, 5, "moved 2.2 m");
                gcas.CamTick(false);
                m["teleport_left"] = gcas.Leaves == l0 + 1 && gcas.CamBy == "";
                // UNSTUCK (the server's let go) lets go
                y.Respawn(gb, seat);
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, seat) < 0.3f, 5, "back at seat 2");
                gcas.CamTick(false);
                yield return EnterAndPress();
                gcas.CamTick(false);
                int l1 = gcas.Leaves;
                c.LetGo(gid);
                yield return srv.UntilTicks(() => gcas.LetGosSeen > 0, 5, "the let go");
                m["letgo_left"] = gcas.Leaves == l1 + 1 && gcas.CamBy == "" && B.At == null;
                // the server taking me out lets go
                yield return EnterAndPress();
                gcas.CamTick(false);
                int l2 = gcas.Leaves;
                c.Btn.Drop(gid, true);
                yield return srv.UntilTicks(() => B.At == null, 5, "told I'm out");
                m["out_left"] = gcas.Leaves == l2 + 1 && gcas.CamBy == "";
                // up the push bar from a machine: the copy goes, and with it the machine camera and the self-hide
                yield return EnterAndPress();
                gcas.CamTick(false);
                m["cam_before_upstairs"] = gcas.CamBy == "blackjack" && rig.Override != null;
                A.GoOut(gb);
                yield return srv.UntilTicks(() => AreaOf(gc).Casino == null, 5, "Gambler's copy gone");
                m["upstairs_released"] = rig.Override == null && !gcas.SelfHidden && (rig.Cam.cullingMask & (1 << Casino.SelfLayer)) != 0;

                bool ok = (bool)m["no_cam_before"]! && (string)m["cam_by"]! == "blackjack" && (double)m["cam_pos_err"]! < 0.01 && (double)m["cam_aim_err"]! < 0.01
                    && (bool)m["look"]! && (bool)m["self_hidden"]! && ((string)m["led_hint"]!).EndsWith(": LEAVE", StringComparison.Ordinal) && (string)m["other_led"]! == "BET 10-250"
                    && (bool)m["jump_left"]! && (bool)m["left_table_stays_off"]! && (bool)m["back_in"]! && (bool)m["teleport_left"]! && (bool)m["letgo_left"]! && (bool)m["out_left"]! && (bool)m["cam_before_upstairs"]! && (bool)m["upstairs_released"]!;
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB casino_camera " + GdJson.Stringify(d) + "   (Godot casino_camera / casino_leave: the console camera per table, LEAVE / UNSTUCK release it; "
                    + "the hint on the LED, owner 2026-12-11)");
                Assert.IsTrue(ok, "casino_camera: " + GdJson.Stringify(d));
            }
            finally
            {
                if (rigGo != null)
                    UnityEngine.Object.Destroy(rigGo);
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }

        /// <summary>casino_ui / casino_hints (P4-CAS-24; casino.gd:1113-1132, 1207-1243, 1716-1815, help.gd, wallet_hud.gd)
        /// through real clients: the High Rollers board (a callout on top, the night's rows, a client that builds the casino
        /// later gets it at once), the Tab card (the table here, else the casino's), the prompt line (nothing while I aim at
        /// a machine button; a seat's "{use} stand up"), the wallet card's chips down here, the indoor look (the sun off on
        /// my machine only, back on the way up), and the wallet card itself (counting, pops, a win's flash).</summary>
        [UnityTest]
        public IEnumerator Hud()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            Store.Hot = "";
            Store.HotUntil = 0.0;
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            GameObject? sun = null;
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var yc = DeadlineLabTests.Join(Port, "Yardie", kids);
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int yid = 0, gid = 0;
                yield return srv.UntilTicks(() =>
                {
                    yid = PidOf(srv, "Yardie");
                    gid = PidOf(srv, "Gambler");
                    return yid != 0 && gid != 0 && gs.PlayersByPeer.ContainsKey(gid) && gs.PlayersByPeer.ContainsKey(yid) && gc.Session.Mode is LobbyMode && yc.Session.Mode is LobbyMode;
                }, 30, "both clients in the yard");
                sun = new GameObject("LabSun");
                var sl = sun.AddComponent<Light>();
                sl.type = LightType.Directional;
                var gb = gs.PlayersByPeer[gid];
                y.Respawn(gb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(gb);
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(gid) && AreaOf(gc).Casino != null, 15, "Gambler's casino built and ready");
                var c = y.Casino!;
                var gcas = AreaOf(gc).Casino!;
                yield return srv.UntilTicks(() => gcas.BoardText != "", 5, "the board");
                m["board_empty"] = gcas.BoardText.StartsWith("HIGH ROLLERS\ntonight", StringComparison.Ordinal) && gcas.BoardText.Contains("Nobody yet");
                c.Callout("JACKPOT ON THE SLOTS");
                yield return srv.UntilTicks(() => gcas.BoardText.StartsWith("JUST NOW", StringComparison.Ordinal), 2, "the callout on the board at once");
                m["board_hot"] = gcas.BoardText.StartsWith("JUST NOW\nJACKPOT ON THE SLOTS\n\nHIGH ROLLERS", StringComparison.Ordinal);
                c.Night.Rows["k1"] = new NightRow { Name = "Gambler", Stack = 1500, Played = true };
                yield return srv.UntilTicks(() => gcas.BoardText.Contains("1. Gambler  1,500"), 5, "the night's rows");
                m["board_rows"] = true;
                int sends = c.BoardSends;
                yield return srv.WaitTicks(3.5);
                m["board_unchanged_not_sent"] = c.BoardSends == sends;
                // Yardie builds the casino later: the board comes with the tables
                var yb = gs.PlayersByPeer[yid];
                y.Respawn(yb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(yb);
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(yid) && AreaOf(yc).Casino != null, 15, "Yardie's casino");
                yield return srv.UntilTicks(() => AreaOf(yc).Casino!.BoardText != "", 5, "Yardie's board");
                m["joiner_board"] = AreaOf(yc).Casino!.BoardText == gcas.BoardText;

                // the Tab card: at blackjack seat 2, then by the stairs
                var seat = BjSeats.SeatPos(2) + Vec3.UnitY;
                var me = gc.Session.PlayersByPeer[gid];
                y.Respawn(gb, seat);
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, seat) < 0.3f, 5, "at seat 2");
                m["tab_seat"] = gcas.TabCard()?.Id;
                m["tab_lobby"] = ((LobbyMode)gc.Session.Mode!).TabCard()?.Id;
                var arrive = L.At(Casino.ArriveRoom);
                y.Respawn(gb, arrive);
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, arrive) < 0.3f, 5, "by the stairs");
                m["tab_stairs"] = gcas.TabCard()?.Id + " / " + gcas.TabCard()?.Title;
                // the prompt line: aiming at a button: nothing; seated: stand up
                y.Respawn(gb, seat);
                yield return srv.UntilTicks(() => Vec3.Distance(me.Position, seat) < 0.3f, 5, "back at seat 2");
                gcas.Btn.LabDrive = true;
                var eye = me.Position + new Vec3(0, (float)CasinoButtons.Eye, 0);
                gcas.Btn.LocalTick(me, eye, gcas.Btn.PosOf("blackjack|s2.k5") - eye, false, false, false);
                m["prompt_hover"] = gcas.Prompt(me);
                gcas.Btn.LocalTick(me, eye, new Vec3(0, 1, 0), false, false, false);
                m["prompt_free"] = gcas.Prompt(me);
                c.Sit(gb, "blackjack", 2, seat, System.Numerics.Quaternion.Identity);
                yield return srv.UntilTicks(() => gcas.Me.SeatTid == "blackjack", 5, "seated");
                m["prompt_seated"] = gcas.Prompt(me);
                c.Stand(gb);
                // the wallet card's casino half; the indoor look
                yield return srv.UntilTicks(() => gcas.HudChips == c.ChipsOf(gid), 5, "my chips on the card");
                m["hud"] = gcas.HudInside && gcas.EnvOn && !sl.enabled;
                A.GoOut(gb);
                yield return srv.UntilTicks(() => AreaOf(gc).Casino == null, 5, "up the stairs");
                m["env_back"] = sl.enabled && !gcas.EnvOn && !gcas.HudInside;
                A.GoOut(yb);
                yield return srv.UntilTicks(() => AreaOf(yc).Casino == null, 5, "Yardie up");
                m["sun_on"] = sl.enabled;

                // the wallet card (wallet_hud.gd): first value shown at once; a change pops and counts; a win flashes
                var wc = new SmuckoDome.Game.UI.WalletCard { Coins = 100 };
                wc.Tick(1.0 / 60.0);
                double first = wc.Shown["coins"];
                wc.Coins = 350;
                wc.Tick(1.0 / 60.0);
                double mid = wc.Shown["coins"];
                for (int i = 0; i < 60; i++)
                    wc.Tick(1.0 / 60.0);
                wc.Casino = true;
                wc.Chips = 40;
                wc.Tick(1.0 / 60.0);
                wc.Result(600, true);
                m["card"] = first + " " + (mid > 100 && mid < 350) + " " + wc.Shown["coins"] + " " + string.Join(",", wc.ShownPops) + " " + string.Join(",", wc.Rows()) + " " + wc.Flash + " " + wc.FlashBig;

                bool ok = (bool)m["board_empty"]! && (bool)m["board_hot"]! && (bool)m["board_rows"]! && (bool)m["board_unchanged_not_sent"]! && (bool)m["joiner_board"]!
                    && m["tab_seat"] as string == "casino:blackjack" && m["tab_lobby"] as string == "casino:blackjack" && ((string)m["tab_stairs"]!).StartsWith("casino:roulette / ", StringComparison.Ordinal) /* (the roulette consoles are within 4.5 m of the foot of the stairs, as in Godot) */
                    && (string)m["prompt_hover"]! == "=" && (string)m["prompt_free"]! == "" && (string)m["prompt_seated"]! == "={use} stand up"
                    && (bool)m["hud"]! && (bool)m["env_back"]! && (bool)m["sun_on"]! && (string)m["card"]! == "100 True 350 +250 coins,chips 3.2 True";
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB casino_hud " + GdJson.Stringify(d) + "   (Godot casino_ui / casino_hints: the board by the server every 3 s and on a callout, "
                    + "the Tab card per table, no floating how-to text, the wallet card)");
                Assert.IsTrue(ok, "casino_hud: " + GdJson.Stringify(d));
            }
            finally
            {
                if (sun != null)
                    UnityEngine.Object.Destroy(sun);
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
                Store.Hot = "";
                Store.HotUntil = 0.0;
            }
        }

        /// <summary>casino_spectacle / casino_smoke (P4-CAS-25; win_fx.gd, stage.gd, vision.gd, casino.gd:838-892) with real
        /// clients: a win plays three lamps and confetti at the table and frees itself (a big win: the fanfare and coins),
        /// a loss a red pulse (a trombone past 100); the karaoke stage (SING!, the voice boost, the spotlight for everyone,
        /// the tomato pies, off again on the way down); --casino-smoke moves a --bot client round the tables on lab chips
        /// (its real wallet untouched) pressing use; drunk vision stays inside its clamps.</summary>
        [UnityTest]
        public IEnumerator Fx()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            Store.Keys.Clear();   // (static: pids repeat between labs, and a pid with a real wallet key never gets lab chips)
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int gid = 0;
                yield return srv.UntilTicks(() => (gid = PidOf(srv, "Gambler")) != 0 && gs.PlayersByPeer.ContainsKey(gid) && gc.Session.Mode is LobbyMode, 30, "Gambler in the yard");
                var gb = gs.PlayersByPeer[gid];
                y.Respawn(gb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(gb);
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(gid) && AreaOf(gc).Casino != null, 15, "Gambler's casino");
                var c = y.Casino!;
                var gcas = AreaOf(gc).Casino!;
                int Count(string ev) => SmoothTally(ev);

                // a win: 3 lamps + confetti at the table, freed after 2.2 s; a big win: the fanfare and coins; a loss: a red pulse
                int w0 = Count("slot_win"), b0 = Count("slot_bigwin"), co0 = Count("slot_coins"), t0 = Count("trombone");
                c.ResultFx("lab", gid, 25, 75);
                yield return srv.UntilTicks(() => gcas.Root.Find("WinFx") != null, 5, "the win's lamps");
                var fx = gcas.Root.Find("WinFx");
                m["win_lamps"] = fx.GetComponentsInChildren<Light>().Length;
                m["win_confetti"] = fx.GetComponentsInChildren<ParticleSystem>().Length;
                yield return srv.WaitTicks(2.5);
                m["win_freed"] = gcas.Root.Find("WinFx") == null;
                c.ResultFx("lab", gid, 100, 700);
                yield return srv.UntilTicks(() => gcas.Root.Find("WinFx") != null, 5, "the big win");
                m["big_confetti"] = gcas.Root.Find("WinFx").GetComponentsInChildren<ParticleSystem>(true).Length;
                c.ResultFx("lab", gid, 150, 0);
                yield return srv.UntilTicks(() => gcas.Root.Find("LoseFx") != null, 5, "the loss");
                m["lose_light"] = gcas.Root.Find("LoseFx").GetComponent<Light>() != null;
                yield return srv.WaitTicks(2.7);
                m["lose_freed"] = gcas.Root.Find("LoseFx") == null;
                // (the host's copy plays the wins too: 2 of each per win; the loss only on Gambler's)
                m["sounds"] = (Count("slot_win") - w0) + " " + (Count("slot_bigwin") - b0) + " " + (Count("slot_coins") - co0) + " " + (Count("trombone") - t0);
                yield return srv.WaitTicks(3.0);

                // the karaoke stage
                var stageAt = L.At(CasinoRoom.Stage + new Vec3(0, 1.3f, 0));
                y.Respawn(gb, stageAt);
                yield return srv.UntilTicks(() => c.Stage.Singers.ContainsKey(gid), 5, "on stage");
                yield return srv.UntilTicks(() => gcas.Stage.On, 5, "the spotlight on");
                yield return srv.WaitTicks(0.3);
                m["stage"] = c.Stage.Boost.Get(gid, -1.0) + " " + c.Stage.Songs + " " + gcas.PopsSeen.Exists(p => p.Text == "SING!");
                int pies = 0;
                foreach (var kv in gs.Entities)
                    if (kv.Value.Kind == "prop" && kv.Value.Meta.TryGetValue("zone", out var z) && z as string == "casino" && kv.Value.Meta.Get("toy", "") as string != "die")   // (the craps dice are casino props too)
                        pies++;
                m["pies"] = pies;
                y.Respawn(gb, BjSeats.SeatPos(2) + Vec3.UnitY);
                yield return srv.UntilTicks(() => !gcas.Stage.On, 5, "the spotlight off");
                m["stage_off"] = c.Stage.Boost.Get(gid, -1.0) == 0.0 && c.Stage.Singers.Count == 0;

                // --casino-smoke: a --bot client on lab chips, moved round, pressing use
                Casino.Smoke = true;
                srv.Roster.AllowBots = true;
                var bn = SmuckoDome.Net.NetNode.Client("cl_SmokeBot", allowMultiple: true);
                SessionPeer.RegisterAll(bn.Facade);
                var br = new Roster(bn.Facade) { LocalName = "SmokeBot", LocalBot = true };
                br.StartClient();
                bn.Facade.Ready += br.SendRegister;
                var bc = new SessionPeer(bn, br, new ModeRegistry());
                kids.Add(bc);
                bc.Node.StartClient("127.0.0.1", Port);
                int bid = 0;
                yield return srv.UntilTicks(() => (bid = PidOf(srv, "SmokeBot")) != 0 && gs.PlayersByPeer.ContainsKey(bid) && gs.Wallets.Wallets.ContainsKey(bid), 30, "the smoke bot");
                long realChips = gs.Wallets.Wallets[bid].W.Chips;
                var bb = gs.PlayersByPeer[bid];
                y.Respawn(bb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(bb);
                var lw = c.WalletOf(bid)!;
                lw.Chips = 50;
                int moves0 = c.SmokeMoves;
                yield return srv.WaitTicks(5.0);
                m["smoke"] = (c.SmokeMoves > moves0) + " " + (c.SmokeUses > 0) + " " + (lw.Chips >= 200 ? "topped" : lw.Chips.ToString()) + " " + (lw != gs.Wallets.Wallets[bid].W) + " " + (gs.Wallets.Wallets[bid].W.Chips == realChips)
                    + " " + CasinoRoom.InCasino(bb.Position);   // (in the casino: its spots include LILITH'S lounge, the port's own room)
                Casino.Smoke = false;

                // drunk vision: wasted, the clamps; reduced; off; the nap; and fed through the casino on the client
                var v = new Vision();
                double maxRoll = 0, maxFov = 0, maxGhost = 0;
                for (int i = 0; i < 6000; i++)
                {
                    v.Step(1.0 / 60.0, 100.0, false);
                    maxRoll = Math.Max(maxRoll, Math.Abs(v.Roll));
                    maxFov = Math.Max(maxFov, Math.Abs(v.Fov));
                    maxGhost = Math.Max(maxGhost, v.Ghost);
                }
                m["vision_clamps"] = (maxRoll <= 4.0 * Math.PI / 180.0 + 1e-9) + " " + (maxRoll > 0.5 * Math.PI / 180.0) + " " + (maxFov <= 3.0) + " " + (maxGhost <= 0.012) + " " + Math.Round(v.Tint, 2) + " " + Math.Round(v.Vignette, 2);
                v.Setting = "reduced";
                v.Step(1.0 / 60.0, 100.0, false);
                m["vision_reduced"] = v.Roll == 0.0 && v.Ghost == 0.0 && v.Tint > 0.0;
                v.Setting = "off";
                v.Step(1.0 / 60.0, 100.0, false);
                m["vision_off"] = !v.Drawn && v.Tint == 0.0;
                var nap = new Vision();
                for (int i = 0; i < 300; i++)
                    nap.Step(1.0 / 60.0, 0.0, true);
                m["vision_nap"] = nap.Drawn && nap.Black > 0.99;
                gcas.MyBuzz = 80.0;
                yield return srv.WaitTicks(1.0);
                m["vision_fed"] = gcas.Vision.Drawn && gcas.Vision.Smooth > 50.0;

                bool ok = (int)m["win_lamps"]! == 3 && (int)m["win_confetti"]! == 1 && (bool)m["win_freed"]! && (int)m["big_confetti"]! == 2 && (bool)m["lose_light"]! && (bool)m["lose_freed"]!
                    && (string)m["sounds"]! == "2 2 2 1" && (string)m["stage"]! == "30 1 True" && (int)m["pies"]! == 3 && (bool)m["stage_off"]!
                    && (string)m["smoke"]! == "True True topped True True True" && (string)m["vision_clamps"]! == "True True True True 0.7 0.7"
                    && (bool)m["vision_reduced"]! && (bool)m["vision_off"]! && (bool)m["vision_nap"]! && (bool)m["vision_fed"]!;
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB casino_fx " + GdJson.Stringify(d) + "   (Godot win_fx.gd: 3 lamps, 60 / 160+120 confetti, 2.2 / 3.6 s; stage.gd BOOST 30, PIES 3; "
                    + "vision.gd MAX_ROLL 4, MAX_GHOST 0.012, MAX_FOV 3)");
                Assert.IsTrue(ok, "casino_fx: " + GdJson.Stringify(d));
            }
            finally
            {
                Casino.Smoke = false;
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }

        /// <summary>casino_cards (P4-CAS-36; blackjack.gd:86-114, 509-712, cards.gd) through real clients: Gambler bets at
        /// seat 2 and plays a hand by the server's button path. On his client the cards lie where card_xf puts them (Grandma's
        /// hole card face down while he plays), his LED says YOUR TURN and his total, only his legal buttons are lit;
        /// at the pay-out the hole card has turned over, the totals say WIN / PUSH / LOSE and so does his LED; Yardie,
        /// who builds the casino mid-hand, gets the same cards laid out at once (no animation); the next hand sweeps the
        /// cards into the discard rack.</summary>
        [UnityTest]
        public IEnumerator Felt()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            Store.Keys.Clear();
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var yc = DeadlineLabTests.Join(Port, "Yardie", kids);
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int yid = 0, gid = 0;
                yield return srv.UntilTicks(() =>
                {
                    yid = PidOf(srv, "Yardie");
                    gid = PidOf(srv, "Gambler");
                    return yid != 0 && gid != 0 && gs.PlayersByPeer.ContainsKey(gid) && gs.PlayersByPeer.ContainsKey(yid) && gc.Session.Mode is LobbyMode && yc.Session.Mode is LobbyMode;
                }, 30, "both clients in the yard");
                var gb = gs.PlayersByPeer[gid];
                y.Respawn(gb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(gb);
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(gid) && AreaOf(gc).Casino != null, 15, "Gambler's casino");
                var c = y.Casino!;
                var gcas = AreaOf(gc).Casino!;
                var T = c.Blackjack.T;
                T.Rng = new SmuckoDome.Core.Rng.GodotRng(7);
                T.Shoe = BlackjackRules.NewShoe(T.Rng);
                c.WalletOf(gid)!.Chips = 1000;
                y.Respawn(gb, BjSeats.SeatPos(2) + Vec3.UnitY);
                yield return srv.WaitTicks(0.5);
                string Bp(string bid)
                {
                    c.Btn.LabResetRate(gid);
                    return c.Btn.Use(gid, "blackjack", bid);
                }
                m["bet"] = Bp("s2.kC") + Bp("s2.k2") + Bp("s2.k0") + Bp("s2.play");
                // (every seated player has bet: the deal starts at once, blackjack.gd:160; BET IN 20 only flashes by)
                yield return srv.UntilTicks(() => T.Phase == "play" && gcas.Blackjack.Shown?.Ph == "play", 10, "the deal");
                yield return srv.WaitTicks(2.0);   // (the deal animates: 4 cards, 0.2 s apart, 0.32 s each)
                var gbj = gcas.Blackjack;
                var keys = new List<string>(gbj.Cards.Keys);
                keys.Sort(string.CompareOrdinal);
                m["cards"] = string.Join(",", keys);
                double err = 0;
                bool busy = false;
                foreach (var kv in gbj.Cards)
                {
                    var want = kv.Key.StartsWith("d", StringComparison.Ordinal)
                        ? BlackjackTable.CardPose(BjSeats.Seats, int.Parse(kv.Key.Substring(1)), gbj.Shown!.Dealer.Count)
                        : BlackjackTable.CardPose(2, int.Parse(kv.Key.Substring(3)), gbj.Shown!.Seats[2].Cards.Count);
                    err = Math.Max(err, (kv.Value.transform.position - want.position).magnitude + Quaternion.Angle(kv.Value.transform.rotation, want.rotation) / 1000f);
                    busy |= kv.Value.Busy || kv.Value.Hidden;
                }
                m["card_pose_err"] = Math.Round(err, 4);
                // blackjack.gd card_xf, independently: a hand of two is centred on its spot, STEP apart; Grandma's on hers, STEP_D
                // apart; every card's top toward Grandma (a seat's toward the table's middle, hers toward -Z)
                {
                    var s0 = gbj.Cards["s2_0"].transform.position.ToGd();
                    var s1 = gbj.Cards["s2_1"].transform.position.ToGd();
                    var d0 = gbj.Cards["d0"].transform.position.ToGd();
                    var d1 = gbj.Cards["d1"].transform.position.ToGd();
                    var spot = BjSeats.Spot(2) + new Vec3(0, 0.0035f, 0);
                    var dealer = L.At(BjSeats.Bj + new Vec3(0, (float)BjSeats.Top, -0.68f)) + new Vec3(0, 0.0035f, 0);
                    var toMid = L.At(BjSeats.Bj) - BjSeats.Spot(2);
                    toMid.Y = 0;
                    var fwS = gbj.Cards["s2_0"].transform.forward.ToGd();
                    var fwD = gbj.Cards["d0"].transform.forward.ToGd();
                    m["hand_geometry"] = Vec3.Distance((s0 + s1) * 0.5f, spot) < 0.001f && Math.Abs(Vec3.Distance(s0, s1) - 0.115) < 0.001
                        && Vec3.Distance((d0 + d1) * 0.5f, dealer) < 0.001f && Math.Abs(Vec3.Distance(d0, d1) - 0.17) < 0.001
                        && Vec3.Dot(Vec3.Normalize(fwS), Vec3.Normalize(toMid)) > 0.999f && Vec3.Dot(fwD, new Vec3(0, 0, -1)) > 0.999f;
                }
                m["landed"] = !busy;
                m["hole_down"] = gbj.Cards.TryGetValue("d1", out var hole) && hole.Face == -1;
                var row = gbj.Shown!.Seats[2];
                m["led_turn"] = gbj.Kps[2].Status == "YOUR TURN " + BlackjackRules.Points(row.Cards);
                m["lit"] = gbj.ButtonLit("s2.stand") + " " + gbj.ButtonLit("s2.play") + " " + gbj.ButtonLit("s3.hit") + " " + gbj.ButtonLit("s2.k5");
                m["total_mine"] = gbj.Totals[2].Text == BlackjackRules.Describe(row.Cards) || gbj.Totals[2].Text == "BLACKJACK!";
                // Yardie builds the casino mid-hand: the cards are laid out at once
                var yb = gs.PlayersByPeer[yid];
                y.Respawn(yb, CasinoArea.DoorSpot());
                yield return srv.WaitTicks(0.3);
                A.GoIn(yb);
                yield return srv.UntilTicks(() => A.Loaded.ContainsKey(yid) && AreaOf(yc).Casino?.Blackjack.Shown?.Ph == "play", 15, "Yardie's casino mid-hand");
                var ybj = AreaOf(yc).Casino!.Blackjack;
                bool laid = ybj.Cards.Count == gbj.Cards.Count;
                foreach (var kv in ybj.Cards)
                    laid &= !kv.Value.Busy && !kv.Value.Hidden;
                m["joiner_laid_out"] = laid;
                m["joiner_led"] = ybj.Kps[2].Status == "GAMBLER";
                // stand: Grandma plays, the pay-out
                m["stand"] = Bp("s2.stand");
                yield return srv.UntilTicks(() => gbj.Shown?.Ph == "show", 15, "the pay-out");
                yield return srv.WaitTicks(2.5);
                m["hole_turned"] = gbj.Cards.TryGetValue("d1", out var h2) && h2.Face >= 0 && h2.Face == gbj.Shown!.Dealer[1];
                string tot = gbj.Totals[2].Text;
                m["total_show"] = tot.EndsWith("  WIN", StringComparison.Ordinal) || tot.EndsWith("  PUSH", StringComparison.Ordinal) || tot.EndsWith("  LOSE", StringComparison.Ordinal);
                string led = gbj.Kps[2].Status;
                m["led_show"] = led.StartsWith("WIN +", StringComparison.Ordinal) || led == "PUSH" || led == "LOSE";
                m["grandma_total"] = gbj.Totals[BjSeats.Seats].Text.StartsWith("Countess: ", StringComparison.Ordinal) && !gbj.Totals[BjSeats.Seats].Text.Contains("?");
                // the next hand: the cards go into the discard rack
                yield return srv.UntilTicks(() => gbj.Shown?.Ph == "bets", 20, "the next hand");
                yield return srv.WaitTicks(1.5);
                m["swept"] = gbj.Cards.Count == 0 && gcas.Root.GetComponentsInChildren<Card>().Length == 0;
                m["card_sounds"] = Card.Sounds > 0;

                bool ok = (string)m["bet"]! == "" && (string)m["cards"]! == "d0,d1,s2_0,s2_1"
                    && (double)m["card_pose_err"]! < 0.001 && (bool)m["hand_geometry"]! && (bool)m["landed"]! && (bool)m["hole_down"]! && (bool)m["led_turn"]! && (string)m["lit"]! == "True False False True"
                    && (bool)m["total_mine"]! && (bool)m["joiner_laid_out"]! && (bool)m["joiner_led"]! && (string)m["stand"]! == "" && (bool)m["hole_turned"]!
                    && (bool)m["total_show"]! && (bool)m["led_show"]! && (bool)m["grandma_total"]! && (bool)m["swept"]! && (bool)m["card_sounds"]!;
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB casino_cards " + GdJson.Stringify(d) + "   (Godot casino_cards: card_xf placement, the hole card face down, totals on the felt, "
                    + "the LEDs per place, button_lit; a mid-hand joiner laid out)");
                Assert.IsTrue(ok, "casino_cards: " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }

        static int SmoothTally(string ev) => SmuckoDome.Game.Audio.AudioSystem.Tally.TryGetValue(ev, out var n) ? n : 0;
    }
}
