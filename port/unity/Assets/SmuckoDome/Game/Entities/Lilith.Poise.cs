using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Her poise (2026-12-21, with Lilith.Body.cs; both behind <see cref="NewBody"/>): what she does with herself when she isn't
    /// working. With somebody at the counter she doesn't cycle through idle clips: she takes a pose for him and drifts to the
    /// next, over one calm stance: a hand on her hip, both forearms on the counter, her chin on her hand, a strand of hair round
    /// a finger. Her eyes find his whatever the body does (<see cref="Gaze"/>): the face is aimed, not the neck bent by so many
    /// degrees, so a lean never drops it. A line moves a hand, a nod or a slow no, not a mimed gesture clip.
    /// </summary>
    public sealed partial class Lilith
    {
        /// <summary>The one switch: her new body and poise (true), or everything as before 2026-12-21 (false; also
        /// <c>--lilith-body=0</c>).</summary>
        public static bool NewBody = LabFloat("--lilith-body=", 1f) > 0f;

        enum Pose { Hip, Forearms, Chin, Hair, Rim }
        Pose _pose1 = Pose.Hip;
        float _nextPose, _poseAt;
        Spring _leanS, _nearS;
        float _wHip, _wFore, _wChin, _wHair, _wRim, _wTrail;
        Vector3 _faceAxis = Vector3.forward, _crownAxis = Vector3.up;
        bool _faceSetUp;
        float _nodAt = -9f, _noAt = -9f, _handAt = -9f, _handFor;
        bool _handLeft;
        /// <summary>The bar top's height over her floor (m).</summary>
        const float Top = 1.1f;

        /// <summary>--lilith-pose=Hip|Forearms|Chin|Hair|Rim: hold this one (test shots).</summary>
        static readonly string PinPose = Array.Find(Environment.GetCommandLineArgs(), a => a.StartsWith("--lilith-pose=", StringComparison.Ordinal))?.Substring(14) ?? "";

        /// <summary>She's with him: at rest at the counter, a customer in front of her.</summary>
        bool With => NewBody && _walk == null && _target != null && _pts.Count > 0 && Free() && Near();

        /// <summary>Nothing in hand and nothing to do: no steps, or only the wait and the shift along after a drink is down.</summary>
        bool Free()
        {
            if (_steps.Count == 0)
                return true;
            if (_propR != null || _propL != null || _oneShot != "")
                return false;
            foreach (var g in _goals)
                if (!g.Hold && _t < g.T1 + 0.5f)
                    return false;
            foreach (var s in _steps)
                if (s.Kind != "wait" && s.Kind != "sidle" && !Sidles(s))
                    return false;
            return true;
        }

        bool Near()
        {
            var d = Flat(_target!.position - transform.position);
            return d.magnitude < 2.6f && Vector3.Dot(d.normalized, Flat(transform.forward).normalized) > 0.3f;
        }

        /// <summary>The pause before the next chore, so many seconds longer while somebody's at the counter.</summary>
        float Stay => NewBody && _target != null ? 22f : 0f;

        void PoseTick()
        {
            if (Captured || !With)
            {
                _poseAt = _t;
                return;
            }
            if (_t < _nextPose)
                return;
            // (uneven times; never the same twice; the forearms most: it's her bar and he's the entertainment)
            var bag = new[] { Pose.Hip, Pose.Forearms, Pose.Forearms, Pose.Chin, Pose.Chin, Pose.Hair, Pose.Rim };
            Pose next = _pose1;
            for (int i = 0; i < 6 && next == _pose1; i++)
                next = bag[_rng.Next(bag.Length)];
            if (PinPose != "" && Enum.TryParse(PinPose, true, out Pose pin))
                next = pin;
            _pose1 = next;
            _poseAt = _t;
            _nextPose = _t + (next == Pose.Hair ? R(4.5f, 7f) : R(8f, 16f));
        }

        static float Ease(float w, bool on, float dt, float up, float down) => Mathf.MoveTowards(w, on ? 1f : 0f, dt / (on ? up : down));

        /// <summary>The lean of the pose she's in (degrees forward), a little more when she speaks or he's just flirted.</summary>
        float PoseLean()
        {
            if (Captured || !With)   // (her leans are the performer's own)
                return 0f;
            float a = _pose1 switch { Pose.Forearms => 27f, Pose.Chin => 25f, Pose.Rim => 13f, Pose.Hair => 6f, _ => 3f };
            return a + (Speaking ? 3f : 0f) + (_t < _closeUntil ? 6f : 0f);
        }
        float _closeUntil, _swayK;

        /// <summary>The lean itself: from the hips (they go back as the shoulders go forward), then the waist and ribs.</summary>
        void Lean(float dt, Vector3 fwd, Vector3 right)
        {
            float a = _leanS.Step(PoseLean(), 2.4f, 0.9f, dt);
            if (_hipsB == null)
                return;
            // (leaning there she's never still: her shoulders drift over her elbows, a turn, a tilt, slowly)
            _swayK = Mathf.MoveTowards(_swayK, !Captured && With ? 1f : 0f, dt / 1.5f);
            float s1 = Mathf.PerlinNoise(_t * 0.23f, 41.3f) - 0.5f, s2 = Mathf.PerlinNoise(_t * 0.19f, 53.9f) - 0.5f, s3 = Mathf.PerlinNoise(_t * 0.27f, 61.1f) - 0.5f;
            _spineF!.rotation = Quaternion.AngleAxis(_swayK * 15f * s1, Vector3.up) * Quaternion.AngleAxis(_swayK * 10f * s2, fwd) * Quaternion.AngleAxis(_swayK * 6f * s3, right) * _spineF.rotation;
            if (Mathf.Abs(a) < 0.05f)
                return;
            _hipsB.position += -fwd * (0.0042f * a) - Vector3.up * (0.0011f * a);
            _hipsB.rotation = Quaternion.AngleAxis(a * 0.45f, right) * _hipsB.rotation;
            _spineF!.rotation = Quaternion.AngleAxis(a * 0.35f, right) * _spineF.rotation;
            _chestF!.rotation = Quaternion.AngleAxis(a * 0.12f, right) * _chestF.rotation;   // (the back stays long: chest up, not hunched)
        }

        // ------------------------------------------------------------------ a step or two along the counter

        Vector3 _sideA, _sideB;
        float _side0, _side1, _sideY0, _sideY1;

        /// <summary>A short way along the counter, facing the same way at both ends: she doesn't turn her back on him to walk half a
        /// metre; she shifts along, facing him, a crossing step or two (her planted feet do it, Lilith.Body.cs).</summary>
        bool Sidles(WorkStep st)
        {
            if (!NewBody || st.Skip)
                return false;
            if (st.Kind == "act" || st.Kind == "prop")
                return false;
            float d = Flat(st.Pos - transform.position).magnitude;
            return d < 1.1f && Vector3.Angle(Flat(transform.forward), Flat(st.Fwd)) < 35f;
        }

        void BeginSidle(WorkStep st)
        {
            st.Kind = "sidle";
            _sideA = transform.position;
            _sideB = new Vector3(st.Pos.x, _sideA.y, st.Pos.z);
            _sideY0 = transform.eulerAngles.y;
            _sideY1 = Quaternion.LookRotation(Flat(st.Fwd)).eulerAngles.y;
            float need = 0.7f + 1.5f * Flat(_sideB - _sideA).magnitude;
            _side0 = _t;
            // (the last leg of a job: she's done when she's there; else on the job's clock)
            _side1 = st.Until < 0f || _steps.Count == 1 ? _t + (st.Until < 0f ? need : Mathf.Min(need, Mathf.Max(0.3f, st.Until - _t))) : Mathf.Max(_t + 0.2f, st.Until);
        }

        bool Sidle()
        {
            float u = Smooth(Mathf.Clamp01((_t - _side0) / Mathf.Max(1e-3f, _side1 - _side0)));
            transform.position = Vector3.Lerp(_sideA, _sideB, u);
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(_sideY0, _sideY1, u), 0f);
            return _t >= _side1;
        }

        // ------------------------------------------------------------------ no snaps

        sealed class Joint
        {
            public Transform B = null!;
            public Quaternion Raw, Out, Off = Quaternion.identity;
            public float Age = 9f, Last;
        }
        Joint[]? _joints;
        /// <summary>How often an arm's pose jumped and was carried over (tests, logs).</summary>
        public int Unsnapped { get; private set; }

        /// <summary>The last word on her arms: when what they should do jumps from one frame to the next (an action's end meeting a
        /// layer's start), the arm keeps where it was and goes over to it in a third of a second; whoever's layer it was.</summary>
        void Unsnap(float dt)
        {
            if (_joints == null)
            {
                var bs = new[] { _armR, _foreR, _hand, _armL, _foreL, _handL };
                if (Array.Exists(bs, b => b == null))
                    return;
                _joints = Array.ConvertAll(bs, b => new Joint { B = b!, Raw = b!.localRotation, Out = b!.localRotation });
                return;
            }
            if (_takeW > 0f)
            {
                foreach (var j in _joints)
                {
                    j.Raw = j.Out = j.B.localRotation;   // (a captured take blends itself)
                    j.Age = 9f;
                    j.Last = 9f;
                }
                return;
            }
            const float For = 0.38f;
            // (what she holds stays as level as the grip put it, whatever the arm does on its way)
            Quaternion hr = _propR != null ? _propR.transform.rotation : default, hl = _propL != null ? _propL.transform.rotation : default;
            float frames = Mathf.Max(1f, dt * 60f);
            foreach (var j in _joints)
            {
                var raw = j.B.localRotation;
                float d = Quaternion.Angle(raw, j.Raw) / frames;
                if (d > 9f && d > j.Last * 2.5f)
                {
                    j.Off = j.Out * Quaternion.Inverse(raw);
                    j.Age = 0f;
                    Unsnapped++;
                }
                j.Last = d;
                j.Raw = raw;
                j.Age += dt;
                if (j.Age < For)
                    j.B.localRotation = Quaternion.Slerp(j.Off, Quaternion.identity, Smooth(j.Age / For)) * raw;
                j.Out = j.B.localRotation;
            }
            if (_propR != null)
                _propR.transform.rotation = hr;
            if (_propL != null)
                _propL.transform.rotation = hl;
        }

        // ------------------------------------------------------------------ a look over her shoulder

        Vector3 _lastHim;
        float _himAt = -99f, _nextGlance, _glanceEnd = -1f;

        /// <summary>At work with her back to him: now and then she looks round at him over her shoulder, a second or so (null: not now).</summary>
        Vector3? Glance()
        {
            if (_target != null)
            {
                _lastHim = _target.position + Vector3.up * 1.5f;
                _himAt = _t;
            }
            bool work = _oneShot != "" && _oneShot != "walk";
            if (!work || _t - _himAt > 40f || _head == null)
            {
                _nextGlance = Mathf.Max(_nextGlance, _t + 1.1f);
                _glanceEnd = -1f;
                return null;
            }
            float off = Mathf.Abs(Vector3.SignedAngle(Flat(transform.forward), Flat(_lastHim - transform.position), Vector3.up));
            if (off < 70f)
                return null;
            if (_t >= _nextGlance)
            {
                _glanceEnd = _t + R(1.3f, 1.9f);
                _nextGlance = _glanceEnd + R(3.5f, 7f);
            }
            return _t < _glanceEnd ? _lastHim : (Vector3?)null;
        }

        // ------------------------------------------------------------------ her face at rest

        float _smileK, _smile, _nextNod = 6f;
        int[]? _restShapes;
        static readonly (string shape, float w)[] RestFace =
        {
            ("mouthSmileLeft", 0.16f), ("mouthSmileRight", 0.3f), ("mouthDimpleRight", 0.2f), ("cheekSquintRight", 0.15f), ("eyeSquintLeft", 0.2f), ("eyeSquintRight", 0.25f),
        };

        /// <summary>With him and not talking: the corner of a smile, one side more, coming and going, and heavy lids.</summary>
        void RestSmile(float dt, ref float blinkL, ref float blinkR)
        {
            if (!NewBody || _face == null)
                return;
            _restShapes ??= Array.ConvertAll(RestFace, r => Shape(r.shape));
            bool on = (With || _smiling) && !Speaking && _t >= _awayUntil;
            float want = on ? 0.55f + 0.65f * Mathf.PerlinNoise(_t * 0.11f, 31.7f) + (_t < _closeUntil ? 0.35f : 0f) : 0f;
            _smileK = Mathf.MoveTowards(_smileK, want, dt / 1.3f);
            if (_smileK > 0f || _smile > 0f)
                for (int i = 0; i < _restShapes.Length; i++)
                    if (_restShapes[i] >= 0 && !_spoke.Contains(_restShapes[i]) && !IsSet(_restShapes[i]))
                        _face.SetBlendShapeWeight(_restShapes[i], RestFace[i].w * _smileK * _blinkMax);
            _smile = _smileK;
            float lids = 0.24f * Mathf.Clamp01(_smileK);
            blinkL = Mathf.Max(blinkL, lids);
            blinkR = Mathf.Max(blinkR, lids);
            if (on && _t >= _nextNod)
            {
                _nodAt = _t;   // (listening: a slow nod now and then)
                _nextNod = _t + R(7f, 15f);
            }
        }

        /// <summary>How far her eyes turn past her face to what she's looking at (degrees): they get there first, and from a
        /// lowered chin they look up at him.</summary>
        Vector2 _eyeLead;
        void EyeLead(Vector3? at, float dt)
        {
            var want = Vector2.zero;
            if (at is Vector3 p && _head != null)
            {
                var f = _head.rotation * _faceAxis;
                var d = (p - (_head.position + f * 0.08f + Vector3.up * 0.06f)).normalized;
                Vector3 a = transform.InverseTransformDirection(f), b = transform.InverseTransformDirection(d);
                want.x = Mathf.Clamp(Mathf.DeltaAngle(Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg), -20f, 20f);
                want.y = Mathf.Clamp((Mathf.Asin(a.y) - Mathf.Asin(b.y)) * Mathf.Rad2Deg, -13f, 13f);
            }
            _eyeLead = Vector2.Lerp(_eyeLead, want, 1f - Mathf.Exp(-dt * 14f));
        }

        // ------------------------------------------------------------------ hands

        /// <summary>Both arms for the pose, over the carrying (Lilith.Body.cs).</summary>
        void PoseArms(float dt, bool freeR, bool freeL)
        {
            bool w = With;
            bool talk = Speaking && _t < _handAt + _handFor;
            _wFore = Ease(_wFore, w && _pose1 == Pose.Forearms, dt, 1.3f, 0.9f);
            _wChin = Ease(_wChin, w && _pose1 == Pose.Chin, dt, 1.4f, 0.9f);
            _wHair = Ease(_wHair, w && _pose1 == Pose.Hair, dt, 1.1f, 1.0f);
            _wRim = Ease(_wRim, w && _pose1 == Pose.Rim, dt, 1.2f, 0.9f);
            var fwd = Flat(transform.forward).normalized;
            var right = Vector3.Cross(Vector3.up, fwd);
            var on = transform.position + Vector3.up * (Top + 0.035f);
            float br = Mathf.Sin(_t * 1.36f), slow = Mathf.PerlinNoise(_t * 0.21f, 5.5f) - 0.5f;
            Vector3 lift = Vector3.zero;
            if (talk)
            {
                // (a hand opens as she speaks: up off the counter, turned over, and down again)
                float u = (_t - _handAt) / _handFor, k = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u));
                lift = Vector3.up * (0.11f * k) + fwd * (0.05f * k);
            }
            _talkK = Mathf.MoveTowards(_talkK, talk ? 1f : 0f, dt / 0.35f);
            if (freeR)
            {
                float f = Smooth(_wFore), c = Smooth(_wChin), h = Smooth(_wHair), m = Smooth(_wRim);
                Flat_(false, on + fwd * (0.47f + 0.02f * slow) + right * 0.03f + (_handLeft ? Vector3.zero : lift), (-right * 0.85f + fwd * 0.5f).normalized, f, right);
                ToChin(false, c, fwd, right);
                ToHair(false, h, fwd, right);
                // (the rim: a fingertip going slowly round where a glass would stand: the counter, a hand's breadth from him)
                float ang = _t * 0.9f;
                Flat_(false, on + fwd * (0.5f + 0.035f * Mathf.Sin(ang)) + right * (0.14f + 0.035f * Mathf.Cos(ang)) + (_handLeft ? Vector3.zero : lift), (fwd * 0.9f - right * 0.35f).normalized, m, right);
            }
            if (freeR && _wFore + _wChin + _wHair + _wRim > 0f)
                KeepOut(false, fwd, right);
            if (freeL)
            {
                float f = Smooth(Mathf.Max(_wFore, _wChin)), m = Smooth(Mathf.Max(_wRim, _wHair));
                Flat_(true, on + fwd * (0.39f - 0.015f * slow) - right * 0.05f + (_handLeft ? lift : Vector3.zero), (right * 0.9f + fwd * 0.35f).normalized, f, right);
                Flat_(true, on + fwd * 0.4f - right * 0.27f + (_handLeft ? lift : Vector3.zero), (fwd * 0.95f + right * 0.2f).normalized, m, right);
            }
        }
        float _talkK;

        /// <summary>After every pose: whatever the blend of them asks for, her hands and forearms stay outside her.</summary>
        void KeepOut(bool left, Vector3 fwd, Vector3 right)
        {
            var arm = left ? _armL : _armR;
            var fore = left ? _foreL : _foreR;
            var hand = left ? _handL : _hand;
            if (arm == null || fore == null || hand == null)
                return;
            var side = right * (left ? -1f : 1f);
            Quaternion a0 = arm.rotation, f0 = fore.rotation, h0 = hand.rotation;
            Vector3 elbow = fore.position, p = hand.position, dir = Vector3.forward;
            if (PalmFrame(RigOf(left)!, out _, out var fd, out _))
                dir = fd;
            bool moved = false;
            for (int i = 0; i < 8; i++)
            {
                var h = hand.position;
                var push = Outside(h, 0.04f, fwd);
                push += Outside(h + push + dir * 0.09f, 0.03f, fwd);
                push += Outside(h + push + dir * 0.15f, 0.015f, fwd);
                var mid = Outside(Vector3.Lerp(fore.position, h, 0.7f), 0.035f, fwd) + Outside(Vector3.Lerp(fore.position, h, 0.35f), 0.035f, fwd);
                if (push.sqrMagnitude < 1e-6f && mid.sqrMagnitude < 1e-6f)
                    break;
                moved = true;
                p += push + mid * 0.5f;
                elbow += mid * 1.5f + side * (mid.magnitude * 0.8f);
                (arm.rotation, fore.rotation, hand.rotation) = (a0, f0, h0);
                ArmIK(arm, fore, hand, p, elbow, 1f);
            }
            if (!moved)
                (arm.rotation, fore.rotation, hand.rotation) = (a0, f0, h0);
        }

        /// <summary>A hand resting at p, palm down, fingers along dir; the elbow low and out, on or by the counter.</summary>
        void Flat_(bool left, Vector3 p, Vector3 dir, float w, Vector3 right)
        {
            var arm = left ? _armL : _armR;
            var fore = left ? _foreL : _foreR;
            var hand = left ? _handL : _hand;
            if (w <= 0f || arm == null || fore == null || hand == null)
                return;
            var side = right * (left ? -1f : 1f);
            ArmIK(arm, fore, hand, p, arm.position + side * 0.42f - Vector3.up * 0.55f, w);
            bool mine = _handLeft == left;
            Turn(left, dir, Vector3.Slerp(Vector3.down, side * -0.8f + Vector3.up * 0.4f, mine ? _talkK * 0.8f : 0f), w);
            Relax(left, w, 0.35f, true);
        }

        /// <summary>Her chin on the back of her fingers: the hand under the jaw, the elbow down on the counter in front of her.</summary>
        void ToChin(bool left, float w, Vector3 fwd, Vector3 right)
        {
            if (w <= 0f || _head == null)
                return;
            // (by her face, not her body: the head may be turned to him)
            var face = _head.rotation * _faceAxis;
            var ff = Flat(face).normalized;
            var side = Vector3.Cross(Vector3.up, ff) * (left ? -1f : 1f);
            var chin = _head.position + face * 0.085f - (_head.rotation * _crownAxis) * 0.035f;
            var fingers = (-side * 0.85f + Vector3.up * 0.3f + ff * 0.25f).normalized;
            Raise(left, chin - fingers * 0.085f - Vector3.up * 0.022f + ff * 0.012f, fingers, (-ff * 0.35f - Vector3.up * 0.9f).normalized, w, 0.62f, fwd, right);
        }

        /// <summary>A strand of hair by her face, drawn down slowly through her fingers.</summary>
        void ToHair(bool left, float w, Vector3 fwd, Vector3 right)
        {
            if (w <= 0f || _head == null)
                return;
            var face = _head.rotation * _faceAxis;
            var ff = Flat(face).normalized;
            var side = Vector3.Cross(Vector3.up, ff) * (left ? -1f : 1f);
            float u = Mathf.Repeat((_t - _poseAt) / 3.6f, 1f), down = Smooth(Mathf.Clamp01(u / 0.8f)) - Smooth(Mathf.Clamp01((u - 0.8f) / 0.2f));
            var fingers = (Vector3.up * 0.8f - side * 0.4f + ff * 0.1f).normalized;
            var strand = _head.position + face * 0.085f + side * 0.085f + Vector3.up * (0.035f - 0.075f * down);
            Raise(left, strand - fingers * 0.13f + ff * 0.03f + side * 0.02f, fingers, (-side * 0.7f - ff * 0.6f).normalized, w, 0.55f, fwd, right);
        }

        /// <summary>A hand up to her face and down again: out in front of her on the way, never through her, the elbow out in front too.</summary>
        void Raise(bool left, Vector3 wrist, Vector3 fingers, Vector3 palm, float w, float curl, Vector3 fwd, Vector3 right)
        {
            var arm = left ? _armL : _armR;
            var fore = left ? _foreL : _foreR;
            var hand = left ? _handL : _hand;
            if (arm == null || fore == null || hand == null)
                return;
            var side = right * (left ? -1f : 1f);
            // (an arm doesn't fold flat: the hand stays a forearm's room out in front of the shoulder, also when she's turned her
            // face toward that side)
            var ds = wrist - arm.position;
            float df = Vector3.Dot(ds, fwd), off2 = ds.sqrMagnitude - df * df;
            wrist += fwd * Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, 0.21f * 0.21f - off2)) - df);
            float mid = Mathf.Sin(Mathf.PI * w);
            var p = Vector3.Lerp(hand.position, wrist, w) + fwd * (0.17f * mid) + side * (0.05f * mid);
            var way = Vector3.Slerp((hand.position - fore.position).normalized, fingers, w);
            for (int i = 0; i < 3; i++)
                p += Outside(p, 0.045f, fwd) + Outside(p + way * 0.09f, 0.035f, fwd) + Outside(p + way * 0.16f, 0.015f, fwd);
            // (the elbow swings out until the forearm is clear of her)
            var hint = arm.position - Vector3.up * 0.55f + fwd * 0.42f + side * 0.2f;
            Quaternion a0 = arm.rotation, f0 = fore.rotation, h0 = hand.rotation;
            for (int i = 0; i < 6; i++)
            {
                (arm.rotation, fore.rotation, hand.rotation) = (a0, f0, h0);
                ArmIK(arm, fore, hand, p, Vector3.Lerp(fore.position, hint, Mathf.Max(w, 0.35f)), 1f);
                Vector3 e = fore.position, h = hand.position;
                if ((Outside(Vector3.Lerp(e, h, 0.35f), 0.04f, fwd) + Outside(Vector3.Lerp(e, h, 0.7f), 0.035f, fwd)).sqrMagnitude < 1e-6f)
                    break;
                hint += side * 0.22f + fwd * 0.1f;
            }
            Turn(left, fingers, palm, w);
            Relax(left, w, curl);
        }

        /// <summary>Labs: he's here (no player needed); null: back to looking for one.</summary>
        public void LabWith(Transform? him)
        {
            _labHim = him;
            _target = him;
            if (_pts.Count == 0)
                _pts["lab"] = transform;
            _nextChore = float.MaxValue;
        }
        Transform? _labHim;
        /// <summary>Labs: the pose she's in, and how deep her right hand or forearm is inside her (m; 0 clear).</summary>
        public string LabPose => Captured ? _stand : _pose1.ToString();
        public string LabWeights => string.Format(System.Globalization.CultureInfo.InvariantCulture, "[fore {0:0.00} chin {1:0.00} hair {2:0.00} rim {3:0.00}]", _wFore, _wChin, _wHair, _wRim);
        public float LabDepth()
        {
            if (_hand == null || _foreR == null || _anim == null)
                return 0f;
            var fwd = Flat(transform.forward).normalized;
            var tip = _anim.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
            float d = 0f;
            foreach (var p in new[] { _hand.position, Vector3.Lerp(_foreR.position, _hand.position, 0.7f), tip != null ? Vector3.Lerp(_hand.position, tip.position, 0.5f) : _hand.position })
                d = Mathf.Max(d, Outside(p, 0f, fwd).magnitude);
            return d;
        }

        /// <summary>How far a ball at p has to move to be outside her: her trunk from the waist to the shoulders (deeper at the bust),
        /// her neck, her head.</summary>
        Vector3 Outside(Vector3 p, float r, Vector3 fwd)
        {
            if (_chestF == null || _neck == null || _head == null || _hipsB == null || _armR == null || _armL == null)
                return Vector3.zero;
            var neck = _neck.position;
            var sh = (_armR.position + _armL.position) * 0.5f;
            var across = (_armR.position - _armL.position).normalized;
            var front = Vector3.Cross(across, (neck - _hipsB.position).normalized).normalized;
            if (Vector3.Dot(front, fwd) < 0f)
                front = -front;
            var push = Vector3.zero;
            // the trunk: an oval round the line from her hips to between her shoulders
            var axis = sh - _hipsB.position;
            float along = Vector3.Dot(p - _hipsB.position, axis) / axis.sqrMagnitude;
            if (along > 0.2f && along < 1.12f)
            {
                float bust = Mathf.Exp(-Mathf.Pow((along - 0.72f) / 0.17f, 2f));
                var d = p - (_hipsB.position + axis * along);
                float x = Vector3.Dot(d, across), z = Vector3.Dot(d, front);
                float hx = 0.145f + r, hz = 0.095f + 0.075f * bust + r;
                float k = Mathf.Sqrt(x * x / (hx * hx) + z * z / (hz * hz));
                if (k < 1f && z > -0.05f)
                    push += front * (hz * Mathf.Sqrt(Mathf.Max(0f, 1f - x * x / (hx * hx))) - z);
            }
            // the neck and the head: a capsule and a ball
            var na = neck - Vector3.up * 0.02f;
            var nb = _head.position;
            float t = Mathf.Clamp01(Vector3.Dot(p - na, nb - na) / (nb - na).sqrMagnitude);
            push += Ball(p + push, Vector3.Lerp(na, nb, t), 0.062f + r, front);
            push += Ball(p + push, _head.position + (_head.rotation * _crownAxis) * 0.075f + (_head.rotation * _faceAxis) * 0.02f, 0.088f + r * 0.6f, front);
            return push;
        }

        static Vector3 Ball(Vector3 p, Vector3 c, float r, Vector3 front)
        {
            var d = p - c;
            float m = d.magnitude;
            return m >= r ? Vector3.zero : (m > 1e-3f ? (d / m + front * 0.6f).normalized : front) * (r - m);
        }

        /// <summary>Along the counter as she walks by it: the near hand trails on its top.</summary>
        void Trail(float dt, bool freeR, bool freeL)
        {
            bool on = false, left = false;
            Vector3 p = default, along = default;
            if (_walk != null && _t >= _walk.TA && _t < _walk.TB && _pts.TryGetValue("home", out var home))
            {
                var n = Flat(home.forward).normalized;
                along = Flat(transform.forward).normalized;
                float d = Vector3.Dot(home.position + n * 0.42f - transform.position, n);
                left = Vector3.Dot(Vector3.Cross(Vector3.up, along), n) < 0f;
                on = d > 0.2f && d < 0.8f && Mathf.Abs(Vector3.Dot(along, n)) < 0.6f && (left ? freeL : freeR);
                p = Flat(transform.position) + Vector3.up * (home.position.y + Top + 0.03f) + n * (d + 0.03f) - along * 0.06f;
            }
            _wTrail = Ease(_wTrail, on, dt, 0.5f, 0.5f);
            if (on)
                (_trailLeft, _trailP, _trailDir) = (left, p, along);
            if (_wTrail > 0f && (_trailLeft ? freeL : freeR))
                Flat_(_trailLeft, _trailP, (_trailDir * 0.8f + Vector3.Cross(Vector3.up, _trailDir) * (_trailLeft ? -0.35f : 0.35f)).normalized, Smooth(_wTrail), Vector3.Cross(Vector3.up, Flat(transform.forward).normalized));
        }
        bool _trailLeft;
        Vector3 _trailP, _trailDir;

        /// <summary>Turns a hand so its fingers point along `fingers` and its palm's normal toward `palm`; the forearm takes a share of
        /// the twist.</summary>
        void Turn(bool left, Vector3 fingers, Vector3 palm, float w)
        {
            var rig = RigOf(left);
            var fore = left ? _foreL : _foreR;
            if (rig == null || rig.Hand == null || fore == null || !PalmFrame(rig, out _, out var f0, out var n0))
                return;
            var along = (rig.Hand.position - fore.position).normalized;
            var q0 = Quaternion.FromToRotation(f0, fingers);
            float tw = Vector3.SignedAngle(Vector3.ProjectOnPlane(q0 * n0, fingers), Vector3.ProjectOnPlane(palm, fingers), fingers);
            var goal = Quaternion.AngleAxis(tw, fingers) * q0 * rig.Hand.rotation;
            fore.rotation = Quaternion.AngleAxis(Mathf.Clamp(tw, -100f, 100f) * 0.4f * w, along) * fore.rotation;
            rig.Hand.rotation = Quaternion.Slerp(rig.Hand.rotation, goal, w);
        }

        /// <summary>Soft fingers: each a little more bent than the one before it, the little finger most; k 0 (long) to 1 (a loose fist).</summary>
        void Relax(bool left, float w, float k, bool drum = false)
        {
            // (now and then her nails go down on the counter one after the other)
            float dr = drum ? Mathf.Repeat(_t + (left ? 6.5f : 0f), 13f) : 99f;
            var rig = RigOf(left);
            if (rig == null || !PalmFrame(rig, out _, out var f, out var n))
                return;
            for (int i = 1; i < 5; i++)
                for (int j = 0; j < 3; j++)
                    if (rig.Fingers[i][j] is Transform b)
                    {
                        var next = j < 2 ? rig.Fingers[i][j + 1] : rig.Fingers[i][3];
                        if (next == null)
                            continue;
                        var seg = (next.position - b.position).normalized;
                        // (the bend this joint should have come to, from the palm's plane)
                        float want = (8f + 9f * i * 0.5f) * (j + 1) * (0.35f + k * 1.7f);
                        if (dr < 1.5f && j == 0)
                            want -= 24f * Mathf.Max(0f, Mathf.Sin(Mathf.PI * 2f * (dr / 0.75f - (4 - i) * 0.14f))) * Mathf.Sin(Mathf.PI * dr / 1.5f);
                        var axis = Vector3.Cross(f, n).normalized;
                        float now = Vector3.SignedAngle(f, Vector3.ProjectOnPlane(seg, axis), axis);
                        b.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(now, Mathf.Min(want, 165f)) * w, axis) * b.rotation;
                    }
        }

        // ------------------------------------------------------------------ the face

        /// <summary>Which way her face points in the head bone's own axes, from the avatar's T-pose.</summary>
        void FaceAxes()
        {
            _faceSetUp = true;
            if (_anim == null || _head == null)
                return;
            var by = new Dictionary<string, Quaternion>(StringComparer.Ordinal);
            foreach (var b in _anim.avatar.humanDescription.skeleton)
                by[b.name] = b.rotation;
            var q = Quaternion.identity;
            bool ok = true;
            for (var t = _head; t != null && t != _anim.transform; t = t.parent)
            {
                if (!by.TryGetValue(t.name, out var r)) { ok = false; break; }
                q = r * q;
            }
            if (!ok)
                q = Quaternion.Inverse(_anim.transform.rotation) * _head.rotation;   // (no T-pose to read: as she stands now)
            _faceAxis = Quaternion.Inverse(q) * Vector3.forward;
            _crownAxis = Quaternion.Inverse(q) * Vector3.up;
            Debug.Log("lilith: face axis " + _faceAxis + (ok ? " (T-pose)" : " (stance)"));
        }

        /// <summary>
        /// Her gaze: the face aimed at (yaw, pitch) in her own frame, on springs; the neck takes the first part, the head the rest;
        /// its roll is hers too (level, plus the slow tilt), so a leaning body never hangs her head. w: how much of it (the clip's
        /// own head comes through for the rest).
        /// </summary>
        void Gaze(float yaw, float pitch, float w, float speed, float dt)
        {
            if (!_faceSetUp)
                FaceAxes();
            if (_head == null)
                return;
            float a = _t - _nodAt, b = _t - _noAt;
            if (a < 1.5f)
                pitch += 9f * Mathf.Sin(Mathf.PI * 2f * a / 1.5f) * Mathf.Sin(Mathf.PI * a / 1.5f);
            if (b < 2.4f)
                yaw += 11f * Mathf.Sin(Mathf.PI * 2f * b / 1.2f) * Mathf.Sin(Mathf.PI * b / 2.4f);
            // (never a stare: a slow wander of a degree or two, and now and then a look away and back)
            yaw += 3.2f * (Mathf.PerlinNoise(_t * 0.33f, 1.7f) - 0.5f);
            pitch += 2.6f * (Mathf.PerlinNoise(_t * 0.29f, 8.2f) - 0.5f);
            _lookYaw = _lookYawS.Step(yaw, speed, 0.82f, dt);
            _lookPitch = _lookPitchS.Step(pitch, speed * 0.9f, 0.85f, dt);
            _gazeW = Mathf.MoveTowards(_gazeW, w, dt / 0.8f);
            var dir = transform.rotation * Quaternion.Euler(_lookPitch, _lookYaw + _hipsYaw, 0f) * Vector3.forward;
            float tilt = -5f * _stance.X + 7f * (Mathf.PerlinNoise(_t * 0.12f, 0.4f) - 0.5f) + _lookYaw * 0.05f + (With && _pose1 == Pose.Chin ? 7f * Smooth(_wChin) : 0f);
            for (int i = 0; i < 2; i++)
            {
                var bone = i == 0 ? _neck : _head;
                if (bone == null)
                    continue;
                var now = _head.rotation * _faceAxis;
                var q = Quaternion.FromToRotation(now, dir);
                q.ToAngleAxis(out float ang, out var ax);
                if (ang > 180f) ang -= 360f;
                ang = Mathf.Clamp(ang, -85f, 85f) * (i == 0 ? 0.45f : 1f) * _gazeW;
                bone.rotation = Quaternion.AngleAxis(ang, ax) * bone.rotation;
            }
            var f = _head.rotation * _faceAxis;
            var level = Vector3.ProjectOnPlane(Vector3.up, f);
            if (level.sqrMagnitude > 0.05f)
            {
                float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(_head.rotation * _crownAxis, f), level, f) - tilt;
                _head.rotation = Quaternion.AngleAxis(Mathf.Clamp(Mathf.DeltaAngle(0f, roll), -45f, 45f) * 0.9f * _gazeW, f) * _head.rotation;
            }
        }
        float _gazeW = 0.4f;

        /// <summary>A line's action, done with herself instead of a gesture clip. True: done here.</summary>
        bool Poised(string action)
        {
            if (!NewBody || !Chatting())
                return false;
            if (Captured)
                return Told(action);   // (Lilith.Chat.cs)
            void Hand(float at, float dur)
            {
                _handAt = _t + at;
                _handFor = dur;
                _handLeft = _rng.NextDouble() < 0.4;
            }
            switch (action)
            {
                case "kiss":   // (lean_in: closer; a kiss blown only now and then)
                    _closeUntil = _t + _lineDur + 2.5f;
                    if (_rng.NextDouble() < 0.25)
                        return false;
                    _pose1 = _rng.NextDouble() < 0.5 ? Pose.Forearms : Pose.Chin;
                    _nextPose = _t + _lineDur + R(5f, 9f);
                    return true;
                case "nod": case "sarcastic_nod":
                    _nodAt = _t + 0.15f;
                    Hand(0.4f, 1.3f);
                    return true;
                case "shake":
                    _noAt = _t + 0.1f;
                    if (_pose1 != Pose.Hip)
                    {
                        _pose1 = Pose.Hip;   // (she straightens up to refuse)
                        _nextPose = _t + _lineDur + R(4f, 7f);
                    }
                    return true;
                case "look_away":
                    _awayUntil = _t + 1.4f;
                    return true;
                case "talk":
                    Hand(R(0.1f, 0.5f), Mathf.Clamp(_lineDur * 0.6f, 1.1f, 2.4f));
                    return true;
            }
            return false;
        }
        float _awayUntil;
    }
}
