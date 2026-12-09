using System;
using System.Collections.Generic;
using System.Numerics;
using SmuckoDome.Core.Gd;

namespace SmuckoDome.Core.Feel
{
    /// <summary>profile_lab.gd:327 _trial result (each value snapped as the lab reports it).</summary>
    public sealed record TrialResult
    {
        /// <summary>Steady horizontal speed: mean of the last 18 held ticks (0.3 s), snapped to 0.01.</summary>
        public double Steady { get; init; }
        /// <summary>Seconds from pressing until 95 % of Steady (-1: never), snapped to 0.001.</summary>
        public double T95 { get; init; }
        /// <summary>Seconds from letting go until below 0.25 m/s (-1: never), snapped to 0.001.</summary>
        public double TStop { get; init; }
        /// <summary>Degrees between the body's flat forward and the aim at the end of the held part, snapped to 0.1.</summary>
        public double FaceDeg { get; init; }
    }

    /// <summary>profile_lab.gd:360 _reverse result.</summary>
    public sealed record ReverseResult
    {
        /// <summary>Seconds after the stick reverses until moving -x at 90 % of the old +x speed (-1: never), snapped to 0.001.</summary>
        public double TRev { get; init; }
        /// <summary>Largest tilt seen while reversing (degrees, +90 while knocked), snapped to 0.1.</summary>
        public double Tilt { get; init; }
    }

    /// <summary>
    /// The statistics of the movement-profile lab (scripts/feel/profile_lab.gd:288-360 _hs, _trial, _reverse), engine-free.
    /// The Unity labs (PHASE2 steps 4 and 7) drive the body tick by tick themselves and hand the recorded samples here:
    /// <list type="bullet">
    /// <item>_trial: settle, hold the stick for <see cref="Ticks"/>(on) ticks recording <see cref="Hs"/> after each tick,
    /// take <see cref="FaceDeg"/> of the body's forward, let go for Ticks(off) ticks recording Hs, then <see cref="Trial"/>.</item>
    /// <item>_reverse: hold +x for Ticks(1.2) ticks (top = the last tick's velocity x), then -x for Ticks(1.2) ticks
    /// recording velocity x and <see cref="TiltDeg"/> each tick, then <see cref="Reverse"/>.</item>
    /// </list>
    /// </summary>
    public static class ProfileTrial
    {
        /// <summary>profile_lab.gd:27 DT.</summary>
        public const double Dt = 1.0 / 60.0;

        /// <summary>How many ticks the lab's <c>while t &lt; secs: ... t += DT</c> loops run (profile_lab.gd:306, :324,
        /// :345, :351): the float sum decides, not secs / DT.</summary>
        public static int Ticks(double secs)
        {
            int n = 0;
            double t = 0.0;
            while (t < secs)
            {
                t += Dt;
                n++;
            }
            return n;
        }

        /// <summary>profile_lab.gd:288-289 _hs: horizontal speed (Vector2 length, float).</summary>
        public static double Hs(Vector3 linearVelocity) => new Vector2(linearVelocity.X, linearVelocity.Z).LengthGd();

        /// <summary>profile_lab.gd:313-315: the angle (degrees, unsnapped) between the body's forward
        /// (<c>-global_basis.z</c>, flattened) and the aim.</summary>
        public static double FaceDeg(Vector3 forward, Vector3 aim)
        {
            Vector3 f = forward;
            f.Y = 0f;
            return GdMath.RadToDeg(f.Normalized().AngleTo(aim));
        }

        /// <summary>profile_lab.gd:353: one reversing tick's tilt (degrees): the body's up axis
        /// (<c>global_basis.y</c>) against +Y, plus 90 while knocked.</summary>
        public static double TiltDeg(Vector3 up, bool knocked) =>
            GdMath.RadToDeg(up.AngleTo(GdVec.Up)) + (knocked ? 90.0 : 0.0);

        /// <summary>profile_lab.gd:316-327 _trial statistics. <paramref name="held"/>: Hs after each held tick;
        /// <paramref name="faceDeg"/>: <see cref="FaceDeg"/> after the last held tick; <paramref name="released"/>: Hs
        /// after each tick once let go.</summary>
        public static TrialResult Trial(IReadOnlyList<double> held, double faceDeg, IReadOnlyList<double> released)
        {
            // hs.slice(hs.size() - 18): a negative begin counts from the end (Array.slice), clamped to 0.
            int n = held.Count;
            int begin = n - 18;
            if (begin < 0)
                begin += n;
            begin = Math.Max(0, Math.Min(begin, n));
            double steady = 0.0;
            for (int i = begin; i < n; i++)
                steady += held[i];
            steady /= n - begin;
            double t95 = -1.0;
            for (int i = 0; i < n; i++)
            {
                if (held[i] >= 0.95 * steady)
                {
                    t95 = (i + 1) * Dt;
                    break;
                }
            }
            double tStop = -1.0;
            double t = 0.0;
            foreach (double hs in released)
            {
                t += Dt;
                if (tStop < 0.0 && hs < 0.25)
                    tStop = t;
            }
            return new TrialResult
            {
                Steady = GdMath.Snapped(steady, 0.01),
                T95 = GdMath.Snapped(t95, 0.001),
                TStop = GdMath.Snapped(tStop, 0.001),
                FaceDeg = GdMath.Snapped(faceDeg, 0.1),
            };
        }

        /// <summary>profile_lab.gd:341-360 _reverse statistics. <paramref name="top"/>: velocity x after the last +x
        /// tick; <paramref name="backVx"/> / <paramref name="backTilt"/>: velocity x and <see cref="TiltDeg"/> after
        /// each -x tick.</summary>
        public static ReverseResult Reverse(double top, IReadOnlyList<double> backVx, IReadOnlyList<double> backTilt)
        {
            double t = 0.0;
            double tRev = -1.0;
            double tilt = 0.0;
            for (int i = 0; i < backVx.Count; i++)
            {
                t += Dt;
                tilt = Math.Max(tilt, backTilt[i]);
                if (tRev < 0.0 && backVx[i] <= -0.9 * top)
                    tRev = t;
            }
            return new ReverseResult { TRev = GdMath.Snapped(tRev, 0.001), Tilt = GdMath.Snapped(tilt, 0.1) };
        }
    }
}
