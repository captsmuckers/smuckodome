using System;
using System.Collections.Generic;
using SmuckoDome.Game.World;
using UnityEngine;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Lilith, the casino bartender at EARL'S: "Vampire Girl" by triangle (Fab), from
    /// <c>Assets/ThirdParty/Resources/Models/lilith/base.prefab</c> (git-ignored; Editor/ThirdPartySetup.Lilith.cs
    /// makes it). She's part of the casino's static build, which every peer runs, so every client sees her in the same
    /// place; nothing loads where nothing draws (the server, tests), and without the pack <see cref="Place"/> returns
    /// null and the caller keeps Earl's Kenney stand-in. Visual only: no collider, no gameplay.
    /// <para>Body: with the Mixamo clips installed (<c>Resources/Models/lilith/anim.controller</c>, git-ignored; see
    /// Editor/ThirdPartySetup.Mixamo.cs) an Animator plays an idle set that changes every few seconds (picked by
    /// <see cref="SetMood"/>) and one-shot actions by name (<see cref="Play"/>: pour, slide_drink, talk, nod, laugh...),
    /// then goes back to idling; pour and slide_drink put a bottle or a glass in her right hand. Without the clips (or
    /// with <c>--lilith-procedural</c>) a procedural idle through Mecanim's humanoid muscles: a relaxed standing pose
    /// (arms down from the bind A-pose), breathing and a slow weight shift.</para>
    /// <para>Always (after the Animator): random blinks (eyeBlinkLeft/Right), eye saccades and the head and eyes turning
    /// to the nearest player at the counter.</para>
    /// <para>Not restyled by the look (ArtLook.Restyle / bevels): her materials are the pack's, converted to URP Lit.</para>
    /// <para><c>--lilith-face=jawOpen:1,mouthSmileLeft:0.5</c> poses blend shapes (0..1) for test shots; a shape it
    /// sets isn't touched by the blinks.</para>
    /// </summary>
    [DefaultExecutionOrder(950)]
    public sealed partial class Lilith : MonoBehaviour
    {
        public const string Model = "lilith/base";
        /// <summary>Her height with heels and the bun (m): players are 1.7 (PlayerBody.BodyH).</summary>
        public const float Height = 1.86f;

        /// <summary>--lilith-face=shape:weight,... (weights 0..1).</summary>
        public static readonly Dictionary<string, float> Face = ParseFace(Environment.GetCommandLineArgs());

        public static Dictionary<string, float> ParseFace(string[] args)
        {
            var d = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (var a in args)
                if (a.StartsWith("--lilith-face=", StringComparison.Ordinal))
                    foreach (var part in a.Substring(14).Split(','))
                    {
                        var kv = part.Split(':');
                        if (kv.Length == 2 && float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var w))
                            d[kv[0].Trim()] = Mathf.Clamp01(w);
                    }
            return d;
        }

        /// <summary>The bartender standing at pos (Godot space, on the floor), facing yawDeg (Build.Model's convention),
        /// or null when the pack isn't installed or nothing draws.</summary>
        public static GameObject? Place(Transform parent, Vec3 pos, float yawDeg)
        {
            var h = Build.Model(parent, Model, pos, new Vec3(0, Height, 0), yawDeg + 180f);   // (she faces +Z; Build.Model's yaw is for models facing -Z, as Earl's Kenney one)
            if (h == null)
                return null;
            h.name = "Lilith";
            Attach(h);
            // her own soft warm key from over the customers' side (the casino is dark there; her materials stay as made)
            var kl = new GameObject("lilith_key");
            kl.transform.SetParent(h.transform, false);
            kl.transform.localPosition = new Vector3(0f, 2.7f, 1.6f);
            kl.transform.LookAt(h.transform.position + h.transform.up * 1.3f);
            var l = kl.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.82f, 0.68f);
            l.intensity = 1.6f;   // (2.2 before the bar was dimmed, 2026-12-19: still reads, warm, out of the gloom)
            l.range = 5f;
            l.spotAngle = 55f;
            l.innerSpotAngle = 25f;
            l.shadows = LightShadows.None;
            return h;
        }

        /// <summary>Brings an instance of the model to life (Place does it; the editor's studio shots too).</summary>
        public static Lilith Attach(GameObject h)
        {
            var b = h.AddComponent<Lilith>();
            b.Init();
            return b;
        }

        /// <summary>Advance her by dt (the editor's studio shots, where nothing updates).</summary>
        public void Step(float dt)
        {
            _stepDt = dt;
            if (_anim != null && _ctl != null)
                _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // (no camera renders between steps)
            LateUpdate();
            _stepDt = -1f;
        }
        float _stepDt = -1f;

        /// <summary>Actions for <see cref="Play"/> (the voice pipeline's names) and the clips that play them (one at
        /// random of those installed). A clip's own name also works.</summary>
        public static readonly Dictionary<string, string[]> Actions = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["pour"] = new[] { "Bartending" },
            ["wipe"] = new[] { "Bartending" },   // (no wiping clip yet: the bartending one is the closest)
            ["slide_drink"] = new[] { "Dismissing Gesture (1)", "Dismissing Gesture" },
            ["pick_bottle"] = new[] { "Picking Up Object" },
            ["pick_glass"] = new[] { "Picking Up Object" },
            ["pull_beer"] = new[] { "Bartending" },
            ["pick_up"] = new[] { "Picking Up", "Picking Up Object" },
            ["talk"] = new[] { "Talking", "Talking (1)", "happy hand gesture", "acknowledging" },
            ["dismiss"] = new[] { "Dismissing Gesture", "Dismissing Gesture (1)" },
            ["shake"] = new[] { "Shaking Head No", "Shaking Head No (1)", "annoyed head shake", "thoughtful head shake" },
            ["nod"] = new[] { "head nod yes", "lengthy head nod", "hard head nod" },
            ["sarcastic_nod"] = new[] { "Sarcastic Head Nod" },
            ["laugh"] = new[] { "Laughing" },
            ["kiss"] = new[] { "Blow A Kiss" },
            ["thanks"] = new[] { "Thankful" },
            ["yell"] = new[] { "Standing Yell" },
            ["cocky"] = new[] { "being cocky" },
            ["sigh"] = new[] { "relieved sigh" },
            ["look_away"] = new[] { "look away gesture" },
            ["angry"] = new[] { "angry gesture" },
        };

        /// <summary>What she holds during an action: a model from the bar kit (Resources/Models/bar, git-ignored). Nothing
        /// when the kit isn't installed (no home-made stand-ins). Her rag for wiping isn't in any installed pack yet.</summary>
        public static readonly Dictionary<string, string> Props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["pour"] = "bar/bottle", ["pick_bottle"] = "bar/bottle", ["pick_glass"] = "bar/glass", ["pull_beer"] = "bar/beer",
            ["wipe"] = "bar/rag",
        };

        /// <summary>Moods for <see cref="SetMood"/>: the idles she drifts between.</summary>
        public static readonly Dictionary<string, string[]> Moods = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["neutral"] = new[] { "Breathing Idle", "Female Idle", "weight shift", "Idle" },
            ["happy"] = new[] { "Breathing Idle", "Female Idle", "weight shift" },
            ["bored"] = new[] { "Bored", "Leaning", "Leaning (1)", "Look Around (1)", "weight shift" },
            ["annoyed"] = new[] { "Bored", "Idle", "weight shift" },
        };

        public string Mood { get; private set; } = "neutral";
        /// <summary>The one-shot playing now ("" while idling).</summary>
        public string Acting => _oneShot;

        /// <summary>Plays an action (an <see cref="Actions"/> key or a clip name) once, then back to idling. False when it
        /// isn't installed (no Mixamo clips, or no such clip).</summary>
        public bool Play(string action) => Play(action, 0f);

        /// <summary><see cref="Play(string)"/>, cut to dur seconds (0 = the whole clip).</summary>
        public bool Play(string action, float dur)
        {
            if (_ctl == null || _anim == null)
                return false;
            string? clip = null;
            if (Actions.TryGetValue(action, out var opts))
            {
                var have = Array.FindAll(opts, _len.ContainsKey);
                if (have.Length > 0)
                    clip = have[_rng.Next(have.Length)];
            }
            else if (_len.ContainsKey(action))
                clip = action;
            if (clip == null)
                return false;
            _anim.CrossFadeInFixedTime(clip, 0.25f);
            _oneShot = clip;
            float full = Mathf.Max(0.5f, _len[clip] - 0.3f);
            _oneShotEnd = _t + (dur > 0f ? Mathf.Min(dur, full) : full);
            if (Props.TryGetValue(action, out var pk))
                Prop(pk);
            return true;
        }

        /// <summary>Sets the idle set (a <see cref="Moods"/> key); unknown moods are neutral.</summary>
        public void SetMood(string mood)
        {
            Mood = Moods.ContainsKey(mood) ? mood : "neutral";
            _nextIdle = _t;   // (a new idle soon)
        }

        /// <summary>The bartender on this client (the casino's bar asks her to serve), or null.</summary>
        public static Lilith? Current;

        // ---- working the bar: named points (empty transforms "lilith_<name>" the bar builds: home, taps, shelf, glasses,
        // wipe, spot_<k>), a short queue of steps, chores while nobody orders, and Serve when a drink goes out
        readonly Dictionary<string, Transform> _pts = new Dictionary<string, Transform>(StringComparer.Ordinal);
        /// <summary>One step of her work: walk to / face a point (pos, forward), an action, a wait, a prop in hand. Until
        /// (her clock, -1 = none) is a deadline: a walk speeds up to make it, a step whose deadline has passed is skipped
        /// (a walk snaps there) so a late-joining client catches up with the server's timing.</summary>
        sealed class WorkStep
        {
            public string Kind = "", Arg = "";
            public float Dur, Until = -1f;
            public Vector3 Pos, Fwd;
        }
        readonly List<WorkStep> _steps = new List<WorkStep>();
        /// <summary>Things at a time on her clock (the drink leaving her hand).</summary>
        readonly List<(float at, Action act)> _at = new List<(float, Action)>();
        float _stepEnd, _nextChore = 8f;
        bool _stepStarted;
        public const float WalkSpeed = 1.1f;

        /// <summary>The points she works between (children of root named "lilith_*"); chores start when there are some.</summary>
        public void UsePoints(Transform root)
        {
            _pts.Clear();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("lilith_", StringComparison.Ordinal))
                    _pts[t.name.Substring(7)] = t;
        }

        /// <summary>One order's routine as the server timed it (BarTable.Serve.cs, Core BarRules.ServePlan): seconds per
        /// leg from its start; Elapsed = how much of it had already happened when this client heard of it.</summary>
        public struct ServeSpec
        {
            /// <summary>The station point (taps, shelf, glasses, register).</summary>
            public string Station;
            /// <summary>Her spot behind the counter at the buyer (world) and the way she faces there.</summary>
            public Vector3 Spot, SpotFace;
            public float Go, Work, Carry, Slide, Release, Elapsed;
            /// <summary>The glass she carries over ("" none).</summary>
            public string Hold;
        }

        /// <summary>The serve on this client: her clock when it started, and its end (labs).</summary>
        public float ServeStart = -1f, ServeEnd = -1f;
        public bool Serving => ServeEnd > 0f && _t < ServeEnd;
        /// <summary>Saying a line now (Lilith.Speech.cs).</summary>
        public bool Speaking { get; private set; }
        /// <summary>Her own clock (seconds since she appeared).</summary>
        public float Clock => _t;

        /// <summary>One order: to the station, make it, carry it to the buyer's spot, slide it along the counter. Every leg
        /// ends on the server's schedule (walks speed up or slow down to make it); then back home after a moment.</summary>
        public void ServeRoutine(ServeSpec s)
        {
            _steps.Clear();
            _at.Clear();
            _stepStarted = false;
            Prop(null);
            float t0 = _t - Mathf.Max(0f, s.Elapsed);
            float tGo = t0 + s.Go, tWork = tGo + s.Work, tCarry = tWork + s.Carry, tEnd = tCarry + s.Slide;
            ServeStart = t0;
            ServeEnd = tEnd;
            float turn = Mathf.Min(0.3f, s.Go * 0.4f);
            if (_pts.TryGetValue(s.Station, out var st))
            {
                Add("walk", "", 0f, st.position, st.forward, tGo - turn);
                Add("face", "", 0f, st.position, st.forward, tGo);
            }
            else
                Add("wait", "", 0f, default, default, tGo);
            switch (s.Station)
            {
                case "taps":
                    Add("act", "pull_beer", s.Work, default, default, tWork);
                    break;
                case "shelf":
                    Add("act", "pick_bottle", s.Work * 0.4f, default, default, tGo + s.Work * 0.4f);
                    Add("act", "pour", s.Work * 0.6f, default, default, tWork);
                    break;
                case "glasses":
                    Add("act", "pick_glass", s.Work, default, default, tWork);
                    break;
                default:
                    Add("act", "pick_up", s.Work, default, default, tWork);
                    break;
            }
            Add("hold", s.Hold ?? "", 0f, default, default, tWork + 0.05f);
            float cturn = Mathf.Min(0.3f, s.Carry * 0.4f);
            Add("walk", "", 0f, s.Spot, s.SpotFace, tCarry - cturn);
            Add("face", "", 0f, s.Spot, s.SpotFace, tCarry);
            Add("act", "slide_drink", s.Slide + 0.6f, default, default, tEnd);
            _at.Add((t0 + s.Release, () => Prop(null)));   // (the server spawns the real drink now)
            Add("wait", "", 1.0f, default, default, -1f);
            if (_pts.TryGetValue("home", out var home))
            {
                Add("walk", "", 0f, home.position, home.forward, -1f);
                Add("face", "", 0.3f, home.position, home.forward, -1f);
            }
            _nextChore = tEnd + R(6f, 12f);
        }

        void Add(string kind, string arg, float dur, Vector3 pos, Vector3 fwd, float until)
            => _steps.Add(new WorkStep { Kind = kind, Arg = arg, Dur = dur, Pos = pos, Fwd = fwd, Until = until });

        void Go(Transform at, string kind, float dur = 0f, string arg = "") => Add(kind, arg, dur, at.position, at.forward, -1f);

        /// <summary>A chore while nobody's ordering: fetch a bottle and pour, grab a glass, wipe the counter, pull a beer.</summary>
        void Chore()
        {
            if (!_pts.TryGetValue("home", out var home))
                return;
            int k = _rng.Next(4);
            void To(string pt, params (string act, float dur)[] acts)
            {
                if (!_pts.TryGetValue(pt, out var at))
                    return;
                Go(at, "walk");
                Go(at, "face", 0.3f);
                foreach (var (act, dur) in acts)
                    Add("act", act, dur, default, default, -1f);
            }
            switch (k)
            {
                case 0:
                    To("shelf", ("pick_bottle", 1.6f));
                    To("taps", ("pour", 3.5f));
                    break;
                case 1:
                    To("glasses", ("pick_glass", 1.6f));
                    break;
                case 2:
                    To(_rng.Next(2) == 0 ? "wipe" : "wipe2", ("wipe", 4.0f));
                    break;
                default:
                    To("taps", ("pull_beer", 3.0f));
                    break;
            }
            Add("prop", "", 0f, default, default, -1f);
            Go(home, "walk");
            Go(home, "face", 0.3f);
        }

        /// <summary>Runs the steps: walk (the walk clip, root motion off: the holder moves), face (turn to the point's
        /// forward), act (a one-shot), wait, hold (a glass in hand), prop (put down what she holds). Deadlines
        /// (<see cref="WorkStep.Until"/>) pace walks and skip what's already past.</summary>
        void Work(float dt)
        {
            for (int i = _at.Count - 1; i >= 0; i--)
                if (_t >= _at[i].at)
                {
                    var a = _at[i].act;
                    _at.RemoveAt(i);
                    a();
                }
            if (_steps.Count == 0)
            {
                if (_pts.Count > 0 && _t >= _nextChore && _oneShot == "" && !Speaking)
                {
                    _nextChore = _t + R(10f, 20f);
                    Chore();
                }
                return;
            }
            var st = _steps[0];
            bool late = st.Until >= 0f && _t >= st.Until;
            if (!_stepStarted)
            {
                _stepStarted = true;
                _stepEnd = st.Until >= 0f ? st.Until : _t + st.Dur;
                if (late)
                {
                    // (already past on the server's clock: a walk lands there, the rest is skipped)
                    if (st.Kind == "walk" || st.Kind == "face")
                        Snap(st);
                    else if (st.Kind == "hold")
                        Prop(st.Arg == "" ? null : st.Arg);
                    _steps.RemoveAt(0);
                    _stepStarted = false;
                    return;
                }
                if (st.Kind == "act")
                    Play(st.Arg, st.Until >= 0f ? st.Until - _t : st.Dur);
                else if (st.Kind == "prop")
                    Prop(null);
                else if (st.Kind == "hold")
                    Prop(st.Arg == "" ? null : st.Arg);
                else if (st.Kind == "walk")
                {
                    if (_len.ContainsKey("Female Walk"))
                        _anim!.CrossFadeInFixedTime("Female Walk", 0.25f);
                    _oneShot = "Female Walk";
                    _oneShotEnd = float.MaxValue;
                }
            }
            bool done;
            switch (st.Kind)
            {
                case "walk":
                {
                    var to = st.Pos;
                    to.y = transform.position.y;
                    var d = to - transform.position;
                    float speed = WalkSpeed * transform.lossyScale.y;
                    if (st.Until >= 0f)
                        speed = Mathf.Clamp(d.magnitude / Mathf.Max(0.05f, st.Until - _t), 0.3f, 4.5f);   // (make the server's deadline)
                    float step = speed * dt;
                    if (d.magnitude <= step || late)
                    {
                        transform.position = to;
                        done = true;
                    }
                    else
                    {
                        transform.position += d.normalized * step;
                        var want = Quaternion.LookRotation(d.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 400f * dt);
                        done = false;
                    }
                    if (done)
                    {
                        _oneShot = "";
                        _oneShotEnd = 0f;
                        _nextIdle = _t;   // (back to an idle)
                    }
                    break;
                }
                case "face":
                {
                    var f = st.Fwd;
                    f.y = 0f;
                    var want = Quaternion.LookRotation(f.normalized, Vector3.up);
                    float rate = st.Until >= 0f ? Mathf.Max(360f, Quaternion.Angle(transform.rotation, want) / Mathf.Max(0.05f, st.Until - _t)) : 360f;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, want, rate * dt);
                    done = Quaternion.Angle(transform.rotation, want) < 2f || _t >= _stepEnd + (st.Until >= 0f ? 0f : 0.6f);
                    if (done && st.Until >= 0f)
                        transform.rotation = want;
                    break;
                }
                case "act":
                    done = st.Until >= 0f ? _t >= st.Until : (_oneShot == "" || _t >= _stepEnd);
                    break;
                case "hold":
                case "prop":
                    done = true;
                    break;
                default:
                    done = _t >= _stepEnd;
                    break;
            }
            if (done)
            {
                _steps.RemoveAt(0);
                _stepStarted = false;
            }
        }

        void Snap(WorkStep st)
        {
            var to = st.Pos;
            to.y = transform.position.y;
            transform.position = to;
            var f = st.Fwd;
            f.y = 0f;
            if (f.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
            if (_oneShot == "Female Walk")
            {
                _oneShot = "";
                _oneShotEnd = 0f;
                _nextIdle = _t;
            }
        }

        RuntimeAnimatorController? _ctl;
        readonly Dictionary<string, float> _len = new Dictionary<string, float>(StringComparer.Ordinal);
        string _oneShot = "", _idle = "";
        float _oneShotEnd, _nextIdle;
        GameObject? _prop;

        Animator? _anim;
        HumanPoseHandler? _poser;
        HumanPose _pose;
        float[] _rest = Array.Empty<float>();
        Transform? _neck, _head, _eyeL, _eyeR, _hips, _hand, _palm, _jaw;
        Quaternion _jawRot;
        Vector3 _hipsPos;
        Quaternion _hipsRot;
        SkinnedMeshRenderer? _face;
        int _blinkL = -1, _blinkR = -1;
        float _blinkMax = 100f;
        readonly List<(int i, float w)> _faceSet = new List<(int, float)>();
        float _t, _nextBlink = 2f, _blinkT = -1f, _nextSacc = 1f, _nextFind;
        Vector2 _sacc, _saccNow;
        float _lookYaw, _lookPitch;
        Transform? _target;
        readonly System.Random _rng = new System.Random(7);

        static readonly (string m, float v)[] Stance =
        {
            // arms down from the A-pose, elbows a little bent, hands relaxed at the thighs
            ("Left Arm Down-Up", -0.74f), ("Right Arm Down-Up", -0.74f),
            ("Left Arm Front-Back", 0.04f), ("Right Arm Front-Back", 0.04f),
            ("Left Forearm Stretch", 0.72f), ("Right Forearm Stretch", 0.72f),
            ("Left Forearm Twist In-Out", 0.15f), ("Right Forearm Twist In-Out", 0.15f),
            ("Left Shoulder Down-Up", -0.1f), ("Right Shoulder Down-Up", -0.1f),
            // weight a touch on one leg (the left), the other knee soft
            ("Right Upper Leg Front-Back", 0.06f), ("Right Lower Leg Stretch", 0.92f),
            ("Left Upper Leg In-Out", -0.04f), ("Right Upper Leg In-Out", 0.05f),
        };

        static int Muscle(string name) => Array.IndexOf(HumanTrait.MuscleName, name);

        void Init()
        {
            _anim = GetComponentInChildren<Animator>();
            var ctl = Array.IndexOf(Environment.GetCommandLineArgs(), "--lilith-procedural") >= 0 ? null : Resources.Load<RuntimeAnimatorController>("Models/lilith/anim");
            if (_anim != null && _anim.avatar != null && _anim.avatar.isHuman && ctl != null)
            {
                // the Mixamo rig has no jaw: the humanoid's jaw muscle would leave her mouth hanging open, so the jaw
                // keeps the model's own (closed) rotation; speech moves it with the jawOpen blend shape
                _jaw = _anim.GetBoneTransform(HumanBodyBones.Jaw);
                if (_jaw != null)
                    _jawRot = _jaw.localRotation;
                _ctl = ctl;
                foreach (var c in ctl.animationClips)
                    _len[c.name] = c.length;
                _anim.runtimeAnimatorController = ctl;
                _anim.applyRootMotion = false;
                _anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                _anim.enabled = true;
                _anim.Rebind();
                _anim.Update(0f);
                _neck = _anim.GetBoneTransform(HumanBodyBones.Neck);
                _head = _anim.GetBoneTransform(HumanBodyBones.Head);
                _eyeL = _anim.GetBoneTransform(HumanBodyBones.LeftEye);
                _eyeR = _anim.GetBoneTransform(HumanBodyBones.RightEye);
                _hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                _palm = _anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                _nextIdle = R(0f, 4f);
            }
            else if (_anim != null && _anim.avatar != null && _anim.avatar.isHuman)
            {
                _anim.enabled = false;   // (no clips: posed here)
                _hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
                if (_hips != null)
                {
                    _hipsPos = _hips.localPosition;
                    _hipsRot = _hips.localRotation;
                }
                _poser = new HumanPoseHandler(_anim.avatar, _anim.transform);
                _poser.GetHumanPose(ref _pose);
                foreach (var (m, v) in Stance)
                {
                    int i = Muscle(m);
                    if (i >= 0)
                        _pose.muscles[i] = v;
                }
                // fingers: a soft curl
                for (int i = 0; i < HumanTrait.MuscleCount; i++)
                    if (HumanTrait.MuscleName[i].EndsWith("Stretched", StringComparison.Ordinal))
                        _pose.muscles[i] = HumanTrait.MuscleName[i].Contains("1 ") ? 0.25f : 0.1f;
                _rest = (float[])_pose.muscles.Clone();
                _neck = _anim.GetBoneTransform(HumanBodyBones.Neck);
                _head = _anim.GetBoneTransform(HumanBodyBones.Head);
                _eyeL = _anim.GetBoneTransform(HumanBodyBones.LeftEye);
                _eyeR = _anim.GetBoneTransform(HumanBodyBones.RightEye);
            }
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex("eyeBlinkLeft") >= 0)
                    _face = r;
            if (_face != null)
            {
                var mesh = _face.sharedMesh;
                _blinkL = mesh.GetBlendShapeIndex("eyeBlinkLeft");
                _blinkR = mesh.GetBlendShapeIndex("eyeBlinkRight");
                _blinkMax = mesh.GetBlendShapeFrameWeight(_blinkL, mesh.GetBlendShapeFrameCount(_blinkL) - 1);
                foreach (var kv in Face)
                {
                    int i = mesh.GetBlendShapeIndex(kv.Key);
                    if (i < 0)
                    {
                        Debug.LogWarning("Lilith: no blend shape " + kv.Key);
                        continue;
                    }
                    _faceSet.Add((i, kv.Value));
                    if (i == _blinkL) _blinkL = -1;
                    if (i == _blinkR) _blinkR = -1;
                }
                if (Face.Count > 0)
                    Debug.Log("Lilith: face " + string.Join(",", _faceSet.ConvertAll(f => mesh.GetBlendShapeName(f.i) + "=" + f.w)));
            }
            if (Current == null)
                Current = this;
            var hp = _head != null ? _head.position : transform.position;
            Debug.Log("Lilith: placed at " + transform.position + " head " + hp + " facing " + transform.forward + " scale " + (transform.childCount > 0 ? transform.GetChild(0).localScale.x : 1f));
            LateUpdate();
        }

        float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        void LateUpdate()
        {
            float dt = _stepDt >= 0f ? _stepDt : Mathf.Min(Time.deltaTime, 0.1f);
            _t += dt;
            if (_ctl != null && _anim != null)
            {
                if (_stepDt >= 0f)
                    _anim.Update(dt);   // (the editor's studio shots: nothing updates the Animator there)
                Work(dt);
                Idle();
                if (_jaw != null)
                    _jaw.localRotation = _jawRot;
            }
            if (_poser != null)
            {
                Array.Copy(_rest, _pose.muscles, _rest.Length);
                float br = Mathf.Sin(_t * Mathf.PI * 2f / 4.2f);            // breathing, ~14 a minute
                float sh = Mathf.Sin(_t * Mathf.PI * 2f / 11f);             // the slow weight shift
                Add("Chest Front-Back", 0.035f * br);
                Add("UpperChest Front-Back", 0.03f * br);
                Add("Left Shoulder Down-Up", 0.025f * br);
                Add("Right Shoulder Down-Up", 0.025f * br);
                Add("Spine Left-Right", 0.035f * sh);
                Add("Chest Left-Right", -0.02f * sh);
                Add("Left Upper Leg In-Out", 0.025f * sh);
                Add("Right Upper Leg In-Out", 0.025f * sh);
                Add("Spine Twist Left-Right", 0.02f * Mathf.Sin(_t * 0.37f));
                _poser.SetHumanPose(ref _pose);
                // the hips stay where the model stands them (SetHumanPose's body placement doesn't follow a turned
                // holder: she'd face the wrong way); only the muscles pose her
                if (_hips != null)
                {
                    _hips.localPosition = _hipsPos;
                    _hips.localRotation = _hipsRot;
                }
                Look(dt);
            }
            Blink(dt);
        }

        /// <summary>Back to idling when a one-shot ends; a different idle of the mood now and then.</summary>
        void Idle()
        {
            if (_oneShot != "")
            {
                if (_t < _oneShotEnd)
                    return;
                _oneShot = "";
                Prop(null);
                _nextIdle = _t;
            }
            if (_t < _nextIdle)
                return;
            var set = Array.FindAll(Moods[Mood], _len.ContainsKey);
            if (set.Length == 0)
                return;
            string next = set[_rng.Next(set.Length)];
            if (set.Length > 1 && next == _idle)
                next = set[(Array.IndexOf(set, next) + 1) % set.Length];
            _anim!.CrossFadeInFixedTime(next, 0.6f);
            _idle = next;
            _nextIdle = _t + Mathf.Max(R(7f, 14f), _len[next]);
        }

        /// <summary>A bottle or a glass in her right hand (simple shapes: props, not her look), or none.</summary>
        void Prop(string? model)
        {
            if (_prop != null)
                Destroy(_prop);
            _prop = null;
            if (model == null || _hand == null)
                return;
            // fitted to a real size at the world's scale, then carried by the hand (world scale kept)
            float h = model == "bar/bottle" ? 0.3f : model == "bar/rag" ? 0.12f : 0.16f;
            var tmp = new GameObject("prop_tmp").transform;
            var m = Models.Place(tmp, model, Vector3.zero, Quaternion.identity, new Vector3(0f, h, 0f), false);
            if (m == null)
            {
                Destroy(tmp.gameObject);
                return;
            }
            var at = _palm != null ? Vector3.Lerp(_hand.position, _palm.position, 0.7f) : _hand.position;
            m.transform.SetParent(null, true);
            Destroy(tmp.gameObject);
            m.transform.SetPositionAndRotation(at - transform.up * (h * 0.4f), transform.rotation);
            m.transform.SetParent(_hand, true);
            _prop = m;
        }

        void Add(string m, float v)
        {
            int i = Muscle(m);
            if (i >= 0)
                _pose.muscles[i] += v;
        }

        /// <summary>The nearest player in front of the counter (in reach of a chat), or null.</summary>
        Transform? Customer()
        {
            Transform? best = null;
            float bd = float.MaxValue;
            foreach (var rig in FindObjectsByType<CharacterRig>(FindObjectsSortMode.None))
            {
                var lp = transform.InverseTransformPoint(rig.transform.position);
                if (lp.z < 0.4f || lp.z > 3.0f || Mathf.Abs(lp.x) > 3.0f || Mathf.Abs(lp.y) > 1.5f)
                    continue;
                float d = lp.sqrMagnitude;
                if (d < bd)
                {
                    bd = d;
                    best = rig.transform;
                }
            }
            return best;
        }

        void Look(float dt)
        {
            if (_head == null)
                return;
            if (_t >= _nextFind)
            {
                _nextFind = _t + 0.5f;
                _target = Customer();
            }
            float yaw = 0f, pitch = 4f;   // (idle: a little down, at the counter)
            if (_target != null)
            {
                var eye = _target.position + Vector3.up * 1.5f;   // (a player's eye height, roughly)
                var d = transform.InverseTransformDirection(eye - _head.position);
                yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -70f, 70f);
                pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -25f, 30f);
            }
            if (_oneShot != "")
            {
                yaw *= 0.5f;   // (the clip's own head moves come first)
                pitch *= 0.5f;
            }
            float k = 1f - Mathf.Exp(-dt * 4f);
            _lookYaw = Mathf.Lerp(_lookYaw, yaw, k);
            _lookPitch = Mathf.Lerp(_lookPitch, pitch, k);
            // neck 40%, head 60%, about her own up and right axes (after the muscle pose)
            var up = transform.up;
            var right = transform.right;
            if (_neck != null)
                _neck.rotation = Quaternion.AngleAxis(_lookYaw * 0.4f, up) * Quaternion.AngleAxis(_lookPitch * 0.4f, right) * _neck.rotation;
            _head.rotation = Quaternion.AngleAxis(_lookYaw * 0.6f, up) * Quaternion.AngleAxis(_lookPitch * 0.6f, right) * _head.rotation;
            // eyes: a saccade now and then (a small jump, held), on top of the look
            if (_t >= _nextSacc)
            {
                _nextSacc = _t + R(0.4f, 2.2f);
                _sacc = _rng.NextDouble() < 0.35 ? Vector2.zero : new Vector2(R(-6f, 6f), R(-3f, 3f));
            }
            _saccNow = Vector2.Lerp(_saccNow, _sacc, 1f - Mathf.Exp(-dt * 40f));
            foreach (var e in new[] { _eyeL, _eyeR })
                if (e != null)
                    e.rotation = Quaternion.AngleAxis(_saccNow.x, up) * Quaternion.AngleAxis(_saccNow.y, right) * e.rotation;
        }

        void Blink(float dt)
        {
            if (_face == null)
                return;
            foreach (var (i, w) in _faceSet)
                _face.SetBlendShapeWeight(i, w * _blinkMax);
            float moodBlinkL = 0f, moodBlinkR = 0f;
            SpeechFace(ref moodBlinkL, ref moodBlinkR);   // (Lilith.Speech.cs: her mouth on the line's cues, the mood held)
            if (_blinkL < 0 && _blinkR < 0)
                return;
            float bw = 0f;
            if (_blinkT >= 0f)
            {
                _blinkT += dt;
                const float close = 0.07f, hold = 0.03f, open = 0.12f;
                bw = _blinkT < close ? _blinkT / close : _blinkT < close + hold ? 1f : 1f - (_blinkT - close - hold) / open;
                if (_blinkT >= close + hold + open)
                {
                    _blinkT = -1f;
                    bw = 0f;
                }
            }
            else if (_t >= _nextBlink)
            {
                _blinkT = 0f;
                _nextBlink = _t + (_rng.NextDouble() < 0.15 ? 0.35f : R(2.0f, 6.0f));   // (now and then a double blink)
            }
            if (_blinkL >= 0) _face.SetBlendShapeWeight(_blinkL, Mathf.Clamp01(Mathf.Max(bw, moodBlinkL)) * _blinkMax);
            if (_blinkR >= 0) _face.SetBlendShapeWeight(_blinkR, Mathf.Clamp01(Mathf.Max(bw, moodBlinkR)) * _blinkMax);
        }

        void OnDestroy()
        {
            if (Current == this)
                Current = null;
            _poser?.Dispose();
            if (_prop != null)
                Destroy(_prop);
        }

        /// <summary>--lilith-act=T:action,T2:action (seconds after she appears; test shots) and --lilith-mood=.</summary>
        void Start()
        {
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a.StartsWith("--lilith-mood=", StringComparison.Ordinal))
                    SetMood(a.Substring(14));
                if (a.StartsWith("--lilith-act=", StringComparison.Ordinal))
                    foreach (var e in a.Substring(13).Split(','))
                    {
                        var kv = e.Split(':');
                        if (kv.Length == 2 && float.TryParse(kv[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var at))
                            _scripted.Add((at, kv[1]));
                    }
            }
        }
        readonly List<(float at, string act)> _scripted = new List<(float, string)>();

        void Update()
        {
            for (int i = _scripted.Count - 1; i >= 0; i--)
                if (_t >= _scripted[i].at)
                {
                    Debug.Log("Lilith: play " + _scripted[i].act + " " + Play(_scripted[i].act) + " (" + _oneShot + ")");
                    _scripted.RemoveAt(i);
                }
        }
    }
}
