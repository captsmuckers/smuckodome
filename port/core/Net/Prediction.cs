using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Core.Net
{
    /// <summary>The body state a predicted mover saves and restores. Position and Velocity are compared to decide a
    /// correction; everything else the step reads (coyote timer, jump buffer, air kind, crisp "own" velocity...) must be
    /// in the struct too, or a replay starts from the wrong place.</summary>
    public interface IMoverState
    {
        Vec3 Position { get; }
        Vec3 Velocity { get; }
    }

    /// <summary>
    /// The deterministic movement step both server and predicting client run (feel guide tier 2 rule 2,
    /// docs/designs/game_feel_guide.md:42-43). Implemented by the kinematic player body (port/PHASE2.md "Player body").
    /// Replaces the phase-0 SmuckoDome.Net.IPredictedMover (it moved here so the reconcile logic is engine-free).
    /// </summary>
    public interface IPredictedMover<TState> where TState : struct, IMoverState
    {
        /// <summary>Advance one fixed tick from `input`. Reads only what both sides have (input, own state, static
        /// level geometry through the physics query).</summary>
        void Step(in InputFrame input, float dt);
        TState Capture();
        void Restore(in TState s);
    }

    /// <summary>
    /// Client side of own-player prediction (feel guide tier 2, game_feel_guide.md:38-45; INetFacade IPrediction):
    /// every local tick the input is stepped at once and remembered with the state it produced; when the server's
    /// state for the last input it applied arrives, it is compared with what was predicted for that input. Off by
    /// more than the margin: restore the server's state, replay every later input, and hide the jump by a visual
    /// offset that decays over about 0.1 s (never a snap, except a teleport). New code: Godot had no prediction.
    /// </summary>
    public sealed class PredictionClient<TState> where TState : struct, IMoverState
    {
        struct Entry
        {
            public uint Seq;
            public bool Used;
            public InputFrame Input;
            public bool Predicted;
            public TState After;
        }

        /// <summary>Inputs kept (2 s at 60 Hz: more than any round trip we play on).</summary>
        public const int History = 128;
        /// <summary>Metres of position error that trigger a correction (smaller ones are float noise).</summary>
        public double PosMargin = 0.03;
        /// <summary>m/s of velocity error that trigger a correction.</summary>
        public double VelMargin = 0.25;
        /// <summary>The visual offset decays as exp(-SmoothRate * t): 30/s leaves 5 % after 0.1 s.</summary>
        public double SmoothRate = 30.0;
        /// <summary>Handed back to its owner (the start signal, on their feet again), the body is at once where the server's went while the word was on its way:
        /// what's drawn follows by this rate, gentler than a correction's (60 cm at once was a leap).</summary>
        public double CatchUpRate = 10.0;
        /// <summary>Further than this it was put somewhere else meanwhile: nothing to follow.</summary>
        public double CatchUpMost = 1.5;
        /// <summary>A correction this large is a teleport: no smoothing (SnapshotRules.Jump, game.gd:778).</summary>
        public double SnapDistance = SnapshotRules.Jump;
        /// <summary>Optional: hidden-state mismatch (e.g. on the ground on one side only) that also forces a replay.</summary>
        public Func<TState, TState, bool>? Mismatch;

        readonly IPredictedMover<TState> _mover;
        readonly Entry[] _ring = new Entry[History];
        uint _newest;
        bool _any;
        bool _suspended;
        bool _resync = true;
        /// <summary>The next server state is the first one after a <see cref="Suspend"/>; and: the offset is what's left to catch up from it.</summary>
        bool _back, _catching;
        Vec3 _offset;

        public PredictionClient(IPredictedMover<TState> mover)
        {
            _mover = mover;
        }

        /// <summary>Corrections made (labs: "prediction_corrections" must stay near 0 with fake lag and no loss).</summary>
        public int Corrections { get; private set; }
        /// <summary>Inputs replayed in total.</summary>
        public int Replayed { get; private set; }
        public bool Suspended => _suspended;
        /// <summary>Where to draw the body: the predicted position plus the decaying correction offset.</summary>
        public Vec3 DrawOffset => _offset;
        /// <summary>The newest acknowledged input (0 = none yet).</summary>
        public uint Acked { get; private set; }

        ref Entry Slot(uint seq) => ref _ring[seq % History];

        /// <summary>Client tick: input `seq` was sampled. Steps the mover unless prediction is suspended or not synced
        /// yet; the input is remembered either way (a resume replays it).</summary>
        public void LocalInput(in InputFrame input, uint seq, float dt)
        {
            ref var e = ref Slot(seq);
            e.Seq = seq;
            e.Used = true;
            e.Input = input;
            e.Predicted = false;
            if (!_suspended && !_resync)
            {
                _mover.Step(input, dt);
                e.After = _mover.Capture();
                e.Predicted = true;
            }
            _newest = seq;
            _any = true;
        }

        /// <summary>The server's state after it applied input `lastSeq` (OwnStateMsg). Returns true if a correction
        /// (restore + replay) happened.</summary>
        public bool ServerState(uint lastSeq, in TState server, float dt)
        {
            if (_any && (int)(lastSeq - Acked) <= 0 && Acked != 0)
                return false;   // older than one already handled (unreliable: may arrive out of order)
            Acked = lastSeq;
            if (_suspended)
            {
                _mover.Restore(server);   // server-driven: the body is where the server says (snapshots draw it)
                _offset = Vec3.Zero;
                return false;
            }
            ref var e = ref Slot(lastSeq);
            bool have = e.Used && e.Seq == lastSeq && e.Predicted;
            bool wrong = _resync || !have || Off(e.After, server);
            if (!wrong)
                return false;
            Vec3 before = _mover.Capture().Position;
            _mover.Restore(server);
            if (_any && (int)(_newest - lastSeq) > 0)
            {
                uint n = Math.Min(_newest - lastSeq, (uint)History - 1);
                for (uint s = _newest - n + 1; (int)(s - _newest) <= 0; s++)
                {
                    ref var r = ref Slot(s);
                    if (!r.Used || r.Seq != s)
                        continue;
                    _mover.Step(r.Input, dt);
                    r.After = _mover.Capture();
                    r.Predicted = true;
                    Replayed++;
                }
            }
            Vec3 after = _mover.Capture().Position;
            if (_resync)
            {
                _resync = false;
                _offset = _back && before.DistanceTo(after) <= CatchUpMost ? before - after : Vec3.Zero;
                _catching = _back;
                _back = false;
            }
            else
            {
                _offset += before - after;
                if (_offset.LengthGd() > SnapDistance)
                    _offset = Vec3.Zero;
                Corrections++;
            }
            return true;
        }

        bool Off(in TState predicted, in TState server)
        {
            if (predicted.Position.DistanceTo(server.Position) > PosMargin)
                return true;
            if (predicted.Velocity.DistanceTo(server.Velocity) > VelMargin)
                return true;
            return Mismatch != null && Mismatch(predicted, server);
        }

        /// <summary>Render frame: decay the correction offset.</summary>
        public void Frame(double dt)
        {
            if (_offset == Vec3.Zero)
                return;
            _offset *= (float)Math.Exp(-(_catching ? CatchUpRate : SmoothRate) * dt);
            if (_offset.LengthSquared() < 1e-8f)
            {
                _offset = Vec3.Zero;
                _catching = false;
            }
        }

        /// <summary>Grab, carry, knock-down, vehicle (game_feel_guide.md:42): the server drives the body; on resume
        /// the next server state is taken as is and the inputs after it are replayed.</summary>
        public void Suspend(bool on)
        {
            if (on == _suspended)
                return;
            _suspended = on;
            if (!on)
                _resync = true;
            _back = !on;
            _offset = Vec3.Zero;
        }

        /// <summary>A teleport or respawn the server announced (or a new body): take the next server state as is.</summary>
        public void Resync()
        {
            _resync = true;
            _back = false;
            _offset = Vec3.Zero;
        }
    }

    /// <summary>
    /// Server side of the input stream for one player. Godot kept only the newest input (game.gd:697-705
    /// _s_input_ex: inputs[pid] = inp, unreliable_ordered drops older ones): <see cref="Latest"/> mode, used by every
    /// mode that does not predict. A predicting mode needs every input applied once, in order, one per tick
    /// (<see cref="Ordered"/> mode): the client sends each input with the last <see cref="Redundancy"/> - 1 before it, the
    /// queue drops duplicates and keeps a small jitter buffer; an empty queue repeats the last input (press counters
    /// make that safe: PressTrack, press_track.gd:1-12, never repeats a press). New code.
    /// </summary>
    public sealed class ServerInputQueue
    {
        /// <summary>Inputs per InputMsg: the newest and the two before it.</summary>
        public const int Redundancy = 3;
        /// <summary>Queued inputs beyond this are dropped oldest-first (the client ran ahead: ~100 ms).</summary>
        public const int MaxQueue = 6;

        public bool Ordered;
        readonly List<InputFrame> _q = new List<InputFrame>();
        uint _lastTaken;
        bool _any;
        InputFrame _last;

        public ServerInputQueue(bool ordered) { Ordered = ordered; }

        /// <summary>The mode changed: every input in order from now on, or only the newest again (then what waits before it is dropped). What was
        /// taken stays taken: nothing old is played twice.</summary>
        public void Switch(bool ordered)
        {
            Ordered = ordered;
            if (!ordered && _q.Count > 1)
                _q.RemoveRange(0, _q.Count - 1);
        }

        /// <summary>Ticks that found the queue empty and repeated the last input.</summary>
        public int Starved { get; private set; }
        /// <summary>How many ticks in a row up to now had only the last input again (0: this tick's is new).</summary>
        public int Stale { get; private set; }
        /// <summary>Inputs dropped because the queue was too long.</summary>
        public int Overflowed { get; private set; }
        /// <summary>The sequence of the input applied last (echoed to the owner in OwnStateMsg).</summary>
        public uint LastApplied => _lastTaken;
        public int Count => _q.Count;

        /// <summary>One received frame (call for each of an InputMsg's frames; order does not matter).</summary>
        public void Receive(in InputFrame f)
        {
            if (_any && (int)(f.Seq - _lastTaken) <= 0)
                return;   // already applied (or older)
            int i = _q.Count;
            while (i > 0 && (int)(_q[i - 1].Seq - f.Seq) > 0)
                i--;
            if (i > 0 && _q[i - 1].Seq == f.Seq)
                return;   // duplicate (redundant copy)
            _q.Insert(i, f);
            if (!Ordered)
            {
                // Godot semantics: only the newest counts.
                var newest = _q[_q.Count - 1];
                _q.Clear();
                _q.Add(newest);
                return;
            }
            while (_q.Count > MaxQueue)
            {
                _q.RemoveAt(0);
                Overflowed++;
            }
        }

        /// <summary>The input for this server tick. False only before the first input ever arrived.</summary>
        public bool Next(out InputFrame f)
        {
            if (_q.Count == 0)
            {
                f = _last;
                if (_any)
                {
                    Starved++;
                    Stale++;
                }
                return _any;
            }
            Stale = 0;
            f = _q[0];
            _q.RemoveAt(0);
            _last = f;
            _lastTaken = f.Seq;
            _any = true;
            return true;
        }
    }
}
