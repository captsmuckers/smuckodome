using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.App;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Modes.Bumper;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The rider of a wrecking ball sits on top of it, upright, whichever way it rolls (2026-12-23: the port turned them round with the ball, head
    /// down; Godot, vehicle.gd:433, never did). Nothing else may have changed with it: who falls out and when, and what can be hit.</summary>
    public class WreckingBallRiderTests
    {
        sealed class Seen
        {
            public int N, Shakes;
            readonly Dictionary<int, Vec3> _by = new Dictionary<int, Vec3>();
            public double Lean, Aside, High, Low = 9, Step;
            readonly Dictionary<int, Vec3> _was = new Dictionary<int, Vec3>();

            /// <summary>Everybody riding on this screen, against the ball under them.</summary>
            public void Look(GameSession gs)
            {
                foreach (var pl in gs.PlayersByPeer.Values())
                {
                    if (!(pl is PlayerBody p) || !p.Valid || (p.NetFlags & 16) == 0)
                    {
                        if (pl != null)
                            _was.Remove(pl.PeerId);
                        continue;
                    }
                    VehicleBody? ball = null;
                    foreach (var e in gs.Entities.Values())
                        if (e is VehicleBody v && v.Valid && (ball == null || Vec3.Distance(v.Position, p.Position) < Vec3.Distance(ball.Position, p.Position)))
                            ball = v;
                    if (ball == null)
                        continue;
                    var off = p.Position - ball.Position;
                    N++;
                    Lean = Math.Max(Lean, Math.Acos(Math.Min(1f, Vec3.Transform(Vec3.UnitY, p.Rotation).Y)) * 180.0 / Math.PI);
                    Aside = Math.Max(Aside, new Vec2(off.X, off.Z).Length());
                    High = Math.Max(High, off.Y);
                    Low = Math.Min(Low, off.Y);
                    if (_was.TryGetValue(p.PeerId, out var w) && Vec3.Distance(w, off) < 1.5f)
                    {
                        // (a jolt to the ball moves the rider on it once; shaking is to and fro, two ticks running)
                        var by = off - w;
                        Step = Math.Max(Step, by.Length());
                        if (_by.TryGetValue(p.PeerId, out var before) && by.Length() > 0.02f && before.Length() > 0.02f && Vec3.Dot(by, before) < 0f)
                            Shakes++;
                        _by[p.PeerId] = by;
                    }
                    _was[p.PeerId] = off;
                }
            }

            public string Line => GdFormat.F("%d looks: leans %.2f deg at most, %.3f m beside the middle, %.2f to %.2f m up, moves %.3f m a tick on the ball at most, to and fro %d times", (long)N, Lean, Aside, Low, High, Step, (long)Shakes);
        }

        /// <summary>A host and somebody 60 ms away who loses 3 of 100 packets each way, both rolling round: on both screens both sit on top, upright, and don't shake.</summary>
        [UnityTest]
        public IEnumerator UprightForTheHostAndForOneFarAway()
        {
            using var srv = SessionPeer.Server(LabPort.At(2), dedicated: false, modes: new ModeRegistry());
            using var proxy = new UdpFakeLagProxy(FakeLagSpec.Parse("60,10,3", new GodotRng(77))!);
            int relay = proxy.StartManual("127.0.0.1", LabPort.At(2));
            srv.PumpEachTick(proxy);
            srv.Node.MaxFrameTicks = 1;
            var node = NetNode.Client("cl_Far", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Far" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, new ModeRegistry());
            cl.Node.MaxFrameTicks = 1;
            cl.Node.StartClient("127.0.0.1", (ushort)relay);
            yield return srv.UntilTicks(() => srv.Roster.Players.Count == 2, 20, "the client registered");
            // (round and round on the spot they start from: fast enough to turn the balls over many times, never near the edge)
            InputFrame Round(double t) => new InputFrame { Move = new Vec2((float)Math.Cos(t * 2.6), (float)Math.Sin(t * 2.6)) * 0.8f, Aim = new Vec3(0, 0, -1), CamOrigin = GdVec.Inf };
            srv.Session.LocalBot = (pid, t) => Round(t);
            cl.Session.LocalBot = (pid, t) => Round(t + 1.0);
            srv.Session.RequestMode("bumper");
            yield return srv.UntilTicks(() => cl.Session.ModeId == "bumper" && srv.Session.Mode is BumperMode b && b.AliveBalls().Count == 2, 20, "two balls");
            var m = (BumperMode)srv.Session.Mode!;
            yield return srv.WaitTicks(4.5);
            var host = new Seen();
            var far = new Seen();
            var turned = new Dictionary<int, double>();
            var last = new Dictionary<int, System.Numerics.Quaternion>();
            for (int i = 0; i < 420 && m.AliveBalls().Count == 2; i++)
            {
                long at = srv.Ticks;
                while (srv.Ticks == at)
                    yield return null;
                host.Look(srv.Session);
                far.Look(cl.Session);
                foreach (var b in m.AliveBalls())
                {
                    if (last.TryGetValue(b.Eid, out var q))
                        turned[b.Eid] = turned.GetValueOrDefault(b.Eid) + 2.0 * Math.Acos(Math.Min(1.0, Math.Abs(System.Numerics.Quaternion.Dot(q, b.Rotation)))) * 180.0 / Math.PI;
                    last[b.Eid] = b.Rotation;
                }
            }
            double least = 1e9;
            foreach (var v in turned.Values)
                least = Math.Min(least, v);
            Debug.Log("PCLAB sumo_rider host " + host.Line);
            Debug.Log("PCLAB sumo_rider far " + far.Line);
            Debug.Log(GdFormat.F("PCLAB sumo_rider the balls turned %.0f degrees and more", least));
            Assert.Greater(least, 720.0, "the balls rolled over and over");
            foreach (var (who, s) in new[] { ("host", host), ("far", far) })
            {
                Assert.Greater(s.N, 300, who + ": looked often enough");
                Assert.Less(s.Lean, 1.0, who + ": upright");
                Assert.Less(s.Aside, 0.3, who + ": over the ball's middle");
                Assert.Greater(s.Low, 1.1, who + ": on top");
                Assert.Less(s.High, 1.75, who + ": and on it");
                Assert.Less(s.Step, 0.2, who + ": a jolt moves them a hand's breadth at most");
                Assert.AreEqual(0, s.Shakes, who + ": no shaking");
            }
        }

        /// <summary>One round of eight computer riders, the same dice, with the riders as they were (turned with the ball) and as they are. How a rider sits does
        /// nothing to the balls: with the riders' shapes taken out both rounds are the same to the last bit, everybody out on the same tick, in the same order. With
        /// them in, as in the game, the shapes push nothing (their body doesn't collide, either way), but PhysX sorts its contacts differently when one lies in a ball's box:
        /// a third of a millimetre once, five seconds in, and from there two rounds go their own ways, as any two do. So: no first difference bigger than that.</summary>
        [UnityTest]
        public IEnumerator SameFallsAndSameBodiesToHit()
        {
            var told = new List<string>();
            var paths = new List<List<Dictionary<int, Vec3>>>();
            for (int kind = 0; kind < 4; kind++)
            {
                bool old = kind % 2 == 0, bare = kind < 2;
                BumperMode.LabOverride = "bumper_pool";
                try
                {
                    using var srv = SessionPeer.Server(LabPort.At(3), dedicated: true, modes: new ModeRegistry());
                    srv.Manual = true;
                    var gs = srv.Session;
                    gs.Rng.Seed(20261223);
                    gs.ServerLoadMode("bumper");
                    var m = (BumperMode)gs.Mode!;
                    var line = new List<string>();
                    var path = new List<Dictionary<int, Vec3>>();
                    paths.Add(path);
                    int outs = 0;
                    bool head = false;
                    for (int i = 0; i < 60 * 120 && m.RoundN < 2; i++)
                    {
                        if (old)
                            foreach (var b in m.AliveBalls())
                                b.ModeOwnsStep = false;
                        if (bare)
                            foreach (var b in m.AliveBalls())
                                if (b.Driver is PlayerBody rider)
                                    foreach (var c in rider.GetComponentsInChildren<Collider>())
                                        c.enabled = false;
                        gs.Tick();
                        var now = new Dictionary<int, Vec3>();
                        foreach (var b in m.AliveBalls())
                            if (m.S.Balls.TryGetValue(b.Eid, out var st) && st != null)
                                now[st.Pid] = b.Position;
                        path.Add(now);
                        if (m.RoundN < 2)
                            for (; outs < m.S.OutOrder.Count; outs++)
                                line.Add(i + ":" + m.S.OutOrder[outs]);
                        foreach (var b in m.AliveBalls())
                            if (b.Driver is PlayerBody d)
                            {
                                head |= Vec3.Transform(Vec3.UnitY, d.Rotation).Y < 0f;
                                Assert.IsFalse(d.GetComponent<Rigidbody>().detectCollisions, "a rider isn't in the way of anything");
                                Assert.Less(Math.Abs(b.GetComponentInChildren<SphereCollider>().radius - 0.8f), 0.001f);
                            }
                        if (i % 120 == 0)
                            yield return null;
                    }
                    Assert.AreEqual(old, head, "(riders head down: only as it was)");
                    Assert.Greater(line.Count, 2, "several fell");
                    told.Add(string.Join(" ", line));
                    Debug.Log("PCLAB sumo_falls " + (old ? "as it was" : "upright") + (bare ? ", without their shapes: " : ": ") + told[told.Count - 1]);
                }
                finally
                {
                    BumperMode.LabOverride = "";
                }
                yield return null;
            }
            Assert.AreEqual(told[0], told[1], "how a rider sits moves no ball: the same riders fall on the same ticks");
            float First(int a, int b)
            {
                for (int i = 0; i < Math.Min(paths[a].Count, paths[b].Count); i++)
                {
                    float far = 0f;
                    foreach (var kv in paths[a][i])
                        if (paths[b][i].TryGetValue(kv.Key, out var q))
                            far = Math.Max(far, Vec3.Distance(q, kv.Value));
                    if (far > 0f)
                    {
                        Debug.Log(string.Format("PCLAB sumo_apart rounds {0} and {1} from tick {2}, by {3:G4} m", a, b, i, far));
                        return far;
                    }
                }
                return 0f;
            }
            Assert.AreEqual(0f, First(0, 1), "to the last bit");
            Assert.Less(First(2, 3), 0.002f, "with their shapes in: no push, a hair's breadth of sorting");
        }
    }
}
