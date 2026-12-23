using System.Collections.Generic;
using SmuckoDome.Core.Kart;
using SmuckoDome.Game.Entities;
using UnityEngine;

namespace SmuckoDome.Modes.Kart
{
    /// <summary>
    /// The weight you can see (2026-12-21): the drawn kart, its driver and what's bolted on lean out of a turn, squat under gas and
    /// boost, dive under the brakes and bounce on landings; in a drift the front wheels counter-steer; tricks turn all of
    /// it over in the air. Only drawn: the body the game drives stays put (and so does the camera), read from how that moves, so it's
    /// the same for my predicted kart and everyone else's.
    /// <para>It draws the kart between ticks (EntityBase.Between), so it stays sharp at any frame rate, with whatever hangs on it and its driver
    /// exactly in its seat: all of it is moved after everyone has placed it for the frame, and put back before the next.</para>
    /// </summary>
    [DefaultExecutionOrder(5000)]
    public sealed class KartLook : MonoBehaviour
    {
        VehicleBody _v = null!;
        KartRaceMode _m = null!;
        VehicleLook? _wheels;
        readonly List<(Transform T, Vector3 P, Quaternion Q)> _moved = new List<(Transform, Vector3, Quaternion)>();
        Vector3 _pos, _vel;
        float _yaw, _roll, _pitch, _y, _yv, _rollV, _pitchV, _trickU = 1f, _yawRate, _acc;
        int _trick;
        bool _primed, _air;
        const float TrickSecs = 0.55f, PivotY = 0.35f;

        /// <summary>The speed along the ground (m/s), across the nose (+ = sliding right), up; just landed this hard (m/s; 0 = no).</summary>
        public float Speed { get; private set; }
        public float Side { get; private set; }
        public float Landed { get; private set; }
        public Vector3 Vel => _vel;
        /// <summary>The tilt drawn now (degrees): out of the turn, nose up; the trick under way (0 = none).</summary>
        public float Roll => _roll;
        public float Pitch => _pitch;
        public int Trick => _trickU < 1f ? _trick : 0;

        /// <summary>(tests) off: drawn at the last tick's pose, as it was.</summary>
        public static bool Between = true;
        PlayerBody? _driver;

        /// <summary>A spot on the kart (its own space) where it's drawn now, untilted.</summary>
        public Vector3 At(Vector3 local)
        {
            var d = _v.DrawnPose;
            return d.position + d.rotation * local;
        }

        /// <summary>Early in the frame, right after its ticks: who sits in it (they're drawn on their seat, not at their own body's pose, which is a tick behind
        /// the kart's), so the camera finds both in the right place.</summary>
        public void Seat()
        {
            PlayerBody? who = null;
            if (_v != null && _v.Valid)
                foreach (var s in _m.Arms.Values)
                    if (s.Eid == _v.Eid && _m.Game.PlayersByPeer.TryGetValue(s.Pid, out var p) && p is PlayerBody b && b.Valid
                        && (b.transform.position - transform.position).sqrMagnitude < 9f)
                        who = b;
            if (_driver != null && _driver != who && _driver.DrawnOn == _v)
                _driver.DrawnOn = null;
            _driver = who;
            if (who != null)
                (who.DrawnOn, who.DrawnSeat) = (_v, SmuckoDome.Game.Space.GdSpace.ToUnity(_v!.Seat));
        }

        void OnDestroy()
        {
            if (_driver != null && _driver.DrawnOn == _v)
                _driver.DrawnOn = null;
        }

        public static KartLook On(VehicleBody v, KartRaceMode m)
        {
            var l = v.gameObject.AddComponent<KartLook>();
            l._v = v;
            l._m = m;
            v.Between = Between;
            v.gameObject.AddComponent<KartLookBack>().Of = l;
            return l;
        }

        /// <summary>Everything as it was before the tilt.</summary>
        public void Undo()
        {
            foreach (var (t, p, q) in _moved)
                if (t != null)
                    t.SetLocalPositionAndRotation(p, q);
            _moved.Clear();
        }

        void LateUpdate() => Draw(Time.deltaTime);

