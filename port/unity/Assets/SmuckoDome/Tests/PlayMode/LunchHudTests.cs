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
                Assert.AreEqual(11, mp.Mounted.Count, "the Lunch Wars panels");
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
                // a KO relay: a row in her feed
                ((ILunchEngine)sm).Feed("ko", "Bot A", 1, "Bot B", 2, 0);
                yield return srv.UntilTicks(() => cl.FeedRows.Rows.Count >= 1, 5, "the feed row");
                mp.Tick(true);
                var feed = mp.Element("lw.feed")!;
                Assert.AreEqual(1, feed.childCount, "one row drawn");
                Assert.AreEqual("KO", Txt(feed, "word"));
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
