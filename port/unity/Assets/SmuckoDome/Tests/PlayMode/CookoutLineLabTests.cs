using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Modes;
using SmuckoDome.Game;
using SmuckoDome.Modes.CookoutLine;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Wave 4: the Cookout Line labs (games/cookout_line/game.gd:1926-2590, cards P4-CL-12..16) on RoundModeBase + Core
    /// CookRules, as a host (pid 1) ticked by hand; the bots are CookBotsPort (engine-side stand-in for Core CookBots).
    /// Godot 4.7.2 baselines (this worktree, headless, --fixed-fps 60): cookout_judge all as asserted; cookout_grill
    /// cooked 5.02 s, burnt 12.0 s, 3 on the grill; cookout_window a in 1.03 s, d tray x -14.03 / peak 2.03, max_dv 4.11;
    /// cookout_topple a max_lean 0.21 / max_dv 3.62, d max_dv 1.23, b 0 left, c topple_dv 5.2; cookout_hands e charge
    /// 0.15, tray x -14.08; cookout_rules ok; cookout_bots burgers [3, 4], points [6, 8], resets [3, 1]; cookout_crowd
    /// burgers [5, 2], max_ing 55, 6 v 6, 3 trays each, 4 orders. (Labs: LabPort +12, the client tests +13.)
    /// </summary>
    public class CookoutLineLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<CookoutLineMode>? check = null)
        {
            CookoutLineMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(12), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("cookout_line");
                var m = (CookoutLineMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 60 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                var fails = new System.Collections.Generic.List<string>();
                foreach (var kv in m.LabM)
                {
                    d[kv.Key] = kv.Value;
                    if (kv.Value is string s && s.StartsWith("FAIL", StringComparison.Ordinal))
                        fails.Add(kv.Key + ": " + s);
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " never reported: " + GdJson.Stringify(d));
                Assert.IsEmpty(fails, lab + ": " + string.Join("; ", fails));
                if (m.LabM.Has("result"))
                    Assert.AreEqual("ok", m.LabM["result"], lab + ": " + GdJson.Stringify(d));
                check?.Invoke(m);
            }
            finally
            {
                CookoutLineMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator CookoutJudge() => Run("cookout_judge", 15);
        [UnityTest] public IEnumerator CookoutGrill() => Run("cookout_grill", 30);
        [UnityTest] public IEnumerator CookoutWindow() => Run("cookout_window", 60);
        [UnityTest] public IEnumerator CookoutTopple() => Run("cookout_topple", 40);
        [UnityTest] public IEnumerator CookoutHands() => Run("cookout_hands", 50);
        [UnityTest] public IEnumerator CookoutRules() => Run("cookout_rules", 30);
        [UnityTest, Category("Slow")] public IEnumerator CookoutBots() => Run("cookout_bots", 100);
        [UnityTest, Category("Slow")] public IEnumerator CookoutCrowd() => Run("cookout_crowd", 90);

        /// <summary>The server-authoritative path: a dedicated server plays Cookout Line with filler bots, a FishNet
        /// client joins and gets the trays, the belt's ingredients and the board props (with their orders, drawn as the
        /// client's board stacks), ingredients move on the client as on the server, and its prompt reads the props.</summary>
        [UnityTest]
        public IEnumerator StateReachesClient()
        {
            using var srv = SessionPeer.Server(LabPort.At(13), dedicated: true, modes: new ModeRegistry());
            var node = NetNode.Client("cl_cook", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Chef" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", LabPort.At(13));
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1, 10, "the client registered");
            srv.Session.RequestMode("cookout_line");
            yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "cookout_line", 10, "the client loads cookout_line");
            var m = (CookoutLineMode)srv.Session.Mode!;
            yield return NetHandshakeTests.Until(() => m.Phase == RoundPhase.Play, 15, "the round starts");
            yield return NetHandshakeTests.Until(() => m.Players().Count >= 4, 5, "filler bots joined");
            var cm = (CookoutLineMode)cl.Session.Mode!;
            bool trays = false, ings = false, moved = false, boards = false;
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 30f && !(trays && ings && moved && boards))
            {
                trays = true;
                for (int t = 0; t < 2; t++)
                    foreach (int id in m.S.Trays[t])
                        if (id >= 0 && !cl.Session.Entities.Has(id))
                            trays = false;
                foreach (int id in m.S.Ings.Keys())
                {
                    if (!cl.Session.Entities.TryGetValue(id, out var ce) || ce == null || !m.S.Ents.TryGetValue(id, out var se))
                        continue;
                    ings = true;
                    if (se.Pos.Z > -7.0f && Vector3.Distance(new Vector3(ce.Position.X, ce.Position.Y, ce.Position.Z), new Vector3(se.Pos.X, se.Pos.Y, se.Pos.Z)) < 0.6f)
                        moved = true;   // came down the belt, and the client sees it where the server has it
                }
                boards = cm.ClOrders[0].Count == m.S.Boards[0].Count && cm.ClOrders[1].Count == m.S.Boards[1].Count && cm.ClOrders[0].Count > 0;
                yield return null;
            }
            Debug.Log(GdFormat.F("PCLAB cookout_client: trays %s, ings %s, belt move %s, boards %s (%d orders), players %d, client entities %d",
                trays ? "yes" : "no", ings ? "yes" : "no", moved ? "yes" : "no", boards ? "yes" : "no", (long)cm.ClOrders[0].Count,
                (long)m.Players().Count, (long)cl.Session.Entities.Count));
            Assert.IsTrue(trays, "every tray reached the client");
            Assert.IsTrue(ings, "ingredients reached the client");
            Assert.IsTrue(moved, "an ingredient came down the belt, and the client has it where the server does");
            Assert.IsTrue(boards, "the board props' orders reached the client's board stacks");
        }
    }
}