        /// <summary>One drawn frame (public for the tests).</summary>
        public void Draw(float dt)
        {
            Undo();
            if (_v == null || !_v.Valid || dt <= 0f)
                return;
            var at = _v.DrawnPose;
            var pos = at.position;
            var fwd = Vector3.ProjectOnPlane(at.rotation * Vector3.forward, Vector3.up).normalized;
            float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            if (!_primed || (pos - _pos).sqrMagnitude > 25f)
            {
                _primed = true;
                (_pos, _vel, _yaw) = (pos, Vector3.zero, yaw);
                _roll = _pitch = _y = _yv = _rollV = _pitchV = _acc = _yawRate = 0f;
                _trickU = 1f;
            }
            var was = _vel;
            _vel = Vector3.Lerp(_vel, (pos - _pos) / dt, 1f - Mathf.Exp(-20f * dt));
            _pos = pos;
            float rate = Mathf.DeltaAngle(_yaw, yaw) / dt;
            _yaw = yaw;
            _yawRate = Mathf.Lerp(_yawRate, Mathf.Clamp(rate, -400f, 400f), 1f - Mathf.Exp(-12f * dt));
            var flat = new Vector3(_vel.x, 0f, _vel.z);
            Speed = flat.magnitude;
            var right = new Vector3(fwd.z, 0f, -fwd.x);
            Side = Vector3.Dot(flat, right);
            int fl = _v.NetFlags;
            bool air = (fl & 64) != 0, drift = ((fl >> 1) & 7) != 0, boost = (fl & 32) != 0;
            float dir = (fl & 16) != 0 ? 1f : -1f;
            // how hard it's thrown sideways (the way it's going bends) and pushed on
            var f0 = new Vector3(was.x, 0f, was.z);
            float bend = f0.sqrMagnitude > 9f && flat.sqrMagnitude > 9f ? Vector3.SignedAngle(f0, flat, Vector3.up) * Mathf.Deg2Rad / dt * Speed : 0f;
            _acc = Mathf.Lerp(_acc, Mathf.Clamp((Speed - f0.magnitude) / dt, -45f, 60f), 1f - Mathf.Exp(-10f * dt));
            bool lost = _m.OutOfControl(_v);

            // landing: the springs go down with it
            Landed = 0f;
            if (_air && !air)
            {
                Landed = Mathf.Max(0f, -was.y);
                _yv -= Mathf.Clamp(Landed * 0.35f, 0.25f, 3.2f);
            }
            _air = air;
            float wantRoll = lost ? 0f : Mathf.Clamp(bend / 34f * 6.5f, -9f, 9f) + (drift ? dir * 4.5f : 0f);   // (+ = leaning left, out of a right turn)
            float wantPitch = lost ? 0f : Mathf.Clamp(_acc * 0.11f, -5f, 5f) + (boost ? 3.5f : 0f) + (air ? Mathf.Clamp(_vel.y * 1.1f, -8f, 8f) : 0f);
            Spring(ref _roll, ref _rollV, wantRoll, 190f, 17f, dt);
            Spring(ref _pitch, ref _pitchV, wantPitch, 170f, 16f, dt);
            Spring(ref _y, ref _yv, 0f, 420f, 20f, dt);
            _y = Mathf.Clamp(_y, -0.13f, 0.16f);

            // the front wheels
            if (_wheels == null)
                _wheels = GetComponentInChildren<VehicleLook>();
            if (_wheels != null)
                _wheels.SteerNow = lost || Speed < 1f ? (float?)null : drift ? Mathf.Clamp(Vector3.SignedAngle(fwd, flat, Vector3.up) * 0.8f, -38f, 38f) : Mathf.Clamp(_yawRate * 0.3f, -30f, 30f);

            // tricks
            int k = (fl >> 9) & 7;
            if (k != 0 && k != _trick && _trickU >= 1f)
                _trickU = 0f;
            if (_trickU >= 1f || k != 0)
                _trick = k != 0 ? k : 0;
            var spin = Quaternion.identity;
            float up = 0f;
            if (_trickU < 1f)
            {
                _trickU = Mathf.Min(1f, _trickU + dt / TrickSecs);
                float e = _trickU * _trickU * (3f - 2f * _trickU), arc = Mathf.Sin(Mathf.PI * _trickU);
                up = 0.35f * arc;
                switch (_trick)
                {
                    case KartHandling.RollLeft: spin = Quaternion.AngleAxis(360f * e, Vector3.forward); break;
                    case KartHandling.RollRight: spin = Quaternion.AngleAxis(-360f * e, Vector3.forward); break;
                    case KartHandling.Flip: spin = Quaternion.AngleAxis(-360f * e, Vector3.right); break;
                    case KartHandling.Whirl: spin = Quaternion.AngleAxis(360f * e, Vector3.up) * Quaternion.AngleAxis(18f * arc, Vector3.right); break;
                    default: spin = Quaternion.AngleAxis(-38f * arc, Vector3.right) * Quaternion.AngleAxis(16f * Mathf.Sin(_trickU * 25f), Vector3.forward); break;   // (rearing up, wagging)
                }
                if (_trick == KartHandling.RollLeft || _trick == KartHandling.RollRight || _trick == KartHandling.Flip)
                    up = 0.55f * arc;
            }
            var turn = spin * Quaternion.Euler(-_pitch, 0f, _roll);
            Tilt(at, turn, _y + up);
        }

