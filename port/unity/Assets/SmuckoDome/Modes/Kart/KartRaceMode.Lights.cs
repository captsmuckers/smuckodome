using SmuckoDome.Core.Kart;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Audio;
using SmuckoDome.Net;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// The start lights on every screen (2026-12-21, instead of the 3 / 2 / 1 / GO! texts): Core's <see cref="KartStart"/> says
    /// which light at what time, the clock's messages (KartRaceMode.Clock.cs) carry the seconds to green to everyone watching,
    /// and each peer turns its own gate's lamps (TrackView.Start.cs) and plays their sounds at that moment, so what a driver
    /// sees, hears and the server's release are one clock. After the start they stay green: whoever joins later sees that
    /// the race is on.
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>The grid's length (kart_race.gd: 3.5 s): dark for 1.5 s, then the red.</summary>
        public const double GridSecs = 3.5;

        /// <summary>This peer's clock to green (the server's own is exact).</summary>
        public readonly KartStartClock Start = new KartStartClock();
        /// <summary>The light this peer shows now.</summary>
        public KartLight Light => Start.Light;
        KartLight? _lit;

        /// <summary>Kart has its lights: the pre-match says no GO! over them.</summary>
        public override bool StartsItself => true;

        /// <summary>Server: seconds to green (0: the race is on, or over).</summary>
        double ToGreen()
        {
            var R = Race!;
            return R.State == "intro" ? GridSecs : R.State == "grid" ? System.Math.Max(R.GridT, 1e-6) : 0.0;
        }

        /// <summary>Every drawn frame: the lamps, and a sound as they change.</summary>
        void LightsFrame()
        {
            var l = Light;
            View?.ShowLight(l);
            if (_lit is KartLight was && was != l && KartStart.Sound(was, l) is string ev && ev != "")
                AudioSystem.Ui(ev, l == KartLight.Green ? 0.9 : 0.8);
            if (Start.ToGreen != null)
                _lit = l;
        }

        KartClockMsg ClockMsg() => new KartClockMsg { T = (float)HazClock, Run = HazClockRuns, Green = (float)ToGreen(), Home = (byte)Home, Left = (float)LeftHome };

        /// <summary>Server: someone just came in: where the race is, at once.</summary>
        void SendClockTo(int pid) => Game.Net.ToPeer(pid, ClockMsg(), Delivery.Reliable);
    }
}
