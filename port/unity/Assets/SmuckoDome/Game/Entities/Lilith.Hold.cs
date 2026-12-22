using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// How she holds things in a captured take (2026-12-21, the owner: "hand placements still need more refinement", "she was shaking the
    /// bottle when pouring"). It used to be the hand that led: the thing was put against wherever the clip's palm was, each frame anew, so
    /// a tilted palm left a gap and a trembling wrist shook the bottle. Now each thing has one grip, made once on her own hand (the thing
    /// across her palm, every finger closed on it), and it never changes while she holds it: the thing keeps its own quiet attitude,
    /// her hand is locked to it, and the arm follows.
    /// </summary>
    public sealed partial class Lilith
    {
        /// <summary>One grip: where the thing is in the hand's own frame, and the fifteen finger joints.</summary>
        sealed class GripPose
        {
            public Vector3 Pos;
            public Quaternion Rot = Quaternion.identity;
            public readonly Quaternion[] F = new Quaternion[15];
            /// <summary>It's the same all round: her hand may take it from any side.</summary>
            public bool Round = true;
        }
        readonly Dictionary<string, GripPose> _grips = new Dictionary<string, GripPose>();
        /// <summary>Palm and finger skin over their bones, measured on her mesh (m).</summary>
        const float PalmDeep = 0.0115f, FingerDeep = 0.0095f, ThumbDeep = 0.0072f;

        /// <summary>The mug's handle: its bar's middle from the mug's axis (toward its left) and up from its foot, its radius (m).</summary>
        const float MugBar = 0.093f, MugBarY = 0.085f, MugBarR = 0.008f;
        const string Cork = "cork", TapHandle = "tap", Tin = "tin";

        Dictionary<string, Quaternion>? _bound;

        /// <summary>Her fingers as the avatar was bound: straight, always the same.</summary>
        void RestFingers(HandRig r)
        {
            if (_bound == null)
            {
                _bound = new Dictionary<string, Quaternion>(StringComparer.Ordinal);
                foreach (var b in _anim!.avatar.humanDescription.skeleton)
                    _bound[b.name] = b.rotation;
            }
            foreach (var ch in r.Fingers)
                for (int j = 0; j < 3; j++)
                    if (ch[j] is Transform t && _bound.TryGetValue(t.name, out var q))
                        t.localRotation = q;
        }

        GripPose? PoseFor(bool left, string model)
        {
            string key = (left ? "L " : "R ") + model;
            if (_grips.TryGetValue(key, out var p))
                return p;
            var r = RigOf(left);
            if (r?.Hand == null)
                return null;
            var hand = r.Hand;
            var was = new Quaternion[15];
            for (int i = 0; i < 15; i++)
                was[i] = r.Fingers[i / 3][i % 3] != null ? r.Fingers[i / 3][i % 3]!.localRotation : Quaternion.identity;
            RestFingers(r);
            if (!PalmFrame(r, out _, out var f, out var n))
                return null;
            p = new GripPose();
            Vector3 idx = r.Fingers[1][0]!.position, lit = (r.Fingers[4][0] ?? r.Fingers[3][0])!.position, mid = r.Fingers[2][0]!.position;
            var across = Vector3.ProjectOnPlane(idx - lit, n).normalized;   // (little finger to index: up, for a thing she holds upright)
            if (model == Tin)
            {
                // (the shaker's upper tin, taken round its middle)
                var u = Quaternion.AngleAxis(left ? -8f : 8f, n) * across;
                var prof = new Profile(0.5f, (0f, 0.044f), (1f, 0.036f));
                var at = Vector3.Lerp(hand.position, mid, 0.85f) + n * (0.041f + PalmDeep);
                Close(r, at - u * 0.07f, u, 0.14f, prof);
                p.Pos = hand.InverseTransformPoint(at);
                p.Rot = Quaternion.Inverse(hand.rotation) * Quaternion.LookRotation(Vector3.Cross(n, u).normalized * (left ? 1f : -1f), u);
            }
            else if (model == Cork || model == "bar/shot")
            {
                // (the cork; a shot glass, from above by its upper half: her thumb on one side, her fingertips on the other)
                bool cork = model == Cork;
                float rad = cork ? 0.0085f : 0.02f;
                var fit = Fingertips(r, rad, cork ? 2 : 3);
                p.Pos = hand.InverseTransformPoint(fit.at - fit.up * (cork ? 0f : 0.012f));
                p.Rot = Quaternion.Inverse(hand.rotation) * Quaternion.LookRotation(fit.side, fit.up);
            }
            else
            {
                bool bar = model == "bar/mug", tap = model == TapHandle;
                var prof = bar ? new Profile(0.5f, (0f, MugBarR), (1f, MugBarR)) : tap ? new Profile(0.5f, (0f, 0.013f), (1f, 0.017f)) : ProfileOf(model);
                float h = bar ? 0.085f : tap ? 0.2f : PropHeight(model), rad = prof.RadiusAt(prof.At);
                // across the palm by the knuckles, a little on the slant as a hand closes on a bar
                var up = Quaternion.AngleAxis(left ? -8f : 8f, n) * across;
                var c = Vector3.Lerp(hand.position, mid, rad < 0.02f ? 0.9f : 0.8f);
                float off = rad + PalmDeep;
                var axis = c + n * off;
                // (no knuckle inside a wider part of it)
                for (int it = 0; it < 30; it++)
                {
                    float worst = 0f;
                    foreach (var q in PalmPoints(r))
                        worst = Mathf.Max(worst, Pen(q, axis - up * (prof.At * h), up, h, prof, PalmDeep));
                    if (worst < 0.0005f)
                        break;
                    axis += n * (worst + 0.0002f);
                }
                Close(r, axis - up * (prof.At * h), up, h, prof);
                var rot = Quaternion.LookRotation(Vector3.Cross(n, up).normalized * (left ? 1f : -1f), up);   // (its left side: the palm's way out)
                if (bar)
                {
                    p.Round = false;
                    var body = axis + n * MugBar + up * (ProfileOf(model).At * PropHeight(model) - MugBarY);
                    // (the mug's own +x is where its body is, seen from the handle)
                    rot = Quaternion.LookRotation(Vector3.Cross(n, up).normalized, up);
                    axis = body;
                }
                p.Pos = hand.InverseTransformPoint(axis);
                p.Rot = Quaternion.Inverse(hand.rotation) * rot;
            }
            for (int i = 0; i < 15; i++)
                if (r.Fingers[i / 3][i % 3] is Transform b)
                {
                    p.F[i] = b.localRotation;
                    b.localRotation = was[i];
                }
            _grips[key] = p;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--grip-log") >= 0)
                for (int q = 0; q < 5; q++)
                    Debug.Log("lilith: grip " + key + " " + FingerNames[q] + " bones " + (r.Fingers[q][3] != null ? Vector3.Distance(r.Fingers[q][2]!.position, r.Fingers[q][3]!.position) * 1000f : -1f).ToString("0") + " mm to the tip, "
                        + (Vector3.Distance(r.Fingers[q][1]!.position, r.Fingers[q][2]!.position) * 1000f).ToString("0") + " mm before it");
            return p;
        }

        /// <summary>Every finger bent joint by joint, a degree at a time, till its skin is on the thing; the thumb laid across the other way
        /// first.</summary>
        void Close(HandRig r, Vector3 bottom, Vector3 up, float h, Profile prof)
        {
            float Inside(Transform?[] ch, int j)
            {
                float worst = -1f;
                for (int i = j; i < 3; i++)
                {
                    if (ch[i] == null)
                        continue;
                    Vector3 a = ch[i]!.position, b = i < 2 && ch[i + 1] != null ? ch[i + 1]!.position : ch[3] != null ? ch[3]!.position : a + (a - ch[i - 1]!.position) * 0.8f;
                    for (int s = 1; s <= 4; s++)
                        worst = Mathf.Max(worst, PenFree(Vector3.Lerp(a, b, s / 4f), bottom, up, h, prof, ch == r.Fingers[0] ? ThumbDeep : FingerDeep));
                }
                return worst;
            }
            for (int f = 0; f < 5; f++)
            {
                var ch = r.Fingers[f];
                if (ch[0] == null || ch[1] == null || ch[2] == null)
                    continue;
                if (f == 0)
                {
                    // (from its base toward the far side of the thing, level or a touch below)
                    var tb = ch[0]!;
                    var tip = ch[3] != null ? ch[3]!.position : ch[2]!.position;
                    var td = tip - tb.position;
                    var flat = Vector3.ProjectOnPlane(td, up).normalized * td.magnitude - up * (td.magnitude * prof.Dip);
                    Quaternion.FromToRotation(td, flat).ToAngleAxis(out float ang, out var ax);
                    if (ang > 180f) ang -= 360f;
                    tb.rotation = Quaternion.AngleAxis(Mathf.Clamp(ang, -50f, 50f), ax) * tb.rotation;
                }
                float[] max = f == 0 ? new[] { 35f, 55f, 60f } : new[] { 88f, 100f, 72f };
                for (int j = 0; j < 3; j++)
                {
                    var b = ch[j]!;
                    var next = j < 2 ? ch[j + 1]!.position : ch[3] != null ? ch[3]!.position : b.position + (b.position - ch[1]!.position) * 0.8f;
                    var toward = bottom + up * Vector3.Dot(b.position - bottom, up) - b.position;
                    var axis = Vector3.Cross(next - b.position, toward).normalized;
                    if (axis.sqrMagnitude < 0.5f)
                        continue;
                    var start = b.rotation;
                    if (Inside(ch, j) > 0f)
                    {
                        for (float a = -1f; a >= -45f; a -= 1f)
                        {
                            b.rotation = Quaternion.AngleAxis(a, axis) * start;
                            if (Inside(ch, j) <= 0f)
                                break;
                        }
                        continue;
                    }
                    float ok = 0f;
                    for (float a = 1f; a <= max[j]; a += 1f)
                    {
                        b.rotation = Quaternion.AngleAxis(a, axis) * start;
                        if (Inside(ch, j) > 0f)
                            break;
                        ok = a;
                    }
                    b.rotation = Quaternion.AngleAxis(ok, axis) * start;
                }
            }
        }

        /// <summary>As Pen, below 0 outside it.</summary>
        static float PenFree(Vector3 p, Vector3 bottom, Vector3 up, float h, Profile prof, float skin)
        {
            var v = p - bottom;
            float y = Vector3.Dot(v, up);
            return y < 0f || y > h ? -1f : prof.RadiusAt(Mathf.Clamp01(y / h)) + skin - (v - up * y).magnitude;
        }

        /// <summary>The middle of a finger's last pad.</summary>
        static Vector3 Pad(Transform?[] ch)
        {
            Vector3 a = ch[2]!.position, d = (a - ch[1]!.position).normalized;
            if (ch[3] != null)
                d = (ch[3]!.position - a).normalized;
            return a + d * 0.014f;
        }

        /// <summary>A small thing held as one holds a pen or a cork: the fingers bent as they bend by themselves, side by side, the thumb brought
        /// across to them; the thing goes where they meet. n: how many fingers are on it (the rest are curled a little more, out of the way).</summary>
        public static bool LabGrips = Array.IndexOf(Environment.GetCommandLineArgs(), "--grip-log") >= 0;
        (Vector3 at, Vector3 up, Vector3 side) Fingertips(HandRig r, float rad, int n)
        {
            PalmFrame(r, out _, out var f, out var palm);
            var bend = Vector3.Cross(f, palm).normalized;
            void Bend(int finger, float a, float b, float c)
            {   // (each joint to an angle from the palm's own line)
                float[] to = { a, b, c };
                for (int j = 0; j < 3; j++)
                    if (r.Fingers[finger][j] is Transform t)
                    {
                        var q = r.Fingers[finger];
                        var seg = (j < 2 ? q[j + 1]!.position : Pad(q) + (Pad(q) - t.position)) - t.position;
                        float now = Vector3.SignedAngle(f, Vector3.ProjectOnPlane(seg, bend), bend);
                        t.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(now, to[j]), bend) * t.rotation;
                    }
            }
            float open = Mathf.InverseLerp(0.008f, 0.03f, rad);
            var th = r.Fingers[0];
            var rest = new Quaternion[3];
            for (int j = 0; j < 3; j++)
                rest[j] = th[j]!.localRotation;
            Vector3 at = default, down = default, side = default;
            // x: how much more they curl than they would by themselves. Curled further they come to meet the thumb, and the back of her hand lies
            // level over a thing that stands (straighter fingers reach down from a wrist bent double, her elbow up by her ear)
            float Try(float x)
            {
                for (int j = 0; j < 3; j++)
                    th[j]!.localRotation = rest[j];
                Bend(1, Mathf.Lerp(38f, 28f, open) + x * 0.8f, Mathf.Lerp(72f, 58f, open) + x, Mathf.Lerp(92f, 76f, open) + x);
                Bend(2, Mathf.Lerp(43f, 32f, open) + x * 0.8f, Mathf.Lerp(78f, 63f, open) + x, Mathf.Lerp(97f, 80f, open) + x);
                Bend(3, (n > 2 ? 35f : 50f) + x * 0.8f, (n > 2 ? 66f : 92f) + x * 0.8f, (n > 2 ? 83f : 118f) + x * 0.8f);
                Bend(4, (n > 2 ? 40f : 54f) + x * 0.8f, (n > 2 ? 76f : 98f) + x * 0.8f, (n > 2 ? 98f : 126f) + x * 0.8f);
                var tips = (Pad(r.Fingers[1]) + Pad(r.Fingers[2])) * 0.5f;
                // the way the last joints point is down along the thing
                down = ((Pad(r.Fingers[1]) - r.Fingers[1][2]!.position).normalized + (Pad(r.Fingers[2]) - r.Fingers[2][2]!.position).normalized).normalized;
                var row = (r.Fingers[1][2]!.position - r.Fingers[2][2]!.position).normalized;   // (index beside middle)
                side = Vector3.Cross(down, row).normalized;   // (out of the pads)
                if (Vector3.Dot(side, r.Fingers[0][0]!.position - tips) < 0f)
                    side = -side;
                at = tips + side * (rad + FingerDeep - 0.003f);
                // the thumb over to the other side, from where it lies: its root does most of it
                var to2 = at + side * (rad + ThumbDeep - 0.003f) + down * 0.004f;
                for (int it = 0; it < 90; it++)
                    for (int j = 2; j >= 0; j--)
                    {
                        var q = Quaternion.FromToRotation(Pad(th) - th[j]!.position, to2 - th[j]!.position);
                        th[j]!.rotation = Quaternion.Slerp(Quaternion.identity, q, j == 0 ? 0.3f : j == 1 ? 0.12f : 0.05f) * th[j]!.rotation;
                    }
                return (Pad(th) - to2).magnitude;
            }
            float best = 0f, gap = float.MaxValue;
            for (float x = 0f; x <= 40f; x += 4f)
            {
                float d = Try(x);
                if (d < gap - 0.0005f || d < 0.0015f && x <= 28f)
                    (best, gap) = (x, d);
            }
            Try(best);
            if (LabGrips)
                Debug.Log("lilith: fingertips on " + (rad * 1000f).ToString("0") + " mm: curl +" + best + ", thumb " + (gap * 1000f).ToString("0.0") + " mm off");
            return (at, -down, side);
        }

        // ------------------------------------------------------------------ held

        /// <summary>A held thing's own attitude, kept quiet in her body's frame.</summary>
        sealed class Steady
        {
            public Quaternion Q = Quaternion.identity;
            public bool Set;
        }
        readonly Steady _stR = new Steady(), _stL = new Steady();

        /// <summary>The bottle's or the shaker's tilt now (degrees), and which way it goes over: hers to decide, not her wrist's.</summary>
        float _tilt;
        Vector3 _tiltTo;

        /// <summary>He tips far over to his side as he pours: less than half of it for her.</summary>
        void Straighter()
        {
            if (_take == null || _spineBone == null || _chestBone == null || _neck == null || !_take.S.Counter)
                return;
            var v = _neck.position - _spineBone.position;
            float side = Mathf.Atan2(Vector3.Dot(v, transform.right), Vector3.Dot(v, Vector3.up)) * Mathf.Rad2Deg;
            float off = side * 0.6f * Smooth(_takeW);
            _spineBone.rotation = Quaternion.AngleAxis(off * 0.6f, transform.forward) * _spineBone.rotation;
            _chestBone.rotation = Quaternion.AngleAxis(off * 0.4f, transform.forward) * _chestBone.rotation;
            _neck.rotation = Quaternion.AngleAxis(-off * 0.35f, transform.forward) * _neck.rotation;
        }

        /// <summary>Up for a pour from 0.8 s before it, held still while it runs (a little further as the bottle empties), and back.</summary>
        float TiltAt(TakeRun k, float t)
        {
            if (!PourSpan(k, out float a, out float b))
                return 0f;
            float full = k.BottleModel == "bar/shaker" ? 96f : 74f, end = k.BottleModel == "bar/shaker" ? 108f : 86f;
            float up = Ease5((t - (a - 0.85f)) / 0.85f), down = Ease5((t - b) / 0.75f);
            return Mathf.Lerp(full, end, Mathf.Clamp01((t - a) / Mathf.Max(0.1f, b - a))) * up * (1f - down);
        }

        /// <summary>From 0 to 1 with no jerk at either end.</summary>
        static float Ease5(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * u * (u * (6f * u - 15f) + 10f);
        }

        static bool PourSpan(TakeRun k, out float a, out float b)
        {
            a = b = -1f;
            foreach (var q in k.R.Keys)
                if (q.Do == Touch.Pour)
                {
                    if (a < 0f) a = q.T;
                    b = q.T;
                }
            return a >= 0f;
        }

        /// <summary>One held thing: its attitude, her hand on it in its grip.</summary>
        void HoldSteady(bool left, HandRig r, GameObject g, string model, float w, float dt)
        {
            var p = PoseFor(left, model);
            var hand = r.Hand!;
            if (p == null)
                return;
            var st = left ? _stL : _stR;
            var body = transform.rotation;
            // as the clip's hand would have it; stood up from there by the shortest way
            var led = hand.rotation * p.Rot;
            var up0 = led * Vector3.up;
            var lean = (Vector3.up + (_take == null ? (left ? _leanL : _leanR) : Vector3.zero)).normalized;
            var stood = Quaternion.FromToRotation(up0, lean) * led;
            float free = !left && _take != null ? Flying() : 0f;
            var want = Quaternion.Inverse(body) * Quaternion.Slerp(stood, led, free);
            bool pouring = !left && _take != null && _tilt > 0.01f;
            if (!st.Set)
            {
                st.Set = true;
                st.Q = want;
            }
            else if (!pouring)
                st.Q = Quaternion.Slerp(st.Q, want, 1f - Mathf.Exp(-dt * Mathf.Lerp(7f, 30f, free)));
            var q = body * st.Q;
            if (pouring)
                q = Quaternion.AngleAxis(_tilt, Vector3.Cross(Vector3.up, _tiltTo)) * Quaternion.FromToRotation(q * Vector3.up, Vector3.up) * q;
            Wrist(left, Quaternion.Slerp(hand.rotation, q * Quaternion.Inverse(p.Rot), w));
            Fingers(r, p, w);
            var held = q;   // (at once, as her hand comes round to it: a thing just taken up isn't seen righting itself)
            if (p.Round)
            {   // (it looks the way she faces, whichever way her hand has it)
                var axis = held * Vector3.up;
                held = Quaternion.FromToRotation(Vector3.up, axis) * Standing;
            }
            g.transform.SetPositionAndRotation(hand.TransformPoint(p.Pos), held);
        }

        /// <summary>The shake: the thing goes where her hands throw it (0..1).</summary>
        float Flying()
        {
            var k = _take!;
            if (k.S.Mid == "")
                return 0f;
            float m = k.S.From + (_t - k.T0) * k.S.Pace - k.S.MidAt, len = k.S.MidTo - k.S.MidFrom;
            return Smooth(Mathf.Clamp01((m - 0.1f) / 0.75f)) * Smooth(Mathf.Clamp01((len - 0.1f - m) / 0.8f));
        }

        static void Fingers(HandRig r, GripPose p, float w)
        {
            for (int i = 0; i < 15; i++)
                if (r.Fingers[i / 3][i % 3] is Transform b)
                    b.localRotation = Quaternion.Slerp(b.localRotation, p.F[i], w);
        }

        /// <summary>A hand turned; half of what's a twist about the forearm is the forearm's, as in an arm.</summary>
        void Wrist(bool left, Quaternion to)
        {
            var fore = left ? _foreL : _foreR;
            var hand = left ? _handL! : _hand!;
            if (fore == null)
            {
                hand.rotation = to;
                return;
            }
            var along = (hand.position - fore.position).normalized;
            var d = to * Quaternion.Inverse(hand.rotation);
            var v = Vector3.Project(new Vector3(d.x, d.y, d.z), along);
            float ang = 2f * Mathf.Atan2(Vector3.Dot(v, along), d.w) * Mathf.Rad2Deg;
            ang = Mathf.DeltaAngle(0f, ang);
            fore.rotation = Quaternion.AngleAxis(ang * 0.55f, along) * fore.rotation;
            hand.rotation = to;
        }

        /// <summary>An empty hand put on something in its grip: a glass that stands there, a cork, the tap. For a round thing the hand comes
        /// from the side it's on already.</summary>
        void LayOn(bool left, string model, Vector3 at, Quaternion rot, float w, float close)
        {
            var r = RigOf(left);
            var p = PoseFor(left, model);
            if (w <= 0f || r?.Hand == null || p == null)
                return;
            var hand = r.Hand;
            if (p.Round)
            {
                var axis = rot * Vector3.up;
                var led = hand.rotation * p.Rot;
                rot = Quaternion.FromToRotation(led * Vector3.up, axis) * led;
            }
            Wrist(left, Quaternion.Slerp(hand.rotation, rot * Quaternion.Inverse(p.Rot), w));
            Fingers(r, p, w * close);
            var d = at - hand.TransformPoint(p.Pos);
            LeanFor(left, d * w);
            d = (at - hand.TransformPoint(p.Pos)) * w;
            var arm = left ? _armL! : _armR!;
            var fore = left ? _foreL! : _foreR!;
            // (moved far from where the clip has it: the elbow out to her side and low, clear of her ribs)
            var clear = arm.position + transform.right * (left ? -0.34f : 0.34f) - Vector3.up * 0.26f + transform.forward * 0.12f;
            ArmIK(arm, fore, hand, hand.position + d, Vector3.Lerp(fore.position + d * 0.5f, clear, Smooth(Mathf.Clamp01(d.magnitude / 0.2f))), 1f);
        }

        /// <summary>The middle of the upper tin over the shaker's holding point (m).</summary>
        const float TinUp = 0.075f;

        // ------------------------------------------------------------------ her eyes

        bool _smiling;

        /// <summary>What she looks at in a take: what her hands do; then him, with the ghost of a smile, as she gives it to him.</summary>
        Vector3? TakeEyes()
        {
            var k = _take!;
            _smiling = false;
            float t = TakeT(k);
            var him = _target != null ? _target.position + Vector3.up * 1.52f : transform.position + transform.forward * 1.6f + Vector3.up * 1.5f;
            Vector3? He() { _smiling = true; return him; }
            Vector3? Of(GameObject? g, float up) => g != null ? g.transform.position + g.transform.up * up : (Vector3?)null;
            if (PourSpan(k, out float a, out float b))
            {
                if (MidT(k) >= 0f)
                    return He();
                if (t < 2.5f) return Of(_propL, 0f) ?? Of(k.Glass, 0f);
                if (t < CorkGrab - 0.5f) return He();
                if (t < CorkOut + 0.15f) return Of(_propR, 0.17f);
                if (t < CorkDown + 0.05f) return _corkBar;
                if (t < a + 1.35f) return Of(k.Glass, 0.02f);
                if (t < a + 1.95f) return He();   // (a look up in the middle of it: she's done this before)
                if (t < b + 0.35f) return Of(k.Glass, 0.02f);
                if (t < 9.25f) return He();
                if (t < k.S.MarkT + 0.15f) return k.Mark + Vector3.up * 0.05f;
                if (t < 10.75f) return He();
                if (t < 11.5f) return Of(_propR, 0.17f);
                return He();
            }
            if (k.S.Clip == "Serve_Pour_Beer_02")
            {
                if (t < 2.6f) return transform.position + transform.forward * 0.4f + Vector3.up * 0.95f;
                if (t < 3.3f && _tap != null) return _tap.Grip;
                if (t < 5.0f || t > 5.7f && t < TapOff + 0.5f) return Of(_propL, 0.06f);
                return _target != null ? He() : Of(_propL, 0.06f);
            }
            if (k.S.MarkT > 0f)
                return t < k.S.MarkT + 0.1f ? k.Mark + Vector3.up * 0.05f : He();
            return null;
        }

        // ------------------------------------------------------------------ the cork

        Transform? _cork;
        /// <summary>The cork's place in the bottle (in the held bottle's frame), and on the bar.</summary>
        Vector3 _corkIn, _corkBar;
        Quaternion _corkInQ;
        bool _corkOut;
        /// <summary>When she takes hold of it, turns it, has it out, puts it down; clip seconds.</summary>
        const float CorkGrab = 3.55f, CorkTurn = 4.05f, CorkOut = 4.5f, CorkDown = 5.15f;

        Transform? FindCork(GameObject bottle)
        {
            foreach (var f in bottle.GetComponentsInChildren<MeshFilter>())
                if (f.name.StartsWith("Cap", StringComparison.Ordinal) || f.name.EndsWith("SmallTin", StringComparison.Ordinal))
                    return f.transform;
            return null;
        }

        static Vector3 MidOf(Transform t) => t.TryGetComponent<Renderer>(out var r) ? r.bounds.center : t.position;

        /// <summary>The left hand's work while the right has a corked bottle: the cork out and onto the bar, then the glass held still under the
        /// pour.</summary>
        void SecondHand(TakeRun k, float t)
        {
            bool tin = k.BottleModel == "bar/shaker";
            if (k.BottleModel != "bar/bottle" && !tin || _propR == null)
                return;
            if (tin && Flying() is float fly && fly > 0f)
            {   // the shake: a hand on each end
                var sh = _propR.transform;
                LayOn(true, Tin, sh.TransformPoint(Vector3.up * TinUp), sh.rotation, fly, fly);
                return;
            }
            string cap = tin ? Tin : Cork;
            var bot = _propR.transform;
            if (_cork == null && !_corkOut && t < CorkGrab)
            {
                _cork = FindCork(_propR);
                if (_cork != null)
                {
                    if (!tin && _cork.TryGetComponent<Renderer>(out var cr))
                        cr.sharedMaterial = Mats.Lit(new Color(0.42f, 0.25f, 0.13f), "cork");
                    _corkIn = bot.InverseTransformPoint(MidOf(_cork));
                    _corkInQ = Quaternion.Inverse(bot.rotation) * _cork.rotation;
                }
            }
            if (_cork == null)
                return;
            if (t > 10.4f)
            {
                Recork(bot, t, tin);   // (the drink stands in front of him, his already)
                return;
            }
            if (k.Glass == null)
                return;
            var glass = k.Glass.transform.position;
            float barY = k.Top;
            if (!_corkOut)
                _corkBar = new Vector3(glass.x, barY + (tin ? 0.071f : 0.009f), glass.z) - transform.right * (tin ? 0.17f : 0.1f) - Flat(transform.forward).normalized * 0.05f;
            float on = Ease5((t - (CorkGrab - 0.6f)) / 0.55f), off = Ease5((t - CorkDown) / 0.4f);
            if (t < CorkDown + 0.4f)
            {
                // where the cork is: in the bottle, turned, drawn, over to the bar
                var up = bot.up;
                Vector3 inn = bot.TransformPoint(_corkIn);
                float pull = Ease5((t - CorkTurn) / (CorkOut - CorkTurn)), go = Ease5((t - CorkOut) / (CorkDown - CorkOut));
                float twist = 38f * Ease5((t - CorkGrab) / 0.3f) - 60f * Ease5((t - CorkGrab - 0.25f) / 0.4f);
                var from = inn + up * ((tin ? 0.16f : 0.055f) * pull);
                var at = Vector3.Lerp(from, _corkBar, go) + Vector3.up * (0.05f * Mathf.Sin(go * Mathf.PI));
                var way = Vector3.Slerp(up, Vector3.up, go);
                float w = Mathf.Min(on, 1f - off);
                float close = t < CorkGrab ? Ease5((t - (CorkGrab - 0.22f)) / 0.22f) : 1f - Ease5((t - CorkDown) / 0.2f);
                var stand = Quaternion.AngleAxis(twist, way) * Quaternion.FromToRotation(Vector3.up, way) * Standing;
                if (t > CorkDown)
                    at = _corkBar;
                LayOn(true, cap, at + (t < CorkGrab ? up * (0.05f * (1f - on)) : t > CorkDown ? Vector3.up * (0.04f * off) : Vector3.zero), stand, w, close);
                if (t >= CorkGrab)
                {
                    if (!_corkOut)
                    {
                        _corkOut = true;
                        _cork.SetParent(transform.parent, true);
                    }
                    var q = stand * _corkInQ;
                    var c = MidOf(_cork);
                    _cork.rotation = q;
                    _cork.position += at - MidOf(_cork);
                    _ = c;
                }
            }
            // while it pours that hand rests on the bar, beside the glass
            float rest = Ease5((t - (CorkDown + 0.1f)) / 0.6f) * (1f - Ease5((t - 8.75f) / 0.45f));
            if (rest > 0f && _propL == null)
                Rest(new Vector3(glass.x, barY, glass.z) - transform.right * 0.17f - Flat(transform.forward).normalized * 0.07f, rest);
        }

        // ------------------------------------------------------------------ the liquid

        PourStream? _flow;
        /// <summary>The drink's own colour, from what stands in the glass.</summary>
        Color FlowColour()
        {
            foreach (var l in _liquid)
                if (l.R != null && l.R.sharedMaterial != null && l.R.sharedMaterial.HasProperty("_BaseColor"))
                {
                    var c = l.R.sharedMaterial.GetColor("_BaseColor");
                    c.a = 1f;
                    return c;
                }
            return new Color(0.75f, 0.45f, 0.1f);
        }

        /// <summary>It runs: from the mouth to the top of what's in the glass. since, ended: seconds.</summary>
        void Flow(Vector3 mouth, Vector3 way, float radius, GameObject glass, float since, float ended)
        {
            _flow ??= new PourStream(transform.parent, FlowColour());
            float top = glass.transform.position.y - 0.02f, lo = float.MaxValue;
            foreach (var l in _liquid)
                if (l.T != null && l.R != null)
                {
                    lo = Mathf.Min(lo, l.R.bounds.min.y);
                    top = l.R.enabled ? l.R.bounds.max.y : l.R.bounds.min.y;
                }
            _flow.Show(mouth, Mathf.Min(top, mouth.y - 0.005f), way, radius, since, ended, _level);
        }
        float _level;

        void StopFlow()
        {
            _flow?.Gone();
            _flow = null;
        }

        /// <summary>The cork back in, before the bottle goes away.</summary>
        void Recork(Transform bot, float t, bool tin)
        {
            float to = Ease5((t - 10.4f) / 0.45f), carry = Ease5((t - 10.92f) / 0.42f), push = Ease5((t - 11.32f) / 0.16f), away = Ease5((t - 11.55f) / 0.35f);
            var mouth = bot.TransformPoint(_corkIn) + bot.up * ((tin ? 0.15f : 0.05f) * (1f - push));
            var at2 = t < 10.9f ? _corkBar + Vector3.up * (0.05f * (1f - to)) : Vector3.Lerp(_corkBar, mouth, carry) + Vector3.up * (0.03f * Mathf.Sin(carry * Mathf.PI));
            var way2 = Vector3.Slerp(Vector3.up, bot.up, carry);
            var stand2 = Quaternion.FromToRotation(Vector3.up, way2) * Standing;
            LayOn(true, tin ? Tin : Cork, at2, stand2, Mathf.Min(to, 1f - away), Ease5((t - 10.68f) / 0.2f) * (1f - away));
            if (t > 10.88f)
            {
                _cork!.rotation = stand2 * _corkInQ;
                _cork.position += at2 - MidOf(_cork);
                if (_corkOut && t > 11.5f)
                {
                    _cork.SetParent(bot, true);   // (in: the bottle's own again, wherever it goes)
                    _corkOut = false;
                }
            }
        }

        /// <summary>Her left hand at ease on the bar there: palm down, the fingers softly bent, pointing in and forward.</summary>
        void Rest(Vector3 spot, float w)
        {
            var rig = RigOf(true);
            if (rig?.Hand == null || !PalmFrame(rig, out _, out var f, out var n))
                return;
            Vector3 want = (Flat(transform.forward).normalized * 0.8f + transform.right * 0.6f - Vector3.up * 0.12f).normalized;
            var turn = Quaternion.LookRotation(want, Vector3.ProjectOnPlane(Vector3.up, want)) * Quaternion.Inverse(Quaternion.LookRotation(f, -n));
            Wrist(true, Quaternion.Slerp(Quaternion.identity, turn, w) * _handL!.rotation);
            Relax(true, w, 0.12f);
            PalmFrame(rig, out var c, out _, out _);
            var d = (spot + Vector3.up * 0.034f - c) * w;
            var clear = _armL!.position - transform.right * 0.3f - Vector3.up * 0.3f;
            ArmIK(_armL!, _foreL!, _handL!, _handL!.position + d, Vector3.Lerp(_foreL!.position + d * 0.5f, clear, Smooth(Mathf.Clamp01(d.magnitude / 0.2f))), 1f);
        }

        float _barY, _overAt = -9f;
        /// <summary>After a take the hand it kept over the wood comes down to her side by and by, not in one frame.</summary>
        void OverBarAfter()
        {
            float w = 1f - Ease5((_t - _overAt) / 0.7f);
            if (_take == null && w > 0f && _propL == null)
                OverBar(true, _barY, w);
        }

        /// <summary>An empty hand over the bar stays over it: no fingertip goes into the wood on its way back to her side.</summary>
        void OverBar(bool left, float barY, float w)
        {
            var r = RigOf(left);
            if (r?.Hand == null)
                return;
            float up = 0f;
            var f = Flat(transform.forward).normalized;
            void Look(Vector3 p)
            {
                float over = Smooth(Mathf.InverseLerp(0.2f, 0.3f, Vector3.Dot(p - transform.position, f)));
                up = Mathf.Max(up, (barY + 0.006f - p.y) * over);
            }
            foreach (var q in r.Fingers)
                if (q[2] != null)
                    Look(Pad(q));
            Look(r.Hand.position - Vector3.up * 0.03f);
            up *= w;
            if (up <= 0f)
                return;
            var arm = left ? _armL! : _armR!;
            var fore = left ? _foreL! : _foreR!;
            ArmIK(arm, fore, r.Hand, r.Hand.position + Vector3.up * up, fore.position, 1f);
        }

        void DropCork()
        {
            if (_cork != null && _corkOut)
                Destroy(_cork.gameObject);
            _cork = null;
            _corkOut = false;
        }

        /// <summary>Labs: what her hands are on now (left hand, the thing, its name).</summary>
        public IEnumerable<(bool Left, GameObject Thing, string Name)> LabThings()
        {
            if (_propR != null) yield return (false, _propR, _modelR);
            if (_propL != null) yield return (true, _propL, _modelL);
            if (_take == null) yield break;
            float t = TakeT(_take);
            if (_cork != null && _corkOut && t > CorkGrab && t < CorkDown) yield return (true, _cork.gameObject, Cork);
            if (_tap != null && t > TapReach + 0.75f && t < TapOff + 0.1f) yield return (false, _tap.Handle.gameObject, TapHandle);
        }
    }
}
