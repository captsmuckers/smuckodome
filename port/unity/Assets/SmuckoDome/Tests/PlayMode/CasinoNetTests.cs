using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// SMUCKO'S with real clients (P4-CAS-10, the client half of the area): casino_area_net (casino_area_lab.gd:315-432).
    /// A host and two clients in the yard. Yardie stays up; Gambler goes down through the doors. Gambler's client builds
    /// the casino behind the fade and says so; Yardie's never does. Neither gets the other's bodies: Yardie moves while
    /// Gambler is down, and Gambler's copy of Yardie stays put and is hidden; Yardie sees Gambler hidden and never inside.
    /// The casino's messages go to Gambler only. Then (beyond Godot's lab, which goes on to a match) Gambler walks back
    /// up: the copy leaves the screen at once and memory UNLOAD_GRACE s later, the yard is drawn again; the server
    /// closes the empty casino; and the doors' LED counts an 86'd time down on Gambler's screen. LabPort +17 (as the
    /// other casino labs).
    /// </summary>
    public class CasinoNetTests
    {
        static readonly ushort Port = LabPort.At(17);

        static IEnumerator Until(Func<bool> c, float s, string what) => NetHandshakeTests.Until(c, s, what);

        sealed class LabTable : CasinoTable
        {
            public override string Id => "lab";
            public override bool BettingOpen() => true;
            public override bool InRange(IPlayer p) => true;
            public override bool Legal(string kind) => true;
        }

        static int PidOf(SessionPeer srv, string name)
        {
            foreach (var kv in srv.Roster.Players)
                if (kv.Value.Name == name)
                    return kv.Key;
            return 0;
        }

        static CasinoArea AreaOf(SessionPeer p) => ((LobbyMode)p.Session.Mode!).Area;

        static IEnumerator Wait(double s)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < s)
                yield return null;
        }

        [UnityTest]
        public IEnumerator AreaNet()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            var kids = new List<SessionPeer>();
            var m = new Dictionary<string, object?>();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return Until(() => gs.Mode is LobbyMode, 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var A = y.Area;
                var yc = DeadlineLabTests.Join(Port, "Yardie", kids);
                var gc = DeadlineLabTests.Join(Port, "Gambler", kids);
                int yid = 0, gid = 0;
                yield return Until(() =>
                {
                    yid = PidOf(srv, "Yardie");
                    gid = PidOf(srv, "Gambler");
                    return yid != 0 && gid != 0 && gs.PlayersByPeer.ContainsKey(yid) && gs.PlayersByPeer.ContainsKey(gid)
                        && yc.Session.Mode is LobbyMode && gc.Session.Mode is LobbyMode
                        && gc.Session.PlayersByPeer.ContainsKey(yid) && yc.Session.PlayersByPeer.ContainsKey(gid);
                }, 30, "both clients in the yard with each other's bodies");
                var ga = AreaOf(gc);
                var ya = AreaOf(yc);
                m["yard_at_start"] = ga.Casino == null && ya.Casino == null && !ga.YardHidden;
                var far = new Vec3(12f, 1.0f, 22f);

                // Gambler goes down through the doors (what the client's click runs on the server).
                y.Respawn(gs.PlayersByPeer[gid], CasinoArea.DoorSpot());
                yield return Wait(0.5);
                m["press_in"] = y.WorldBtns.Press(gid, CasinoArea.HandlerId, "enter");
                yield return Until(() => A.Loaded.ContainsKey(gid), 15, "Gambler's casino built and ready");
                m["gambler_faded"] = ga.Fades == 1;
                m["ready_sends"] = ga.ReadySends;
                var c = y.Casino!;
                c.AddTable(new LabTable());
                c.WalletOf(gid)!.Chips = 400;
                m["bet"] = c.TryBet(gid, "lab", "red", 25) + c.TryBet(gid, "lab", "red", 25);
                m["held"] = c.HeldAll();
                // Yardie moves in the yard while Gambler is down there: Gambler's client must not hear of it.
                y.Respawn(gs.PlayersByPeer[yid], far);
                yield return Wait(2.0);
                m["rpc_to_gambler"] = A.PeerOk(gid);
                m["rpc_to_yardie"] = A.PeerOk(yid);
                m["snap_zones"] = y.PeerZone(gid) + "," + y.PeerZone(yid);
                var gy = gc.Session.PlayersByPeer[yid];
                var yg = yc.Session.PlayersByPeer[gid];
                int gyEid = ((IEntity)gy).Eid, ygEid = ((IEntity)yg).Eid;
                m["gambler_has_casino"] = ga.Casino != null && ga.Loads == 1 && ga.ReadyOk;
                m["gambler_load_ms"] = Math.Round(ga.LoadMs, 1);
                m["gambler_fade_lifted"] = ga.FadeAlpha == 0.0;
                m["gambler_yard_hidden"] = ga.YardHidden;
                m["gambler_no_yard_updates"] = Vec3.Distance(gy.Position, far) > 3.0f && !ga.Shown(gyEid);
                m["yardie_no_casino"] = ya.Casino == null && ya.Loads == 0 && ya.Fades == 0 && !ya.YardHidden;
                m["yardie_no_casino_updates"] = !L.Inside(yg.Position) && !ya.Shown(ygEid);
                m["yardie_sees_yardie_move"] = Vec3.Distance(yc.Session.PlayersByPeer[yid].Position, far) < 2.0f;

                // 86'd: the doors' LED counts it down on Gambler's screen, and the handle is dark there.
                Store.Banned[gid] = 30.0;
                A.SendBan(gid);
                yield return Until(() => ga.MyBan > 0.0, 5, "the ban reaches Gambler");
                var led = ga.LedTextFor("door");
                m["ban_led"] = led?.Text;
                m["ban_unlit"] = !ga.ButtonLit("enter") && ya.ButtonLit("enter") && ya.LedTextFor("door")?.Text == "OPEN";
                Store.Banned.Remove(gid);

                // Back up the push bar: the copy leaves at once, memory UNLOAD_GRACE s later; the yard is drawn again.
                A.IdleFree = 1.0;
                A.IdleMax = 2.0;
                var copy = ga.Casino!;
                y.Area.GoOut(gs.PlayersByPeer[gid]);
                yield return Until(() => ga.Casino == null, 5, "Gambler's copy off the screen");
                m["left_at_once"] = !copy.Root.gameObject.activeSelf && copy.ClientLeaves == 1 && ga.Unloads == 1;
                yield return Wait(CasinoArea.UnloadGrace + 0.5);
                m["copy_freed"] = copy.Root == null;
                m["gambler_yard_back"] = !ga.YardHidden && ga.Shown(gyEid) && ga.FadeAlpha < 1.0;
                yield return Until(() => y.Casino == null, 10, "the server closes the empty casino");
                m["refund"] = c.ChipsOf(gid);
                m["server_closed"] = A.Zones.Count == 0 && A.Loaded.Count == 0;

                bool ok = (bool)m["yard_at_start"]! && (string)m["press_in"]! == "" && (bool)m["gambler_faded"]! && (string)m["bet"]! == ""
                    && (long)m["held"]! == 50 && (bool)m["rpc_to_gambler"]! && !(bool)m["rpc_to_yardie"]! && (string)m["snap_zones"]! == "casino,yard"
                    && (bool)m["gambler_has_casino"]! && (bool)m["gambler_fade_lifted"]! && (bool)m["gambler_yard_hidden"]! && (bool)m["gambler_no_yard_updates"]!
                    && (bool)m["yardie_no_casino"]! && (bool)m["yardie_no_casino_updates"]! && (bool)m["yardie_sees_yardie_move"]!
                    && m["ban_led"] as string == "86'D  30" && (bool)m["ban_unlit"]! && (bool)m["left_at_once"]! && (bool)m["copy_freed"]!
                    && (bool)m["gambler_yard_back"]! && (long)m["refund"]! == 400 && (bool)m["server_closed"]!;
                m["ok"] = ok;
                var d = new GdDict<string, object?>();
                foreach (var kv in m)
                    d[kv.Key] = kv.Value;
                Debug.Log("PCLAB casino_area_net " + GdJson.Stringify(d) + "   (Godot: press_in \"\", bet \"\", held 50, rpc_to_gambler, not rpc_to_yardie, "
                    + "snap_zones [casino, yard], gambler_has_casino, gambler_no_yard_updates, yardie_no_casino, yardie_no_casino_updates, yardie_sees_yardie_move, ok)");
                Assert.IsTrue(ok, "casino_area_net: " + GdJson.Stringify(d));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }
    }
}
