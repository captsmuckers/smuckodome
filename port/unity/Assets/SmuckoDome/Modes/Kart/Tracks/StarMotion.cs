using System;
using SmuckoDome.Core.Kart;
using Vec2 = System.Numerics.Vector2;

namespace SmuckoDome.Modes.Kart.Tracks
{
    /// <summary>
    /// Where Star Station's moving things are at race time t (port-only): pure functions of the clock, like <see cref="ManorMotion"/>. While a
    /// hazard is active each is exactly on its shape, down at the deck; before and after it comes from and goes to somewhere no kart is.
    /// </summary>
    public static class StarMotion
    {
        /// <summary>The breach, 0..1: up through its alarm, full while it's on, gone 1.5 s after.</summary>
        public static double Breach(KartHazard? e, double t) => e == null ? 0.0 : ManorMotion.Out(e, t, e.Warn, 1.5);

        /// <summary>The landing ship: out = how far out through the hangar's open side (0 = over its spot), y = metres off the deck.</summary>
        public static void Lander(KartHazard h, double t, out double away, out double y)
        {
            const double High = 11.0;
            double c = KaboomMotion.Into(h, t), idle = h.Period - h.Warn - h.On;
            away = 1.0;
            y = High;
            if (c < 0.0)
            {   // (it's on its way in for its first landing)
                away = ManorMotion.Smooth(0.0, 1.1, h.Phase - t);
                return;
            }
            if (c < h.Warn)
            {
                away = 0.0;
                y = High * (1.0 - ManorMotion.Smooth(0.1, h.Warn, c));
                return;
            }
            double a = c - h.Warn - h.On;
            if (a <= 0.0)
            {
                away = 0.0;
                y = 0.0;
                return;
            }
            y = High * ManorMotion.Smooth(0.0, 1.3, a);
            away = ManorMotion.Smooth(1.0, 2.2, a) - ManorMotion.Smooth(idle - 1.2, idle, a);
        }

        /// <summary>How long before it's on the deck the tram comes down its rail, and after it goes up again (s).</summary>
        public const double TramRamp = 1.7;

        /// <summary>The tram: how many degrees round the ring from its start (on its hazard's own way while active, the same speed before and after), how
        /// high it hangs over the deck. False when it's up in its hatch.</summary>
        public static bool Tram(KartHazard h, double t, out double round, out double lift)
        {
            double c = KaboomMotion.Into(h, t), w = c - h.Warn;
            round = 0.0;
            lift = 0.0;
            if (c < 0.0 || w < -TramRamp || w > h.On + TramRamp)
                return false;
            round = h.Turn * w / h.On;
            if (w < 0.0)
                lift = 9.0 * ManorMotion.Smooth(0.12, TramRamp, -w);
            else if (w > h.On)
                lift = 9.0 * ManorMotion.Smooth(0.12, TramRamp, w - h.On);
            return true;
        }

        /// <summary>A meteor's height over its spot: 0 for its whole active time, falling in the last `fall` s of the warning; there: how much of it is
        /// left (it burns away after).</summary>
        public static double Falling(KartHazard h, double t, double high, double fall, out double there)
        {
            double c = KaboomMotion.Into(h, t);
            there = 0.0;
            if (c < 0.0 || c < h.Warn - fall)
                return high;
            there = 1.0;
            if (c < h.Warn)
                return high * (h.Warn - c) / fall;
            there = 1.0 - ManorMotion.Smooth(0.0, 0.7, c - h.Warn - h.On);
            return 0.0;
        }

        /// <summary>The plant's head: metres along its way from where it rests (0) to where its hazard is; it draws back before it strikes.</summary>
        public static double Bite(KartHazard h, double t)
        {
            double len = Vec2.Distance(h.A, h.B);
            var (s, u) = h.At(t);
            if (s == KartHazardState.Active)
                return Vec2.Distance(h.A, h.Pos(t));
            return s == KartHazardState.Warn ? -1.6 * ManorMotion.Smooth(0.0, 0.55, u) * (1.0 - ManorMotion.Smooth(0.93, 1.0, u)) + 0.0 * len : 0.0;
        }

        /// <summary>The specimen: 0 in its vent, 1 on its spot (its whole active time).</summary>
        public static double Specimen(KartHazard h, double t) => ManorMotion.Out(h, t, 0.32, 0.55);
    }
}
