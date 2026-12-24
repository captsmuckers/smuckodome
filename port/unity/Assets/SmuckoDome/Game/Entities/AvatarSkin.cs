using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// The player avatar from an installed art pack (BoZo Modular Characters; Assets/ThirdParty, git-ignored). The Kenney
    /// rig (<see cref="CharacterRig"/>) still runs underneath: its clips, the climb IK, the hands and every test read it.
    /// Only its meshes are hidden, and each frame its pose is copied onto the avatar through Mecanim's humanoid muscle
    /// space (HumanPoseHandler; the Kenney avatar is built at runtime from its bone names). The look picks a recipe of
    /// outfit pieces (the pack's Resources names) and colours; the player's colour goes on the top's main colour channel.
    /// Without the pack (<c>Resources/Models/avatar/base</c> missing), headless or with <c>--no-avatar</c> nothing changes.
    /// Wear items ride the avatar's head and chest bones (<see cref="WearBone"/>).
    /// </summary>
    [DefaultExecutionOrder(900)]   // (after the clip, ClimbPose, PbGrip; before WearAnchor follows the bones)
    public sealed class AvatarSkin : MonoBehaviour
    {
        public const string BaseResource = "Models/avatar/base";
        /// <summary>--no-avatar: keep the Kenney character even with the pack installed.</summary>
        public static bool Off;
        /// <summary>Tests: build the avatar where nothing draws (batchmode).</summary>
        public static bool Force;
        static GameObject? _base;
        static bool _looked;

        public static GameObject? BasePrefab()
        {
            if (!_looked)
            {
                _looked = true;
                _base = Resources.Load<GameObject>(BaseResource);
            }
            return _base;
        }

        public static bool Available => !Off && (Looks.Draws || Force) && BasePrefab() != null;

        public CharacterRig Rig = null!;
        public Transform Model = null!;
        public string LookId = "";
        public Rgba? Colour;
        HumanPoseHandler? _src, _dst;
        HumanPose _pose;
        readonly Dictionary<HumanBodyBones, Transform> _bones = new Dictionary<HumanBodyBones, Transform>();
        readonly Dictionary<HumanBodyBones, Quaternion> _rest = new Dictionary<HumanBodyBones, Quaternion>();
        int _dressFrames;

        /// <summary>Unity humanoid bone -> the Kenney rig's bone (character-*.glb).</summary>
        static readonly (HumanBodyBones h, string k)[] KenneyMap =
        {
            (HumanBodyBones.Hips, "Hips"), (HumanBodyBones.Spine, "Spine"), (HumanBodyBones.Chest, "Chest"), (HumanBodyBones.UpperChest, "UpperChest"),
            (HumanBodyBones.Neck, "Neck"), (HumanBodyBones.Head, "Head"),
            (HumanBodyBones.LeftShoulder, "LeftShoulder"), (HumanBodyBones.LeftUpperArm, "LeftArm"), (HumanBodyBones.LeftLowerArm, "LeftForeArm"), (HumanBodyBones.LeftHand, "LeftHand"),
            (HumanBodyBones.RightShoulder, "RightShoulder"), (HumanBodyBones.RightUpperArm, "RightArm"), (HumanBodyBones.RightLowerArm, "RightForeArm"), (HumanBodyBones.RightHand, "RightHand"),
            (HumanBodyBones.LeftUpperLeg, "LeftUpLeg"), (HumanBodyBones.LeftLowerLeg, "LeftLeg"), (HumanBodyBones.LeftFoot, "LeftFoot"), (HumanBodyBones.LeftToes, "LeftToes"),
            (HumanBodyBones.RightUpperLeg, "RightUpLeg"), (HumanBodyBones.RightLowerLeg, "RightLeg"), (HumanBodyBones.RightFoot, "RightFoot"), (HumanBodyBones.RightToes, "RightToes"),
            (HumanBodyBones.LeftThumbProximal, "LeftHandThumb1"), (HumanBodyBones.LeftThumbIntermediate, "LeftHandThumb2"),
            (HumanBodyBones.LeftIndexProximal, "LeftHandIndex1"), (HumanBodyBones.LeftIndexIntermediate, "LeftHandIndex2"), (HumanBodyBones.LeftIndexDistal, "LeftHandIndex3"),
            (HumanBodyBones.RightThumbProximal, "RightHandThumb1"), (HumanBodyBones.RightThumbIntermediate, "RightHandThumb2"),
            (HumanBodyBones.RightIndexProximal, "RightHandIndex1"), (HumanBodyBones.RightIndexIntermediate, "RightHandIndex2"), (HumanBodyBones.RightIndexDistal, "RightHandIndex3"),
        };

        /// <summary>A look's avatar: outfit pieces (the pack's Resources paths), whether it's the female body, and the
        /// colours of the top / bottom / hair / shoes (the top's is replaced by the player's colour when set).</summary>
        public sealed class Recipe
        {
            public bool Female;
            public string[] Pieces = System.Array.Empty<string>();
            public Color Top, Bottom, Hair, Shoes;
        }

        static Color C(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        /// <summary>The 12 looks (Core Looks.List) as avatars from the Everyday pack.</summary>
        public static readonly Dictionary<string, Recipe> Recipes = new Dictionary<string, Recipe>
        {
            ["character-male-a"] = new Recipe { Pieces = new[] { "HairFront/BSMC_HairFront_SweaptBack", "HairBack/BSMC_HairBack_Short", "Top/BSMC_Top_Hoodie", "Bottom/BSMC_Bottom_Jeans", "Feet/BSMC_Feet_StreetShoes" }, Top = C(0x3a6ea5), Bottom = C(0x2b3a55), Hair = C(0x3b2a1e), Shoes = C(0xe8e8e8) },
            ["character-female-a"] = new Recipe { Female = true, Pieces = new[] { "HairFront/BSMC_HairFront_LongSweeps", "HairBack/BSMC_HairBack_PonyTailLong", "Top/BSMC_Top_TankTop", "Bottom/BSMC_Bottom_Jeans", "Feet/BSMC_Feet_SlipOns" }, Top = C(0xc0392b), Bottom = C(0x34495e), Hair = C(0x6b3e26), Shoes = C(0x222222) },
            ["character-male-b"] = new Recipe { Pieces = new[] { "HairFront/BSMC_HairFront_Messy", "HairBack/BSMC_HairBack_Scrappy", "Top/BSMC_Top_Shirt", "Bottom/BSMC_Bottom_CargoPants", "Feet/BSMC_Feet_WorkBoots", "Hat/BSMC_Hat_Ballcap" }, Top = C(0x4e8a3e), Bottom = C(0x6b5b3e), Hair = C(0x222018), Shoes = C(0x5a3d22) },
            ["character-female-b"] = new Recipe { Female = true, Pieces = new[] { "HairFront/BSMC_HairFront_BangSideFlicks", "HairBack/BSMC_HairBack_ShortBob", "Top/BSMC_Top_Sweater", "Bottom/BSMC_Bottom_PleatedSkirt", "Feet/BSMC_Feet_ShortBoots" }, Top = C(0x8e44ad), Bottom = C(0x2c2c34), Hair = C(0xd9b26a), Shoes = C(0x3a2a20) },
            ["character-male-c"] = new Recipe { Pieces = new[] { "HairBack/BSMC_HairBack_Buzzed", "LowerFace/BSMC_LowerFace_FullBeard", "Top/BSMC_Top_CasualJacket", "Bottom/BSMC_Bottom_LooseJeans", "Feet/BSMC_Feet_BigBoots" }, Top = C(0x7a4a2a), Bottom = C(0x2b3a55), Hair = C(0x2a1d14), Shoes = C(0x2a2a2a) },
            ["character-female-c"] = new Recipe { Female = true, Pieces = new[] { "HairFront/BSMC_HairFront_Hime", "HairBack/BSMC_HairBack_LongStreight", "Top/Outfit_Top_ButtonUp", "Bottom/BSMC_Bottom_DressPants", "Feet/BSMC_Feet_OfficeShoes" }, Top = C(0xf0f0f0), Bottom = C(0x1e1e24), Hair = C(0x141414), Shoes = C(0x111111) },
            ["character-male-d"] = new Recipe { Pieces = new[] { "HairFront/BSMC_HairFront_Fohawk", "HairBack/BSMC_HairBack_Punk", "Top/BSMC_Top_TankTop", "Bottom/BSMC_Bottom_Shorts", "Feet/BMSC_Feet_SportsShoes", "UpperFace/BSMC_Face_ShadedGlasses" }, Top = C(0xf1c40f), Bottom = C(0x2c3e50), Hair = C(0xc0392b), Shoes = C(0xffffff) },
            ["character-female-d"] = new Recipe { Female = true, Pieces = new[] { "HairFront/BSMC_HairFront_WolfCut", "HairBack/BSMC_HairBack_TwinTailShort", "Top/Outfit_Top_OpenShoulder", "Bottom/BSMC_Bottom_ShortShorts", "Feet/BSMC_Feet_CoolShoes" }, Top = C(0xe84393), Bottom = C(0x2d3436), Hair = C(0xf5e6c8), Shoes = C(0xffffff) },
            ["character-male-e"] = new Recipe { Pieces = new[] { "HairFront/BSMC_HairFront_SweaptDreads", "HairBack/BSMC_HairBack_LongDreads", "Top/BSMC_Top_OpenJacket", "Bottom/BSMC_Bottom_BaggyPantsLong", "Feet/BSMC_Feet_StreetShoes" }, Top = C(0x16a085), Bottom = C(0x3d3d3d), Hair = C(0x1b1410), Shoes = C(0xd35400) },
            ["character-female-e"] = new Recipe { Female = true, Pieces = new[] { "HairFront/BSMC_HairFront_QuicklyHair", "HairBack/BSMC_HairBack_Wild", "Top/BSMC_Top_TurtleNeck", "Bottom/BSMC_Bottom_JeanSkirt", "Feet/BSMC_Feet_ComfyShoes" }, Top = C(0x2e86de), Bottom = C(0x4a69bd), Hair = C(0x8e2b1b), Shoes = C(0x2b2b2b) },
            ["character-male-f"] = new Recipe { Pieces = new[] { "HairBack/BSMC_HairBack_Short", "LowerFace/BSMC_LowerFace_Mustashe", "Top/BSMC_Top_DressShirt", "Bottom/BSMC_Bottom_DressPants", "Feet/BSMC_Feet_OfficeShoes", "Hat/BSMC_Hat_Fedora" }, Top = C(0xd6c8a8), Bottom = C(0x4a3b2a), Hair = C(0x9a9a9a), Shoes = C(0x2b1d12) },
            ["character-female-f"] = new Recipe { Female = true, Pieces = new[] { "HairFront/BSMC_HairFront_SweaptBack", "HairBack/BSMC_HairBack_Flare", "Top/BSMC_Top_Sweater", "Bottom/BSMC_Bottom_Skirt", "Feet/BSMC_Feet_Sandals", "UpperFace/BSMC_Face_RoundGlasses" }, Top = C(0x9b59b6), Bottom = C(0x5d4037), Hair = C(0xb0b0b0), Shoes = C(0x8d6e63) },
        };

        /// <summary>The avatar on this rig (hides the Kenney meshes), or null without the pack.</summary>
        public static AvatarSkin? Attach(CharacterRig rig, string look, double bodyH)
        {
            if (!Available || rig.Model == null)
                return null;
            // made under an inactive holder so the pack's scripts don't wake yet; where nothing draws (tests) they're
            // removed: they bake textures on the GPU
            var hold = new GameObject("avatar_hold");
            hold.SetActive(false);
            hold.transform.SetParent(rig.Holder, false);
            var go = Instantiate(BasePrefab()!, hold.transform, false);
            if (!Looks.Draws)
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb != null && (mb.GetType().Namespace ?? "").StartsWith("Bozo", System.StringComparison.Ordinal))
                        DestroyImmediate(mb);
            go.transform.SetParent(rig.Holder, false);
            Destroy(hold);
            go.name = "avatar";
            var skin = go.AddComponent<AvatarSkin>();
            skin.Rig = rig;
            skin.Model = go.transform;
            skin.LookId = look;
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman)
            {
                Debug.LogWarning("AvatarSkin: the avatar base has no humanoid Animator; keeping the default character");
                Destroy(go);
                return null;
            }
            anim.enabled = false;   // (we pose it from the Kenney rig)
            // the pack's own default man / woman first (head, body, eyes, skin, underwear), then the look's pieces on top
            var recipe = Recipes.TryGetValue(look, out var r) ? r : Recipes["character-male-a"];
            skin._system = go.GetComponent("OutfitSystem") as MonoBehaviour;
            skin._preset = Resources.Load<ScriptableObject>(recipe.Female ? "Base/1DefaultFemale" : "Base/1DefaultMale");
            if (Looks.Draws)
                skin.Dress();   // (tests in batchmode get the bare body: the pack's texture baking needs a GPU)
            // fit: the body (before outfits attach) BODY_H tall, bottom-centre at the feet (as CharacterRig fits Kenney)
            var b = CharacterRig.MeshBounds(go.transform);
            float fit = b.size.y > 0.0001f ? (float)(bodyH / b.size.y) : 1f;
            go.transform.localScale = Vector3.one * fit;
            go.transform.localPosition = -new Vector3(b.center.x * fit, b.min.y * fit, b.center.z * fit);
            skin._basePos = go.transform.localPosition;
            foreach (var t in System.Enum.GetValues(typeof(HumanBodyBones)))
            {
                var hb = (HumanBodyBones)t;
                if (hb == HumanBodyBones.LastBone)
                    continue;
                var bt = anim.GetBoneTransform(hb);
                if (bt != null)
                {
                    skin._bones[hb] = bt;
                    skin._rest[hb] = Quaternion.Inverse(rig.Holder.rotation) * bt.rotation;
                }
            }
            var src = KenneyAvatar(rig.Model);
            if (src == null)
            {
                Destroy(go);
                return null;
            }
            skin._src = new HumanPoseHandler(src, rig.Model);
            skin._dst = new HumanPoseHandler(anim.avatar, anim.transform);
            foreach (var mr in rig.Model.GetComponentsInChildren<Renderer>(true))
                mr.enabled = false;
            if (rig.Anim != null)
                rig.Anim.cullingType = AnimationCullingType.AlwaysAnimate;
            skin.Copy();
            return skin;
        }

        static readonly Dictionary<string, Avatar> _kenney = new Dictionary<string, Avatar>();

        /// <summary>The humanoid Avatar of a Kenney model, from its rest pose (built once per model).</summary>
        public static Avatar? KenneyAvatar(Transform model)
        {
            string key = model.name;
            if (_kenney.TryGetValue(key, out var have) && have != null)
                return have;
            var named = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (!named.ContainsKey(t.name))
                    named[t.name] = t;
            var human = new List<HumanBone>();
            foreach (var (h, k) in KenneyMap)
                if (named.ContainsKey(k))
                    human.Add(new HumanBone { humanName = HumanTrait.BoneName[(int)h], boneName = k, limit = new HumanLimit { useDefaultValues = true } });
            var skel = new List<SkeletonBone>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                skel.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
            var desc = new HumanDescription
            {
                human = human.ToArray(), skeleton = skel.ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
            };
            var av = AvatarBuilder.BuildHumanAvatar(model.gameObject, desc);
            if (av == null || !av.isValid || !av.isHuman)
            {
                Debug.LogWarning("AvatarSkin: couldn't build the Kenney humanoid avatar for " + key);
                return null;
            }
            av.name = key + "_human";
            return _kenney[key] = av;
        }

        public Transform? Bone(HumanBodyBones b) => _bones.TryGetValue(b, out var t) ? t : null;

        /// <summary>The bone a wear slot rides (head things the head, back things the chest) and its rest rotation in the
        /// holder's space.</summary>
        public Transform? WearBone(string slot, out Quaternion rest)
        {
            var hb = slot == "back" ? HumanBodyBones.Chest : HumanBodyBones.Head;
            rest = _rest.TryGetValue(hb, out var q) ? q : Quaternion.identity;
            return Bone(hb);
        }

        /// <summary>The team's colour, worn: the top in it, trousers or skirt darker (null: no team). Never skin or hair.</summary>
        public Rgba? Team { get; private set; }

        public void WearTeam(Rgba? c)
        {
            if (Equals(Team, c))
                return;
            Team = c;
            Recolour(Colour);
        }

        /// <summary>The look's colours on the outfit pieces (channel 1 of each: the pack's Outfit.SetColor, which re-bakes
        /// the merged character texture); the player's colour (when given) on the top. The pack's types live in
        /// Assembly-CSharp, which this assembly can't reference, so they're called by name.</summary>
        public void Recolour(Rgba? player)
        {
            Colour = player;
            if (_stage < 2)
                return;   // (still loading: colouring now breaks the pack's load; it's done once the pieces are on)
            var recipe = Recipes.TryGetValue(LookId, out var r) ? r : Recipes["character-male-a"];
            foreach (var mb in Model.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "Outfit")
                    continue;
                string n = mb.name;
                Color? c = n.Contains("Top") || n.Contains("Overall") ? (Team is Rgba t ? new Color(t.R, t.G, t.B, 1f) : player is Rgba p ? new Color(p.R, p.G, p.B, 1f) : recipe.Top)
                    : n.Contains("Bottom") ? (Team is Rgba b ? new Color(b.R * 0.5f, b.G * 0.5f, b.B * 0.5f, 1f) : recipe.Bottom)
                    : n.Contains("Hair") || n.Contains("LowerFace") ? recipe.Hair
                    : n.Contains("Feet") ? recipe.Shoes
                    : (Color?)null;
                if (c == null)
                    continue;
                var set = mb.GetType().GetMethod("SetColor", new[] { typeof(Color), typeof(int), typeof(bool) });
                try { set?.Invoke(mb, new object[] { c.Value, 1, true }); }
                catch (System.Exception e) { Debug.LogWarning("AvatarSkin: SetColor on " + n + ": " + e.Message); }
            }
        }

        MonoBehaviour? _system;
        int _stage;   // 0 the pieces attaching, 2 dressed

        ScriptableObject? _preset;

        static object? Get(object? o, string field) => o?.GetType().GetField(field)?.GetValue(o);

        object? Call(object o, string method, params object[] args)
        {
            foreach (var m in o.GetType().GetMethods())
                if (m.Name == method && m.GetParameters().Length == args.Length)
                    try { return m.Invoke(o, args); }
                    catch (System.Exception e) { Debug.LogWarning("AvatarSkin: " + method + ": " + (e.InnerException ?? e).Message); return null; }
            return null;
        }

        GameObject? Piece(string path)
        {
            var pf = Resources.Load<GameObject>(path);
            if (pf == null)
            {
                Debug.LogWarning("AvatarSkin: no outfit piece " + path);
                return null;
            }
            var piece = Instantiate(pf, Model, false);
            piece.name = pf.name;   // (it attaches itself to the skeleton in its Start)
            return piece;
        }

        /// <summary>The pack's default man / woman (head, body, eyes, skin colours, underwear: its preset's pieces, minus
        /// the kinds the look brings), then the look's pieces. The pack's own loader (a global async queue) stalls when
        /// characters come and go, so its steps are done here directly.</summary>
        void Dress()
        {
            var recipe = Recipes.TryGetValue(LookId, out var r) ? r : Recipes["character-male-a"];
            var kinds = new HashSet<string>();
            foreach (var p in recipe.Pieces)
                kinds.Add(p.Substring(0, p.IndexOf('/')));
            if (Get(Get(_preset, "data"), "outfitDatas") is System.Collections.IList datas)
                foreach (var d in datas)
                {
                    var path = Get(d, "outfit") as string;
                    if (string.IsNullOrEmpty(path) || kinds.Contains(path!.Substring(0, System.Math.Max(0, path.IndexOf('/')))))
                        continue;
                    var go = Piece(path);
                    var outfit = go != null ? go.GetComponent("Outfit") : null;
                    if (outfit != null && Get(d, "colors") is IList<Color> cols)
                        for (int c = 0; c < cols.Count && c < 9; c++)
                            Call(outfit, "SetColor", cols[c], c + 1, false);
                }
            foreach (var p in recipe.Pieces)
                Piece(p);
        }

        /// <summary>The preset's body shapes (BodyType etc.) on the attached pieces.</summary>
        void Shapes()
        {
            var data = Get(_preset, "data");
            if (_system == null || !(Get(data, "bodyIDs") is IList<string> ids) || !(Get(data, "bodyShapes") is IList<float> vs))
                return;
            for (int i = 0; i < ids.Count && i < vs.Count; i++)
                Call(_system, "SetShape", ids[i], vs[i]);
        }

        Vector3 _basePos;
        Transform? _kHips;
        /// <summary>How far the body is lowered now for sitting (m; labs).</summary>
        public float SitDrop { get; private set; }

        void Copy()
        {
            if (_src == null || _dst == null)
                return;
            Model.localPosition = _basePos;
            float sitW = SitIdleWeight();
            if (sitW > 0.001f)
                SampleSit();   // (before the copy: the seated idle's muscles, read back off this body)
            _src.GetHumanPose(ref _pose);
            if (sitW > 0.001f)
                BlendSit(sitW);
            _dst.SetHumanPose(ref _pose);
            Seat();
        }

        // ------------------------------------------------------------------ seated idles (2026-12-20, separate small patch)

        /// <summary>The seated idles (Rokoko Studio's free mocap, Sitting_Idle01 / 02, trimmed to loops by
        /// ThirdPartySetup into Resources/Models/avatar/sit.controller; git-ignored). Null without them.</summary>
        static AnimationClip[]? _sitClips;
        static bool _sitLooked;
        HumanPose _sitPose;
        float _sitT, _sitBlend;
        bool _seated;
        PlayerBody? _rider;
        int _sitPick = -1;
        /// <summary>How much of the seated idle a sitter's upper body takes (legs half: the seat's own pose keeps them on it).</summary>
        public const float SitUpper = 0.85f, SitLegs = 0.35f;

        static AnimationClip[]? SitClips()
        {
            if (!_sitLooked)
            {
                _sitLooked = true;
                var c = Resources.Load<RuntimeAnimatorController>("Models/avatar/sit");
                if (c != null && c.animationClips.Length > 0)
                    _sitClips = c.animationClips;
            }
            return _sitClips;
        }

        /// <summary>Seated on a chair or stool (thighs near level), not in a vehicle (a kart's driver keeps the drive pose):
        /// the seated idle's weight, eased in and out.</summary>
        float SitIdleWeight()
        {
            float want = 0f;
            _seated = SitDrop > (_seated ? 0.02f : 0.05f);   // (two edges: the idle changes the pose this is measured on, so one edge could flicker; a seat is 0.3 m)
            if (SitClips() != null && _seated)
            {
                var pb = Rig != null ? Rig.GetComponentInParent<PlayerBody>() : null;
                if (pb == null || pb.RidingIn == null)
                    want = 1f;
            }
            float dt = Time.deltaTime > 0f ? Time.deltaTime : 1f / 60f;
            _sitBlend = Mathf.MoveTowards(_sitBlend, want, dt * 1.2f);
            return _sitBlend;
        }

        void SampleSit()
        {
            var clips = _sitClips!;
            if (_sitPick < 0)
                _sitPick = Mathf.Abs(LookId.GetHashCode()) % clips.Length;   // (each sitter their own idle)
            var clip = clips[_sitPick];
            _sitT = (_sitT + (Time.deltaTime > 0f ? Time.deltaTime : 1f / 60f)) % Mathf.Max(clip.length, 0.1f);
            clip.SampleAnimation(_dst != null ? Model.GetComponentInChildren<Animator>().gameObject : Model.gameObject, _sitT);
            _dst!.GetHumanPose(ref _sitPose);
        }

        static int[]? _sitWeights;   // per muscle: 0 none, 1 upper body, 2 legs

        void BlendSit(float w)
        {
            if (_sitPose.muscles == null || _pose.muscles == null || _sitPose.muscles.Length != _pose.muscles.Length)
                return;
            if (_sitWeights == null)
            {
                _sitWeights = new int[HumanTrait.MuscleCount];
                for (int i = 0; i < HumanTrait.MuscleCount; i++)
                {
                    string n = HumanTrait.MuscleName[i];
                    _sitWeights[i] = n.Contains("Leg") || n.Contains("Foot") || n.Contains("Toes") ? 2 : n.Contains("Eye") || n.Contains("Jaw") ? 0 : 1;
                }
            }
            for (int i = 0; i < _pose.muscles.Length; i++)
            {
                int k = _sitWeights[i];
                if (k == 0)
                    continue;
                _pose.muscles[i] = Mathf.Lerp(_pose.muscles[i], _sitPose.muscles[i], w * (k == 1 ? SitUpper : SitLegs));
            }
        }

        /// <summary>Sitting (2026-12-20: the BoZo body floated ~0.37 m over every seat): the Kenney sit / drive clips bend the
        /// legs but leave the hips at standing height, which on the Kenney body is right at the seat (Godot's SIT_UP was
        /// tuned for it); copied as a HumanPose the BoZo hips stay at the BoZo's own standing height, much higher. So when
        /// the thighs are near level (seated), the body is lowered until its hips are where the Kenney hips are; eased in
        /// and out with the pose.</summary>
        void Seat()
        {
            var hip = Bone(HumanBodyBones.Hips);
            var knee = Bone(HumanBodyBones.LeftLowerLeg);
            var kneeR = Bone(HumanBodyBones.RightLowerLeg);
            if (_kHips == null && Rig != null && Rig.Model != null)
                foreach (var (h, k) in KenneyMap)
                    if (h == HumanBodyBones.Hips)
                        foreach (var t in Rig.Model.GetComponentsInChildren<Transform>(true))
                            if (t.name == k)
                            {
                                _kHips = t;
                                break;
                            }
            float want = 0f;
            if (hip != null && knee != null && _kHips != null)
            {
                var th = hip.position - (kneeR != null ? (knee.position + kneeR.position) * 0.5f : knee.position);
                float up = th.magnitude > 1e-4f ? th.y / th.magnitude : 1f;   // (1 standing: the thigh straight down; ~0 seated)
                float w = 1f - Mathf.InverseLerp(0.35f, 0.8f, up);
                // (lying down with the knees bent isn't sitting. 2026-12-22: a knocked or sleeping body was, just: on one picture it was lowered enough to
                // count as seated, the seated idle came in and changed the pose, on the next it wasn't any more: arms and legs shook all the while)
                // By the clip, not by how it leans: whoever sits, however far back, sits as before.
                if (Rig!.Anim != null && Rig.Anim["die"] is AnimationState down && down.enabled)
                    w *= 1f - Mathf.Clamp01(down.weight);
                // Nor is a body that lies there wedged, tipped over, when that clip is over (Big Rick's yard); in a vehicle it's the vehicle that tips.
                if (Rig.Holder.up.y < 0.65f)
                {
                    if (_rider == null)
                        _rider = Rig.GetComponentInParent<PlayerBody>();
                    if (_rider == null || _rider.RidingIn == null)
                        w *= Mathf.InverseLerp(0.35f, 0.65f, Rig.Holder.up.y);
                }
                want = Mathf.Max(0f, hip.position.y - _kHips.position.y) * w;
            }
            float dt = Time.deltaTime > 0f ? Time.deltaTime : 1f / 60f;
            SitDrop = Mathf.MoveTowards(SitDrop, want, dt * 3f);
            if (SitDrop > 1e-4f)
                Model.position -= Vector3.up * SitDrop;
        }

        void LateUpdate()
        {
            // the outfit pieces attach to the skeleton in their own Start: colour them again once they have
            if (_stage < 2 && ++_dressFrames == 3)
            {
                _stage = 2;
                Shapes();
                Recolour(Colour);
            }
            Copy();
        }

        void OnDestroy()
        {
            _src?.Dispose();
            _dst?.Dispose();
        }
    }
}
