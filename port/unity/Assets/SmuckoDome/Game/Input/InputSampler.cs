using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Net;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Modes;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Input
{
    /// <summary>
    /// The local player's input for one tick: scripts/game.gd:620-688 _send_local_input (the sampling part; GameSession
    /// sends it). Stick "r" from the move action, "m" = the stick turned to the world by the camera (rig.to_world),
    /// "a" = the camera aim, the button bits (1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake, 64 rotate, 128 reload,
    /// 256 crouch), the mode's LocalInputBits, the pre-match freeze, the press counters (Core PressTrack) and the camera
    /// origin "o". Only while the window has focus and no menu blocks (game.gd:635); otherwise only the aim.
    /// </summary>
    public sealed class InputSampler
    {
        public readonly GameControls Controls = new GameControls();
        readonly PressTrack _press = new PressTrack();
        /// <summary>Labs/tests: sample even without window focus (a headless test runner never has it).</summary>
        public bool IgnoreFocus;

        public InputSampler() => Controls.Enable();

        public void Dispose() => Controls.Disable();

        /// <param name="rig">The camera rig (null: no camera, world = stick, aim forward).</param>
        /// <param name="blocking">The HUD blocks input (a menu is open: hud.blocking()).</param>
        /// <param name="prematch">The pre-match screen is up: you stand still (game.gd:661-664).</param>
        public InputFrame Sample(ICameraRig? rig, ModeBase? mode, bool blocking, bool prematch, uint seq)
        {
            var m = Vec2.Zero;
            var r = Vec2.Zero;
            var aim = new Vec3(0, 0, -1);
            int b = 0;
            bool focused = IgnoreFocus || UnityEngine.Application.isFocused;
            if (focused)
                InputDevices.Note();   // (controls.gd note_event: the device touched last)
            if (focused && !blocking)
            {
                var v = Controls.Move.ReadValue<UnityEngine.Vector2>();
                r = new Vec2(v.x, -v.y);   // (Input System: +y = up; Godot get_vector: +y = move_down)
                if (r.Length() > 1f)
                    r = Vec2.Normalize(r);
                m = rig is CameraRig cr ? cr.ToWorld(r) : r;
                if (rig != null)
                    aim = rig.Aim();
                if (Controls.Jump.IsPressed()) b |= 1;
                if (Controls.Grab.IsPressed()) b |= 2;
                if (Controls.Slap.IsPressed()) b |= 4;
                if (Controls.Use.IsPressed()) b |= 8;
                if (Controls.Sprint.IsPressed()) b |= 16;
                if (Controls.Brake.IsPressed()) b |= 32;
                if (Controls.Rotate.IsPressed()) b |= 64;
                if (Controls.Reload.IsPressed()) b |= 128;
                if (Controls.Crouch.IsPressed()) b |= 256;
                if (mode != null)
                {
                    b = (int)mode.LocalInputBits((Buttons)b);
                    mode.LocalDrive(Controls.Drive(), ref r, ref b);
                }
                if (prematch)
                {
                    m = Vec2.Zero;
                    r = Vec2.Zero;
                }
            }
            else if (rig != null)
                aim = rig.Aim();
            _press.Step(b);
            var o = rig != null ? rig.CamPosition : GdVec.Inf;
            return new InputFrame
            {
                Move = m,
                Raw = r,
                Aim = aim,
                Held = (Buttons)b,
                PressCounters = _press.PackedPc(),
                GrabFrames = _press.Gd,
                ThrowFrames = _press.Td,
                CamOrigin = o,
                Seq = seq,
                Human = true,   // the local player's own frame (player.gd: inp.has("r"))
            };
        }
    }
}
