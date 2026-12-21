using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Modes;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>An empty test mode: no level, nothing in its tick.</summary>
    public sealed class NetLabMode : ModeBase
    {
        public override void Configure() => Title = "NET LAB";
    }

    public sealed class TestModes : IModeRegistry
    {
        public bool Has(string id) => id == "netlab";
        public ModeBase Create(string id, GameObject host) => host.AddComponent<NetLabMode>();
        public ModeMeta? MetaOf(string id) => null;
        public IReadOnlyList<string> Ids => new[] { "netlab" };
    }

    /// <summary>One process in a session test: NetNode + Roster + GameSession, ticked by FishNet.</summary>
    public sealed class SessionPeer : IDisposable
    {
        public readonly NetNode Node;
        public readonly Roster Roster;
        public readonly GameSession Session;
        /// <summary>Runs after the session's tick on this peer (test probes).</summary>
        public event Action? AfterTick;
        /// <summary>Labs: the test ticks the session itself (Session.Tick() in a loop, faster than real time) and
        /// FishNet's ticks are ignored.</summary>
        public bool Manual;

        public SessionPeer(NetNode node, Roster roster, IModeRegistry? modes = null)
        {
            Node = node;
            Roster = roster;
            Session = new GameSession(node.Root.name, node.Facade, roster, modes ?? new TestModes());
            node.OnTick += () =>
            {
                if (Manual)
                    return;
                Session.Tick();
                Ticks++;
                AfterTick?.Invoke();
            };
        }

        /// <summary>Steps a fake-lag relay (UdpFakeLagProxy.StartManual) once a tick of this peer, on its tick clock. A
        /// relay thread is starved on a loaded machine (a 60 ms round trip measured 140+ ms in a full-suite run); stepped
        /// here each leg takes the spec's delay in game time.</summary>
        public void PumpEachTick(SmuckoDome.Core.Net.UdpFakeLagProxy proxy)
            => AfterTick += () => proxy.Pump(Ticks / (double)NetNode.TickRate);

        /// <summary>Session ticks this peer ran (FishNet-driven, not Manual).</summary>
        public long Ticks;

        /// <summary>Waits until `cond` holds, failing once this peer has run `seconds` of game time without it (ticks, not
        /// wall-clock: see <see cref="WaitTicks"/>).</summary>
        public IEnumerator UntilTicks(Func<bool> cond, double seconds, string what, float realtimeCap = 60f)
        {
            long until = Ticks + (long)Math.Round(seconds * NetNode.TickRate);
            float t0 = Time.realtimeSinceStartup;
            while (!cond())
            {
                if (Ticks > until)
                    Assert.Fail(GdFormat.F("timed out waiting for %s (%.1f s of %s's ticks)", what, seconds, Node.Root.name));
                if (Time.realtimeSinceStartup - t0 > realtimeCap)
                    Assert.Fail(GdFormat.F("timed out waiting for %s (%s stopped ticking)", what, Node.Root.name));
                yield return null;
            }
        }

        /// <summary>Waits until this peer has run `seconds` of game time (seconds x 60 ticks). Tests wait in ticks, not
        /// wall-clock: under load FishNet runs at most 3 ticks a frame and drops the rest (TimeManager
        /// _maximumFrameTicks), so a WaitForSecondsRealtime can be far fewer ticks than it says. `realtimeCap`: fail
        /// rather than hang if the peer stops ticking.</summary>
        public IEnumerator WaitTicks(double seconds, float realtimeCap = 60f)
        {
            long until = Ticks + (long)Math.Round(seconds * NetNode.TickRate);
            float t0 = Time.realtimeSinceStartup;
            while (Ticks < until)
            {
                if (Time.realtimeSinceStartup - t0 > realtimeCap)
                    Assert.Fail(GdFormat.F("%s ran %d of %d ticks in %.0f s", Node.Root.name, Ticks - (until - (long)Math.Round(seconds * NetNode.TickRate)),
                        (long)Math.Round(seconds * NetNode.TickRate), (double)realtimeCap));
                yield return null;
            }
        }

        public FishNetFacade Net => Node.Facade;

        public static void RegisterAll(INetFacade f)
        {
            NetHandshakeTests.RegisterAll(f);
            GameSession.RegisterMessages(f);
        }

        public static SessionPeer Server(ushort port, bool dedicated = true, IModeRegistry? modes = null, string look = "")
        {
            var node = NetNode.Server("srv", port, dedicated, allowMultiple: true);
            RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Lab", LocalLook = look };
            r.StartServer(dedicated, src => node.Facade.AudienceSource = src);
            var p = new SessionPeer(node, r, modes);
            Assert.IsTrue(node.StartServer(port), "server start");
            return p;
        }

        public static SessionPeer Client(string name)
        {
            var node = NetNode.Client("cl_" + name, allowMultiple: true);
            RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = name };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            return new SessionPeer(node, r);
        }

        public void Dispose()
        {
            Session.Dispose();
            Roster.Stop();
            Node.Dispose();
        }
    }

    /// <summary>port/PHASE2.md 4.3 step 3: GameSession tick, spawn/despawn, spawn log, snapshots.</summary>
    public class SessionSnapshotTests
    {
        static ushort Port(int i) => LabPort.At(i);

        static GdDict<string, object?> Frozen() => new GdDict<string, object?> { ["frozen"] = true, ["name"] = "box" };

        static IEnumerator Until(Func<bool> c, float s, string what) => NetHandshakeTests.Until(c, s, what);

        static bool Near(Vec3 a, Vec3 b, float eps = 0.001f) => Vec3.Distance(a, b) <= eps;

        /// <summary>The props a session has (player bodies spawn too since step 4).</summary>
        static List<int> Props(GameSession s)
        {
            var l = new List<int>();
            foreach (var kv in s.Entities)
                if (kv.Value.Kind == "prop")
                    l.Add(kv.Key);
            return l;
        }

        /// <summary>A server with the lab mode loaded and one connected client that has received the spawn log.</summary>
        static IEnumerator Setup(ushort port, SessionPeer srv, SessionPeer cl, int expectEntities)
        {
            cl.Node.StartClient("127.0.0.1", port);
            yield return Until(() => srv.Roster.Players.Count == 1, 5, "client registered");
            yield return Until(() => cl.Session.ModeId == "netlab" && Props(cl.Session).Count == expectEntities, 5, "spawn log on the client");
        }

        [UnityTest]
        public IEnumerator MovedPropReachesTheClientWithinTwoSnapshots()
        {
            var port = Port(0);
            using var srv = SessionPeer.Server(port);
            using var cl = SessionPeer.Client("Ann");
            srv.Session.ServerLoadMode("netlab");
            var prop = srv.Session.SpawnAt("prop", new Vec3(0, 2, 0), Quat.Identity, Frozen());
            yield return Setup(port, srv, cl, 1);
            yield return srv.WaitTicks(0.5);

            var target = new Vec3(3, 2, 1);
            int arrivals = 0, arrivedAt = -1;
            // Snapshots are counted from the first one the server made after the move (by its tick): under load several
            // made before it can arrive in the frame after the move (FishNet reads incoming once a frame, up to 3 ticks).
            uint moveTick = srv.Net.Tick;
            cl.Session.Snaps.Arrived += m =>
            {
                if ((int)(m.Tick - moveTick) < 0)
                    return;
                arrivals++;
                foreach (var r in m.Rows)
                    if (r.Eid == prop.Eid && Near(r.Position, target) && arrivedAt < 0)
                        arrivedAt = arrivals;
            };
            prop.Position = target;
            yield return cl.UntilTicks(() => arrivedAt > 0, 2, "the moved prop's row");
            Debug.Log("PCLAB move: arrived in snapshot #" + arrivedAt);
            Assert.LessOrEqual(arrivedAt, 2, "within 2 snapshots of the move");
            var puppet = (EntityBase)cl.Session.Entities[prop.Eid];
            yield return cl.WaitTicks(0.5);
            Assert.IsTrue(Near(puppet.TgtPos, target), "target reached");
            Assert.IsTrue(Near(puppet.Position, target, 0.01f), "puppet followed: " + puppet.Position);
        }

        [UnityTest]
        public IEnumerator StillPropIsNotResentUntilTheThirtiethSnapshot()
        {
            var port = Port(1);
            using var srv = SessionPeer.Server(port);
            using var cl = SessionPeer.Client("Bea");
            srv.Session.ServerLoadMode("netlab");
            var prop = srv.Session.SpawnAt("prop", new Vec3(1, 2, -4), Quat.Identity, Frozen());
            yield return Setup(port, srv, cl, 1);
            var ticks = new List<uint>();
            cl.Session.Snaps.Arrived += m =>
            {
                foreach (var r in m.Rows)
                    if (r.Eid == prop.Eid)
                        ticks.Add(m.Tick);
            };
            int n0 = srv.Session.Snaps.SnapN;
            yield return srv.WaitTicks(4.2);
            int sent = srv.Session.Snaps.SnapN - n0;
            Debug.Log("PCLAB still: snapshots=" + sent + " rows for the prop at ticks " + string.Join(",", ticks));
            Assert.GreaterOrEqual(sent, 100, "the server kept snapshotting (30 Hz)");
            Assert.GreaterOrEqual(ticks.Count, 3);
            Assert.LessOrEqual(ticks.Count, 5, "only the full refreshes carry a still prop");
            for (int i = 1; i < ticks.Count; i++)
                Assert.AreEqual(60u, ticks[i] - ticks[i - 1], "one row every 30th snapshot (60 ticks at 60 Hz)");
        }

        [UnityTest]
        public IEnumerator NineMetreMoveTeleportsWithoutSlideFrames()
        {
            var port = Port(2);
            using var srv = SessionPeer.Server(port);
            using var cl = SessionPeer.Client("Cy");
            srv.Session.ServerLoadMode("netlab");
            var from = new Vec3(0, 2, 0);
            var prop = srv.Session.SpawnAt("prop", from, Quat.Identity, Frozen());
            yield return Setup(port, srv, cl, 1);
            yield return srv.WaitTicks(0.3);
            var puppet = (EntityBase)cl.Session.Entities[prop.Eid];
            var seen = new List<Vec3>();
            cl.AfterTick += () => seen.Add(puppet.Position);
            var to = new Vec3(9, 2, 0);   // 9 m: over SNAP_JUMP (8 m)
            prop.Position = to;
            yield return cl.UntilTicks(() => seen.Count > 0 && Near(seen[seen.Count - 1], to), 2, "the jump");
            yield return cl.WaitTicks(0.3);
            int jumpAt = seen.FindIndex(p => Near(p, to));
            Debug.Log("PCLAB jump: " + seen.Count + " client ticks, at the target from tick " + jumpAt);
            for (int i = 0; i < seen.Count; i++)
                Assert.IsTrue(Near(seen[i], from) || Near(seen[i], to), "tick " + i + " drew " + seen[i] + " (a slide frame)");
            for (int i = jumpAt; i < seen.Count; i++)
                Assert.IsTrue(Near(seen[i], to), "stays at the target after the jump");

            // Control: a 3 m move ramps (intermediate positions exist).
            seen.Clear();
            var near = new Vec3(9, 2, 3);
            prop.Position = near;
            yield return cl.WaitTicks(0.6);
            int mid = 0;
            foreach (var p in seen)
                if (!Near(p, to) && !Near(p, near))
                    mid++;
            Assert.Greater(mid, 2, "a short move slides (ramp + follow)");
        }

        [UnityTest]
        public IEnumerator LateJoinerSeesEverySpawnAndTheRealPoseWithinOneSecond()
        {
            var port = Port(3);
            using var srv = SessionPeer.Server(port);
            using var early = SessionPeer.Client("Early");
            srv.Session.ServerLoadMode("netlab");
            var a = srv.Session.SpawnAt("prop", new Vec3(-2, 1, 0), Quat.Identity, Frozen());
            var gone = srv.Session.SpawnAt("prop", new Vec3(0, 1, 0), Quat.Identity, Frozen());
            var moved = srv.Session.SpawnAt("prop", new Vec3(2, 1, 0), Quat.Identity, Frozen());
            var c = srv.Session.SpawnAt("prop", new Vec3(4, 1, 0), Quat.Identity, Frozen());
            yield return Setup(port, srv, early, 4);
            srv.Session.Despawn(gone.Eid);
            var realPos = new Vec3(2.5f, 1.5f, -3f);
            var realRot = Quat.CreateFromAxisAngle(Vec3.UnitY, 1.2f);
            moved.Position = realPos;
            moved.Rotation = realRot;
            yield return early.UntilTicks(() => Near(early.Session.Entities[moved.Eid].Position, realPos, 0.01f), 2, "the early client saw the move");
            yield return srv.WaitTicks(0.4);   // still now: the sender skips it until a full refresh

            using var late = SessionPeer.Client("Late");
            long loadedAt = -1;   // (the late client's tick count: game time, not wall-clock)
            late.Session.ModeLoaded += id => loadedAt = late.Ticks;
            int firstRows = -1;   // rows in the first snapshot that carried the moved prop
            late.Session.Snaps.Arrived += m =>
            {
                if (firstRows >= 0)
                    return;
                int props = 0;
                bool has = false;
                foreach (var r in m.Rows)
                {
                    if (late.Session.Entities.TryGetValue(r.Eid, out var e) && e.Kind == "prop")
                        props++;
                    has |= r.Eid == moved.Eid;
                }
                if (has)
                    firstRows = props;
            };
            late.Node.StartClient("127.0.0.1", port);
            yield return Until(() => loadedAt > 0 && Props(late.Session).Count == 3, 5, "the late joiner's spawn log");
            CollectionAssert.AreEquivalent(new[] { a.Eid, moved.Eid, c.Eid }, Props(late.Session), "every spawn-log entity, not the despawned one");
            var lm = (EntityBase)late.Session.Entities[moved.Eid];
            Assert.IsTrue(Near(lm.Position, new Vec3(2, 1, 0)), "it starts at its spawn pose (the spawn log)");
            yield return late.UntilTicks(() => Near(lm.TgtPos, realPos), 1.5, "the real pose (snapshot target)");
            float took = (late.Ticks - loadedAt) / (float)NetNode.TickRate;
            Debug.Log("PCLAB late: real pose arrived " + took.ToString("F3") + " s after the mode load");
            Assert.LessOrEqual(took, 1.1f, "within the 1 s full refresh (game.gd:713)");
            Assert.AreEqual(3, firstRows, "it came with a full refresh (every prop in the packet), not as a mover");
            yield return late.UntilTicks(() => Near(lm.Position, realPos, 0.01f), 1, "the puppet following it");
            Assert.Greater(Math.Abs(lm.Rotation.DotGd(realRot)), 0.9999, "and its real rotation");
        }
    }
}
