using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.UI;
using SmuckoDome.Modes.TowerWars;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-TW-25 / 26 / 35 (section 7 item #10, the HUD half): Line Tower Wars' HUD on a real client after the pick. The
    /// view (LtwRules.View over the client model) shows your yard (YOU 20 lives, your gold, the YARDS board with every
    /// yard, BUILD · SEND with your race's five gadgets); the nine panels mount through ModePanels and paint; a build slot
    /// arms placing (and again cancels); the research tab flips the page; a send reaches the server and costs your gold;
    /// a selected gadget's card sells only on the second press (SELL?), and the server takes it away. LabPort +13.
    /// </summary>
    public class TwHudTests
    {
        static int PidOf(SessionPeer srv, string name)
        {
            foreach (var kv in srv.Roster.Players)
                if (kv.Value.Name == name)
                    return kv.Key;
            return 0;
        }

        static GdDict<string, object?> D(object? o) => (GdDict<string, object?>)o!;
        static IList L(object? o) => (IList)o!;

        static int SlotOf(LtwMode c, int a)
        {
            var items = L(D(c.UiView!["card"])["items"]);
            for (int i = 0; i < items.Count; i++)
                if (items[i] is GdDict<string, object?> it && (long)it["a"]! == a)
                    return i;
            return -1;
        }

        static int TSlotOf(TltwMode c, int a)
        {
            var items = L(D(c.UiView!["card"])["items"]);
            for (int i = 0; i < items.Count; i++)
                if (items[i] is GdDict<string, object?> it && (long)it["a"]! == a)
                    return i;
            return -1;
        }

        /// <summary>Section 7 item #11 (the HUD half): Team LTW's HUD on a real client: both teams' flamingo bars, the
        /// YARDS board (team head rows, then the yards), BUILD · SEND, your name on the portrait; the HOA page and an HOA
        /// purchase reaching the server (the card's A_HOA 64: the server's ids now match Godot's); a tower built and sold
        /// on the second press. LabPort +14.</summary>
        [UnityTest]
        public IEnumerator TltwHud()
        {
            var kids = new List<SessionPeer>();
            var d = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(14), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("tltw");
                yield return srv.UntilTicks(() => gs.Mode is TltwMode, 10, "the tltw mode");
                var m = (TltwMode)gs.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(14), "Mayor", kids);
                int cid = 0;
                yield return srv.UntilTicks(() => (cid = PidOf(srv, "Mayor")) != 0 && gs.PlayersByPeer.ContainsKey(cid) && cl.Session.Mode is TltwMode, 30, "the client in a lot");
                var c = (TltwMode)cl.Session.Mode!;
                Assert.IsNotNull(c.TwUi, "the client's window has the HUD");
                c.Pick(1);
                m.SrvPick(1, 0);
                yield return srv.UntilTicks(() => !m.M!.Picking, 25, "the pick over");
                var s = TltwRules.SlotOfPid(m.M!, cid)!;
                yield return srv.UntilTicks(() => c.Cs.HasMe && c.Cs.MeL == s.L && c.TextsSeen > 0 && c.UiView != null, 10, "my state, the names, the view");
                var v = c.UiView!;
                Assert.AreEqual(2, L(v["lives"]).Count, "both teams' flamingo bars");
                StringAssert.EndsWith(" flamingos", (string)D(L(v["lives"])[0])["text"]!);
                var rows = L(D(v["board"])["rows"]);
                Assert.AreEqual(true, D(rows[0])["head"], "the board starts with a team's head row");
                Assert.AreEqual("BUILD  ·  SEND", (string)D(v["card"])["title"]!);
                d["port"] = D(v["port"])["title"];
                d["rows"] = (long)rows.Count;
                // the HOA page, and a purchase
                int hp = TSlotOf(c, TwHud.A_PAGE + 1);
                Assert.GreaterOrEqual(hp, 0, "the HOA tab");
                c.TwUi!.Press(hp);
                yield return srv.UntilTicks(() => (string)D(c.UiView!["card"])["title"]! == "HOA BOARD", 2, "the HOA board");
                s.Gold += 2000;
                yield return srv.UntilTicks(() => c.Cs.MeGold >= 2000, 5, "the gold on the client");
                int hoa = -1;
                var items = L(D(c.UiView!["card"])["items"]);
                for (int i = 0; i < items.Count; i++)
                    if (items[i] is GdDict<string, object?> it && (long)it["a"]! >= TltwIds.AHoa && (long)it["a"]! < TltwIds.AHoa + 4 && (long)it["state"]! == 0)
                    {
                        hoa = i;
                        break;
                    }
                Assert.GreaterOrEqual(hoa, 0, "an HOA purchase you can afford");
                d["hoa_a"] = ((GdDict<string, object?>)items[hoa]!)["a"];
                double g0 = s.Gold;
                int team = s.L / TltwGrid.MaxLanes;
                long f0 = m.M.HoaFund[team][0] + m.M.HoaFund[team][1] + m.M.HoaFund[team][2];
                c.TwUi.Press(hoa);
                if (c.TwUi.Armed == hoa)
                    c.TwUi.Press(hoa);   // (a confirm slot)
                yield return srv.UntilTicks(() => s.Gold < g0, 5, "the HOA purchase paid on the server");
                d["hoa_cost"] = g0 - s.Gold;
                Assert.Greater(m.M.HoaFund[team][0] + m.M.HoaFund[team][1] + m.M.HoaFund[team][2], f0, "it went into the team's HOA fund (not a research order)");
                c.TwUi.Press(TSlotOf(c, TwHud.A_PAGE));
                // a tower: built, selected, sold on the second press
                int key = s.L * TltwGrid.N + 8 * TltwGrid.Cols + 3;
                c.Req(TltwMode.ABuild + 0, key);
                yield return srv.UntilTicks(() => c.UiOcc.Has(key) && c.UiOcc[key][5] == 0, 10, "the tower built, on the client");
                c.UiSel = key;
                c.CmdLocal(-1);
                yield return srv.UntilTicks(() => TSlotOf(c, TwHud.A_SELL) >= 0, 2, "the tower's card");
                d["tower_title"] = D(c.UiView!["card"])["title"];
                int sell = TSlotOf(c, TwHud.A_SELL);
                c.TwUi.Press(sell);
                Assert.AreEqual(sell, c.TwUi.Armed, "SELL? first");
                c.TwUi.Press(sell);
                yield return srv.UntilTicks(() => !c.UiOcc.Has(key), 5, "sold, gone from the client");
                Assert.AreEqual(-1, c.UiSel, "the selection cleared");
                Debug.Log("PCLAB tltw_hud " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }

        /// <summary>P4-TW-28: the race pick card on real clients, both modes. While the pick runs the card is up with every
        /// race's gadgets (LTW 5 a race; TLTW's backyard set 4) and RANDOM last; focus wraps; a lock-in reaches the server
        /// and comes back as LOCKED IN with my chip on that card; a second lock is ignored; a RANDOM pick shows on the
        /// RANDOM card (its race stays hidden until the pick ends). LabPort +15.</summary>
        [UnityTest]
        public IEnumerator RaceCards()
        {
            var kids = new List<SessionPeer>();
            var d = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(15), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("ltw");
                yield return srv.UntilTicks(() => gs.Mode is LtwMode, 10, "the ltw mode");
                var m = (LtwMode)gs.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(15), "Picker", kids);
                var cl2 = DeadlineLabTests.Join(LabPort.At(15), "Gambler", kids);
                int cid = 0;
                yield return srv.UntilTicks(() => (cid = PidOf(srv, "Picker")) != 0 && cl.Session.Mode is LtwMode c0 && c0.RaceCard != null && c0.RaceCard.Shown
                    && cl2.Session.Mode is LtwMode c2 && c2.RaceCard!.Shown, 30, "the race card up on both clients");
                var c = (LtwMode)cl.Session.Mode!;
                var g2 = (LtwMode)cl2.Session.Mode!;
                var rc = c.RaceCard!;
                Assert.AreEqual(Races.N + 1, rc.Cards, "every race + RANDOM");
                Assert.AreEqual(5, rc.Towers[0].Count);
                Assert.AreEqual((string)LtwTables.Towers[LtwRules.KindFor(1, 0)]["name"]!, rc.Towers[1][0].Name);
                rc.Focus = 0;
                rc.Move(-1);
                Assert.AreEqual(Races.N, rc.Focus, "focus wraps to RANDOM");
                Assert.AreEqual("?", rc.Strip()[2].Name, "RANDOM's strip");
                rc.Move(1);
                rc.Lock(3);
                g2.RaceCard!.Lock(g2.RaceCard.Cards - 1);   // RANDOM
                yield return srv.UntilTicks(() => rc.Locked == 3 && rc.Picks.Exists(p => p.Name == "Picker" && p.Race == 3), 10, "LOCKED IN, my chip on card 3");
                Assert.AreEqual("LOCKED IN", rc.KeysLine);
                rc.Lock(1);
                Assert.AreEqual(1, rc.ChosenLog.Count, "a second lock is ignored");
                yield return srv.WaitTicks(0.5);
                Assert.IsTrue(rc.Picks.Exists(p => p.Name == "Gambler" && p.Race == Races.Random), "a RANDOM pick: its chip on RANDOM (the race stays hidden, _race_shown)");
                Assert.AreEqual(Races.Random, g2.RaceCard.Locked, "and RANDOM is what Gambler sees locked");
                d["ltw_picks"] = rc.Picks.Count;
                m.SrvPick(1, 2);
                yield return srv.UntilTicks(() => !m.M!.Picking, 25, "the pick over");
                yield return srv.UntilTicks(() => !rc.Shown, 5, "the card gone");
                Assert.AreEqual(3, m.M!.Lanes[LtwRules.LaneOfPid(m.M, cid)].Race, "the server has my race");
                Debug.Log("PCLAB tw_race_card " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
            kids.Clear();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(16), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("tltw");
                yield return srv.UntilTicks(() => gs.Mode is TltwMode, 10, "the tltw mode");
                var m = (TltwMode)gs.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(16), "Picker", kids);
                int cid = 0;
                yield return srv.UntilTicks(() => (cid = PidOf(srv, "Picker")) != 0 && cl.Session.Mode is TltwMode c0 && c0.RaceCard != null && c0.RaceCard.Shown, 30, "the TLTW race card up");
                var c = (TltwMode)cl.Session.Mode!;
                var rc = c.RaceCard!;
                Assert.AreEqual(4, rc.Towers[0].Count, "the backyard set: 4");
                StringAssert.StartsWith("Cheap blocker", rc.Towers[0][0].Tip, "TOWER_ROLE0, capitalised");
                rc.Lock(2);
                yield return srv.UntilTicks(() => rc.Locked == 2 && rc.Picks.Exists(p => p.Name == "Picker" && p.Race == 2), 10, "TLTW: LOCKED IN with my chip");
                m.SrvPick(1, 0);
                yield return srv.UntilTicks(() => !m.M!.Picking, 25, "the pick over");
                Assert.AreEqual(2, TltwRules.SlotOfPid(m.M!, cid)!.Race);
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator LtwHud()
        {
            var kids = new List<SessionPeer>();
            var d = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(13), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("ltw");
                yield return srv.UntilTicks(() => gs.Mode is LtwMode, 10, "the ltw mode");
                var m = (LtwMode)gs.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(13), "Mayor", kids);
                int cid = 0;
                yield return srv.UntilTicks(() => (cid = PidOf(srv, "Mayor")) != 0 && gs.PlayersByPeer.ContainsKey(cid) && cl.Session.Mode is LtwMode cm && cm.NLanes > 0, 30, "the client in a yard");
                var c = (LtwMode)cl.Session.Mode!;
                Assert.IsNotNull(c.TwUi, "the client's window has the HUD");
                c.Pick(2);
                m.SrvPick(1, 2);
                yield return srv.UntilTicks(() => !m.M!.Picking, 25, "the pick over");
                int li = LtwRules.LaneOfPid(m.M!, cid);
                yield return srv.UntilTicks(() => c.UiView != null && c.Cl.Count == m.NLanes && c.MyLaneUi() == li, 10, "the HUD's view");
                var v = c.UiView!;
                var lives = L(v["lives"]);
                Assert.AreEqual("YOU  20 lives", (string)D(lives[0])["text"]!);
                Assert.AreEqual("$" + c.Cl[li].Gold, (string)L(L(v["res"])[0])[1]!, "your gold");
                Assert.AreEqual(m.NLanes, L(D(v["board"])["rows"]).Count, "every yard on the board");
                Assert.AreEqual("BUILD  ·  SEND", (string)D(v["card"])["title"]!);
                Assert.GreaterOrEqual(SlotOf(c, TwHud.A_BUILD + 1), 0, "your first gadget on the card");
                int race = m.M!.Lanes[li].Race;
                var first = (GdDict<string, object?>)L(D(v["card"])["items"])[SlotOf(c, TwHud.A_BUILD + 1)]!;
                string want = (string)LtwRules.Stat(LtwRules.KindFor(race, 0), 1)["name"]!;
                StringAssert.Contains(want, (string)first["name"]!, "your race's first gadget (race " + race + ")");
                d["first_gadget"] = first["name"];
                d["title"] = D(v["card"])["title"];
                d["port"] = D(v["port"])["title"];
                // the panels mount and paint
                var mp = new ModePanels();
                mp.Mount(c);
                Assert.AreEqual(10, mp.Mounted.Count, "9 HUD panels + the race card");
                foreach (var (p, e) in mp.Mounted)
                    p.Paint?.Invoke(e);
                d["panels"] = string.Join(" ", System.Linq.Enumerable.Select(mp.Mounted, x => x.P.Id));
                mp.Unmount();
                // a build slot: placing armed (cursor mode), again: cancelled
                c.CursorMode = true;
                int b1 = SlotOf(c, TwHud.A_BUILD + 1);
                c.TwUi!.Press(b1);
                Assert.AreEqual(TwHud.A_BUILD + 1, c.TwUi.Placing, "placing the first gadget");
                c.TwUi.Press(b1);
                Assert.AreEqual(-1, c.TwUi.Placing, "pressed again: cancelled");
                // the research tab
                int rt = SlotOf(c, TwHud.A_PAGE + 1);
                Assert.GreaterOrEqual(rt, 0, "the research tab");
                c.TwUi.Press(rt);
                Assert.AreEqual(1, c.UiPage);
                yield return null;
                yield return null;
                yield return srv.UntilTicks(() => (string)D(c.UiView!["card"])["title"]! == "RESEARCH  ·  SEND", 2, "the research page");
                c.TwUi.Press(SlotOf(c, TwHud.A_PAGE));
                // a send: it reaches the server and costs gold
                m.M!.Lanes[li].Gold += 500;
                yield return srv.UntilTicks(() => c.Cl[li].Gold >= 500, 5, "the gold on the client");
                int s1 = SlotOf(c, TwHud.A_SEND);
                Assert.GreaterOrEqual(s1, 0, "the first send slot");
                double g0 = m.M.Lanes[li].Gold;
                c.TwUi.Press(s1);
                yield return srv.UntilTicks(() => m.M.Lanes[li].Gold < g0, 5, "the send paid for on the server");
                d["send_cost"] = g0 - m.M.Lanes[li].Gold;
                // build one (the request), select it, sell: the first press arms, the second sells
                int cell = 8 * LtwGrid.Cols + 5;
                c.Req(TwHud.A_BUILD + 1, cell);
                yield return srv.UntilTicks(() => c.VisKinds[li][cell] != 0 && c.VisBusy[li][cell] == 0, 10, "the gadget built");
                c.UiSel = cell;
                c.CmdLocal(-1);   // (any unknown action: just redraw)
                yield return srv.UntilTicks(() => SlotOf(c, TwHud.A_SELL) >= 0, 2, "the gadget's card");
                d["tower_title"] = D(c.UiView!["card"])["title"];
                int sell = SlotOf(c, TwHud.A_SELL);
                c.TwUi.Press(sell);
                Assert.AreEqual(sell, c.TwUi.Armed, "the first press arms it (SELL?)");
                Assert.IsTrue(m.M.Lanes[li].Towers.ContainsKey(cell), "not sold yet");
                c.TwUi.Press(sell);
                yield return srv.UntilTicks(() => !m.M.Lanes[li].Towers.ContainsKey(cell), 5, "sold on the second press");
                Assert.AreEqual(-1, c.UiSel, "the selection cleared");
                // the board key folds the board
                Assert.IsTrue(c.TwUi.BoardOpen);
                c.TwUi.BoardOpen = false;
                d["commands"] = string.Join(",", c.TwUi.Commands);
                Debug.Log("PCLAB tw_hud " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }
    }
}
