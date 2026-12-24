using System;
using System.Collections.Generic;
using SmuckoDome.Core.Feel;
using SmuckoDome.Core.Gd;
using SmuckoDome.Game.Entities;
using SmuckoDome.Game.Space;
using UnityEngine;
using UnityEngine.InputSystem;
using Vec2 = System.Numerics.Vector2;
using Vec3 = System.Numerics.Vector3;
using Quat = System.Numerics.Quaternion;

namespace SmuckoDome.Game.Camera
{
    /// <summary>
    /// What of the mouse's movement is the player looking round. Catching the cursor (the click into the window, back from another one, out of a
    /// menu) puts the pointer in the middle, and that comes as movement too: as much as half a screen, in one frame or several, some frames after the
    /// cursor was asked for (2026-12-22, the PC: twice 30 degrees in two frames). So nothing counts for the first moment, nor, for a
    /// while after, a leap no hand makes.
    /// </summary>
    public sealed class MouseCatch
    {
        /// <summary>Seconds after the catch: nothing counts; a leap doesn't. A leap: this many pixels in a frame.</summary>
        public const double Still = 0.2, Wary = 1.5;
        public const float Leap = 100f, Most = 120f;
        double _since;

        public Vector2 Step(bool caught, Vector2 moved, double dt)
        {
            if (!caught)
            {
                _since = 0.0;
                return Vector2.zero;
            }
            _since += dt;
            if (_since <= Still || _since < Wary && moved.magnitude > Leap)
                return Vector2.zero;
            return Vector2.ClampMagnitude(moved, Most);
        }
    }

    /// <summary>
    /// The engine part of scripts/camera_rig.gd: the third-person orbit camera following your own body. Mouse (while the
    /// cursor is locked) and the right stick orbit, the wheel / D-pad zoom; the pivot follows the drawn body with the
    /// profile's follow rate; a sphere cast (SpringArm3D: radius 0.25, margin 0.15, world layer) keeps it out of walls;
    /// the profile's FOV plus zoom / speed FOV; the over-the-shoulder offset. Runs at frame rate (LateUpdate), as the
    /// GDScript's _process did; nothing here touches simulation. Math is Godot space through CameraMath (TODO-L2) and
    /// GdSpace converts once at the end.
    /// Not yet: vehicle chase cam, cursor modes, close-up overrides (override_xf), Build.cam_clear scenery,
    /// spectators, settings file (sens / invert are fields).
    /// </summary>
    public sealed class CameraRig : MonoBehaviour, ICameraRig, IChaseRig
    {
        public GameSession Session = null!;
        public UnityEngine.Camera Cam = null!;
        /// <summary>Camera3D h_offset / v_offset: a shake the mode sets (metres along the camera's own right / up, applied
        /// after the rig places it; LunchFeel).</summary>
        public UnityEngine.Vector2 ShakeOffset;
        public float Yaw { get; set; }
        public float PitchDeg { get; set; } = -22f;
        public float Distance { get; set; } = 7.5f;
        public double Sens = 0.25;
        public double PadSens = 160.0;
        public bool InvertY;
        public double DistMaxNow = CameraMath.DistMax;
        /// <summary>camera_rig.gd focus_offset: the pivot moved off your body (world metres; a cursor mode's pan, Sentai's
        /// shake). ResetFor clears it.</summary>
        public Vec3 FocusOffset;
        /// <summary>Where the local player hears from for distance (the orbit's pivot: the player's head, not the camera
        /// behind it; Lilith's voice fades by it while the AudioListener at the camera gives the direction). Null before the
        /// first frame.</summary>
        public static UnityEngine.Vector3? Ears;
        public Vec2 Shoulder;
        public double Zoom;
        public double ZoomFov = 0.68;
        public double ExtraFov { get; set; }
        public double Pull { get; set; }
        /// <summary>A chase camera's own tilt (degrees): PitchDeg eases back to it once nobody has looked round for a moment (null: stays as it was left).</summary>
        public double? ChasePitch;
        public float ExtraRoll;
        Vec2 _sh;
        double _zm;
        double _t;
        double _lastLook = -10.0;
        readonly MouseCatch _catch = new MouseCatch();
        /// <summary>Seconds since the mouse / stick last turned the view (the chase cameras wait for it).</summary>
        public double LookIdle => _t - _lastLook;
        Vec3 _pivot, _focusWas;
        bool _hasPivot;
        readonly CameraFollow _follow = new CameraFollow();
        readonly List<int> _excl = new List<int>();
        float _under = float.PositiveInfinity;
        Vec3 _camPos;
        Quat _camRot = Quat.Identity;
        Input.GameControls? _controls;

