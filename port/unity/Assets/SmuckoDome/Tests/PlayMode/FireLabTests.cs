using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Firefighters;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using R = SmuckoDome.Core.Modes.Firefighters.FireRules;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>port/PHASE4.md P4-FF-09..11: the FIRE WARS labs (scripts/modes/firefighters.gd:1108-1449) on ModeBase +
    /// Core FireRules, as a host (pid 1) ticked by hand; plus the static level and a dedicated server with a FishNet
    /// client that sees the rooms burn, a hose being held and the ammo state. LabPort +6 (labs, one at a time), +7 (net)
    /// and 7868 (ModeSettingsLabTests.FireSettings). Godot 4.7.2 baselines (this worktree, headless, --fixed-fps 60,
    /// LAB_PORT 7869): hose / hose_up out after 3.68 s, holder pushed 0.47 m; molotov lit room 1 after 1.2 s, out 1.86 s
    /// later (peak 0.4), whoosh 1 molotov 1; fire_wall max_z -0.6, full in 0.95 s; fire_cat 80 -&gt; 83; fire_1v1 BLUE
    /// (RED burned, 67.6 s, stocked 36); fire_3v3 BLUE 28-1 at 90 s (stocked 122); fire_8v8 BLUE (RED burned 60.7 s,
    /// stocked 160); fire_bots RED (BLUE burned 54.4 s, thrown 51/21, out 15/20, hosed 28.4/60.6 s).</summary>
    public class FireLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<FirefightersMode> check)
        {
            FirefightersMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(6), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("fire");
                var m = (FirefightersMode)srv.Session.Mode!;
                yield return null;   // (the look-only colliders Build.Box removes go at the end of this frame: the first
                                     // molotov would hit the fence's paint, the lab ticks 120 steps a frame)
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 120 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(m.LabM) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(m.LabM));
                check(m);
            }
            finally
            {
                FirefightersMode.LabOverride = "";
            }
        }

        static double D(FirefightersMode m, string k) => GdVar.Float(m.LabM[k]);
        static long I(FirefightersMode m, string k) => GdVar.Int(m.LabM[k]);
        static bool B(FirefightersMode m, string k) => m.LabM.TryGetValue(k, out var v) && v is bool b && b;

        /// <summary>P4-FF-02/03: build_static + server_start: two houses (solid boxes), the fence is a player-only barrier,
        /// 6 rooms a team (frozen, no collider, fx window), hoses by team size, the two crate buttons.</summary>
        [UnityTest]
        public IEnumerator Builds()
        {
            using var srv = SessionPeer.Server(LabPort.At(6), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("fire");
            var m = (FirefightersMode)srv.Session.Mode!;
            double clock = m.TimeLeft;
            for (int i = 0; i < 5; i++)
                srv.Session.Tick();
            yield return null;
            var ps = srv.Session.PhysicsScene;
            // the RED house's front wall is solid at a window (water stops there), the fence only stops players
            bool house = ps.Raycast(new Vector3(0, 1.7f, 0), Vector3.forward, out var hh, 20f, 1) && Mathf.Abs(hh.point.z - 10f) < 0.05f;   // (Unity +z = Godot -z)
            bool fenceRay = ps.Raycast(new Vector3(5, 1.0f, -1f), Vector3.forward, out _, 2f, 1);
            int rooms = 0, frozenNoCol = 0;
            foreach (var row in m.Rooms)
                foreach (var r in row)
                    if (r != null && r.Valid)
                    {
                        rooms++;
                        if (r.Freeze && r.GetComponentsInChildren<Collider>().Length == 0 && (string?)r.Data["fx"] == "window")
                            frozenNoCol++;
                    }
            int hoses0 = m.HosesOf(0).Count, hoses1 = m.HosesOf(1).Count;
            Debug.Log(GdFormat.F("PCLAB fire_static: house %s, fence blocks layer 1 %s, rooms %d (frozen, no collider %d), hoses %d/%d, time %.0f",
                house ? "yes" : "no", fenceRay ? "yes" : "no", (long)rooms, (long)frozenNoCol, (long)hoses0, (long)hoses1, clock));
            Assert.IsTrue(house, "the RED house front at z = -10 is solid");
            Assert.IsFalse(fenceRay, "the fence is a player-only barrier: layer 1 (water, molotovs) goes through");
            Assert.AreEqual(12, rooms);
            Assert.AreEqual(12, frozenNoCol, "rooms: frozen fx props with no collider");
            Assert.AreEqual(R.HoseCount(1), hoses0, "a team of 1: hose_count(1) hoses");
            Assert.AreEqual(hoses0, hoses1);
            Assert.AreEqual(90.0, clock, 1e-9, "ROUND TIME default 1:30");
            Assert.AreEqual(m.WorldBtns.PosOf("m|crate0"), R.CratePos(0) + new System.Numerics.Vector3(0, 0.6f, 0), "RED's crate button");
        }

        /// <summary>hose (firefighters.gd:1121-1155): RED takes the hose (Use), sprays a burning ground-floor window out,
        /// puts it down. Godot: see the PCLAB line.</summary>
        [UnityTest] public IEnumerator Hose() => Run("hose", 15, m =>
        {
            Assert.IsTrue(B(m, "held"), "held during the spray");
            Assert.IsTrue(B(m, "spraying"), "the hose's state says spraying");
            Assert.AreEqual(3.68, D(m, "out_after_s"), 0.3, "the fire went out (Godot 3.68 s)");
            Assert.IsFalse(B(m, "held_after_drop"), "Use put it down");
        });

        /// <summary>hose_up: the same for the upstairs window, from further back.</summary>
        [UnityTest] public IEnumerator HoseUp() => Run("hose_up", 15, m =>
        {
            Assert.IsTrue(B(m, "held"));
            Assert.IsTrue(B(m, "spraying"));
            Assert.AreEqual(3.68, D(m, "out_after_s"), 0.3, "the upstairs fire went out (Godot 3.68 s)");
            Assert.IsFalse(B(m, "held_after_drop"));
        });

        /// <summary>molotov (:1280-1344): lobbed over the fence it lights BLUE's room 1; a BLUE dummy hoses it out; the
        /// whoosh and the breaking bottle were asked for.</summary>
        [UnityTest] public IEnumerator Molotov() => Run("molotov", 25, m =>
        {
            Assert.AreEqual(1L, I(m, "lit_room"), "lit BLUE's room 1");
            Assert.IsTrue(B(m, "over_fence"));
            Assert.AreEqual(1.2, D(m, "lit_after_s"), 0.15, "lit 1.2 s after the throw (Godot 1.2)");
            Assert.IsTrue(m.LabM.Has("out_after_s"), "the dummy put it out (Godot 1.86 s)");
            Assert.GreaterOrEqual(I(m, "put_out_by_dummy"), 1L);
            Assert.IsTrue(B(m, "ok"), "whoosh >= 1 and molotov >= 1");
        });

        /// <summary>fire_wall (:1176-1232): sprinting and jumping at the fence never crosses it; standing at the crate gives
        /// nothing; a click gives one; BLUE at RED's crate is refused "team"; a full hand is refused "disabled".</summary>
        [UnityTest] public IEnumerator FireWall() => Run("fire_wall", 15, m =>
        {
            Assert.IsFalse(B(m, "crossed"), "never crosses the fence");
            Assert.Less(D(m, "max_z"), 0.3);
            Assert.AreEqual(0L, I(m, "idle_ammo"), "no pads: standing by the crate gives nothing");
            Assert.AreEqual("", m.LabM["press"]);
            Assert.AreEqual(1L, I(m, "after_click"), "a click gives one");
            Assert.AreEqual("team", m.LabM["enemy_crate"]);
            Assert.AreEqual("disabled", m.LabM["full_press"]);
            Assert.AreEqual(3L, I(m, "ammo"));
            Assert.IsTrue(B(m, "ok"));
        });

        /// <summary>fire_cat (:1237-1269): a cat on the ground gives nothing (80%), one thrown into the basket +3% (83).</summary>
        [UnityTest] public IEnumerator FireCat() => Run("fire_cat", 10, m =>
        {
            Assert.AreEqual(80.0, D(m, "hp_after_ground"), 0.01);
            Assert.AreEqual(83.0, D(m, "hp_after_basket"), 0.01);
            Assert.AreEqual(1L, I(m, "rescued"));
            Assert.IsTrue(B(m, "ok"));
        });

        static void War(FirefightersMode m, int per)
        {
            Assert.IsFalse(B(m, "crossed"), "nobody crossed the fence");
            Assert.Greater(I(m, "stocked"), 0L, "bottles taken from the crates");
            var hs = (List<object?>)m.LabM["hoses"]!;
            Assert.AreEqual((long)R.HoseCount(per), GdVar.Int(hs[0]));
            Assert.AreEqual((long)R.HoseCount(per), GdVar.Int(hs[1]));
            Assert.IsTrue(B(m, "ok"));
        }

        [UnityTest] public IEnumerator Fire1v1() => Run("fire_1v1", 100, m => War(m, 1));
        [UnityTest] public IEnumerator Fire3v3() => Run("fire_3v3", 100, m => War(m, 3));
        [UnityTest] public IEnumerator Fire8v8() => Run("fire_8v8", 100, m => War(m, 8));

        /// <summary>fire_bots (:1445-1448): the networked-bot brain, 3 a side: both teams throw &gt;= 4, &gt;= 2 fires out,
        /// both hose &gt; 3 s.</summary>
        [UnityTest] public IEnumerator FireBots() => Run("fire_bots", 100, m =>
        {
            Assert.IsFalse(B(m, "crossed"));
            Assert.GreaterOrEqual(I(m, "thrown_red"), 4L);
            Assert.GreaterOrEqual(I(m, "thrown_blue"), 4L);
            Assert.GreaterOrEqual(I(m, "out_red") + I(m, "out_blue"), 2L);
            Assert.Greater(D(m, "hose_s_red"), 3.0);
            Assert.Greater(D(m, "hose_s_blue"), 3.0);
            Assert.IsTrue(B(m, "ok"));
        });

        /// <summary>A dedicated server and a real FishNet client: the client builds the street, sees every room and hose,
        /// gets the ammo state (FfStateMsg), sees a room burn (the prop's health in its net flags), and its own player,
        /// put by its hose and given Use then throw (the server's input for it), holds the hose and sprays: the hose moves
        /// with it on the client and the client reads the spraying state from the net flags.</summary>
        [UnityTest]
        public IEnumerator FireNet()
        {
            FirefightersMode.LabOverride = "";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(7), dedicated: true, modes: new ModeRegistry());
                var node = NetNode.Client("cl_fire", allowMultiple: true);
                SessionPeer.RegisterAll(node.Facade);
                var r = new Roster(node.Facade) { LocalName = "Sparky" };
                r.StartClient();
                node.Facade.Ready += r.SendRegister;
                using var cl = new SessionPeer(node, r, new ModeRegistry());
                srv.Session.ServerLoadMode("fire");
                var m = (FirefightersMode)srv.Session.Mode!;
                cl.Node.StartClient("127.0.0.1", LabPort.At(7));
                yield return NetHandshakeTests.Until(() => cl.Session.ModeId == "fire" && cl.Net.MyId != 0 && m.Game.PlayersByPeer.ContainsKey(cl.Net.MyId), 10, "the client loads fire and has a body");
                var cm = (FirefightersMode)cl.Session.Mode!;
                yield return NetHandshakeTests.Until(() =>
                {
                    foreach (var row in m.Rooms)
                        foreach (var rm in row)
                            if (rm == null || !cl.Session.Entities.Has(rm.Eid)) return false;
                    foreach (var h in m.Hoses)
                        if (!cl.Session.Entities.Has(h.Eid)) return false;
                    return true;
                }, 10, "every room and hose on the client");
                int cpid = cl.Net.MyId;
                var me = (PlayerBody)m.Game.PlayersByPeer[cpid];
                int team = m.TeamOf(cpid);
                var hose = m.HosesOf(team)[0];
                m.Respawn(me, hose.Position + new System.Numerics.Vector3(0, 0.3f, team == 0 ? -1.0f : 1.0f));
                m.Ignite(team, 1, 0.9, 0);
                int n = 0;
                var aim = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(0, 0.2f, team == 0 ? -1f : 1f));
                Action drive = () =>
                {
                    n++;
                    int b = n > 20 && n < 30 ? 8 : (n > 60 ? 4 : 0);   // Use (take the hose), then hold throw (spray)
                    srv.Session.Inputs[cpid] = new SmuckoDome.Core.Net.InputFrame { Held = (SmuckoDome.Core.Net.Buttons)b, Aim = aim, CamOrigin = SmuckoDome.Core.Gd.GdVec.Inf };
                };
                srv.Session.PreTick += drive;
                bool stateSeen = false, burnSeen = false, hoseSeen = false, sprayFlagSeen = false;
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 20f && !(stateSeen && burnSeen && hoseSeen && sprayFlagSeen))
                {
                    if (cm.ClHas && cm.ClSt.TryGetValue(cpid, out var st) && st.Hose == hose.Eid)
                        stateSeen = true;
                    var room = m.Rooms[team][1]!;
                    if (cl.Session.Entities.TryGetValue(room.Eid, out var cr) && cr is PropBody cp && (cp.NetFlags & 255) >= 50)
                        burnSeen = true;
                    if (m.HeldHose.TryGetValue(cpid, out var hh) && cl.Session.Entities.TryGetValue(hh.Eid, out var ch) && ch is PropBody chp)
                    {
                        if (System.Numerics.Vector3.Distance(chp.Position, hh.Position) < 0.5f && System.Numerics.Vector3.Distance(hh.Position, me.Position) < 1.0f)
                            hoseSeen = true;
                        if ((chp.NetFlags >> 8) >= 1)
                            sprayFlagSeen = true;
                    }
                    yield return null;
                }
                srv.Session.PreTick -= drive;
                Debug.Log(GdFormat.F("PCLAB fire_net: state %s (%d rows), burn %s, hose held %s, spray flag %s, client entities %d", stateSeen ? "yes" : "no", (long)cm.ClSt.Count,
                    burnSeen ? "yes" : "no", hoseSeen ? "yes" : "no", sprayFlagSeen ? "yes" : "no", (long)cl.Session.Entities.Count));
                Assert.IsTrue(stateSeen, "the client's state row names the hose it holds");
                Assert.IsTrue(burnSeen, "a burning room's intensity reached the client");
                Assert.IsTrue(hoseSeen, "the held hose sits with its holder on the client");
                Assert.IsTrue(sprayFlagSeen, "the hose's spraying state reached the client");
            }
            finally
            {
                FirefightersMode.LabOverride = "";
            }
        }
    }
}
