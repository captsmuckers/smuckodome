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
            if (Game.IsServer && !HostFrames)
                return;
            if (Cl != null)
                EnsureView()?.Process(dt);
            if (Lab == "sentai_net")
                NetClientFrame(dt);   // (labs.gd process: sentai_net_client)
        }

        void HostViewTick(double dt)
        {
            if (!Game.Roster.Dedicated && !HostFrames && Cl != null)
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

        /// <summary>Section 7 item #2: ui.gd's texts as rimmed HUD labels: the STREET / GIANT / FINAL row (the current one
        /// white, the others half), CITY DOWN n% / target, each kaiju's share and GROW, the call-out card (40, its colour),
        /// the caption (72) and its sub line (26).</summary>
        public override System.Collections.Generic.IReadOnlyList<SmuckoDome.Game.UI.ModeHudPanel> HudPanels()
        {
            var o = new System.Collections.Generic.List<SmuckoDome.Game.UI.ModeHudPanel>();
            for (int i = 0; i < 3; i++)
            {
                int ii = i;
                o.Add(SmuckoDome.Game.UI.HudText.Line("sen.phase" + i, SmuckoDome.Game.UI.HudText.TopMid(-120 + i * 120, 86, 120, 24), () => View?.Ui.PhaseText(ii) ?? "", 18,
                    () => View != null && ii + 1 == View.Ui.Phase ? Color.white : new Color(1, 1, 1, 0.5f), TextAnchor.UpperCenter));
            }
            o.Add(SmuckoDome.Game.UI.HudText.Line("sen.city", SmuckoDome.Game.UI.HudText.TopMid(0, 112, 420, 26), () => View?.Ui.CityLine() ?? "", 20, null, TextAnchor.UpperCenter));
            o.Add(SmuckoDome.Game.UI.HudText.Line("sen.kaiju", SmuckoDome.Game.UI.HudText.TopMid(0, 140, 420, 120), () => View?.Ui.KaijuLines() ?? "", 18, null, TextAnchor.UpperCenter));
            o.Add(SmuckoDome.Game.UI.HudText.Line("sen.card", new SmuckoDome.Game.UI.HudAnchor(0, 0.7f, 1, 0.7f, 0, 0, 0, 60), () => View?.Ui.Card?.Text ?? "", 40,
                () => View?.Ui.Card is { } c ? new Color(c.C.R, c.C.G, c.C.B, 0.9f) : Color.white, TextAnchor.MiddleCenter));
            o.Add(SmuckoDome.Game.UI.HudText.Line("sen.cap", new SmuckoDome.Game.UI.HudAnchor(0, 0.25f, 1, 0.25f, 0, 0, 0, 90), () => View?.Ui.Cap?.Text ?? "", 72,
                () => View?.Ui.Cap is { } c ? new Color(c.C.R, c.C.G, c.C.B, 1f) : Color.white, TextAnchor.MiddleCenter));
            o.Add(SmuckoDome.Game.UI.HudText.Line("sen.sub", new SmuckoDome.Game.UI.HudAnchor(0, 0.25f, 1, 0.25f, 0, 80, 0, 120), () => View?.Ui.Cap?.Sub ?? "", 26,
                () => View?.Ui.Cap is { } c ? new Color(c.C.R, c.C.G, c.C.B, 1f) : Color.white, TextAnchor.MiddleCenter));
            return o;
        }
    }
}
