using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmuckoDome.Core.Gd;
using SmuckoDome.Modes.Kart;
using UnityEngine;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>
    /// A joiner's race clock against the server's race time as it should see it: what the server's clock said when the newest
    /// message it has heard left, run on since. (Not against the server's clock now: in one process a long frame costs the server time that
    /// no client can know of before the next message says so.)
    /// </summary>
    public sealed class KartClockCheck
    {
        /// <summary>One way through the tests' 120 ms of lag.</summary>
        const double Way = 0.06;

        double _worst, _back, _should;
        int _n;

        /// <summary>Watches it for six seconds; <see cref="Judge"/> afterwards, in the test itself (an assertion in here would leave the test's servers up).</summary>
        public IEnumerator Follow(SessionPeer srv, SessionPeer cl, string name)
        {
            var m = (KartRaceMode)srv.Session.Mode!;
            var c = (KartRaceMode)cl.Session.Mode!;
            srv.Node.MaxFrameTicks = 1;
            var said = new List<(double At, double T)>();
            double now = 0.0, worst = 0.0, worstNow = 0.0, back = 0.0, last = c.HazClock, should = -1.0, until = m.HazClock + 6.0;
            var lost = new List<(double At, double T)>();
            string jumps = "";
            double srvWas = m.HazClock;
            int n = 0, heard = c.Got["clock"];
            float wall = Time.realtimeSinceStartup;
            while (m.HazClock < until && Time.realtimeSinceStartup - wall < 60f)
            {
                yield return null;
                n++;
                double told = should;
                now += Time.deltaTime;
                said.Add((now, m.HazClock));
                if (should >= 0.0)
                    should += Time.deltaTime;
                if (c.Got["clock"] != heard && now > Way * 2.0)
                {
                    heard = c.Got["clock"];
                    int i = said.FindLastIndex(s => s.At <= now - Way);
                    should = said[Math.Max(0, i)].T + Way;
                }
                if (should >= 0.0)
                    worst = Math.Max(worst, Math.Abs(c.HazClock - should));
                worstNow = Math.Max(worstNow, Math.Abs(c.HazClock - m.HazClock));
                // (time the server lost in the last second and a half is time a client must give back once it's told: that's right)
                lost.Add((now, Time.deltaTime - (m.HazClock - srvWas)));
                lost.RemoveAll(x => x.At < now - 1.5);
                double owed = Math.Max(0.0, lost.Sum(x => x.T));
                if (told >= 0.0)
                    back = Math.Max(back, last - c.HazClock - owed);
                if (last - c.HazClock > 0.05)
                    jumps += GdFormat.F(" [frame %d: %.3f back, the server had lost %.3f]", (long)n, last - c.HazClock, owed);
                srvWas = m.HazClock;
                last = c.HazClock;
            }
            Debug.Log(GdFormat.F("PCLAB %s clock: %d frames, worst %.3f s off (%.3f s from the server's own), %.3f s back, %d messages", name, (long)n, worst, worstNow, back, (long)c.Got["clock"]) + jumps);
            (_worst, _back, _should, _n) = (worst, back, should, n);
        }

        public void Judge()
        {
            Assert.Greater(_n, 20);
            Assert.GreaterOrEqual(_should, 0.0, "it heard the clock");
            Assert.Less(_worst, 0.15, "the client's hazard clock");
            Assert.Less(_back, 0.08, "it runs forward");
        }
    }
}
