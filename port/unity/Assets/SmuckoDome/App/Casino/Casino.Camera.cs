using System;
using System.Collections.Generic;
using SmuckoDome.Core.Casino;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game;
using SmuckoDome.Game.Camera;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using SmuckoDome.Game.UI;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>A table's camera for me now (table.gd focus_xf). Godot space. Look: a vantage (the camera stands there, turned
    /// once to face Fw, then the view is yours); else fixed. Fixed + HideMe: a fixed camera at my head (the pinball).</summary>
    public struct CasinoFocus
    {
        public Vec3 Pos, Fw;
        public bool Look, HideMe;
        public string Key;
        /// <summary>The lens (degrees, up and down) and the nearest it sees; 0 = the camera's own.</summary>
        public float Fov, Near;
    }

    /// <summary>
    /// S-MCAM, casino.gd:1466-1700 (P4-CAS-23): the machine camera on this client.
    /// - In a machine, its table's FocusXf gives the camera (blackjack: at your eyes over your console, turned once to the
    ///   felt, then yours to look round). My own body is hidden from it (my screen only: render layer 20 off the rig's
    ///   camera; everyone else still sees me).
    /// - LEAVE: {jump} at a machine lets go of it (the owner, 2026-11-29: "i don't see a way to exit the game once i
    ///   interacted with it"); so does a jump in position (UNSTUCK, a respawn, the stairs: > 1.5 m in a frame), walking
    ///   away (CasinoButtons), the server's word (CbtnOutMsg) and UNSTUCK (CasinoLetGoMsg). Leaving takes you out on the
    ///   server too (CbtnLeaveReq); a table you left keeps its camera to itself until you enter it again.
    /// - The leave hint is on the machine's LED, not the screen (the owner, 2026-12-11): my place's keypad LEDs read
    ///   "SPACE: LEAVE" on their small line while I'm in (casino.gd:1591-1632's chip row is gone).
    /// What it wants is plain state (<see cref="CamBy"/>, <see cref="Focus"/>, <see cref="SelfHidden"/>), applied to the
    /// rig when there is one (labs have none).
    /// </summary>
    public sealed partial class Casino
    {
        /// <summary>render layer 20 (Godot SELF_LAYER 1 &lt;&lt; 19): my own body while a machine's camera is at my head.</summary>
        public const int SelfLayer = 20;
        /// <summary>Which table has my camera ("" = the orbit camera), and its view now.</summary>
        public string CamBy = "";
        public CasinoFocus? Focus;
        /// <summary>My body is off my own screen (a machine camera at my head).</summary>
        public bool SelfHidden => _hideHow == 2;
        public int Leaves;
        readonly GdDict<string, double> _leftAt = new GdDict<string, double>();
        readonly List<(GameObject Go, int Layer)> _hid = new List<(GameObject, int)>();
        Vec3 _lastPos = new Vec3(float.PositiveInfinity);
        string _camKey = "";
        bool _camOwned;
        int _hideHow, _rehideN;
        string _hint = "";

        CameraRig? Rig => Session.RigImpl;
        /// <summary>CameraRig's own lens, back when a table that changed it lets go.</summary>
        const float NormalFov = 62f, NormalNear = 0.05f;
        bool _lens;

        /// <summary>casino.gd:1525-1550 focus_now: the first table (not left) whose camera wants me.</summary>
        CasinoFocus? FocusNow(out string tid)
        {
            tid = "";
            var p = PlayerOf(Game.Net.MyId);
            if (p == null || (!CasinoRoom.InCasino(p.Position) && Me.SeatTid == ""))
                return null;
            foreach (var t in Tables.Values())
            {
                if (_leftAt.TryGetValue(t.Id, out var left))
                {
                    if (Btn.At?.Tid == t.Id && Btn.AtT >= left)
                        _leftAt.Remove(t.Id);   // (entered again: that table's camera is wanted again)
                    else
                        continue;
                }
                if (t.FocusXf(p) is CasinoFocus f)
                {
                    tid = t.Id;
                    return f;
                }
            }
            return null;
        }

        /// <summary>casino.gd:1557-1566 leave_machine: let go of the machine (and of its camera).</summary>
        public void LeaveMachine()
        {
            Leaves++;
            if (CamBy != "")
                _leftAt[CamBy] = _cl;
            foreach (var lt in new[] { Btn.LastPress?.Tid ?? "", Btn.At?.Tid ?? "" })
                if (lt != "")
                    _leftAt[lt] = _cl;
            Btn.Release();
            CamRelease();
        }

        /// <summary>casino.gd:1634-1663 _cam_tick + 1576-1592 _leave_tick (client, every frame while I have the casino).
        /// jumpJust: {jump} pressed this frame.</summary>
        public void CamTick(bool jumpJust)
        {
            var p = PlayerOf(Game.Net.MyId);
            if (p != null)
            {
                var at = p.Position;
                if (float.IsFinite(_lastPos.X) && Vec3.Distance(at, _lastPos) > 1.5f)
                    LeaveMachine();   // (teleported: UNSTUCK, a respawn)
                _lastPos = at;
            }
            bool playing = _camOwned || Btn.At != null;
            if (playing && jumpJust && Me.SeatTid == "")
                LeaveMachine();
            LeaveHint();
            var f = FocusNow(out var tid);
            if (f is CasinoFocus fo)
            {
                string ck = tid + "/" + fo.Key;
                var rig = Rig;
                if (fo.Look && (!(rig?.OverrideLook ?? false) || _camKey != ck) && rig != null)
                {
                    // (a machine's vantage: turn once to face the machine, then the view is yours)
                    rig.Yaw = (float)Math.Atan2(-fo.Fw.X, -fo.Fw.Z);
                    rig.PitchDeg = (float)GdMath.Clamp(Math.Asin(GdMath.Clamp(fo.Fw.Y, -1.0, 1.0)) * 180.0 / Math.PI, CameraMath.PitchMin, CameraMath.PitchMax);
                }
                _camKey = ck;
                HideMe(fo.Look || fo.HideMe);
                if (_hideHow > 0 && ++_rehideN % 20 == 0)
                    Rehide();   // (a prize put on at the counter re-dresses you: hide the new pieces too)
                if (rig != null)
                {
                    rig.OverrideLook = fo.Look;
                    var rot = Quaternion.LookRotation(fo.Fw.ToUnity(), Vector3.up);
                    rig.Override = (fo.Pos.ToUnity(), rot, fo.Fov > 0f ? fo.Fov : _camOwned && _lens ? NormalFov : rig.Cam.fieldOfView, rig.Cam.farClipPlane);
                    _lens |= fo.Fov > 0f;
                    rig.Cam.nearClipPlane = fo.Near > 0f ? fo.Near : NormalNear;
                }
                Focus = fo;
                _camOwned = true;
                CamBy = tid;
            }
            else if (_camOwned)
                CamRelease();
        }

        /// <summary>casino.gd:1675-1685 _cam_release: the orbit camera back, my body back on my screen.</summary>
        public void CamRelease()
        {
            if (_camOwned && Rig is CameraRig rig)
            {
                rig.Override = null;
                rig.OverrideLook = false;
                rig.Cam.nearClipPlane = NormalNear;
                if (_lens)
                    rig.Cam.fieldOfView = NormalFov;
                _lens = false;
            }
            HideMe(false);
            _camOwned = false;
            CamBy = "";
            _camKey = "";
            Focus = null;
        }

        /// <summary>casino.gd:1483-1520 _hide_me / _unhide / _rehide: my own body off my own screen (render layer 20 off
        /// the rig's camera). Only drawn parts without a collider move layer (a layer change must not touch physics).
        /// (Floating labels, Godot's how = 1, wait for 3D text: TODO-L2.)</summary>
        void HideMe(bool on)
        {
            int how = on ? 2 : 0;
            if (how == _hideHow)
                return;
            Unhide();
            _hideHow = how;
            if (how == 0)
                return;
            Rehide();
            if (Rig is CameraRig rig)
                rig.Cam.cullingMask &= ~(1 << SelfLayer);
        }

        void Unhide()
        {
            foreach (var (go, layer) in _hid)
                if (go != null)
                    go.layer = layer;
            _hid.Clear();
            _hideHow = 0;
            if (Rig is CameraRig rig)
                rig.Cam.cullingMask |= 1 << SelfLayer;
        }

        void Rehide()
        {
            if (_hideHow == 0 || !(PlayerOf(Game.Net.MyId) is EntityBase me))
                return;
            foreach (var r in me.GetComponentsInChildren<Renderer>(true))
            {
                var go = r.gameObject;
                if (go.layer != SelfLayer && go.GetComponent<Collider>() == null)
                {
                    _hid.Add((go, go.layer));
                    go.layer = SelfLayer;
                }
            }
        }

        /// <summary>The leave hint on my place's LED (keypads of the table and place I'm in): "SPACE: LEAVE".</summary>
        void LeaveHint()
        {
            string want = Btn.At is var a && a != null ? "{jump}: LEAVE" : "";
            string key = want == "" ? "" : a!.Value.Tid + "|" + a.Value.Place;
            if (key == _hint)
                return;
            _hint = key;
            bool pad = SmuckoDome.Game.Input.InputDevices.UsingPad;
            foreach (var kp in Btn.Keypads.Values())
            {
                bool mine = a != null && kp.KeyId.StartsWith(a.Value.Tid + "|", StringComparison.Ordinal) && ButtonRules.PlaceOf(kp.K.Pre + "k1") == a.Value.Place;
                kp.Hint = mine ? PromptText.Fill(want, pad).ToUpperInvariant() : "";
                kp.Redraw(Me.Chips);
            }
        }
    }
}
