using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Her body (2026-12-21, the owner on take 8: "stiff and awkward... especially when she turns. She moves like a robot").
    /// Why she read as one: a turn rotated the whole model, feet and all, like a statue on a plate; nothing posed the arm that
    /// carried a glass, so it hung from the walk clip and the wrist was wrenched level under it; and every part ran on the
    /// same clock. This layer stands between the clip and the hands, every frame:
    /// <list type="bullet">
    /// <item><b>Turns run down the body</b>: eyes and head lead, the ribcage follows, the pelvis (the model's own yaw) after
    /// it, the feet last: they stay planted where they are and step round one at a time (<see cref="Feet"/>).</item>
    /// <item><b>Weight</b>: she stands on one hip, not between her feet: the pelvis slides over the standing leg and tips,
    /// the ribs tip back against it, the head tilts; she changes side every few seconds, and onto the standing foot in a step.</item>
    /// <item><b>Carrying</b>: a glass is carried at rib height, elbow close, on a loose spring: it lags a turn, sways with her
    /// walk, settles after it; the drink leans a few degrees with it (<see cref="Carry"/>). The forearm turns the palm to the
    /// glass, not the wrist alone.</item>
    /// <item><b>The free hand</b> goes to her hip while she stands with a glass or waits.</item>
    /// </list>
    /// Presentation only: where she is, when she arrives and when the drink leaves her hand are the server's, as before.
    /// </summary>
    public sealed partial class Lilith
    {
        /// <summary>A critically / under-damped spring on a value.</summary>
        struct Spring
        {
            public float X, V;
            public float Step(float to, float w, float z, float dt)
            {
                // (small steps: stable at any frame rate)
                int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
                float h = dt / n;
                for (int i = 0; i < n; i++)
                {
                    V += (w * w * (to - X) - 2f * z * w * V) * h;
                    X += V * h;
                }
                return X;
            }
        }

        struct Spring3
        {
            public Vector3 X, V;
            public Vector3 Step(Vector3 to, float w, float z, float dt)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
                float h = dt / n;
                for (int i = 0; i < n; i++)
                {
                    V += (w * w * (to - X) - 2f * z * w * V) * h;
                    X += V * h;
                }
                return X;
            }
        }

        /// <summary>A turn's parts as shares of its time: when each starts and how long it takes.</summary>
        static float HeadU(float u) => Smooth(Mathf.Clamp01(u / 0.55f));
        static float ChestU(float u) => Smooth(Mathf.Clamp01((u - 0.1f) / 0.72f));
        static float HipsU(float u) => Smooth(Mathf.Clamp01((u - 0.2f) / 0.8f));

        /// <summary>How far ahead of her pelvis her head and ribs are in the turn under way (degrees; Stroll sets them).</summary>
        float _headLead, _chestLead;
        Spring _chestYawS, _headYawS, _stance, _hipOnTurn;
        float _stanceTo = 1f, _nextStance = 2f;
        Transform? _hipsB;
        float _bodyW;

        sealed class Foot
        {
            public Transform Thigh = null!, Shin = null!, Ankle = null!;
            public Vector3 Pos, From, To;
            public Quaternion Rot, RotFrom, RotTo;
            public float StepT = -1f, StepFor;
            public bool Set;
        }
        readonly Foot _fR = new Foot(), _fL = new Foot();
        float _footW;

        bool BodyReady()
        {
            if (_hipsB != null)
                return true;
            if (_anim == null || !_anim.isHuman || _thighR == null || _thighL == null || _shinR == null || _shinL == null || _footR == null || _footL == null)
                return false;
            _hipsB = _anim.GetBoneTransform(HumanBodyBones.Hips);
            (_fR.Thigh, _fR.Shin, _fR.Ankle) = (_thighR, _shinR, _footR);
            (_fL.Thigh, _fL.Shin, _fL.Ankle) = (_thighL, _shinL, _footL);
            return _hipsB != null;
        }

        /// <summary>After the clip and the knees: weight, ribs, feet.</summary>
        void Body(float dt)
        {
            FlowBones();
            if (!BodyReady() || _spineF == null || _chestF == null)
                return;
            var up = Vector3.up;
            var fwd = Flat(transform.forward).normalized;
            var right = Vector3.Cross(up, fwd);
            bool moving = _walk != null && _t >= _walk.TA && _t < _walk.TB;
            Anticipate();

            // ---- weight: on one hip, changing now and then; onto the standing foot while the other steps
            if (_t >= _nextStance)
            {
                _stanceTo = _stanceTo > 0f ? -R(0.7f, 1f) : R(0.7f, 1f);
                _nextStance = _t + R(4f, 9f);
            }
            float own = 1f - Smooth(Mathf.Max(_takeW, Mathf.Max(_counterW, _ownStance)));   // (a captured take has its own weight, ribs and feet)
            float to = _fR.StepT >= 0f ? -1f : _fL.StepT >= 0f ? 1f : _stanceTo;   // (+ = over the right foot)
            if (With)
                to *= _pose1 == Pose.Forearms ? 0.75f : 1f;
            if (moving)
                // (the catwalk: her weight goes well over each standing foot, the lower one)
                to = Mathf.Clamp((_fL.Ankle.position.y - _fR.Ankle.position.y) / 0.09f, -1f, 1f) * 0.6f;
            float st = _stance.Step(to, _fR.StepT >= 0f || _fL.StepT >= 0f ? 6f : moving ? 9f : 2.6f, 0.85f, dt);

            // where her feet want to be: the clip's, before the pelvis moves over them
            Vector3 cr = _fR.Ankle.position, cl = _fL.Ankle.position;
            Quaternion rr = _fR.Ankle.rotation, rl = _fL.Ankle.rotation;

            float br = Mathf.Sin(_t * Mathf.PI * 2f / 4.6f);
            Lean(dt, fwd, right);
            st *= own;
            _hipsB!.position += right * (0.042f * st) - up * (0.012f * Mathf.Abs(st));
            _hipsB.rotation = Quaternion.AngleAxis(5.5f * st, fwd) * _hipsB.rotation;   // (the standing hip up and out)

            // ---- the ribs: ahead of the pelvis in a turn, trailing a little and settling after it; tipped back over the hip
            float cy = _chestYawS.Step(_chestLead, 9f, 0.6f, dt);
            float roll = -7.5f * st;
            _spineF.rotation = Quaternion.AngleAxis(cy * 0.45f, up) * Quaternion.AngleAxis(roll * 0.55f, fwd) * _spineF.rotation;
            _chestF.rotation = Quaternion.AngleAxis(cy * 0.55f, up) * Quaternion.AngleAxis(roll * 0.45f, fwd) * Quaternion.AngleAxis(-1.6f * br - 2f, right) * _chestF.rotation;

            // ---- the feet
            moving |= _take != null;
            _footW = Mathf.MoveTowards(_footW, moving ? 0f : 1f, dt / (moving ? 0.22f : 0.3f));
            float sinceTurn = _walk != null && !moving ? 1f : 0f;
            Step(_fR, _fL, cr, rr, dt, moving, sinceTurn);
            Step(_fL, _fR, cl, rl, dt, moving, sinceTurn);
            Plant(_fR, cr, rr, fwd, moving);
            Plant(_fL, cl, rl, fwd, moving);
        }

        /// <summary>The end of a job, a walk next: before she turns, a look back over her shoulder (her head, then a little of her
        /// ribs), at him if he's there; the turn's own curves take over from it.</summary>
        void Anticipate()
        {
            if (_walk != null)
            {
                float u = (_t - _walk.T0) / Mathf.Max(1e-4f, _walk.TA - _walk.T0);
                float keep = _back * Mathf.Clamp01(1f - u * 1.6f);
                if (Mathf.Abs(keep) > Mathf.Abs(_headLead))
                    _headLead = keep;
                if (Mathf.Abs(keep * 0.25f) > Mathf.Abs(_chestLead) && u < 0.6f)
                    _chestLead = keep * 0.25f;
                if (u >= 1f)
                    _back = 0f;
                return;
            }
            _back = 0f;
            _headLead = _chestLead = 0f;
            if (_steps.Count < 2 || _steps[0].Kind != "act" || _steps[0].Until < 0f || _steps[1].Walk is not WalkSpec w || w.Path.Count < 2)
                return;
            float left = _steps[0].Until - _t;
            if (left > BackFor)
                return;
            float to = Vector3.SignedAngle(Flat(transform.forward), Flat(w.Path[1] - w.Path[0]), Vector3.up);
            if (Mathf.Abs(to) < 60f)
                return;
            _back = Mathf.Sign(to) * 68f * Smooth(Mathf.Clamp01((BackFor - left) / (BackFor * 0.7f)));
            _headLead = _back;
            _chestLead = _back * 0.25f;
        }
        float _back;
        /// <summary>How long before a turn the look over her shoulder starts (s).</summary>
        const float BackFor = 0.9f;

        /// <summary>One foot: stays where it stands; when its place has moved away far enough (she's turning over it) and the
        /// other one stands, it lifts, goes to where its place will be, and comes down.</summary>
        void Step(Foot f, Foot other, Vector3 at, Quaternion rot, float dt, bool moving, float turning)
        {
            if (moving || !f.Set)
            {
                f.Set = !moving;
                f.StepT = -1f;
                f.Pos = at;
                f.Rot = rot;
                return;
            }
            if (f.StepT >= 0f)
            {
                f.StepT += dt;
                float u = Mathf.Clamp01(f.StepT / f.StepFor);
                // (where it's going is updated on the way: it lands on its place, not where that was)
                f.To = Vector3.Lerp(f.To, Predict(at, f.StepFor - f.StepT), 0.25f);
                f.RotTo = Quaternion.Slerp(f.RotTo, PredictRot(rot, f.StepFor - f.StepT), 0.25f);
                float s = Smooth(u);
                f.Pos = Vector3.Lerp(f.From, f.To, s) + Vector3.up * (0.055f * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)));
                f.Rot = Quaternion.Slerp(f.RotFrom, f.RotTo, s);
                if (u >= 1f)
                    f.StepT = -1f;
                return;
            }
            float off = Flat(at - f.Pos).magnitude, ang = Quaternion.Angle(rot, f.Rot);
            bool far = off > 0.13f || ang > (turning > 0f ? 38f : 28f);
            bool must = off > 0.3f || ang > 75f;
            if (!far || (other.StepT >= 0f && !must))
                return;
            // (the foot on the side she turns to opens first)
            if (!must && Flat(other.Ankle.position - other.Pos).magnitude > off + 0.05f)
                return;
            f.StepT = 0f;
            f.StepFor = 0.42f;
            f.From = f.Pos;
            f.RotFrom = f.Rot;
            f.To = Predict(at, f.StepFor);
            f.RotTo = PredictRot(rot, f.StepFor);
        }

        /// <summary>The model's yaw `ahead` seconds from now in the turn under way, less its yaw now.</summary>
        float YawAhead(float ahead)
        {
            var r = _walk;
            if (r == null)
                return 0f;
            float yaw = transform.eulerAngles.y;
            if (_t < r.TA)
                return Mathf.DeltaAngle(yaw, Mathf.LerpAngle(r.Yaw0, r.Yaw1, HipsU((_t + ahead - r.T0) / Mathf.Max(1e-4f, r.TA - r.T0))));
            if (_t >= r.TB)
                return Mathf.DeltaAngle(yaw, Mathf.LerpAngle(r.Yaw1, _yawEnd, HipsU((_t + ahead - r.TB) / Mathf.Max(1e-4f, r.T1 - r.TB))));
            return 0f;
        }

        Vector3 Predict(Vector3 at, float ahead) => transform.position + Quaternion.AngleAxis(YawAhead(Mathf.Max(0f, ahead)), Vector3.up) * (at - transform.position);
        Quaternion PredictRot(Quaternion rot, float ahead) => Quaternion.AngleAxis(YawAhead(Mathf.Max(0f, ahead)), Vector3.up) * rot;

        void Plant(Foot f, Vector3 at, Quaternion rot, Vector3 fwd, bool moving)
        {
            float w = _footW;
            var goal = moving ? at : Vector3.Lerp(at, f.Pos, w);
            var grot = moving ? rot : Quaternion.Slerp(rot, f.Rot, w);
            // (never past the leg's reach: the knee stays soft)
            float len = Vector3.Distance(f.Thigh.position, f.Shin.position) + Vector3.Distance(f.Shin.position, f.Ankle.position);
            var v = goal - f.Thigh.position;
            if (v.magnitude > len * 0.997f)
                goal = f.Thigh.position + v.normalized * (len * 0.997f);
            var toe = Flat(grot * Quaternion.Inverse(rot) * fwd);
            var hint = f.Thigh.position + (toe.sqrMagnitude > 1e-4f ? Vector3.Slerp(fwd, toe.normalized, 0.5f) : fwd) * 0.8f - Vector3.up * 0.4f;
            LegIK(f.Thigh, f.Shin, f.Ankle, goal, hint);
            f.Ankle.rotation = grot;
        }

        static void LegIK(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            Vector3 ap = a.position;
            float ab = Vector3.Distance(ap, b.position), bc = Vector3.Distance(b.position, c.position);
            var at = target - ap;
            float d = Mathf.Clamp(at.magnitude, Mathf.Abs(ab - bc) + 1e-3f, ab + bc - 1e-4f);
            var dir = at.normalized;
            // (the knee keeps the clip's side where it has one, else the hint's)
            var own = Vector3.ProjectOnPlane(b.position - Vector3.Lerp(ap, c.position, ab / (ab + bc)), dir);
            var pole = Vector3.ProjectOnPlane(hint - ap, dir).normalized;
            if (own.magnitude > 0.02f)
                pole = Vector3.Slerp(pole, own.normalized, 0.4f);
            float cos = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2f * ab * d), -1f, 1f);
            var knee = ap + dir * (ab * cos) + pole * (ab * Mathf.Sqrt(1f - cos * cos));
            a.rotation = Quaternion.FromToRotation(b.position - ap, knee - ap) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, ap + dir * d - b.position) * b.rotation;
        }

        // ------------------------------------------------------------------ carrying

        sealed class CarryArm
        {
            public float W;
            public Spring3 Hand, Lean;
            public Vector3 LastRoot, LastV;
            public bool Set;
        }
        readonly CarryArm _cR = new CarryArm(), _cL = new CarryArm();

        /// <summary>The clip's own business with this hand: pouring, shaking, wiping, polishing, reaching.</summary>
        bool Working => _oneShot != "" && _oneShot != "walk";

        void Arms(float dt)
        {
            if (_hipsB == null || _anim == null)
                return;
            if (_armR == null)
            {
                _armR = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _foreR = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _armL = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _foreL = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _chestBone = _anim.GetBoneTransform(HumanBodyBones.Chest);
                _spineBone = _anim.GetBoneTransform(HumanBodyBones.Spine);
            }
            if (Captured)
            {
                HeldArms(dt);   // (carrying: the performer's own arms, Lilith.Take.cs)
                return;
            }
            bool r = Glass(_propR, _modelR) && !Working, l = Glass(_propL, _modelL) && !Working;
            Carry(_cR, false, r, _armR, _foreR, _hand, dt);
            Carry(_cL, true, l, _armL, _foreL, _handL, dt);
            // the free hand on her hip: standing with a glass in the other, or in that pose
            bool freeR = _propR == null && !Working && !Busy(false), freeL = _propL == null && !Working && !Busy(true);
            bool still = _walk == null && freeL && (r || With && _pose1 == Pose.Hip || !With && _steps.Count == 0 && _stance.X < -0.2f);
            _hipW = Mathf.MoveTowards(_hipW, still ? 1f : 0f, dt / 0.9f);
            HandOnHip(Smooth(_hipW));
            Trail(dt, freeR, freeL);
            PoseArms(dt, freeR, freeL);
        }
        float _hipW;

        static bool Glass(GameObject? g, string model) => g != null && model != "bar/rag" && model != "card";

        bool Busy(bool left)
        {
            foreach (var g in _goals)
                if (g.Left == left && _t > g.T0 - 0.3f && _t < g.T2)
                    return true;
            return false;
        }

        void Carry(CarryArm c, bool left, bool on, Transform? arm, Transform? fore, Transform? hand, float dt)
        {
            if (arm == null || fore == null || hand == null || _chestF == null)
                return;
            c.W = Mathf.MoveTowards(c.W, on ? 1f : 0f, dt / (on ? 0.7f : 0.45f));
            if (c.W <= 0f)
            {
                c.Set = false;
                return;
            }
            float s = left ? -1f : 1f;
            // her ribs' own front: the glass goes with them, not with the model's yaw
            var shoulders = _armR!.position - _armL!.position;
            var cright = Flat(shoulders).normalized;
            var cfwd = Vector3.Cross(cright, Vector3.up);
            var mid = (_armR.position + _armL.position) * 0.5f;
            bool walking = _walk != null && _t >= _walk.TA && _t < _walk.TB;
            // rib height, a forearm in front, a little outside her middle; a breath and a slow drift, never still
            float drift = Mathf.PerlinNoise(_t * 0.35f, left ? 3.1f : 7.7f) - 0.5f, drift2 = Mathf.PerlinNoise(_t * 0.27f, left ? 13.1f : 17.7f) - 0.5f;
            var want = mid + cright * (s * (0.2f + 0.05f * drift)) + cfwd * (0.31f + 0.05f * drift2) + Vector3.up * (-0.3f + 0.035f * drift);
            // the spring runs in the frame that moves with her, so walking doesn't leave it behind for good; what it keeps is
            // the turns, the steps and the stops
            var root = transform.position;
            if (!c.Set)
            {
                c.Set = true;
                c.Hand = new Spring3 { X = hand.position };
                c.Lean = default;
                c.LastRoot = root;
                c.LastV = Vector3.zero;
            }
            var move = root - c.LastRoot;
            c.LastRoot = root;
            c.Hand.X += move * 0.94f;
            var p = c.Hand.Step(want, 7.5f, 0.62f, dt);
            // (close enough to stay an arm: never more than 14 cm behind)
            var lag = Vector3.ClampMagnitude(p - want, 0.14f);
            c.Hand.X = p = want + lag;
            // the drink leans the way it's being pulled, and swings back
            var acc = dt > 1e-4f ? (c.Hand.V - c.LastV) / dt : Vector3.zero;
            c.LastV = c.Hand.V;
            var lean = c.Lean.Step(Vector3.ClampMagnitude(Flat(acc) * 0.018f + Flat(c.Hand.V) * -0.12f, 0.2f), 9f, 0.45f, dt);
            float w = Smooth(c.W);
            var hint = arm.position - Vector3.up * 0.5f + cright * (s * 0.1f) - cfwd * 0.16f;
            var clipRot = hand.rotation;
            ArmIK(arm, fore, hand, p, hint, w);
            // the hand in line with the forearm, a little dropped; the palm to the glass, the forearm sharing the turn
            var rig = RigOf(left);
            if (rig != null && PalmFrame(rig, out _, out var fd, out _))
            {
                var along = (hand.position - fore.position).normalized;
                var aim = (along * 0.9f + cfwd * 0.25f - cright * (s * 0.28f)).normalized;
                hand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(fd, aim), w) * hand.rotation;
                if (PalmFrame(rig, out _, out _, out var n))
                {
                    var face = Vector3.ProjectOnPlane(-cright * s + Vector3.up * 0.12f, along).normalized;
                    float tw = Vector3.SignedAngle(Vector3.ProjectOnPlane(n, along), face, along) * w;
                    fore.rotation = Quaternion.AngleAxis(tw * 0.5f, along) * fore.rotation;
                    // (the forearm's half carried the hand round too: the hand does the other half)
                    hand.rotation = Quaternion.AngleAxis(tw * 0.5f, along) * hand.rotation;
                }
            }
            if (left) _leanL = lean * w; else _leanR = lean * w;
        }
        /// <summary>How the carried drinks lean now (world, level: metres sideways per metre up).</summary>
        Vector3 _leanR, _leanL;

        void HandOnHip(float w)
        {
            if (w <= 0f || _armL == null || _foreL == null || _handL == null || _hipsB == null || _thighL == null || _thighR == null)
                return;
            var side = (_thighL.position - _thighR.position).normalized;
            var front = Vector3.Cross(Vector3.up, side) * -1f;
            if (Vector3.Dot(front, transform.forward) < 0f)
                front = -front;
            var hip = _thighL.position + side * 0.11f + Vector3.up * 0.135f + front * 0.015f;
            var hint = _armL.position + side * 0.6f - front * 0.35f - Vector3.up * 0.25f;
            ArmIK(_armL, _foreL, _handL, hip, hint, w);
            var rig = RigOf(true);
            if (rig == null || !PalmFrame(rig, out _, out var fd, out var n))
                return;
            // fingers forward and down over the hip bone, the palm on it
            var wantF = (front * 0.75f - Vector3.up * 0.6f - side * 0.15f).normalized;
            var q = Quaternion.FromToRotation(fd, wantF);
            var n1 = q * n;
            var wantN = Vector3.ProjectOnPlane(-side, wantF).normalized;
            q = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(n1, wantF), wantN, wantF), wantF) * q;
            _handL.rotation = Quaternion.Slerp(Quaternion.identity, q, w) * _handL.rotation;
        }
    }
}
