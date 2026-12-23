using System;
using System.Collections.Generic;
using System.Numerics;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// A joined driver's numbered inputs on the server, one for each tick (2026-12-22). They're numbered sixty a second, so the server knows which one is due. One that
    /// isn't there in time is guessed (the last one again) and counts AS THAT NUMBER; when it does come, it's past. So the kart has always made
    /// as many steps as the inputs say, and its driver, who has it where those inputs took it, has nothing to put right but what the guess
    /// got wrong: centimetres. (Until then a guess was a tick on top, and the heap that came later was cut short: each of them half a metre
    /// at 30 m/s, back and forth.) Nobody gains by holding inputs back: a tick is a step, whosever input it is.
    /// </summary>
    public sealed class KartInputLine
    {
        /// <summary>One tick's: the stick, the buttons, and what the steering help on the driver's machine made of them (with KartHelp.Bit).</summary>
        public struct One { public Vector2 Raw; public int B; public KartHelp.Did Did; }

        /// <summary>At most so many wait; when there were always Ahead of them or more for a second (not just a burst), it leaves one out; the count goes back to the driver's after so many (Back) ticks
        /// of nothing but late ones (their machine stood still for a moment, or the way got longer).</summary>
        public const int Most = 12, Ahead = 4, Look = 60, Back = 8, InHand = 2;
        /// <summary>A button only touched while it wasn't heard still counts, for one tick; and so does one held all along but let go for a moment in between (a drift ends
        /// there, with its boost, and the next begins: missed, the two sides had different drifts for a second and more).</summary>
        const int Taps = KartRace.DriftBtn | KartRace.ItemBtn;

        readonly List<(int Seq, One In)> _q = new List<(int, One)>();
        One _last;
        int _behind, _few = int.MaxValue, _looked;

        /// <summary>The number of the input played last, and of the newest that came.</summary>
        public int Seq { get; private set; }
        public int Newest { get; private set; }
        public int Waiting => _q.Count;
        /// <summary>The newest that came, played or not (what they hold right now: when did they floor it?).</summary>
        public One Latest => _q.Count > 0 ? _q[_q.Count - 1].In : _last;
        /// <summary>(tests) guessed; left out; and by how many ticks the count went back: a kart really is that far from where its driver has it.</summary>
        public int Guessed, LeftOut, WentBack;

        public void Add(int seq, in One o)
        {
            if (seq <= Newest || seq <= 0)
                return;
            Newest = seq;
            _q.Add((seq, o));
            if (_q.Count > Most)
            {
                LeftOut += _q[0].Seq > Seq ? 1 : 0;   // (else it's guessed already)
                _q.RemoveAt(0);
            }
        }

        /// <summary>Before the green: nothing's driven, so the count follows what comes, with `keep` of them in hand (a little to live on when
        /// one is late: at the green, where nothing is moving yet, it costs nothing).</summary>
        public One Follow(int keep)
        {
            while (_q.Count > keep)
            {
                (Seq, _last) = _q[0];
                _q.RemoveAt(0);
            }
            _behind = _looked = 0;
            _few = int.MaxValue;
            return _last;
        }

        /// <summary>This tick's. `deaf`: (tests) as if nothing had come.</summary>
        public One Next(bool deaf = false)
        {
            int taps = 0, gaps = 0, late = 0;
            var was = _last;
            if (!deaf)
                while (_q.Count > 0 && _q[0].Seq <= Seq)   // (guessed already)
                {
                    (late, _last) = _q[0];
                    taps |= _last.B & ~was.B & Taps;
                    gaps |= was.B & ~_last.B & Taps;
                    _q.RemoveAt(0);
                }
            if (!deaf && _q.Count > 0 && (_q[0].Seq == Seq + 1 || _q[0].Seq > Seq + Back))
            {
                bool jump = _q[0].Seq != Seq + 1;   // (nothing for so long that somebody else drove: begin again with the newest)
                do
                {
                    (Seq, _last) = _q[0];
                    _q.RemoveAt(0);
                }
                while (jump && _q.Count > InHand);
                _behind = 0;
                _few = Math.Min(_few, _q.Count);
                if (++_looked >= Look)
                {
                    if (_few >= Ahead)   // (they send more than there are ticks)
                    {
                        taps |= _last.B & ~was.B & Taps;
                        gaps |= was.B & ~_last.B & Taps;
                        (Seq, _last) = _q[0];
                        _q.RemoveAt(0);
                        LeftOut++;
                    }
                    (_few, _looked) = (int.MaxValue, 0);
                }
            }
            else
            {
                Seq++;
                Guessed++;
                _last.Did.LetGo = false;   // (once is enough)
                if (late > 0 && ++_behind >= Back)
                {
                    WentBack += Seq - late;
                    Seq = late;
                    _behind = 0;
                }
            }
            var o = _last;
            o.B = (o.B | taps) & ~gaps;
            return o;
        }
    }
}
