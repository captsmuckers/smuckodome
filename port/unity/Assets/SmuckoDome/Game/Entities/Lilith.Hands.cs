using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Her hands put things down (2026-12-20, the owner: "drinks just appear on the bar"; nothing may appear without her hand
    /// putting it there). A set-down is a hand goal on her own clock: from <c>T0</c> the hand reaches, comes in from just
    /// above the spot and lowers onto it by <c>T1</c> (the contact: what she holds is handed to the counter there, exactly
    /// where her hand put it), then lifts off and goes back to the clip by <c>T2</c>. A two-bone arm solve (shoulder, elbow,
    /// wrist; the elbow out and down) moves the hand so the held thing's grip lands on the spot, the hand keeps the clip's
    /// rotation, the weight eases in and out (smoothstep) and the chest leans in a little when the spot is far. Client-side
    /// presentation only: the server's timing (the release, the walks) is untouched.
    /// </summary>
    public sealed partial class Lilith
    {
        sealed class HandGoal
        {
            public bool Left;
            /// <summary>Where the held thing's grip (or, with nothing held, the palm) goes at the contact (world).</summary>
            public Vector3 Spot;
            public float T0, T1, T2;
            public Action? OnContact;
            /// <summary>After the contact the hand goes with the thing this fast for a moment (a drink sent sliding), world m/s.</summary>
            public Vector3 Push;
            public bool Contacted;
            /// <summary>A hold, not a set-down: the hand rests on the spot from T0 to T2 (eased in and out), nothing handed over.</summary>
            public bool Hold;
            /// <summary>The grip's offset from the hand when the goal started (world, held thing) and the lift after contact.</summary>
            public Vector3 Grip;
        }

        readonly List<HandGoal> _goals = new List<HandGoal>();
        Transform? _armR, _foreR, _armL, _foreL, _chestBone, _spineBone;
        /// <summary>The most she leans in from the waist for a far set-down (degrees).</summary>
        public const float MaxLean = 38f;
        /// <summary>How high above the spot the hand comes in before it lowers (m), and how far it lifts off after.</summary>
        public const float ApproachH = 0.12f, LiftH = 0.1f;
        /// <summary>How long her hand goes with a drink she sends sliding (s).</summary>
        public const float PushMax = 0.22f;
        public static float PushFor => NewBody ? 0.3f : 0.12f;
        /// <summary>How long her fingers stay on it before the hand comes away (s).</summary>
        public const float Linger = 0.3f;
        /// <summary>Set-downs done (labs, shots).</summary>
        public int SetDowns { get; private set; }

        /// <summary>A set-down: reach from t0, contact at t1 (onContact runs then), hand off and back to the clip by t2 (her
        /// clock). The spot is where the held thing's bottom goes (world); its grip lands h * 0.4 above (its holding point).</summary>
        public void SetDown(bool left, Vector3 bottom, float t0, float t1, float t2, Action? onContact, Vector3 push = default)
        {
            var held = left ? _propL : _propR;
            float h = held != null ? PropHeight(left ? _modelL : _modelR) : 0f;
            float at = held != null ? GripAt(left ? _modelL : _modelR) : 0f;
            _goals.Add(new HandGoal { Left = left, Spot = bottom + Vector3.up * (h * at), T0 = t0, T1 = Mathf.Max(t1, t0 + 0.05f), T2 = Mathf.Max(t2, t1 + 0.05f), OnContact = onContact, Push = push });
        }

        /// <summary>Both hands resting on the counter's top in front of her (a lean), from t0 to t1 (her clock), eased.</summary>
        public void HoldCounter(float t0, float t1)
        {
            _goals.RemoveAll(g => g.Hold);
            foreach (bool left in new[] { false, true })
            {
                var spot = transform.position + Flat(transform.forward).normalized * 0.4f + Vector3.up * 1.12f + transform.right * (left ? -0.24f : 0.24f);
                _goals.Add(new HandGoal { Left = left, Spot = spot, T0 = t0, T1 = t0, T2 = Mathf.Max(t1, t0 + 1.3f), Hold = true });
            }
        }

        /// <summary>After the clip (and the knees), before the grips: every active hand goal.</summary>
        void Hands()
        {
            if (_goals.Count == 0 || _anim == null || !_anim.isHuman)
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
            for (int i = _goals.Count - 1; i >= 0; i--)
            {
                var g = _goals[i];
                if (_t >= g.T2)
                {
                    if (!g.Contacted && !g.Hold)
                        Contact(g);
                    _goals.RemoveAt(i);
                    continue;
                }
                if (_t < g.T0)
                    continue;
                var arm = g.Left ? _armL : _armR;
                var fore = g.Left ? _foreL : _foreR;
                var hand = g.Left ? _handL : _hand;
                if (arm == null || fore == null || hand == null)
                    continue;
                var held = g.Left ? _propL : _propR;
                // where the hand must be for the grip to be on target (the held thing hangs from the hand)
                var grip = held != null ? held.transform.position - hand.position : Vector3.zero;
                if (!g.Contacted)
                    g.Grip = grip;
                float w;
                Vector3 target;
                if (g.Hold)
                {
                    w = Smooth(Mathf.Clamp01((_t - g.T0) / 0.6f)) * Smooth(Mathf.Clamp01((g.T2 - _t) / 0.6f));
                    target = g.Spot;
                }
                else if (_t < g.T1)
                {
                    float s = Mathf.InverseLerp(g.T0, g.T1, _t);
                    if (!NewBody)
                    {
                        w = Smooth(Mathf.Clamp01(s / 0.55f));                 // (the reach: weight in over the first half)
                        target = g.Spot + Vector3.up * (ApproachH * (1f - Smooth(Mathf.InverseLerp(0.45f, 1f, s))));   // (then down onto the spot)
                    }
                    else
                    {
                    w = Smooth(Mathf.Clamp01(s / 0.8f));                  // (the reach: weight in most of the way)
                    float lower = Smooth(Mathf.InverseLerp(0.3f, 1f, s));  // (over and down onto the spot in one arc, from her side)
                    target = g.Spot + Vector3.up * (ApproachH * Mathf.Sin(Mathf.PI * 0.5f * (1f - lower)))
                        + (transform.right * (g.Left ? -0.07f : 0.07f) - transform.forward * 0.06f) * (1f - lower);
                    }
                }
                else
                {
                    float s = Mathf.InverseLerp(g.T1, g.T2, _t);
                    // (a drink sent sliding: the hand goes with it for PushFor seconds, then lifts off and lets it run)
                    float pushT = Mathf.Min(_t - g.T1, PushFor);
                    float lift = Mathf.InverseLerp(g.T1 + (g.Push == Vector3.zero ? (NewBody ? Linger : 0f) : PushFor), g.T2, _t);
                    w = 1f - Smooth(lift);
                    target = g.Spot + Vector3.ClampMagnitude(g.Push * pushT, PushMax) + Vector3.up * (LiftH * Smooth(Mathf.Clamp01(lift * 1.6f)));
                }
                var handTarget = target - g.Grip;
                // she leans in from the waist (spine and chest, up to MaxLean) when the spot is further than a relaxed arm
                // reaches: over the counter to where the drink goes out is ~0.9 m from her feet
                float reach = (Vector3.Distance(arm.position, fore.position) + Vector3.Distance(fore.position, hand.position)) * 0.9f;
                float far = Vector3.Distance(arm.position, handTarget) - reach;
                float lean = Mathf.Clamp(far * 180f, 0f, MaxLean) * w;
                _lastLean = lean;
                _lastFar = far;
                if (lean > 0.1f)
                {
                    if (_spineBone != null)
                        _spineBone.rotation = Quaternion.AngleAxis(lean * 0.55f, transform.right) * _spineBone.rotation;
                    if (_chestBone != null)
                        _chestBone.rotation = Quaternion.AngleAxis(lean * 0.45f, transform.right) * _chestBone.rotation;
                    // (her face doesn't go down with it: she leans to him, not over the glass)
                    if (NewBody && _neck != null)
                        _neck.rotation = Quaternion.AngleAxis(-lean * 0.5f, transform.right) * _neck.rotation;
                    if (NewBody && _head != null)
                        _head.rotation = Quaternion.AngleAxis(-lean * 0.45f, transform.right) * _head.rotation;
                }
                var side = transform.right * (g.Left ? -1f : 1f);
                var hint = arm.position + side * 0.35f - transform.up * 0.35f - transform.forward * 0.15f;
                ArmIK(arm, fore, hand, handTarget, hint, w);
                if (!g.Hold && !g.Contacted && _t >= g.T1)
                    Contact(g);   // (after the solve: the thing leaves her hand where the hand put it)
            }
        }

        /// <summary>The last set-down's miss: the held thing's grip from its spot at the contact (m; -1 nothing held).</summary>
        public float LastSetDownMiss { get; private set; } = -1f;
        float _lastLean, _lastFar;

        void Contact(HandGoal g)
        {
            g.Contacted = true;
            SetDowns++;
            var held = g.Left ? _propL : _propR;
            LastSetDownMiss = held != null ? Vector3.Distance(held.transform.position, g.Spot) : -1f;
            Debug.Log("lilith: set-down " + (g.Left ? "left" : "right") + " " + SetDowns + " miss " + (LastSetDownMiss < 0f ? "-" : (LastSetDownMiss * 100f).ToString("0.0") + " cm")
                + (_t > g.T1 + 0.1f ? " (late)" : "") + " lean " + _lastLean.ToString("0") + " deg");
            g.OnContact?.Invoke();
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);

        /// <summary>Two-bone solve: the wrist toward target (blended by w), the elbow on the hint's side; the hand keeps its
        /// world rotation from the clip.</summary>
        static void ArmIK(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint, float w)
        {
            if (w <= 0.001f)
                return;
            var handRot = c.rotation;
            Vector3 ap = a.position;
            float ab = Vector3.Distance(ap, b.position), bc = Vector3.Distance(b.position, c.position);
            var tgt = Vector3.Lerp(c.position, target, w);
            var at = tgt - ap;
            float d = Mathf.Clamp(at.magnitude, 1e-3f, ab + bc - 1e-3f);
            var dir = at.normalized;
            var pole = Vector3.ProjectOnPlane(hint - ap, dir);
            if (pole.sqrMagnitude < 1e-6f)
                pole = Vector3.ProjectOnPlane(b.position - ap, dir);
            pole.Normalize();
            float cosA = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2f * ab * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            var elbow = ap + dir * (ab * cosA) + pole * (ab * sinA);
            a.rotation = Quaternion.FromToRotation(b.position - ap, elbow - ap) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, ap + dir * d - b.position) * b.rotation;
            c.rotation = handRot;
        }
    }
}
