using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.TowerWars;
using SmuckoDome.Game;
using SmuckoDome.Modes.TowerWars;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// Tower Wars smoke (P4-TW-44 / 49 smoke): a real match (no lab: the race pick is on, bots fill the yards) with a host
    /// and a real FishNet client. The client picks its race through TwPickMsg, gets the setup / grids / state / pest stream,
    /// builds through TwReqMsg and sees it land; bots build and send, and the pests reach the client's screen. LabPort +8.
    /// </summary>
    public class TwSmokeTests
    {
        static int PidOf(SessionPeer srv, string name)
        {
            foreach (var kv in srv.Roster.Players)
                if (kv.Value.Name == name)
                    return kv.Key;
            return 0;
        }

        [UnityTest]
        public IEnumerator LtwSmoke()
        {
            var kids = new List<SessionPeer>();
            var d = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("ltw");
                yield return srv.UntilTicks(() => gs.Mode is LtwMode, 10, "the ltw mode");
                var m = (LtwMode)gs.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(8), "Builder", kids);
                int cid = 0;
                yield return srv.UntilTicks(() => (cid = PidOf(srv, "Builder")) != 0 && gs.PlayersByPeer.ContainsKey(cid) && cl.Session.Mode is LtwMode cm && cm.NLanes > 0, 30, "the client in a yard");
                var c = (LtwMode)cl.Session.Mode!;
                d["picking"] = m.M!.Picking;
                c.Pick(Races.Random);
                m.SrvPick(1, 2);
                yield return srv.UntilTicks(() => !m.M.Picking, 25, "the pick over");
                int li = LtwRules.LaneOfPid(m.M, cid);
                d["client_lane"] = (long)li;
                d["client_race"] = (long)m.M.Lanes[li].Race;
                yield return srv.UntilTicks(() => c.Cl.Count == m.NLanes && c.StatesSeen > 0 && c.PacketsSeen > 0, 10, "state and pests on the client");
                c.Req(LtwMode.ABuild + 1, 8 * LtwGrid.Cols + 5);
                yield return srv.UntilTicks(() => c.VisKinds[li][8 * LtwGrid.Cols + 5] != 0, 10, "the client's gadget on its own screen");
                d["built_seen"] = true;
                yield return srv.UntilTicks(() =>
                {
                    int bt = 0;
                    foreach (var l in m.M.Lanes)
                        if (l.Bot)
                            bt += l.Towers.Count;
                    return bt > 6;
                }, 45, "bots building");
                m.M.Clock = Math.Max(m.M.Clock, 60.0);   // (raccoons unlocked: the bots' sends get going)
                foreach (var l in m.M.Lanes)
                    if (l.Bot)
                        l.Gold += 300;
                yield return srv.UntilTicks(() => c.PestsDrawn > 0, 50, "pests on the client's screen");
                d["pests_drawn"] = (long)c.PestsDrawn;
                d["client_grids"] = (long)c.GridsSeen;
                d["client_states"] = (long)c.StatesSeen;
                d["client_packets"] = (long)c.PacketsSeen;
                Debug.Log("PCLAB ltw_smoke " + GdJson.Stringify(d));
                Assert.IsTrue(li >= 0 && m.M.Lanes[li].Race >= 0 && m.M.Lanes[li].Race < Races.N, GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator TltwSmoke()
        {
            var kids = new List<SessionPeer>();
            var d = new GdDict<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(LabPort.At(8), dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("tltw");
                yield return srv.UntilTicks(() => gs.Mode is TltwMode, 10, "the tltw mode");
                var m = (TltwMode)gs.Mode!;
                var cl = DeadlineLabTests.Join(LabPort.At(8), "Builder", kids);
                int cid = 0;
                yield return srv.UntilTicks(() => (cid = PidOf(srv, "Builder")) != 0 && gs.PlayersByPeer.ContainsKey(cid) && cl.Session.Mode is TltwMode, 30, "the client in a lot");
                var c = (TltwMode)cl.Session.Mode!;
                c.Pick(1);
                m.SrvPick(1, 0);
                yield return srv.UntilTicks(() => !m.M!.Picking, 25, "the pick over");
                var s = TltwRules.SlotOfPid(m.M!, cid)!;
                d["client_lot"] = (long)s.L;
                d["client_race"] = (long)s.Race;
                yield return srv.UntilTicks(() => c.Cs.HasMe && c.Cs.MeL == s.L && c.TextsSeen > 0, 10, "my state and the names on the client");
                int props0 = m.PropsSpawned;
                c.Req(TltwMode.ABuild + 0, s.L * TltwGrid.N + 8 * TltwGrid.Cols + 3);
                yield return srv.UntilTicks(() => m.PropsSpawned > props0 && cl.Session.Entities.Count > 0, 10, "the tower prop");
                d["tower_props"] = (long)m.PropsSpawned;
                m.M!.WaveT = Math.Min(m.M.WaveT, 1.0);   // (the first neighborhood wave now)
                yield return srv.UntilTicks(() => c.PestsDrawn > 0 && c.PacketsSeen > 0, 30, "pests on the client's screen");
                yield return srv.UntilTicks(() => c.DeadSeen > 0, 50, "a pest gone (killed or in)");
                d["pests_drawn"] = (long)c.PestsDrawn;
                d["dead_seen"] = (long)c.DeadSeen;
                d["states"] = (long)c.StatesSeen;
                Debug.Log("PCLAB tltw_smoke " + GdJson.Stringify(d));
                Assert.IsTrue(s.Race >= 0 && s.Race < Races.N, GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
            }
        }
    }
}
