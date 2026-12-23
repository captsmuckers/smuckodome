using SmuckoDome.Game.World;
using SmuckoDome.Modes.Kart.Tracks;
using UnityEngine;
using UnityEngine.UIElements;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>The chequered flag over every screen while its track is being built (<see cref="KartFlag"/>, <see cref="KartCurtain"/>):
    /// the host's, a player's, a spectator's, a late joiner's. Each screen has its own; nobody waits for it.</summary>
    public sealed partial class KartRaceMode
    {
        public readonly KartCurtain Curtain = new KartCurtain();
        KartFlag? _flag;

        /// <summary>What lies over the picture and the race's own signs now (null: nothing).</summary>
        public override VisualElement? Cover => _flag;

        /// <summary>The track is known: the flag hangs from the first picture of it.</summary>
        void HangFlag()
        {
            if (!Build.Draws || Game.Roster.Dedicated || TrackView.AtOnce || View == null)
                return;
            var (field, trim) = View.Colors;
            _flag = new KartFlag(TrackId, field, trim);
        }

        /// <summary>Every drawn frame.</summary>
        void FlagFrame()
        {
            if (_flag == null)
                return;
            float dt = Time.unscaledDeltaTime;
            Curtain.Step(dt, View is { Settled: true }, Start.ToGreen, HazClockRuns);
            _flag.Set(Curtain.Open, Curtain.Pulling, dt);
            if (Curtain.Gone)
                _flag = null;
        }
    }
}
