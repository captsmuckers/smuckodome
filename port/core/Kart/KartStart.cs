namespace SmuckoDome.Core.Kart
{
    /// <summary>What the start lights show.</summary>
    public enum KartLight { Off, Red, Yellow, Green }

    /// <summary>
    /// The start lights (2026-12-21; they took the place of the 3 / 2 / 1 / GO! texts): dark, red, yellow, then green as the
    /// server lets the karts go. A pure function of the grid's clock (<see cref="KartRace.GridT"/>: seconds to green), so
    /// every screen shows the same light. The start boost's rules haven't changed and line up with the colours: gas pressed
    /// before the red floods the engine (<see cref="KartRace.Flood"/>), on red it does nothing, pressed on yellow
    /// (up to 0.15 s before it, and not in its last 0.15 s) it's a rocket start (<see cref="KartRace.Rocket"/>).
    /// </summary>
    public static class KartStart
    {
        /// <summary>Seconds before green that the red and the yellow come on.</summary>
        public const double RedAt = 2.0, YellowAt = 1.0;

        /// <summary>The light with `toGreen` seconds to go (0 or less: green).</summary>
        public static KartLight At(double toGreen)
            => toGreen <= 0.0 ? KartLight.Green : toGreen <= YellowAt ? KartLight.Yellow : toGreen <= RedAt ? KartLight.Red : KartLight.Off;

        /// <summary>The sound as the lights go from one to the next ("" = none: nothing changed, or this screen joined in the
        /// middle): two matching beeps, then the go.</summary>
        public static string Sound(KartLight was, KartLight now)
            => now == was + 1 ? now == KartLight.Green ? "kart_go" : "kart_beep" : "";
    }

    /// <summary>
    /// A screen's own estimate of the seconds to green, run on between the server's messages. It follows a message by easing
    /// in, so the network's jitter doesn't show, and once the light is green it stays green until the server starts another
    /// grid (a message from just before the green may well arrive after it).
    /// </summary>
    public sealed class KartStartClock
    {
        /// <summary>Off by more than this it jumps; under it, it eases in (a share per message).</summary>
        const double Snap = 0.25, Ease = 0.3;
        /// <summary>A message this far from green, seen after green, is a new grid.</summary>
        const double Again = 0.75;

        /// <summary>Seconds to green (0 = green); null until the server has said.</summary>
        public double? ToGreen { get; private set; }

        public KartLight Light => ToGreen is double t ? KartStart.At(t) : KartLight.Off;

        /// <summary>The server's clock as it is now by our reckoning (its message, less the way here).</summary>
        public void Hear(double toGreen)
        {
            toGreen = System.Math.Max(0.0, toGreen);
            if (!(ToGreen is double t))
                ToGreen = toGreen;
            else if (t <= 0.0)
            {
                if (toGreen > Again)
                    ToGreen = toGreen;
            }
            else if (toGreen <= 0.0 || System.Math.Abs(toGreen - t) > Snap)
                ToGreen = toGreen;
            else
                ToGreen = t + (toGreen - t) * Ease;
        }

        /// <summary>The server's own (exact).</summary>
        public void Set(double toGreen) => ToGreen = System.Math.Max(0.0, toGreen);

        public void Run(double dt)
        {
            if (ToGreen is double t && t > 0.0)
                ToGreen = System.Math.Max(0.0, t - dt);
        }
    }
}