        public static CameraRig Create(GameSession s, Input.GameControls? controls)
        {
            var go = new GameObject("CameraRig");
            var rig = go.AddComponent<CameraRig>();
            rig.Session = s;
            rig._controls = controls;
            var camGo = new GameObject("Camera") { tag = "MainCamera" };   // (Camera.main: billboards, the audio listener's spot)
            camGo.transform.SetParent(go.transform, false);
            rig.Cam = camGo.AddComponent<UnityEngine.Camera>();
            rig.Cam.fieldOfView = 62f;
            rig.Cam.nearClipPlane = NearLeast;
            return rig;
        }

        /// <summary>camera_rig.gd:87-115 reset_for(mode).</summary>
        public void ResetFor(Modes.ModeBase mode)
        {
            Shoulder = Vec2.Zero;
            Zoom = 0.0;
            ZoomFov = 0.68;
            _sh = Vec2.Zero;
            _zm = 0.0;
            ExtraRoll = 0f;
            ExtraFov = 0.0;
            Pull = 0.0;
            _follow.Reset();
            _under = float.PositiveInfinity;
            DistMaxNow = mode.CamDistMax;
            FocusOffset = Vec3.Zero;
            Distance = (float)mode.CamDist;
            PitchDeg = (float)mode.CamPitch;
            Yaw = (float)mode.CamYaw;
            _hasPivot = false;
            _hold = default;
        }

        /// <summary>
        /// What the view follows, without single pictures of somewhere else (2026-12-23: at the start of a Lunch Wars fight the view leapt away and back
        /// within one picture, which is a flash). My body gone for a moment, put away and made anew: the view stays where it was.
        /// Suddenly far away: it follows only when that's still so in the next picture.
        /// </summary>
        public struct FocusHold
        {
            /// <summary>Seconds without a body until the mode's own middle is looked at; metres that count as a leap.</summary>
            public const double Gone = 0.5;
            public const float Far = 12f;
            bool _had, _any, _leapt;
            double _at;
            Vec3 _body, _was;

            public Vec3 Step(bool body, Vec3 focus, double t, double dt)
            {
                if (body)
                {
                    _had = true;
                    _at = t;
                    _body = focus;
                }
                else if (_had && t - _at < Gone)
                    focus = _body;
                if (_any && !_leapt && dt > 0.0 && dt < 0.1 && Vec3.Distance(focus, _was) >= Far)
                {
                    _leapt = true;
                    return _was;
                }
                _leapt = false;
                _any = true;
                return _was = focus;
            }
        }

        FocusHold _hold;

