using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// How she holds things (2026-12-20, the owner: "the glass is clipping through her hand when walking"; "when cleaning, the
    /// glass and towel are held wrong"). Each frame, after the clip, her IK and the set-downs:
    /// <list type="bullet">
    /// <item>A glass, cup, mug, bottle or the shaker stands upright (or tips with her hand while she pours) with its side
    /// against her palm, never through it: each item has a profile (its radius up its height, <see cref="Profiles"/>) and a
    /// grip height; the item sits as close to the palm as the profile allows (a stemmed glass: the palm by the stem, clear
    /// of the bowl), her wrist turns so the palm faces it (carried, the palm faces sideways, never down on the rim), and each
    /// finger joint, then the thumb's, curls in until it touches the item's surface: the fingers wrap it.</item>
    /// <item>The rag: flat under her palm on the counter while she wipes (her hand held on the counter's top, palm down);
    /// bunched in her fist otherwise; drying or polishing a glass, the bunched rag in her right hand is pressed against the
    /// glass in her left and goes round it with her hand.</item>
    /// <item>A check every frame (<see cref="GripCheck"/>): how far any finger or palm point is inside the held item's
    /// profile. Logged when the item leaves her hand.</item>
    /// </list>
    /// Presentation only (this client): the server's timing and the set-down spots are as before.
    /// </summary>
    public sealed partial class Lilith
    {
        /// <summary>An item's shape for the grip: (y as a fraction of its height, radius m) up its axis, and the grip height.</summary>
        sealed class Profile
        {
            public readonly (float Y, float R)[] Pts;
            public readonly float At;
            /// <summary>How far below level the thumb lies across it (a fraction of its length; negative: above).</summary>
            public float Dip = 0.18f;
            public Profile(float at, params (float, float)[] pts) { At = at; Pts = pts; }

            public float RadiusAt(float frac)
            {
                if (frac <= Pts[0].Y)
                    return Pts[0].R;
                for (int i = 1; i < Pts.Length; i++)
                    if (frac <= Pts[i].Y)
                        return Mathf.Lerp(Pts[i - 1].R, Pts[i].R, Mathf.InverseLerp(Pts[i - 1].Y, Pts[i].Y, frac));
                return Pts[Pts.Length - 1].R;
            }
        }

        /// <summary>The bar kit's things at their real heights (<see cref="PropHeight"/>): stemmed glasses are held by the stem,
        /// tumblers, mugs and cups by the body, bottles low on the body.</summary>
        static readonly Dictionary<string, Profile> Profiles = new Dictionary<string, Profile>
        {
            // (measured from the kit's meshes at her game size: Editor/LilithKnee.GripProfiles, 2026-12-20)
            ["bar/flute"] = new Profile(0.27f, (0f, 0.047f), (0.04f, 0.047f), (0.08f, 0.004f), (0.45f, 0.004f), (0.55f, 0.014f), (0.65f, 0.022f), (0.75f, 0.023f), (1f, 0.019f)) { Dip = -0.15f },
            ["bar/wine"] = new Profile(0.24f, (0f, 0.046f), (0.04f, 0.046f), (0.08f, 0.005f), (0.48f, 0.005f), (0.56f, 0.04f), (0.7f, 0.063f), (0.85f, 0.066f), (1f, 0.05f)),
            ["bar/cocktail"] = new Profile(0.45f, (0f, 0.03f), (0.1f, 0.016f), (0.2f, 0.031f), (0.3f, 0.037f), (0.4f, 0.033f), (0.5f, 0.027f), (0.6f, 0.027f), (0.7f, 0.048f), (0.8f, 0.05f), (0.9f, 0.045f), (1f, 0.04f)),
            ["bar/glass"] = new Profile(0.42f, (0f, 0.034f), (1f, 0.045f)),
            ["bar/beer"] = new Profile(0.42f, (0f, 0.034f), (1f, 0.045f)),
            ["bar/beer_dark"] = new Profile(0.42f, (0f, 0.034f), (1f, 0.045f)),
            ["bar/whisky"] = new Profile(0.45f, (0f, 0.045f), (1f, 0.052f)),
            ["bar/shot"] = new Profile(0.5f, (0f, 0.016f), (1f, 0.021f)),
            ["bar/cup"] = new Profile(0.5f, (0f, 0.035f), (1f, 0.0425f)),   // (the body: the handle stands out on one side)
            ["bar/mug"] = new Profile(0.5f, (0f, 0.05f), (1f, 0.052f)),
            ["bar/bottle"] = new Profile(0.32f, (0f, 0.028f), (0.7f, 0.028f), (0.8f, 0.009f), (1f, 0.008f)),
            ["bar/beer_bottle"] = new Profile(0.3f, (0f, 0.035f), (0.5f, 0.035f), (0.6f, 0.03f), (0.7f, 0.018f), (0.8f, 0.015f), (1f, 0.018f)),
            ["lab_bottle"] = new Profile(0.32f, (0f, 0.028f), (0.7f, 0.028f), (0.8f, 0.009f), (1f, 0.008f)),
            ["bar/shaker"] = new Profile(0.45f, (0f, 0.034f), (0.4f, 0.045f), (1f, 0.049f)),
            ["bar/rag"] = new Profile(0.5f, (0f, 0.032f), (1f, 0.032f)),   // (bunched in her fist)
        };

        static readonly Profile DefaultProfile = new Profile(0.42f, (0f, 0.04f), (1f, 0.04f));

        static Profile ProfileOf(string model) => Profiles.TryGetValue(model, out var p) ? p : DefaultProfile;

        /// <summary>Where on its height the hand holds it (a fraction): a set-down's spot is its bottom plus this.</summary>
        public static float GripAt(string model) => model == "card" ? 0.5f : ProfileOf(model).At;

        /// <summary>Palm and finger thickness from the bone line to the skin (m), and the overlap tolerated (m).</summary>
        public const float PalmSkin = 0.016f, FingerSkin = 0.0085f, GripTol = 0.005f;
        /// <summary>Labs: every item's thumb dip overridden (--thumb-dip=; NaN: each item's own).</summary>
        static readonly float ThumbDip = LabFloat("--thumb-dip=", float.NaN);

        static float LabFloat(string key, float dflt)
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (a.StartsWith(key, StringComparison.Ordinal) && float.TryParse(a.Substring(key.Length), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v))
                    return v;
            return dflt;
        }

        sealed class HandRig
        {
            public Transform? Hand;
            public Transform?[][] Fingers = new Transform?[5][];   // thumb, index, middle, ring, little: proximal..distal, tip
            public float Weight;
            /// <summary>The hand-led pose (hand-local) for a pour, kept up to date while upright.</summary>
            public Vector3 LedPos;
            public Quaternion LedRot = Quaternion.identity;
            public bool LedSet;
            public int Frames, Bad, AllFrames, AllBad;
            /// <summary>Which part was furthest inside, per frame over the tolerance (labs).</summary>
            public readonly Dictionary<string, int> Parts = new Dictionary<string, int>();
            public float Worst, LastPen, AllWorst;
        }

        HandRig? _rigR, _rigL;

        HandRig? RigOf(bool left)
        {
            if (_anim == null || !_anim.isHuman)
                return null;
            ref HandRig? r = ref (left ? ref _rigL : ref _rigR);
            if (r != null)
                return r;
            r = new HandRig { Hand = left ? _handL : _hand };
            HumanBodyBones[,] names = left
                ? new[,]
                {
                    { HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal },
                    { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal },
                    { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
                    { HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal },
                    { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
                }
                : new[,]
                {
                    { HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal },
                    { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
                    { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
                    { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
                    { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
                };
            for (int f = 0; f < 5; f++)
            {
                var chain = new Transform?[4];
                for (int j = 0; j < 3; j++)
                    chain[j] = _anim.GetBoneTransform(names[f, j]);
                chain[3] = chain[2] != null && chain[2]!.childCount > 0 ? chain[2]!.GetChild(0) : null;
                r.Fingers[f] = chain;
            }
            return r;
        }

        /// <summary>The palm's frame (world): its centre, the way the fingers point, the palm's normal (out of the palm). False
        /// without the bones.</summary>
        static bool PalmFrame(HandRig r, out Vector3 centre, out Vector3 fingers, out Vector3 normal)
        {
            centre = fingers = normal = default;
            var hand = r.Hand;
            var idx = r.Fingers[1][0];
            var mid = r.Fingers[2][0];
            var lit = r.Fingers[4][0] ?? r.Fingers[3][0];
            if (hand == null || idx == null || mid == null || lit == null)
                return false;
            centre = Vector3.Lerp(hand.position, mid.position, 0.6f);
            fingers = (mid.position - hand.position).normalized;
            var across = (idx.position - lit.position).normalized;
            normal = Vector3.Cross(fingers, across).normalized;
            // (which side is the palm: the thumb sits on it, the fingers curl toward it)
            float s = 0f;
            if (r.Fingers[0][0] is Transform th)
                s += Vector3.Dot(normal, th.position - centre);
            if (r.Fingers[2][2] is Transform md)
                s += Vector3.Dot(normal, md.position - mid.position) * 0.5f;
            if (s < 0f)
                normal = -normal;
            return true;
        }

        /// <summary>After the clip, the IK and the set-downs (LateUpdate): both hands' grips.</summary>
        void Grips(float dt)
        {
            float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-8f * dt);
            HoldOne(false, _propR, _modelR, ref _followR, k, dt);
            HoldOne(true, _propL, _modelL, ref _followL, k, dt);
        }

        bool Wiping => _oneShot.IndexOf("Wipe", StringComparison.Ordinal) >= 0;
        bool Drying => _oneShot.IndexOf("Dry_Glass", StringComparison.Ordinal) >= 0 || _oneShot.IndexOf("Polish", StringComparison.Ordinal) >= 0;

        void HoldOne(bool left, GameObject? g, string model, ref float follow, float k, float dt)
        {
            var r = RigOf(left);
            if (g == null || g.transform.parent == null || r == null || r.Hand == null)
            {
                follow = 0f;
                (left ? _stL : _stR).Set = false;
                if (r != null)
                    r.Weight = 0f;
                return;
            }
            if (r.Weight <= 0f)
                r.LedSet = false;   // (a new hold: its hand-led pose is taken on its first frame)
            r.Weight = Mathf.MoveTowards(r.Weight, 1f, dt / 0.25f);
            float w = Smooth(r.Weight);
            follow = _take != null ? (left ? 0f : PourLed()) : Mathf.Lerp(follow, FollowsHand(model, _oneShot) ? 1f : 0f, k);
            if (follow < 0.01f)
                follow = 0f;
            var grip = g.transform;
            var fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            var upright = fwd.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : Quaternion.identity;
            // (a carried drink leans with the hand's swing; it isn't gyro-locked level)
            upright = Quaternion.FromToRotation(Vector3.up, Vector3.up + (left ? _leanL : _leanR)) * upright;
            if (model == "card")
            {
                grip.rotation = upright;
                return;
            }
            if (model == "bar/rag")
            {
                Rag(left, r, grip, w, dt);
                return;
            }
            if (Captured)
            {
                HoldSteady(left, r, g, model, w, dt);   // (Lilith.Hold.cs)
                return;
            }
            var prof = ProfileOf(model);
            float h = PropHeight(model);
            // the palm turned to face the item sideways (never palm-down on it), eased in, then the item against the palm
            if (follow < 1f && PalmFrame(r, out _, out _, out var n0))
            {
                var flat = Vector3.ProjectOnPlane(n0, Vector3.up);
                var want = flat.sqrMagnitude > 0.09f ? flat.normalized : (transform.right * (left ? 1f : -1f));   // (else: palm inward)
                var turn = Quaternion.FromToRotation(n0, want);
                turn.ToAngleAxis(out float ang, out var axis);
                if (ang > 180f) ang -= 360f;
                ang = Mathf.Clamp(ang, -80f, 80f) * w * (1f - follow);
                r.Hand.rotation = Quaternion.AngleAxis(ang, axis) * r.Hand.rotation;
                // and rolled about the palm's normal so the fingers run round the item (across its axis), not down it into
                // the foot or the base
                if (PalmFrame(r, out _, out var f1, out var n1))
                {
                    var across = Vector3.ProjectOnPlane(f1, Vector3.up);
                    if (across.sqrMagnitude < 0.04f)
                    {
                        across = Vector3.Cross(Vector3.up, n1);
                        if (Vector3.Dot(across, transform.forward) < 0f)
                            across = -across;
                    }
                    float roll = Vector3.SignedAngle(f1, across.normalized, n1);
                    r.Hand.rotation = Quaternion.AngleAxis(Mathf.Clamp(roll, -80f, 80f) * w * (1f - follow), n1) * r.Hand.rotation;
                }
            }
            if (!PalmFrame(r, out var c, out _, out var n))
                return;
            var flatN = Vector3.ProjectOnPlane(n, Vector3.up);
            var side = flatN.sqrMagnitude > 1e-4f ? flatN.normalized : n;
            float off = PalmOffset(r, c, side, prof, h);
            var uprightPos = c + side * off;
            if (follow <= 0f || !r.LedSet)
            {
                r.LedSet = true;
                grip.SetPositionAndRotation(uprightPos, upright);
                r.LedPos = r.Hand.InverseTransformPoint(uprightPos);
                r.LedRot = Quaternion.Inverse(r.Hand.rotation) * upright;
            }
            else
            {
                var ledPos = r.Hand.TransformPoint(r.LedPos);
                var ledRot = r.Hand.rotation * r.LedRot;
                grip.SetPositionAndRotation(Vector3.Lerp(uprightPos, ledPos, follow), Quaternion.Slerp(upright, ledRot, follow));
            }
            var bottom = grip.position - grip.up * (prof.At * h);
            Curl(r, bottom, grip.up, h, prof, w);
            Check(r, bottom, grip.up, h, prof);
        }

        /// <summary>How far out along the palm's (flattened) normal the item's axis goes so no palm point is inside its profile.</summary>
        float PalmOffset(HandRig r, Vector3 c, Vector3 side, Profile prof, float h)
        {
            float best = prof.RadiusAt(prof.At) + PalmSkin;
            var pts = PalmPoints(r);
            for (int it = 0; it < 24; it++)
            {
                var axisAt = c + side * best;
                var bottom = axisAt - Vector3.up * (prof.At * h);
                float worst = 0f;
                foreach (var p in pts)
                    worst = Mathf.Max(worst, Pen(p, bottom, Vector3.up, h, prof, PalmSkin));
                if (worst <= 0.001f)
                    break;
                best += worst + 0.001f;
            }
            return best;
        }

        static readonly List<Vector3> _pp = new List<Vector3>(8);

        static List<Vector3> PalmPoints(HandRig r)
        {
            _pp.Clear();
            var hand = r.Hand!;
            foreach (var f in new[] { 1, 2, 3, 4 })
                if (r.Fingers[f][0] is Transform b)
                {
                    _pp.Add(b.position);
                    _pp.Add(Vector3.Lerp(hand.position, b.position, 0.5f));
                }
            _pp.Add(hand.position);
            return _pp;
        }

        /// <summary>How far point p (with skin) is inside the profile (m; 0 or less: outside). Axis from bottom along up, height h.</summary>
        static float Pen(Vector3 p, Vector3 bottom, Vector3 up, float h, Profile prof, float skin)
        {
            var v = p - bottom;
            float y = Vector3.Dot(v, up);
            if (y < -skin || y > h + skin)
                return 0f;
            float d = (v - up * y).magnitude;
            return prof.RadiusAt(Mathf.Clamp01(y / h)) + skin - d;
        }

        /// <summary>Each finger joint (proximal to distal; the thumb too) turns toward the item until the next part of the finger
        /// touches its surface: the fingers close round it.</summary>
        void Curl(HandRig r, Vector3 bottom, Vector3 up, float h, Profile prof, float w)
        {
            // the thumb first laid across the item (perpendicular to its axis), from its base: it closes round the far side
            // instead of pointing up into a bowl or down into a foot
            if (r.Fingers[0][0] is Transform tb)
            {
                var tip = r.Fingers[0][3] != null ? r.Fingers[0][3]!.position : r.Fingers[0][2] != null ? r.Fingers[0][2]!.position : tb.position;
                var td = tip - tb.position;
                var flat = Vector3.ProjectOnPlane(td, up).normalized * td.magnitude - up * (td.magnitude * (float.IsNaN(ThumbDip) ? prof.Dip : ThumbDip));   // (level, or a touch below)
                if (td.sqrMagnitude > 1e-6f && flat.sqrMagnitude > 1e-6f)
                {
                    var q = Quaternion.FromToRotation(td, flat);
                    q.ToAngleAxis(out float ang, out var ax);
                    if (ang > 180f) ang -= 360f;
                    tb.rotation = Quaternion.AngleAxis(Mathf.Clamp(ang, -85f, 85f) * w, ax) * tb.rotation;
                }
            }
            for (int f = 0; f < 5; f++)
            {
                var ch = r.Fingers[f];
                float[] max = f == 0 ? new[] { 40f, 50f, 55f } : new[] { 85f, 95f, 75f };
                for (int j = 0; j < 3; j++)
                {
                    var joint = ch[j];
                    if (joint == null)
                        continue;
                    var next = j < 2 ? ch[j + 1] : ch[3];
                    var nextPos = next != null ? next.position : joint.position + (joint.position - (j > 0 && ch[j - 1] != null ? ch[j - 1]!.position : r.Hand!.position)) * 0.7f;
                    var seg = nextPos - joint.position;
                    if (seg.sqrMagnitude < 1e-8f)
                        continue;
                    // toward the axis's nearest point
                    var v = joint.position - bottom;
                    var onAxis = bottom + up * Vector3.Dot(v, up);
                    var toward = (onAxis - joint.position).normalized;
                    var axis = Vector3.Cross(seg, toward);
                    if (axis.sqrMagnitude < 1e-10f)
                        continue;
                    axis.Normalize();
                    var start = joint.rotation;
                    // already inside? open the joint until it's clear (at most 60 degrees; at once, not eased: never through it)
                    float a = 0f;
                    if (ChainPen(ch, j, r, bottom, up, h, prof) > 0f)
                    {
                        for (a = -4f; a >= -60f; a -= 4f)
                        {
                            joint.rotation = Quaternion.AngleAxis(a, axis) * start;
                            if (ChainPen(ch, j, r, bottom, up, h, prof) <= 0f)
                                break;
                        }
                        continue;
                    }
                    float ok = 0f;
                    for (a = 3f; a <= max[j]; a += 3f)
                    {
                        joint.rotation = Quaternion.AngleAxis(a, axis) * start;
                        if (ChainPen(ch, j, r, bottom, up, h, prof) > 0f)
                            break;
                        ok = a;
                    }
                    joint.rotation = Quaternion.AngleAxis(ok * w, axis) * start;
                }
            }
        }

        static readonly List<Vector3> _cp = new List<Vector3>(12);

        /// <summary>The worst penetration of a finger's parts past joint j (with skin).</summary>
        float ChainPen(Transform?[] ch, int j, HandRig r, Vector3 bottom, Vector3 up, float h, Profile prof)
        {
            float worst = 0f;
            Vector3? prev = ch[j]?.position;
            for (int i = j + 1; i <= 3; i++)
            {
                Vector3 p;
                if (ch[i] != null)
                    p = ch[i]!.position;
                else if (i == 3 && ch[2] != null && ch[1] != null)
                    p = ch[2]!.position + (ch[2]!.position - ch[1]!.position) * 0.7f;
                else
                    continue;
                if (prev is Vector3 q)
                    for (int s = 1; s <= 3; s++)
                        worst = Mathf.Max(worst, Pen(Vector3.Lerp(q, p, s / 3f), bottom, up, h, prof, FingerSkin));
                prev = p;
            }
            return worst;
        }

        /// <summary>The overlap check: the hand's worst point inside the item, this frame; counted over the hold.</summary>
        static readonly string[] FingerNames = { "thumb", "index", "middle", "ring", "little" };

        void Check(HandRig r, Vector3 bottom, Vector3 up, float h, Profile prof)
        {
            float worst = 0f;
            string part = "";
            var pp = PalmPoints(r);
            for (int i = 0; i < pp.Count; i++)
            {
                float pen = Pen(pp[i], bottom, up, h, prof, PalmSkin - 0.004f);
                if (pen > worst) { worst = pen; part = "palm" + i; }
            }
            for (int f = 0; f < 5; f++)
            {
                float pen = ChainPen(r.Fingers[f], 0, r, bottom, up, h, prof);
                if (pen > worst) { worst = pen; part = FingerNames[f]; }
            }
            if (worst > GripTol)
                r.Parts[part] = (r.Parts.TryGetValue(part, out var n) ? n : 0) + 1;
            r.Frames++;
            r.AllFrames++;
            r.LastPen = worst;
            if (worst > GripTol)
            {
                r.Bad++;
                r.AllBad++;
            }
            r.Worst = Mathf.Max(r.Worst, worst);
            r.AllWorst = Mathf.Max(r.AllWorst, worst);
        }

        /// <summary>The grip check over everything this hand has held: frames held, frames with a part more than
        /// <see cref="GripTol"/> inside the item, the worst (m).</summary>
        public (int Frames, int Bad, float Worst) GripCheck(bool left)
        {
            var r = left ? _rigL : _rigR;
            return r == null ? (0, 0, 0f) : (r.AllFrames, r.AllBad, r.AllWorst);
        }

        /// <summary>Labs: the parts that went furthest inside, with how many frames each.</summary>
        public string GripParts(bool left)
        {
            var r = left ? _rigL : _rigR;
            if (r == null)
                return "";
            var sb = new System.Text.StringBuilder();
            foreach (var kv in r.Parts)
                sb.Append(kv.Key).Append(':').Append(kv.Value).Append(' ');
            return sb.ToString();
        }

        /// <summary>Labs: the check's counters back to zero.</summary>
        public void GripReset(bool left)
        {
            var r = left ? _rigL : _rigR;
            if (r == null)
                return;
            r.Frames = r.Bad = r.AllFrames = r.AllBad = 0;
            r.Worst = r.AllWorst = 0f;
            r.Parts.Clear();
        }

        /// <summary>A hand let go of model: the check logged, reset.</summary>
        void GripDone(bool left, string model)
        {
            var r = left ? _rigL : _rigR;
            if (r == null || r.Frames == 0)
                return;
            Debug.Log("lilith: grip " + (left ? "left" : "right") + " " + model + " frames " + r.Frames + " over " + (GripTol * 100f).ToString("0.0") + " cm "
                + r.Bad + " worst " + (r.Worst * 100f).ToString("0.0") + " cm" + (r.Bad > 0 ? " (" + GripParts(left).Trim() + ")" : ""));
            r.Parts.Clear();
            r.Frames = r.Bad = 0;
            r.Worst = 0f;
            r.Weight = 0f;
        }

        // ------------------------------------------------------------------ the rag

        void Rag(bool left, HandRig r, Transform grip, float w, float dt)
        {
            const float RagT = 0.028f;
            if (Wiping && !left)
            {
                // flat under her palm, palm down, the hand on the counter's top (the clip's sweep kept, its height not)
                if (PalmFrame(r, out _, out _, out var n0))
                {
                    var turn = Quaternion.FromToRotation(n0, Vector3.down);
                    turn.ToAngleAxis(out float ang, out var axis);
                    if (ang > 180f) ang -= 360f;
                    r.Hand!.rotation = Quaternion.AngleAxis(Mathf.Clamp(ang, -85f, 85f) * w, axis) * r.Hand.rotation;
                }
                if (PalmFrame(r, out var c, out var fd, out _) && _ragRest != null)
                {
                    float top = _ragSpot.y;   // (the counter's top, where the rag lies)
                    var want = c;
                    want.y = top + RagT + PalmSkin;
                    if (_armR != null && _foreR != null)
                    {
                        var side = transform.right;
                        var hint = _armR.position + side * 0.35f - transform.up * 0.35f - transform.forward * 0.15f;
                        ArmIK(_armR, _foreR, r.Hand!, r.Hand!.position + (want - c), hint, w);
                    }
                    PalmFrame(r, out c, out fd, out var n);
                    var flatF = Vector3.ProjectOnPlane(fd, Vector3.up);
                    var rot = Quaternion.LookRotation(flatF.sqrMagnitude > 1e-4f ? flatF.normalized : transform.forward, Vector3.up);
                    grip.SetPositionAndRotation(new Vector3(c.x, top, c.z), rot);
                    SetRagShape(grip, false);
                }
                return;
            }
            // bunched in her fist: stood up in the palm, the fingers closed round it
            if (!PalmFrame(r, out var pc, out var pf, out var pn))
                return;
            var prof = Profiles["bar/rag"];
            float hb = 0.11f;
            var up = pf;   // (the bunch runs across her fist)
            var across = Vector3.Cross(pn, pf).normalized;
            if (across.sqrMagnitude > 1e-4f)
                up = across;
            var centre = pc + pn * (prof.RadiusAt(0.5f) + PalmSkin + 0.002f);
            if (Drying && !left && _propL != null)
            {
                // drying or polishing: the bunch pressed against the glass in her other hand, her right hand taken to it
                var glass = _propL.transform;
                var gp = ProfileOf(_modelL);
                float gh = PropHeight(_modelL);
                var gb = glass.position - glass.up * (gp.At * gh);
                var rel = centre - gb;
                float y = Mathf.Clamp(Vector3.Dot(rel, glass.up), gh * 0.35f, gh * 0.9f);
                var radial = Vector3.ProjectOnPlane(rel, glass.up);
                if (radial.sqrMagnitude < 1e-6f)
                    radial = -transform.right;
                var surface = gb + glass.up * y + radial.normalized * (gp.RadiusAt(y / gh) + prof.RadiusAt(0.5f) * 1.6f);
                if (_armR != null && _foreR != null)
                {
                    var hint = _armR.position + transform.right * 0.35f - transform.up * 0.35f - transform.forward * 0.15f;
                    ArmIK(_armR, _foreR, r.Hand!, r.Hand!.position + (surface - centre), hint, w * 0.85f);
                }
                PalmFrame(r, out pc, out pf, out pn);
                centre = pc + pn * (prof.RadiusAt(0.5f) + PalmSkin + 0.002f);
            }
            grip.SetPositionAndRotation(centre, Quaternion.LookRotation(pn, up));
            SetRagShape(grip, true);
            var bottom = centre - up * (hb * 0.5f);
            Curl(r, bottom, up, hb, prof, w);
            Check(r, bottom, up, hb, prof);
        }

        /// <summary>The rag's look under the grip: flat (as it lies) or bunched (squeezed narrow and stood up in the fist).</summary>
        static void SetRagShape(Transform grip, bool bunched)
        {
            if (grip.childCount == 0)
                return;
            var m = grip.GetChild(0);
            if (bunched)
            {
                m.localRotation = Quaternion.Euler(90f, 0f, 0f);
                m.localScale = new Vector3(0.55f, 2.6f, 0.5f);
                m.localPosition = new Vector3(0f, 0f, -0.04f);
            }
            else
            {
                m.localRotation = Quaternion.identity;
                m.localScale = Vector3.one;
                m.localPosition = Vector3.zero;
            }
        }
    }
}
