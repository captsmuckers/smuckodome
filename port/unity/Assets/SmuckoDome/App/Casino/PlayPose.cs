using System.Collections.Generic;
using SmuckoDome.Game.Entities;
using UnityEngine;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// A body playing pool or darts, as every screen draws it (2026-12-22): over whatever its clips do, the last thing before the frame. On
    /// the avatar's own bones when it wears one (its arms aren't the plain character's, so a hand put right on that one would miss here),
    /// else on the plain character's. Whoever wants the pose says so every frame; it eases in, and out when nobody asks.
    /// </summary>
    [DefaultExecutionOrder(960)]   // (after AvatarSkin has the clip's pose on the avatar)
    public sealed class PlayPose : MonoBehaviour
    {
        PlayerBody _body = null!;
        float _w, _asked;
        int _kind;   // 1 the cue, 2 a dart
        Vector3 _tip, _butt, _bridge, _aim;
        float _draw;
        /// <summary>(labs) how far each hand ended up from where it should hold.</summary>
        public float MissLeft, MissRight;
        public float Weight => _w;

        public static PlayPose On(PlayerBody p)
        {
            var x = p.GetComponent<PlayPose>();
            if (x == null)
            {
                x = p.gameObject.AddComponent<PlayPose>();
                x._body = p;
            }
            return x;
        }

        public void Cue(Vector3 tip, Vector3 butt, Vector3 bridge, bool stroke)
        {
            _kind = 1;
            _tip = tip;
            _butt = butt;
            _bridge = bridge;
            _asked = 0.12f;
        }

        /// <summary>A dart, up to throw: along `aim`; draw 0..1 the forearm back, let 0..1 forward after it's gone. hand: null as everyone else
        /// sees it (a level upper arm, the forearm swinging); else where my own hand is in my own picture. held: the dart, put between
        /// thumb and fingers wherever they end up.</summary>
        public void Dart(Vector3 aim, float draw, float let, Vector3? hand, Transform? held)
        {
            _kind = 2;
            _aim = aim;
            _draw = draw;
            _let = let;
            _own = hand;
            _held = held;
            _asked = 0.12f;
        }
        float _let;
        Vector3? _own;
        Transform? _held;
        /// <summary>Where the dart is held now (world).</summary>
        public Vector3 Grip;

        static readonly Dictionary<HumanBodyBones, string> Plain = new Dictionary<HumanBodyBones, string>
        {
            [HumanBodyBones.Hips] = "Hips", [HumanBodyBones.Spine] = "Spine", [HumanBodyBones.Chest] = "Chest", [HumanBodyBones.UpperChest] = "UpperChest",
            [HumanBodyBones.Neck] = "Neck", [HumanBodyBones.Head] = "Head", [HumanBodyBones.LeftUpperArm] = "LeftArm", [HumanBodyBones.LeftLowerArm] = "LeftForeArm",
            [HumanBodyBones.LeftHand] = "LeftHand", [HumanBodyBones.RightUpperArm] = "RightArm", [HumanBodyBones.RightLowerArm] = "RightForeArm", [HumanBodyBones.RightHand] = "RightHand",
            [HumanBodyBones.LeftUpperLeg] = "LeftUpLeg", [HumanBodyBones.LeftLowerLeg] = "LeftLeg", [HumanBodyBones.LeftFoot] = "LeftFoot",
            [HumanBodyBones.RightUpperLeg] = "RightUpLeg", [HumanBodyBones.RightLowerLeg] = "RightLeg", [HumanBodyBones.RightFoot] = "RightFoot",
        };

        Transform? B(HumanBodyBones b)
        {
            var rig = _body.Rig;
            if (rig == null)
                return null;
            return rig.Skin != null ? rig.Skin.Bone(b) : Plain.TryGetValue(b, out var n) ? rig.Bone(n) : null;
        }

        /// <summary>My own body as my own eyes see it (at my head): no head on it.</summary>
        public bool Headless;
        bool _wasHeadless;
        readonly Dictionary<Transform, Vector3> _boneAt = new Dictionary<Transform, Vector3>();
        readonly List<Renderer> _hats = new List<Renderer>();

        void HeadOff()
        {
            if (Headless || _wasHeadless)
                foreach (var b in new[] { B(HumanBodyBones.Neck), B(HumanBodyBones.Head), _body.Rig?.Bone("Head") })
                    if (b != null)
                    {
                        // small, and pulled back into the chest: hair and collar hang half on the neck, and would stretch to a head that has
                        // shrunk where it is, across my eyes (every frame: the plain character's clips set it back)
                        if (Headless)
                        {
                            if (!_boneAt.ContainsKey(b))
                                _boneAt[b] = b.localPosition;
                            b.localScale = Vector3.one * 0.0001f;
                            b.localPosition = Vector3.zero;
                        }
                        else
                        {
                            b.localScale = Vector3.one;
                            if (_boneAt.TryGetValue(b, out var at))
                                b.localPosition = at;
                        }
                    }
            if (!Headless)
                _boneAt.Clear();
            if (Headless == _wasHeadless)
                return;
            _wasHeadless = Headless;
            foreach (var r in _hats)
                if (r != null)
                    r.enabled = true;
            _hats.Clear();
            if (Headless && _body.Rig != null)
                foreach (var a in _body.Rig.GetComponentsInChildren<WearAnchor>())
                    foreach (var r in a.GetComponentsInChildren<Renderer>())
                        if (r.enabled)
                        {
                            r.enabled = false;
                            _hats.Add(r);
                        }
        }

        void OnDisable()
        {
            Headless = false;
            if (_body != null)
                HeadOff();
        }

        void LateUpdate()
        {
            HeadOff();
            float dt = Time.deltaTime > 0f ? Time.deltaTime : 1f / 60f;
            _asked -= dt;
            _w = Mathf.MoveTowards(_w, _asked > 0f ? 1f : 0f, dt * 4f);
            if (_w <= 0f || _kind == 0)
                return;
            Apply(_w * _w * (3f - 2f * _w));
        }

        /// <summary>Now (labs, and once a frame).</summary>
        public void Apply(float w)
        {
            Transform? la = B(HumanBodyBones.LeftUpperArm), lf = B(HumanBodyBones.LeftLowerArm), lh = B(HumanBodyBones.LeftHand),
                ra = B(HumanBodyBones.RightUpperArm), rf = B(HumanBodyBones.RightLowerArm), rh = B(HumanBodyBones.RightHand), hips = B(HumanBodyBones.Hips);
            if (la == null || lf == null || lh == null || ra == null || rf == null || rh == null || hips == null)
                return;
            if (_kind == 1)
                OverCue(w, la, lf, lh, ra, rf, rh, hips);
            else
                AtOche(w, ra, rf, rh, la);
        }

        /// <summary>The spine bent by so many degrees in all toward `lean` (flat), shared down its bones; the head turned back to look along
        /// `see` (it looked along `was`).</summary>
        void Bend(float deg, Vector3 lean, Vector3 was, Vector3 see, float w)
        {
            var axis = Vector3.Cross(Vector3.up, lean).normalized;
            var parts = new[] { (HumanBodyBones.Spine, 0.45f), (HumanBodyBones.Chest, 0.35f), (HumanBodyBones.UpperChest, 0.2f) };
            float sum = 0f;
            foreach (var (b, k) in parts)
                if (B(b) != null)
                    sum += k;
            foreach (var (b, k) in parts)
                if (B(b) is Transform t)
                    t.rotation = Quaternion.AngleAxis(deg * k / Mathf.Max(sum, 0.01f) * w, axis) * t.rotation;
            var now = Quaternion.AngleAxis(deg * w, axis) * was;
            var back = Quaternion.FromToRotation(now, Vector3.Slerp(was, see, w));
            foreach (var (b, k) in new[] { (HumanBodyBones.Neck, 0.45f), (HumanBodyBones.Head, 1f) })
                if (B(b) is Transform t)
                {
                    if (b == HumanBodyBones.Neck)
                    {
                        var part = Quaternion.Slerp(Quaternion.identity, back, k);
                        t.rotation = part * t.rotation;
                        back = back * Quaternion.Inverse(part);
                    }
                    else
                        t.rotation = back * t.rotation;
                }
        }

        void OverCue(float w, Transform la, Transform lf, Transform lh, Transform ra, Transform rf, Transform rh, Transform hips)
        {
            var d = (_tip - _butt).normalized;
            var flat = Vector3.ProjectOnPlane(d, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, flat);
            var face = Vector3.ProjectOnPlane(_body.Rig!.Holder.forward, Vector3.up).normalized;
            // the hips back a little, the feet left where they are
            Transform? ll = B(HumanBodyBones.LeftFoot), rl = B(HumanBodyBones.RightFoot);
            Vector3 fl = ll != null ? ll.position : default, fr = rl != null ? rl.position : default;
            Quaternion ql = ll != null ? ll.rotation : default, qr = rl != null ? rl.rotation : default;
            Vector3 hold = _butt + d * 0.24f, want = _bridge - d * 0.02f, between = Vector3.Lerp(hold, want, 0.55f);
            var over2 = Vector3.ProjectOnPlane(between - hips.position, Vector3.up);
            var lean = over2.magnitude > 0.25f ? Vector3.Slerp(flat, over2.normalized, Mathf.InverseLerp(0.25f, 0.6f, over2.magnitude)) : flat;
            lean = Vector3.ProjectOnPlane(lean, Vector3.up).normalized;
            hips.position += (-lean * 0.08f - Vector3.up * 0.05f) * w;
            // bent until the shoulders are about 25 cm over the cue, further if the cue is further off
            var sh = (la.position + ra.position) * 0.5f;
            float over = sh.y - between.y, torso = Mathf.Max(0.25f, sh.y - hips.position.y);
            float bend = Mathf.Acos(Mathf.Clamp(1f - (over - 0.26f) / torso, 0.12f, 1f)) * Mathf.Rad2Deg;
            bend = Mathf.Clamp(Mathf.Max(bend, Mathf.Asin(Mathf.Clamp01((over2.magnitude - 0.25f) / torso)) * Mathf.Rad2Deg), 0f, 80f);
            Bend(bend, lean, face, (flat - Vector3.up * 0.22f).normalized, w);
            if (ll != null && rl != null)
            {
                Leg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, ll, fl + (face * 0.16f - Vector3.Cross(Vector3.up, face) * 0.04f) * w, ql, face);
                Leg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, rl, fr + (-face * 0.14f + Vector3.Cross(Vector3.up, face) * 0.05f) * w, qr, face);
            }
            // the bridge as far toward the ball as the arm goes; the other hand near the butt, moving with the cue
            float al = (lf.position - la.position).magnitude + (lh.position - lf.position).magnitude;
            var left = Along(want, la.position, al, d) + Vector3.up * 0.012f - right * 0.035f;   // (the wrist to the left of the cue: it runs over the thumb)
            float ar = (rf.position - ra.position).magnitude + (rh.position - rf.position).magnitude;
            if (Vector3.Distance(hold, ra.position) > ar * 0.97f)
                hold = Along(hold, ra.position, ar, d);
            Arm(la, lf, lh, left, (-Vector3.up * 0.4f - right).normalized, w);
            Arm(ra, rf, rh, hold + Vector3.up * 0.03f, (Vector3.up * 0.9f - flat * 0.5f + right * 0.35f).normalized, w);
            MissLeft = Off(lh.position);
            MissRight = Off(rh.position);
            // the bridge hand flat on the cloth, fingers toward the ball; the other round the butt, hanging from it
            Hand(lh, true, (d - right * 0.25f - Vector3.up * 0.12f).normalized, -Vector3.up, w);
            Flex(true, w, 10f, 24f, 14f);
            Hand(rh, false, (-Vector3.up + d * 0.15f).normalized, -right, w);
            Flex(false, w, 62f, 78f, 45f);
        }

        float Off(Vector3 p)
        {
            var d = (_tip - _butt).normalized;
            return Vector3.Cross(p - _butt, d).magnitude;
        }

        /// <summary>The place on the cue nearest `want` that a shoulder at `s` with an arm this long can hold.</summary>
        Vector3 Along(Vector3 want, Vector3 s, float arm, Vector3 d)
        {
            float reach = arm * 0.97f, t = Vector3.Dot(want - _butt, d), m = Vector3.Dot(s - _butt, d);
            float off = Vector3.Cross(s - _butt, d).magnitude;
            float room = off < reach ? Mathf.Sqrt(reach * reach - off * off) : 0f;
            return _butt + d * Mathf.Clamp(t, m - room, m + room);
        }

        void Leg(HumanBodyBones a, HumanBodyBones b, Transform foot, Vector3 at, Quaternion rot, Vector3 fwd)
        {
            var ta = B(a);
            var tb = B(b);
            if (ta == null || tb == null)
                return;
            RigIk.IkWorld(ta, tb, foot, at, fwd, 0.05f, 0.999f);
            foot.rotation = rot;
        }

        static void Arm(Transform a, Transform b, Transform c, Vector3 at, Vector3 pole, float w)
        {
            Quaternion qa = a.localRotation, qb = b.localRotation;
            RigIk.IkWorld(a, b, c, at, pole, 0.02f, 0.999f);
            if (w < 1f)
            {
                a.localRotation = Quaternion.Slerp(qa, a.localRotation, w);
                b.localRotation = Quaternion.Slerp(qb, b.localRotation, w);
            }
        }

        void AtOche(float w, Transform ra, Transform rf, Transform rh, Transform la)
        {
            var flat = Vector3.ProjectOnPlane(_aim - ra.position, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, flat);
            Bend(5f, flat, flat, (_aim - ra.position).normalized, w);
            Vector3 to;
            if (_own is Vector3 at)
            {
                to = (_aim - at).normalized;
                Arm(ra, rf, rh, at - Fingers(to) * 0.09f, (-Vector3.up + right * 0.5f).normalized, w);
                MissRight = 0f;
            }
            else
            {
                // the upper arm level at the board and still; the forearm up from it: back beside the ear, then through
                Quaternion qa = ra.localRotation, qb = rf.localRotation;
                RigIk.Turn(ra, rf.position - ra.position, flat + right * 0.30f - Vector3.up * 0.05f);
                float a = Mathf.Lerp(Mathf.Lerp(14f, -38f, _draw), 82f, _let);
                RigIk.Turn(rf, rh.position - rf.position, Quaternion.AngleAxis(a, right) * Vector3.up);
                ra.localRotation = Quaternion.Slerp(qa, ra.localRotation, w);
                rf.localRotation = Quaternion.Slerp(qb, rf.localRotation, w);
                to = (_aim - rh.position).normalized;
                MissRight = Mathf.Abs(Vector3.Dot((rf.position - ra.position).normalized, Vector3.up));   // (how far from level)
            }
            var f = _own == null && _let > 0.4f ? (to + Vector3.up * 0.25f).normalized : Fingers(to);
            Hand(rh, false, f, (-right * 0.85f + to * 0.35f).normalized, w);
            // thumb and two fingers on the barrel, the others folded away
            foreach (var n in new[] { 0, 1 })
                Finger(false, n, w, 34f - 22f * _let, 58f - 40f * _let, 30f - 22f * _let);
            foreach (var n in new[] { 2, 3 })
                Finger(false, n, w, 78f, 88f, 50f);
            var pinch = Pinched(rh, f, -right);
            Thumb(false, pinch, w);
            Grip = pinch;
            if (_held != null && _held.gameObject.activeSelf)
                _held.SetPositionAndRotation(pinch + to * 0.058f, Quaternion.LookRotation(to));
        }

        /// <summary>The way the fingers point in a dart hand going there.</summary>
        static Vector3 Fingers(Vector3 to) => (to * 0.5f + Vector3.up * 0.86f).normalized;

        /// <summary>Between the tips of the first two fingers and the thumb.</summary>
        Vector3 Pinched(Transform hand, Vector3 f, Vector3 palm)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var b in new[] { HumanBodyBones.RightIndexDistal, HumanBodyBones.RightMiddleDistal })
                if (B(b) is Transform t)
                {
                    var up = t.parent != null ? (t.position - t.parent.position) : Vector3.zero;
                    sum += t.position + up * 0.6f;
                    n++;
                }
            return n > 0 ? sum / n + palm * 0.006f : hand.position + f * 0.1f + palm * 0.03f;
        }

        // ------------------------------------------------------------------ hands

        static readonly HumanBodyBones[,] FingersOf =
        {
            { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal },
            { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
            { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
            { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
            { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
            { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
            { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
            { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
        };

        /// <summary>The way the palm faces (null: this body has no such fingers).</summary>
        Vector3? Palm(bool left, Transform hand)
        {
            var a = B(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            var b = B(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal) ?? B(left ? HumanBodyBones.LeftRingProximal : HumanBodyBones.RightRingProximal);
            if (a == null || b == null)
                return null;
            var n = Vector3.Cross(a.position - hand.position, b.position - hand.position).normalized;
            return left ? n : -n;
        }

        /// <summary>The hand turned: its fingers along f, its palm toward p.</summary>
        void Hand(Transform hand, bool left, Vector3 f, Vector3 p, float w)
        {
            var m = B(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            if (m == null || !(Palm(left, hand) is Vector3 now))
                return;
            var r = Quaternion.LookRotation(f, Vector3.ProjectOnPlane(p, f)) * Quaternion.Inverse(Quaternion.LookRotation((m.position - hand.position).normalized, now));
            hand.rotation = Quaternion.Slerp(Quaternion.identity, r, w) * hand.rotation;
        }

        /// <summary>One finger's three joints (0 the first finger .. 3 the little one) straightened, then bent toward the palm by so many degrees.</summary>
        void Finger(bool left, int n, float w, float a, float b, float c)
        {
            int k = (left ? 0 : 4) + n;
            var hand = B(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform? p = B(FingersOf[k, 0]), q = B(FingersOf[k, 1]), r = B(FingersOf[k, 2]);
            if (hand == null || p == null || q == null || r == null || !(Palm(left, hand) is Vector3 palm))
                return;
            var m = B(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var f = m != null ? (m.position - hand.position).normalized : (p.position - hand.position).normalized;
            var axis = Vector3.Cross(f, palm).normalized;
            void Set(Transform j, Transform next, float deg)
            {
                var want = Quaternion.AngleAxis(deg, axis) * f;
                j.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(next.position - j.position, want), w) * j.rotation;
            }
            Set(p, q, a);
            Set(q, r, a + b);
            r.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.AngleAxis(c, axis), w) * r.rotation;
        }

        void Flex(bool left, float w, float a, float b, float c)
        {
            for (int n = 0; n < 4; n++)
                Finger(left, n, w, a, b, c);
        }

        /// <summary>The thumb laid to a point.</summary>
        void Thumb(bool left, Vector3 at, float w)
        {
            foreach (var (a, b) in left ? new[] { (HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate), (HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal) }
                : new[] { (HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate), (HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal) })
                if (B(a) is Transform j && B(b) is Transform k)
                    j.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(k.position - j.position, at - j.position), w * 0.9f) * j.rotation;
        }
    }
}