        static void Spring(ref float x, ref float v, float want, float k, float damp, float dt)
        {
            for (float left = dt; left > 0f; left -= 0.008f)
            {
                float h = Mathf.Min(left, 0.008f);
                v += ((want - x) * k - v * damp) * h;
                x += v * h;
            }
        }

        Quaternion _turn = Quaternion.identity;
        float _up;

        /// <summary>Where it's drawn this picture, for whatever goes with it (the weapons and things of Items/).</summary>
        public static Pose Drawn(VehicleBody v) => KartRaceMode.ThingsBetween ? v.DrawnPose : new Pose(v.transform.position, v.transform.rotation);

        /// <summary>Where a spot of the kart (its own space) is drawn this picture, leaning and hopping with it, and which way it's turned there: for what sticks to
        /// it without being a part of it. (The lean is the last picture's: this one's comes after everything else has moved.)</summary>
        public static Pose Spot(VehicleBody v, Vector3 local)
        {
            var at = Drawn(v);
            if (!KartRaceMode.ThingsBetween || !v.TryGetComponent<KartLook>(out var l))
                return new Pose(at.position + at.rotation * local, at.rotation);
            var pivot = new Vector3(0f, PivotY - 0.42f, 0f);
            return new Pose(at.position + at.rotation * (pivot + new Vector3(0f, l._up, 0f) + l._turn * (local - pivot)), at.rotation * l._turn);
        }

        /// <summary>Everything on the kart and its driver, turned (in the kart's own frame) about a point over its floor, lifted, and drawn at the
        /// kart's drawn pose.</summary>
        void Tilt(Pose at, Quaternion turn, float up)
        {
            (_turn, _up) = (turn, up);
            var pivot = new Vector3(0f, PivotY - 0.42f, 0f);
            var lift = pivot + new Vector3(0f, up, 0f);
            void Move(Transform t, Vector3 p, Quaternion q)
            {
                _moved.Add((t, t.localPosition, t.localRotation));
                t.SetPositionAndRotation(at.position + at.rotation * (lift + turn * (p - pivot)), at.rotation * (turn * q));
            }
            var kart = transform;
            for (int i = 0; i < kart.childCount; i++)
            {
                var c = kart.GetChild(i);
                if (c.name != "kart_wall_probe")
                    Move(c, c.localPosition, c.localRotation);
            }
            if (_driver == null || !_driver.Valid || _driver.Rig == null)
                return;
            float drop = _wheels != null ? _wheels.RiderDrop : 0f;
            // (standing up on the seat)
            float stand = _trickU < 1f && _trick == KartHandling.Surf ? 0.45f * Mathf.Sin(Mathf.PI * _trickU) : 0f;
            var h = _driver.Rig.Holder;
            Move(h, _driver.DrawnSeat + new Vector3(0f, (float)(-PlayerBody.BodyH * 0.5) - drop + stand, 0f), h.localRotation);
        }
    }

    /// <summary>Before anyone else's frame: the kart as it was before <see cref="KartLook"/> tilted it.</summary>
    [DefaultExecutionOrder(-5000)]
    public sealed class KartLookBack : MonoBehaviour
    {
        internal KartLook? Of;
        void Update()
        {
            Of?.Undo();
            Of?.Seat();
        }
    }
}
