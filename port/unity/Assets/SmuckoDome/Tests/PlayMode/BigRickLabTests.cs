using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.BigRick;
using UnityEngine;
using UnityEngine.TestTools;
using R = SmuckoDome.Core.Modes.BigRick.RickRules;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>P4-BR-14: Big Rick's static level (game.gd:274-397) as a hand-ticked host. Every part is built; the deck is
    /// walkable at DECK_Y, the trampoline's top and a table are solid; Rick stands at home with his capsule (and nothing
    /// else) in the way; each keg's PUMP is a HOLD world button: a player at its spot aiming at it and holding {grab} pumps
    /// every tick (OnHold) without grabbing anything, and letting go stops it. (LabPort +5.)</summary>
    public class BigRickLabTests
    {
        [UnityTest]
        public IEnumerator Static()
        {
            using var srv = SessionPeer.Server(LabPort.At(5), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            var gs = srv.Session;
            gs.ServerLoadMode("big_rick");
            var m = (BigRickMode)gs.Mode!;
            for (int i = 0; i < 60; i++) gs.Tick();
            yield return null;
            var ph = (SessionPhysics)gs.Physics;
            float? Down(float x, float z) => ph.Ray(new Vec3(x, 12, z), new Vec3(x, -2, z), 1u) is RayHit h ? h.Position.Y : (float?)null;
            var deck = Down(0, -15);
            var tramp = Down((float)R.Tramp.X, (float)R.Tramp.Z);
            var table = Down((float)R.Tables[0].X, (float)R.Tables[0].Z);
            var lawn = Down(0, 8);
            var front = ph.Ray(new Vec3(0, 2.5f, 6), new Vec3(0, 2.5f, -10), 1u) is RayHit rh ? rh.Position.Z : float.NaN;
            var mouth = m.Rick.MouthWorld();
            Assert.IsTrue(gs.PlayersByPeer.TryGetValue(1, out var hp), "the host's body");
            var host = (PlayerBody)hp;
            int Pumps(int ticks, int held)
            {
                int before = m.PumpHeldTicks;
                for (int i = 0; i < ticks; i++)
                {
                    gs.Inputs[1] = new InputFrame { Held = (Buttons)held, Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
                    m.WorldBtns.AimAt(1, "m|pump0");
                    gs.Tick();
                }
                return m.PumpHeldTicks - before;
            }
            var spot = m.WorldBtns.SpotFor("m|pump0");
            host.LabPlace(spot + new Vec3(0, 1.0f, 0));
            for (int i = 0; i < 30; i++) gs.Tick();
            int off = Pumps(60, (int)Buttons.Grab);   // APPETIZERS: no hoses out, the PUMP is off (game.gd:3130 button_enabled)
            Pumps(10, 0);
            m.LabSpawnHoses();
            int idle = Pumps(30, 0);
            int held = Pumps(60, (int)Buttons.Grab);
            bool grabbed = host.GrabTarget != null;
            int after = Pumps(30, 0);
            Debug.Log(GdFormat.F("PCLAB br_static: built %s; deck top %.2f, tramp top %.2f, table top %.2f, lawn %.2f; Rick's capsule front z %.2f, mouth %.2f,%.2f,%.2f; pump spot %.2f,%.2f, held ticks with no hoses %d / idle %d / holding %d / after %d, grabbed %s",
                string.Join(",", m.Built), (double)(deck ?? -9), (double)(tramp ?? -9), (double)(table ?? -9), (double)(lawn ?? -9), (double)front,
                (double)mouth.X, (double)mouth.Y, (double)mouth.Z, (double)spot.X, (double)spot.Z, (long)off, (long)idle, (long)held, (long)after, grabbed.ToString()));
            CollectionAssert.IsSubsetOf(new[] { "deck", "grill", "table", "keg0", "keg1", "tramp", "pool", "cooler" }, m.Built);
            Assert.AreEqual(R.DeckY, deck ?? -9, 0.02, "the deck's top at DECK_Y");
            Assert.AreEqual(0.80, tramp ?? -9, 0.02, "the trampoline's top");
            Assert.AreEqual(0.80, table ?? -9, 0.02, "the table's top (its collider)");
            Assert.AreEqual(0.0, lawn ?? -9, 0.02, "the lawn");
            Assert.AreEqual(R.RickHome.Z + 0.2 + 1.45, front, 0.05, "Rick's capsule (r 1.45, centre z +0.2) is what stops a ray at 2.5 m");
            Assert.AreEqual(3.36, mouth.Y, 0.05, "the idle mouth height (the Godot rig's 3.36)");
            Assert.AreEqual(0, off, "no hoses out (APPETIZERS): the PUMP is off");
            Assert.AreEqual(0, idle, "no pumping without {grab}");
            Assert.Greater(held, 50, "holding {grab} on PUMP pumps every tick");
            Assert.IsFalse(grabbed, "the button keeps the grab (nothing in hand)");
            Assert.AreEqual(0, after, "letting go stops it");
        }

        /// <summary>P4-BR-16: the server wiring on Core RickRules. boss_run (3 lab bots + the host, all on bot_input): 4
        /// bodies, the rent prop, APPETIZERS stocked (2 tables x 4 + 2 melons); then 60 s of the crew feeding him: food is
        /// thrown and eaten (AWAKE drops), Rick attacks (decals), the status reaches the host's screen and his body follows
        /// the rules (pose, position).</summary>
        [UnityTest]
        public IEnumerator Spawns()
        {
            BigRickMode.LabOverride = "boss_run";
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(5), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                var gs = srv.Session;
                gs.ServerLoadMode("big_rick");
                var m = (BigRickMode)gs.Mode!;
                var said = new System.Collections.Generic.List<string>();
                gs.Announced += (t, big) => said.Add(t);
                for (int i = 0; i < 30; i++) gs.Tick();
                yield return null;
                var s = m.S;
                int bodies = gs.PlayersByPeer.Count;
                bool rent = m.Rent != null && m.Rent.Valid;
                int food0 = s.Food.Count, props0 = 0;
                foreach (var e in gs.Entities.Values())
                    if (e is PropBody pr && pr.Valid && pr.Meta.ContainsKey("food")) props0++;
                string phase0 = m.Phase.ToString();
                double total = s.Total;
                var poses = new System.Collections.Generic.HashSet<string>();
                var kinds = new System.Collections.Generic.HashSet<string>();
                int marksMax = 0;
                (string Mesh, double Half, double Scale, double Yaw)? wedge = null;
                var sts = new System.Collections.Generic.HashSet<string>();
                double rickMoved = 0;
                var r0 = s.RickPos;
                for (int sec = 0; sec < 64; sec++)
                {
                    for (int i = 0; i < 60; i++)
                    {
                        gs.Tick();
                        poses.Add(m.Rick.Pose);
                        sts.Add(s.St);
                        if (m.Decals != null)
                        {
                            int vis = 0;
                            foreach (var mk in m.Decals.Marks)
                                if (mk.Visible)
                                {
                                    vis++;
                                    kinds.Add(mk.Kind);
                                    if (mk.Kind == "wedge" && wedge == null) wedge = (mk.Mesh, mk.HalfDeg, mk.Scale.X, mk.Yaw);
                                }
                            marksMax = Math.Max(marksMax, vis);
                        }
                    }
                    rickMoved = Math.Max(rickMoved, Vec3.Distance(r0, s.RickPos));
                    if (sec % 8 == 7) yield return null;
                }
                int mouth = 0;
                foreach (var kv in s.MouthHits) mouth += kv.Value;
                int eatenFood = 0;
                double dealt = 0;
                foreach (var kv in s.Dealt) dealt += kv.Value;
                var calls = new System.Collections.Generic.List<string>();
                foreach (var kv in m.CallN) calls.Add(kv.Key + ":" + kv.Value);
                var snd = new System.Collections.Generic.List<string>();
                foreach (var kv in m.SndN) snd.Add(kv.Key + ":" + kv.Value);
                var sfx = new System.Collections.Generic.List<string>();
                foreach (var kv in m.SfxN) sfx.Add(kv.Key + ":" + kv.Value);
                Debug.Log(GdFormat.F("PCLAB big_rick_spawns: %d bodies, rent %s, food %d (props %d), %s; hp %.1f; after 64 s: course %d %s, awake %.1f/%.1f, mouth hits %d, dealt %.1f, sts [%s], poses [%s], rick moved %.1f m, status %d, decals %d, calls [%s], sounds [%s], sfx [%s]",
                    (long)bodies, rent ? "yes" : "no", (long)food0, (long)props0, phase0, total, (long)s.RoundN, m.Phase.ToString(), s.Awake, s.Total, (long)mouth, dealt,
                    string.Join(",", sts), string.Join(",", poses), rickMoved, (long)m.StatusGot, (long)m.DecalsGot, string.Join(" ", calls), string.Join(" ", snd), string.Join(" ", sfx)));
                Assert.AreEqual(4, bodies, "the host + 3 lab bots");
                Assert.IsTrue(rent, "the rent prop");
                Assert.AreEqual(10, food0, "APPETIZERS: 2 tables x 4 + 2 melons");
                Assert.AreEqual(food0, props0, "every food the rules track is a prop");
                Assert.Greater(m.StatusGot, 0, "the status reached the host's screen");
                Assert.Greater(m.CallN.Get("Throw", 0), 0, "the bots threw food");
                Assert.Greater(dealt, 0.0, "food landed: AWAKE dropped");
                Assert.Greater(m.DecalsGot, 0, "Rick attacked (red marks)");
                Assert.Greater(poses.Count, 1, "his body showed the rules' poses");
                Debug.Log("PCLAB big_rick_said: " + string.Join(" | ", said));
                Debug.Log(GdFormat.F("PCLAB big_rick_view: marks max %d, kinds [%s], a wedge mesh %s half %.0f scale %.2f yaw %.2f; bar aw %.3f target %.3f flashes %d course %d; zzz %d",
                    (long)marksMax, string.Join(",", kinds), wedge?.Mesh ?? "-", wedge?.Half ?? -1, wedge?.Scale ?? -1, wedge?.Yaw ?? -9, m.Bar?.Aw ?? -1, m.Bar?.AwTarget ?? -1, (long)(m.Bar?.Flashes ?? -1), (long)(m.Bar?.Course ?? -1), (long)m.ZzzN));
                Assert.Greater(marksMax, 0, "the host's screen drew Rick's marks");
                Assert.IsTrue(wedge != null && wedge.Value.Mesh == "fan" && wedge.Value.Half > 0, "a red wedge is drawn as a fan of its half-angle");
                Assert.IsNotNull(m.Bar, "the boss bar was fed");
                Assert.GreaterOrEqual(m.Bar!.Flashes, 1, "the 66% notch flashed as AWAKE passed it");
                CollectionAssert.Contains(said, "APPETIZERS DONE", "the course end is game.gd's _round_result_text (RoundResultTextInstead)");
            }
            finally
            {
                BigRickMode.LabOverride = "";
            }
        }

        static IEnumerator RunLab(string lab, double maxSecs, string want = "ok", string key = "result")
        {
            BigRickMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(5), dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                var gs = srv.Session;
                gs.ServerLoadMode("big_rick");
                var m = (BigRickMode)gs.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60)
                {
                    for (int i = 0; i < 240 && !m.LabDone; i++, ticks++)
                        gs.Tick();
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    d[kv.Key] = kv.Value is int i32 ? (long)i32 : kv.Value;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " never reported: " + GdJson.Stringify(d));
                Assert.AreEqual(want, m.LabM.Get(key, ""), lab + ": " + GdJson.Stringify(d));
            }
            finally
            {
                BigRickMode.LabOverride = "";
            }
        }

        /// <summary>P4-BR-23 boss_run: a whole 3-course match, 3 lab bots + the host (Godot this PC: verdict ok, loss,
        /// 17 mouth hits, 205 s).</summary>
        [UnityTest] public IEnumerator Run() => RunLab("boss_run", 260, "ok", "verdict");
        /// <summary>P4-BR-23 boss_scale: 12 players.</summary>
        [UnityTest] public IEnumerator Scale12() => RunLab("boss_scale", 260, "ok", "verdict");
        /// <summary>P4-BR-23 boss_scale_16: 16 players.</summary>
        [UnityTest] public IEnumerator Scale16() => RunLab("boss_scale_16", 260, "ok", "verdict");
        /// <summary>P4-BR-19 boss_mouth (Godot this PC: ok; 5m / 8m / 12m / deck 1.0, raw 0.93 / 0.8 / 0.8, belly 0 in, 10
        /// boops).</summary>
        [UnityTest] public IEnumerator Mouth() => RunLab("boss_mouth", 900);
        /// <summary>P4-BR-19 boss_mouth_reach (Godot: ok; every spot hit 1.0; idle mouth 3.36).</summary>
        [UnityTest] public IEnumerator MouthReach() => RunLab("boss_mouth_reach", 600);
        /// <summary>P4-BR-21 boss_tells (Godot: ok; every attack hits its still bots only).</summary>
        [UnityTest] public IEnumerator Tells() => RunLab("boss_tells", 120);
        /// <summary>P4-BR-22 boss_snack (Godot: ok; A rescued, B eaten and spat inside, C fed 12.0 dmg in 1 try).</summary>
        [UnityTest] public IEnumerator Snack() => RunLab("boss_snack", 120);
        /// <summary>P4-BR-20 boss_keg (MAIN COURSE): every distance's stream can reach his mouth; he tips in time with a small
        /// crew, a bot on the PUMP button, and a crowd (Godot this PC: ok, small 10.5 s, pumped 4.9 s, crowd 17.4 s,
        /// psi_max 1.0, button_press "").</summary>
        [UnityTest] public IEnumerator Keg() => RunLab("boss_keg", 200);
        /// <summary>P4-BR-23 boss_leave: one of four leaves 3 s in; a 3-crew Rick at the same AWAKE %.</summary>
        [UnityTest] public IEnumerator Leave() => RunLab("boss_leave", 30);

        /// <summary>P4-BR-23 big_rick_settings (round_settings_lab.gd: DIFFICULTY applies to the level): HARD in the store,
        /// then the reload a setting's change does, gives a bigger Big Rick (DIFFICULTY_HP 1.35).</summary>
        [UnityTest]
        public IEnumerator Settings()
        {
            MemorySettings.Process.Clear();
            using var srv = SessionPeer.Server(LabPort.At(5), dedicated: false, modes: new ModeRegistry());
            srv.Manual = true;
            srv.Session.ServerLoadMode("big_rick");
            var store = srv.Session.PrematchN!.Store;
            var rows = new System.Collections.Generic.List<string>();
            foreach (var r in store.Rows())
                rows.Add(r.Id);
            var m0 = (BigRickMode)srv.Session.Mode!;
            for (int i = 0; i < 30; i++) srv.Session.Tick();
            double before = m0.S.Total;
            store.Values["difficulty"] = "hard";
            srv.Session.PrematchN!.Clock.Switching = true;
            srv.Session.ServerLoadMode("big_rick");
            var m1 = (BigRickMode)srv.Session.Mode!;
            for (int i = 0; i < 30; i++) srv.Session.Tick();
            double after = m1.S.Total;
            Debug.Log(GdFormat.F("PCLAB big_rick_settings: rows=%s hp normal %.1f, hard %.1f (x%.3f), difficulty %s", string.Join(",", rows), before, after, after / before, m1.S.Difficulty));
            CollectionAssert.Contains(rows, "difficulty");
            Assert.AreEqual("hard", m1.S.Difficulty);
            Assert.AreEqual(1.35, after / before, 0.001, "HARD: 135% AWAKE");
            yield return null;
        }
    }
}
