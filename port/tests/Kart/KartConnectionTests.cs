// Port-only: core/Kart/KartInputLine.cs between two machines as they really are: pictures of uneven length, at most three ticks in one (FishNet drops the rest), a way that's long, uneven
// and loses things, and a host that stands still for a moment.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmuckoDome.Core.Kart;

namespace SmuckoDome.Core.Tests.Kart
{
    public class KartConnectionTests
    {
        const double T = 1.0 / 60.0;

        sealed class Machine
        {
            public double Next, Was, Left, Fps, Rough;
            public Random Rnd = new Random(1);
            /// <summary>A picture at time t: how many ticks fall into it.</summary>
            public int Frame(double t)
            {
                Left += t - Was;
                Was = t;
                int n = Math.Min(3, (int)Math.Floor(Left / T + 1e-9));
                Left = Left / T >= 4.0 ? 0.0 : Left - n * T;
                Next = t + (1.0 + (Rnd.NextDouble() * 2.0 - 1.0) * Rough) / Fps;
                return n;
            }
        }

        internal sealed class Link
        {
            public readonly KartInputLine Line = new KartInputLine();
            readonly Machine _c, _h;
            readonly Random _rnd;
            readonly double _delay, _jitter, _loss;
            readonly List<(double At, int Seq)> _way = new List<(double, int)>();
            readonly List<KartInputLine.One> _msg = new List<KartInputLine.One>();
            int _seq;
            public double Now;
            /// <summary>For every tick of the host: when, was it a real input, how many wait, how many steps the kart is off after it.</summary>
            public readonly List<(double At, bool Real, int Waiting, int Off)> Ticks = new List<(double, bool, int, int)>();

            public Link(double ms, double jitterMs, double loss, double clientFps, double hostFps, int seed, double rough = 0.25)
            {
                (_delay, _jitter, _loss, _rnd) = (ms / 1000.0, jitterMs / 1000.0, loss, new Random(seed));
                _c = new Machine { Fps = clientFps, Rnd = new Random(seed + 1), Rough = rough };
                _h = new Machine { Fps = hostFps, Rnd = new Random(seed + 2), Next = 0.007, Rough = rough };
            }

            public void Run(double secs, double hostStops = 0.0, double clientStops = 0.0)
            {
                double end = Now + secs;
                _h.Next += hostStops;
                _c.Next += clientStops;
                while (Math.Min(_c.Next, _h.Next) < end)
                {
                    if (_c.Next < _h.Next)
                    {
                        Now = _c.Next;
                        for (int n = _c.Frame(Now); n > 0; n--)
                        {
                            _seq++;
                            if (_rnd.NextDouble() >= _loss)
                                _way.Add((Now + _delay + _rnd.NextDouble() * _jitter, _seq));
                        }
                        continue;
                    }
                    Now = _h.Next;
                    int ticks = _h.Frame(Now);
                    if (ticks > 0)
                    {
                        _way.Sort((a, b) => a.At.CompareTo(b.At));
                        while (_way.Count > 0 && _way[0].At <= Now)
                        {
                            _msg.Clear();
                            for (int i = 0; i <= 2 && _way[0].Seq - i > 0; i++)   // (KartKinMsg: the newest and two again)
                                _msg.Add(new KartInputLine.One { B = 2, Raw = new System.Numerics.Vector2((_way[0].Seq - i) / 100000f, 0f) });
                            Line.Take(_way[0].Seq, _msg);
                            _way.RemoveAt(0);
                        }
                    }
                    for (; ticks > 0; ticks--)
                    {
                        if (Ticks.Count == 0 && Line.Newest == 0)
                            continue;
                        if (Ticks.Count == 0)
                            Line.Follow(KartInputLine.InHand);
                        int g = Line.Guessed, off = Line.LeftOut + Line.WentBack;
                        Line.Next();
                        Ticks.Add((Now, Line.Guessed == g, Line.Waiting, Line.LeftOut + Line.WentBack - off));
                    }
                }
                Now = end;
            }

            public (double Guessed, double Off, double Waiting) PerSecond(double from)
            {
                int n = 0, g = 0, o = 0, w = 0;
                foreach (var x in Ticks)
                    if (x.At >= from) { n++; g += x.Real ? 0 : 1; o += x.Off; w += x.Waiting; }
                return (g * 60.0 / n, o * 60.0 / n, (double)w / n);
            }
        }

        /// <summary>A minute of it, from the third second on: next to nothing is guessed, and the count hardly ever moves. (Until 2026-12-23 9 to 22 of sixty a second were guessed
        /// at 40 pictures a second and on an uneven way, for good; the PC measured 7 to 18.)</summary>
        [Test]
        public void HardlyAnythingIsGuessed([Values("60/60", "40/60", "60/40", "40/40", "144/30", "25/144")] string pictures, [Values("good", "fair", "bad", "none")] string way)
        {
            var (ms, jitter, loss) = way == "good" ? (30.0, 4.0, 0.01) : way == "fair" ? (60.0, 10.0, 0.02) : way == "bad" ? (100.0, 60.0, 0.05) : (0.0, 0.0, 0.0);
            var fps = Array.ConvertAll(pictures.Split('/'), double.Parse);
            double guessed = 0.0, off = 0.0, waiting = 0.0;
            for (int s = 0; s < 6; s++)
            {
                var l = new Link(ms, jitter, loss, fps[0], fps[1], 100 + s * 7);
                l.Run(63.0);
                var r = l.PerSecond(3.0);
                (guessed, off, waiting) = (guessed + r.Guessed / 6, off + r.Off / 6, waiting + r.Waiting / 6);
            }
            TestContext.WriteLine($"{guessed:0.00} guessed a second, {off:0.000} steps off, {waiting:0.0} waiting");
            Assert.Less(guessed, way == "bad" ? 2.0 : 0.6);
            Assert.Less(off, way == "bad" ? 0.2 : 0.05);
            Assert.Less(waiting, 4.0);
        }

        /// <summary>One of the two machines stands still for a moment in the middle of a race: half a second later the driver's own inputs count again, with no more of them
        /// waiting than ever. (The host for 0.25 s: that driver's kart didn't obey any more, for good.)</summary>
        [Test]
        public void SomebodyStandsStill([Values(0.05, 0.1, 0.15, 0.2, 0.25, 0.3, 0.4, 0.6, 1.0)] double secs, [Values(true, false)] bool host, [Values(60.0, 40.0)] double fps)
        {
            int guessed = 0, ticks = 0;
            for (int s = 0; s < 20; s++)
            {
                var l = new Link(30.0, 4.0, 0.01, fps, fps, 100 + s * 7);
                l.Run(8.0);
                double at = l.Now + secs;
                l.Run(5.0, host ? secs : 0.0, host ? 0.0 : secs);
                foreach (var x in l.Ticks)
                    if (x.At > at + 0.5)
                    {
                        Assert.LessOrEqual(x.Waiting, 7, "seed " + s + ", " + (x.At - at).ToString("0.00") + " s later");
                        ticks++;
                        guessed += x.Real ? 0 : 1;
                    }
            }
            TestContext.WriteLine($"{guessed * 60.0 / ticks:0.00} guessed a second");
            Assert.Less(guessed * 60.0 / ticks, 1.0);
        }
    }
}
