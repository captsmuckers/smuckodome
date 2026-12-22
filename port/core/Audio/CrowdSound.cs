using System;

namespace SmuckoDome.Core.Audio
{
    /// <summary>
    /// A crowd made in code (Kart's speedway; no recordings): two seamless mono loops at <see cref="Rate"/>.
    /// <see cref="Murmur"/> is dozens of people talking at once, <see cref="Roar"/> the same stand on its feet: long "aah" and "ooh"
    /// shouts, clapping, a few whistles. Each voice is a buzz at its own pitch through two moving resonances (a mouth), broken into
    /// syllables or shouts, over a wash of shaped noise (the voices too far off to tell apart). Pure sums, no engine: safe on a
    /// worker thread. Both come out at the same loudness (<see cref="Rms"/>).
    /// </summary>
    public static class CrowdSound
    {
        public const int Rate = 22050;
        /// <summary>The loops' loudness (-14 dB) and the highest peak they may have.</summary>
        public const double Rms = 0.2, Peak = 0.95;

        /// <summary>A resonance: rings at f, its width bw (Hz).</summary>
        struct Ring
        {
            double _a1, _a2, _g, _y1, _y2;
            public void Tune(double f, double bw)
            {
                double r = Math.Exp(-Math.PI * bw / Rate);
                _a1 = 2.0 * r * Math.Cos(2.0 * Math.PI * f / Rate);
                _a2 = -r * r;
                _g = 1.0 - r;
            }
            public double Go(double x)
            {
                double y = _g * x + _a1 * _y1 + _a2 * _y2;
                _y2 = _y1;
                return _y1 = y;
            }
        }

        public static float[] Murmur(double secs = 7.0, int voices = 44, int seed = 11) => Make(secs, voices, seed, false);
        public static float[] Roar(double secs = 6.0, int voices = 52, int seed = 23) => Make(secs, voices, seed, true);

        static float[] Make(double secs, int voices, int seed, bool roar)
        {
            var rnd = new Random(seed);
            double R(double a, double b) => a + (b - a) * rnd.NextDouble();
            int n = (int)(secs * Rate), lap = Rate / 2, all = n + lap;   // (half a second more, laid over the start: no seam)
            var mix = new double[all];
            for (int v = 0; v < voices; v++)
            {
                bool high = rnd.NextDouble() < 0.5;
                double pitch = roar ? (high ? R(330, 560) : R(190, 330)) : (high ? R(170, 260) : R(95, 150));
                double near = Math.Pow(R(0.25, 1.0), 1.5), ph = rnd.NextDouble(), air = roar ? 0.35 : 0.18;
                Ring m1 = default, m2 = default;
                double env = 0.0, want = 0.0, f0 = pitch, f0To = pitch;
                int left = (int)(R(0.0, roar ? 1.0 : 0.3) * Rate);
                bool on = false;
                for (int i = 0; i < all; i++)
                {
                    if (--left <= 0)
                    {
                        on = !on;
                        if (on)
                        {
                            // a syllable, or a shout: a vowel (two resonances) and a pitch to glide to
                            left = (int)((roar ? R(0.5, 1.8) : R(0.07, 0.22)) * Rate);
                            bool ooh = rnd.NextDouble() < 0.35;
                            m1.Tune(roar ? (ooh ? R(380, 520) : R(680, 900)) : R(300, 750), 90);
                            m2.Tune(roar ? (ooh ? R(800, 1000) : R(1150, 1600)) : R(900, 2200), 140);
                            want = R(0.5, 1.0);
                            f0To = pitch * R(0.88, 1.18);
                        }
                        else
                        {
                            left = (int)((roar ? R(0.1, 0.7) : rnd.NextDouble() < 0.12 ? R(0.4, 1.3) : R(0.03, 0.12)) * Rate);
                            want = 0.0;
                        }
                    }
                    env += (want - env) * (roar ? 0.0009 : 0.004);
                    f0 += (f0To - f0) * 0.0004;
                    ph += f0 / Rate;
                    if (ph >= 1.0) ph -= 1.0;
                    double buzz = (ph < 0.5 ? 4.0 * ph * (1.0 - 2.0 * ph) : 0.0) - 0.166;   // (a soft pulse, like a voice's)
                    double x = (buzz + air * (rnd.NextDouble() - 0.5)) * env * near;
                    mix[i] += 1.0 * m1.Go(x) + 0.7 * m2.Go(x);
                }
            }
            Level(mix, 1.0);
            // the wash: noise through a broad band or two, swelling slowly
            var wash = new double[all];
            Ring w1 = default, w2 = default;
            w1.Tune(roar ? 900 : 480, roar ? 900 : 600);
            w2.Tune(roar ? 1900 : 1300, roar ? 1800 : 1200);
            double s1 = R(0, 6), s2 = R(0, 6);
            for (int i = 0; i < all; i++)
            {
                double x = rnd.NextDouble() - 0.5, t = (double)i / Rate;
                wash[i] = (w1.Go(x) + (roar ? 0.7 : 0.3) * w2.Go(x)) * (1.0 + 0.2 * Math.Sin(t * 1.9 + s1) + 0.15 * Math.Sin(t * 3.7 + s2));
            }
            Level(wash, roar ? 0.75 : 0.5);
            for (int i = 0; i < all; i++)
                mix[i] += wash[i];
            if (roar)
            {
                var claps = new double[all];
                for (int k = 0; k < secs * 90; k++)
                {
                    int at = rnd.Next(all - 700);
                    double a = R(0.2, 1.0), f = R(900, 2400);
                    Ring c = default;
                    c.Tune(f, 700);
                    for (int i = 0; i < 600; i++)
                        claps[at + i] += a * c.Go((rnd.NextDouble() - 0.5) * Math.Exp(-i / 90.0));
                }
                Level(claps, 0.3);
                for (int k = 0; k < (int)(secs / 1.6); k++)   // a whistle, up and down
                {
                    int at = rnd.Next(all - Rate), len = (int)(R(0.35, 0.8) * Rate);
                    double f = R(1900, 2700), p = 0.0, a = R(0.12, 0.25);
                    for (int i = 0; i < len; i++)
                    {
                        double u = (double)i / len;
                        p += f * (1.0 + 0.25 * Math.Sin(u * Math.PI)) / Rate;
                        claps[at + i] += a * Math.Sin(2.0 * Math.PI * p) * Math.Sin(Math.PI * u);
                    }
                }
                for (int i = 0; i < all; i++)
                    mix[i] += claps[i];
            }
            var o = new double[n];
            for (int i = 0; i < n; i++)
            {
                double u = i < lap ? (double)i / lap : 1.0;
                o[i] = i < lap ? mix[i] * Math.Sqrt(u) + mix[n + i] * Math.Sqrt(1.0 - u) : mix[i];
            }
            Level(o, Rms);
            var f32 = new float[n];
            for (int i = 0; i < n; i++)   // (the rare peak bends instead of clipping)
                f32[i] = (float)(Peak * Math.Tanh(o[i] / Peak));
            return f32;
        }

