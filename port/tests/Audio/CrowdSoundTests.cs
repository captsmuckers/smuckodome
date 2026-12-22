// The speedway's crowd, made in code (core/Audio/CrowdSound.cs). Nobody can listen to it in a test, so: loud enough and never
// clipping, no seam where it loops, its energy where voices are, uneven like people and not steady like a hiss.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Audio;

namespace SmuckoDome.Core.Tests.Audio
{
    public class CrowdSoundTests
    {
        static readonly float[] Murmur = CrowdSound.Murmur(), Roar = CrowdSound.Roar();

        /// <summary>Energy between two frequencies, averaged over windows of 2048 (a plain DFT, every fourth bin).</summary>
        static double Band(float[] x, double lo, double hi)
        {
            const int N = 2048;
            double sum = 0.0;
            for (int w = 0; w < 24; w++)
            {
                int at = (int)((long)w * (x.Length - N) / 24);
                for (int k = (int)(lo * N / CrowdSound.Rate); k < hi * N / CrowdSound.Rate; k += 4)
                {
                    double re = 0, im = 0;
                    for (int i = 0; i < N; i++)
                    {
                        double h = x[at + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N)), a = 2 * Math.PI * k * i / N;
                        re += h * Math.Cos(a);
                        im -= h * Math.Sin(a);
                    }
                    sum += re * re + im * im;
                }
            }
            return sum;
        }

        [Test]
        public void LoudEnoughNoClippingNoSeam()
        {
            foreach (var x in new[] { Murmur, Roar })
            {
                double s = 0, peak = 0, step = 0;
                for (int i = 0; i < x.Length; i++)
                {
                    Assert.IsFalse(float.IsNaN(x[i]));
                    s += x[i] * x[i];
                    peak = Math.Max(peak, Math.Abs(x[i]));
                    if (i > 0) step = Math.Max(step, Math.Abs(x[i] - x[i - 1]));
                }
                Assert.AreEqual(CrowdSound.Rms, Math.Sqrt(s / x.Length), 0.01);
                Assert.Less(peak, CrowdSound.Peak);
                Assert.LessOrEqual(Math.Abs(x[0] - x[x.Length - 1]), step, "the loop's join is no bigger a step than any other");
            }
        }

        [Test]
        public void ItsEnergyIsWhereVoicesAre()
        {
            foreach (var (name, x) in new[] { ("murmur", Murmur), ("roar", Roar) })
            {
                double rumble = Band(x, 0, 90), voice = Band(x, 90, 3000), hiss = Band(x, 3000, 10000), all = rumble + voice + hiss;
                TestContext.Progress.WriteLine($"{name}: under 90 Hz {rumble / all:P1}, voices {voice / all:P1}, over 3 kHz {hiss / all:P1}");
                Assert.Greater(voice / all, 0.85, name);
                Assert.Less(hiss / all, 0.12, name + ": a hiss");
            }
            double Bright(float[] x) => Band(x, 700, 3000) / Band(x, 90, 700);
            Assert.Greater(Bright(Roar), 1.5 * Bright(Murmur), "shouting is brighter than chatting");
        }

        /// <summary>Loudness over 50 ms steps moves about like a crowd's: steady noise would hardly change.</summary>
        [Test]
        public void ItBreathesLikePeople()
        {
            int w = CrowdSound.Rate / 20;
            foreach (var x in new[] { Murmur, Roar })
            {
                var db = new List<double>();
                for (int at = 0; at + w <= x.Length; at += w)
                {
                    double s = 0;
                    for (int i = 0; i < w; i++) s += x[at + i] * x[at + i];
                    db.Add(10 * Math.Log10(s / w));
                }
                double mean = 0, dev = 0;
                foreach (double d in db) mean += d / db.Count;
                foreach (double d in db) dev += (d - mean) * (d - mean) / db.Count;
                TestContext.Progress.WriteLine($"loudness varies by {Math.Sqrt(dev):0.00} dB");
                Assert.That(Math.Sqrt(dev), Is.InRange(0.7, 4.0));
            }
        }

        [Test]
        public void TheStandSwellsAndSettles()
        {
            var m = new CrowdMood();
            var none = new List<double>();
            void Run(double secs, double t, List<double> near, int fin = 0)
            {
                for (int i = 0; i < secs * 60; i++) m.Step(1 / 60.0, t, near, i == 0 ? fin : 0);
            }
            var pack = new List<double> { 10, 12, 15, 18, 22, 90, 120 };
            Run(3, 0.0, pack);
            Assert.AreEqual(0.0, m.Level, 1e-9, "hushed on the grid");
            m.Step(1 / 60.0, 0.02, none, 0);
            Run(0.8, 0.3, none);
            Assert.Greater(m.Level, 0.7, "the start");
            Run(12, 30, none);
            Assert.Less(m.Level, 0.02, "settled");
            Run(1.5, 45, new List<double> { 14 });
            double one = m.Level;
            Run(12, 60, none);
            Run(1.5, 75, pack);
            Assert.Greater(m.Level, one + 0.2, "a pack is louder than one kart");
            Run(12, 90, none);
            Run(1.0, 100, none, 1);
            Assert.Greater(m.Level, 0.6, "somebody's home");
            var (mu, ro) = CrowdMood.Gains(1.0);
            Assert.That(mu, Is.GreaterThan(0.05));
            Assert.That(ro, Is.LessThan(1.0));
        }
    }
}
