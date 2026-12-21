using SmuckoDome.Core.Net;
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Game;
using SmuckoDome.Game.UI;
using SmuckoDome.Modes.LunchWars;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-LW-34..37 on a real client (Ivy): her mode's HudPanels mounted through the panel API (Game.UI.ModePanels, as
    /// UiRoot does) show what the server knows about her, as models (lunch_ui.gd _ui_tick / _bottom / _mates_tick /
    /// _draw_top / _draw_map / _board_tick / _shop_tick / feed). During the pick: the pick countdown, no ability squares.
    /// After her hero: the portrait (short name, level), the 4 abilities with the hero's icons and Q / E / R / F chips, her
    /// HP "max / max", her wallet; a buy at the SNACK SHACK fills her first slot; the towers and KOs on top match the
    /// client state; the minimap has her, both homes and every tower up; a KO relay is a feed row on her screen; the shop
    /// opens / closes (Esc); the Tab board lists every kid with her row marked; a mode change unmounts it all.
    /// </summary>
    public class LunchHudTests
    {
        static string Txt(VisualElement root, string name) => root.Q<Label>(name)?.text ?? "<none>";

        /// <summary>lunch_ui.gd _bars_tick / _toy_bars_tick / covered: a bar over every kid on a team (HP, level, shield,
        /// status pips, fainter at full HP), none over an enemy SNEAKing farther than 4 m (a teammate's shows a purple pip),
        /// a thin bar over each hurt toy only; and the clutter rule: a point under a HUD card (grown 14 px, 32 above) or the
        /// top strip is covered.</summary>
        [Test]
        public void BarsAndClutter()
        {
            var cs = new LunchCs();
            cs.Kids[1] = new LunchCsKid { H = 0, T = 0, Lv = 3 };
            cs.Kids[2] = new LunchCsKid { H = 1, T = 1, Lv = 1 };
            cs.Kids[3] = new LunchCsKid { H = 2, T = 1, Lv = 2 };
            cs.Hp[1] = 40;
            cs.Fl[1] = 1 | 2;
            cs.Fl[3] = 4;
            var w = new LunchHudModel.World();
            w.Kids.Add((1, new System.Numerics.Vector3(0, 0, 0), 0, "Ivy", true));
            w.Kids.Add((2, new System.Numerics.Vector3(2, 0, 0), 1, "Bot A", true));
            w.Kids.Add((3, new System.Numerics.Vector3(10, 0, 0), 1, "Bot B", true));
            w.Toys.Add((new System.Numerics.Vector3(5, 0, 5), "BLUE Pea Shooter", 50, 60));
            w.Toys.Add((new System.Numerics.Vector3(6, 0, 5), "RED Pea Shooter", 51, 100));
            var bars = LunchHudModel.Bars(cs, w, 1);
            var kidBars = bars.FindAll(b => b.Kid);
            Assert.AreEqual(3, kidBars.Count, "a bar over every kid");
            var b1 = kidBars.Find(b => b.Id == 1)!;
            Assert.AreEqual(0.4, b1.Pct, 1e-9);
            Assert.IsTrue(b1.Shield);
            Assert.IsTrue(b1.Pips[0], "slowed: the blue pip");
            Assert.AreEqual("3", b1.Lv);
            Assert.AreEqual(1f, b1.Alpha);
            Assert.AreEqual(1.35f, b1.At.Y, 1e-5);
            Assert.AreEqual(0.6f, kidBars.Find(b => b.Id == 2)!.Alpha, 1e-6, "full HP: fainter");
            Assert.IsTrue(kidBars.Find(b => b.Id == 3)!.Hidden, "an enemy sneaking 10 m away");
            var toys = bars.FindAll(b => !b.Kid);
            Assert.AreEqual(1, toys.Count, "only the hurt toy");
            Assert.AreEqual(50, toys[0].Id);
            Assert.AreEqual(1, toys[0].Team);
            var mate = LunchHudModel.Bars(cs, w, 2).Find(b => b.Kid && b.Id == 3)!;
            Assert.IsFalse(mate.Hidden, "a teammate sees the sneak");
            Assert.IsTrue(mate.Pips[3], "with the purple pip");
            var rects = LunchHudModel.CoverRects(new[] { (100f, 600f, 600f, 100f) }, new (float, float, float, float)[0], 1280f);
            Assert.IsTrue(LunchHudModel.Covered(rects, 110f, 570f), "just above a card (its badge would sit on it)");
            Assert.IsTrue(LunchHudModel.Covered(rects, 640f, 50f), "the top strip");
            Assert.IsFalse(LunchHudModel.Covered(rects, 640f, 400f), "the open field");
            Assert.IsFalse(LunchHudModel.Covered(rects, 110f, 560f));
        }

        /// <summary>lunch_ui.gd 1222-1283: which held key aims (F, then Q / E / R; E only off a world button; none with Ctrl)
        /// and each aim's shape: a line r long ahead, a spot disc where the camera ray meets the ground (at most r away) in a
        /// range ring, an area ring; Godot's key chips from the actions (hud.key_of).</summary>
        [Test]
        public void AimAndKeys()
        {
            Assert.AreEqual(3, LunchLooks.HeldSlot(true, Buttons.Rotate, "", false), "F first");
            Assert.AreEqual(0, LunchLooks.HeldSlot(false, Buttons.Rotate | Buttons.Use, "", false));
            Assert.AreEqual(1, LunchLooks.HeldSlot(false, Buttons.Use, "", false));
            Assert.AreEqual(-1, LunchLooks.HeldSlot(false, Buttons.Use, "m|chest", false), "E on a world button presses it");
            Assert.AreEqual(2, LunchLooks.HeldSlot(false, Buttons.Reload, "", false));
            Assert.AreEqual(-1, LunchLooks.HeldSlot(true, Buttons.None, "", true), "Ctrl: learning, no aim");
            LunchAbility? line = null, spot = null, area = null;
            foreach (var h in LunchHeroes.HEROES)
                for (int k = 0; k < 4; k++)
                {
                    var a = LunchHeroes.AbOf(h, k);
                    if (a.Aim == "line" && line == null) line = a;
                    else if (a.Aim == "spot" && spot == null) spot = a;
                    else if (a.Aim != "line" && a.Aim != "spot" && (a.Ar ?? a.R) > 0.1 && area == null) area = a;
                }
            var pos = new System.Numerics.Vector3(2, 0, 3);
            var l = LunchLooks.Indicator(line!, pos, new System.Numerics.Vector3(2, 5, 13), new System.Numerics.Vector3(0, -0.2f, -1));
            Assert.AreEqual("line", l.Kind);
            Assert.AreEqual(3f - (float)line!.R * 0.5f, l.At.Z, 1e-3f, "centred half its length ahead (Godot -z ahead)");
            Assert.AreEqual(line.R < 10 ? 1.0f : 0.6f, l.R, 1e-5f);
            var sp = LunchLooks.Indicator(spot!, pos, new System.Numerics.Vector3(2, 10, 13), System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(0, -1, -1)));
            Assert.AreEqual("spot", sp.Kind);
            Assert.AreEqual(Math.Max(3f - (float)spot!.R, 3f), sp.At.Z, 1e-3f, "where the ray meets the ground (z 3), within the range");
            Assert.AreEqual((float)spot.R, sp.Range, 1e-5f, "the range ring");
            var far = LunchLooks.Indicator(spot, pos, new System.Numerics.Vector3(2, 1, 13), new System.Numerics.Vector3(0, 0, -1));
            Assert.AreEqual(3f - (float)spot.R, far.At.Z, 1e-3f, "looking level: the full range ahead");
            var ar = LunchLooks.Indicator(area!, pos, pos + new System.Numerics.Vector3(0, 5, 5), new System.Numerics.Vector3(0, -0.5f, -1));
            Assert.AreEqual("area", ar.Kind);
            Assert.AreEqual((float)(area!.Ar ?? area.R), ar.Range, 1e-5f);
            Assert.AreEqual(new[] { "Q", "E", "R", "F" }, new[] { LunchHudModel.KbKey(0), LunchHudModel.KbKey(1), LunchHudModel.KbKey(2), LunchHudModel.KbKey(3) },
                "the chips from the actions' keys");
            Assert.AreEqual("RMB", LunchHudModel.Cap("Right click"));
            Assert.AreEqual("LMB", LunchHudModel.Cap("Left click"));
            Assert.AreEqual("Escap", LunchHudModel.Cap("Escape"), "cut to 5");
            Assert.AreEqual("10/[20]/30", LunchHudModel.Ranks(new[] { 10.0, 20.0, 30.0 }, 2));
            Assert.AreEqual("[1.5]/2", LunchHudModel.Ranks(new[] { 1.5, 2.0 }, 1));
        }

        [UnityTest]
        public IEnumerator ClientSeesTheHud()
        {
            var kids = new List<SessionPeer>();
            var M = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(10), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lunch");
                yield return srv.UntilTicks(() => gs.Mode is LunchWarsMode, 10, "the lunch mode");
                var sm = (LunchWarsMode)gs.Mode!;
                var ivy = DeadlineLabTests.Join(LabPort.At(10), "Ivy", kids);
                int pid = 0;
                LunchWarsMode? cm = null;
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                        if (kv.Value.Name == "Ivy") pid = kv.Key;
                    cm = ivy.Session.Mode as LunchWarsMode;
                    return pid != 0 && sm.R.SlotOf(pid) != null && cm != null && cm.R.Cs != null && cm.R.Cs.Me != null
                        && ivy.Session.PlayersByPeer.TryGetValue(pid, out var b) && b.Team >= 0;
                }, 30, "Ivy in a slot with the client state");
                var cl = cm!;
                Assert.IsNotNull(cl.HudView, "a window that draws has the HUD");
                var mp = new ModePanels();
                mp.Mount(cl);
                Assert.AreEqual(15, mp.Mounted.Count, "the Lunch Wars panels (+ the tooltip)");
                int team = sm.R.Teams.Get(pid, -1);
                // the pick
                var m = cl.HudView!.Rebuild();
                mp.Tick(true);
                Assert.IsTrue(m.Playing);
                Assert.AreEqual(team, m.Team);
                Assert.IsTrue(cl.R.Cs!.Pick, "the pick phase");
                StringAssert.StartsWith("PICK A HERO", m.PickChip);
                Assert.IsTrue(mp.IsShown("lw.pickchip"));
                Assert.IsFalse(m.Abilities[0].Shown, "no ability squares before a hero");
                Assert.AreEqual("", m.Wave, "no wave line during the pick");
                M["pick_chip"] = m.PickChip;
                // her hero (the HERO LOCKER press), then the gates open
                int hi = LunchHeroes.HEROES.Length - 1;
                for (int i = 0; i < LunchHeroes.HEROES.Length; i++)
                    if (sm.R.CanPick(team, i)) { hi = i; break; }
                sm.R.PickHero(team, pid, hi);
                sm.R.Clock = LunchRules.PICK_TIME - 0.3;
                yield return srv.UntilTicks(() => cl.R.Cs != null && !cl.R.Cs.Pick && cl.R.Cs.Kids.TryGetValue(pid, out var k) && k.H == hi, 10, "her hero, the gates open");
                var hero = LunchHeroes.HEROES[hi];
                sm.R.SlotOf(pid)!.Wallet = 900;
                yield return srv.UntilTicks(() => cl.R.Cs!.Me!.W == 900, 5, "her wallet on her screen");
                m = cl.HudView.Rebuild();
                mp.Tick(true);
                Assert.AreEqual(LunchHudModel.HeroShort(hero), m.Short);
                Assert.AreEqual(hi, m.Hero);
                for (int k = 0; k < 4; k++)
                {
                    Assert.IsTrue(m.Abilities[k].Shown);
                    Assert.AreEqual(LunchHeroes.AbOf(hero, k).Icon, m.Abilities[k].Icon, "ability " + k + "'s icon");
                    Assert.AreEqual(new[] { "Q", "E", "R", "F" }[k], m.Abilities[k].Key);
                }
                int mx = LunchHudModel.MaxHp(cl.R.Cs!, pid);
                Assert.AreEqual((int)sm.R.MaxHp(pid), mx, "max HP as the server has it");
                Assert.AreEqual(mx + " / " + mx, m.HpText, "full HP");
                Assert.AreEqual("$900", m.Wallet);
                var bottom = mp.Element("lw.bottom")!;
                Assert.IsTrue(mp.IsShown("lw.bottom"));
                Assert.AreEqual("$900", Txt(bottom, "wallet"), "the panel draws the model");
                Assert.AreEqual(m.Short, Txt(bottom, "hero"));
                Assert.IsFalse(mp.IsShown("lw.pickchip"), "the pick is over");
                StringAssert.StartsWith("WAVE ", m.Wave);
                for (int t = 0; t < 2; t++)
                    for (int i = 0; i < 5; i++)
                        Assert.AreEqual(cl.R.Cs!.Tw[t][i], m.Towers[t][i], "tower " + t + "." + i);
                // the minimap: her, both homes, every tower up
                int towersUp = 0;
                foreach (var tw in cl.R.Cs!.Tw)
                    foreach (long hp in tw)
                        if (hp >= 0) towersUp++;
                Assert.AreEqual(1, m.Map.FindAll(d => d.Kind == "me").Count, "her own dot");
                Assert.AreEqual(2, m.Map.FindAll(d => d.Kind == "home").Count);
                Assert.AreEqual(towersUp, m.Map.FindAll(d => d.Kind == "tower").Count);
                foreach (var q in m.Mates)
                    Assert.AreEqual(team, sm.R.Teams.Get(q.Pid, -1), "a teammate in her column");
                M["mates"] = (long)m.Mates.Count;
                M["map_dots"] = (long)m.Map.Count;
                // the floating bars: one over every kid on a team, with the HP the server has
                var bars = LunchHudModel.Bars(cl.R.Cs, cl.HudView.See(), pid).FindAll(b => b.Kid);
                int onTeams = 0;
                foreach (var kv in ivy.Session.PlayersByPeer)
                    if (kv.Value.Team >= 0) onTeams++;
                Assert.AreEqual(onTeams, bars.Count, "a bar over every kid");
                Assert.AreEqual(cl.R.Cs!.Hp.Get(pid, 100L) / 100.0, bars.Find(b => b.Id == pid)!.Pct, 1e-9, "hers");
                // a buy at the SNACK SHACK: her first slot
                cl.ShopBuy("candy");
                yield return srv.UntilTicks(() => cl.R.Cs!.Kids[pid].It[0] > 0, 5, "the candy in her slot");
                m = cl.HudView.Rebuild();
                Assert.AreEqual("candy", m.Slots[0].Key);
                // the shop panel: opens, prices, Esc closes
                cl.Shop.Open = true;
                cl.HudView.Rebuild();
                mp.Tick(true);
                Assert.IsTrue(mp.IsShown("lw.shop"));
                var shop = mp.Element("lw.shop")!;
                Assert.AreEqual(cl.Shop.Wallet, Txt(shop, "wallet"));
                var juice = cl.Shop.Cells.Find(c => c.Key == "juice")!;
                Assert.AreEqual("$" + juice.Price, shop.Q("cell_juice").Q<Label>("price").text);
                Assert.AreEqual("✓", shop.Q("cell_candy").Q<Label>("owned").text, "the candy she holds");
                Assert.IsTrue(mp.TryClose(), "Esc");
                Assert.IsFalse(cl.Shop.Open);
                // tooltips (lunch_ui.gd _tip_tick, head and numbers): an ability, her candy slot, a shop cell; only with the mouse free
                var hud = cl.HudView;
                hud.HoverTip = "ab:0";
                var ab0 = LunchHeroes.AbOf(hero, 0);
                var tc = hud.TipNow(true)!;
                Assert.AreEqual(ab0.Name, tc.Head);
                StringAssert.StartsWith("[Q]  RANK ", tc.Sub, "the key and rank");
                StringAssert.StartsWith("POWER ", tc.Chips);
                StringAssert.Contains(ab0.En + " ENERGY", tc.Chips);
                Assert.IsNull(hud.TipNow(false), "the mouse captured: no tip");
                hud.HoverTip = "it:0";
                tc = hud.TipNow(true)!;
                StringAssert.StartsWith(LunchItems.Items["candy"].Name + "   $" + LunchItems.Total("candy"), tc.Head);
                StringAssert.Contains("[1]  SELL $" + (long)(LunchItems.Total("candy") * LunchItems.SellBack), tc.Extra, "its sell price");
                hud.HoverTip = "it:5";
                Assert.IsNull(hud.TipNow(true), "an empty slot");
                hud.HoverTip = "shop:juice";
                tc = hud.TipNow(true)!;
                Assert.AreEqual("juice", tc.Icon);
                hud.Tip = tc;
                mp.Tick(true);
                Assert.IsTrue(mp.IsShown("lw.tip"), "the tip card shows");
                Assert.AreEqual(tc.Head, Txt(mp.Element("lw.tip")!, "head"));
                hud.Tip = null;
                M["tip"] = tc.Head + " | " + tc.Sub;
                // the controller (lunch_ui.gd _pad_button): the shop's highlight, rows, onto her slots, R3 sells / buys, L3 closes
                int n = LunchItems.Order.Length;
                cl.Shop.Open = true;
                cl.Shop.Pad = 0;
                hud.PadButton("right", false);
                Assert.AreEqual(1, cl.Shop.Pad);
                Assert.AreEqual("shop:" + LunchItems.Order[1], hud.HoverTip, "the tip follows the highlight");
                hud.PadButton("left", false);
                hud.PadButton("left", false);
                Assert.AreEqual(n - 1, cl.Shop.Pad, "wraps round the shop");
                int shopRows = LunchItems.ShopRows.Length;
                cl.Shop.Pad = LunchShopModel.CellAt(shopRows - 1, 2);
                hud.PadButton("down", false);
                Assert.AreEqual(n + 2, cl.Shop.Pad, "below the last row: her slots");
                Assert.AreEqual("it:2", hud.HoverTip);
                Assert.AreEqual(2, hud.PadSlot);
                hud.PadButton("left", false);
                hud.PadButton("left", false);
                hud.PadButton("left", false);
                Assert.AreEqual(n + LunchItems.Slots - 1, cl.Shop.Pad, "wraps round her slots");
                hud.PadButton("up", false);
                Assert.AreEqual(LunchShopModel.CellAt(shopRows - 1, LunchItems.Slots - 1), cl.Shop.Pad, "back up onto the last row");
                cl.Shop.Pad = n;
                hud.Asked.Clear();
                hud.PadButton("r3", false);
                Assert.AreEqual((5, 0), hud.Asked[0], "R3 on her slot sells it");
                cl.Shop.Pad = 3;
                hud.PadButton("r3", false);
                Assert.AreEqual(LunchShopModel.Buy(LunchItems.Order[3]), hud.Asked[1], "R3 on a cell buys it");
                hud.PadButton("l3", false);
                Assert.IsFalse(cl.Shop.Open, "L3 closes the shop");
                hud.PadSlot = 0;
                hud.PadButton("right", false);
                Assert.AreEqual(1, hud.PadSlot, "outside the shop: D-pad right picks the next slot");
                hud.PadButton("left", false);
                Assert.AreEqual(1, hud.PadSlot, "D-pad left outside the shop is push-to-talk's");
                hud.PadButton("r3", false);
                Assert.AreEqual((2, 1), hud.Asked[2], "R3 uses the picked slot");
                hud.PadButton("up", false);
                Assert.AreEqual(3, hud.Asked.Count, "D-pad up outside the shop is the camera's");
                // the hero look on her body (lunch_ui.gd _looks_tick / _dress)
                var tmp = new GameObject("count");
                int wantParts = LunchLooks.Dress(tmp.transform, hero.Id);
                UnityEngine.Object.DestroyImmediate(tmp);
                yield return srv.UntilTicks(() => hud.Looks != null && hud.Looks.PartsOn.ContainsKey(pid), 5, "her hero's look");
                Assert.AreEqual(wantParts, hud.Looks!.PartsOn[pid], hero.Id + "'s props on her body");
                var body = (SmuckoDome.Game.Entities.PlayerBody)ivy.Session.PlayersByPeer[pid];
                Assert.IsNotNull(body.transform.Find("HeroLook"), "under her body");
                // a different hero on her row (a re-pick): the old look goes, one look stays
                cl.R.Cs!.Kids[pid].H = (hi + 1) % LunchHeroes.HEROES.Length;
                hud.Looks.LooksTick();
                yield return null;
                int looks = 0;
                foreach (Transform ch in body.transform)
                    if (ch.name == "HeroLook")
                        looks++;
                Assert.AreEqual(1, looks, "one look at a time");
                M["look_parts"] = (long)wantParts;
                // a KO relay: a row in her feed
                ((ILunchEngine)sm).Feed("ko", "Bot A", 1, "Bot B", 2, 0);
                yield return srv.UntilTicks(() => cl.FeedRows.Rows.Count >= 1, 5, "the feed row");
                mp.Tick(true);
                var feed = mp.Element("lw.feed")!;
                Assert.AreEqual(1, feed.childCount, "one row drawn");
                Assert.AreEqual("KO", Txt(feed, "word"));
                // a callout: the KO banner (lunch_feel.gd callout); a hit on her: the red edge
                ((ILunchEngine)sm).Callout("FIRST BLOOD", "Bot A", 1, "Bot B", 2, 0, -900, -901);
                yield return srv.UntilTicks(() => cl.Feel != null && cl.Feel.BannerT >= 0.0, 5, "the banner");
                mp.Tick(true);
                Assert.IsTrue(mp.IsShown("lw.banner"));
                Assert.AreEqual("FIRST BLOOD", Txt(mp.Element("lw.banner")!, "word"));
                Assert.IsFalse(mp.IsShown("lw.hurt"), "unhurt: no red edge");
                cl.Feel!.Hurt = 0.5;
                mp.Tick(true);
                Assert.IsTrue(mp.IsShown("lw.hurt"), "hurt: the red edge");
                // the Tab board: every kid, her row marked
                cl.HudView.ForceBoard = true;
                m = cl.HudView.Rebuild();
                mp.Tick(true);
                Assert.IsTrue(mp.IsShown("lw.board"));
                Assert.IsTrue(mp.TabTaken, "Tab is the board's");
                int rows = m.Board[0].Rows.Count + m.Board[1].Rows.Count;
                Assert.AreEqual(Math.Min(6, cl.R.Cs!.Kids.Count), Math.Min(6, rows));
                var mine = m.Board[team].Rows.Find(r => r.Pid == pid);
                Assert.IsNotNull(mine, "her row");
                Assert.IsTrue(mine!.Me);
                Assert.AreEqual("Ivy", mine.Name);
                M["board_rows"] = (long)rows;
                // the HUD down (results, a menu): every panel hidden; a mode change: unmounted
                mp.Tick(false);
                Assert.IsFalse(mp.IsShown("lw.bottom"));
                mp.Mount(null);
                Assert.AreEqual(0, mp.Root.childCount);
                var d = new GdDict<string, object?>();
                foreach (var kv in M) d[kv.Key] = kv.Value;
                Debug.Log("PCLAB lunch_hud " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }
    }
}
