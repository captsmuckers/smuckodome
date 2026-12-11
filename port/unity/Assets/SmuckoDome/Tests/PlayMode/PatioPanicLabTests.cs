using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.PatioPanic;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using R = SmuckoDome.Core.Modes.PatioPanic.PatioRules;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>port/PHASE4.md P4-PP-02..07: the Patio Panic labs (games/patio_panic/game.gd:910-1071) on RoundModeBase +
    /// Core PatioRules, as a host (pid 1) ticked by hand; plus the static level and a FishNet client that sees the
    /// boards drop. LabPort +10..+19.</summary>
    public class PatioPanicLabTests
    {
        static IEnumerator Run(string lab, ushort port, double maxSecs, Action<PatioPanicMode> check)
        {
            PatioPanicMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(port, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("patio_panic");
                var m = (PatioPanicMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                    {
                        srv.Session.Tick();
                        if (srv.Session.Mode == m && (lab == "pp_match" || lab == "pp_big"))
                            m.IsOver();
                    }
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                        d[kv.Key] = kv.Value;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported");
                Assert.IsFalse(m.LabM.Has("FAIL"), lab + ": " + (m.LabM.Has("FAIL") ? m.LabM["FAIL"] : ""));
                check(m);
            }
            finally
            {
                PatioPanicMode.LabOverride = "";
            }
        }

        /// <summary>P4-PP-02: build_static (game.gd:142-192): the invisible rim walls are solid, the water has no
        /// collider, the pool floor and the lounge deck do; the deck is grid x grid board entities plus 4 flags.</summary>
        [UnityTest]
        public IEnumerator BuildsStatic()
        {
            using var srv = SessionPeer.Server(LabPort.At(10), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("patio_panic");
            var m = (PatioPanicMode)srv.Session.Mode!;
            for (int i = 0; i < 5; i++)
                srv.Session.Tick();
            yield return null;   // Destroy() of the look-only colliders lands at the end of the frame
            int rims = 0;
            bool waterSolid = true, waterSeen = false;
            foreach (Transform c in m.transform)
            {
                if (c.name == "rim" && c.GetComponent<BoxCollider>() != null)
                    rims++;
                if (c.name == "water")
                {
                    waterSeen = true;
                    waterSolid = c.GetComponent<Collider>() != null;
                }
            }
            // the pool floor (top at FLOOR_Y, off the deck) and the lounge deck are solid: rays straight down hit them;
            // a ray onto the middle board hits the board (a kinematic entity with a collider, also headless)
            var ps = srv.Session.PhysicsScene;   // the session's own physics scene
            bool floor = ps.Raycast(new Vector3(8, 5, 8), Vector3.down, out var hf, 20f) && Mathf.Abs(hf.point.y - (float)R.FloorY) < 0.3f;
            var lounge = R.Lounge;
            bool deck = ps.Raycast(new Vector3(lounge.X, 5, -lounge.Z), Vector3.down, out var hl, 20f) && hl.point.y > 0.1f;
            bool board = ps.Raycast(new Vector3(0, 5, 0), Vector3.down, out var hb, 20f) && Mathf.Abs(hb.point.y) < 0.05f;
            int boards = m.Tiles.Count;
            Debug.Log(GdFormat.F("PCLAB pp_static: rims %d, water seen %s solid %s, floor hit %s at %.2f, lounge %s, boards %d (grid %d), flags %d",
                (long)rims, waterSeen ? "yes" : "no", waterSolid ? "yes" : "no", floor ? "yes" : "no", hf.point.y, deck ? "yes" : "no", (long)boards, (long)m.S.Grid, (long)m.Flags.Count));
            Assert.AreEqual(4, rims, "4 invisible rim walls");
            Assert.IsTrue(waterSeen, "the water box");
            Assert.IsFalse(waterSolid, "water has no collider");
            Assert.IsTrue(floor, "the pool floor is solid at FLOOR_Y (the ray passes the water)");
            Assert.IsTrue(deck, "the lounge deck is solid");
            Assert.IsTrue(board, "the middle board is solid (top at y 0)");
            Assert.AreEqual(m.S.Grid * m.S.Grid, boards, "grid x grid boards");
            Assert.AreEqual(4, m.Flags.Count, "4 corner flags");
        }

        /// <summary>P4-PP-05 pp_call (game.gd:912-960): only non-called boards shake; the host on the called colour stays
        /// dry; the bot on another colour is out and on the lounge; every board comes back up.</summary>
        [UnityTest] public IEnumerator PpCall() => Run("pp_call", LabPort.At(11), 40, m =>
        {
            Assert.AreEqual(0L, (long)m.LabM["wrong_boards"]!);
            Assert.Greater((long)m.LabM["shaking"]!, 0L);
            Assert.IsTrue((bool)m.LabM["host_safe"]!);
            Assert.IsTrue((bool)m.LabM["bot_out"]!);
            Assert.AreEqual((long)m.LabM["boards"]!, (long)m.LabM["boards_back"]!);
        });

        /// <summary>P4-PP-05 pp_judge (game.gd:967-989): the hopping host is judged out within JUDGE_T + 0.05 of the
        /// drop; the bot on the called board stays in.</summary>
        [UnityTest] public IEnumerator PpJudge() => Run("pp_judge", LabPort.At(12), 40, m =>
        {
            Assert.LessOrEqual((double)m.LabM["out_after_drop"]!, R.JudgeT + 0.05);
            Assert.GreaterOrEqual((long)m.LabM["judged"]!, 1L);
            Assert.IsTrue((bool)m.LabM["bot_in"]!);
        });

        /// <summary>P4-PP-06 pp_shove (game.gd:994-1050): the bump hits, never knocks down, never puts the bot in the
        /// pool alone, about 1-1.5 m mid-deck, stops short of the deck edge, small rise.</summary>
        [UnityTest] public IEnumerator PpShove() => Run("pp_shove", LabPort.At(13), 30, m =>
        {
            Assert.IsTrue((bool)m.LabM["mid_hit"]! && (bool)m.LabM["edge_hit"]!);
            Assert.GreaterOrEqual((double)m.LabM["mid_dist"]!, 0.8);
            Assert.LessOrEqual((double)m.LabM["mid_peak"]!, 1.6);
        });

        /// <summary>P4-PP-07 pp_overtime (game.gd:436-441): the buzzer with 3 dry goes to overtime and ends there with
        /// exactly one winner.</summary>
        [UnityTest] public IEnumerator PpOvertime() => Run("pp_overtime", LabPort.At(14), 120, m =>
        {
            Assert.AreEqual(1L, (long)m.LabM["winners"]!);
            Assert.IsTrue((bool)m.LabM["ended_in_overtime"]!);
        });

        /// <summary>P4-PP-07 pp_match (game.gd:1053-1071): host + 7 bots, a whole match: one winner, outs &gt;= players,
        /// no repeated call, the squeeze leaves at most 2 safe boards, round lengths in range.</summary>
        [UnityTest] public IEnumerator PpMatch() => Run("pp_match", LabPort.At(15), 600, m =>
        {
            Assert.AreEqual(1L, (long)m.LabM["winners"]!);
            Assert.AreEqual(0L, (long)m.LabM["repeats"]!);
            Assert.LessOrEqual((long)m.LabM["squeeze_max"]!, (long)R.SqueezeSafe);
        });

        /// <summary>P4-PP-07 pp_big: the same at the lobby cap (16 players, 8x8 deck); the card lists all 16.</summary>
        [UnityTest]
        public IEnumerator PpBig()
        {
            yield return Run("pp_big", LabPort.At(16), 900, m =>
            {
                Assert.AreEqual(1L, (long)m.LabM["winners"]!, "one winner");
                Assert.AreEqual(16L, (long)m.LabM["players"]!, "16 players");
                Assert.AreEqual(8, m.MaxGrid, "an 8x8 deck for 16");
                var c = ((GameSession)m.Game).LastCard;
                Assert.IsNotNull(c, "the results card");
                Debug.Log("PCLAB pp_big card: " + c!.Line());
                Assert.AreEqual(16, c.Rows.Count, "the card lists all 16");
            });
        }

        /// <summary>The server-authoritative path: a dedicated server runs pp_match (7 server bots), a FishNet client
        /// joins and gets every board and flag entity; while the server's boards shake the client sees their
        /// net_flags blink, and when they drop the client's puppets fall under the water too.</summary>
        [UnityTest]
        public IEnumerator PpClientSeesTheDeck()
        {
            PatioPanicMode.LabOverride = "pp_match";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(17), dedicated: true, modes: new ModeRegistry());
                var node = NetNode.Client("cl_pp", allowMultiple: true);
                SessionPeer.RegisterAll(node.Facade);
                var r = new Roster(node.Facade) { LocalName = "Pat" };
                r.StartClient();
                node.Facade.Ready += r.SendRegister;
                using var cl = new SessionPeer(node, r, new ModeRegistry());
                srv.Session.ServerLoadMode("patio_panic");
                var m = (PatioPanicMode)srv.Session.Mode!;
                cl.Node.StartClient("127.0.0.1", LabPort.At(17));
                yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "patio_panic", 10, "the client loads patio_panic");
                yield return NetHandshakeTests.Until(() =>
                {
                    foreach (var e in m.Tiles)
                        if (e == null || !cl.Session.Entities.Has(e.Eid)) return false;
                    return m.Tiles.Count > 0;
                }, 10, "every board on the client");
                bool blinkSeen = false, dropSeen = false;
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 30f && !(blinkSeen && dropSeen))
                {
                    for (int i = 0; i < m.Tiles.Count && i < m.S.TState.Count; i++)
                    {
                        var e = m.Tiles[i];
                        if (e == null || !e.Valid || !cl.Session.Entities.TryGetValue(e.Eid, out var ce) || ce == null)
                            continue;
                        if ((ce.NetFlags & 1) != 0)
                            blinkSeen = true;
                        if (ce.Position.Y < (float)R.WaterY)
                            dropSeen = true;
                    }
                    yield return null;
                }
                Debug.Log("PCLAB pp_client: blink " + blinkSeen + ", drop " + dropSeen + ", calls " + m.S.CallsTotal + ", client entities " + cl.Session.Entities.Count);
                Assert.IsTrue(blinkSeen, "a shaking board's net_flags reached the client");
                Assert.IsTrue(dropSeen, "a dropped board fell under the water on the client");
            }
            finally
            {
                PatioPanicMode.LabOverride = "";
            }
        }
    }
}