        /// <summary>Indoors, with the arm out at least 2 m: slide the camera sideways (along its own right, level) off a
        /// wall closer than <see cref="SideClear"/>; between two walls closer than that, to the middle; at most a third of
        /// the arm. The view's direction is unchanged.</summary>
        Vec3 SideClearOf(Vec3 pos, Vec3 right, float most)
        {
            SideShift = 0f;
            right.Y = 0f;
            if (right.LengthSquared() < 1e-6f)
                return pos;
            right = Vec3.Normalize(right);
            float Free(Vec3 dir)
            {
                var hit = Session.Physics.Ray(pos, pos + dir * SideClear, 1u, _excl);
                return hit != null ? Vec3.Distance(pos, hit.Value.Position) : SideClear;
            }
            float r = Free(right), l = Free(-right);
            float s;
            if (r < SideClear && l < SideClear)
                s = (r - l) * 0.5f;
            else if (r < SideClear)
                s = -(SideClear - r);
            else if (l < SideClear)
                s = SideClear - l;
            else
                return pos;
            s = Math.Clamp(s, -most, most);   // (a short arm slides less: you stay in the picture, never beside your own head)
            SideShift = s;
            return pos + right * s;
        }

        /// <summary>The last sideways slide off a wall (m, + = right; tests).</summary>
        public float SideShift { get; private set; }

        public Vec3 Aim() => Vec3.Transform(new Vec3(0, 0, -1), _camRot);
        public Vec3 CamPosition => _camPos;
        public Vec2 ToWorld(Vec2 stick) => CameraMath.ToWorld(stick, Yaw);

        void LateUpdate()
        {
            if (Session == null || Session.Mode == null)
                return;
            Frame(Time.deltaTime, Application.isFocused);
        }

        /// <summary>camera_rig.gd override_xf (+ close_cam.fov / far): a mode's own camera (artillery's side-on view).
        /// Unity space: position, rotation, vertical FOV, far clip. Null = the orbit camera.</summary>
        public (Vector3 Pos, Quaternion Rot, float Fov, float Far)? Override;
        /// <summary>camera_rig.gd override_look: with an <see cref="Override"/>, the position is the override's but the
        /// view is yours (mouse / pad turn it: a casino machine's vantage over its console). Its Rot is ignored.</summary>
        public bool OverrideLook;
        /// <summary>camera_rig.gd:34 watch_peer: follow this peer's body instead of your own (0 = mine; a mode's
        /// spectating, e.g. Deadline's benched players watching a teammate).</summary>
        public int WatchPeer;

        /// <summary>camera_rig.gd:244 ROOM_MARGIN: the camera keeps this far inside a mode's CamRoom.</summary>
        public const float RoomMargin = 0.35f;
        /// <summary>Indoors (ModeBase.CamIndoors: a cam room, the casino) the camera keeps this far from a wall beside it: the spring arm only
        /// looks back along itself, so a camera sliding along a wall showed it over half the screen (the casino).</summary>
        public const float SideClear = 1.4f;
        /// <summary>The arm's length this frame (camera_rig.gd arm.spring_length; labs: lava_cam's arm_cut).</summary>
        public float ArmLength { get; private set; }

        /// <summary>camera_rig.gd:248-251 room_clamp: p moved inside the box shrunk by m on every side.</summary>
        public static Vec3 RoomClamp(Vec3 p, SmuckoDome.Core.Gd.Aabb box, float m)
        {
            var lo = box.Position + new Vec3(m);
            var hi = box.End - new Vec3(m);
            return new Vec3(Math.Clamp(p.X, lo.X, Math.Max(lo.X, hi.X)), Math.Clamp(p.Y, lo.Y, Math.Max(lo.Y, hi.Y)), Math.Clamp(p.Z, lo.Z, Math.Max(lo.Z, hi.Z)));
        }

        /// <summary>camera_rig.gd:255-263 room_exit: how far from o along unit d until m short of the box's side.</summary>
        public static float RoomExit(Vec3 o, Vec3 d, SmuckoDome.Core.Gd.Aabb box, float m)
        {
            float t = float.PositiveInfinity;
            var lo = box.Position;
            var hi = box.End;
            float[] oo = { o.X, o.Y, o.Z }, dd = { d.X, d.Y, d.Z }, ll = { lo.X, lo.Y, lo.Z }, hh = { hi.X, hi.Y, hi.Z };
            for (int a = 0; a < 3; a++)
            {
                if (dd[a] > 1e-6f)
                    t = Math.Min(t, (hh[a] - m - oo[a]) / dd[a]);
                else if (dd[a] < -1e-6f)
                    t = Math.Min(t, (ll[a] + m - oo[a]) / dd[a]);
            }
            return Math.Max(t, 0f);
        }

