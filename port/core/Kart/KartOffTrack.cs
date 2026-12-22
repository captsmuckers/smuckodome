using System;
using System.Numerics;

namespace SmuckoDome.Core.Kart
{
    /// <summary>
    /// The off-track rescue (port-only, 2026-12-21: "keep the karts on the main track so they don't just cheat by driving
    /// across the map"). Scenery has no colliders; instead a kart that leaves the course is put back on the road, the
    /// way a racing game's rescue does.
    /// <para>The rule: a kart's off-track distance is how far it is past the road's edge, measured to the main road
    /// between the checkpoint behind it (and up to <see cref="OffBack"/> m before that, for the starting grid and a kart
    /// knocked back over a gate) and the next checkpoint: so the road on the far side of the infield never counts. A
    /// shortcut of this stretch of the lap is road too (its own width; the park's pond jump is one), and so are the pads
    /// and ramps (they sit on the road). Past <see cref="OffSoft"/> m for <see cref="OffSoftT"/> s (the timer drains as
    /// fast while back inside the margin, so dipping in and out doesn't reset it), or past <see cref="OffHard"/> m for
    /// <see cref="OffHardT"/> s, the kart is rescued: back to the last main-road waypoint behind where it crossed the
    /// soft margin (<see cref="RescueS"/>), so a cut never gains ground. The checkpoint gates need nothing more: a gate
    /// is W/2 + 6 m round its waypoint, so a kart taking it is at most 6 m off the road and has spent under
    /// <see cref="OffSoftT"/> s past the margin.</para>
    /// <para>No collider and no random draw changes: it's a rule on positions, and the engine does the moving
    /// (Unity's KartRaceMode.Respawn with <see cref="BehindWp"/>).</para>
    /// </summary>
    public partial class KartRace
    {
        /// <summary>Metres past the road edge: the soft margin (and how long past it), the hard limit (and how long).</summary>
        public const double OffSoft = 4.0, OffSoftT = 1.5, OffHard = 15.0, OffHardT = 0.3;
        /// <summary>The road behind the last checkpoint that still counts (the grid is at most ~23 m behind the line).</summary>
        public const double OffBack = 30.0;
        /// <summary>How long a rescued kart shows it (the dash's OFF TRACK, <see cref="KartMe.Off"/>).</summary>
        public const double RescueCueT = 1.6;

        /// <summary>The kart's off-track distance here: metres past the edge of the road it should be on (negative = on
        /// the road). The main road of the window between the checkpoint behind (extended <see cref="OffBack"/> m back)
        /// and the next one; or a shortcut that leaves or rejoins inside that window, by its own width.</summary>
        public double OffDist(KartRacer r, Vector2 pos)
        {
            var wp = T.Wp;
            var cum = T.Cum;
            int n = wp.Count;
            int a = T.Cps[r.LastCp];
            int b = T.Cps[r.NextCp];
            // back from the last checkpoint, OffBack metres of road
            int s = a;
            double back = 0.0;
            for (int g = 0; g < n && back < OffBack; g++)
            {
                s = (s - 1 + n) % n;
                back += cum[s + 1] - cum[s];
                if (s == b)
                    break;
            }
            double bd = 1e9;
            int i = s;
            for (int g = 0; g < n && i != b; g++)
            {
                bd = Math.Min(bd, KartTrack.Seg(pos, wp[i], wp[(i + 1) % n]).D);
                i = (i + 1) % n;
            }
            double off = bd - T.W * 0.5;
            foreach (var sc in T.Shortcuts)
            {
                if (!InWindow(sc.From, a, b, n) && !InWindow(sc.To, a, b, n))
                    continue;
                for (int k = 0; k < sc.Pts.Count - 1; k++)
                    off = Math.Min(off, KartTrack.Seg(pos, sc.Pts[k], sc.Pts[k + 1]).D - sc.W * 0.5);
                // (its mouths: from the main road out to its first point, its last point back to the road)
                off = Math.Min(off, KartTrack.Seg(pos, wp[sc.From % n], sc.Pts[0]).D - sc.W * 0.5);
                off = Math.Min(off, KartTrack.Seg(pos, sc.Pts[sc.Pts.Count - 1], wp[sc.To % n]).D - sc.W * 0.5);
            }
            return off;
        }

        /// <summary>Waypoint x in the lap's stretch a..b (going round, both ends included).</summary>
        static bool InWindow(int x, int a, int b, int n)
        {
            x = ((x % n) + n) % n;
            return a <= b ? x >= a && x <= b : x >= a || x <= b;
        }

        /// <summary>One tick of the rule, after <see cref="Progress"/>: the timers, where the kart was last on the course.
        /// True = rescue it now (the timers are cleared; the engine moves it to <see cref="BehindWp"/>(r, <see
        /// cref="RescueS"/>(r)) and calls <see cref="Rescued"/>).</summary>
        /// <para>roof: it's on top of an underground road's roof (<see cref="KartTrack.OnRoof"/>): over the road but not on it,
        /// so past the hard limit.</para>
        public bool OffTrack(KartRacer r, Vector2 pos, double dt, bool roof = false)
        {
            r.RescueT = Math.Max(0.0, r.RescueT - dt);
            if (r.OnCp != r.LastCp || r.OnS < 0.0)
            {
                r.OnCp = r.LastCp;   // (a new stretch: it came through the gate, on the course)
                r.OnS = T.Cum[T.Cps[r.LastCp]];
            }
            double off = OffDist(r, pos);
            if (roof)
                off = Math.Max(off, OffHard + 1.0);
            r.Off = off;
            if (off < OffSoft)
            {
                r.OnS = r.S;
                r.OffT = Math.Max(0.0, r.OffT - dt);
            }
            else
                r.OffT += dt;
            r.HardT = off > OffHard ? r.HardT + dt : 0.0;
            if (r.OffT > OffSoftT || r.HardT > OffHardT)
            {
                r.OffT = 0.0;
                r.HardT = 0.0;
                return true;
            }
            return false;
        }

        /// <summary>How far round the lap to put a rescued kart back: where it last was inside the soft margin (never
        /// ahead of where it is now).</summary>
        public double RescueS(KartRacer r) => r.OnS >= 0.0 && r.OnCp == r.LastCp ? Math.Min(r.S, r.OnS) : r.S;

        /// <summary>kart_race.gd:1250-1259 (_respawn): the last main-road waypoint at or behind lap distance s inside the
        /// checkpoint window (never past the next checkpoint or the line).</summary>
        public int BehindWp(KartRacer r, double s)
        {
            var wp = T.Wp;
            int i = T.Cps[r.LastCp];
            int n = wp.Count;
            int guard = 0;
            while (guard < n)
            {
                int j = (i + 1) % n;
                if (j == T.Cps[r.NextCp] || T.Cum[j] > s || j == 0)
                    break;
                i = j;
                guard += 1;
            }
            return i;
        }

        /// <summary>The engine put the kart back: the cue's clock, the counters.</summary>
        public void Rescued(KartRacer r)
        {
            r.RescueT = RescueCueT;
            r.Rescues += 1;
            r.OffT = 0.0;
            r.HardT = 0.0;
            r.OnS = -1.0;
            Count("offtrack");
        }
    }
}
