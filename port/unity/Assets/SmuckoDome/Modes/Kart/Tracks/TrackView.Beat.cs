using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Modes.Kart.Tracks
{
    public abstract partial class TrackView
    {
        readonly Dictionary<(Transform Who, int N), (float At, float Now)> _beats = new Dictionary<(Transform, int), (float, float)>();

        /// <summary>(tests) off: as it was.</summary>
        public static bool Steady = true;

        /// <summary>
        /// How far along somebody is in a swing whose pace changes (what goes into its sine, in place of now * pace). Sin(now * (1 + 6 * near)) looks right and isn't: three
        /// minutes into a race a change of `near` turns it through hundreds of radians in a third of a second, and whoever it is shakes (2026-12-23, the PC: a
        /// drinker on the beach turned his head in jerks). Here the pace is added up picture by picture. n: which of somebody's swings.
        /// </summary>
        protected float Beat(Transform who, float now, float pace, int n = 0)
        {
            if (!Steady)
                return now * pace;
            // (new, a new race, or out of sight for a while: from wherever it would be)
            float at = _beats.TryGetValue((who, n), out var b) && now >= b.Now && now - b.Now < 0.5f ? b.At + (now - b.Now) * pace : now * pace;
            _beats[(who, n)] = (at, now);
            return at;
        }
    }
}
