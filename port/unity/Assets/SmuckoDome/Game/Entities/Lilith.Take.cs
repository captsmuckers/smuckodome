using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Takes (2026-12-21, the owner: "her arms are still moving weird, in a fake way, not like a real person would move them"):
    /// a job at the counter is one captured performance, start to end, and it has her whole body: no pose made from maths over
    /// it, no spring, no hand flown to a target. She stands where the performer's own hand comes down on the spot
    /// (<see cref="TakeOf"/>: the bar plans her walk there), and what is left over (the counter's height, a few centimetres) is a
    /// smooth offset between one contact and the next, so the performer's arcs and timing stay.
    /// <para>What she handles is one object throughout: it is let go of where her hand put it, and stands there; picked up, it
    /// is the same one that stood there.</para>
    /// </summary>
    public sealed partial class Lilith
    {
        /// <summary>What a hand does at a moment of a take.</summary>
        public enum Touch
        {
            /// <summary>Nothing to meet: the clip's hand, raised by the counter's height difference.</summary>
            Free,
            /// <summary>What it holds stands on the counter, there where the performer put it.</summary>
            Stand,
            /// <summary>The hand closes round what stands on the counter.</summary>
            Take,
            /// <summary>What it holds is on the customer's mark.</summary>
            Mark,
            /// <summary>Out of sight, under the counter: it stays there.</summary>
            Stow,
            /// <summary>The bottle's mouth is over the glass (from this moment, to the next of the same kind).</summary>
            Pour,
            /// <summary>The shelf under the bar, in front of her.</summary>
            Under,
            /// <summary>Held up before her, over the bar.</summary>
            Front,
        }

        /// <summary>One moment: clip seconds, the hand, what it does there; Open: it lets go here.</summary>
        public readonly struct TakeKey
        {
            public readonly float T;
            public readonly bool Left, Open;
            public readonly Touch Do;
            /// <summary>Free: this much higher than the counter's difference makes it (m).</summary>
            public readonly float Up;
            public TakeKey(float t, bool left, Touch what, bool open = false, float up = 0f) { T = t; Left = left; Do = what; Open = open; Up = up; }
        }

        /// <summary>A captured performance: its clip, the part of it that's used, how fast, and its moments.</summary>
        public sealed class TakeSpec
        {
            public string Clip = "";
            public float From, To, Pace = 0.9f;
            /// <summary>Nobody's drink: she can look up from it.</summary>
            public bool Chore;
            public TakeKey[] Keys = Array.Empty<TakeKey>();
            /// <summary>When the drink is on the mark (clip seconds), and how far to her right of her that is (m).</summary>
            public float MarkT, MarkRight;
            /// <summary>At the counter (its height made up for); else somewhere else in the bar.</summary>
            public bool Counter = true;
            /// <summary>Between its contacts her hands are this much further out in front of her than his (m).</summary>
            public float Out;
            /// <summary>How much smaller than the performer's it is played (0: as he did it): every joint that much nearer to how the part starts.</summary>
            public float Calm;
            /// <summary>Another performance in the middle of it (a shake): the clip and its part, from this moment on; then it goes on
            /// where it was.</summary>
            public string Mid = "";
            public float MidAt, MidFrom, MidTo;
            /// <summary>At the back bar: which hand closes on something there, and when (clip seconds). She stands to it so that hand goes to the shelf
            /// (the performer had shelves all round him; hers met the air beside it).</summary>
            public (bool Left, float T)[] Grabs = Array.Empty<(bool, float)>();
            /// <summary>Up to the bottles, not down to the console.</summary>
            public bool High;
            /// <summary>Her hands this much further out in front of her in the middle part than his (m): she has a bust.</summary>
            public float MidOut;
            float MidLen => Mid != "" ? MidTo - MidFrom : 0f;
            public float Length => (To - From + MidLen) / Pace;
            public float MarkAt => At(MarkT);
            /// <summary>Seconds from the take's start to a clip moment.</summary>
            public float At(float t) => (t - From + (t > MidAt ? MidLen : 0f)) / Pace;
        }

        const bool Lh = true, Rh = false;

        /// <summary>The serving takes (The Mighty Cat's bartender). pour: a glass in her left hand and a bottle in her right as she
        /// comes to the counter; the glass goes down, the bottle is opened, poured and put back, and the glass goes over to him.</summary>
        public static readonly Dictionary<string, TakeSpec> Takes = new Dictionary<string, TakeSpec>(StringComparer.Ordinal)
        {
            ["pour"] = new TakeSpec
            {
                Clip = "Serve_Pour_Drink_01", From = 1.3f, To = 11.9f, MarkT = 10.05f, MarkRight = 0.03f, Out = 0.03f,
                Keys = new[]
                {
                    new TakeKey(2.2f, Lh, Touch.Stand), new TakeKey(2.5f, Lh, Touch.Stand, true),
                    new TakeKey(3.5f, Lh, Touch.Free), new TakeKey(4.8f, Lh, Touch.Free),
                    new TakeKey(9.45f, Lh, Touch.Take), new TakeKey(9.7f, Lh, Touch.Stand),
                    new TakeKey(10.05f, Lh, Touch.Mark), new TakeKey(10.35f, Lh, Touch.Mark, true),
                    new TakeKey(3.4f, Rh, Touch.Front), new TakeKey(4.65f, Rh, Touch.Front), new TakeKey(5.7f, Rh, Touch.Pour), new TakeKey(8.0f, Rh, Touch.Pour),
                    new TakeKey(9.55f, Rh, Touch.Stand), new TakeKey(9.85f, Rh, Touch.Stand), new TakeKey(10.6f, Rh, Touch.Front), new TakeKey(11.75f, Rh, Touch.Front),   // (she keeps hold of it: it goes under the counter after)
                },
            },
            // the same with a shaker: the glass down, a shake over her shoulder with both hands, opened, poured
            ["shake"] = new TakeSpec
            {
                Clip = "Serve_Pour_Drink_01", From = 1.3f, To = 11.9f, MarkT = 10.05f, MarkRight = 0.03f, Out = 0.045f, Mid = "Flair_Shaker_01", MidAt = 3.25f, MidFrom = 11.0f, MidTo = 16.6f, MidOut = 0.035f,
                Keys = new[]
                {
                    new TakeKey(2.2f, Lh, Touch.Stand), new TakeKey(2.5f, Lh, Touch.Stand, true),
                    new TakeKey(3.25f, Lh, Touch.Free), new TakeKey(4.8f, Lh, Touch.Free),
                    new TakeKey(9.45f, Lh, Touch.Take), new TakeKey(9.7f, Lh, Touch.Stand),
                    new TakeKey(10.05f, Lh, Touch.Mark), new TakeKey(10.35f, Lh, Touch.Mark, true),
                    new TakeKey(3.4f, Rh, Touch.Front), new TakeKey(4.65f, Rh, Touch.Front), new TakeKey(5.7f, Rh, Touch.Pour), new TakeKey(8.0f, Rh, Touch.Pour),
                    new TakeKey(9.55f, Rh, Touch.Stand), new TakeKey(9.85f, Rh, Touch.Stand), new TakeKey(10.6f, Rh, Touch.Front), new TakeKey(11.75f, Rh, Touch.Front),
                },
            },
            // a beer: a glass from over the taps in her left hand, the handle pulled with her right, the glass filling under it
            ["pull"] = new TakeSpec
            {
                Clip = "Serve_Pour_Beer_02", From = 1.75f, To = 7.4f,
                Keys = new[]
                {
                    new TakeKey(2.3f, Lh, Touch.Under), new TakeKey(2.45f, Lh, Touch.Under), new TakeKey(3.3f, Lh, Touch.Free, false, 0.05f),
                    new TakeKey(6.6f, Lh, Touch.Free, false, 0.05f), new TakeKey(7.3f, Lh, Touch.Free),
                    new TakeKey(2.6f, Rh, Touch.Free), new TakeKey(7.2f, Rh, Touch.Free),
                },
            },
            // a drink she brings in her left hand, put down in front of him
            ["setleft"] = new TakeSpec
            {
                Clip = "Serve_Pour_Drink_01", From = 9.3f, To = 11.9f, MarkT = 10.05f, MarkRight = 0.03f,
                Keys = new[] { new TakeKey(10.05f, Lh, Touch.Mark), new TakeKey(10.35f, Lh, Touch.Mark, true) },
            },
            // an empty glass taken back from him: the reach over the counter, her hand closing on it, and back
            ["clear"] = new TakeSpec
            {
                Clip = "Serve_Pour_Drink_08", From = 12.5f, To = 15.0f, MarkRight = -0.09f,
                Keys = new[] { new TakeKey(13.65f, Rh, Touch.Take), new TakeKey(13.95f, Rh, Touch.Stand) },
            },
            // off the back bar with her right hand alone; put back on it the same way; a scratcher off the console
            ["reach"] = new TakeSpec { Clip = "Shelf_Reach", From = 0.7f, To = 2.3f, Counter = false, High = true, Grabs = new[] { (false, 1.63f) } },
            ["low"] = new TakeSpec { Clip = "Shelf_Low", From = 0f, To = 2.0f, Counter = false, Grabs = new[] { (false, 1.55f) } },
            // her own glass and rag on the counter: taken, polished, put back where they were (no wiping: the rag won't lie flat under her hand)
            ["polish"] = new TakeSpec
            {
                Clip = "Idle_Polish_Glasss_02", From = 0.6f, To = 13.4f, Out = 0.06f, Chore = true,   // (the glass clear of her)
                Keys = new[]
                {
                    new TakeKey(1.35f, Lh, Touch.Take), new TakeKey(1.6f, Lh, Touch.Stand), new TakeKey(2.1f, Lh, Touch.Free), new TakeKey(11.7f, Lh, Touch.Free), new TakeKey(12.3f, Lh, Touch.Stand), new TakeKey(12.6f, Lh, Touch.Stand, true),
                    new TakeKey(1.3f, Rh, Touch.Take), new TakeKey(1.5f, Rh, Touch.Stand), new TakeKey(2.1f, Rh, Touch.Free), new TakeKey(11.7f, Rh, Touch.Free), new TakeKey(12.3f, Rh, Touch.Stand), new TakeKey(12.6f, Rh, Touch.Stand, true),
                },
            },
            ["polish2"] = new TakeSpec
            {
                Clip = "Idle_Polish_Glasss_01", From = 0.6f, To = 9.0f, Out = 0.06f, Chore = true,
                Keys = new[]
                {
                    new TakeKey(1.35f, Lh, Touch.Take), new TakeKey(1.6f, Lh, Touch.Stand), new TakeKey(2.1f, Lh, Touch.Free), new TakeKey(7.5f, Lh, Touch.Free), new TakeKey(8.1f, Lh, Touch.Stand), new TakeKey(8.4f, Lh, Touch.Stand, true),
                    new TakeKey(1.55f, Rh, Touch.Take), new TakeKey(1.7f, Rh, Touch.Stand), new TakeKey(2.2f, Rh, Touch.Free), new TakeKey(7.4f, Rh, Touch.Free), new TakeKey(8.0f, Rh, Touch.Stand), new TakeKey(8.3f, Rh, Touch.Stand, true),
                },
            },
            // a drink she brings in her right hand, put down in front of him
            ["set"] = new TakeSpec
            {
                Clip = "Serve_Pour_Drink_08", From = 12.0f, To = 15.2f, MarkT = 13.65f, MarkRight = -0.09f,
                Keys = new[] { new TakeKey(13.65f, Rh, Touch.Mark), new TakeKey(13.95f, Rh, Touch.Mark, true) },
            },
            // the bottle in her right hand goes back just under the counter: the first of a longer reach down (all of it would have her
            // bent over his drink); from there she eases back up into standing
            ["stow"] = new TakeSpec
            {
                Clip = "Serve_Pour_Beer_03", From = 0.85f, To = 1.8f, Calm = 0.55f, Keys = new[] { new TakeKey(1.68f, Rh, Touch.Stow, true) },
            },
            // the back bar: her left hand up to the glasses, then her right to the bottles
            ["fetch"] = new TakeSpec { Clip = "Shelf_Reach", From = 0f, To = 2.4f, Counter = false, High = true, Grabs = new[] { (true, 0.5f), (false, 1.62f) } },
        };

        public static TakeSpec? TakeOf(string name) => Takes.TryGetValue(name, out var t) ? t : null;

        // ------------------------------------------------------------------ one take, running

        sealed class HandTrack
        {
            public readonly List<TakeKey> Keys = new List<TakeKey>();
            /// <summary>The clip's own holding point at each key, in her frame (sampled from the clip on her body).</summary>
            public readonly List<Vector3> Raw = new List<Vector3>();
            public int Done;
            /// <summary>Where the thing it takes stood.</summary>
            public Vector3? TakeAt;
        }

        sealed class TakeRun
        {
            public TakeSpec S = null!;
            public float T0;
            public Vector3 Mark;
            public float Top;
            public readonly HandTrack R = new HandTrack(), L = new HandTrack();
            /// <summary>What came to the counter in each hand (a pour: the glass left, the bottle right).</summary>
            public GameObject? Glass, Bottle;
            public string GlassModel = "", BottleModel = "", Fill = "";
            public bool InMid;
            public System.Action? OnTake;
        }
        TakeRun? _take;
        /// <summary>How much the take has her (0..1): the layers over the clips leave as it comes in.</summary>
        float _takeW;

        /// <summary>Clip seconds now.</summary>
        float TakeT(TakeRun k)
        {
            float t = k.S.From + (_t - k.T0) * k.S.Pace;
            if (k.S.Mid == "" || t <= k.S.MidAt)
                return t;
            return Mathf.Max(k.S.MidAt, t - (k.S.MidTo - k.S.MidFrom));
        }

        /// <summary>The middle part's own clip seconds now (negative: not in it).</summary>
        float MidT(TakeRun k)
        {
            float t = k.S.From + (_t - k.T0) * k.S.Pace - k.S.MidAt;
            return k.S.Mid != "" && t > 0f && t < k.S.MidTo - k.S.MidFrom ? k.S.MidFrom + t : -1f;
        }

        /// <summary>Blends into a clip from this moment of it (clip seconds). Unity takes the offset times the Animator's speed when
        /// it next runs: a take from 12 s in ran 1.8 s behind her clock, and the glass left her hand before she had reached over
        /// (2026-12-21). So the speed it will play at is set here too.</summary>
        void Into(string clip, float fade, float from, float speed)
        {
            _anim!.speed = speed;
            _anim.CrossFadeInFixedTime(clip, fade, 0, from / speed);
        }

        /// <summary>Into the middle part and out of it.</summary>
        void MidClip(TakeRun k)
        {
            float m = MidT(k);
            if (m >= 0f == k.InMid || _anim == null)
                return;
            k.InMid = m >= 0f;
            if (k.InMid)
                Into(k.S.Mid, 0.45f, m, k.S.Pace);
            else
                Into(k.S.Clip, 0.45f, TakeT(k), k.S.Pace);
        }

        /// <summary>The counter's top over her floor, less the performer's: his counter is this much lower at her size (m).</summary>
        const float TopLift = 0.09f;

        readonly Dictionary<string, (List<Vector3> r, List<Vector3> l)> _sampled = new Dictionary<string, (List<Vector3>, List<Vector3>)>();

        readonly Dictionary<string, (List<(Transform b, Quaternion q)> pose, Vector3 hips)> _calm = new Dictionary<string, (List<(Transform, Quaternion)>, Vector3)>();
        float _calmW;
        string _calmOf = "";

        /// <summary>Right after the clip: a take played smaller than the performer did.</summary>
        void Calmer(float dt)
        {
            float to = 0f;
            if (_take != null && _take.S.Calm > 0f)
            {
                to = _take.S.Calm;
                foreach (var kv in Takes)
                    if (kv.Value == _take.S)
                        _calmOf = kv.Key;
            }
            _calmW = Mathf.MoveTowards(_calmW, to, dt / (to > 0f ? 0.6f : 1.8f));   // (let go of slower than the clip blends out)
            if (_calmW <= 0f || !_calm.TryGetValue(_calmOf, out var c) || _anim == null)
                return;
            foreach (var (b, q) in c.pose)
                b.localRotation = Quaternion.Slerp(b.localRotation, q, _calmW);
            var hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
            hips.localPosition = Vector3.Lerp(hips.localPosition, c.hips, _calmW);
        }

        /// <summary>Every take's clip sampled at its keys on her own body, once, before she's first seen: where the performer's hands
        /// are, in her frame.</summary>
        void SampleTakes()
        {
            if (_anim == null || _hand == null || _handL == null)
                return;
            bool root = _anim.applyRootMotion;
            var cull = _anim.cullingMode;
            _anim.applyRootMotion = false;   // (her pose in her own frame, not carried along by the clip)
            _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // (nobody sees her yet: her bones would stay as they are)
            foreach (var kv in Takes)
            {
                var s = kv.Value;
                if (!_len.TryGetValue(s.Clip, out float len))
                    continue;
                var r = new List<Vector3>();
                var l = new List<Vector3>();
                foreach (var k in s.Keys)
                {
                    _anim.Play(s.Clip, 0, Mathf.Clamp01(k.T / len));
                    _anim.Update(0f);
                    if (PalmFrame(RigOf(k.Left)!, out var c, out _, out var n))
                    {
                        var side = Vector3.ProjectOnPlane(n, Vector3.up);
                        (k.Left ? l : r).Add(transform.InverseTransformPoint(c + (side.sqrMagnitude > 1e-4f ? side.normalized : n) * 0.03f));
                    }
                    else
                        (k.Left ? l : r).Add(transform.InverseTransformPoint((k.Left ? _handL : _hand).position));
                }
                _sampled[kv.Key] = (r, l);
                if (s.Grabs.Length > 0)
                {
                    var to = new List<float>();
                    foreach (var (left, at) in s.Grabs)
                    {
                        _anim.Play(s.Clip, 0, Mathf.Clamp01(at / len));
                        _anim.Update(0f);
                        var h = transform.InverseTransformPoint((left ? _handL : _hand).position);
                        to.Add(Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg);
                    }
                    _grabYaw[kv.Key] = to;
                    Debug.Log("lilith: " + kv.Key + " grabs at " + string.Join(", ", to.ConvertAll(a => a.ToString("0"))) + " degrees");
                }
                if (s.Calm > 0f)
                {
                    _anim.Play(s.Clip, 0, Mathf.Clamp01(s.From / len));
                    _anim.Update(0f);
                    var pose = new List<(Transform, Quaternion)>();
                    for (var hb = HumanBodyBones.Hips; hb <= HumanBodyBones.RightHand; hb++)
                        if (_anim.GetBoneTransform(hb) is Transform b)
                            pose.Add((b, b.localRotation));
                    var hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
                    _calm[kv.Key] = (pose, hips.localPosition);
                }
            }
            SampleHeld();
            SampleTurns();   // (Lilith.Walk.cs)
            _anim.applyRootMotion = root;
            _anim.cullingMode = cull;
            _anim.Rebind();
            _anim.Update(0f);
        }

        System.Action? _onTake;
        /// <summary>What stands on the counter for the take to pick up (her right hand's, her left's; model names).</summary>
        (GameObject? r, string rm, GameObject? l, string lm) _waiting;

        /// <summary>Starts a take now (her clock t0): what's in her hands is what it works with.</summary>
        void BeginTake(string name, float t0, Vector3 mark, string? fill)
        {
            if (_anim == null || !Takes.TryGetValue(name, out var s) || !_sampled.TryGetValue(name, out var raw))
                return;
            var k = new TakeRun { S = s, T0 = t0, Mark = mark, Top = mark.y, Fill = fill ?? "" };
            int ir = 0, il = 0;
            foreach (var key in s.Keys)
            {
                var h = key.Left ? k.L : k.R;
                h.Keys.Add(key);
                h.Raw.Add(key.Left ? raw.l[il++] : raw.r[ir++]);
            }
            (k.Glass, k.GlassModel) = (_propL, _modelL);
            (k.Bottle, k.BottleModel) = (_propR, _modelR);
            if (_waiting.r != null) (k.Bottle, k.BottleModel) = (_waiting.r, _waiting.rm);
            if (_waiting.l != null) (k.Glass, k.GlassModel) = (_waiting.l, _waiting.lm);
            _waiting = default;
            (k.OnTake, _onTake) = (_onTake, null);
            if (_tailAge > 0.7f)
                _tailR = _tailL = Vector3.up * (TopLift * Smooth(_counterW));
            _takeBegan = _t;
            _take = k;
            _grabs = _grabYaw.TryGetValue(name, out var gy) ? gy : null;
            _grab0 = transform.eulerAngles.y;
            _goals.Clear();
            Into(s.Clip, 0.45f, TakeT(k), s.Pace);
            _oneShot = s.Clip;
            _oneShotEnd = t0 + s.Length;
        }

        void EndTake()
        {
            var k = _take;
            if (k == null)
                return;
            _take = null;
            _tilt = 0f;
            StopFlow();
            LetTapGo();
            DropCork();
            (_tailR, _tailL, _tailAge) = (_nowR, _nowL, 0f);
        }

        /// <summary>How much the bottle goes with her hand (0 upright .. 1): eased into the pour and out of it.</summary>
        float PourLed()
        {
            if (_take == null)
                return 0f;
            float a = -1f, b = -1f, t = TakeT(_take);
            foreach (var k in _take.R.Keys)
                if (k.Do == Touch.Pour)
                {
                    if (a < 0f) a = k.T;
                    b = k.T;
                }
            if (_take.S.Mid != "")
            {
                // (shaken: it goes wherever her hands take it)
                float m = _take.S.From + (_t - _take.T0) * _take.S.Pace - _take.S.MidAt, len = _take.S.MidTo - _take.S.MidFrom;
                float w = Smooth(Mathf.Clamp01((m - 0.1f) / 0.5f)) * Smooth(Mathf.Clamp01((len - 0.1f - m) / 0.6f));
                if (w > 0f)
                    return w;
            }
            return a < 0f ? 0f : Smooth(Mathf.Clamp01((t - (a - 0.6f)) / 0.45f)) * Smooth(Mathf.Clamp01((b + 0.65f - t) / 0.6f));
        }

        /// <summary>The place a key asks for (world): where the held thing's holding point must be.</summary>
        Vector3 PlaceOf(TakeRun k, HandTrack h, int i)
        {
            var key = h.Keys[i];
            var clip = transform.TransformPoint(h.Raw[i]);
            string model = key.Left ? k.GlassModel : k.BottleModel;
            float up = k.Top + PropHeight(model) * GripAt(model);
            switch (key.Do)
            {
                case Touch.Stand:
                    for (int j = i - 1; j >= 0; j--)   // (it stands where it was first put, till it's moved)
                        if (h.Keys[j].Do == Touch.Stand || h.Keys[j].Do == Touch.Take)
                            return PlaceOf(k, h, j);
                    return InFront(new Vector3(clip.x, up, clip.z), !key.Left);
                case Touch.Take:
                    if ((key.Left ? k.Glass : k.Bottle) is GameObject there && there.transform.parent == transform.parent)
                        return h.TakeAt ??= there.transform.position;   // (where it stands)
                    if (h.TakeAt is Vector3 was)
                        return was;
                    for (int j = i - 1; j >= 0; j--)
                        if (h.Keys[j].Do == Touch.Stand)
                            return PlaceOf(k, h, j);
                    return new Vector3(clip.x, up, clip.z);
                case Touch.Mark:
                    return new Vector3(k.Mark.x, up, k.Mark.z);
                case Touch.Stow:
                    return transform.position + Vector3.up * (k.Top - transform.position.y - 0.24f) + transform.forward * 0.16f + transform.right * 0.12f;
                case Touch.Front:   // (before her, a hand over the bar, a little to the side that holds it)
                    return transform.position + Vector3.up * (k.Top - transform.position.y + 0.13f) + transform.forward * 0.4f + transform.right * (key.Left ? -0.07f : 0.07f);
                case Touch.Under:   // (the shelf under the bar, in front of her)
                    return transform.position + Vector3.up * (k.Top - transform.position.y - 0.13f) + transform.forward * 0.27f - transform.right * 0.1f;
                default:
                    return clip + Vector3.up * (TopLift + key.Up) + transform.forward * k.S.Out;
            }
        }

        /// <summary>Not further out to her side than a bent arm.</summary>
        Vector3 InFront(Vector3 p, bool right)
        {
            var l = transform.InverseTransformPoint(p);
            l.x = right ? Mathf.Min(l.x, 0.25f) : Mathf.Max(l.x, -0.25f);
            return transform.TransformPoint(l);
        }

        static bool Pin(TakeKey a, TakeKey b) => (a.Do == Touch.Stand || a.Do == Touch.Take || a.Do == Touch.Mark || a.Do == Touch.Front) && !a.Open
            && (a.Do == b.Do || a.Do == Touch.Take && b.Do == Touch.Stand);

        /// <summary>The offset of one hand now (world), and how firmly its thing is held to a place (Fix 0..1, At).</summary>
        Vector3 OffsetNow(TakeRun k, HandTrack h, float t, out float fix, out Vector3 at)
        {
            fix = 0f;
            at = default;
            Vector3 D(int i) => PlaceOf(k, h, i) - transform.TransformPoint(h.Raw[i]);
            int n = h.Keys.Count;
            float lift = k.S.Counter ? TopLift : 0f;
            if (n == 0)
                return Vector3.up * lift;
            const float Near = 0.32f;
            float sum = 0f;
            for (int i = 0; i < n; i++)
                if (h.Keys[i].Do is Touch.Stand or Touch.Take or Touch.Mark or Touch.Front)
                {
                    // (approaching: the last bit is exact; let go: the hand is free at once)
                    float f = t <= h.Keys[i].T ? 1f - (h.Keys[i].T - t) / Near : h.Keys[i].Open ? 0f : i + 1 < n && Pin(h.Keys[i], h.Keys[i + 1]) && t <= h.Keys[i + 1].T ? 1f : 1f - (t - h.Keys[i].T) / Near;
                    if (f <= 0f)
                        continue;
                    // (between two places: from the one to the other, not a switch)
                    at += PlaceOf(k, h, i) * f;
                    sum += f;
                    fix = Mathf.Max(fix, f);
                }
            if (sum > 0f)
                at /= sum;
            fix = Smooth(Mathf.Clamp01(fix));
            if (t <= h.Keys[0].T)
                return Vector3.Lerp(Vector3.up * lift, D(0), Smooth(Mathf.InverseLerp(h.Keys[0].T - 1f, h.Keys[0].T, t)));
            for (int i = 1; i < n; i++)
                if (t <= h.Keys[i].T)
                    return Vector3.Lerp(D(i - 1), D(i), Smooth(Mathf.InverseLerp(h.Keys[i - 1].T, h.Keys[i].T, t)));
            // (after the last: back to the clip's own hands, resting on the counter)
            return Vector3.Lerp(D(n - 1), Vector3.up * lift, Smooth(Mathf.InverseLerp(h.Keys[n - 1].T, h.Keys[n - 1].T + 1f, t)));
        }

        /// <summary>Before the grips: both hands moved by their offsets, each elbow kept in the performer's plane.</summary>
        readonly Dictionary<string, List<float>> _grabYaw = new Dictionary<string, List<float>>();
        List<float>? _grabs;
        float _grab0;

        /// <summary>At the back bar: she comes round so the hand that takes something goes straight to the shelf, and it gets there.</summary>
        void ToTheShelf(TakeRun k)
        {
            if (_grabs == null || k.S.Grabs.Length != _grabs.Count)
                return;
            float t = TakeT(k);
            // (his hips went round to the shelf beside him, and his hands with them: hers stay on the one in front of her)
            transform.rotation = Quaternion.Euler(0f, _grab0 - HipYaw() * 0.92f * Smooth(Mathf.Clamp01((_t - _takeBegan) / 0.3f)), 0f);
            if (!k.S.High)
                return;
            var shelf = Quaternion.Euler(0f, _grab0, 0f) * Vector3.forward;
            foreach (var (left, at) in k.S.Grabs)
            {
                float w = Smooth(1f - Mathf.Clamp01(Mathf.Abs(t - at) / 0.4f));
                var arm = left ? _armL! : _armR!;
                var fore = left ? _foreL! : _foreR!;
                var hand = left ? _handL! : _hand!;
                if (w <= 0f)
                    continue;
                var p = hand.position;
                var flat = Vector3.ProjectOnPlane(p - transform.position, shelf);
                // (the nearer of the two rows she can reach, by the bottles' necks; its edge is 0.7 m from where she stands)
                float y = transform.position.y + (p.y - transform.position.y > 1.74f ? 1.95f : 1.52f);
                var to = transform.position + shelf * 0.7f + Vector3.ProjectOnPlane(flat, Vector3.up) * 0.6f;
                to.y = y;
                ArmIK(arm, fore, hand, Vector3.Lerp(p, to, w), Vector3.Lerp(fore.position, (arm.position + to) * 0.5f - Vector3.up * 0.25f, w), 1f);
            }
        }

        void TakeHands(float dt)
        {
            _takeW = Mathf.MoveTowards(_takeW, _take != null ? 1f : 0f, dt / 0.45f);
            string idle = _oneShot != "" ? _oneShot : _idle;
            bool on = NewBody && (_take != null ? _take.S.Counter : _walk == null && OnCounter.Contains(idle));
            _counterW = Mathf.MoveTowards(_counterW, on ? 1f : 0f, dt / 0.45f);
            _ownStance = Mathf.MoveTowards(_ownStance, _walk == null && (on || OwnStance.Contains(idle)) ? 1f : 0f, dt / 0.45f);
            if (!ArmBones())
                return;
            if (_take != null)
            {
                ToTheShelf(_take);
                MidClip(_take);
                Straighter();
                Moments(_take, TakeT(_take));   // (it may end here)
            }
            if (_take == null)
            {
                // (what the last take left her hands with goes over into the idle's)
                _tailAge += dt;
                float gone = Smooth(Mathf.Clamp01(_tailAge / 0.7f));
                _roomW = Mathf.MoveTowards(_roomW, idle == "Interact_Lean_Listen_02" || idle == "Interact_Point_03" ? 1f : 0f, dt / 0.6f);
                // (a drink standing there: her hands stay on her side of it)
                if (_t >= _wayAt)
                {
                    _wayAt = _t + 0.5f;
                    _way = _walk == null && idle == "BarChatLean" && InTheWay();
                }
                _wayW = Mathf.MoveTowards(_wayW, _way && idle == "BarChatLean" ? 1f : 0f, dt / 0.7f);
                var rest = Vector3.up * (TopLift * Smooth(_counterW)) + transform.forward * (0.022f * Smooth(_roomW) - 0.09f * Smooth(_wayW));
                Shift(false, Vector3.Lerp(_tailR, rest, gone));
                Shift(true, Vector3.Lerp(_tailL, rest, gone));
                return;
            }
            float t = TakeT(_take);
            float tilt = TiltAt(_take, t);
            if (tilt <= 0.01f && _propR != null && _take.Glass != null)
            {
                var to = Flat(_take.Glass.transform.position - _propR.transform.position);
                _tiltTo = to.sqrMagnitude > 1e-4f && Vector3.Dot(to.normalized, -transform.right) > 0.5f ? to.normalized : -transform.right;
            }
            _tilt = tilt;
            foreach (bool left in new[] { false, true })
            {
                var o = OffsetNow(_take, left ? _take.L : _take.R, t, out _, out _);
                float mid = _take.S.From + (_t - _take.T0) * _take.S.Pace - _take.S.MidAt, midLen = _take.S.MidTo - _take.S.MidFrom;
                if (_take.S.MidOut > 0f)
                    o += transform.forward * (_take.S.MidOut * Smooth(Mathf.Clamp01(mid / 0.6f)) * Smooth(Mathf.Clamp01((midLen - mid) / 0.6f)));
                o *= Smooth(_take.S.Counter ? _counterW : _takeW);
                if (_take.S.Counter && (left ? _propL : _propR) != null)
                {   // (the performer swings the bottle right out to his side: she keeps it by her)
                    var hp = transform.InverseTransformPoint((left ? _handL! : _hand!).position + o);
                    float outside = Mathf.Abs(hp.x) - 0.23f;
                    if (outside > 0f)
                        o -= transform.right * (Mathf.Sign(hp.x) * outside * 0.88f * Smooth(_takeW));
                }
                // (one take after another: from the last one's offset)
                float since = _t - _takeBegan;
                if (since < 0.5f)
                    o = Vector3.Lerp(left ? _tailL : _tailR, o, Smooth(Mathf.Clamp01(since / 0.5f)));
                Shift(left, o);
                if (left) _nowL = o; else _nowR = o;
            }
        }

        /// <summary>Each hand's offset now, and as the last take left it.</summary>
        Vector3 _nowR, _nowL, _tailR, _tailL;
        /// <summary>Two of his gestures pass a finger's breadth too close to her chest: her hands that much further out.</summary>
        float _roomW, _wayW, _wayAt;
        bool _way;
        float _tailAge = 9f, _takeBegan = -9f;

        bool ArmBones()
        {
            if (_anim == null)
                return false;
            _armR ??= _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _foreR ??= _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _armL ??= _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _foreL ??= _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _chestBone ??= _anim.GetBoneTransform(HumanBodyBones.Chest);
            _spineBone ??= _anim.GetBoneTransform(HumanBodyBones.Spine);
            return _armR != null && _foreR != null && _armL != null && _foreL != null && _hand != null && _handL != null;
        }

        /// <summary>A hand moved by d; the elbow stays in the plane the performer had it in, the hand keeps its turn.</summary>
        void Shift(bool left, Vector3 d)
        {
            var arm = left ? _armL! : _armR!;
            var fore = left ? _foreL! : _foreR!;
            var hand = left ? _handL! : _hand!;
            if (d.sqrMagnitude < 1e-8f)
                return;
            ArmIK(arm, fore, hand, hand.position + d, fore.position + d * 0.5f, 1f);
        }

        /// <summary>A spot a little past her arm: she leans to it from the waist, so much as it needs (nothing within a soft arm's reach).</summary>
        void LeanFor(bool left, Vector3 d)
        {
            var arm = left ? _armL! : _armR!;
            var fore = left ? _foreL! : _foreR!;
            var hand = left ? _handL! : _hand!;
            float len = (Vector3.Distance(arm.position, fore.position) + Vector3.Distance(fore.position, hand.position)) * 0.96f;
            var to = hand.position + d;
            float far = Vector3.Distance(arm.position, to) - len;
            if (far <= 0f || _spineBone == null || _chestBone == null)
                return;
            float up = Mathf.Max(0.2f, arm.position.y - _spineBone.position.y);
            float deg = Mathf.Min(14f, far / up * Mathf.Rad2Deg * 1.15f);
            Vector3 was = hand.position;
            _spineBone.rotation = Quaternion.AngleAxis(deg * 0.6f, transform.right) * _spineBone.rotation;
            _chestBone.rotation = Quaternion.AngleAxis(deg * 0.4f, transform.right) * _chestBone.rotation;
            if (_neck != null)
                _neck.rotation = Quaternion.AngleAxis(-deg * 0.8f, transform.right) * _neck.rotation;
            Shift(left, was - hand.position);   // (the hand hasn't gone anywhere by that)
        }

        /// <summary>What happens on the way: a glass or the bottle let go of, or taken again.</summary>
        void Moments(TakeRun k, float t)
        {
            foreach (var h in new[] { k.R, k.L })
                while (h.Done < h.Keys.Count && t >= h.Keys[h.Done].T)
                {
                    var key = h.Keys[h.Done];
                    var place = PlaceOf(k, h, h.Done);
                    h.Done++;
                    ref GameObject? slot = ref (key.Left ? ref _propL : ref _propR);
                    var thing = key.Left ? k.Glass : k.Bottle;
                    if (key.Open && slot != null)
                    {
                        // let go: the same thing, standing where her hand has it
                        GripDone(key.Left, key.Left ? _modelL : _modelR);
                        slot.transform.SetParent(transform.parent, true);
                        LastDrift = TakeDrift;
                        LetGoMiss = key.Left == _wasLeft && _was != default ? Vector3.Distance(_was, place) : -1f;
                        slot.transform.SetPositionAndRotation(place, Standing);
                        if (slot == _myRag)
                            SetRagShape(slot.transform, false);
                        if (key.Do == Touch.Mark)
                        {
                            SetDowns++;
                            _handed = slot;
                            _handedAt = _t;
                        }
                        else if (key.Do == Touch.Stow)
                            Destroy(slot);
                        slot = null;
                    }
                    else if (key.Do == Touch.Take && slot == null && thing != null)
                    {
                        slot = thing;
                        if (RigOf(key.Left) is HandRig hr)
                            hr.Weight = 1f;
                        thing.transform.SetParent(key.Left ? _handL : _hand, true);
                        if (key.Left) _modelL = k.GlassModel; else _modelR = k.BottleModel;
                        if (thing == _myRag)
                            SetRagShape(thing.transform, true);
                        k.OnTake?.Invoke();
                        k.OnTake = null;
                    }
                }
            if (t >= k.S.To)
                EndTake();
        }

        /// <summary>How a thing stands on the counter: upright, turned the way she faces (as it is in her hand).</summary>
        Quaternion Standing => Quaternion.LookRotation(Flat(transform.forward).normalized, Vector3.up);

        /// <summary>The drink inside a glass in her hands: the kit's own (a piece of its model), or the one poured into an empty.</summary>
        sealed class Liquid
        {
            public Transform T = null!;
            public Vector3 Pos, Scale;
            public float Bottom;
            public Renderer? R;
        }
        readonly List<Liquid> _liquid = new List<Liquid>();

        /// <summary>A glass off the shelf is empty.</summary>
        void EmptyGlass(string model, string? fill)
        {
            _liquid.Clear();
            if (_propL == null || _propL.transform.childCount == 0)
                return;
            var g = _propL.transform.GetChild(0).gameObject;
            SmuckoDome.Game.World.DrinkFill.Into(g, model, fill);
            foreach (var f in g.GetComponentsInChildren<MeshFilter>())
            {
                bool own = f.name.IndexOf("Liquid", StringComparison.Ordinal) >= 0;
                for (var p = f.transform; !own && p != null && p != g.transform; p = p.parent)
                    own = p.name == "drink";
                if (own && f.sharedMesh != null)
                    _liquid.Add(new Liquid { T = f.transform, Pos = f.transform.localPosition, Scale = f.transform.localScale, Bottom = f.sharedMesh.bounds.min.y, R = f.GetComponent<Renderer>() });
            }
            FillTo(0f);
        }

        /// <summary>The drink so high in the glass (0 empty, 1 as it's served): it rises from the glass's bottom, narrower where the
        /// glass is.</summary>
        void FillTo(float f)
        {
            _level = f;
            foreach (var l in _liquid)
            {
                if (l.T == null)
                    continue;
                if (l.R != null)
                    l.R.enabled = f > 0.01f;
                float wide = Mathf.Lerp(0.62f, 1f, Mathf.Sqrt(Mathf.Clamp01(f)));
                l.T.localScale = new Vector3(l.Scale.x * wide, l.Scale.y * Mathf.Max(0.01f, f), l.Scale.z * wide);
                l.T.localPosition = l.Pos + l.T.localRotation * Vector3.up * (l.Bottom * l.Scale.y * (1f - f));
            }
            Head(f);
        }

        /// <summary>After the grips: what stands on the counter in her hand stands exactly there, and the bottle's mouth is over the
        /// glass; the hand goes the last millimetres with it.</summary>
        void TakePins()
        {
            if (!ArmBones())
                return;
            if (_take != null)
                Pins(TakeT(_take));
            LetGo(false, _restR);
            LetGo(true, _restL);
            _was = default;
            if (_take != null)
                foreach (var h in new[] { _take.R, _take.L })
                    if (h.Done < h.Keys.Count && h.Keys[h.Done].Open && (h.Keys[h.Done].Left ? _propL : _propR) is GameObject g)
                        (_was, _wasLeft) = (g.transform.position, h.Keys[h.Done].Left);
        }

        /// <summary>A hand just before the grip closes it: where the clip and the offsets have it, and what the grip and the pins then made
        /// of it. When it lets go, that difference leaves it slowly: an opening hand, not a jump.</summary>
        sealed class HandRest
        {
            public Vector3 Pos, D;
            public Quaternion Rot, Q = Quaternion.identity;
            public readonly Quaternion[] Fingers = new Quaternion[15];
            public bool Held;
            public float Age = 9f;
        }
        readonly HandRest _restR = new HandRest(), _restL = new HandRest();
        float _dt;

        /// <summary>Before the grips (LateUpdate): the hands as they are.</summary>
        void BeforeGrips(float dt)
        {
            _dt = dt;
            if (ArmBones())
                LooseFingers();
            if (_hand != null) (_restR.Pos, _restR.Rot) = (_hand.position, _hand.rotation);
            if (_handL != null) (_restL.Pos, _restL.Rot) = (_handL.position, _handL.rotation);
        }

        /// <summary>Where the thing on its way to him was drawn last.</summary>
        Vector3 _was;
        bool _wasLeft;

        void LetGo(bool left, HandRest h)
        {
            const float For = 0.42f;
            var hand = left ? _handL! : _hand!;
            var rig = RigOf(left);
            if (rig == null)
                return;
            if ((left ? _propL : _propR) != null)
            {
                h.Held = true;
                h.D = hand.position - h.Pos;
                h.Q = hand.rotation * Quaternion.Inverse(h.Rot);
                for (int i = 0; i < 15; i++)
                    if (rig.Fingers[i / 3][i % 3] is Transform b)
                        h.Fingers[i] = b.localRotation;
                return;
            }
            if (h.Held)
            {
                h.Held = false;
                h.Age = 0f;
            }
            h.Age += _dt;
            if (h.Age >= For)
                return;
            float k = 1f - Smooth(h.Age / For);
            Shift(left, h.D * k);
            hand.rotation = Quaternion.Slerp(Quaternion.identity, h.Q, k) * hand.rotation;
            for (int i = 0; i < 15; i++)
                if (rig.Fingers[i / 3][i % 3] is Transform b)
                    b.localRotation = Quaternion.Slerp(b.localRotation, h.Fingers[i], k);
        }

        void Pins(float t)
        {
            foreach (bool left in new[] { false, true })
            {
                var g = left ? _propL : _propR;
                if (g == null)
                {
                    // (about to close on what stands there: the empty hand's own holding point comes exactly to it)
                    var h = left ? _take!.L : _take!.R;
                    var rig = RigOf(left);
                    if (h.Done < h.Keys.Count && h.Keys[h.Done].Do == Touch.Take && rig != null && PalmFrame(rig, out var c, out _, out var n))
                    {
                        float near = Smooth(Mathf.Clamp01(1f - (h.Keys[h.Done].T - t) / 0.5f));
                        string model = left ? _take.GlassModel : _take.BottleModel;
                        if (Captured && model != "bar/rag" && model != "card")
                            LayOn(left, model, PlaceOf(_take, h, h.Done), Standing, near, Ease5(1f - (h.Keys[h.Done].T - t) / 0.2f));
                        else
                        {
                            var fn = Vector3.ProjectOnPlane(n, Vector3.up);
                            var side = fn.sqrMagnitude > 1e-4f ? fn.normalized : n;
                            var mine = c + side * PalmOffset(rig, c, side, ProfileOf(model), PropHeight(model));
                            Shift(left, (PlaceOf(_take, h, h.Done) - mine) * near);
                        }
                    }
                    continue;
                }
                OffsetNow(_take!, left ? _take.L : _take.R, t, out float fix, out var at);
                if (fix > 0f)
                {
                    var rot = g.transform.rotation;
                    LeanFor(left, (at - g.transform.position) * fix);
                    Shift(left, (at - g.transform.position) * fix);
                    g.transform.rotation = rot;
                }
            }
            if (_take!.S.Clip == "Serve_Pour_Beer_02")
                PullTap(_take, t);   // (Lilith.Tap.cs)
            SecondHand(_take, t);   // (Lilith.Hold.cs)
            if (_take.S.Counter && _propL == null)
            {
                (_barY, _overAt) = (_take.Top, _t);
                OverBar(true, _barY, 1f);
            }
            // the pour: the mouth over the rim
            if (_propR != null && _take!.Glass != null)
            {
                float a = -1f, b = -1f;
                foreach (var k in _take.R.Keys)
                    if (k.Do == Touch.Pour)
                    {
                        if (a < 0f) a = k.T;
                        b = k.T;
                    }
                if (a >= 0f)
                    FillTo(Mathf.Clamp01((t - a - 0.12f) / (b - a - 0.12f)));
                float w = a < 0f ? 0f : Ease5((t - (a - 0.95f)) / 0.9f) * (1f - Ease5((t - b - 0.05f) / 0.8f));
                if (w > 0f)
                {
                    var g = _propR.transform;
                    var mouth = g.position + g.up * (PropHeight(_take.BottleModel) * (1f - GripAt(_take.BottleModel)));
                    bool tin = _take.BottleModel == "bar/shaker";
                    var gl = _take.Glass.transform.position;
                    var rim = gl + Vector3.up * (PropHeight(_take.GlassModel) * (1f - GripAt(_take.GlassModel)) + (tin ? 0.05f : 0.036f)) - _tiltTo * (tin ? 0.045f : 0.02f);
                    var rot = g.rotation;
                    Shift(false, (rim - mouth) * w);
                    g.rotation = rot;
                    PourMiss = Vector3.Distance(rim, g.position + g.up * (PropHeight(_take.BottleModel) * (1f - GripAt(_take.BottleModel))));
                    PourTilt = Vector3.Angle(g.up, Vector3.up);
                    // (out of its lower lip)
                    var lip = mouth + (rim - mouth) * w - Vector3.ProjectOnPlane(Vector3.up, g.up).normalized * (tin ? 0.03f : 0.004f);
                    Flow(lip, _tiltTo * 0.16f, tin ? 0.006f : 0.0042f, _take.Glass, (t - a) / _take.S.Pace, (t - b) / _take.S.Pace);
                }
            }
        }
        /// <summary>Labs: how far the bottle's mouth is from the glass while she pours (m), and its tilt (degrees).</summary>
        public float PourMiss { get; private set; }
        public float PourTilt { get; private set; }

        /// <summary>Labs and the studio: a take on its own, here and now, with these in her hands.</summary>
        public void LabTake(string name, string glass, string bottle, string fill, Vector3 mark)
        {
            Prop(glass == "" ? null : glass, true);
            EmptyGlass(glass, fill);
            Prop(bottle == "" ? null : bottle, false);
            if (name == "pull")
                At(_t + (TapMug - TakeOf("pull")!.From) / 0.9f, () => { Prop(glass, true); EmptyGlass(glass, fill); });
            BeginTake(name, _t, mark, fill);
        }

        // ------------------------------------------------------------------ the drink changes hands (App BarTable.HandOver)

        /// <summary>The drink on (or nearly on) its mark: its holding point there, whether she has let go, and for how long.</summary>
        public readonly struct Handed
        {
            public readonly Vector3 At;
            public readonly bool Open;
            public readonly float Since;
            public Handed(Vector3 at, bool open, float since) { At = at; Open = open; Since = since; }
        }

        GameObject? _handed;
        /// <summary>How far the last thing she let go of was from where it then stands (m): 0, or it jumped.</summary>
        public float LetGoMiss { get; private set; }
        /// <summary>How far the clip was from her clock then (s).</summary>
        public float LastDrift { get; private set; }
        float _handedAt;

        /// <summary>What she's handing over now (null: nothing).</summary>
        public Handed? Handing
        {
            get
            {
                if (_handed != null)
                    return new Handed(_handed.transform.position, true, _t - _handedAt);
                if (_take == null)
                    return null;
                foreach (var h in new[] { _take.R, _take.L })
                    for (int i = h.Done; i < h.Keys.Count; i++)
                        if (h.Keys[i].Do == Touch.Mark)
                            return new Handed(PlaceOf(_take, h, i), false, 0f);
                return null;
            }
        }

        /// <summary>Hers as it's drawn (labs, logs: the two look the same).</summary>
        public Bounds? HandedModel
        {
            get
            {
                if (_handed == null)
                    return null;
                Bounds? b = null;
                foreach (var r in _handed.GetComponentsInChildren<MeshRenderer>())
                {
                    if (b is Bounds x) { x.Encapsulate(r.bounds); b = x; } else b = r.bounds;
                }
                return b;
            }
        }

        /// <summary>The real drink stands there now: hers goes.</summary>
        public void HandedOver()
        {
            if (_handed != null)
                Destroy(_handed);
            _handed = null;
        }

        // ------------------------------------------------------------------ carrying, and her hands on the counter

        /// <summary>How the performer holds a glass and a bottle at his ribs, standing (shoulder to hand, each arm), from the clip.</summary>
        const string HeldClip = "Serve_Pour_Drink_05";
        const float HeldT = 7.7f;
        readonly Transform?[] _heldB = new Transform?[8];
        readonly Quaternion[] _heldQ = new Quaternion[8];
        bool _heldSet;
        float _heldR, _heldL;

        void SampleHeld()
        {
            if (_anim == null || !_len.TryGetValue(HeldClip, out float len))
                return;
            _anim.Play(HeldClip, 0, HeldT / len);
            _anim.Update(0f);
            var ids = new[]
            {
                HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            };
            for (int i = 0; i < 8; i++)
            {
                _heldB[i] = _anim.GetBoneTransform(ids[i]);
                if (_heldB[i] != null)
                    _heldQ[i] = _heldB[i]!.localRotation;
            }
            _heldSet = true;
        }

        /// <summary>A thing carried: the performer's own arm, on her ribs, with some of the walk's swing left in it.</summary>
        void HeldArms(float dt)
        {
            if (!_heldSet)
                return;
            bool own = _take != null || Working;
            _heldR = Mathf.MoveTowards(_heldR, _propR != null && _modelR != "bar/rag" && !own ? 1f : 0f, dt / 0.55f);
            _heldL = Mathf.MoveTowards(_heldL, _propL != null && _modelL != "bar/rag" && !own ? 1f : 0f, dt / 0.55f);
            for (int i = 0; i < 8; i++)
            {
                float w = Smooth(i < 4 ? _heldR : _heldL) * (i % 4 == 1 ? 0.86f : 0.94f);
                if (w > 0f && _heldB[i] is Transform b)
                    b.localRotation = Quaternion.Slerp(b.localRotation, _heldQ[i], w);
            }
            // one thing alone (a cup, a glass, a ticket): before her, elbow bent and by her side, going with her ribs as she walks; the performer
            // had a bottle in this hand and held it well away from him (2026-12-21: "the arm is straight out to the side like a rail")
            float near = Smooth(_heldR) * (1f - Smooth(_heldL));
            if (near > 0f && _armR != null && _foreR != null && _hand != null)
            {
                var f = Flat(transform.forward).normalized;
                var mid = _chestF != null ? _chestF.position : transform.position + Vector3.up * 1.25f;
                var to = new Vector3(mid.x, transform.position.y + 1.17f + (mid.y - transform.position.y - 1.25f) * 0.7f, mid.z) + f * 0.3f - transform.right * 0.04f;
                ArmIK(_armR, _foreR, _hand, Vector3.Lerp(_hand.position, to, near), Vector3.Lerp(_foreR.position, _armR.position + transform.right * 0.1f - Vector3.up * 0.28f - f * 0.06f, near), 1f);
            }
        }

        /// <summary>The idles with her hands on the counter (the bartender pack's): the counter's height is made up for in them too.</summary>
        static readonly HashSet<string> OnCounter = new HashSet<string>(StringComparer.Ordinal)
        {
            "Idle_Polish_Glasss_01",             "Counter_Idle", "Counter_Idle_Break_01", "Counter_Idle_Break_02", "Counter_Idle_Break_03", "Lean_On_Counter", "Interact_Lean_Listen_01", "Interact_Lean_Listen_02",
            "Interact_Approve_01", "Interact_Approve_02", "Interact_No_01", "Interact_No_02", "Interact_Point_01", "Interact_Point_02", "Interact_Point_03",
        };
        float _counterW;
        /// <summary>Clips that stand their own way (the bar chat by ActorCore's actress, the lean on one hand): no weight of ours added.</summary>
        static readonly HashSet<string> OwnStance = new HashSet<string>(StringComparer.Ordinal) { "BarChatLean", "TalkFem", "Idle_Break_04" };
        float _ownStance;

        /// <summary>Fingers with nothing in them: loose, not spread (the clips' are).</summary>
        void LooseFingers()
        {
            float w = Smooth(Mathf.Max(_takeW, _counterW)) * 0.75f;
            if (w <= 0f)
                return;
            Relax(false, w, 0.4f);   // (a grip closes from here)
            Relax(true, w, 0.4f);
        }

        /// <summary>Where the Animator really is in the take's clip (seconds) less where it should be; the wrong clip: 99.</summary>
        public float TakeDrift
        {
            get
            {
                if (_take == null || _anim == null)
                    return 0f;
                float m = MidT(_take);
                string clip = m >= 0f ? _take.S.Mid : _take.S.Clip;
                var info = _anim.IsInTransition(0) ? _anim.GetNextAnimatorStateInfo(0) : _anim.GetCurrentAnimatorStateInfo(0);
                return info.IsName(clip) ? info.normalizedTime * _len[clip] - (m >= 0f ? m : TakeT(_take)) : 99f;
            }
        }

        /// <summary>Where each held thing's grip is (world), or null.</summary>
        public (Vector3? r, Vector3? l) LabHeld => (_propR != null ? _propR.transform.position : (Vector3?)null, _propL != null ? _propL.transform.position : (Vector3?)null);

        /// <summary>Where what she holds is (right, left), and what she's handing over.</summary>
        public string LabProps => (_propR != null ? _propR.transform.position.ToString("0.000") : "-") + " " + (_propL != null ? _propL.transform.position.ToString("0.000") : "-") + " " + (_handed != null ? _handed.transform.position.ToString("0.000") : "-");
        public bool TakeOn => _take != null;
        public float TakeClock => _take != null ? TakeT(_take) : -1f;
        public (Vector3 r, Vector3 l) LabHands => (_hand!.position, _handL!.position);
    }
}
