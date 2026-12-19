using System.Collections.Generic;
using SmuckoDome.Core.Players;
using UnityEngine;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Rig part (a): the Kenney character on a player body (player.gd:2157-2186 _build_model, scripts/models.gd:127-144
    /// place). The model is the .glb from the Godot tree's models/characters (Editor/AssetSync copies it into the
    /// git-ignored Assets/External/Resources/Models; glTFast imports it with its legacy Animation clips). It's picked from
    /// the player's look and name (Core Looks.Resolve), scaled so its bounds are BODY_H tall, bottom-centre at the feet,
    /// times the look's build (stockier / slighter: visual only, the capsule hull is the same). Godot turns the model
    /// 180 degrees and Unity's space flips Z; glTFast's import flips X: the two cancel, so the holder isn't turned.
    /// The body's <see cref="PlayerAnim"/> picks the clip; a new one crossfades in over its blend, and the speed scale
    /// follows every frame (Godot's AnimationPlayer.speed_scale). The physics hull stays the capsule.
    /// </summary>
    public sealed class CharacterRig : MonoBehaviour
    {
        public const string ResourcesDir = "Models/characters/";

        public PlayerBody? Body;
        public string LookId = "";
        public Transform Holder = null!;
        public Transform Model = null!;
        public Animation? Anim;
        /// <summary>The model's unscaled bounds in its own space (Godot models.gd bounds) and the fit scale.</summary>
        public Bounds RestBounds;
        public float Fit;
        readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
        /// <summary>Each bone's rest rotation in the holder's space (captured at Build, before any animation: the wear
        /// anchors' upright reference, cosmetics.gd corr_init).</summary>
        readonly Dictionary<string, Quaternion> _rest = new Dictionary<string, Quaternion>();
        /// <summary>Rig part (c4): slot -&gt; the item id it wears now; the team colour laid over it (null: none).</summary>
        public readonly Dictionary<string, string> Worn = new Dictionary<string, string>();
        public SmuckoDome.Core.Gd.Rgba? Tinted { get; private set; }
        /// <summary>The pack avatar drawn over this rig (AvatarSkin), or null: the Kenney model shows.</summary>
        public AvatarSkin? Skin;
        bool _tintSet;

        public static GameObject? Prefab(string look) => Resources.Load<GameObject>(ResourcesDir + look);

        /// <summary>Build the rig for this look under `parent` (the body), feet at -bodyH/2. null if the model isn't there.</summary>
        public static CharacterRig? Build(Transform parent, string look, double bodyH)
        {
            var prefab = Prefab(look);
            if (prefab == null)
                return null;
            var holder = new GameObject("character_" + look).transform;
            holder.SetParent(parent, false);
            holder.localPosition = new Vector3(0, (float)(-bodyH * 0.5), 0);
            var bd = SmuckoDome.Core.Players.Looks.BuildOf(look);
            holder.localScale = new Vector3(bd.X, bd.Y, bd.Z);
            var model = Instantiate(prefab, holder, false).transform;
            model.name = look;
            SmuckoDome.Game.World.ArtLook.Restyle(model);   // (the look: C by default)
            var rig = holder.gameObject.AddComponent<CharacterRig>();
            rig.LookId = look;
            rig.Holder = holder;
            rig.Model = model;
            rig.RestBounds = MeshBounds(model);
            var b = rig.RestBounds;
            // models.gd fit_scale (fit = (0, BODY_H, 0): uniform, by height) and the bottom-centre offset
            rig.Fit = b.size.y > 0.0001f ? (float)(bodyH / b.size.y) : 1f;
            model.localScale = Vector3.one * rig.Fit;
            model.localPosition = -new Vector3(b.center.x * rig.Fit, b.min.y * rig.Fit, b.center.z * rig.Fit);
            rig.Anim = model.GetComponentInChildren<Animation>();
            if (rig.Anim != null)
            {
                rig.Anim.playAutomatically = false;
                foreach (AnimationState st in rig.Anim)
                    st.wrapMode = System.Array.IndexOf(PlayerAnim.Loops, st.name) >= 0 ? WrapMode.Loop : WrapMode.ClampForever;
            }
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (!rig._bones.ContainsKey(t.name))
                {
                    rig._bones[t.name] = t;
                    rig._rest[t.name] = Quaternion.Inverse(holder.rotation) * t.rotation;
                }
            rig.Skin = AvatarSkin.Attach(rig, look, bodyH);   // (the pack's avatar when installed; else nothing changes)
            return rig;
        }

        /// <summary>models.gd bounds: every mesh's own bounds (rest mesh, not skinned) in the model's space.</summary>
        public static Bounds MeshBounds(Transform model)
        {
            bool first = true;
            var o = new Bounds();
            var toModel = model.worldToLocalMatrix;
            void Add(Mesh? m, Transform t)
            {
                if (m == null)
                    return;
                var mb = m.bounds;
                var rel = toModel * t.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) != 0 ? 1 : -1, (k & 2) != 0 ? 1 : -1, (k & 4) != 0 ? 1 : -1));
                    var p = rel.MultiplyPoint3x4(c);
                    if (first) { o = new Bounds(p, Vector3.zero); first = false; }
                    else o.Encapsulate(p);
                }
            }
            foreach (var s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Add(s.sharedMesh, s.transform);
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                Add(f.sharedMesh, f.transform);
            return o;
        }

        public Transform? Bone(string name) => _bones.TryGetValue(name, out var t) ? t : null;
        public Quaternion RestInHolder(string name) => _rest.TryGetValue(name, out var q) ? q : Quaternion.identity;

        /// <summary>player.gd:2204-2210 redress: the outfit off and on again; the team colour over it (re-applied next frame).</summary>
        public void Dress(SmuckoDome.Core.Gd.GdDict<string, string> outfit)
        {
            Wear.Undress(this);
            Wear.Dress(this, outfit);
            _tintSet = false;
        }

        /// <summary>Hook the body's animation choice: a new clip crossfades in (_play: anim.play(n, 0.15)).</summary>
        public void Attach(PlayerBody body)
        {
            Body = body;
            body.Anim.OnPlay = (clip, blend) => Play(clip, blend);
            if (body.Anim.Cur != "")
                Play(body.Anim.Cur, 0.0);
        }

        public void Play(string clip, double blend)
        {
            if (Anim == null || Anim[clip] == null)
                return;
            if (blend <= 0.0)
                Anim.Play(clip);
            else
                Anim.CrossFade(clip, (float)blend);
        }

        void LateUpdate()
        {
            // teams.gd dress: the team colour over the body and what it wears, following the body's team
            if (Body != null)
            {
                SmuckoDome.Core.Gd.Rgba? want = Body.Team >= 0 ? Wear.ColorOf(Body.Team, Body.Hat) : null;
                if (!_tintSet || !Equals(want, Tinted))
                {
                    Wear.Tint(this, want);
                    Tinted = want;
                    _tintSet = true;
                }
            }
            if (Body == null || Anim == null)
                return;
            var st = Body.Anim.Cur != "" ? Anim[Body.Anim.Cur] : null;
            if (st != null)
                st.speed = (float)Body.Anim.SpeedScale;   // (AnimationPlayer.speed_scale: the whole player)
        }
    }
}
