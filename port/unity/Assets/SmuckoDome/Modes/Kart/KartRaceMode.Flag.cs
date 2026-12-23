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
            Blind(!Curtain.Pulling && View is { Ready: false });
        }

        /// <summary>Behind the shut flag nobody sees the half-built track, and drawing it costs a small PC more than building it does: the camera looks at
        /// nothing till it's ready (then a few pictures of all of it, still behind the flag: the first are slow) or the flag goes. What it looked
        /// at is remembered once, for whoever hangs the flag last.</summary>
        void Blind(bool on)
        {
            if (on)
            {
                if (_blindCam == null)
                {
                    if (UnityEngine.Camera.main is not { } cam)
                        return;
                    (_blindCam, _blindMask) = (cam, cam.cullingMask);
                }
                _blindBy = this;
                _blindCam.cullingMask = 0;
            }
            else if (_blindBy == this)
            {
                if (_blindCam != null)
                    _blindCam.cullingMask = _blindMask;
                _blindCam = null;
                _blindBy = null;
            }
        }
        static UnityEngine.Camera? _blindCam;
        static int _blindMask;
        static KartRaceMode? _blindBy;
    }
}
