using System;
using System.Collections.Generic;
using SmuckoDome.Core.Rng;

namespace SmuckoDome.Core.Deadline
{
    /// <summary>
    /// Card P4-DL-08: games/deadline/stings.gd (13-108), the synthesized cues as 16-bit mono samples at <see cref="Rate"/>
    /// (the engine wraps them in an AudioClip and caches them). The mix buffer is float32 (PackedFloat32Array: store each
    /// sum as float), the math double; "click" and "whirr" draw the global randf() per sample from `g`. Unknown names:
    /// one second of silence. Golden: deadline_stings/sounds (tools/port_export/deadline_stings.gd); gate:
    /// DeadlineStingsTests.
    /// </summary>
    public static class Stings
    {
        /// <summary>stings.gd:7</summary>
        public const int Rate = 22050;

        /// <summary>stings.gd:13-80 get_sound (no cache here).</summary>
        public static short[] GetSound(string name, GodotGlobalRandom g)
        {
            var notes = new List<(double F, double T0, double Len, double Amp, string Wave)>();
            double total = 1.0;
            switch (name)
            {
                case "round_start":
                    total = 3.6;
                    notes.AddRange(new[] { (73.4, 0.0, 3.4, 0.35, "organ"), (110.0, 0.0, 3.4, 0.18, "organ"),
                        (146.8, 0.15, 0.7, 0.3, "bell"), (174.6, 0.85, 0.7, 0.3, "bell"), (220.0, 1.55, 0.7, 0.3, "bell"),
                        (207.7, 2.25, 1.3, 0.32, "bell"), (587.3, 2.25, 1.3, 0.08, "bell") });
                    break;
                case "round_end":
                    total = 3.2;
                    notes.AddRange(new[] { (293.7, 0.0, 0.5, 0.28, "bell"), (277.2, 0.45, 0.5, 0.28, "bell"), (261.6, 0.9, 0.5, 0.28, "bell"),
                        (220.0, 1.35, 1.8, 0.3, "bell"), (146.8, 1.35, 1.8, 0.25, "organ"), (110.0, 1.35, 1.8, 0.22, "organ") });
                    break;
                case "hit":
                    total = 0.06;
                    notes.Add((2300.0, 0.0, 0.05, 0.35, "click"));
                    break;
                case "kill":
                    total = 0.12;
                    notes.AddRange(new[] { (1500.0, 0.0, 0.06, 0.32, "click"), (2100.0, 0.04, 0.07, 0.3, "click") });
                    break;
                case "head":
                    total = 0.25;
                    notes.AddRange(new[] { (2600.0, 0.0, 0.22, 0.3, "bell"), (1300.0, 0.0, 0.05, 0.3, "click") });
                    break;
                case "headhit":
                    total = 0.18;
                    notes.AddRange(new[] { (3400.0, 0.0, 0.16, 0.26, "bell"), (1900.0, 0.0, 0.04, 0.3, "click") });
                    break;
                case "box":
                {
                    total = 4.0;
                    double[] tune = { 659.3, 784.0, 880.0, 784.0, 659.3, 587.3, 659.3, 523.3, 587.3, 659.3, 784.0, 659.3, 587.3, 523.3, 587.3, 659.3 };
                    for (int k = 0; k < tune.Length; k++)
                        notes.Add((tune[k] * 2.0, k * 0.24, 0.5, 0.18, "bell"));
                    break;
                }
                case "copier":
                    total = 4.8;
                    notes.Add((0.0, 0.0, 4.8, 0.22, "whirr"));
                    for (int k = 0; k < 10; k++)
                        notes.Add((900.0, 0.6 + k * 0.4, 0.04, 0.18, "click"));
                    break;
                case "copier_done":
                    total = 1.8;
                    notes.AddRange(new[] { (1046.5, 0.0, 1.2, 0.3, "bell"), (523.3, 0.1, 1.6, 0.16, "organ"), (659.3, 0.1, 1.6, 0.14, "organ"),
                        (784.0, 0.1, 1.6, 0.14, "organ"), (1568.0, 0.25, 1.2, 0.12, "bell") });
                    break;
            }
            int n = (int)(total * Rate);
            var buf = new float[n];
            foreach (var nt in notes)
                Add(buf, nt.F, nt.T0, nt.Len, nt.Amp, nt.Wave, g);
            double peak = 0.0;
            for (int i = 0; i < n; i++)
                peak = Math.Max(peak, Math.Abs((double)buf[i]));
            double gain = peak > 0.9 ? 0.9 / peak : 1.0;
            var outp = new short[n];
            for (int i = 0; i < n; i++)
                outp[i] = (short)Math.Clamp((int)(buf[i] * gain * 32767.0), -32768, 32767);
            return outp;
        }

        /// <summary>stings.gd:83-108 _add.</summary>
        static void Add(float[] buf, double f, double t0, double len, double amp, string wave, GodotGlobalRandom g)
        {
            const double Tau = Math.PI * 2.0;
            int i0 = (int)(t0 * Rate);
            int cnt = (int)(len * Rate);
            double ph = 0.0;
            for (int k = 0; k < cnt; k++)
            {
                int i = i0 + k;
                if (i >= buf.Length)
                    break;
                double t = (double)k / Rate;
                double env = Math.Min(1.0, t / 0.008);
                double s = 0.0;
                switch (wave)
                {
                    case "bell":
                        env *= Math.Exp(-t * 3.2);
                        s = Math.Sin(Tau * f * t) + 0.35 * Math.Sin(Tau * f * 2.76 * t) * Math.Exp(-t * 6.0);
                        break;
                    case "organ":
                        env *= Math.Min(1.0, (len - t) / 0.4);
                        s = Math.Sin(Tau * f * t) + 0.5 * Math.Sin(Tau * f * 2.0 * t) + 0.25 * Math.Sin(Tau * f * 3.0 * t);
                        break;
                    case "click":
                        env *= Math.Exp(-t * 90.0);
                        s = Math.Sin(Tau * f * t) + 0.3 * ((double)g.Randf() * 2.0 - 1.0);
                        break;
                    case "whirr":
                    {
                        env *= Math.Min(1.0, t / 0.6) * Math.Min(1.0, (len - t) / 0.3);
                        double fw = 70.0 + 60.0 * Math.Min(1.0, t / 1.2);
                        ph += Tau * fw / Rate;
                        s = Math.Sin(ph) + 0.6 * Math.Sin(ph * 2.0) + 0.15 * ((double)g.Randf() * 2.0 - 1.0) * (0.6 + 0.4 * Math.Sin(t * 30.0));
                        break;
                    }
                }
                buf[i] = (float)(buf[i] + s * env * amp);
            }
        }
    }
}
