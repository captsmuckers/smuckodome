using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.LunchWars;
using SmuckoDome.Game;
using SmuckoDome.Modes.LunchWars;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// P4-LW-27 on real peers: a Lunch Wars server and a real client (Ivy). The server sends the client state's two
    /// channels every 0.25 s (lunch_wars.gd _net_send; the bytes are Core's LunchNet, golden-checked against Godot's
    /// _pack_slow / _pack_fast); the client rebuilds R.Cs from them (_c_slow / _c_fast / _cl_rebuild), so its LEDs read
    /// the match as the host's do. Checked against what the server would send Ivy now: the clock within a send, the kids
    /// and their heroes, towers, lunch states, walls, queues, boss timers, Ivy's own wallet and record; the host gets
    /// nothing (it reads R.Cs directly); the slow channel is only resent when it changes.
    /// </summary>
    public class LunchNetPlayTests
    {
        [UnityTest]
        public IEnumerator ClientStateReachesTheClient()
        {
            var kids = new List<SessionPeer>();
            var M = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lunch");
                yield return srv.UntilTicks(() => gs.Mode is LunchWarsMode, 10, "the lunch mode");
                var sm = (LunchWarsMode)gs.Mode!;
                var ivy = DeadlineLabTests.Join(LabPort.At(8), "Ivy", kids);
                int pid = 0;
                LunchWarsMode? cm = null;
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                        if (kv.Value.Name == "Ivy") pid = kv.Key;
                    cm = ivy.Session.Mode as LunchWarsMode;
                    return pid != 0 && sm.R.SlotOf(pid) != null && cm != null && cm.R.Cs != null && cm.FastIn >= 4 && cm.R.Cs.Me != null;
                }, 30, "Ivy in a slot with the client state");
                var cl = cm!;
                // what the server would send Ivy now (its R.Cs is the host's view; Ivy's own record is hers)
                var want = sm.R.ClientState(pid);
                var got = cl.R.Cs!;
                M["clk"] = new List<object?> { Math.Round(want.Clk, 2), got.Clk };
                M["kids"] = new List<object?> { (long)want.Kids.Count, (long)got.Kids.Count };
                Assert.Less(Math.Abs(want.Clk - got.Clk), 0.6, "the clock within a couple of sends");
                Assert.AreEqual(want.Pick, got.Pick, "the pick phase");
                Assert.AreEqual(want.Kids.Count, got.Kids.Count, "every kid");
                foreach (var kv in want.Kids)
                {
                    Assert.IsTrue(got.Kids.Has(kv.Key), "kid " + kv.Key);
                    Assert.AreEqual(kv.Value.H, got.Kids[kv.Key].H, "kid " + kv.Key + "'s hero");
                    Assert.AreEqual(kv.Value.T, got.Kids[kv.Key].T, "kid " + kv.Key + "'s team");
                    Assert.AreEqual(kv.Value.Lv, got.Kids[kv.Key].Lv);
                }
                for (int t = 0; t < 2; t++)
                {
                    Assert.AreEqual(want.Ls[t], got.Ls[t], "lunch state " + t);
                    Assert.AreEqual(want.Walls[t], got.Walls[t], "walls " + t);
                    for (int i = 0; i < 5; i++)
                        Assert.AreEqual(want.Tw[t][i], got.Tw[t][i], "tower " + t + "." + i);
                    for (int lane = 0; lane < 2; lane++)
                    {
                        Assert.AreEqual(Math.Min(255, want.Q[t][lane]), got.Q[t][lane], "queue");
                        Assert.AreEqual(want.Broken[t][lane], got.Broken[t][lane], "broken lane");
                        Assert.AreEqual(want.Boss[t][lane], got.Boss[t][lane], 0.051, "boss timer");
                    }
                }
                Assert.AreEqual(sm.R.SlotOf(pid)!.Wallet, (double)got.MeW, 0.5, "Ivy's own wallet (me.w)");
                Assert.AreEqual(want.Me!.Emx, got.Me!.Emx, "Ivy's own record");
                M["me_w"] = got.MeW;
                // the host reads R.Cs directly: nothing comes to it; the slow channel only when it changed
                Assert.AreEqual(0, sm.SlowIn + sm.FastIn, "the host gets no channel messages");
                Assert.Greater(sm.NetOut.N, 3);
                Assert.IsTrue(sm.NetOut.Knows(pid) && !sm.NetOut.Knows(1), "sent to Ivy, never to the host (pid 1)");
                Assert.Less(cl.SlowIn, cl.FastIn, "the slow channel only when it changes");
                M["slow_in"] = (long)cl.SlowIn;
                M["fast_in"] = (long)cl.FastIn;
                M["bytes_fast_slow"] = new List<object?> { sm.NetOut.FastBytes, sm.NetOut.SlowBytes };
                // Ivy's LEDs read it (before LW-27 a remote peer's showed their static text)
                var led = cl.R.LedText("chest.0.0");
                Assert.IsNotNull(led, "a chest LED on Ivy's screen reads the client state");
                M["led"] = led!.Text;
                var d = new GdDict<string, object?>();
                foreach (var kv in M) d[kv.Key] = kv.Value;
                Debug.Log("PCLAB lunch_wire " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }
    }
}
