using System;
using System.Collections.Generic;
using System.Globalization;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Net
{
    /// <summary>
    /// scripts/fake_lag.gd (debug: play as if far from the server, --fake-lag=&lt;ms&gt;,&lt;jitter_ms&gt;,&lt;loss_pct&gt;):
    /// the spec, its label and its random draws. The UDP relay (Proxy, fake_lag.gd:89-152) is engine code and is not
    /// here. Card L1-37 (b), ported and checked against golden/fakelag.
    /// </summary>
    public sealed class FakeLagSpec
    {
        /// <summary>fake_lag.gd:16 ms: round-trip delay.</summary>
        public double Ms;
        /// <summary>:17 jitter.</summary>
        public double Jitter;
        /// <summary>:18 loss: percent of packets dropped, each direction.</summary>
        public double Loss;
        /// <summary>:19 rng (GDScript: RandomNumberGenerator.new(), randomized in parse).</summary>
        public GodotRng Rng;

        public FakeLagSpec(GodotRng rng) { Rng = rng; }

        /// <summary>
        /// fake_lag.gd:23-34 parse: "120,25,2" -&gt; a spec, or null for "", "0,0,0" or garbage.
        /// `rng` replaces `l.rng.randomize()`: the caller passes a randomized (or, in tests, seeded) GodotRng and the
        /// spec keeps it as <see cref="Rng"/>. Numbers follow Godot's String.split_floats(",") (empty parts count,
        /// each part read with String.to_float).
        /// </summary>
        public static FakeLagSpec? Parse(string spec, GodotRng rng)
        {
            var f = new List<double>();
            foreach (var part in spec.Split(','))
                f.Add(ToFloat(part));
            if (f.Count == 0)
                return null;
            var l = new FakeLagSpec(rng);
            l.Ms = Math.Max(0.0, f[0]);
            l.Jitter = f.Count > 1 ? Math.Max(0.0, f[1]) : 0.0;
            l.Loss = f.Count > 2 ? GdMath.Clamp(f[2], 0.0, 100.0) : 0.0;
            if (l.Ms <= 0.0 && l.Jitter <= 0.0 && l.Loss <= 0.0)
                return null;
            return l;
        }

        // Godot String.to_float for the shapes a spec can hold: leading blanks, a sign, digits, '.', an exponent;
        // reading stops at the first other character; nothing readable = 0.
        static double ToFloat(string s)
        {
            int i = 0;
            while (i < s.Length && s[i] <= ' ')
                i++;
            int start = i;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
                i++;
            int digits = 0;
            while (i < s.Length && char.IsDigit(s[i])) { i++; digits++; }
            if (i < s.Length && s[i] == '.')
            {
                i++;
                while (i < s.Length && char.IsDigit(s[i])) { i++; digits++; }
            }
            if (digits == 0)
                return 0.0;
            int end = i;
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                int j = i + 1;
                if (j < s.Length && (s[j] == '+' || s[j] == '-'))
                    j++;
                int ed = 0;
                while (j < s.Length && char.IsDigit(s[j])) { j++; ed++; }
                if (ed > 0)
                    end = j;
            }
            string num = s.Substring(start, end - start);
            if (num.StartsWith("+", StringComparison.Ordinal))
                num = num.Substring(1);
            return double.Parse(num, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        /// <summary>fake_lag.gd:37-38 label: "%d ms, +-%d ms jitter, %s%% loss".</summary>
        public string Label()
            => GdFormat.F("%d ms, +-%d ms jitter, %s%% loss", (long)Ms, (long)Jitter, GdFormat.Str(GdMath.Snapped(Loss, 0.1)));

        /// <summary>fake_lag.gd:42-43 one_way: seconds for one packet, one way (one rng.randf_range draw).</summary>
        public double OneWay()
            => Math.Max(0.0, Ms * 0.5 + Rng.RandfRange((float)(-Jitter * 0.5), (float)(Jitter * 0.5))) * 0.001;

        /// <summary>fake_lag.gd:46-47 lost (draws rng.randf() only when loss &gt; 0).</summary>
        public bool Lost() => Loss > 0.0 && Rng.Randf() * 100.0 < Loss;
    }

    /// <summary>
    /// fake_lag.gd:52-84 Line: an unreliable_ordered channel with the fake delay. Items arrive after the delay, some
    /// never; an item that arrives after a newer one is dropped. legs = 2 delays by a round trip.
    /// </summary>
    public sealed class FakeLagLine<T> where T : class
    {
        public readonly FakeLagSpec Lag;
        public readonly int Legs;
        /// <summary>:55 q: queued [due, seq, item] entries, oldest first.</summary>
        public List<(double Due, int Seq, T Item)> Q = new List<(double Due, int Seq, T Item)>();
        int _seq;    // :56
        int _last;   // :57

        /// <summary>:59-61 _init(l, n_legs := 1).</summary>
        public FakeLagLine(FakeLagSpec lag, int legs = 1)
        {
            Lag = lag;
            Legs = legs;
        }

        /// <summary>:63-70 push.</summary>
        public void Push(T item, double now)
        {
            _seq += 1;
            if (Lag.Lost())
                return;
            double d = Lag.OneWay();
            if (Legs > 1)
                d += Lag.OneWay();
            Q.Add((now + d, _seq, item));
        }

        /// <summary>:73-84 pop: the newest item that has arrived by `now` (null if none arrived this time).</summary>
        public T? Pop(double now)
        {
            T? output = null;
            var keep = new List<(double Due, int Seq, T Item)>();
            foreach (var e in Q)
            {
                if (e.Due <= now)
                {
                    if (e.Seq > _last)
                    {
                        _last = e.Seq;
                        output = e.Item;
                    }
                }
                else
                    keep.Add(e);
            }
            Q = keep;
            return output;
        }
    }
}
