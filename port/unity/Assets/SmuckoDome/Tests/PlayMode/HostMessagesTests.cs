using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Chat;
using SmuckoDome.Game.Modes;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>What the host takes from a client's computer (FishNetFacade): nothing from somebody who hasn't joined, nothing too long,
    /// not without end, and a fault in one handler stays there. An honest player notices none of it.</summary>
    public class HostMessagesTests
    {
        /// <summary>A connection that knows the messages but never asks to join.</summary>
        public static NetNode Stranger(string name = "stranger")
        {
            var n = NetNode.Client("cl_" + name, allowMultiple: true);
            SessionPeer.RegisterAll(n.Facade);
            return n;
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator OnlyThoseWhoJoinedAreHeard()
        {
            ushort port = LabPort.At(1);
            using var srv = SessionPeer.Server(port);
            srv.Roster.RoomPass = "sesame";
            var from = new List<int>();
            srv.Net.OnServer<PingMsg>((pid, m) => from.Add(pid));
            using var silent = Stranger();
            silent.StartClient("127.0.0.1", port);
            using var wrong = SessionPeer.Client("Wrong");
            wrong.Roster.LocalPass = "please";
            using var ann = SessionPeer.Client("Ann");
            ann.Roster.LocalPass = "sesame";
            ann.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1 && silent.Facade.MyId != 0, 10, "Ann in, the other connected");
            // (refused: told why, and what follows the request goes unheard)
            wrong.Net.Ready += () => wrong.Net.ToServer(new PingMsg { N = 1 }, Delivery.Reliable);
            wrong.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => wrong.Roster.Rejected != "", 10, "the refusal");
            StringAssert.StartsWith("Wrong password", wrong.Roster.Rejected);
            silent.Facade.ToServer(new PingMsg { N = 2 }, Delivery.Reliable);
            ann.Net.ToServer(new PingMsg { N = 3 }, Delivery.Reliable);
            yield return NetHandshakeTests.Until(() => from.Contains(ann.Net.MyId), 10, "Ann is heard");
            yield return Frames(30);
            Assert.AreEqual(new List<int> { ann.Net.MyId }, from, "nobody else is");
            // the one who was only connected joins after all, and is heard at once (the request and the message in one go)
            silent.Facade.ToServer(new RegisterMsg { Name = "Late", Pass = "sesame", Version = "dev" }, Delivery.Reliable);
            silent.Facade.ToServer(new PingMsg { N = 4 }, Delivery.Reliable);
            yield return NetHandshakeTests.Until(() => from.Contains(silent.Facade.MyId), 10, "heard once in");
            Assert.AreEqual(2, srv.Roster.Players.Count);
        }

        [UnityTest]
        public IEnumerator AFaultStaysInItsHandler()
        {
            ushort port = LabPort.At(2);
            using var srv = SessionPeer.Server(port);
            int heard = 0, last = 0;
            srv.Net.OnServer<PingMsg>((pid, m) => heard++);
            srv.Net.OnServer<PingMsg>((pid, m) => { if (m.N < 10) throw new InvalidOperationException("a handler's own fault"); });   // (runs first)
            srv.Net.OnServer<PingMsg>((pid, m) => last = m.N);
            using var ann = SessionPeer.Client("Ann");
            ann.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1, 10, "Ann in");
            LogAssert.Expect(LogType.Exception, new Regex("a handler's own fault"));   // (once, not five times)
            for (int i = 1; i <= 5; i++)
                ann.Net.ToServer(new PingMsg { N = i }, Delivery.Reliable);
            ann.Net.ToServer(new PingMsg { N = 10 }, Delivery.Reliable);
            yield return NetHandshakeTests.Until(() => last == 10, 10, "the rest of the packet");
            Assert.AreEqual(6, heard, "the other handlers");
            yield return Frames(60);
            Assert.AreEqual(1, srv.Roster.Players.Count, "it was our fault: Ann stays");
        }

        /// <summary>A second, different fault of the same message is logged too, and how often each happened when the player leaves.</summary>
        [UnityTest]
        public IEnumerator AnotherFaultIsNewsAndTheyAreCounted()
        {
            ushort port = LabPort.At(10);
            using var srv = SessionPeer.Server(port);
            int last = 0;
            void One() => throw new InvalidOperationException("the first fault");
            void Two() => throw new InvalidOperationException("the second fault");
            srv.Net.OnServer<PingMsg>((pid, m) => { last = m.N; if (m.N % 2 == 1) One(); else Two(); });
            using var ann = SessionPeer.Client("Ann");
            ann.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1, 10, "Ann in");
            LogAssert.Expect(LogType.Exception, new Regex("the first fault"));
            LogAssert.Expect(LogType.Exception, new Regex("the second fault"));
            for (int i = 1; i <= 7; i++)
                ann.Net.ToServer(new PingMsg { N = i }, Delivery.Reliable);
            yield return NetHandshakeTests.Until(() => last == 7, 10, "all heard");
            LogAssert.Expect(LogType.Warning, new Regex("is gone.*fault.* 4 times.*fault.* 3 times"));
            ann.Node.Stop();
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 0, 10, "Ann gone");
        }

        /// <summary>What a player asked for came to nothing: they're told, in plain words and once, and nobody else is. Not for what isn't reliable.</summary>
        [UnityTest]
        public IEnumerator WhoeverLosesAMessageIsTold()
        {
            ushort port = LabPort.At(13);
            using var srv = SessionPeer.Server(port);
            srv.Net.OnServer<PingMsg>((pid, m) => { if (m.N < 0) throw new InvalidOperationException("a handler's own fault"); });
            var said = new Dictionary<string, List<string>>();
            var all = new List<SessionPeer>();
            try
            {
                foreach (var n in new[] { "Long", "Fast", "Fault", "Loose", "Fine" })
                {
                    var c = SessionPeer.Client(n);
                    all.Add(c);
                    var l = said[n] = new List<string>();
                    c.Session.Announced += (t, big) => l.Add(t);
                    c.Node.StartClient("127.0.0.1", port);
                }
                yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 5 && all.TrueForAll(c => c.Net.MyId != 0), 15, "all in");
                yield return srv.WaitTicks(0.5);
                LogAssert.Expect(LogType.Exception, new Regex("a handler's own fault"));
                LogAssert.Expect(LogType.Exception, new Regex("a handler's own fault"));
                for (int i = 0; i < 3; i++)
                {
                    all[0].Net.ToServer(new ChatSayMsg { Text = new string('x', 12_000) }, Delivery.Reliable);
                    all[2].Net.ToServer(new PingMsg { N = -1 }, Delivery.Reliable);
                    all[3].Net.ToServer(new PingMsg { N = -1 }, Delivery.Unreliable);
                    all[4].Net.ToServer(new PingMsg { N = 1 }, Delivery.Reliable);
                }
                for (int i = 0; i < 60; i++)
                    all[1].Net.ToServer(new VoteMsg { Id = "x" }, Delivery.Reliable);
                yield return NetHandshakeTests.Until(() => said["Long"].Count > 0 && said["Fast"].Count > 0 && said["Fault"].Count > 0, 10, "they're told");
                yield return srv.WaitTicks(0.5);
                Assert.AreEqual(new List<string> { "That was too much to send in one go, so the host didn't get it." }, said["Long"]);
                Assert.AreEqual(new List<string> { "That was too fast for the host. Wait a moment, then try again." }, said["Fast"]);
                Assert.AreEqual(new List<string> { "Something went wrong on the host's side and your last action didn't count. Please try again." }, said["Fault"]);
                Assert.IsEmpty(said["Loose"]);
                Assert.IsEmpty(said["Fine"]);
            }
            finally
            {
                foreach (var c in all) c.Dispose();
            }
        }

        /// <summary>Somebody who wants to know who joins and leaves has a fault: the player still gets their body, and it still goes with them.</summary>
        [UnityTest]
        public IEnumerator AFaultAsTheyJoinOrLeaveStaysThere()
        {
            ushort port = LabPort.At(11);
            var node = NetNode.Server("srv", port, true, allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var ro = new Roster(node.Facade);
            ro.StartServer(true, src => node.Facade.AudienceSource = src);
            ro.PlayerJoined += _ => throw new InvalidOperationException("a fault as they join");   // (before the session's own)
            ro.PlayerLeft += _ => throw new InvalidOperationException("a fault as they leave");
            using var srv = new SessionPeer(node, ro);
            Assert.IsTrue(node.StartServer(port));
            srv.Session.ServerLoadMode("netlab");
            using var ann = SessionPeer.Client("Ann");
            var said = new List<string>();
            ann.Session.Announced += (t, big) => said.Add(t);
            LogAssert.Expect(LogType.Exception, new Regex("a fault as they join"));
            ann.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => ro.Players.Count == 1 && ann.Net.MyId != 0, 10, "Ann in");
            int a = ann.Net.MyId;
            yield return NetHandshakeTests.Until(() => srv.Session.PlayersByPeer.ContainsKey(a), 5, "and has a body");
            yield return NetHandshakeTests.Until(() => said.Exists(t => t.StartsWith("Something went wrong while you were joining")), 5, "she's told");
            LogAssert.Expect(LogType.Exception, new Regex("a fault as they leave"));
            ann.Node.Stop();
            yield return NetHandshakeTests.Until(() => ro.Players.Count == 0, 10, "Ann gone");
            Assert.IsFalse(srv.Session.PlayersByPeer.ContainsKey(a), "and her body too");
        }

        [UnityTest]
        public IEnumerator AFloodIsCutAndABurstIsNot()
        {
            ushort port = LabPort.At(3);
            using var srv = SessionPeer.Server(port);
            var n = new Dictionary<int, int>();
            srv.Net.OnServer<PingMsg>((pid, m) => n[pid] = (n.TryGetValue(pid, out int k) ? k : 0) + 1);
            using var ann = SessionPeer.Client("Ann");
            using var bob = SessionPeer.Client("Bob");
            ann.Node.StartClient("127.0.0.1", port);
            bob.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2 && ann.Net.MyId != 0 && bob.Net.MyId != 0, 10, "both in");
            // Ann: twenty seconds of the busiest play, all at once. Bob: a flood.
            for (int i = 0; i < 20 * 150; i++)
                ann.Net.ToServer(new PingMsg { N = i }, Delivery.Reliable);
            double t0 = Time.realtimeSinceStartupAsDouble;
            const int Flood = 60_000;
            for (int i = 0; i < Flood; i++)
            {
                bob.Net.ToServer(new PingMsg { N = i }, Delivery.Reliable);
                if (i % 5000 == 0) yield return null;
            }
            yield return NetHandshakeTests.Until(() => n.TryGetValue(ann.Net.MyId, out int k) && k >= 3000, 30, "Ann's burst, whole");
            float quiet = Time.realtimeSinceStartup;
            int was = -1;
            while (Time.realtimeSinceStartup - quiet < 1f)
            {
                int now = n.TryGetValue(bob.Net.MyId, out int k) ? k : 0;
                if (now != was) { was = now; quiet = Time.realtimeSinceStartup; }
                if (Time.realtimeSinceStartupAsDouble - t0 > 8) break;   // (it goes on at the rate that's allowed)
                yield return null;
            }
            double secs = Time.realtimeSinceStartupAsDouble - t0;
            Debug.Log("PCLAB flood: " + was + " of " + Flood + " taken in " + secs.ToString("F1") + " s");
            Assert.AreEqual(3000, n[ann.Net.MyId]);
            Assert.LessOrEqual(was, 6000 + 600 * (secs + 1), "the flood is cut");
            Assert.Less(was, Flood, "the flood is cut");
            Assert.AreEqual(2, srv.Roster.Players.Count, "nobody is thrown out for it");
        }

        /// <summary>One look after another: each is told to everybody, so only so many a second. Somebody who tries on forty in a row gets each.</summary>
        [UnityTest]
        public IEnumerator ChangingLooksWithoutEndDoesntFloodEverybody()
        {
            ushort port = LabPort.At(12);
            using var srv = SessionPeer.Server(port);
            using var ann = SessionPeer.Client("Ann");
            using var bob = SessionPeer.Client("Bob");
            ann.Node.StartClient("127.0.0.1", port);
            bob.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 2 && ann.Net.MyId != 0 && bob.Net.MyId != 0, 10, "both in");
            yield return srv.WaitTicks(0.5);
            var looks = Core.Players.Looks.List;
            string A = looks[0].Id, B = looks[1].Id;
            int told = 0;
            srv.Roster.PlayersUpdated += () => told++;
            for (int i = 0; i < 38; i++)
                ann.Net.ToServer(new SetLookMsg { Look = i % 2 == 0 ? A : B }, Delivery.Reliable);
            yield return srv.WaitTicks(1.0);
            Assert.AreEqual(38, told, "every one of an honest burst");
            double t0 = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < 1500; i++)
                bob.Net.ToServer(new SetLookMsg { Look = i % 2 == 0 ? A : B }, Delivery.Reliable);
            yield return srv.WaitTicks(2.0);
            double secs = Time.realtimeSinceStartupAsDouble - t0;
            Assert.LessOrEqual(told - 38, MessageLimits.DearKept + MessageLimits.DearRate * (secs + 1), "the roster went round");
            Assert.AreEqual(2, srv.Roster.Players.Count);
        }

        [UnityTest]
        public IEnumerator ALongMessageIsNotRead()
        {
            ushort port = LabPort.At(4);
            using var srv = SessionPeer.Server(port);
            var got = new List<int>();
            srv.Net.OnServer<ChatSayMsg>((pid, m) => got.Add(m.Text.Length));
            using var ann = SessionPeer.Client("Ann");
            ann.Node.StartClient("127.0.0.1", port);
            yield return NetHandshakeTests.Until(() => srv.Roster.Players.Count == 1, 10, "Ann in");
            ann.Net.ToServer(new ChatSayMsg { Text = new string('x', 12_000) }, Delivery.Reliable);
            ann.Net.ToServer(new ChatSayMsg { Text = new string('x', ChatNet.MaxLen) }, Delivery.Reliable);
            yield return NetHandshakeTests.Until(() => got.Contains(ChatNet.MaxLen), 10, "a line of the longest that can be typed");
            Assert.AreEqual(1, got.Count, "twelve thousand letters aren't");
        }

        /// <summary>A client whose inputs the test writes itself (nothing samples or predicts here).</summary>
        static SessionPeer Hand(string name, ushort port, IModeRegistry modes)
        {
            var node = NetNode.Client("cl_" + name, allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = name };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            var p = new SessionPeer(node, r, modes);
            node.StartClient("127.0.0.1", port);
            return p;
        }

        static InputFrame Go(uint seq) => new InputFrame { Seq = seq, Move = new Vec2(0, -1), Raw = new Vec2(0, -1), Aim = new Vec3(0, 0, -1), CamOrigin = Core.Gd.GdVec.Inf };

        [UnityTest]
        public IEnumerator AStickThatIsNoNumberMovesNobody()
        {
            ushort port = LabPort.At(5);
            using var srv = SessionPeer.Server(port, true, new PredictModes());
            srv.Session.RequestMode("predlab");
            using var cl = Hand("Nan", port, new PredictModes());
            yield return NetHandshakeTests.Until(() => cl.Net.MyId != 0 && srv.Session.PlayersByPeer.ContainsKey(cl.Net.MyId), 10, "a body");
            int pid = cl.Net.MyId;
            yield return srv.WaitTicks(1.0);
            var body = srv.Session.PlayersByPeer[pid];
            var msg = new InputMsg { Count = 1 };
            uint seq = 100;
            foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                for (int k = 0; k < 3; k++)
                {
                    var f = Go(++seq);
                    if (k == 0) f.Move = new Vec2(bad, 0);
                    else if (k == 1) f.Aim = new Vec3(0, bad, 0);
                    else f.Raw = new Vec2(0, bad);
                    msg.Frames[0] = f;
                    cl.Net.ToServer(msg, Delivery.Reliable);
                    yield return srv.WaitTicks(0.1);
                    if (srv.Session.Inputs.TryGetValue(pid, out var i))
                        Assert.IsTrue(i.Move.LengthSquared() <= 1.001f && i.Raw.LengthSquared() <= 1.001f && i.Aim.LengthSquared() <= 1.001f, "the input: " + i.Move + i.Raw + i.Aim);
                    var p = body.Position;
                    Assert.IsTrue(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z), "the body: " + p);
                }
            var was = body.Position;
            for (int k = 0; k < 30; k++)
            {
                msg.Frames[0] = Go(++seq);
                cl.Net.ToServer(msg, Delivery.Reliable);
                yield return srv.WaitTicks(1.0 / 60);
            }
            Assert.Greater(Vec3.Distance(was, body.Position), 0.5f, "and then walks on as ever");
        }

        /// <summary>A game whose aim is no number for a while: its player still walks, jumps and is heard (each input message was dropped whole,
        /// with the two inputs it repeats, for as long as it lasted).</summary>
        [UnityTest]
        public IEnumerator AnOddAimStopsNobody()
        {
            ushort port = LabPort.At(9);
            using var srv = SessionPeer.Server(port, true, new PredictModes());
            srv.Session.RequestMode("predlab");
            using var cl = Hand("Odd", port, new PredictModes());
            yield return NetHandshakeTests.Until(() => cl.Net.MyId != 0 && srv.Session.PlayersByPeer.ContainsKey(cl.Net.MyId), 10, "a body");
            yield return srv.WaitTicks(1.0);
            var body = srv.Session.PlayersByPeer[cl.Net.MyId];
            var was = body.Position;
            var msg = new InputMsg { Count = 1 };
            for (uint k = 0; k < 60; k++)
            {
                msg.Frames[0] = Go(101 + k);
                msg.Frames[0].Aim = new Vec3(float.NaN, float.NaN, float.NaN);
                cl.Net.ToServer(msg, Delivery.Reliable);
                yield return srv.WaitTicks(1.0 / 60);
            }
            Assert.Greater(Vec3.Distance(was, body.Position), 2f, "walks all the while");
            Assert.AreEqual(0, srv.Net.Unreadable);
            Assert.GreaterOrEqual(srv.Net.NotNumbers, 3 * 50, "and the host knows");
        }

        /// <summary>More inputs than time has passed for wait. The owner is told of the last one that was really stepped, not of one that waits.</summary>
        [UnityTest]
        public IEnumerator TheOwnerHearsOfTheLastInputStepped()
        {
            ushort port = LabPort.At(14);
            using var srv = SessionPeer.Server(port, true, new PredictModes());
            srv.Session.RequestMode("predlab");
            using var cl = Hand("Burst", port, new PredictModes());
            yield return NetHandshakeTests.Until(() => cl.Net.MyId != 0 && srv.Session.PlayersByPeer.ContainsKey(cl.Net.MyId), 10, "a body");
            int pid = cl.Net.MyId;
            uint stepped = 0;
            int waited = 0;
            string bad = "";
            srv.AfterTick += () =>
            {
                if (srv.Session.FreshInputs.TryGetValue(pid, out var fresh) && fresh.Count > 0)
                    stepped = fresh[fresh.Count - 1].Seq;
                if (stepped != 0 && srv.Session.LastApplied(pid) != stepped)
                    bad = "said " + srv.Session.LastApplied(pid) + ", stepped " + stepped;
                waited = srv.Session.StepsHeld;
            };
            var msg = new InputMsg { Count = 1 };
            uint seq = 100;
            for (int burst = 0; burst < 6; burst++)
            {
                for (int i = 0; i < 30; i++)
                {
                    msg.Frames[0] = Go(++seq);
                    cl.Net.ToServer(msg, Delivery.Reliable);
                }
                yield return null;
                yield return null;
            }
            yield return srv.WaitTicks(1.0);
            Assert.Greater(waited, 0, "(some had to wait)");
            Assert.AreEqual("", bad);
            cl.Node.Stop();
            yield return NetHandshakeTests.Until(() => !srv.Session.PlayersByPeer.ContainsKey(pid), 10, "gone");
            Assert.IsFalse(srv.Session.FreshInputs.ContainsKey(pid), "and nothing kept of them");
        }

        /// <summary>k inputs a tick for everybody's one: how fast the body walks (m/s), once what was saved up is used.</summary>
        static IEnumerator Speed(ushort port, int k, Action<double> done)
        {
            using var srv = SessionPeer.Server(port, true, new PredictModes());
            srv.Session.RequestMode("predlab");
            using var cl = Hand("Fast", port, new PredictModes());
            srv.Node.MaxFrameTicks = 1;
            cl.Node.MaxFrameTicks = 1;
            yield return NetHandshakeTests.Until(() => cl.Net.MyId != 0 && srv.Session.PlayersByPeer.ContainsKey(cl.Net.MyId), 10, "a body");
            yield return srv.WaitTicks(1.0);
            var body = srv.Session.PlayersByPeer[cl.Net.MyId];
            var msg = new InputMsg();
            uint seq = 100;
            cl.AfterTick += () =>
            {
                for (int left = k; left > 0;)
                {
                    int n = Math.Min(left, msg.Frames.Length);
                    for (int i = n - 1; i >= 0; i--)
                        msg.Frames[i] = Go(++seq);   // (newest first)
                    msg.Count = n;
                    cl.Net.ToServer(msg, Delivery.Unreliable);
                    left -= n;
                }
            };
            yield return srv.WaitTicks(1.5);
            var a = body.Position;
            long t0 = srv.Ticks;
            double r0 = Time.realtimeSinceStartupAsDouble;
            yield return srv.WaitTicks(2.0);
            // (a loaded machine drops ticks: an honest one walks a step a tick, a cheat may have what the clock allows)
            double ticks = (srv.Ticks - t0) / 60.0, secs = k == 1 ? ticks : Math.Max(ticks, Time.realtimeSinceStartupAsDouble - r0);
            done(Vec3.Distance(a, body.Position) / secs);
        }

        [UnityTest]
        public IEnumerator MoreInputsAreNoFasterWalk()
        {
            double one = 0, two = 0, five = 0;
            yield return Speed(LabPort.At(6), 1, v => one = v);
            yield return Speed(LabPort.At(7), 2, v => two = v);
            yield return Speed(LabPort.At(8), 5, v => five = v);
            Debug.Log("PCLAB walk m/s with 1, 2, 5 inputs a tick: " + one.ToString("F2") + " " + two.ToString("F2") + " " + five.ToString("F2"));
            Assert.Greater(one, 4.0, "an honest walk");
            Assert.LessOrEqual(two, one * 1.1, "twice the inputs");
            Assert.LessOrEqual(five, one * 1.1, "five times the inputs");
        }
    }
}