        /// <summary>One frame of camera_rig.gd:130-224 (public for labs).</summary>
        public void Frame(double dt, bool focused)
        {
            _t += dt;
            if (Override is { } ov)
            {
                // (CamPosition / Aim follow the override too: the casino's button picking reads them)
                if (OverrideLook)
                {
                    if (focused && _controls != null)
                        LookInput(dt);
                    _camRot = CameraMath.Basis(Yaw, PitchDeg, ExtraRoll);
                }
                else
                    _camRot = ov.Rot.ToGd();
                _camPos = ov.Pos.ToGd();
                Cam.transform.SetPositionAndRotation(ov.Pos, OverrideLook ? _camRot.ToUnity() : ov.Rot);
                Cam.fieldOfView = ov.Fov;
                Cam.farClipPlane = ov.Far;
                return;
            }
            var mode = Session.Mode!;
            if (focused && _controls != null)
                LookInput(dt);
            else
                _catch.Step(false, Vector2.zero, dt);   // (away from the window: caught anew when it's back)
            BuildArm(mode, dt);
        }

        /// <summary>camera_rig.gd _input / _process: mouse and pad look, the zoom keys.</summary>
        void LookInput(double dt)
        {
            if (_controls == null)
                return;
            {
                // (catching the cursor moves it to the middle of the window: that isn't the player looking round, and it would turn the view in one frame)
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                var moved = _catch.Step(locked, Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero, dt);
                if (locked && Mouse.current != null)
                {
                    var rel = moved;
                    rel *= (float)GdMath.Lerp(1.0, ZoomFov, _zm);
                    if (rel.sqrMagnitude > 0f)
                    {
                        Yaw -= (float)(rel.x * Sens * Math.PI / 180.0);
                        PitchDeg = (float)GdMath.Clamp(PitchDeg + rel.y * Sens * (InvertY ? -1.0 : 1.0), CameraMath.PitchMin, CameraMath.PitchMax);
                        _lastLook = _t;
                    }
                    var wheel = Mouse.current.scroll.ReadValue().y;
                    if (wheel > 0f) Distance = (float)GdMath.Clamp(Distance * 0.88, CameraMath.DistMin, DistMaxNow);
                    else if (wheel < 0f) Distance = (float)GdMath.Clamp(Distance * 1.14, CameraMath.DistMin, DistMaxNow);
                }
                var look = _controls.Look.ReadValue<Vector2>();
                if (look.magnitude > 0.05f && !(Session.Mode?.CursorMode ?? false))   // (camera_rig.gd:133: in a cursor mode the stick is the cursor's)
                {
                    Yaw -= (float)(look.x * PadSens * dt * Math.PI / 180.0);
                    PitchDeg = (float)GdMath.Clamp(PitchDeg + look.y * PadSens * 0.6 * dt * (InvertY ? -1.0 : 1.0), CameraMath.PitchMin, CameraMath.PitchMax);
                    _lastLook = _t;
                }
                if (_controls!.ZoomIn.WasPressedThisFrame()) Distance = (float)GdMath.Clamp(Distance * 0.88, CameraMath.DistMin, DistMaxNow);
                if (_controls.ZoomOut.WasPressedThisFrame()) Distance = (float)GdMath.Clamp(Distance * 1.14, CameraMath.DistMin, DistMaxNow);
            }
        }

