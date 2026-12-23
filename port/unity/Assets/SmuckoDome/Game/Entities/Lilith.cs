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

        /// <summary>Her tempo (2026-12-20, the owner: every movement slower, deliberate, seductive): one knob for everything
        /// that's hers alone on each client: how fast her gestures, work clips and idles play (x this), how long her blends
        /// and the hold at the end of a gesture are (/ this), how fast her head and eyes turn to a customer (x this). Her
        /// walks and turns on the spot are timed by the server (Core BarRules: WalkPace, TurnTime) and stay as they are.
        /// <c>--lilith-tempo=0.6</c> sets it for a take (default 0.6: the PC take-2 pick, 2026-12-20).</summary>
        public static float Tempo = ParseTempo(Environment.GetCommandLineArgs());

        public static float ParseTempo(string[] args)
        {
            foreach (var a in args)
                if (a.StartsWith("--lilith-tempo=", StringComparison.Ordinal)
                    && float.TryParse(a.Substring(15), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t))
                    return Mathf.Clamp(t, 0.3f, 1.5f);
            return 0.6f;
        }

        /// <summary>A gesture's blend in and out, and the hold on its last pose before she eases back into an idle (s).</summary>
        // (longer than before, 2026-12-20 "no pose pops": a gesture eases in over ~1 s, idles drift into each other over ~2 s)
        static float GestureFade => 0.6f / Tempo;
        static float IdleFade => 1.4f / Tempo;
        static float GestureHold => 0.4f / Tempo;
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
            // (The Mighty Cat's pours, 2026-12-20, played from their middle: the work window is short. Mixamo "Bartending"
            // only without them: ActionFallback)
            ["pour"] = new[] { "Serve_Pour_Drink_01", "Serve_Pour_Drink_02", "Serve_Pour_Drink_06", "Serve_Pour_Drink_07", "Serve_Pour_Drink_08" },
            // (no "wipe": there's no rag in any installed pack, and she mustn't mime one; 2026-12-20 the owner: every action
            // visibly does something)
            ["slide_drink"] = new[] { "Dismissing Gesture (1)", "Dismissing Gesture" },
            ["pick_bottle"] = new[] { "Picking Up Object" },
            ["pick_glass"] = new[] { "Picking Up Object" },
            ["pull_beer"] = new[] { "Serve_Pour_Drink_06", "Serve_Pour_Drink_07" },
            // her rag chores (the rag in her right hand; ThirdPartySetup.Bartender.cs bar/rag)
            ["wipe_counter"] = new[] { "Clean_Wipe_Counter_02" },
            // the Boston shaker (2026-12-20): the calmest of The Mighty Cat's three flairs, from its middle, at her pace
            ["shake_drink"] = new[] { "Flair_Shaker_02" },
            ["dry_glass"] = new[] { "Clean_Dry_Glass_01", "Clean_Dry_Glass_02", "Clean_Dry_Glass_03" },
            ["polish_glass"] = new[] { "Idle_Polish_Glasss_01", "Idle_Polish_Glasss_02", "Idle_Polish_Glasss_03" },
            ["pick_up"] = new[] { "Picking Up Object" },
            ["talk"] = new[] { "Talking", "Talking (1)", "acknowledging", "Flirty", "TalkFem" },   // (not "happy hand gesture": perky; TalkFem: ActorCore)
            ["dismiss"] = new[] { "Dismissing Gesture", "Dismissing Gesture (1)" },
            ["shake"] = new[] { "Shaking Head No", "Shaking Head No (1)", "annoyed head shake", "thoughtful head shake", "Interact_No_01" },
            ["nod"] = new[] { "head nod yes", "lengthy head nod", "hard head nod", "Interact_Approve_02" },
            ["sarcastic_nod"] = new[] { "Sarcastic Head Nod" },
            ["laugh"] = new[] { "Laughing" },
            ["kiss"] = new[] { "Blow A Kiss" },
            ["thanks"] = new[] { "Thankful" },
            ["yell"] = new[] { "angry gesture" },   // (not "Standing Yell": a 42 cm crouch and arms flung out)
            ["cocky"] = new[] { "being cocky" },
            ["sigh"] = new[] { "relieved sigh" },
            ["look_away"] = new[] { "look away gesture" },
            ["angry"] = new[] { "angry gesture" },
        };

        /// <summary>An action's clips when none of its own are installed (the older Mixamo set).</summary>
        public static readonly Dictionary<string, string[]> ActionFallback = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["pour"] = new[] { "Bartending" },
            ["pull_beer"] = new[] { "Bartending" },
        };

        /// <summary>Where a long work take starts (share of its length): the bartender pack's pours are 12-17 s takes and
        /// her work window a few seconds, so the window shows the pour itself, not the reach for the bottle.</summary>
        public static readonly Dictionary<string, float> WorkFrom = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            ["Serve_Pour_Drink_01"] = 0.35f, ["Serve_Pour_Drink_02"] = 0.35f, ["Serve_Pour_Drink_06"] = 0.35f,
            ["Serve_Pour_Drink_07"] = 0.35f, ["Serve_Pour_Drink_08"] = 0.35f, ["Flair_Shaker_02"] = 0.3f,
        };

        /// <summary>Her idles while she chats with someone at the counter (Lilith.Chat.cs): leaning on it, both hands on its
        /// top (IK), listening. Missing ones are skipped; none installed: her mood's idles.</summary>
        public static readonly string[] ChatIdles = { "BarChatLean", "Lean_On_Counter", "Interact_Lean_Listen_02" };

        /// <summary>What she holds during an action: a model from the bar kit (Resources/Models/bar, git-ignored). Nothing
        /// when the kit isn't installed (no home-made stand-ins). Her rag for wiping isn't in any installed pack yet.</summary>
        public static readonly Dictionary<string, string> Props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["pour"] = "bar/bottle", ["pick_bottle"] = "bar/bottle", ["pick_glass"] = "bar/glass", ["pull_beer"] = "bar/beer",
            ["wipe_counter"] = "bar/rag", ["dry_glass"] = "bar/rag", ["polish_glass"] = "bar/rag", ["shake_drink"] = "bar/shaker",
        };

        /// <summary>Moods for <see cref="SetMood"/>: the idles she drifts between.</summary>
        public static readonly Dictionary<string, string[]> Moods = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            // (the catwalk idle first and most: hip-led weight shifts; nothing that leans on or reaches for what isn't there)
            ["neutral"] = new[] { "Catwalk Idle", "Catwalk Idle", "GentleSwayingDancing", "HeadTilts", "HumanF_Idle01", "Counter_Idle", "Breathing Idle", "Female Idle", "weight shift" },
            ["happy"] = new[] { "Catwalk Idle", "Flirty", "GentleSwayingDancing", "Female Idle", "weight shift" },
            // (no "Bored": arms swinging, up on her toes, 8 cm of bob: not her; 2026-12-20 the owner's feedback, the studio's
            // motion audit LilithKnee.Motion)
            ["bored"] = new[] { "Catwalk Idle", "weight shift", "HeadTilts", "LookingTouchingMirrorReflection", "Look Around (1)", "Female Idle" },
            ["annoyed"] = new[] { "Catwalk Idle", "weight shift", "LookingTouchingMirrorReflection", "Female Idle" },
            // (Rokoko Studio's free mocap, trimmed to loops with her root locked, ThirdPartySetup.Mixamo.cs RokokoClips: a slow
            // hip-led sway, a flirty stance, head tilts, a look at herself and a touch of her hair; missing ones are skipped)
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
            if (!CheckAction(action, _len.ContainsKey(action)))
                return false;
            if (_ctl == null || _anim == null)
                return false;
            string? clip = null;
            if (Actions.TryGetValue(action, out var opts))
            {
                var have = Array.FindAll(opts, _len.ContainsKey);
                if (have.Length == 0 && ActionFallback.TryGetValue(action, out var fb))
                    have = Array.FindAll(fb, _len.ContainsKey);
                if (have.Length > 0)
                    clip = have[_rng.Next(have.Length)];
            }
            else if (_len.ContainsKey(action))
                clip = action;
            if (clip == null)
                return false;
            float from = WorkFrom.TryGetValue(clip, out var cs) ? cs * _len[clip] : 0f;
            _anim.CrossFadeInFixedTime(clip, GestureFade, 0, from);
            _oneShot = clip;
            float full = Mathf.Max(0.5f, (_len[clip] - from - 0.3f) / Tempo);   // (at her tempo, then held a moment on its last pose)
            _oneShotEnd = _t + (dur > 0f ? Mathf.Min(dur, full + GestureHold) : full + GestureHold);
            if (_steps.Count == 0 && Props.TryGetValue(action, out var pk))
            {
                // (an action on its own, e.g. --lilith-act: its usual thing in her hand; her work sets its own)
                Prop(pk, false);
                _playProp = true;
            }
            return true;
        }

        /// <summary>Tests set this: <see cref="Play(string)"/> of an action that isn't in <see cref="Actions"/> (and isn't an
        /// installed clip's name) throws instead of quietly doing nothing (2026-12-20 PC take 2: the demo kept calling
        /// "wipe", removed a take earlier, five times in 60 ms).</summary>
        public static bool Strict;

        /// <summary>False (and a warning, or an exception when <see cref="Strict"/>) for an unknown action.</summary>
        public static bool CheckAction(string action, bool isClip)
        {
            if (Actions.ContainsKey(action ?? "") || isClip)
                return true;
            string msg = "Lilith: unknown action \"" + action + "\" (Lilith.Actions: " + string.Join(", ", Actions.Keys) + ")";
            if (Strict)
                throw new ArgumentException(msg);
            Debug.LogWarning(msg);
            return false;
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
        RuntimeAnimatorController? _ctl;
        readonly Dictionary<string, float> _len = new Dictionary<string, float>(StringComparer.Ordinal);
        string _oneShot = "", _idle = "";
        float _oneShotEnd, _nextIdle;
        bool _playProp;

        Animator? _anim;
        HumanPoseHandler? _poser;
        HumanPose _pose;
        float[] _rest = Array.Empty<float>();
        Transform? _neck, _head, _eyeL, _eyeR, _hips, _hand, _palm, _handL, _palmL, _jaw;
        Quaternion _jawRot;
        Vector3 _hipsPos;
        Quaternion _hipsRot;
        SkinnedMeshRenderer? _face;
        int _blinkL = -1, _blinkR = -1;
        float _blinkMax = 100f;
        readonly List<(int i, float w)> _faceSet = new List<(int, float)>();
        float _t, _nextBlink = 2f, _blinkT = -1f, _nextSacc = 1f, _nextFind;
        Vector2 _sacc, _saccNow;
        float _lookYaw, _lookPitch, _chestYaw;
        Spring _lookYawS, _lookPitchS;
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

        /// <summary>What her clock says as she appears: well past zero, so a job that began before somebody joined still has its times on
        /// it (they came out below zero, which reads as "no deadline": a late joiner saw her start the order again from the
        /// beginning; 2026-12-21).</summary>
        const float Born = 1000f;

        void Init()
        {
            _t = Born;
            _nextBlink += Born;
            _nextSacc += Born;
            _nextChore += Born;
            _nextNod += Born;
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
                // (always: everything after the clip works on the pose the clip has just set. Unseen, Unity left the bones as they were and
                // the layers piled up on them frame after frame till she was in pieces, and out of her own bounds: never seen again,
                // 2026-12-21)
                _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _anim.enabled = true;
                _anim.Rebind();
                _anim.Update(0f);
                _neck = _anim.GetBoneTransform(HumanBodyBones.Neck);
                _head = _anim.GetBoneTransform(HumanBodyBones.Head);
                _eyeL = _anim.GetBoneTransform(HumanBodyBones.LeftEye);
                _eyeR = _anim.GetBoneTransform(HumanBodyBones.RightEye);
                _hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                _palm = _anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                _handL = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
                _palmL = _anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
                // (her walks move her by the clips' root motion or at their stride: Lilith.Walk.cs reads it)
                _anim.applyRootMotion = true;
                var relay = _anim.gameObject.GetComponent<LilithRoot>() ?? _anim.gameObject.AddComponent<LilithRoot>();
                relay.Owner = this;
                _nextIdle = Born + R(0f, 4f);
                SampleTakes();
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
            // (her hands are a mesh of their own, culled by where they hang at rest: a hand up at her face vanished from every
            // shot that ended at her waist)
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                r.updateWhenOffscreen = true;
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

        Transform? _thighR, _shinR, _footR, _thighL, _shinL, _footL;
        /// <summary>Frames where a knee was turned back towards her front (the studio's leg audit reads it).</summary>
        public static int KneeFixes;
        /// <summary>How far a bent knee may point away from her front (degrees) before it is turned back.</summary>
        public const float KneeCone = 45f;

        /// <summary>Knees bend forwards (2026-12-20, the owner: "her right knee shifts as if broken when she bends down").
        /// Some Mixamo clips put her knees where her proportions can't follow: Bartending's bend under the bar caves the right
        /// knee 23 degrees straight inwards, and later (its knee-stretch muscle at 1.28) bends it ~19 degrees backwards; the
        /// walk starts and catwalk sequences kink the trailing knee backwards. Every frame, right after the Animator: where a
        /// bent knee points more than <see cref="KneeCone"/> degrees away from her front (round the hip-to-foot line; her
        /// front from her thighs), it is turned towards it until it is inside the cone, at the same distance: the thigh turns
        /// to the new knee, the shin turns back to the foot, and the foot keeps the clip's position and rotation. Inside the
        /// cone nothing changes, and the change is continuous at its edge (no pops). (Not her toes: with the foot pointed
        /// back, as in a leg raised against the wall, they point away from a perfectly good knee.)</summary>
        void Knees()
        {
            if (_anim == null || !_anim.isHuman)
                return;
            if (_thighR == null)
            {
                _thighR = _anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                _shinR = _anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                _footR = _anim.GetBoneTransform(HumanBodyBones.RightFoot);
                _thighL = _anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                _shinL = _anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                _footL = _anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            }
            if (_thighR == null || _thighL == null || _shinR == null || _shinL == null || _footR == null || _footL == null)
                return;
            var right = Vector3.ProjectOnPlane(_thighR.position - _thighL.position, Vector3.up);
            if (right.sqrMagnitude < 1e-6f)
                return;
            var fwd = Vector3.Cross(right.normalized, Vector3.up);
            KneeForward(_thighR, _shinR, _footR, fwd);
            KneeForward(_thighL, _shinL, _footL, fwd);
        }

        static void KneeForward(Transform thigh, Transform shin, Transform foot, Vector3 fwd)
        {
            Vector3 a = thigh.position, k = shin.position, f = foot.position;
            var line = f - a;
            float len = line.magnitude;
            if (len < 1e-4f)
                return;
            var dir = line / len;
            var along = Vector3.Dot(k - a, dir) * dir;
            var off = (k - a) - along;
            float d = off.magnitude;
            if (d < 0.004f)
                return;   // (a straight leg points nowhere)
            var pole = Vector3.ProjectOnPlane(fwd, dir);
            if (pole.sqrMagnitude < 1e-6f)
                return;
            pole.Normalize();
            var cur = off / d;
            float ang = Vector3.Angle(cur, pole);
            if (ang <= KneeCone)
                return;
            var to = Vector3.RotateTowards(cur, pole, (ang - KneeCone) * Mathf.Deg2Rad, 0f);
            var kNew = a + along + to * d;
            var footRot = foot.rotation;
            thigh.rotation = Quaternion.FromToRotation(k - a, kNew - a) * thigh.rotation;
            var k2 = shin.position;
            shin.rotation = Quaternion.FromToRotation(foot.position - k2, f - k2) * shin.rotation;
            foot.rotation = footRot;
            KneeFixes++;
        }

        void LateUpdate()
        {
            // (the Animator's own step: her moves and her clips advance together at any frame rate, so the stride holds)
            float dt = _stepDt >= 0f ? _stepDt : Time.deltaTime;
            _t += dt;
            if (_ctl != null && _anim != null)
            {
                if (_stepDt >= 0f)
                    _anim.Update(dt);   // (the editor's studio shots: nothing updates the Animator there)
                if (NewBody)
                {
                    Calmer(dt);   // (Lilith.Take.cs)
                    Work(dt);     // (first: it moves and turns her; the feet are planted in the world after it)
                    TurnTo(dt);
                    Knees();
                    PoseTick();   // (Lilith.Poise.cs)
                    Body(dt);     // (Lilith.Body.cs: weight, a turn that runs down her body, feet that step)
                }
                else
                {
                    Knees();
                    Breathe();   // (Lilith.Flow.cs: never dead still)
                    Work(dt);
                }
                if (!Captured)
                    ArmSwing(dt);   // (the walk's own arms are the performer's)
                if (_take != null)
                    _anim.speed = _take.S.Pace;   // (a captured take at the performer's pace)
                else if (_walk == null)
                    _anim.speed = Captured ? IdlePace : Tempo;   // (every clip of hers but the walk at her tempo: gestures, work, idles)
                Idle();
                if (_jaw != null)
                    _jaw.localRotation = _jawRot;
                Look(dt);   // (her head and eyes find the customer, slowly, over whatever the clip does)
            }
            if (_poser != null)
            {
                Work(dt);   // (no clips: she still walks her paths on the server's clock, posed procedurally)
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
            VoiceMix();
            if (_ctl != null && NewBody)
                Arms(dt);   // (carrying, the free hand; Lilith.Body.cs)
            TakeHands(dt);   // (a captured take: Lilith.Take.cs)
            SetDown();       // (a chore cut short: Lilith.Chores.cs)
            Hands();   // (set-downs: her hand puts things on the counter; Lilith.Hands.cs)
            BeforeGrips(dt);
            Grips(dt);
            TakePins();
            OverBarAfter();
            if (_ctl != null && NewBody)
                Unsnap(dt);   // (last of all; Lilith.Poise.cs)
        }

        /// <summary>Chatting: she's at rest (no work, no walk) and a customer stands at the counter within 2.6 m in front of her.</summary>
        bool Chatting()
        {
            if (_walk != null || _target == null || _steps.Count > 0 && !(Captured && _take == null && _steps.TrueForAll(s => s.Kind == "wait")))
                return false;   // (waiting a moment after the drink is down: with him already)
            var d = Flat(_target.position - transform.position);
            return d.magnitude < 2.6f && Vector3.Dot(d.normalized, Flat(transform.forward).normalized) > 0.3f;
        }

        /// <summary>Back to idling when a one-shot ends; a different idle of the mood now and then.</summary>
        void Idle()
        {
            if (_oneShot != "")
            {
                if (_t < _oneShotEnd)
                    return;
                _oneShot = "";
                if (_playProp)
                {
                    _playProp = false;
                    Prop(null, false);
                }
                _nextIdle = _t;
            }
            // (somebody's there: she turns to him now, whatever idle she had just begun; it left her standing with her arms down for up to 14 s)
            if (_t < _nextIdle && !(Captured && _idle != _stand && Chatting()))
                return;
            if (Captured && Chatting())
            {
                Keep();   // (with him: Lilith.Chat.cs)
                return;
            }
            const string stand = "Catwalk Idle";
            if (NewBody && Chatting() && _len.ContainsKey(stand))
            {
                // (with him she poses, Lilith.Poise.cs, over one calm stance)
                if (_idle != stand || !_anim!.GetCurrentAnimatorStateInfo(0).IsName(stand) && !_anim.IsInTransition(0))
                    _anim!.CrossFadeInFixedTime(stand, 0.9f);
                _idle = stand;
                _nextIdle = _t + 2f;
                _goals.RemoveAll(g => g.Hold);
                return;
            }
            var set = Array.FindAll(Moods[Mood], _len.ContainsKey);
            var chat = Chatting() ? Array.FindAll(ChatIdles, _len.ContainsKey) : Array.Empty<string>();
            if (chat.Length > 0)
                set = chat;   // (someone at the counter in front of her: she leans in, hands on the counter)
            if (set.Length == 0)
                return;
            string next = set[_rng.Next(set.Length)];
            if (set.Length > 1 && next == _idle)
                next = set[(Array.IndexOf(set, next) + 1) % set.Length];
            _anim!.CrossFadeInFixedTime(next, IdleFade);
            _idle = next;
            _nextIdle = _t + Mathf.Max(R(7f, 14f), _len[next]);
            _goals.RemoveAll(g => g.Hold);
            if (Array.IndexOf(ChatIdles, next) >= 0)
                HoldCounter(_t + IdleFade * 0.5f, _nextIdle);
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
            if (_labHim != null)
                return _labHim;
            Transform? best = null;
            float bd = float.MaxValue;
            foreach (var rig in FindObjectsByType<CharacterRig>(FindObjectsSortMode.None))
            {
                // (before the counter as she stands behind it, wherever she has turned to for a word: TurnTo)
                var lp = Quaternion.Euler(0f, _turned, 0f) * transform.InverseTransformPoint(rig.transform.position);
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

        Transform? _listenTo;
        float _listenTill = -1f;
        /// <summary>She hears this one talking now (BarTalk, a few times a second while they do): her face goes to them, whatever she was
        /// looking at, with a small slow nod.</summary>
        public void Listen(Transform who)
        {
            var rig = who.GetComponentInChildren<CharacterRig>();
            _listenTo = rig != null ? rig.transform : who;   // (the figure stands at its feet; a body's own middle is a head too high)
            _listenTill = _t + 1.1f;
            _awayUntil = Mathf.Min(_awayUntil, _t);
        }
        Vector3 _aside;
        float _asideTill = -1f;
        /// <summary>A look at somebody or something in the room for so long, then back, unhurried. Not while she walks, has a customer in front of
        /// her or listens to someone; with her hands busy only while she speaks (a remark at the pool table: LookNew).</summary>
        public void Glance(Vector3 worldPoint, float seconds)
        {
            if (_walk != null || _back != 0f || _target != null || Listening || _take != null && !_take.S.Chore)
                return;
            _aside = worldPoint;
            _asideTill = _t + Mathf.Clamp(seconds, 0.5f, 8f);
        }

        /// <summary>A word to somebody her neck doesn't reach (the dartboard): she turns to them, unhurried, her feet stepping round, and back when it's
        /// said. Not with her hands busy, on her way, or with somebody at the counter.</summary>
        void TurnTo(float dt)
        {
            float want = 0f;
            bool free = _walk == null && (_take == null || _grabs == null && !_take.S.Chore) && _back == 0f && _steps.Count == 0;   // (a gesture as she talks is no work)
            if (free && _target == null && !Listening && _t < _asideTill + 3f && (Speaking || _t < _asideTill))
            {
                var d = Flat(_aside - transform.position);
                float off = Mathf.DeltaAngle(transform.eulerAngles.y - _turned, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                if (Mathf.Abs(off) > 65f)
                    want = Mathf.Sign(off) * Mathf.Min(Mathf.Abs(off) - 42f, 80f);
                _turnEnds = _t + 0.9f;
            }
            else if (free && _t < _turnEnds)
                want = _turnWant;   // (a beat after the last word)
            _turnWant = want;
            if (want == 0f && Mathf.Abs(_turned) < 0.05f && Mathf.Abs(_turnV) < 0.1f)
            {
                _turned = _turnV = 0f;
                return;
            }
            // (critically damped, never over 75 degrees a second; quicker back when work calls)
            float was = _turned;
            _turned = Mathf.SmoothDamp(_turned, want, ref _turnV, free ? 0.55f : 0.2f, free ? 75f : 200f, Mathf.Max(dt, 1e-4f));
            transform.rotation = Quaternion.Euler(0f, _turned - was, 0f) * transform.rotation;
        }
        float _turned, _turnV, _turnWant, _turnEnds = -1f;
        /// <summary>(labs) how far she has turned to somebody (degrees).</summary>
        public float Turned => _turned;

        /// <summary>(labs)</summary>
        public bool Listening => _listenTo != null && _t < _listenTill;

        /// <summary>How far round her head's middle is from the way she stands (degrees), and how much of that counts now (0..1).</summary>
        float _hipsYaw, _hipsW;

        /// <summary>Where she looks (the new body): the turn under way, the work or the spot in hand, else him; the face itself is
        /// aimed by <see cref="Gaze"/>.</summary>
        void LookNew(float dt)
        {
            if (_t >= _nextFind)
            {
                _nextFind = _t + 0.5f;
                _target = Customer();
            }
            var lead = LookPoint();
            bool turning = _back != 0f || _walk != null && (_t < _walk.TA || _t >= _walk.TB);
            bool work = _oneShot != "" && _oneShot != "walk";
            // (from the shelves her hips are elsewhere than the way she stands: her head goes by them, or it ends up over her back)
            _hipsW = Mathf.MoveTowards(_hipsW, _take != null && _grabs != null || _walk is { Stood: not null } ? 1f : 0f, dt / 0.25f);
            _hipsYaw = _hipsW > 0f ? HipYaw() * _hipsW : 0f;
            float yaw = 0f, pitch = -1f, w = 0.55f, speed = 3f;
            Vector3? at = lead;
            if (at == null && _target != null && _t >= _awayUntil)
                at = _target.position + Vector3.up * 1.52f;
            // (at work her hands have her eyes, but he keeps getting them back)
            if (work && lead == null && _target != null && Mathf.PerlinNoise(_t * 0.4f, 21.3f) < 0.42f)
                at = null;
            if (Glance() is Vector3 him)
                at = him;
            if (_t < _asideTill && !work && !turning && _walk == null && _take == null && !Listening)
                at = _aside;
            if (Listening)
                at = _listenTo!.position + Vector3.up * 1.52f;
            if (_take != null && TakeEyes() is Vector3 busy)
            {
                at = busy;   // (Lilith.Hold.cs: her hands have her eyes)
                turning = false;
            }
            if (Speaking && _t < _asideTill + 3f && _walk == null && !Listening && (_take == null || _take.S.Chore))
                at = _aside;   // (a word to somebody across the room: her eyes are on them till she's said it, a glass and a rag in her hands or not; pouring, on that)
            if (at is Vector3 eye)
            {
                var d = transform.InverseTransformDirection(eye - _head!.position);
                yaw = Mathf.Clamp(Mathf.DeltaAngle(_hipsYaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg), -75f, 75f);
                pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -30f, 38f);
                w = 0.95f;
                speed = 3.8f;
            }
            else if (_t < _awayUntil)
            {
                yaw = -34f;   // (a slow look aside, unimpressed)
                pitch = 6f;
                w = 0.9f;
            }
            else if (work)
                w = 0.15f;
            if (turning && Mathf.Abs(_headLead) > 2f)
            {
                yaw = Mathf.Clamp(_headLead, -78f, 78f);   // (a turn: the head goes first, ahead of the pelvis; Stroll)
                pitch = -2f;
                w = 0.95f;
                speed = 6.5f;
            }
            if (With && at != null)
                pitch += 5f;   // (her chin a little down, her eyes up at him from under her lashes)
            if (Listening)
                pitch += 2.2f + 2.2f * Mathf.Sin(_t * 4.2f);
            Gaze(yaw, pitch, w, speed, dt);
            EyeLead(at, dt);
            Eyes(dt);
        }

        void Look(float dt)
        {
            if (_head == null)
                return;
            if (NewBody && _ctl != null)
            {
                LookNew(dt);
                return;
            }
            if (_t >= _nextFind)
            {
                _nextFind = _t + 0.5f;
                _target = Customer();
            }
            float yaw = 0f, pitch = 4f;   // (idle: a little down, at the counter)
            var lead = LookPoint();   // (her eyes lead: the spot she sets a glass on, where her walk goes; Lilith.Flow.cs)
            if (lead != null || _target != null)
            {
                var eye = lead ?? _target!.position + Vector3.up * 1.5f;   // (a player's eye height, roughly)
                var d = transform.InverseTransformDirection(eye - _head.position);
                yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -70f, 70f);
                pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -25f, 30f);
            }
            // leaning in to chat (the counter leans look down at the counter): measure from where her face points now, so
            // her eyes come up to the customer whatever the clip does with her head
            if (_oneShot == "" && lead == null && _target != null && Array.IndexOf(ChatIdles, _idle) >= 0 && _eyeL != null && _eyeR != null)
            {
                var face = (_eyeL.position + _eyeR.position) * 0.5f - _head.position;
                var to = _target.position + Vector3.up * 1.5f - _head.position;
                var r = transform.right;
                float now = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, r), Vector3.ProjectOnPlane(face, r), r);
                float want = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, r), Vector3.ProjectOnPlane(to, r), r);
                pitch = Mathf.Clamp(want - now, -25f, 40f);
            }
            if (_oneShot != "" && lead == null)
            {
                yaw *= 0.5f;   // (the clip's own head moves come first)
                pitch *= 0.5f;
            }
            // (a slow, knowing turn of the head; twice as quick to find a customer's face while she leans in to chat)
            float k = 1f - Mathf.Exp(-dt * 2.2f * Tempo * (Array.IndexOf(ChatIdles, _idle) >= 0 ? 2f : 1f));
            _lookYaw = Mathf.Lerp(_lookYaw, yaw, k);
            _lookPitch = Mathf.Lerp(_lookPitch, pitch, k);
            // the chest follows the head a beat later (a third of the turn, at half the speed): head, then chest, then hips
            _chestYaw = Mathf.Lerp(_chestYaw, _lookYaw, k * 0.5f);
            float chest = _chestYaw * 0.3f;
            // neck 40%, head 60% of the rest, about her own up and right axes (after the muscle pose)
            var up = transform.up;
            var right = transform.right;
            if (_chestF != null)
                _chestF.rotation = Quaternion.AngleAxis(chest, up) * _chestF.rotation;
            float rest = _lookYaw - chest;
            if (_neck != null)
                _neck.rotation = Quaternion.AngleAxis(rest * 0.4f, up) * Quaternion.AngleAxis(_lookPitch * 0.4f, right) * _neck.rotation;
            _head.rotation = Quaternion.AngleAxis(rest * 0.6f, up) * Quaternion.AngleAxis(_lookPitch * 0.6f, right) * _head.rotation;
            Eyes(dt);
        }

        void Eyes(float dt)
        {
            var up = transform.up;
            var right = transform.right;
            // eyes: a saccade now and then (a small jump, held), on top of the look
            if (_t >= _nextSacc)
            {
                _nextSacc = _t + R(0.8f, 3.2f) / Tempo;
                _sacc = _rng.NextDouble() < 0.35 ? Vector2.zero : new Vector2(R(-6f, 6f), R(-3f, 3f));
            }
            _saccNow = Vector2.Lerp(_saccNow, _sacc, 1f - Mathf.Exp(-dt * 26f * Tempo));
            foreach (var e in new[] { _eyeL, _eyeR })
                if (e != null)
                    e.rotation = Quaternion.AngleAxis(_saccNow.x * (NewBody ? 0.45f : 1f) + _eyeLead.x, up) * Quaternion.AngleAxis(_saccNow.y * (NewBody ? 0.45f : 1f) + _eyeLead.y, right) * e.rotation;
        }

        void Blink(float dt)
        {
            if (_face == null)
                return;
            foreach (var (i, w) in _faceSet)
                _face.SetBlendShapeWeight(i, w * _blinkMax);
            float moodBlinkL = 0f, moodBlinkR = 0f;
            SpeechFace(ref moodBlinkL, ref moodBlinkR);   // (Lilith.Speech.cs: her mouth on the line's cues, the mood held)
            RestSmile(dt, ref moodBlinkL, ref moodBlinkR);   // (Lilith.Poise.cs)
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
            if (_propR != null)
                Destroy(_propR);
            if (_propL != null)
                Destroy(_propL);
            if (_ragRest != null)
                Destroy(_ragRest);
            if (_myGlass != null)
                Destroy(_myGlass);
            if (_myRag != null)
                Destroy(_myRag);
            if (_clearing != null)
                Destroy(_clearing);
            HandedOver();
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
                if (_t - Born >= _scripted[i].at)
                {
                    Debug.Log("Lilith: play " + _scripted[i].act + " " + Play(_scripted[i].act) + " (" + _oneShot + ")");
                    _scripted.RemoveAt(i);
                }
        }
    }
}
