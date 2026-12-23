using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game.Space;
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
                yield return srv.UntilTicks(() => (string)D(c.UiView!["card"])["title"]! == "THE BACK ROOM", 2, "the HOA board");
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

        /// <summary>P4-TW-30 / S-RTS-01 / 02 (LTW): the RTS cursor on a real client. A build slot arms placing; a click on
        /// the gate cell is refused with Godot's why (ghost_problem) and keeps placing; a click in another yard is
        /// refused; a Shift-click builds and keeps placing; a plain click builds and stops; on the lawn a click picks your
        /// gadget, a double-click picks every one like it; RMB / Esc deselects. LabPort +17.</summary>
        [UnityTest]
        public IEnumerator LtwCursor()
        {
            var kids = new List<SessionPeer>();
            var d = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(17), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("ltw");
                yield return srv.UntilTicks(() => gs.Mode is LtwMode, 10, "the ltw mode");
                var m = (LtwMode)gs.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(17), "Mayor", kids);
                int cid = 0;
                yield return srv.UntilTicks(() => (cid = PidOf(srv, "Mayor")) != 0 && gs.PlayersByPeer.ContainsKey(cid) && cl.Session.Mode is LtwMode cm && cm.NLanes > 0, 30, "the client in a yard");
                var c = (LtwMode)cl.Session.Mode!;
                Assert.IsTrue(c.CursorMode, "LTW is a cursor mode (cursor_mode = true)");
                Assert.IsNotNull(c.Cursor, "the cursor rig");
                c.Pick(2);
                m.SrvPick(1, 2);
                yield return srv.UntilTicks(() => !m.M!.Picking, 25, "the pick over");
                int li = LtwRules.LaneOfPid(m.M!, cid);
                m.M!.Lanes[li].Gold += 500;
                yield return srv.UntilTicks(() => c.UiView != null && c.MyLaneUi() == li && c.Cl[li].Gold >= 500, 10, "the HUD's view, the gold");
                System.Numerics.Vector3 At(int lane, int cell)
                {
                    var cc = LtwGrid.CellCenter(cell);
                    return new System.Numerics.Vector3((float)(LtwSetup.LaneX(lane, c.NLanes) + cc.X), 0f, cc.Y);
                }
                var ui = c.TwUi!;
                ui.Press(SlotOf(c, TwHud.A_BUILD + 1));
                Assert.AreEqual(TwHud.A_BUILD + 1, ui.Placing, "placing the first gadget");
                ui.ClickWorld(At(li, LtwGrid.Entry), false, false);
                Assert.AreEqual("Keep the gate path clear", ui.LastGhost.Why, "the gate cell: Godot's why");
                Assert.AreEqual("Keep the gate path clear", ui.FlashText, "flashed");
                Assert.AreEqual(TwHud.A_BUILD + 1, ui.Placing, "still placing");
                Assert.AreEqual(LtwGrid.Entry, c.GhostCell, "the ghost on the gate cell");
                // the ghost: the cell outline, the see-through model, the range ring at the gadget's level-1 range, red here
                var gh = c.Ghost!;
                Assert.IsTrue(gh.OutlineOn && gh.ModelOn && gh.RingOn, "outline, model and ring");
                Assert.IsFalse(gh.IsOk, "red on the gate cell");
                int gk = c.UiCl.CardKind(li, 1);
                Assert.AreEqual((float)System.Convert.ToDouble(LtwRules.Stat(gk, 1)["rng"]), gh.RingR, 1e-4f, "the range ring's radius");
                var gc = At(li, LtwGrid.Entry);
                Assert.Less(System.Numerics.Vector3.Distance(gh.At, gc), 1e-3f, "on the cell's centre");
                d["ghost_ring"] = (double)gh.RingR;
                if (c.NLanes > 1)
                {
                    ui.ClickWorld(At((li + 1) % c.NLanes, 40), false, false);
                    Assert.AreEqual("Build in your own alley", ui.LastGhost.Why);
                }
                int c1 = 8 * LtwGrid.Cols + 5, c2 = 8 * LtwGrid.Cols + 3;
                ui.ClickWorld(At(li, c1), true, false);
                Assert.IsTrue(ui.LastGhost.Ok, "a free cell: ok (" + ui.LastGhost.Why + ")");
                Assert.AreEqual(TwHud.A_BUILD + 1, ui.Placing, "Shift: still placing");
                yield return srv.UntilTicks(() => m.M.Lanes[li].Towers.ContainsKey(c1), 5, "built on the server");
                yield return srv.UntilTicks(() => c.VisKinds[li][c1] != 0, 10, "the client sees it");
                ui.ClickWorld(At(li, c1), false, false);
                Assert.AreEqual("Something's already there", ui.LastGhost.Why);
                ui.ClickWorld(At(li, c2), false, false);
                Assert.AreEqual(-1, ui.Placing, "a plain click: placing done");
                yield return srv.UntilTicks(() => m.M.Lanes[li].Towers.ContainsKey(c2), 5, "the second built on the server");
                yield return srv.UntilTicks(() => c.VisKinds[li][c1] != 0 && c.VisKinds[li][c2] != 0 && c.VisBusy[li][c1] == 0 && c.VisBusy[li][c2] == 0, 10, "both done, on the client");
                // the tooltip (S-TIP-01): the world hover on your gadget, then the card's slots / tiers / placing ahead of it
                var tip = c.UiHover(At(li, c1), new System.Numerics.Vector3(At(li, c1).X, 30f, At(li, c1).Z), new System.Numerics.Vector3(0, -1, 0));
                Assert.IsNotNull(tip, "a gadget under the cursor has a tip");
                StringAssert.EndsWith("lv 1", tip!.Title);
                Assert.AreEqual("Click to select", tip.Hint);
                Assert.IsNull(c.UiHover(At(li, 0), new System.Numerics.Vector3(At(li, 0).X, 30f, At(li, 0).Z), new System.Numerics.Vector3(0, -1, 0)), "empty lawn: none");
                ui.HoverTip = tip;
                int fs = SlotOf(c, TwHud.A_SEND);
                ui.Focus = fs;
                Assert.AreEqual((string)D(L(D(c.UiView!["card"])["items"])[fs])["name"]!, ui.TipNow()!.Title, "a slot pressed in the last 3 s keeps its tip ahead of the world (focus)");
                ui.Focus = -1;
                var tm = ui.TipNow()!;
                Assert.IsTrue(tm.Near && tm.Hint, "the world tip: by the cursor, the hint muted");
                Assert.AreEqual("Click to select", tm.Why);
                Assert.AreEqual(tip.Title, tm.Title);
                var cardItems = L(D(c.UiView!["card"])["items"]);
                int bs = SlotOf(c, TwHud.A_BUILD + 1);
                var bi = D(cardItems[bs]);
                ui.HoverCell = bs;
                tm = ui.TipNow()!;
                Assert.AreEqual((string)bi["name"]!, tm.Title, "a hovered slot beats the world");
                Assert.AreEqual(TwHud.KeyName(bs), tm.Key);
                Assert.AreEqual(L(bi["tip"]).Count, tm.Lines.Count, "its tip lines");
                Assert.IsFalse(tm.Near, "a card tip sits above the card");
                ui.Armed = bs;
                tm = ui.TipNow()!;
                Assert.AreEqual("Press " + TwHud.KeyName(bs) + " again to sell", tm.Why);
                Assert.IsTrue(tm.Gold);
                ui.Armed = -1;
                ui.HoverCell = -1;
                var tiersV = L(D(c.UiView!["card"])["tiers"]);
                if (tiersV.Count > 0)
                {
                    ui.HoverTier = 0;
                    tm = ui.TipNow()!;
                    Assert.AreEqual("`", tm.Key, "a send tier's tip");
                    Assert.AreEqual((string)D(tiersV[0])["name"]!, tm.Title);
                    ui.HoverTier = -1;
                }
                var tipPadWas = ui.UsingPad;
                ui.UsingPad = () => true;
                ui.PadCur = bs;
                ui.HoverCell = (bs + 1) % cardItems.Count;
                tm = ui.TipNow()!;
                Assert.AreEqual((string)bi["name"]!, tm.Title, "with a controller: the D-pad slot, not the mouse's");
                Assert.AreEqual("", tm.Key, "no hotkey with a controller");
                ui.UsingPad = tipPadWas;
                ui.PadCur = -1;
                ui.HoverCell = -1;
                ui.Press(bs);
                ui.ClickWorld(At(li, c1), false, false);
                tm = ui.TipNow()!;
                Assert.IsTrue(tm.Near, "placing: the tip by the cursor");
                Assert.AreEqual("Something's already there", tm.Why, "with the ghost's why");
                ui.Cancel();
                ui.HoverTip = null;
                // the minimap: the picture (every yard twice: board strip + lawn; your gadgets; you), the hover, the click
                yield return srv.UntilTicks(() => c.UiMap != null && c.UiMap.Towers.Count >= 3, 5, "the minimap with the gadgets");
                var map = c.UiMap!;
                Assert.AreEqual(2 * c.NLanes, map.Rects.Count, "a board strip and a lawn a yard");
                Assert.IsTrue(map.Me.HasValue, "you on the map");
                var mineRect = map.Rects[2 * li + 1];
                Assert.AreEqual(new SmuckoDome.Core.Gd.Rgba(1f, 0.85f, 0.25f), mineRect.Border!.Value, "your yard's gold edge");
                var size = new Vector2(274, 146);
                var (ms, mox, moy) = map.Fit(size.x, size.y);
                var mapMid = At(li, 7 * LtwGrid.Cols + 5);
                var back = ui.MapLocalToWorld(new Vector2(mapMid.X * ms + mox, mapMid.Z * ms + moy), size)!.Value;
                Assert.AreEqual(mapMid.X, back.X, 1e-3, "minimap point -> world x");
                Assert.AreEqual(mapMid.Z, back.Z, 1e-3, "-> world z");
                var mh = ui.MapHover(mapMid.X, mapMid.Z);
                StringAssert.EndsWith("  (you)", mh!.Title, "the minimap hover on your yard");
                Assert.AreEqual("Click: look there", mh.Hint);
                var meP = c.Game.PlayersByPeer[cl.Session.Net.MyId].Position;
                ui.LookAt(meP.X + 12, meP.Z - 5);
                Assert.AreEqual(12f, c.Cursor!.Pan.X, 1e-3f, "a minimap click pans the camera there");
                Assert.AreEqual(-5f, c.Cursor.Pan.Z, 1e-3f);
                c.Cursor.Recenter();
                d["map"] = map.Rects.Count + " rects, " + map.Towers.Count + " towers, " + map.Dots.Count + " dots";
                d["tip"] = tip.Title + " | " + tip.Cost;
                ui.ClickWorld(At(li, c1), false, false);
                Assert.AreEqual(c1, c.UiSel, "a click picks your gadget");
                Assert.AreEqual("", c.UiHover(At(li, c1), new System.Numerics.Vector3(At(li, c1).X, 30f, At(li, c1).Z), new System.Numerics.Vector3(0, -1, 0))!.Hint, "selected: no hint");
                Assert.AreEqual(0, c.UiMany.Count);
                ui.ClickWorld(At(li, c2), false, true);
                Assert.AreEqual(c2, c.UiSel, "double-click: that one");
                Assert.AreEqual(2, c.UiMany.Count, "double-click: every one like it");
                ui.ClickWorld(At(li, 0), false, false);
                Assert.AreEqual(-1, c.UiSel, "a click on empty lawn picks nothing");
                // the drag box: a real camera over your yard
                var camGo = new GameObject("boxcam");
                try
                {
                    var cam = camGo.AddComponent<Camera>();
                    var mid = At(li, 7 * LtwGrid.Cols + 5);
                    camGo.transform.position = new System.Numerics.Vector3(mid.X, 20f, mid.Z).ToUnity();
                    camGo.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                    c.UiPickBox(new Rect(0, 0, cam.pixelWidth, cam.pixelHeight), cam);
                    Assert.AreEqual(2, c.UiMany.Count, "the whole screen: both gadgets (one kind + level)");
                    Assert.IsTrue(c.UiSel == c1 || c.UiSel == c2);
                    var p1 = cam.WorldToScreenPoint(new System.Numerics.Vector3(At(li, c1).X, 0.3f, At(li, c1).Z).ToUnity());
                    c.UiPickBox(new Rect(p1.x - 4, p1.y - 4, 8, 8), cam);
                    Assert.AreEqual(c1, c.UiSel, "a box round one gadget: that one");
                    Assert.AreEqual(0, c.UiMany.Count);
                    c.UiPickBox(new Rect(0, 0, 3, 3), cam);
                    Assert.AreEqual(-1, c.UiSel, "an empty box: nothing");
                    d["box_px"] = (double)Mathf.Round(p1.x) + "," + Mathf.Round(p1.y);
                }
                finally
                {
                    Object.DestroyImmediate(camGo);
                }
                // the box gesture: 8 px before it's a box; none while placing; let go: PickBox gets the rectangle
                Rect? got = null;
                var keep = ui.PickBox;
                ui.PickBox = r => got = r;
                ui.BoxDown(new Vector2(100, 100), false);
                ui.BoxMove(new Vector2(105, 104));
                Assert.IsNull(ui.DragBox, "under 8 px: still a click");
                Assert.IsFalse(ui.BoxUp(new Vector2(106, 104)), "a click, not a box");
                Assert.IsNull(got);
                ui.BoxDown(new Vector2(300, 200), false);
                ui.BoxMove(new Vector2(200, 260));
                Assert.IsNotNull(ui.DragBox, "a drag: the box shows");
                Assert.IsTrue(ui.BoxUp(new Vector2(180, 280)));
                Assert.AreEqual(new Rect(180, 200, 120, 80), got!.Value, "the rectangle let go on");
                Assert.IsNull(ui.DragBox, "gone after");
                got = null;
                ui.BoxDown(new Vector2(100, 100), true);
                ui.BoxMove(new Vector2(300, 300));
                Assert.IsFalse(ui.BoxUp(new Vector2(300, 300)), "pressed over a panel: no box");
                ui.Press(SlotOf(c, TwHud.A_BUILD + 1));
                ui.BoxDown(new Vector2(100, 100), false);
                ui.BoxMove(new Vector2(300, 300));
                Assert.IsFalse(ui.BoxUp(new Vector2(300, 300)), "placing: no box");
                ui.Cancel();
                Assert.IsFalse(c.Ghost!.OutlineOn || c.Ghost.ModelOn || c.Ghost.RingOn, "cancelled: the ghost hidden");
                ui.PickBox = keep;
                // the controller: the stick moves the cursor, the D-pad steps the card, a press drops the cursor mid-screen
                // (0.42 down), {grab} clicks the lawn there
                var padWas = ui.UsingPad;
                ui.UsingPad = () => true;
                var scr = new Vector2(1280, 720);
                ui.PadCursor = new Vector2(-1, -1);
                ui.PadMove(Vector2.zero, 0.1, scr);
                Assert.AreEqual(new Vector2(640, 360), ui.PadCursor, "first: mid-screen");
                ui.PadMove(new Vector2(0.1f, 0f), 1.0, scr);
                Assert.AreEqual(640f, ui.PadCursor.x, "under 0.15 tilt: still");
                ui.PadMove(new Vector2(0.2f, 0f), 1.0, scr);
                Assert.AreEqual(640f + 0.2f * 900f * 0.3f, ui.PadCursor.x, 1e-3f, "a small tilt: at least 0.3 of the speed");
                ui.PadMove(new Vector2(0f, 1f), 0.25, scr);
                Assert.AreEqual(360f + 225f, ui.PadCursor.y, 1e-3f, "full up: 900 px/s");
                ui.PadMove(new Vector2(1f, 1f).normalized, 5.0, scr);
                Assert.AreEqual(new Vector2(1276, 716), ui.PadCursor, "kept 4 px inside");
                var items = L(D(c.UiView!["card"])["items"]);
                int firstFilled = -1, lastFilled = -1;
                for (int i = 0; i < items.Count; i++)
                    if (items[i] != null)
                    {
                        if (firstFilled < 0) firstFilled = i;
                        lastFilled = i;
                    }
                ui.PadCur = -1;
                ui.StepCursor(1);
                Assert.AreEqual(firstFilled, ui.PadCur, "D-pad right from nothing: the first slot");
                ui.StepCursor(-1);
                Assert.AreEqual(lastFilled, ui.PadCur, "left from the first: wraps to the last");
                for (int i = 0; i < items.Count && ui.PadCurAction != TwHud.A_BUILD + 1; i++)
                    ui.StepCursor(1);
                Assert.AreEqual(TwHud.A_BUILD + 1, ui.PadCurAction, "stepped onto the first gadget");
                ui.Press(ui.PadCur);
                Assert.AreEqual(TwHud.A_BUILD + 1, ui.Placing);
                Assert.AreEqual(Screen.width * 0.5f, ui.PadCursor.x, 1e-3f, "the cursor to mid-screen");
                Assert.AreEqual(Screen.height * 0.58f, ui.PadCursor.y, 1e-3f, "0.42 down");
                int c3 = 10 * LtwGrid.Cols + 5;
                ui.PadClick(sp => sp == ui.PadCursor ? At(li, c3) : (System.Numerics.Vector3?)null);
                Assert.AreEqual(-1, ui.Placing, "{grab} on the lawn: placed");
                yield return srv.UntilTicks(() => m.M.Lanes[li].Towers.ContainsKey(c3), 5, "the controller's build on the server");
                ui.UsingPad = padWas;
                ui.ClickWorld(At(li, c1), false, false);
                Assert.IsTrue(ui.Cancel(), "RMB / Esc: deselect");
                Assert.AreEqual(-1, c.UiSel);
                Assert.IsFalse(ui.Cancel(), "nothing left to cancel");
                d["flashed"] = string.Join("|", ui.Flashed);
                d["towers"] = (long)m.M.Lanes[li].Towers.Count;
                Debug.Log("PCLAB tw_cursor " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }

        /// <summary>P4-TW-30 (TLTW): the cursor on a real client: the gate-free build refused off your team's yards and
        /// on a built cell, a click builds in your yard, picks it, Esc deselects. LabPort +18.</summary>
        [UnityTest]
        public IEnumerator TltwCursor()
        {
            var kids = new List<SessionPeer>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(18), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("tltw");
                yield return srv.UntilTicks(() => gs.Mode is TltwMode, 10, "the tltw mode");
                var m = (TltwMode)gs.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(18), "Mayor", kids);
                int cid = 0;
                yield return srv.UntilTicks(() => (cid = PidOf(srv, "Mayor")) != 0 && gs.PlayersByPeer.ContainsKey(cid) && cl.Session.Mode is TltwMode, 30, "the client in a lot");
                var c = (TltwMode)cl.Session.Mode!;
                Assert.IsTrue(c.CursorMode, "TLTW is a cursor mode");
                c.Pick(1);
                m.SrvPick(1, 0);
                yield return srv.UntilTicks(() => !m.M!.Picking, 25, "the pick over");
                var s = TltwRules.SlotOfPid(m.M!, cid)!;
                s.Gold += 1000;
                yield return srv.UntilTicks(() => c.Cs.HasMe && c.Cs.MeL == s.L && c.Cs.MeGold >= 1000 && c.UiView != null, 10, "my state, the view");
                System.Numerics.Vector3 At(int lane, int ci)
                {
                    var v = TltwGrid.CellXz(lane, ci);
                    return new System.Numerics.Vector3(v.X, 0f, v.Y);
                }
                var ui = c.TwUi!;
                ui.Press(TSlotOf(c, TwHud.A_BUILD + 0));
                Assert.AreEqual(TwHud.A_BUILD, ui.Placing, "placing the first tower");
                int enemy = (1 - s.L / TltwGrid.MaxLanes) * TltwGrid.MaxLanes;
                ui.ClickWorld(At(enemy, 40), false, false);
                Assert.AreEqual("Build in your team's alleys", ui.LastGhost.Why);
                int ci = 8 * TltwGrid.Cols + 3, key = s.L * TltwGrid.N + ci;
                ui.ClickWorld(At(s.L, ci), false, false);
                Assert.IsTrue(ui.LastGhost.Ok, "a free cell (" + ui.LastGhost.Why + ")");
                Assert.AreEqual(-1, ui.Placing, "placed");
                Assert.AreEqual(-1, c.GhostKey, "placing done: the ghost hidden");
                yield return srv.UntilTicks(() => m.M.Towers.Has(key), 5, "built on the server");
                yield return srv.UntilTicks(() => c.UiOcc.Has(key), 10, "on the client");
                ui.Press(TSlotOf(c, TwHud.A_BUILD + 0));
                ui.ClickWorld(At(s.L, ci), false, false);
                Assert.AreEqual("Something's already there", ui.LastGhost.Why);
                Assert.IsTrue(c.Ghost!.OutlineOn && c.Ghost.RingOn, "the outline and the range over a built cell");
                Assert.IsFalse(c.Ghost.ModelOn, "but no model on a built cell (team_line_tower_wars.gd:2818)");
                Assert.AreEqual((float)System.Convert.ToDouble(TltwTables.Towers[TltwRules.CardKind(c.UiCl, 0)]["rng"]), c.Ghost.RingR, 1e-4f);
                ui.Cancel();
                Assert.AreEqual(-1, ui.Placing, "Esc: placing off");
                ui.ClickWorld(At(s.L, ci), false, false);
                Assert.AreEqual(key, c.UiSel, "a click picks your tower");
                // a tower in the other team's yard: never yours to pick
                TltwSlot? foe = null;
                for (int i = 0; i < TltwGrid.MaxLanes && foe == null; i++)
                    if (m.M.Slots[enemy + i] is TltwSlot fs)
                        foe = fs;
                Assert.IsNotNull(foe, "a yard on the other team (a bot)");
                foe!.Gold += 500;
                int fkey = foe.L * TltwGrid.N + ci;
                Assert.AreEqual("", m.SrvReq((int)foe.Pid, TltwMode.ABuild + 0, fkey), "the bot's build");
                yield return srv.UntilTicks(() => c.UiOcc.Has(fkey), 10, "the other team's tower on the client");
                ui.ClickWorld(At(foe.L, ci), false, false);
                Assert.AreEqual(-1, c.UiSel, "not the other team's tower");
                var camGo = new GameObject("boxcam");
                try
                {
                    var cam = camGo.AddComponent<Camera>();
                    camGo.transform.position = new Vector3(0f, 220f, 0f);
                    camGo.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                    Assert.Greater(cam.WorldToScreenPoint(At(foe.L, ci).ToUnity()).z, 0f);
                    c.UiPickBox(new Rect(0, 0, cam.pixelWidth, cam.pixelHeight), cam);
                    Assert.AreEqual(key, c.UiSel, "the drag box over both yards: only your team's tower");
                    var down = new System.Numerics.Vector3(0, -1, 0);
                    var mt = c.UiHover(At(s.L, ci), At(s.L, ci) + new System.Numerics.Vector3(0, 30, 0), down);
                    var ft = c.UiHover(At(foe.L, ci), At(foe.L, ci) + new System.Numerics.Vector3(0, 30, 0), down);
                    Assert.IsNotNull(mt, "your tower's tip");
                    Assert.IsNotNull(ft, "theirs too");
                    Assert.AreNotEqual(mt!.Cost, ft!.Cost, "theirs names its yard, not your upgrade price");
                    yield return srv.UntilTicks(() => c.UiMap != null && c.UiMap.Towers.Count >= 2, 5, "the minimap");
                    Assert.AreEqual(c.UiOcc.Count, c.UiMap!.Towers.Count, "every tower this peer sees");
                    StringAssert.Contains("lights", c.TwUi!.MapHover(At(s.L, ci).X, 0)!.Lines[0], "the yard's team line");
                }
                finally
                {
                    Object.DestroyImmediate(camGo);
                }
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }

        /// <summary>CursorRig (camera_rig.gd focus_offset + ltw_hud.gd ground_ray / edge pan): the ground point under the
        /// screen middle of a camera looking down, nothing for a camera looking up; the pan step turns with the yaw and grows
        /// with the distance; the pan stops at 70 m.</summary>
        [Test]
        public void CursorRigMath()
        {
            var go = new GameObject("cam");
            try
            {
                var cam = go.AddComponent<Camera>();
                go.transform.position = new System.Numerics.Vector3(3f, 10f, 4f).ToUnity();
                go.transform.rotation = Quaternion.LookRotation(Vector3.down + new Vector3(0f, 0f, 0.001f));
                var g = SmuckoDome.Game.Camera.CursorRig.GroundRay(cam, new Vector2(cam.pixelWidth * 0.5f, cam.pixelHeight * 0.5f));
                Assert.IsNotNull(g);
                Assert.AreEqual(3f, g!.Value.X, 0.05f);
                Assert.AreEqual(4f, g.Value.Z, 0.05f);
                Assert.AreEqual(0f, g.Value.Y, 1e-4f);
                go.transform.rotation = Quaternion.LookRotation(Vector3.up + new Vector3(0f, 0f, 0.001f));
                Assert.IsNull(SmuckoDome.Game.Camera.CursorRig.GroundRay(cam, new Vector2(cam.pixelWidth * 0.5f, cam.pixelHeight * 0.5f)), "the sky: no ground");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
            var up = SmuckoDome.Game.Camera.CursorRig.PanStep(new Vector2(0, -1), 0f, 10f, 1.0);
            Assert.AreEqual(-22f, up.Z, 1e-4f, "the top edge at yaw 0: forward (-z), 14 + 10 x 0.8 m/s");
            Assert.AreEqual(0f, up.X, 1e-4f);
            var turned = SmuckoDome.Game.Camera.CursorRig.PanStep(new Vector2(0, -1), Mathf.PI / 2f, 10f, 1.0);
            Assert.AreEqual(-22f, turned.X, 1e-3f, "yaw 90: forward is -x");
            Assert.AreEqual(0f, turned.Z, 1e-3f);
            var right = SmuckoDome.Game.Camera.CursorRig.PanStep(new Vector2(1, 0), 0f, 0f, 0.5);
            Assert.AreEqual(7f, right.X, 1e-4f);
            Assert.AreEqual(70f, SmuckoDome.Game.Camera.CursorRig.Clamp(new System.Numerics.Vector3(100f, 0f, 0f)).Length(), 1e-3f);
            var cr = new SmuckoDome.Game.Camera.CursorRig { HomePan = new System.Numerics.Vector3(0, 0, -6.5f) };
            cr.Tick(0.1, new Vector2(-1, -1), new Vector2(1280, 720), true, false);
            Assert.AreEqual(-6.5f, cr.Pan.Z, 1e-4f, "starts at the home pan (mouse outside: no edge pan)");
            cr.LookAt(new System.Numerics.Vector3(10f, 0f, 2f), new System.Numerics.Vector3(4f, 1f, 1f));
            Assert.AreEqual(6f, cr.Pan.X, 1e-4f);
            Assert.AreEqual(1f, cr.Pan.Z, 1e-4f);
            cr.Recenter();
            Assert.AreEqual(-6.5f, cr.Pan.Z, 1e-4f);
            // the flash line follows the cursor (ltw_hud.gd: 18 right, 30 up), else sits over the console
            Assert.AreEqual(new Vector2(118, 170), TwHud.FlashSpot(new Vector2(100, 200), new Vector2(1280, 720)));
            Assert.AreEqual(new Vector2(640 - TwHud.MID_W * 0.5f, 720 - TwHud.CON_H - 52), TwHud.FlashSpot(null, new Vector2(1280, 720)));
            Assert.AreEqual(1.0, SmuckoDome.Game.Camera.CursorRig.RayDist(new System.Numerics.Vector3(0, 1, 5), System.Numerics.Vector3.Zero, new System.Numerics.Vector3(0, 0, 1)), 1e-6, "a point 1 m off the ray");
            Assert.AreEqual(5.0, SmuckoDome.Game.Camera.CursorRig.RayDist(new System.Numerics.Vector3(0, 0, -5), System.Numerics.Vector3.Zero, new System.Numerics.Vector3(1, 0, 0)), 1e-5, "square to it");
            var scr = new Vector2(1280, 720);
            Assert.AreEqual(new Vector2(-1, 0), SmuckoDome.Game.Camera.CursorRig.EdgeOf(new Vector2(5, 360), scr, true, false), "the left edge");
            Assert.AreEqual(Vector2.zero, SmuckoDome.Game.Camera.CursorRig.EdgeOf(new Vector2(12, 360), scr, true, false), "12 px in: no pan for the mouse");
            Assert.AreEqual(new Vector2(-1, 0), SmuckoDome.Game.Camera.CursorRig.EdgeOf(new Vector2(12, 360), scr, true, true), "the controller's edge is 15 px");
            Assert.AreEqual(new Vector2(0, -1), SmuckoDome.Game.Camera.CursorRig.EdgeOf(new Vector2(640, 715), scr, true, false), "the top edge: forward");
            Assert.AreEqual(new Vector2(1, 1), SmuckoDome.Game.Camera.CursorRig.EdgeOf(new Vector2(1275, 5), scr, true, false), "the bottom right corner");
            Assert.AreEqual(Vector2.zero, SmuckoDome.Game.Camera.CursorRig.EdgeOf(new Vector2(5, 360), scr, false, false), "off: none");
            Assert.AreEqual(Vector2.zero, SmuckoDome.Game.Camera.CursorRig.EdgeOf(new Vector2(-1, -1), scr, true, false), "outside the window: none");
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
                Assert.IsTrue(c.OwnTopBar, "ltw_hud.gd _set_on: the shared HUD's title / clock / lines hide under the top strip");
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
                Assert.AreEqual(14, mp.Mounted.Count, "9 HUD panels + the drag box, the pad cursor, the tip, the minimap + the race card");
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
