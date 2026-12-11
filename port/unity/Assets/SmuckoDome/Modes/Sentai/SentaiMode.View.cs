using Vec3 = System.Numerics.Vector3;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using UnityEngine;

namespace SmuckoDome.Modes.Sentai
{
    /// <summary>The mode's half of the view (game.gd:2799-2814 _ensure_view / _process): the view is made on demand on any
    /// peer that draws; a client ticks it every frame, the host with its server tick (Godot's _process at --fixed-fps: the
    /// labs read its counters per tick).</summary>
    public sealed partial class SentaiMode
    {
        public SentaiView? View;

        SentaiView? EnsureView()
        {
            if (View == null && !Game.Roster.Dedicated)
                View = new SentaiView(this);
            return View;
        }

        partial void ViewCaptionImpl(SentaiCapMsg c) => EnsureView()?.Ui.Caption(c.Text, c.Sub, c.Color);
        partial void ViewFxImpl(SentaiFxMsg f) => EnsureView()?.Fx(f.Kind, f.A, f.B, f.Color, f.Size, f.Word);

        /// <summary>A sound this screen played (counted per event: game.gd snd_n; the sound bank is TODO-L2).</summary>
        /// <summary>A sound of the view: the labs' count, then the shared player (3D at a point, else 2D).</summary>
        public void CountSound(string ev, Vec3? at = null, double size = 1.0)
        {
            SndN[ev] = SndN.Get(ev, 0) + 1;
            if (at is Vec3 p)
                SmuckoDome.Game.Audio.AudioSystem.At(ev, p, size);
            else
                SmuckoDome.Game.Audio.AudioSystem.Ui(ev, size);
        }

        public override void ClientFrame(double dt)
        {
            if (Game.IsServer)
                return;
            if (Cl != null)
                EnsureView()?.Process(dt);
            if (Lab == "sentai_net")
                NetClientFrame(dt);   // (labs.gd process: sentai_net_client)
        }

        void HostViewTick(double dt)
        {
            if (!Game.Roster.Dedicated && Cl != null)
                EnsureView()?.Process(dt);
            if (Lab == "sentai_face")
                FaceView(dt);   // (labs.gd process: _face_view)
        }

        void OnGUI()
        {
            if (View != null && !Game.Roster.Dedicated)
                View.Ui.Draw();
        }

        void ViewCleanup() => View?.Cleanup();
    }
}