        /// <summary>camera_rig.gd:130-224, the orbit camera: the arm from the focus, the room clamp, the spring.</summary>
        void BuildArm(SmuckoDome.Game.Modes.ModeBase mode, double dt)
        {
            var pc = Profiles.CamOf(mode.MoveProfile);
            var focus = mode.CamFocus;
            _excl.Clear();
            bool ride = false, race = false;
            double up = CameraMath.Up(PitchDeg);
            if (Session.PlayersByPeer.TryGetValue(WatchPeer != 0 ? WatchPeer : Session.Net.MyId, out var me) && me.Valid)
            {
                var bp = me.DrawnPosition;
                focus = bp + Vec3.UnitY * (float)(0.9 + CameraMath.UpRaise * up);
                _excl.Add(me.Eid);
                var veh = me is PlayerBody pb ? pb.RidingIn : me.Vehicle;   // (as this machine knows it: Vehicle is the server's)
                _follow.Step(bp, pc, Profiles.MoveOf(mode.MoveProfile).Walk, veh == null, dt);
                focus += _follow.Lead + Vec3.UnitY * (float)(-_follow.Drop);
                if (veh != null)
                {
                    ride = true;
                    // camera_rig.gd:166-175 (S-CAM-VEH): a mode's own chase camera (the kart race), else drift behind
                    _excl.Add(veh.Eid);
                    ChasePitch = null;
                    bool chased = race = mode.ChaseCam(this, veh, dt);
                    if (ChasePitch is double cp && LookIdle > 0.9)
                        PitchDeg += (float)((cp - PitchDeg) * (1.0 - Math.Exp(-4.0 * dt)));
                    if (!chased && veh is EntityBase vb)
                        VehicleChaseCam.Default(this, vb.transform.forward.ToGd(), dt);
                }
            }
            focus = _hold.Step(me != null && me.Valid, focus, _t, dt);
            focus += FocusOffset;
            var camRoom = mode.CamRoom(focus);
            bool inRoom = camRoom.Size != Vec3.Zero;
            if (!_hasPivot || Vec3.Distance(_pivot, focus) >= 12f)
            {
                _pivot = focus;
                _hasPivot = true;
            }
            else if (ride && dt > 1e-6)
            {
                // (trailing something fast: the same easing solved exactly for a target that moves on through the frame, so how far it trails
                // doesn't change with how long this frame happened to take)
                double e = Math.Exp(-pc.Follow * dt);
                var trail = (_focusWas - _pivot) * (float)e + (focus - _focusWas) * (float)((1.0 - e) / (pc.Follow * dt));
                _pivot = focus - trail;
            }
            else
                _pivot = Vec3.Lerp(_pivot, focus, (float)(1.0 - Math.Exp(-pc.Follow * dt)));
            _focusWas = focus;
            Ears = _pivot.ToUnity();
            if (Session.Physics is SessionPhysics sp)
            {
                // The eased pivot trails a fast body (a kart at 20 m/s is ~1.5 m behind) and cuts corners: it never goes
                // through a wall from where the body really is, or the arm would start on the wall's far side.
                var lag = _pivot - focus;
                float ll = lag.Length();
                if (ll > 0.01f)
                {
                    var ld = lag / ll;
                    float free = sp.SphereCast(focus, ld, 0.25f, ll + 0.15f, 1u, _excl, skipPuppets: true) - 0.15f;
                    if (free < ll)
                        _pivot = focus + ld * Math.Max(0f, free);
                }
            }
            if (inRoom)
                _pivot = RoomClamp(_pivot, camRoom, RoomMargin);   // (after the wall guard: the room box has the last word)
            var basis = CameraMath.Basis(Yaw, PitchDeg, ExtraRoll);
            double ease = 1.0 - Math.Exp(-14.0 * dt);
            _zm = GdMath.Lerp(_zm, GdMath.Clamp(Zoom, 0.0, 1.0), ease);
            _sh = Vec2.Lerp(_sh, Shoulder, (float)ease);
            var armOrigin = _pivot;
            var phys = Session.Physics as SessionPhysics;
            if (_sh.Length() > 0.01f)
            {
                var side = Vec3.Transform(Vec3.UnitX, basis) * _sh.X + Vec3.UnitY * _sh.Y;
                float room = _sh.Length();
                var sd = Vec3.Normalize(side);
                var hit = Session.Physics.Ray(_pivot, _pivot + sd * (room + 0.3f), 1u, _excl);
                if (hit != null)
                    room = Math.Max(0f, Vec3.Distance(_pivot, hit.Value.Position) - 0.3f);
                armOrigin = _pivot + sd * Math.Min(room, _sh.Length());
            }
            Cam.fieldOfView = (float)((pc.Fov + ExtraFov + _follow.SpeedFov) * GdMath.Lerp(1.0, ZoomFov, _zm));
            double want = (Distance + Pull) * GdMath.Lerp(1.0, CameraMath.UpShorten, up) * GdMath.Lerp(1.0, 0.72, _zm);
            var bz = Vec3.Transform(Vec3.UnitZ, basis);
            float len = (float)want;
            if (phys != null)
                len = Math.Max(0f, phys.SphereCast(armOrigin, bz, 0.25f, (float)want + 0.15f, 1u, _excl, skipPuppets: true) - 0.15f);   // SpringArm3D margin 0.15
            // (in at once, out again over a moment: driving out from under it the view would leap back)
            float open = mode.CamArm(armOrigin, bz, len);
            _under = open < len ? open : _under + (float)dt * 9f;
            if (_under < len)
                len = _under;
            else
                _under = float.PositiveInfinity;
            if (inRoom)
                len = Math.Min(len, RoomExit(armOrigin, bz, camRoom, RoomMargin));
            ArmLength = Math.Min(len, (float)want);
            _camPos = armOrigin + bz * ArmLength;
            if ((inRoom || mode.CamIndoors(focus)) && ArmLength >= 2.0f)
                _camPos = SideClearOf(_camPos, Vec3.Transform(Vec3.UnitX, basis), ArmLength * 0.35f);
            _camRot = basis;
            Cam.transform.SetPositionAndRotation(_camPos.ToUnity(), _camRot.ToUnity());
            if (ShakeOffset != UnityEngine.Vector2.zero)
                Cam.transform.position += Cam.transform.right * ShakeOffset.x + Cam.transform.up * ShakeOffset.y;
            if (race || _nearFar)
                Cam.nearClipPlane = race ? NearNow() : NearLeast;
            _nearFar = race;
            foreach (var kv in Session.PlayersByPeer)
                if (kv.Value is PlayerBody b && b != null && b.Valid)
                    LensClear.Check(b, Cam.transform.position);
        }

        const float NearLeast = 0.05f;
        /// <summary>Behind a kart nothing nearer to the lens than this is drawn (m). The arm goes round whatever has a collider; what has none, or comes along (a hook's post, a
        /// dragon's head, a rolling ball), the camera goes through, and it filled the picture. The camera itself never moves for it. 0: off.</summary>
        public static float NearMost = 2f;
        bool _nearFar;

        /// <summary>As much of <see cref="NearMost"/> as cuts no hole into the world itself: no road, no wall in what's left out.</summary>
        float NearNow()
        {
            if (!(Session.Physics is SessionPhysics phys))
                return NearLeast;
            var t = Cam.transform;
            float high = Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad), wide = high * Cam.aspect;
            for (float n = Mathf.Min(NearMost, ArmLength * 0.4f); n > 0.3f; n *= 0.7f)
            {
                bool free = true;
                for (int i = 0; i < 4 && free; i++)   // (what the lens sees up to there, in four steps)
                {
                    float to = n * (i + 1) * 0.25f;
                    free = !phys.WorldIn(t.position + t.forward * (to - n * 0.125f), new Vector3(wide * to, high * to, n * 0.125f), t.rotation, 1u);
                }
                if (free)
                    return n;
            }
            return NearLeast;
        }
    }
}