        /// <summary>Scaled to this loudness.</summary>
        static void Level(double[] x, double rms)
        {
            double s = 0.0, mean = 0.0;
            foreach (double v in x) mean += v / x.Length;
            for (int i = 0; i < x.Length; i++)
            {
                x[i] -= mean;
                s += x[i] * x[i];
            }
            double k = rms / Math.Sqrt(Math.Max(s / x.Length, 1e-18));
            for (int i = 0; i < x.Length; i++)
                x[i] *= k;
        }
    }

    /// <summary>
    /// How worked up one stand is, 0 (chatting) .. 1 (on its feet): from the karts near it, the start and each finish. It jumps up
    /// fast and settles slowly, so a pack going by is one swell.
    /// </summary>
    public sealed class CrowdMood
    {
        /// <summary>How long the start and a finish carry it (s), and how near a kart counts (m).</summary>
        public const double StartT = 5.0, FinishT = 4.0, Near = 38.0;
        public double Level { get; private set; }
        double _finish;

        /// <summary>One frame. t: the race clock (0 before the green); near: each kart's distance to the stand; finished: karts that
        /// came home since the last frame.</summary>
        public void Step(double dt, double t, System.Collections.Generic.IReadOnlyList<double> near, int finished)
        {
            if (finished > 0)
                _finish = FinishT;
            _finish = Math.Max(0.0, _finish - dt);
            double karts = 0.0;
            foreach (double d in near)
            {
                double k = Math.Clamp(1.0 - d / Near, 0.0, 1.0);
                karts += k * k * (3.0 - 2.0 * k);
            }
            double want = 0.0;
            if (t > 0.0)   // (hushed on the grid)
            {
                want = 1.0 - Math.Exp(-karts * 0.6);
                want = Math.Max(want, 1.0 - t / StartT);
                want = Math.Max(want, _finish / FinishT);
            }
            Level += (want - Level) * (1.0 - Math.Exp(-dt * (want > Level ? 3.5 : 0.7)));
        }

        /// <summary>The two loops' gains at this mood: the murmur never quite goes, the roar comes up over it.</summary>
        public static (double Murmur, double Roar) Gains(double level) => (0.3 - 0.1 * level, 0.8 * Math.Pow(level, 1.5));
    }
}
