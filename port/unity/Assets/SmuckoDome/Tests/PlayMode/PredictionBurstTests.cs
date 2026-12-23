using System;
using System.Collections;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using NUnit.Framework;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game;
using SmuckoDome.Game.Entities;
using SmuckoDome.Net;
using UnityEngine;
using UnityEngine.TestTools;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// A late input burst (the PredictedWalkNoLoss flake, 2026-12-11: overflowed=4 with no frame hitch, a 0.32 m correction =
    /// 4 ticks of walk): the client walks through a relay that holds its packets for 300 ms (~18 inputs) and then delivers
    /// them together. Every input the owner predicted must still be applied once, in order (PHASE2 1.7): the session moves
    /// a full queue's oldest inputs to its catch-up list instead of letting ServerInputQueue.MaxQueue (6) drop them.
    /// Before the fix this lost ~12 inputs and corrected the owner; after it, 0 corrections and the bodies agree.
    /// </summary>
    public class PredictionBurstTests
    {
        /// <summary>A plain UDP relay (client &lt;-&gt; server) that can hold the client's packets and release them at once.</summary>
        sealed class BurstRelay : IDisposable
        {
            readonly Socket _cl = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            readonly Socket _sv = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            readonly System.Collections.Generic.List<byte[]> _held = new System.Collections.Generic.List<byte[]>();
            volatile bool _run = true;
            public volatile bool Hold;
            public int Released;
            Thread? _t;

            public int Start(ushort serverPort)
            {
                _cl.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                _sv.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                _sv.Connect(new IPEndPoint(IPAddress.Loopback, serverPort));
                _t = new Thread(Loop) { IsBackground = true, Name = "burst-relay" };
                _t.Start();
                return ((IPEndPoint)_cl.LocalEndPoint!).Port;
            }

            void Loop()
            {
                var buf = new byte[65536];
                EndPoint client = new IPEndPoint(IPAddress.Any, 0);
                bool have = false;
                while (_run)
                {
                    try
                    {
                        while (_cl.Available > 0)
                        {
                            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                            int n = _cl.ReceiveFrom(buf, ref from);
                            client = from;
                            have = true;
                            var p = new byte[n];
                            Buffer.BlockCopy(buf, 0, p, 0, n);
                            if (Hold)
                                _held.Add(p);
                            else
                                _sv.Send(p);
                        }
                        if (!Hold && _held.Count > 0)
                        {
                            foreach (var p in _held)
                                _sv.Send(p);
                            Released += _held.Count;
                            _held.Clear();
                        }
                        while (_sv.Available > 0)
                        {
                            int n = _sv.Receive(buf);
                            if (have)
                                _cl.SendTo(buf, n, SocketFlags.None, client);
                        }
                    }
                    catch (SocketException) { }
                    Thread.Sleep(1);
                }
            }

            public void Dispose()
            {
                _run = false;
                _t?.Join(500);
                _cl.Close();
                _sv.Close();
            }
        }

        [UnityTest]
        public IEnumerator PredictedBurstNoLoss()
        {
            var modes = new PredictModes();
            using var srv = SessionPeer.Server(LabPort.At(1), true, modes);
            srv.Session.RequestMode("predlab");
            var node = NetNode.Client("cl_Burst", allowMultiple: true);
            SessionPeer.RegisterAll(node.Facade);
            var r = new Roster(node.Facade) { LocalName = "Burst" };
            r.StartClient();
            node.Facade.Ready += r.SendRegister;
            using var cl = new SessionPeer(node, r, modes);
            using var relay = new BurstRelay();
            int port = relay.Start(LabPort.At(1));
            bool hold = false;
            cl.Session.LocalBot = (pid, t) => new InputFrame
            {
                Move = hold ? new Vec2(0, -1) : Vec2.Zero,
                Aim = new Vec3(0, 0, -1),
                CamOrigin = GdVec.Inf,
                Human = true,
            };
            cl.Node.StartClient("127.0.0.1", (ushort)port);
            yield return NetHandshakeTests.Until(() => cl.Session.Pred != null && cl.Session.Pred.Acked != 0, 15, "own prediction running");
            yield return new WaitForSecondsRealtime(1.5f);
            var pred = cl.Session.Pred!;
            var cbody = cl.Session.PredBody!;
            var sbody = (PlayerBody)srv.Session.PlayersByPeer[cl.Net.MyId];
            var q = srv.Session.InputQueueOf(cl.Net.MyId)!;
            int corr0 = pred.Corrections, ov0 = q.Overflowed, cu0 = srv.Session.CatchUpMoved;
            hold = true;
            yield return new WaitForSecondsRealtime(2.0f);
            relay.Hold = true;   // ~18 inputs held up on the way...
            yield return new WaitForSecondsRealtime(0.3f);
            relay.Hold = false;  // ...then delivered together
            yield return new WaitForSecondsRealtime(2.0f);
            hold = false;
            yield return new WaitForSecondsRealtime(1.5f);
            int corr = pred.Corrections - corr0;
            float off = Vec3.Distance(cbody.Mover!.S.Pos, sbody.Mover!.S.Pos);
            Debug.Log(GdFormat.F("PCLAB predict_burst: released %d packets, overflowed %d, catch_up_moved %d, catch_up_dropped %d, corrections %d, off_m %.4f",
                (long)relay.Released, (long)(q.Overflowed - ov0), (long)(srv.Session.CatchUpMoved - cu0), (long)srv.Session.CatchUpDropped, (long)corr, (double)off));
            Assert.Greater(relay.Released, 6, "the relay delivered a burst bigger than the queue");
            Assert.AreEqual(0, srv.Session.StepsHeld, "none had to wait");
            Assert.AreEqual(0, q.Overflowed - ov0, "no input dropped");
            Assert.AreEqual(0, corr, "corrections");
            Assert.LessOrEqual(off, 0.03f, "final positions agree");
        }
    }
}
