using System;
using SmuckoDome.Game.Audio;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Modes.Kart.Items
{
    /// <summary>The weapons' own loudness. Sixteen karts firing at once added up to more than the speakers' full scale; so each sound near
    /// me takes a little room from the ones right after it, and the whole lot sits some dB under what one gun could be.</summary>
    public static class KartMix
    {
        /// <summary>All of it, against the sounds' own levels (-4.5 dB).</summary>
        public const double Level = 0.6;
        const double Near = 40.0, Fade = 0.28, Room = 0.55;
        static double _sum, _at;

        /// <summary>How loud (AudioSystem's size) a sound of this size at pos may be now.</summary>
        public static double Size(double size, Vec3 pos)
        {
            double now = Time.unscaledTimeAsDouble;
            _sum *= Math.Exp(-Math.Max(0.0, now - _at) / Fade);
            _at = now;
            double k = Level / Math.Sqrt(1.0 + _sum * Room);
            if (AudioSystem.Near(pos, Near))
                _sum += size * size;
            return size * k;
        }

        public static void At(string ev, Vec3 pos, double size = 1.0, double pitch = 1.0) => AudioSystem.At(ev, pos, Size(size, pos), pitch);
    }
}
