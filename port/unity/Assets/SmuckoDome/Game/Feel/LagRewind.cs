using System;
using System.Collections.Generic;
using SmuckoDome.Core.Paintball;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Feel
{
    /// <summary>
    /// S-SHOOT: server-side lag compensation. A person aims at what their screen shows, which is a round trip plus the
    /// remote-body smoothing old by the time the shot reaches the server; the server tests the shot against where the
    /// targets were then. Two shapes, one rule:
    /// <list type="bullet">
    /// <item>bodies (Paintball, Neighbor Siege: players): <see cref="Record"/> every server tick, <see cref="At"/> at
    ///   <c>now - RewindFor(rtt)</c> (guns.gd:46-49 HIST_LEN / INTERP_DELAY / REWIND_MAX, hist_push / hist_at /
    ///   rewind_for; the ring maths is Core <see cref="Guns"/>);</item>
    /// <item>data crowds (Deadline's coworkers: no entities, a 10 Hz packet): Core.Deadline.ZHistory with
    ///   <see cref="ViewLag"/> (one packet period plus the round trip, game.gd:2090-2098 _view_lag).</item>
    /// </list>
    /// The round trip comes from <see cref="RttTracker"/> (or a lab's fixed value).
    /// </summary>
    public sealed class LagRewind
    {
        readonly Dictionary<int, List<HistSample>> _h = new Dictionary<int, List<HistSample>>();
        public int Samples(int id) => _h.TryGetValue(id, out var h) ? h.Count : 0;

        /// <summary>One sample per server tick per body (guns.gd hist_push; HIST_LEN samples kept).</summary>
        public void Record(int id, double now, Vec3 pos, Vec3 up, bool crouch)
        {
            if (!_h.TryGetValue(id, out var h))
                _h[id] = h = new List<HistSample>();
            Guns.HistPush(h, now, pos, up, crouch);
        }

        /// <summary>Where body `id` was at time t (guns.gd hist_at: interpolated; the ends clamp), or null with no history.</summary>
        public HistPose? At(int id, double t) => _h.TryGetValue(id, out var h) ? Guns.HistAt(h, t) : null;

        public void Forget(int id) => _h.Remove(id);
        public void Clear() => _h.Clear();

        /// <summary>guns.gd rewind_for(rtt_ms): seconds to rewind bodies for a shooter (0 with no round trip).</summary>
        public static double RewindFor(double rttMs) => Guns.RewindFor(rttMs);

        /// <summary>game.gd:2090-2098 _view_lag: how old a person's view of a data crowd is (one packet period plus the
        /// round trip), capped under the history's length. The host's own player sees the crowd one packet behind.</summary>
        public static double ViewLag(double rttS, double sendHz, double histT, bool hostLocal)
        {
            if (hostLocal)
                return 1.0 / sendHz;
            return Math.Clamp(1.0 / sendHz + Math.Max(0.0, rttS), 0.0, histT - 0.05);
        }
    }
}
