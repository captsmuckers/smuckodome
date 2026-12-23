// port/core/Net/Prediction.cs (PredictionClient, ServerInputQueue), SeqFilter.cs, InputWire.cs (InputSanitize).
// New code for phase 2 (no GDScript source: Godot had no prediction): property and scenario tests, with a client and
// a server simulated tick by tick over a fake link (delay, loss, reorder).
using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Tests.Net
{
    public class PredictionTests
    {
        struct S : IMoverState
        {
            public Vector3 P, V;
            public float Coyote;   // a hidden field: replays must restore it too
            public Vector3 Position => P;
            public Vector3 Velocity => V;
        }

        /// <summary>A small deterministic mover: velocity eases to the stick x 5, jump when the coyote timer allows.
        /// `WallX` is server-only knowledge (the client's copy has none): a source of mispredictions.</summary>
        sealed class Mover : IPredictedMover<S>
        {
            public S St;
            public float? WallX;
            public int Steps;

            public void Step(in InputFrame input, float dt)
            {
                Steps++;
                var want = new Vector3(input.Move.X, 0, input.Move.Y) * 5f;
                St.V = new Vector3(St.V.X + (want.X - St.V.X) * 0.3f, St.V.Y, St.V.Z + (want.Z - St.V.Z) * 0.3f);
                bool ground = St.P.Y <= 0f;
                St.Coyote = ground ? 0.12f : Math.Max(0f, St.Coyote - dt);
                if (input.Has(Buttons.Jump) && St.Coyote > 0f)
                {
                    St.V.Y = 7f;
                    St.Coyote = 0f;
                }
                if (!ground || St.V.Y > 0)
                    St.V.Y -= 9.8f * dt;
                St.P += St.V * dt;
                if (St.P.Y < 0f) { St.P.Y = 0f; St.V.Y = 0f; }
                if (WallX.HasValue && St.P.X > WallX.Value) { St.P.X = WallX.Value; St.V.X = 0f; }
            }

            public S Capture() => St;
            public void Restore(in S s) => St = s;
        }

        static InputFrame In(uint seq, float x, float z, bool jump = false)
            => new InputFrame { Seq = seq, Move = new Vector2(x, z), Aim = new Vector3(0, 0, -1), CamOrigin = GdVec.Inf, Held = jump ? Buttons.Jump : Buttons.None };

        /// <summary>A link that delivers after `delay` ticks, loses `loss` of the packets and jitters by up to `jitter`.</summary>
        sealed class Link<T>
        {
            readonly List<(int Due, T Item)> _q = new List<(int, T)>();
            readonly GodotRng _rng;
            readonly int _delay, _jitter;
            readonly float _loss;
            public Link(long seed, int delay, int jitter, float loss) { _rng = new GodotRng(seed); _delay = delay; _jitter = jitter; _loss = loss; }
            public void Send(int now, T item)
            {
                if (_rng.Randf() < _loss)
                    return;
                _q.Add((now + _delay + (_jitter > 0 ? _rng.RandiRange(0, _jitter) : 0), item));
            }
            public List<T> Arrived(int now)
            {
                var o = new List<T>();
                for (int i = 0; i < _q.Count; i++)
                    if (_q[i].Due <= now) { o.Add(_q[i].Item); _q.RemoveAt(i); i--; }
                return o;
            }
        }

        sealed class Run
        {
            public Mover Client = new Mover(), Server = new Mover();
            public PredictionClient<S> Pred;
            public ServerInputQueue Queue = new ServerInputQueue(true);
            public Link<InputFrame[]> Up;
            public Link<(uint, S)> Down;
            readonly List<InputFrame> _sent = new List<InputFrame>();
            const float Dt = 1f / 60f;

            public Run(int delay, int jitter, float loss, long seed = 1)
            {
                Pred = new PredictionClient<S>(Client);
                Up = new Link<InputFrame[]>(seed, delay, jitter, loss);
                Down = new Link<(uint, S)>(seed + 1, delay, jitter, loss);
            }

            public void Tick(int t, InputFrame f)
            {
                // client: sample, predict, send with redundancy
                Pred.LocalInput(f, f.Seq, Dt);
                _sent.Add(f);
                int n = Math.Min(ServerInputQueue.Redundancy, _sent.Count);
                var pkt = new InputFrame[n];
                for (int i = 0; i < n; i++)
                    pkt[i] = _sent[_sent.Count - 1 - i];
                Up.Send(t, pkt);
                // server: receive, step one input, echo
                foreach (var p in Up.Arrived(t))
                    foreach (var fr in p)
                        Queue.Receive(InputSanitize.FromWire(fr));
                if (Queue.Next(out var use))
                {
                    Server.Step(use, Dt);
                    Down.Send(t, (Queue.LastApplied, Server.Capture()));
                }
                // client: reconcile
                foreach (var (seq, st) in Down.Arrived(t))
                    Pred.ServerState(seq, st, Dt);
                Pred.Frame(Dt);
            }
        }

        static InputFrame Script(uint seq)
        {
            // run right 1 s, jump, run diagonally, stop
            if (seq < 60) return In(seq, 1, 0);
            if (seq < 62) return In(seq, 1, 0, true);
            if (seq < 150) return In(seq, 0.7f, -0.7f);
            return In(seq, 0, 0);
        }

        /// <summary>(port) a stick or an aim that isn't a number, from a client's message: none.</summary>
        [Test]
        public void NothingFromOutsideThatIsNoNumber([Values(float.NaN, float.PositiveInfinity, float.NegativeInfinity)] float bad)
        {
            var f = InputSanitize.FromWire(new InputFrame { Move = new System.Numerics.Vector2(bad, 0.5f), Raw = new System.Numerics.Vector2(0.5f, bad), Aim = new System.Numerics.Vector3(0f, bad, 1f) });
            Assert.AreEqual(System.Numerics.Vector2.Zero, f.Move);
            Assert.AreEqual(System.Numerics.Vector2.Zero, f.Raw);
            Assert.AreEqual(System.Numerics.Vector3.Zero, f.Aim);
            f = InputSanitize.FromWire(new InputFrame { Move = new System.Numerics.Vector2(3f, 0f), Raw = new System.Numerics.Vector2(0.3f, -0.4f), Aim = new System.Numerics.Vector3(0f, 0f, 2f) });
            Assert.AreEqual(new System.Numerics.Vector2(1f, 0f), f.Move);
            Assert.AreEqual(new System.Numerics.Vector2(0.3f, -0.4f), f.Raw);
            Assert.AreEqual(new System.Numerics.Vector3(0f, 0f, 1f), f.Aim);
        }

        [Test]
        public void NoCorrectionsWhenBothSidesAgree()
        {
            var r = new Run(delay: 4, jitter: 0, loss: 0f);
            r.Pred.Resync();
            for (int t = 1; t <= 220; t++)
                r.Tick(t, Script((uint)t));
            Assert.AreEqual(0, r.Pred.Corrections, "same step, same inputs: never corrected");
            Assert.AreEqual(0, r.Queue.Starved > 1 ? 1 : 0, "the queue only starves while the first input is in flight");
            Assert.AreEqual(Vector3.Zero, r.Pred.DrawOffset);
            Assert.That(r.Client.St.P.X, Is.GreaterThan(5f));
        }

        [Test]
        public void ServerOnlyWallCorrectsAndReplays()
        {
            var r = new Run(delay: 5, jitter: 0, loss: 0f);
            r.Server.WallX = 3f;
            r.Pred.Resync();
            for (int t = 1; t <= 240; t++)
                r.Tick(t, Script((uint)t));
            Assert.That(r.Pred.Corrections, Is.GreaterThan(0));
            Assert.That(r.Pred.Replayed, Is.GreaterThan(0));
            // after the inputs stop, client and server end in the same place
            for (int t = 241; t <= 300; t++)
                r.Tick(t, In((uint)t, 0, 0));
            Assert.AreEqual(r.Server.St.P.X, r.Client.St.P.X, 1e-4);
            Assert.AreEqual(r.Server.St.P.Z, r.Client.St.P.Z, 1e-4);
            Assert.That(r.Pred.DrawOffset.Length(), Is.LessThan(1e-3f), "the correction offset has decayed");
        }

        [Test]
        public void LossAndJitterStillConverge()
        {
            var r = new Run(delay: 4, jitter: 3, loss: 0.08f, seed: 99);
            r.Pred.Resync();
            for (int t = 1; t <= 260; t++)
                r.Tick(t, Script((uint)t));
            for (int t = 261; t <= 340; t++)
                r.Tick(t, In((uint)t, 0, 0));
            Assert.AreEqual(r.Server.St.P.X, r.Client.St.P.X, 1e-3);
            Assert.AreEqual(r.Server.St.P.Z, r.Client.St.P.Z, 1e-3);
            Assert.AreEqual(r.Server.St.P.Y, r.Client.St.P.Y, 1e-3);
        }

        [Test]
        public void CorrectionIsSmoothedNotSnapped()
        {
            var m = new Mover();
            var p = new PredictionClient<S>(m);
            p.Resync();
            p.ServerState(0, new S(), 1f / 60f);
            for (uint s = 1; s <= 10; s++)
                p.LocalInput(In(s, 1, 0), s, 1f / 60f);
            var predicted = m.St.P;
            var srv = new S { P = new Vector3(0.5f, 0, 0) };   // server says: at 0.5 after input 5
            Assert.IsTrue(p.ServerState(5, srv, 1f / 60f));
            Vector3 drawn = m.St.P + p.DrawOffset;
            Assert.AreEqual(predicted.X, drawn.X, 1e-5, "the frame after a correction draws where it was");
            for (int i = 0; i < 6; i++)
                p.Frame(1.0 / 60.0);
            Assert.That(p.DrawOffset.Length(), Is.LessThan(0.05f * (predicted - m.St.P).Length() + 1e-6f), "~95 % gone after 0.1 s");
            // A teleport-sized correction is not smoothed.
            Assert.IsTrue(p.ServerState(6, new S { P = new Vector3(100, 0, 0) }, 1f / 60f));
            Assert.AreEqual(Vector3.Zero, p.DrawOffset);
        }

        [Test]
        public void StaleAcksAreIgnored()
        {
            var m = new Mover();
            var p = new PredictionClient<S>(m);
            p.Resync();
            for (uint s = 1; s <= 10; s++)
                p.LocalInput(In(s, 1, 0), s, 1f / 60f);
            p.ServerState(8, m.St, 1f / 60f);   // resync from a state
            int c = p.Corrections;
            Assert.IsFalse(p.ServerState(7, new S { P = new Vector3(9, 9, 9) }, 1f / 60f), "older than 8: dropped");
            Assert.AreEqual(c, p.Corrections);
            Assert.AreEqual(8u, p.Acked);
        }

        [Test]
        public void SuspendFollowsServerThenResyncs()
        {
            var m = new Mover();
            var p = new PredictionClient<S>(m);
            p.Resync();
            p.ServerState(0, new S(), 1f / 60f);
            p.LocalInput(In(1, 1, 0), 1, 1f / 60f);
            int steps = m.Steps;
            p.Suspend(true);   // knocked down: the server drives
            p.LocalInput(In(2, 1, 0), 2, 1f / 60f);
            p.LocalInput(In(3, 1, 0), 3, 1f / 60f);
            Assert.AreEqual(steps, m.Steps, "no local stepping while suspended");
            p.ServerState(2, new S { P = new Vector3(4, 0, 0) }, 1f / 60f);
            Assert.AreEqual(4f, m.St.P.X);
            p.Suspend(false);
            Assert.IsFalse(p.ServerState(2, new S { P = new Vector3(4, 0, 0) }, 1f / 60f), "the same ack again: stale");
            p.ServerState(3, new S { P = new Vector3(4.1f, 0, 0) }, 1f / 60f);
            Assert.AreEqual(4.1f, m.St.P.X, 1e-6, "resumed from the server's state (input 3 already applied there)");
            Assert.AreEqual(0, p.Corrections, "a resync is not a misprediction");
            p.LocalInput(In(4, 1, 0), 4, 1f / 60f);
            Assert.That(m.St.P.X, Is.GreaterThan(4.1f), "predicting again");
        }

        [Test]
        public void ServerQueueOrderedDedupsAndRepeats()
        {
            var q = new ServerInputQueue(true);
            Assert.IsFalse(q.Next(out _), "nothing yet");
            q.Receive(In(3, 0, 0));
            q.Receive(In(1, 0, 0));
            q.Receive(In(2, 0, 0));
            q.Receive(In(2, 0, 0));
            Assert.AreEqual(3, q.Count);
            Assert.IsTrue(q.Next(out var f)); Assert.AreEqual(1u, f.Seq);
            q.Receive(In(1, 0, 0));   // already applied
            Assert.AreEqual(2, q.Count);
            q.Next(out f); Assert.AreEqual(2u, f.Seq);
            q.Next(out f); Assert.AreEqual(3u, f.Seq);
            Assert.IsTrue(q.Next(out f)); Assert.AreEqual(3u, f.Seq, "starved: the last input again");
            Assert.AreEqual(1, q.Starved);
            Assert.AreEqual(3u, q.LastApplied);
            for (uint s = 4; s < 4 + ServerInputQueue.MaxQueue + 3; s++)
                q.Receive(In(s, 0, 0));
            Assert.AreEqual(ServerInputQueue.MaxQueue, q.Count);
            Assert.AreEqual(3, q.Overflowed);
            q.Next(out f); Assert.AreEqual(7u, f.Seq, "the oldest were dropped");
        }

        [Test]
        public void ServerQueueLatestIsGodotsRule()
        {
            // game.gd:697-705: inputs[pid] = the newest; an older packet after it never lands (unreliable_ordered).
            var q = new ServerInputQueue(false);
            q.Receive(In(5, 1, 0));
            q.Receive(In(4, 0, 1));
            q.Receive(In(6, -1, 0));
            Assert.IsTrue(q.Next(out var f)); Assert.AreEqual(6u, f.Seq);
            q.Receive(In(5, 0, 0));
            Assert.IsTrue(q.Next(out f)); Assert.AreEqual(6u, f.Seq, "kept the last one; the stale 5 was dropped");
        }

        [Test]
        public void SeqFilterWraps()
        {
            Assert.IsTrue(Seq16.Newer(1, 0));
            Assert.IsTrue(Seq16.Newer(0, 65535));
            Assert.IsTrue(Seq16.Newer(100, 65500));
            Assert.IsFalse(Seq16.Newer(65500, 100));
            Assert.IsFalse(Seq16.Newer(7, 7));
            Assert.IsTrue(Seq16.Newer(32767, 0));
            Assert.IsFalse(Seq16.Newer(32768, 0));
            Assert.AreEqual(-2, Seq16.Diff(65534, 0));
            var c = new SeqCounter();
            var flt = new SeqFilter();
            ushort a = c.Next(1), b = c.Next(1), h = c.Next(2);
            Assert.AreEqual(1, a); Assert.AreEqual(2, b); Assert.AreEqual(1, h);
            Assert.IsTrue(flt.Accept(1, b));
            Assert.IsFalse(flt.Accept(1, a), "older on the same stream: dropped");
            Assert.IsTrue(flt.Accept(2, h), "streams are independent");
            Assert.AreEqual(1, flt.Dropped);
            flt.Reset(1);
            Assert.IsTrue(flt.Accept(1, a));
            // long run across the wrap: every in-order message accepted, every late one dropped
            var f2 = new SeqFilter();
            var c2 = new SeqCounter();
            ushort prev = 0;
            for (int i = 0; i < 70000; i++)
            {
                ushort s = c2.Next(0);
                Assert.IsTrue(f2.Accept(0, s));
                if (i > 0 && i % 997 == 0)
                    Assert.IsFalse(f2.Accept(0, prev));
                prev = s;
            }
        }

        [Test]
        public void SanitizeIsGameGdSInputEx()
        {
            var w = new InputFrame
            {
                Move = new Vector2(3, 4), Raw = new Vector2(0.3f, 0.4f), Aim = new Vector3(0, 0, -2), Held = (Buttons)0x7FFF,
                PressCounters = 0x7FFFFFF, GrabFrames = 0x1234, ThrowFrames = 0x1234 >> 8, CamOrigin = new Vector3(1, float.NaN, 2), Seq = 9,
            };
            var f = InputSanitize.FromWire(w);
            Assert.AreEqual(0.6f, f.Move.X, 1e-6); Assert.AreEqual(0.8f, f.Move.Y, 1e-6);
            Assert.AreEqual(new Vector2(0.3f, 0.4f), f.Raw);
            Assert.AreEqual(new Vector3(0, 0, -1), f.Aim);
            Assert.AreEqual(0xFFFFF, f.PressCounters);
            Assert.AreEqual(0x34, f.GrabFrames);
            Assert.AreEqual(0x12, f.ThrowFrames);
            Assert.IsFalse(f.CamOrigin.IsFinite());
            Assert.AreEqual((Buttons)0x7FFF, f.Held, "b is stored as sent (player.gd masks it per body)");
            Assert.AreEqual(9u, f.Seq);
            Assert.IsTrue(f.Human, "network input is a person's (GDScript: has \"r\")");
            Assert.IsFalse(InputFrame.Of(Vector2.Zero, 0).Human, "bot/lab input is scripted");
        }

        [Test]
        public void AQueueGoesFromTheNewestToEachInOrderAndBack()
        {
            var q = new ServerInputQueue(false);
            uint Take() => q.Next(out var f) ? f.Seq : 0;
            for (uint s = 1; s <= 5; s++) q.Receive(new InputFrame { Seq = s });
            Assert.AreEqual(5u, Take(), "the newest");
            q.Receive(new InputFrame { Seq = 6 });
            q.Switch(true);
            foreach (uint s in new uint[] { 4, 5, 6, 7, 8 }) q.Receive(new InputFrame { Seq = s });
            Assert.AreEqual(6u, Take(), "each in order, none of those taken before");
            Assert.AreEqual(7u, Take());
            for (uint s = 9; s <= 12; s++) q.Receive(new InputFrame { Seq = s });
            q.Switch(false);
            Assert.AreEqual(12u, Take(), "of several waiting the newest");
            q.Receive(new InputFrame { Seq = 11 });
            Assert.AreEqual(12u, Take(), "and nothing older after it");
        }

        /// <summary>The start signal: held on the spot, the stick already forward. The signal takes a while to come, so the server is that far ahead by
        /// then: the body is there at once, what's drawn follows in steps legs can make.</summary>
        [Test]
        public void HandedBackTheDrawnBodyCatchesUpWithoutALeap()
        {
            const float Dt = 1f / 60f;
            var cl = new Mover();
            var p = new PredictionClient<S>(cl);
            var srv = new Mover();
            const int Lag = 4;   // (ticks each way)
            var up = new Queue<InputFrame>();
            var down = new Queue<(uint, S, bool)>();
            Vector3? was = null;
            float longest = 0, back = 0, off = 0;
            for (uint t = 1; t <= 180; t++)
            {
                var f = In(t, 1, 0);
                p.LocalInput(f, t, Dt);
                p.Frame(Dt);
                var at = cl.St.P + p.DrawOffset;
                if (was is Vector3 w) { longest = Math.Max(longest, Vector3.Distance(at, w)); back = Math.Max(back, w.X - at.X); }
                was = at;
                off = Math.Max(off, p.DrawOffset.Length());
                up.Enqueue(f);
                if (up.Count > Lag)
                {
                    var g = up.Dequeue();
                    bool held = g.Seq < 60;
                    if (!held) srv.Step(g, Dt);
                    down.Enqueue((g.Seq, srv.Capture(), held));
                }
                if (down.Count > Lag)
                {
                    var (seq, st, held) = down.Dequeue();
                    p.Suspend(held);
                    p.ServerState(seq, st, Dt);
                }
            }
            Assert.Greater(off, 0.2f, "it had something to catch up with");
            Assert.Less(longest, 0.18f, "the longest step drawn (a walk's is 0.083)");
            Assert.AreEqual(0f, back, 1e-6f, "never backwards");
            Assert.AreEqual(0f, p.DrawOffset.Length(), 1e-3f, "and then it's where the body is");
            Assert.AreEqual(0, p.Corrections, "which is no correction");
        }

        [Test]
        public void HandedBackSomewhereElseItIsSimplyThere()
        {
            foreach (bool told in new[] { false, true })
            {
                var cl = new Mover();
                var p = new PredictionClient<S>(cl);
                p.LocalInput(In(1, 0, 0), 1, 1f / 60);
                p.Suspend(true);
                p.ServerState(1, new S(), 1f / 60);
                p.LocalInput(In(2, 0, 0), 2, 1f / 60);
                p.Suspend(false);
                if (told) p.Resync();   // (a respawn that was announced, however near)
                p.ServerState(2, new S { P = new Vector3(told ? 1f : 5f, 0, 0) }, 1f / 60);
                Assert.AreEqual(Vector3.Zero, p.DrawOffset, "put somewhere else: nothing to follow");
            }
        }
    }
}
