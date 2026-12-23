using System;
using SmuckoDome.Core.Net;
using SmuckoDome.Net;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// The hazard clock on every screen (port-only, Mount Kaboom's rework). A track's timed hazards (Core KartHazards.cs)
    /// are pure functions of the race clock, so all a screen needs is that clock: the server tells its whole audience
    /// (drivers, spectators, late joiners) five times a second (<see cref="KartClockMsg"/>; once a second on a track without
    /// hazards, once the start lights are green)
    /// and every peer runs it on smoothly in between. 0 before GO; after the race it runs on for the looks alone (nothing
    /// is hit then), so a results screen doesn't show an eruption frozen in the air.
    /// </summary>
    public sealed partial class KartRaceMode
    {
        /// <summary>The race time this peer draws the hazards at (the server: its own race clock).</summary>
        public double HazClock { get; private set; }
        double _hazWas;
        /// <summary>How far a picture is from the last tick of the race to the next (0..1); 1 when the race isn't ticked (the results: what's drawn
        /// between its last two ticks would go to and fro there).</summary>
        float RaceFrac => Gs.State == "play" ? Gs.TickFrac : 1f;
        /// <summary>The time the track is drawn at. The server's clock only moves at the ticks: its screen draws the hazards on the way there, as it
        /// does the karts (rules and prediction read <see cref="HazClock"/>). Never across a new start.</summary>
        public double HazSeen => !Game.IsServer || HazClock < _hazWas || HazClock - _hazWas > 0.1 ? HazClock : _hazWas + (HazClock - _hazWas) * RaceFrac;
        /// <summary>(tests) the clock is running on this peer.</summary>
        public bool HazClockRuns { get; private set; }
        /// <summary>How many karts have finished, on every peer (the speedway's crowd cheers each one home).</summary>
        public int Home { get; private set; }
        double _clockT;
        /// <summary>Off by more than this the estimate jumps; under it, it eases in (a share per message).</summary>
        const double ClockSnap = 0.25, ClockEase = 0.2;
        /// <summary>A joiner's first ones: a message can only come late, never early, so one that says it's later than I think is right at once.</summary>
        const int ClockFirst = 10;
        int _clockHeard;

        bool TimedTrack => T != null && (T.Hazards.Count > 0 || T.Erupt != null);

        /// <summary>Server, once a tick after the race's own step.</summary>
        void ClockTick(double dt)
        {
            var R = Race!;
            bool was = HazClockRuns;
            _hazWas = HazClock;
            HazClockRuns = R.State != "intro" && R.State != "grid";
            if (!HazClockRuns)
                HazClock = 0.0;
            else if (R.State == "race")
                HazClock = R.RaceT;
            else
                HazClock += dt;
            Start.Set(ToGreen());
            int home = Home;
            Home = R.FinOrder.Count;
            double left = LeftHome;
            LeftHome = LeftNow();
            _clockT -= dt;
            if (_clockT > 0.0 && was == HazClockRuns && home == Home && left < 0.0 == LeftHome < 0.0)
                return;
            _clockT = TimedTrack || !HazClockRuns ? 0.2 : 1.0;
            Game.Net.ToSome(pid => pid != 1, ClockMsg(), Delivery.UnreliableOrdered, ClockStream);
        }

        /// <summary>Its own ordering stream: a late clock never drops another message.</summary>
        const int ClockStream = 1;

        /// <summary>A client: the server's clock when this was sent, plus the way here (half the round trip).</summary>
        void OnClock(KartClockMsg m)
        {
            Bump("clock");
            if (Game.IsServer)
                return;
            double way = Math.Min(0.15, (Game.Net is FishNetFacade f ? f.RoundTrip : 0.0) * 0.5);
            Start.Hear(m.Green - way);
            Home = m.Home;
            LeftHome = m.Left < 0f ? -1.0 : Math.Max(0.0, m.Left - way);
            double want = m.Run ? m.T + way : 0.0;
            bool first = _clockHeard < ClockFirst && want > HazClock;
            _clockHeard = m.Run && HazClockRuns ? _clockHeard + 1 : 0;
            if (!m.Run || !HazClockRuns || first || Math.Abs(want - HazClock) > ClockSnap)
                HazClock = want;
            else
                HazClock += (want - HazClock) * ClockEase;
            HazClockRuns = m.Run;
        }

        /// <summary>Every drawn frame: a client's clock runs on, and the track draws its hazards at it.</summary>
        void ClockFrame(double dt)
        {
            if (!Game.IsServer && HazClockRuns)
                HazClock += dt;
            if (!Game.IsServer)
                Start.Run(dt);
            LightsFrame();
            if (View is { Ready: true })
                View.Move(HazSeen, dt);
        }
    }
}
