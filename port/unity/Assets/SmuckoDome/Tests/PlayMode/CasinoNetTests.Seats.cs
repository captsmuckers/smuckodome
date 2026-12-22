using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Audio;
using SmuckoDome.Game.Entities;
using UnityEngine;
using UnityEngine.TestTools;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>2026-12-22, the owner, on a build whose lounge seats were already quiet: "we still seem to have the old godot sounds for
    /// sitting down in a chair". So: what really starts playing (AudioSystem.Starts, the player made and not silenced, not what is asked
    /// for) as the host's own body and a client's sit down and get up again: every kind of lounge seat, the tables with stools or
    /// places, the yard's office chair, kart and hot tub.</summary>
    public partial class CasinoNetTests
    {
        [UnityTest]
        public IEnumerator SeatsMakeNoSound()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            var kids = new List<SessionPeer>();
            bool silent = AudioSystem.Silent;
            var ears = new GameObject("ears");
            try
            {
                AudioSystem.Ensure(ears.transform);
                AudioSystem.Silent = false;
                AudioSystem.Starts.Clear();
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode && gs.PlayersByPeer.ContainsKey(1), 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                var guest = DeadlineLabTests.Join(Port, "Guest", kids);
                int gid = 0;
                yield return srv.UntilTicks(() => (gid = PidOf(srv, "Guest")) != 0 && gs.PlayersByPeer.ContainsKey(gid) && guest.Session.Mode is LobbyMode
                    && guest.Session.PlayersByPeer.ContainsKey(gid), 30, "the guest in the yard");
                y.Area.GoIn(gs.PlayersByPeer[1]);
                y.Area.GoIn(gs.PlayersByPeer[gid]);
                yield return srv.UntilTicks(() => y.Area.Loaded.ContainsKey(gid) && AreaOf(guest).Casino != null, 20, "the guest's casino");
                var c = y.Casino!;
                var gc = AreaOf(guest).Casino!;
                c.Btn.LabDrive = gc.Btn.LabDrive = true;
                var bad = new List<string>();
                int did = 0;

                // (only what belongs to that body: the derby's bell across the floor isn't the chair's)
                IEnumerator Quiet(int pid, string what)
                {
                    int from = AudioSystem.Starts.Count;
                    yield return srv.WaitTicks(1.3);
                    for (int i = Mathf.Min(from, AudioSystem.Starts.Count); i < AudioSystem.Starts.Count; i++)
                    {
                        var s = AudioSystem.Starts[i];
                        if (Vector3.Distance(s.At, SmuckoDome.Game.Space.GdSpace.ToUnity(gs.PlayersByPeer[pid].Position)) < 3.5f)
                            bad.Add((pid == 1 ? "host " : "guest ") + what + ": " + s.Ev);
                    }
                    did++;
                }

                // the player is real: a body thrown up does sound (or the silence below would prove nothing)
                y.Respawn(gs.PlayersByPeer[1], L.At(new Vec3(19.0f, 1.0f, -0.5f)));
                yield return srv.WaitTicks(1.2);
                AudioSystem.Starts.Clear();
                gs.PlayersByPeer[1].Velocity = new Vec3(0, 6f, 0);
                yield return srv.UntilTicks(() => AudioSystem.Starts.Exists(s => s.Ev == "jump"), 2, "a jump is heard");

                foreach (int pid in new[] { 1, gid })
                {
                    var p = gs.PlayersByPeer[pid];
                    y.Respawn(gs.PlayersByPeer[pid == 1 ? gid : 1], L.At(new Vec3(0, 1f, 4.4f)));   // (out of the way: two bodies in one place shove each other)
                    foreach (int i in new[] { 1, 6, 8, 12, 15 })
                    {
                        y.Respawn(p, c.Lounge.StandSpot(i)!.Value);
                        yield return srv.WaitTicks(1.1);
                        c.Btn.LabResetRate(pid);
                        Assert.AreEqual("", c.Btn.Enter(pid, "lounge", "c" + i, true), "seat " + i);
                        yield return Quiet(pid, "sits " + i);
                        Assert.IsTrue(c.Seats.ContainsKey(pid), "sits in " + i);
                        c.Stand(p);
                        yield return Quiet(pid, "stands " + i);
                    }
                    foreach (var (tid, place, at) in new[] { ("blackjack", "s2", BjSeats.SeatPos(2) + Vec3.UnitY), ("poker", "s0", L.At(new Vec3(-10.46f, 1f, 4.2f))),
                        ("slots", "m2", L.At(new Vec3(-12.6f, 1f, -3.0f))), ("roulette", "c1", RouletteTable.ConSpot(1) + Vec3.UnitY), ("pinball", "", PinballTable.StandPos()) })
                    {
                        y.Respawn(p, at);
                        yield return srv.WaitTicks(1.1);
                        c.Btn.LabResetRate(pid);
                        Assert.AreEqual("", c.Btn.Enter(pid, tid, place, true), tid);
                        yield return Quiet(pid, "takes a place at " + tid);
                        // {jump} leaves: the press goes to the body as well, in the same moment
                        float y0 = p.Position.Y, top = y0;
                        var cas = pid == 1 ? c : gc;
                        cas.LeaveMachine();
                        for (int k = 0; k < 6; k++)
                        {
                            gs.Inputs[pid] = new InputFrame { Held = Buttons.Jump, Aim = new Vec3(0, 0, -1), CamOrigin = SmuckoDome.Core.Gd.GdVec.Inf };
                            yield return null;
                            top = Mathf.Max(top, p.Position.Y);
                        }
                        gs.Inputs[pid] = new InputFrame { Aim = new Vec3(0, 0, -1), CamOrigin = SmuckoDome.Core.Gd.GdVec.Inf };
                        yield return Quiet(pid, "leaves " + tid);
                        Assert.IsNull(c.Btn.InOf(pid), "out of " + tid);
                        Assert.Less(top - y0, 0.25f, "no hop out of " + tid);
                    }
                }
                // somebody's in that chair: no knock
                Assert.AreEqual("", c.Lounge.SitDown(gs.PlayersByPeer[1], 3));
                y.Respawn(gs.PlayersByPeer[gid], c.Lounge.StandSpot(3)!.Value);
                yield return srv.WaitTicks(1.2);
                c.Btn.LabResetRate(gid);
                Assert.AreEqual("taken", c.Btn.Enter(gid, "lounge", "c3", true));
                yield return Quiet(gid, "a taken seat");
                c.Stand(gs.PlayersByPeer[1]);

                y.Area.GoOut(gs.PlayersByPeer[1]);
                y.Area.GoOut(gs.PlayersByPeer[gid]);
                yield return srv.WaitTicks(1.0);
                foreach (int pid in new[] { 1, gid })
                    foreach (var kind in new[] { "chair", "kart", "hottub" })
                    {
                        y.Respawn(gs.PlayersByPeer[pid == 1 ? gid : 1], new Vec3(0, 1.2f, 6f));
                        VehicleBody? v = null;
                        foreach (var e in gs.Entities)
                            if (e.Value is VehicleBody w && w.Valid && w.VehicleKind == kind)
                                v = w;
                        Assert.IsNotNull(v, kind);
                        var p = (PlayerBody)gs.PlayersByPeer[pid];
                        y.Respawn(p, v!.Position + new Vec3(0, 0.6f, 1.6f));
                        yield return srv.WaitTicks(1.2);
                        v.Enter(p);
                        yield return Quiet(pid, "gets in the " + kind);
                        v.Remove(p, false);
                        yield return Quiet(pid, "gets out of the " + kind);
                    }
                Debug.Log("PCLAB casino_seats_quiet did " + did + " bad [" + string.Join("; ", bad) + "]");
                Assert.AreEqual(53, did);
                Assert.IsEmpty(bad, string.Join("\n", bad));
            }
            finally
            {
                foreach (var k in kids)
                    k.Dispose();
                AudioSystem.Silent = silent;
                UnityEngine.Object.Destroy(ears);
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }

        /// <summary>2026-12-22, the owner: "there was a smoke effect when a drink disappeared": setting a glass down (and catching one that slid
        /// at you) puffed, as everywhere in Godot. Nothing at the casino does. And a finished glass never goes while anyone in the lounge
        /// could see it.</summary>
        [UnityTest]
        public IEnumerator GlassesGoWithoutSmoke()
        {
            Casino.LabChips = true;
            Store.Banned.Clear();
            try
            {
                using var srv = SessionPeer.Server(Port, dedicated: false, modes: new ModeRegistry());
                var gs = srv.Session;
                gs.ServerLoadMode("lobby");
                yield return srv.UntilTicks(() => gs.Mode is LobbyMode && gs.PlayersByPeer.ContainsKey(1), 10, "the yard");
                var y = (LobbyMode)gs.Mode!;
                y.Area.GoIn(gs.PlayersByPeer[1]);
                yield return srv.WaitTicks(0.5);
                var c = y.Casino!;
                var me = (PlayerBody)gs.PlayersByPeer[1];
                y.Respawn(me, L.At(new Vec3(17.0f, 1.0f, 8.0f)));
                yield return srv.WaitTicks(1.0);
                int Puffs() => gs.FxAsked.Get("poof", 0);
                int was = Puffs();
                for (int i = 0; i < BarRules.Drinks.Length; i++)
                {
                    if (i == BarRules.Scratch)
                        continue;
                    var e = c.Bar.LabMug(me, i);
                    c.Bar.Mugs[e.Eid].Sips = 0;
                    yield return srv.WaitTicks(0.2);
                    me.SetDown((EntityBase)e, me.Position + new Vec3(0.5f, -0.6f, 0), System.Numerics.Quaternion.Identity);
                    yield return srv.WaitTicks(0.1);
                    Assert.AreEqual(was, Puffs(), "no puff setting down " + BarRules.Drinks[i].Name);
                    c.Bar.LabDrop(e.Eid);
                }
                var card = (EntityBase)c.Bar.SpawnCard(1, me.Position + new Vec3(0, 0.3f, 0.6f));
                me.SetDown(card, me.Position + new Vec3(0.5f, -0.6f, 0), System.Numerics.Quaternion.Identity);
                Assert.AreEqual(was, Puffs(), "nor a scratcher");
                c.Bar.LabDrop(card.Eid);
                // caught as it slides at you
                var g = (EntityBase)c.Bar.LabMug(me, 0);
                me.Release();
                g.Position = me.Position + new Vec3(1.2f, 0f, 0);
                g.Velocity = new Vec3(-5f, 0, 0);
                me.DoGrab(g);
                Assert.AreEqual(was, Puffs(), "nor one caught");
                me.Release();

                // left on the floor at the far end of the lounge, long past its time, 13 m away: it stays while I'm in the room
                g.Position = L.At(new Vec3(23.5f, 0.3f, 8.0f));
                g.Velocity = Vec3.Zero;
                y.Respawn(me, L.At(new Vec3(16.2f, 1.0f, -3.4f)));
                c.Bar.Mugs[g.Eid].Sips = 0;
                c.Bar.Mugs[g.Eid].Idle = 500.0;
                yield return srv.WaitTicks(1.0);
                Assert.IsTrue(gs.Entities.ContainsKey(g.Eid), "it doesn't vanish in front of me");
                y.Respawn(me, L.At(new Vec3(-9.0f, 1.0f, 21.2f)));   // off to the Back Room
                yield return srv.UntilTicks(() => !gs.Entities.ContainsKey(g.Eid), 3, "gone once nobody could see it");
                Assert.AreEqual(was, Puffs());
            }
            finally
            {
                Casino.LabChips = false;
                Store.Banned.Clear();
            }
        }
    }
}
