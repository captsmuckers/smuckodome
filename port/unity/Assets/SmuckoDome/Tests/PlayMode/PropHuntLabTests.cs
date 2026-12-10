using System;
using System.Collections;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Modes.PropHunt;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>Wave 4: the Just a Lamp labs that need no bots (games/prop_hunt/game.gd:2102-2581) on RoundModeBase + Core
    /// PhRules, as a host (pid 1) ticked by hand, and a real client. Godot baselines (headless, --fixed-fps 60):
    /// ph_disguise chair then plant, collider (0.408, 1.0, 0.408) / (0.342, 1.11, 0.389), plant walk 4.36 m/s, locked, 0 m;
    /// ph_step every small kind up to z ~-5.1; ph_wrong 1 wrong, stunned 1.5 s; ph_tag found 1, 0.65 s after release;
    /// ph_hide closest 2.65 m, host still, 2 taunts, 0 scrapes, props win; ph_taunt gaps 20.0 then 10.0;
    /// ph_rules ok (chair 12, fridge 90, back 60, stale move 0.55). ph_match / ph_bots wait for Core PhBots (P4-PH-05/06).
    /// (Labs: LAB_PORT 7843, the client 7844.)</summary>
    public class PropHuntLabTests
    {
        static IEnumerator Run(string lab, double maxSecs, Action<PropHuntMode>? check = null)
        {
            PropHuntMode.LabOverride = lab;
            try
            {
                using var srv = SessionPeer.Server(7843, dedicated: false, modes: new ModeRegistry());
                srv.Manual = true;
                srv.Session.ServerLoadMode("prop_hunt");
                var m = (PropHuntMode)srv.Session.Mode!;
                int ticks = 0;
                while (!m.LabDone && ticks < maxSecs * 60 && srv.Session.Mode == m)
                {
                    for (int i = 0; i < 60 && !m.LabDone; i++, ticks++)
                        srv.Session.Tick();
                    yield return null;
                }
                var d = new GdDict<string, object?>();
                foreach (var kv in m.LabM)
                    if (!kv.Key.StartsWith("_", StringComparison.Ordinal))
                        d[kv.Key] = kv.Value is int i32 ? (long)i32 : kv.Value;
                Debug.Log("PCLAB " + lab + ": " + GdJson.Stringify(d) + " game_s=" + (ticks / 60.0).ToString("F1"));
                Assert.IsTrue(m.LabDone, lab + " reported: " + GdJson.Stringify(d));
                Assert.AreEqual("ok", m.LabM.Get("result", ""), lab + ": " + GdJson.Stringify(d));
                check?.Invoke(m);
            }
            finally
            {
                PropHuntMode.LabOverride = "";
            }
        }

        [UnityTest] public IEnumerator PhDisguise() => Run("ph_disguise", 30);
        [UnityTest] public IEnumerator PhStep() => Run("ph_step", 40);
        [UnityTest] public IEnumerator PhWrong() => Run("ph_wrong", 30);
        [UnityTest] public IEnumerator PhTag() => Run("ph_tag", 30);
        /// <summary>ph_hide, plus the bots' blocked(pos) (Core PhBots' find_slot query): the slot auto_hide found is free; the
        /// classic west-wall chair's ring spot pushed into the wall (x -17.08) is blocked.</summary>
        [UnityTest]
        public IEnumerator PhHide() => Run("ph_hide", 45, m =>
        {
            m.Sync();
            var slot = m.S.Slots[1];
            var chair = new System.Numerics.Vector3(-16.4f, 0, -7.0f);
            var sz = SmuckoDome.Core.Modes.PropHunt.PhRules.Kinds[0].Size;
            var wall = chair + new System.Numerics.Vector3(-(System.Math.Max(sz.X, sz.Z) + 0.25f), 0, 0);
            bool free = m.Blocked(slot), walled = m.Blocked(wall);
            Debug.Log(GdFormat.F("PCLAB ph_blocked: slot %.2f,%.2f blocked %s; wall ring spot %.2f,%.2f blocked %s", (double)slot.X, (double)slot.Z,
                free.ToString(), (double)wall.X, (double)wall.Z, walled.ToString()));
            Assert.IsFalse(free, "the slot auto_hide took is free (the host stands in it: players don't block)");
            Assert.IsTrue(walled, "a ring spot in the wall is blocked");
        });
        [UnityTest] public IEnumerator PhTaunt() => Run("ph_taunt", 90);
        [UnityTest] public IEnumerator PhRules() => Run("ph_rules", 30);
        [UnityTest] public IEnumerator PhProcgen() => Run("ph_procgen", 10);

        /// <summary>Server + a real client (FishNet, real time): the client gets the state and builds the round's house from
        /// the plan in it.</summary>
        [UnityTest]
        public IEnumerator PhNet()
        {
            using var srv = SessionPeer.Server(7844, dedicated: false, modes: new ModeRegistry());
            srv.Session.RequestMode("prop_hunt");
            yield return NetHandshakeTests.Until(() => srv.Session.Mode is PropHuntMode, 10, "the host loaded the mode");
            var m = (PropHuntMode)srv.Session.Mode!;
            var node = SmuckoDome.Net.NetNode.Client("cl_PhNet", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "PhNet" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.StartClient("127.0.0.1", 7844);
            yield return NetHandshakeTests.Until(() => cl.Session.Mode is PropHuntMode cm && cm.Cl != null && cm.Cl.Its.Count > 0, 20, "the client got the state");
            var cm = (PropHuntMode)cl.Session.Mode!;
            Debug.Log(GdFormat.F("PCLAB ph_net: server plan %s, client plan %s (built %d), its %d, client phase %s, scenery on the client %d",
                string.Join(",", m.Plan), string.Join(",", cm.Plan), (long)cm.DressBuilds, (long)cm.Cl!.Its.Count, cm.Cl.Ph, (long)CountScenery(cl.Session)));
            Assert.AreEqual(string.Join(",", m.Plan), string.Join(",", cm.Plan), "the client built the round's house");
            Assert.Greater(CountScenery(cl.Session), 90, "the scenery reached the client");
        }

        static int CountScenery(GameSession gs)
        {
            int n = 0;
            foreach (var e in gs.Entities.Values())
                if (PropHuntMode.KindOf(e) >= 0)
                    n++;
            return n;
        }
    }
}
