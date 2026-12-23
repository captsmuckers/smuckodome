using System;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// A predicting driver's boost against the server's (2026-12-22). Both work it out from the same inputs; the server's answers say what it had left after
    /// each. After a skipped input the two karts cross the same pad a few ticks apart, and in between one has the boost and the other
    /// hasn't yet. That's the same boost, not a mistake: put right, it came on top of the one I (a lag further on) had already taken from
    /// that pad, and was taken off again a moment later. So round a boost of mine, what I had just before it and what I had just after it
    /// are both right. Anything else that stays different for a few answers is corrected, as if I had had the server's then.
    /// </summary>
    public sealed class KartBoostAgree
    {
        /// <summary>The same boost may come so many ticks earlier or later on the other side; a difference up to Slack seconds is none; so many answers in a row
        /// before anything is put right.</summary>
        public const int Near = 8, Answers = 3;
        public const double Slack = 0.08;

        const int Keep = 128;
        struct Note { public int Seq; public double T, Before; public bool Got; }
        readonly Note[] _notes = new Note[Keep];
        int _last, _off, _since;

        /// <summary>(tests) how often the server put it right; and by more than a moment (Moment s): a boost one side hadn't got, not the same one burnt a little less
        /// (in the air it burns half as fast, and over a crest two centimetres decide who's in the air).</summary>
        public int Fixes, Wrong;
        public const double Moment = 0.15;

        static int At(int seq) => ((seq % Keep) + Keep) % Keep;

        public void Clear()
        {
            Array.Clear(_notes, 0, Keep);
            _last = _off = _since = 0;
        }

        /// <summary>What my boost had left (s) after input seq (each input in turn).</summary>
        public void Mine(int seq, double t)
        {
            var was = _notes[At(seq - 1)];
            bool got = seq > 1 && was.Seq == seq - 1 && t > was.T + 0.01;
            _notes[At(seq)] = new Note { Seq = seq, T = t, Before = was.T, Got = got };
            _last = seq;
        }

        /// <summary>The server's after input seq: what to add to mine now (s; 0: nothing).</summary>
        public double Theirs(int seq, double t)
        {
            var h = _notes[At(seq)];
            if (h.Seq != seq || seq <= 0)
                return 0.0;
            double d = t - h.T;
            if (Math.Abs(d) <= Slack || SameBoost(seq, t))
            {
                _off = 0;
                return 0.0;
            }
            if (_off++ == 0)
                _since = seq;
            // (mine may still be coming: with hardly any lag I'm not that far yet)
            if (_off < Answers || _last < _since + Near)
                return 0.0;
            // from theirs on through my inputs since: it burnt on, and what I got meanwhile came on top
            double x = t, old = h.T;
            h.T = t;
            _notes[At(seq)] = h;
            for (int i = seq + 1; i <= _last; i++)
            {
                var n = _notes[At(i)];
                double burnt = n.Got ? 0.0 : old > n.T ? old - n.T : 1.0 / 60.0, before = x;
                x = n.Got ? x + n.T - n.Before : Math.Max(0.0, x - burnt);
                old = n.T;
                (n.T, n.Before) = (x, before);
                _notes[At(i)] = n;
            }
            _off = 0;
            Fixes++;
            if (Math.Abs(d) > Moment)
                Wrong++;
            return x - old;
        }

        /// <summary>A hit took it, after input seq, and there was none to be had since: so mine is nothing from there on.</summary>
        public void Lost(int seq)
        {
            for (int i = 0; i < Keep; i++)
                if (_notes[i].Seq >= seq)
                    _notes[i] = new Note { Seq = _notes[i].Seq };
            _off = 0;
        }

        /// <summary>Did I get a boost close to that input, and is this what one has shortly before it, or shortly after?</summary>
        bool SameBoost(int seq, double t)
        {
            for (int s = seq - Near; s <= seq + Near; s++)
            {
                var n = _notes[At(s)];
                if (n.Seq != s || !n.Got)
                    continue;
                double burnt = Near / 60.0 + Slack;
                // (theirs came first: what I had after it, less what has burnt since; or it's still to come: what I had before it)
                if (s >= seq ? t <= n.T + Slack && t >= n.T - burnt : t <= n.Before + Slack && t >= n.Before - burnt)
                    return true;
            }
            return false;
        }
    }
}
