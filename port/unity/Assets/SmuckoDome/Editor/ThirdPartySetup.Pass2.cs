using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Import pass 2 (2026-12-20), the prefabs, from the sources <see cref="Fetch"/> copied in (all under Assets/ThirdParty,
    /// git-ignored; a missing source makes nothing and the game keeps its old look):
    /// <list type="bullet">
    /// <item>Deadline's zombies: <c>Models/deadline/zombie_N.prefab</c> (the Shirtless Zombie, realistic, in three skins), each a Humanoid with an Animator on <c>Models/deadline/zombie.controller</c>: states named
    /// &lt;group&gt;&lt;n&gt; (idle0, walk0, walk1, run0, attack0 ...) from the Mixamo zombie clips, the Scary Zombie Pack and
    /// Kevin Iglesias' Zombie Animations FREE (<see cref="ZedClips"/>). Modes/Deadline/ZedLook.cs picks them by state.</item>
    /// <item>Sentai's robot: <c>Models/sentai/mech.prefab</c>, SKULLVERTEX's Giant Mech (Generic rig) in its idle pose,
    /// 11.5 m tall, feet on the floor; Modes/Sentai/Look/MechSkin.cs turns its bones with the code robot's limbs.</item>
    /// <item>The effects: <c>Models/fx/&lt;name&gt;.prefab</c> (<see cref="FxSources"/>; Game/World/FxTable.cs maps the game's
    /// events to them): Cartoon FX Remaster Free (its own .cfxrshader shaders, made by its editor-only importer) and Hovl
    /// Magic Effects FREE (built-in particle materials converted to URP Particles/Unlit in place). No scripts, lights or
    /// sounds stay on them.</item>
    /// <item>Paintball's splats: <c>Models/decal/paint_splat.prefab</c>, a quad facing +Y with the Free Surface Decals
    /// paint splatter, whitened so the game tints it the team's colour.</item>
    /// </list>
    /// </summary>
    public static partial class ThirdPartySetup
    {
        // ------------------------------------------------------------------ Deadline: the zombies

        /// <summary>Zombie clips: (state group, file under Assets/ThirdParty, loops). Groups: idle, walk, run, attack, tear
        /// (at a window's boards), bite (grabbing / eating), hit, death, crawl (legless, climbing in), rise (after a drop),
        /// scream. The Scary Zombie Pack repeats five of the loose clips (attack, death, neck bite, crawl, scream): those
        /// copies are left out.</summary>
        public static readonly (string Group, string File, bool Loop)[] ZedClips =
        {
            ("idle", "ZombieMixamo/Zombie Idle.fbx", true),
            ("idle", "ZombieMixamo/Scary/zombie idle.fbx", true),
            ("idle", "KevinIglesiasZombie/Animations/Zombie@Idle01.fbx", true),
            ("walk", "ZombieMixamo/Scary/zombie walk.fbx", true),
            ("walk", "KevinIglesiasZombie/Animations/Zombie@Walk01.fbx", true),
            ("walk", "ZombieMixamo/Zombie Stumbling.fbx", true),
            ("run", "ZombieMixamo/Zombie Running.fbx", true),
            ("run", "ZombieMixamo/Scary/zombie run.fbx", true),
            ("attack", "ZombieMixamo/Zombie Attack.fbx", false),
            ("attack", "ZombieMixamo/Zombie Attack (1).fbx", false),
            ("attack", "ZombieMixamo/Zombie Punching.fbx", false),
            ("attack", "ZombieMixamo/Zombie Headbutt.fbx", false),
            ("attack", "KevinIglesiasZombie/Animations/Zombie@Attack01.fbx", false),
            ("tear", "ZombieMixamo/Zombie Kicking.fbx", false),
            ("tear", "ZombieMixamo/Zombie Punching.fbx", false),
            ("bite", "ZombieMixamo/Zombie Neck Bite.fbx", false),
            ("bite", "ZombieMixamo/Scary/zombie biting.fbx", false),
            ("bite", "ZombieMixamo/Scary/zombie biting (2).fbx", false),
            ("hit", "KevinIglesiasZombie/Animations/Zombie@Damage01.fbx", false),
            ("death", "ZombieMixamo/Zombie Death.fbx", false),
            ("death", "ZombieMixamo/Scary/zombie dying.fbx", false),
            ("death", "KevinIglesiasZombie/Animations/Zombie@Death01_A.fbx", false),
            ("crawl", "ZombieMixamo/Zombie Crawl.fbx", true),
            ("crawl", "ZombieMixamo/Scary/running crawl.fbx", true),
            ("rise", "ZombieMixamo/Zombie Stand Up.fbx", false),
            ("rise", "ZombieMixamo/Zombie Stand Up (1).fbx", false),
            ("scream", "ZombieMixamo/Zombie Scream.fbx", false),
        };

        const string ZedDir = ModelsOut + "deadline/";

        static void Zombies()
        {
            // the clips: Humanoid, root motion baked into the pose (the server moves them; they play on the spot)
            var clips = new List<(string Group, AnimationClip Clip)>();
            foreach (var (group, file, loop) in ZedClips)
            {
                var p = Root + "/" + file;
                if (AssetImporter.GetAtPath(p) is not ModelImporter mi)
                    continue;
                bool kevin = file.StartsWith("KevinIglesias", StringComparison.Ordinal);
                if (!kevin)
                {
                    mi.animationType = ModelImporterAnimationType.Human;
                    mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    mi.importAnimation = true;
                    var src = mi.defaultClipAnimations;
                    if (src.Length == 0)
                        continue;
                    var c = src[0];
                    c.name = Path.GetFileNameWithoutExtension(file);
                    c.loopTime = loop;
                    c.lockRootRotation = true;
                    c.lockRootHeightY = true;
                    c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true;
                    c.keepOriginalPositionXZ = false;
                    c.keepOriginalPositionY = false;
                    c.heightFromFeet = true;   // (the feet on the floor at the start: Mixamo's hips sit higher than the model's)
                    mi.clipAnimations = new[] { c };
                    mi.SaveAndReimport();
                }
                var clip = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()
                    .Where(a => !a.name.StartsWith("__preview__", StringComparison.Ordinal) && !a.name.Contains("[RM]")).FirstOrDefault();
                if (clip != null)
                    clips.Add((group, clip));
            }
            if (clips.Count == 0)
            {
                Debug.Log("ThirdPartySetup: no zombie clips; Deadline keeps its code-made coworkers");
                return;
            }
            Directory.CreateDirectory(ZedDir);
            var ctlPath = ZedDir + "zombie.controller";
            AssetDatabase.DeleteAsset(ctlPath);
            var ctl = AnimatorController.CreateAnimatorControllerAtPath(ctlPath);
            var sm = ctl.layers[0].stateMachine;
            var n = new Dictionary<string, int>();
            foreach (var (group, clip) in clips)
            {
                n.TryGetValue(group, out int k);
                n[group] = k + 1;
                var st = sm.AddState(group + k);
                st.motion = clip;
                st.writeDefaultValues = true;
                st.iKOnFeet = group == "idle" || group == "walk" || group == "run";
                if (group == "idle" && k == 0)
                    sm.defaultState = st;
            }
            EditorUtility.SetDirty(ctl);
            Debug.Log("ThirdPartySetup: zombie animations: " + string.Join(", ", n.Select(kv => kv.Key + " x" + kv.Value)));

            // the models: the realistic Shirtless Zombie (Deadline is the realistic family) in three skins: as it comes, a
            // pale grey-green one, a dark bruised one (the trousers vary too). The Stylized Zombie (ArtStore3D) reads as a cartoon
            // kid (cap, shorts, big head: the owner's "the infected looked like kids") and Kevin Iglesias' model is a plain
            // grey mannequin: both left out, their clips kept.
            int made = 0;
            void Model(string fbx, Action<GameObject> prep)
            {
                var path = Root + "/" + fbx;
                if (AssetImporter.GetAtPath(path) is not ModelImporter mi)
                    return;
                if (mi.animationType != ModelImporterAnimationType.Human)
                {
                    mi.animationType = ModelImporterAnimationType.Human;
                    mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    mi.SaveAndReimport();
                }
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                if (src == null || avatar == null || !avatar.isHuman)
                {
                    Debug.LogWarning("ThirdPartySetup: " + fbx + " is not a Humanoid; skipped");
                    return;
                }
                var root = new GameObject("zombie_" + made);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.transform.SetParent(root.transform, false);
                prep(inst);
                var an = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
                an.avatar = avatar;
                an.runtimeAnimatorController = ctl;
                an.applyRootMotion = false;
                an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                PrefabUtility.SaveAsPrefabAsset(root, ZedDir + root.name + ".prefab");
                Debug.Log("ThirdPartySetup: deadline/" + root.name + " from " + fbx + " size " + Bounds(root).size.ToString("0.00"));
                UnityEngine.Object.DestroyImmediate(root);
                made++;
            }
            var body = AssetDatabase.LoadAssetAtPath<Material>(Root + "/ShirtlessZombie/Materials/URP/ZombieBB_Body_URP.mat");
            var cloth = AssetDatabase.LoadAssetAtPath<Material>(Root + "/ShirtlessZombie/Materials/URP/ZombieBB_Clothes_URP.mat");
            if (body != null && cloth != null)
            {
                Material Tinted(Material m, string name, Color c)
                {
                    Directory.CreateDirectory(GenDir);
                    var path = GenDir + name + ".mat";
                    AssetDatabase.DeleteAsset(path);
                    var t = new Material(m);
                    t.SetColor("_BaseColor", c);
                    AssetDatabase.CreateAsset(t, path);
                    return t;
                }
                var skins = new[]
                {
                    (body, cloth),
                    (Tinted(body, "zombie_body_pale", new Color(0.78f, 0.86f, 0.74f)), Tinted(cloth, "zombie_cloth_grey", new Color(0.62f, 0.64f, 0.66f))),
                    (Tinted(body, "zombie_body_dark", new Color(0.62f, 0.5f, 0.48f)), Tinted(cloth, "zombie_cloth_blue", new Color(0.45f, 0.52f, 0.7f))),
                };
                foreach (var (b, c) in skins)
                    Model("ShirtlessZombie/Models/ShirtlessZombie_FREE.fbx", g =>
                    {
                        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                        {
                            var ms = r.sharedMaterials;
                            for (int i = 0; i < ms.Length; i++)
                                ms[i] = r.name.IndexOf("Cloth", StringComparison.OrdinalIgnoreCase) >= 0 || (ms[i] != null && ms[i].name.Contains("Clothes")) ? c : b;
                            r.sharedMaterials = ms;
                        }
                    });
            }
            // (no stale variants from an earlier run with more models)
            for (int i = made; i < 8; i++)
                AssetDatabase.DeleteAsset(ZedDir + "zombie_" + i + ".prefab");
        }

        // ------------------------------------------------------------------ Sentai: the Giant Mech

        static void Mech()
        {
            const string fbx = Root + "/GiantMech/Meshes/Mech.fbx";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (src == null)
            {
                Debug.Log("ThirdPartySetup: no Giant Mech; Sentai keeps its code-made robot");
                return;
            }
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Root + "/GiantMech" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m != null && m.shader != lit)
                    ToUrp(m, lit);
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/GiantMech/Materials/ArtilleryMech.mat");
            var root = new GameObject("mech");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.transform.SetParent(root.transform, false);
            // the idle stance (arms down, legs straight: the code robot's rest pose) baked into the bones
            var idle = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == "IdleUnarmed");
            if (idle != null)
                idle.SampleAnimation(inst, 0f);
            foreach (var an in inst.GetComponentsInChildren<Animator>(true))
                UnityEngine.Object.DestroyImmediate(an);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (mat != null)
                    r.sharedMaterials = r.sharedMaterials.Select(_ => mat).ToArray();
                if (r is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = true;   // (its limbs swing far from the bind pose's box)
            }
            var b = Bounds(root);
            float k = 11.5f / Mathf.Max(0.01f, b.size.y);
            inst.transform.localScale *= k;
            b = Bounds(root);
            inst.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            Directory.CreateDirectory(ModelsOut + "sentai");
            PrefabUtility.SaveAsPrefabAsset(root, ModelsOut + "sentai/mech.prefab");
            Debug.Log("ThirdPartySetup: sentai/mech size " + Bounds(root).size.ToString("0.00") + " (scale " + k.ToString("0.000") + ")");
            UnityEngine.Object.DestroyImmediate(root);
        }

        // ------------------------------------------------------------------ the effects

        const string Cfxr = "CartoonFX/CFXR Prefabs/";
        const string Hovl = "HovlMagic/Prefabs/";

        /// <summary>Effect name (FxTable's rows) -> pack prefab (under Assets/ThirdParty). Chosen 2026-12-20: Cartoon FX
        /// for the cartoony and generic events, Hovl's magic for the fantasy modes, the blood and Hovl's smoke-and-fire
        /// explosion for Deadline.</summary>
        public static readonly (string Name, string Src)[] FxSources =
        {
            ("smoke_puff", Hovl + "Smoke effects/Smoke puff.prefab"),
            ("explosion", Cfxr + "Explosions/CFXR Explosion 1.prefab"),
            ("explosion_big", Cfxr + "Explosions/CFXR Explosion 1.prefab"),
            ("fire_explosion", Hovl + "Hits and explosions/Explosion.prefab"),   // (Deadline: the least cartoony blast of the two packs)
            ("water_splash", Cfxr + "Liquids/CFXR Water Splash (Smaller).prefab"),
            ("splat_burst", Cfxr + "Liquids/CFXR2 Blood Shape Splash.prefab"),
            ("blood", Cfxr + "Liquids/CFXR2 Blood (Directional).prefab"),
            ("steam", Cfxr + "Misc/CFXR3 Hit Misc F Smoke.prefab"),
            ("fire_burst", Cfxr + "Fire/CFXR3 Hit Fire B (Air).prefab"),
            ("hit_heavy", Cfxr + "Impacts/CFXR Hit D 3D (Yellow).prefab"),
            ("hit_light", Cfxr + "Misc/CFXR3 Hit Misc A.prefab"),
            ("ground_hit", Cfxr + "Impacts/CFXR2 Ground Hit.prefab"),
            ("wind", Cfxr + "Nature/CFXR4 Wind Trails.prefab"),
            ("bubbles", Cfxr + "Magic Misc/CFXR4 Bouncing Glows Bubble (Blue Purple).prefab"),
            ("cartoon_poof", Cfxr + "Misc/CFXR Magic Poof.prefab"),
            ("cartoon_explosion", Cfxr + "Explosions/CFXR2 WW Explosion.prefab"),
            ("cartoon_smoke", Cfxr + "Explosions/CFXR Explosion Smoke 2 Solo (HDR).prefab"),
            ("sparks", Hovl + "Sparks/Sparks explode yellow.prefab"),
            ("dust_ground", Hovl + "Smoke effects/Dust ground.prefab"),
            ("magic_explosion", Hovl + "AoE effects/Red energy explosion.prefab"),
            ("magic_dust", Hovl + "Smoke effects/Dust puff.prefab"),
            ("magic_splash", Hovl + "Hits and explosions/Snow hit.prefab"),
            ("magic_hit", Hovl + "Hits and explosions/Green hit.prefab"),
            ("magic_electro", Hovl + "Hits and explosions/Electro hit.prefab"),
            ("magic_frost", Hovl + "Hits and explosions/Snow hit.prefab"),
            ("magic_fire_hit", Cfxr + "Fire/CFXR3 Hit Fire B (Air).prefab"),
            ("magic_holy", Hovl + "Hits and explosions/Holy hit.prefab"),
            ("magic_star", Hovl + "Hits and explosions/Star hit.prefab"),
            ("magic_heal_circle", Hovl + "Magic circles/Healing circle.prefab"),
            ("magic_fire_circle", Hovl + "Magic circles/Magic circle 2.prefab"),
            ("magic_red_circle", Hovl + "Magic circles/Magic circle 2.prefab"),
            ("magic_frost_circle", Hovl + "Magic circles/Freeze circle.prefab"),
            ("magic_circle", Hovl + "Magic circles/Magic circle.prefab"),
            ("magic_shield", Hovl + "Magic shields/Magic shield blue.prefab"),
            ("magic_shield_gold", Hovl + "Magic shields/Magic shield yellow.prefab"),
        };

        static void Effects()
        {
            HovlToUrp();
            int made = 0;
            Directory.CreateDirectory(ModelsOut + "fx");
            foreach (var (name, srcPath) in FxSources)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/" + srcPath);
                if (src == null)
                    continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                inst.name = name;
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true))
                    UnityEngine.Object.DestroyImmediate(mb);
                foreach (var l in inst.GetComponentsInChildren<Light>(true))
                    UnityEngine.Object.DestroyImmediate(l);
                foreach (var a in inst.GetComponentsInChildren<AudioSource>(true))
                    UnityEngine.Object.DestroyImmediate(a);
                foreach (var ps in inst.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    main.playOnAwake = true;
                    main.stopAction = ParticleSystemStopAction.None;
                    var col = ps.collision;
                    col.enabled = false;   // (no particle physics against the game's colliders)
                }
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(inst, ModelsOut + "fx/" + name + ".prefab");
                UnityEngine.Object.DestroyImmediate(inst);
                made++;
            }
            Debug.Log("ThirdPartySetup: effects made: " + made + " of " + FxSources.Length);
        }

        /// <summary>Hovl's materials use the built-in pipeline's particle shaders (Particles/Standard Unlit, alpha-blended
        /// with HDR colours): URP Particles/Unlit in place, texture, colour and blend kept.</summary>
        static void HovlToUrp()
        {
            if (!AssetDatabase.IsValidFolder(Root + "/HovlMagic"))
                return;
            var pu = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Root + "/HovlMagic" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m == null || m.shader == pu || m.shader == lit)
                    continue;
                string old = m.shader != null ? m.shader.name : "";
                if (old == "Standard" || old.Contains("InternalErrorShader") && !m.HasProperty("_ColorMode"))
                {
                    ToUrp(m, lit);
                    continue;
                }
                var tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                var st = m.HasProperty("_MainTex") ? new Vector4(m.mainTextureScale.x, m.mainTextureScale.y, m.mainTextureOffset.x, m.mainTextureOffset.y) : new Vector4(1, 1, 0, 0);
                var col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                float dst = m.HasProperty("_DstBlend") ? m.GetFloat("_DstBlend") : 10f;
                float src = m.HasProperty("_SrcBlend") ? m.GetFloat("_SrcBlend") : 5f;
                var em = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                m.shader = pu;
                m.shaderKeywords = new string[0];
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", new Vector2(st.x, st.y));
                m.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w));
                m.SetColor("_BaseColor", col);
                bool opaque = dst == 0f && src == 1f;
                m.SetFloat("_Surface", opaque ? 0f : 1f);
                m.SetFloat("_Blend", dst == 1f ? 2f : 0f);   // (One: additive; else alpha)
                m.SetFloat("_ColorMode", 0f);
                m.SetColor("_EmissionColor", em);
                BaseShaderGUI.SetMaterialKeywords(m, null, ParticleGUI.SetMaterialKeywords);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Paintball: the paint decal

        static void Decals()
        {
            const string dir = Root + "/SurfaceDecals/Textures/";
            var albedo = dir + "T_Decal_PaintSplatter_Albedo.png";
            if (!File.Exists(albedo))
            {
                Debug.Log("ThirdPartySetup: no surface decals; Paintball keeps its flat discs");
                return;
            }
            // whitened (the colour is the team's, set by the game): keep the shading (its own brightness) and the alpha
            Directory.CreateDirectory(GenDir);
            var white = GenDir + "paint_splat_white.png";
            if (!File.Exists(white))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.LoadImage(File.ReadAllBytes(albedo));
                var px = t.GetPixels32();
                byte max = 1;
                foreach (var p in px)
                    if (p.a > 8)
                        max = Math.Max(max, Math.Max(p.r, Math.Max(p.g, p.b)));
                for (int i = 0; i < px.Length; i++)
                {
                    var p = px[i];
                    float v = Math.Max(p.r, Math.Max(p.g, p.b)) / (float)max;
                    byte w = (byte)Mathf.Clamp(Mathf.RoundToInt((0.55f + 0.45f * v) * 255f), 0, 255);
                    px[i] = new Color32(w, w, w, p.a);
                }
                t.SetPixels32(px);
                File.WriteAllBytes(white, t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(white, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(white) is TextureImporter wi)
                {
                    wi.alphaIsTransparency = true;
                    wi.wrapMode = TextureWrapMode.Clamp;
                    wi.SaveAndReimport();
                }
            }
            var normal = dir + "T_Decal_PaintSplatter_Normal.png";
            if (AssetImporter.GetAtPath(normal) is TextureImporter ni && ni.textureType != TextureImporterType.NormalMap)
            {
                ni.textureType = TextureImporterType.NormalMap;
                ni.SaveAndReimport();
            }
            var m = LitMat("paint_splat", Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(white), AssetDatabase.LoadAssetAtPath<Texture2D>(normal), 0f, 0.75f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_ReceiveShadows", 1f);
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
            EditorUtility.SetDirty(m);
            var root = new GameObject("paint_splat");
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "decal";
            q.transform.SetParent(root.transform, false);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // (the quad's face to +Y: a decal lying on the floor)
            var qr = q.GetComponent<MeshRenderer>();
            qr.sharedMaterial = m;
            qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Directory.CreateDirectory(ModelsOut + "decal");
            PrefabUtility.SaveAsPrefabAsset(root, ModelsOut + "decal/paint_splat.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("ThirdPartySetup: decal/paint_splat made");
        }

        /// <summary>Import pass 2, in order.</summary>
        static void Pass2()
        {
            Zombies();
            Mech();
            Effects();
            Decals();
        }
    }
}
