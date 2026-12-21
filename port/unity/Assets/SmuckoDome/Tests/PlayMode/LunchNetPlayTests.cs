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

        /// <summary>P4-LW-31: the relays as messages and the toy stream, on a real client. The server's relays are fired the
        /// way the rules fire them (the ILunchEngine calls): everyone's (shot, zone, line, feed, callout, sfx, cast) reach
        /// Ivy; a hit only when she's in it or within HIT_FX_R; coins and the shop only when they're hers; a team cue only
        /// for her team. Her action key and ping reach the server (_s_act / _s_ping). Toys are left out of the snapshot
        /// and streamed (11 B each at 10 Hz): her copies follow the server's. Every message keeps its count in Relays.</summary>
        [UnityTest]
        public IEnumerator RelaysAndToysReachTheClient()
        {
            var kids = new List<SessionPeer>();
            var M = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(9), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lunch");
                yield return srv.UntilTicks(() => gs.Mode is LunchWarsMode, 10, "the lunch mode");
                var sm = (LunchWarsMode)gs.Mode!;
                var ivy = DeadlineLabTests.Join(LabPort.At(9), "Ivy", kids);
                int pid = 0;
                LunchWarsMode? cm = null;
                yield return srv.UntilTicks(() =>
                {
                    foreach (var kv in srv.Roster.Players)
                        if (kv.Value.Name == "Ivy") pid = kv.Key;
                    cm = ivy.Session.Mode as LunchWarsMode;
                    return pid != 0 && sm.R.SlotOf(pid) != null && gs.PlayersByPeer.ContainsKey(pid) && cm != null && cm.R.Cs != null;
                }, 30, "Ivy in a slot");
                var cl = cm!;
                var seen = new List<string>();
                cl.ClientFx += (k, rec) => seen.Add(k);
                var E = (ILunchEngine)sm;
                var me = gs.PlayersByPeer[pid].Position;
                int myTeam = sm.R.Teams.Get(pid, 0);
                var far = me + new System.Numerics.Vector3(200f, 0f, 0f);
                var near = me + new System.Numerics.Vector3(5f, 0f, 0f);
                E.ShotFx(me, far, 0.3, "pea");
                E.ZoneFx(near, 2.0, 1.0, "glue");
                E.LineFx(me, far, 0.5, 1.0, "aim");
                E.Feed("ko", "Bot A", 1, "Bot B", 2, 0);
                E.Callout("FIRST BLOOD", "Bot A", 1, "Bot B", 2, 0, -900, -901);
                E.Sfx("lw_recall", near, 1.0, 1.0, myTeam, -900);
                E.HitFx(0, 7, near, 12, 0, -900, -901);    // near her: she sees it
                E.HitFx(0, 8, far, 13, 0, -900, -901);     // far from her, not hers: she doesn't
                E.HitFx(0, 9, far, 14, 0, pid, -901);      // far, but she hit it: she does
                E.CoinFx(pid, near, 25, true);             // hers
                E.CoinFx(-900, near, 25, false);           // a bot's: not sent
                E.ShopRpc(pid);
                E.TeamCue(myTeam, "lw_tower_hit", 0.8);    // her team
                E.TeamCue(1 - myTeam, "lw_tower_lost", 0.8);   // the other team
                cl.RequestAct(3, 0);                       // recall (B)
                cl.RequestPing(me + new System.Numerics.Vector3(3f, 0f, 3f));
                yield return srv.UntilTicks(() => cl.ClRelays.Get("callout", 0) >= 1 && cl.ClRelays.Get("feed:ko", 0) >= 1 && cl.ClRelays.Get("shop", 0) >= 1
                    && sm.ActsIn.Count >= 1 && sm.PingsIn.Count >= 1, 5, "the reliable ones");
                yield return srv.WaitTicks(0.5);
                var cr = cl.ClRelays;
                foreach (var k in cr.Keys()) M["cl_" + k] = cr[k];
                Assert.AreEqual(1, cr.Get("shot:pea", 0), "a shot");
                Assert.AreEqual(1, cr.Get("zone:glue", 0), "a zone");
                Assert.AreEqual(1, cr.Get("line:aim", 0), "a line");
                Assert.AreEqual(1, cr.Get("sfx:lw_recall", 0), "a sound");
                Assert.AreEqual(2, cr.Get("hit", 0), "the hit near her and the one she made, not the far one");
                Assert.AreEqual(1, cr.Get("coin:last", 0), "her coins");
                Assert.AreEqual(0, cr.Get("coin", 0), "not a bot's");
                Assert.AreEqual(1, cr.Get("cue:lw_tower_hit", 0), "her team's cue");
                Assert.AreEqual(0, cr.Get("cue:lw_tower_lost", 0), "not the other team's");
                Assert.IsTrue(cl.Shop.Open, "the SNACK SHACK relay opened her shop (LW-36)");
                Assert.AreEqual(1, cl.FeedRows.Rows.Count, "the feed relay is a row in her kill feed (LW-37)");
                Assert.AreEqual("KO", cl.FeedRows.Rows[0].Word);
                Assert.IsFalse(sm.Shop.Open, "not the host's");
                cl.ShopBuy("candy");
                yield return srv.UntilTicks(() => sm.ActsIn.Count >= 2, 3, "her buy");
                Assert.AreEqual((pid, 4, LunchItems.Idx("candy")), (sm.ActsIn[1].Pid, sm.ActsIn[1].Kind, sm.ActsIn[1].Arg), "a buy is _s_act 4 with the item's ORDER index");
                Assert.AreEqual(pid, sm.ActsIn[0].Pid, "her action key reached the server as hers");
                Assert.AreEqual(3, sm.ActsIn[0].Kind);
                Assert.AreEqual(pid, sm.PingsIn[0].Pid, "her ping too");
                M["act"] = sm.ActsIn[0].Why;
                M["ping"] = sm.PingsIn[0].Why;
                Assert.AreEqual("here", sm.PingsIn[0].Why, "open ground: a HERE ping");
                yield return srv.UntilTicks(() => cl.ClRelays.Get("ping", 0) >= 1, 3, "her own ping back (_c_ping to each person on the team)");
                Assert.AreEqual(1, cl.WorldFx!.PingsLive, "it shows on her screen (LW-37's ping marker)");
                Assert.IsTrue(seen.Contains("callout") && seen.Contains("hit"), "the client hook (LW-32..38) gets them");
                Assert.AreEqual(1, sm.Relays.Get("callout", 0), "the server still counts them (the labs read Relays)");
                // the toy stream
                yield return srv.UntilTicks(() => sm.R.Toys.Count > 0, 75, "a toy on the field", 120f);
                yield return srv.UntilTicks(() => cl.ToysApplied > 10, 5, "the toy stream on Ivy's side");
                int eid = -1;
                foreach (var kv in sm.R.Toys) { eid = kv.Key; break; }
                var se = (SmuckoDome.Game.Entities.EntityBase)gs.Entities[eid];
                Assert.IsFalse(se.NetSync, "a toy is left out of the snapshot");
                Assert.IsTrue(ivy.Session.Entities.ContainsKey(eid), "Ivy has the toy");
                var pu = (SmuckoDome.Core.Net.IPuppet)ivy.Session.Entities[eid];
                float d = new System.Numerics.Vector2(pu.TgtPos.X - se.Position.X, pu.TgtPos.Z - se.Position.Z).Length();
                M["toys"] = (long)sm.R.Toys.Count;
                M["toy_gap_m"] = Math.Round(d, 3);
                M["toys_sent"] = sm.ToysSent;
                M["toy_hp"] = (long)cl.ToyHpPct(eid);
                Assert.Less(d, 1.0f, "Ivy's copy follows the server's toy (a stream record ago, plus the lead)");
                // moved on the server (only the stream can tell her: it isn't in the snapshot): her copy follows
                var to = se.Position + new System.Numerics.Vector3(3f, 0f, 2f);
                se.Position = to;
                yield return srv.WaitTicks(0.6);
                se.Position = to;   // (a camp toy may have settled: put it back for the comparison)
                yield return srv.WaitTicks(0.3);
                float d2 = new System.Numerics.Vector2(pu.TgtPos.X - se.Position.X, pu.TgtPos.Z - se.Position.Z).Length();
                M["moved_gap_m"] = Math.Round(d2, 3);
                Assert.Less(d2, 0.5f, "after a 3.6 m move: her copy's target is where the server's toy is (a record behind, the toy still settling)");
                Assert.AreEqual(sm.ToyHpPct(eid), cl.ToyHpPct(eid), "its HP bar");
                var g = new GdDict<string, object?>();
                foreach (var kv in M) g[kv.Key] = kv.Value;
                Debug.Log("PCLAB lunch_relays " + GdJson.Stringify(g));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }
    }
}
