using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using SmuckoDome.Core.Players;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Game.Entities
{
    /// <summary>
    /// Rig part (c4), scripts/cosmetics.gd dress / undress / _mount + WearAnchor and scripts/teams.gd dress: what a
    /// character wears and its team colour. Hats and face things ride the head bone, back things the chest (Head / Chest
    /// on the Kenney rigs): an anchor that follows the bone's position and its rotation relative to the rest pose (the
    /// rig rests upright, so a hat sits straight and tilts with the head when it nods). Each item is the shop's model
    /// (models/wear/&lt;id&gt;.glb, AssetSync copies them to Resources/Models/wear), fitted to its width, its bottom-centre
    /// at the item's offset (Godot metres: x the character's left, y up, z toward the back) and turned by its yaw / tilt; prize recolours get
    /// a shiny tinted material. Team games lay a see-through team colour over the body and what it wears (teams.gd
    /// overlay, TINT 0.38) with a team-coloured outline shell round it (OUTLINE 0.035 m, Mats.Outline). The pack avatar wears it instead: AvatarSkin.WearTeam.
    /// </summary>
    public static class Wear
    {
        public const string ResourcesDir = "Models/wear/";
        public static readonly string[] HeadBones = { "Head", "head" }, BackBones = { "Chest", "torso" };
        public const float TeamTint = 0.38f;
        /// <summary>teams.gd OUTLINE: metres the outline shell grows out of the body.</summary>
        public const float TeamOutline = 0.035f;

        public static Transform? BoneFor(CharacterRig rig, string slot)
        {
            if (rig.Skin != null && rig.Skin.WearBone(slot, out _) is Transform st)
                return st;   // (the pack avatar's head / chest)
            foreach (var n in slot == "back" ? BackBones : HeadBones)
                if (rig.Bone(n) is Transform t)
                    return t;
            return null;
        }

        /// <summary>cosmetics.gd:113-119 undress: every worn item off.</summary>
        public static void Undress(CharacterRig rig)
        {
            foreach (var a in rig.Holder.parent.GetComponentsInChildren<WearAnchor>(true))
                if (a.Rig == rig)
                    UnityEngine.Object.Destroy(a.gameObject);
            rig.Worn.Clear();
        }

        /// <summary>cosmetics.gd:123-153 dress: the outfit on the rig (unknown ids skipped). Returns what went on.</summary>
        public static List<string> Dress(CharacterRig rig, GdDict<string, string> outfit)
        {
            var on = new List<string>();
            foreach (var slot in Cosmetics.SlotIds)
            {
                if (!outfit.TryGetValue(slot, out var id) || !Cosmetics.Items.TryGetValue(id, out var it))
                    continue;
                var anchor = Mount(rig, slot, "wear_att_" + slot);
                if (anchor == null)
                    continue;
                string mdl = it.Model ?? id;
                var prefab = Resources.Load<GameObject>(ResourcesDir + (mdl.Contains("/") ? mdl.Substring(mdl.LastIndexOf('/') + 1) : mdl));
                var holder = new GameObject("wear_" + id).transform;
                holder.SetParent(anchor.transform, false);
                // cosmetics.gd puts it at (at.x, at.y, -at.z) in a frame whose +z is the character's front; the anchor's frame
                // here has its front on +Z too but is mirrored on x (glTFast): (-at.x, at.y, -at.z). (at.z &lt; 0: in front.)
                holder.localPosition = new Vector3(-it.At.X, it.At.Y, -it.At.Z);
                holder.localRotation = Quaternion.Euler(0f, (float)-it.Yaw, 0f);
                rig.Worn[slot] = id;
                on.Add(id);
                if (id == SmuckoDome.Game.World.VisorModel.Id && SmuckoDome.Game.World.VisorModel.Put(holder) is GameObject visor)
                {
                    // (a band round the forehead, not a cap on top of the head: smaller, and further down than the catalogue has the cap)
                    visor.transform.localScale = Vector3.one * 0.335f;
                    visor.transform.localPosition = new Vector3(0f, -0.185f, 0f);
                    continue;
                }
                if (prefab == null)
                    continue;   // (the model isn't synced: the anchor still says what's worn)
                var m = UnityEngine.Object.Instantiate(prefab, holder, false).transform;
                SmuckoDome.Game.World.ArtLook.Restyle(m);   // (the look: C by default)
                var b = CharacterRig.MeshBounds(m);
                float s = b.size.x > 0.0001f ? (float)(it.W / b.size.x) : 1f;
                m.localScale = Vector3.one * s;
                m.localPosition = -new Vector3(b.center.x * s, b.min.y * s, b.center.z * s);
                if (it.Tilt != 0.0)
                    m.localRotation = Quaternion.Euler((float)it.Tilt, 0f, 0f);   // (a turn about x keeps its sign in the x mirror; one about y flips: -yaw above)
                if (it.Tint is Rgba tc)
                    foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                    {
                        var mt = new Material(r.sharedMaterial);
                        mt.color = new Color(tc.R, tc.G, tc.B, 1f);
                        if (mt.HasProperty("_Metallic")) mt.SetFloat("_Metallic", 0.6f);
                        if (mt.HasProperty("_Smoothness")) mt.SetFloat("_Smoothness", 0.7f);
                        r.sharedMaterial = mt;
                    }
            }
            return on;
        }

        /// <summary>cosmetics.gd:156-196 mount / _mount: an upright, unscaled frame that rides the slot's bone (null: no such
        /// bone).</summary>
        public static WearAnchor? Mount(CharacterRig rig, string slot, string name)
        {
            var bone = BoneFor(rig, slot);
            if (bone == null)
                return null;
            var go = new GameObject(name);
            go.transform.SetParent(rig.Holder.parent, false);   // (the body: unscaled, metres)
            var a = go.AddComponent<WearAnchor>();
            a.Rig = rig;
            a.Bone = bone;
            var rest = rig.RestInHolder(bone.name);
            if (rig.Skin != null && rig.Skin.WearBone(slot, out var sr) == bone)
                rest = sr;
            a.RestInv = Quaternion.Inverse(rest);
            a.Follow();
            return a;
        }

        // ------------------------------------------------------------------ team tint (teams.gd)

        static readonly Dictionary<Color, Material> _overlays = new Dictionary<Color, Material>();
        static readonly Dictionary<Color, Material> _outlines = new Dictionary<Color, Material>();

        /// <summary>teams.gd overlay's next pass: the unshaded team-colour shell grown OUTLINE out of the body.</summary>
        public static Material OutlineOf(Rgba c)
        {
            var key = new Color(c.R, c.G, c.B, 1f);
            if (_outlines.TryGetValue(key, out var m) && m != null)
                return m;
            return _outlines[key] = SmuckoDome.Game.World.Mats.Outline(key, TeamOutline, "team_outline");
        }

        /// <summary>teams.gd:134-151 overlay: the see-through team colour (lit, so the look's own colours show through).</summary>
        public static Material Overlay(Rgba c)
        {
            var key = new Color(c.R, c.G, c.B, 1f);
            if (_overlays.TryGetValue(key, out var m) && m != null)
                return m;
            m = SmuckoDome.Game.World.Mats.Lit(new Color(c.R, c.G, c.B, TeamTint), "team_overlay");   // (TeamTint &lt; 1: see-through)
            m.renderQueue = (int)RenderQueue.Transparent + 1;
            if (m.HasProperty("_Smoothness"))
                m.SetFloat("_Smoothness", 0.1f);
            return _overlays[key] = m;
        }

        /// <summary>teams.gd:155-164 dress: every renderer of the character and what it wears gets the overlay and the
        /// outline shell as extra passes (null: off). Extra materials on a renderer only draw its last submesh, so a
        /// mesh with several submeshes (a model with several materials) gets the two passes on a "team_shell" child
        /// instead: the same mesh with all its triangles in one submesh (skinned: the same bones). Returns how many
        /// renderers carry it.</summary>
        public static int Tint(CharacterRig rig, Rgba? c)
        {
            int n = 0;
            if (rig.Skin != null)
            {
                // (the pack avatar: its clothes are dyed. The see-through colour and the shell lay over skin and hair too, and made people of plastic: 2026-12-23)
                rig.Skin.WearTeam(c);
                c = null;
            }
            var ov = c is Rgba cc ? Overlay(cc) : null;
            var ol = c is Rgba co ? OutlineOf(co) : null;
            var roots = new List<Transform> { rig.Holder };
            foreach (var a in rig.Holder.parent.GetComponentsInChildren<WearAnchor>(true))
                if (a.Rig == rig)
                    roots.Add(a.transform);
            foreach (var root in roots)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (r.name == ShellName)
                    {
                        r.transform.SetParent(null, false);   // (gone from the rig now; destroyed at the end of the frame)
                        UnityEngine.Object.Destroy(r.gameObject);
                    }
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = new List<Material>(r.sharedMaterials);
                    mats.RemoveAll(x => x != null && (x.name == "team_overlay" || x.name == "team_outline"));
                    if (ov != null)
                    {
                        bool lines = r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer;
                        var passes = new List<Material> { ov };
                        if (ol != null && !lines)
                            passes.Add(ol);
                        if (!lines && SubmeshesOf(r) > 1 && Shell(r, passes.ToArray()))
                        {
                            r.sharedMaterials = mats.ToArray();
                            n++;
                            continue;
                        }
                        mats.AddRange(passes);
                        n++;
                    }
                    r.sharedMaterials = mats.ToArray();
                }
            }
            return n;
        }

        /// <summary>The child renderer that carries the team passes of a multi-submesh renderer.</summary>
        public const string ShellName = "team_shell";

        static int SubmeshesOf(Renderer r)
        {
            if (r is SkinnedMeshRenderer sk)
                return sk.sharedMesh != null ? sk.sharedMesh.subMeshCount : 0;
            var mf = r.GetComponent<MeshFilter>();
            return r is MeshRenderer && mf != null && mf.sharedMesh != null ? mf.sharedMesh.subMeshCount : 0;
        }

        static readonly Dictionary<Mesh, Mesh> _merged = new Dictionary<Mesh, Mesh>();

        /// <summary>m with every submesh's triangles in one submesh (same vertices, bones and blend shapes).</summary>
        public static Mesh Merged(Mesh m)
        {
            if (_merged.TryGetValue(m, out var o) && o != null)
                return o;
            o = UnityEngine.Object.Instantiate(m);
            o.name = m.name + " (one submesh)";
            var tris = new List<int>();
            for (int i = 0; i < m.subMeshCount; i++)
                if (m.GetTopology(i) == MeshTopology.Triangles)
                    tris.AddRange(m.GetTriangles(i));
            o.subMeshCount = 1;
            o.SetTriangles(tris, 0, true);
            return _merged[m] = o;
        }

        static bool Shell(Renderer r, Material[] passes)
        {
            var go = new GameObject(ShellName);
            go.transform.SetParent(r.transform, false);
            go.layer = r.gameObject.layer;
            Renderer nr;
            if (r is SkinnedMeshRenderer sk)
            {
                var s = go.AddComponent<SkinnedMeshRenderer>();
                s.sharedMesh = Merged(sk.sharedMesh);
                s.bones = sk.bones;
                s.rootBone = sk.rootBone;
                s.localBounds = sk.localBounds;
                s.updateWhenOffscreen = sk.updateWhenOffscreen;
                s.quality = sk.quality;
                for (int i = 0; i < sk.sharedMesh.blendShapeCount; i++)
                    s.SetBlendShapeWeight(i, sk.GetBlendShapeWeight(i));
                nr = s;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = Merged(r.GetComponent<MeshFilter>().sharedMesh);
                nr = go.AddComponent<MeshRenderer>();
            }
            nr.shadowCastingMode = ShadowCastingMode.Off;
            nr.receiveShadows = false;
            nr.enabled = r.enabled;
            nr.sharedMaterials = passes;
            return true;
        }

        /// <summary>teams.gd:126-129 color_of: the hat colour if the mode gave one, else the team's.</summary>
        public static Rgba ColorOf(int team, Rgba? hat)
        {
            if (hat is Rgba h && h.A > 0f)
                return new Rgba(h.R, h.G, h.B, 1f);
            var tc = SmuckoDome.Core.Modes.TeamRules.TeamColors;
            return team >= 0 && team < tc.Length ? tc[team] : new Rgba(1, 1, 1);
        }
    }

    /// <summary>cosmetics.gd WearAnchor: follows the bone's position and its rotation relative to the rest pose (upright in
    /// the rest pose, tilting with the head), unscaled. Once a frame after the animation.</summary>
    [DefaultExecutionOrder(1000)]   // (after AvatarSkin poses the avatar)
    public sealed class WearAnchor : MonoBehaviour
    {
        public CharacterRig? Rig;
        public Transform? Bone;
        public Quaternion RestInv = Quaternion.identity;

        public void Follow()
        {
            if (Bone == null || Rig == null)
                return;
            transform.SetPositionAndRotation(Bone.position, Bone.rotation * RestInv);
        }

        void LateUpdate()
        {
            if (Bone == null)
            {
                Destroy(gameObject);
                return;
            }
            Follow();
        }
    }
}
