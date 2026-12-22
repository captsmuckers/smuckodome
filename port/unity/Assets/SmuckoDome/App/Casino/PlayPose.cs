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
        Vector3 _tip, _butt, _bridge, _hand, _aim;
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

        /// <summary>A dart held up at the eye: where the hand is, where it's going.</summary>
        public void Dart(Vector3 hand, Vector3 aim, float draw)
        {
            _kind = 2;
            _hand = hand;
            _aim = aim;
            _draw = draw;
            _asked = 0.12f;
        }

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
        readonly List<Renderer> _hats = new List<Renderer>();

        void HeadOff()
        {
            if (Headless || _wasHeadless)
                foreach (var b in new[] { B(HumanBodyBones.Head), _body.Rig?.Bone("Head") })
                    if (b != null)
                        b.localScale = Headless ? Vector3.one * 0.0001f : Vector3.one;   // (every frame: the plain character's clips set it back)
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
            Point(lh, lf, d, w * 0.8f);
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

        /// <summary>The hand turned so its fingers run along d.</summary>
        static void Point(Transform hand, Transform fore, Vector3 d, float w)
        {
            var now = (hand.position - fore.position).normalized;
            hand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, d), w) * hand.rotation;
        }

        void AtOche(float w, Transform ra, Transform rf, Transform rh, Transform la)
        {
            var to = (_aim - _hand).normalized;
            var flat = Vector3.ProjectOnPlane(to, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, flat);
            Bend(7f, flat, flat, to, w);
            Arm(ra, rf, rh, _hand, (-Vector3.up + right * 0.45f + flat * 0.25f).normalized, w);
            // the hand laid back, its fingers up and forward round the barrel
            var tips = Fingers(to);
            Point(rh, rf, tips, w);
            Curl(rh, tips, to, w);
            MissRight = Vector3.Distance(rh.position, _hand);
        }

        /// <summary>The way the fingers point in a dart hand going there.</summary>
        public static Vector3 Fingers(Vector3 to) => (to * 0.62f + Vector3.up * 0.78f).normalized;
        /// <summary>From the wrist to the pinch of thumb and fingers (m).</summary>
        public const float Pinch = 0.105f;

        /// <summary>The fingertips brought together at the pinch: each finger's end bones turned toward it.</summary>
        void Curl(Transform hand, Vector3 tips, Vector3 to, float w)
        {
            var at = hand.position + tips * Pinch;
            foreach (var (a, b) in new[] { (HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate), (HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate),
                (HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate), (HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate) })
                if (B(a) is Transform p && B(b) is Transform q)
                {
                    var now = (q.position - p.position).normalized;
                    var want = (at - p.position).normalized;
                    p.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, want), w * 0.75f) * p.rotation;
                }
        }
    }
}
