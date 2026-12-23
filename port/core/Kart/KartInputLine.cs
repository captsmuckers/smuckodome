using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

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

        /// <summary>InHand: so many wait from the green on, and so many are left when there were too many. Too many: never fewer than Far of them for Soon ticks (all that's too much
        /// goes at once), or than Ahead of them for Look ticks (one goes, and the next Step ticks later: each is half a metre at the wheel, five at once were a tug of two metres after a
        /// host stood still for a tenth of a second). That happens when this machine stood still: the ticks it missed are gone (FishNet makes up for three), but the inputs for them all come. Until 2026-12-23
        /// the thirteenth pushed out the very one that was due, one a tick, and nothing the driver did counted any more.</summary>
        public const int InHand = 2, Ahead = 3, Look = 20, Step = 10, Far = 8, Soon = 10;
        /// <summary>Late in so many of the last Window ticks (not one after the other: with pictures of uneven length it's every third or so): the count goes back, by as much as the
        /// latest of them was late and one more.</summary>
        public const int Lates = 6, Window = 60;
        /// <summary>So many can wait at all; and further on than this there's no guessing up to the next one.</summary>
        public const int Most = 90, Hole = 30;
        /// <summary>A button only touched while it wasn't heard still counts, for one tick; and so does one held all along but let go for a moment in between (a drift ends
        /// there, with its boost, and the next begins: missed, the two sides had different drifts for a second and more).</summary>
        const int Taps = KartRace.DriftBtn | KartRace.ItemBtn;

        readonly List<(int Seq, One In)> _q = new List<(int, One)>();
        One _last;
        /// <summary>For the last ticks: how many were waiting, and how late the newest late one was (0: none).</summary>
        readonly int[] _waited = new int[Look], _late = new int[Window];
        int _nWaited, _nLate, _step;
        bool _cut;

        /// <summary>The number of the input played last, and of the newest that came.</summary>
        public int Seq { get; private set; }
        public int Newest { get; private set; }
        public int Waiting => _q.Count;
        /// <summary>(tests) guessed; left out; and by how many ticks the count went back: a kart really is that far from where its driver has it.</summary>
        public int Guessed, LeftOut, WentBack;

        /// <summary>A number further away than this isn't believed at once, only when Sure messages in a row go on from there: after a long silence they really are
        /// that far on, and a machine that built its kart anew counts from 1 again (it's begun again with them then). And never one near the end of all numbers.</summary>
        public const int Leap = 120, Sure = 3, Last = 1 << 30;
        int _odd, _odds;

        /// <summary>A message from the driver's machine: the newest input's number, that input and the few before it again (newest first). From outside, so nothing in it is
        /// taken on trust: a stick that isn't a number is no stick (one NaN, and the server's whole tick threw), and one number out of the blue doesn't make
        /// all the real ones after it old (that player couldn't have driven any more). False: nothing in it to use.</summary>
        public bool Take(int seq, IReadOnlyList<One> newestFirst)
        {
            if (seq <= 0 || seq > Last || newestFirst.Count == 0 || seq <= Newest && seq >= Newest - Leap)
                return false;
            if (seq < Newest || seq - Newest > Leap)
            {
                _odds = _odds > 0 && seq > _odd && seq - _odd <= Leap ? _odds + 1 : 1;
                _odd = seq;
                if (_odds < Sure)
                    return false;
                _q.Clear();
                Newest = Seq = Math.Max(0, seq - newestFirst.Count);
                _nWaited = _nLate = 0;
                _cut = false;
            }
            _odds = 0;
            for (int i = newestFirst.Count - 1; i >= 0; i--)
            {
                var o = newestFirst[i];
                o.Raw = float.IsFinite(o.Raw.X) && float.IsFinite(o.Raw.Y) ? o.Raw.LimitLength(1.0) : Vector2.Zero;
                Add(seq - i, o);
            }
            return true;
        }

        public void Add(int seq, in One o)
        {
            if (seq <= Newest || seq <= 0)
                return;
            Newest = seq;
            _q.Add((seq, o));
            if (_q.Count > Most)
            {
                if (_q[0].Seq > Seq)   // (else it's guessed already)
                {
                    LeftOut++;
                    _cut = true;
                }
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
            _nWaited = _nLate = 0;
            _cut = false;
            return _last;
        }

        /// <summary>This tick's: called once a tick, whether anything came or not. `deaf`: (tests) as if nothing had come.</summary>
        public One Next(bool deaf = false)
        {
            int was = _last.B, taps = 0, gaps = 0, late = 0, guessed = Guessed;
            bool letGo = false;
            void Pass()
            {
                (_, _last) = _q[0];
                _q.RemoveAt(0);
                taps |= _last.B & ~was & Taps;
                gaps |= was & ~_last.B & Taps;
                letGo |= _last.Did.LetGo;   // (the help let go of a slide: also when that comes late, or is left out)
            }

            if (!deaf)
                while (_q.Count > 0 && _q[0].Seq <= Seq)   // (guessed already)
                {
                    late = Seq - _q[0].Seq + 1;
                    Pass();
                }
            if (!deaf && _q.Count > 0 && (_q[0].Seq == Seq + 1 || _q[0].Seq > Seq + Hole || _cut))
            {
                bool jump = _q[0].Seq != Seq + 1;
                do
                {
                    Seq = _q[0].Seq;
                    Pass();
                }
                while (jump && _q.Count > InHand);
                _cut = false;
                int cut = TooMany();
                if (cut > 0)
                {
                    for (int n = cut; n > 0; n--)
                    {
                        Seq = _q[0].Seq;
                        Pass();
                        LeftOut++;
                    }
                    for (int i = 0; i < Look; i++)
                        _waited[i] -= cut;
                }
            }
            else
            {
                Seq++;
                Guessed++;
                _nWaited = 0;
            }
            int back = Late(late);
            if (back > 0)
            {
                Seq -= back;
                WentBack += back;
                Guessed = guessed + 1;   // (whatever it played: it isn't the one with the number it counts as now)
                _nLate = _nWaited = 0;
            }
            var o = _last;
            o.B = (o.B | taps) & ~gaps;
            o.Did.LetGo = letGo;
            _last.Did.LetGo = false;   // (once is enough)
            return o;
        }

        /// <summary>How many to leave out now.</summary>
        int TooMany()
        {
            _waited[_nWaited++ % Look] = _q.Count;
            if (--_step > 0)
                return 0;
            int soon = int.MaxValue, all = int.MaxValue;
            for (int i = 1; i <= Math.Min(_nWaited, Look); i++)
            {
                all = Math.Min(all, _waited[(_nWaited - i) % Look]);
                if (i == Soon)
                    soon = all;
            }
            int cut = _nWaited >= Soon && soon >= Far ? soon - InHand : _nWaited >= Look && all >= Ahead ? 1 : 0;
            if (cut > 0)
                _step = Step;
            return cut;
        }

        /// <summary>By how much to go back: 0, or enough for the latest of the last ticks and one more.</summary>
        int Late(int by)
        {
            _late[_nLate++ % Window] = by;
            if (by == 0)
                return 0;
            int n = 0, worst = 0;
            for (int i = 0; i < Math.Min(_nLate, Window); i++)
            {
                n += _late[i] > 0 ? 1 : 0;
                worst = Math.Max(worst, _late[i]);
            }
            return n >= Lates ? worst + 1 : 0;
        }
    }
}
