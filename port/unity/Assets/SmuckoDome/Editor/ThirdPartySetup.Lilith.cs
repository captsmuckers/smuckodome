using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// The casino's bartender: "Vampire Girl" by triangle (Fab), imported to Assets/triangle_3 and moved to
    /// Assets/ThirdParty/triangle_3 by <see cref="ThirdPartySetup.Adopt"/>. The pack is HDRP-only (shader graphs, a
    /// scene, a volume profile): those go, and her materials become URP Lit in place (same GUIDs, so the FBX's own
    /// material remap keeps working), reproducing the HDRP look as closely as Lit allows: base colour times the pack's
    /// 0.906 tint, normal, AO, glossiness as smoothness (packed with metallic into a MetallicGloss map), alpha-clipped
    /// lace, alpha-blended lashes, and the hair cards (alpha from T_Hair_Alpha; Root darkens the roots and Depth is the
    /// cards' occlusion, both baked) drawn twice: clipped and double-sided, then a soft blended edge pass on top. Every
    /// texture keeps its full resolution. Writes <c>Resources/Models/lilith/base.prefab</c> (the dressed
    /// Vampire_Girl only; the Underwear / Nightwear / AllPartsTogether variants are removed).
    /// </summary>
    public static partial class ThirdPartySetup
    {
        const string LilithOut = Root + "/Resources/Models/lilith/base.prefab";

        static void Lilith()
        {
            string? dir = null;
            foreach (var g in AssetDatabase.FindAssets("Vampire_Girl t:Model", new[] { Root }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == "Vampire_Girl")
                    dir = Path.GetDirectoryName(Path.GetDirectoryName(p))!.Replace('\\', '/');
            }
            if (dir == null)
            {
                Debug.Log("ThirdPartySetup: no Vampire Girl installed; the bartender stays Earl's stand-in");
                return;
            }
            // HDRP-only and unused pieces
            foreach (var junk in new[] { "/Scenes", "/Shaders", "/Prefabs", "/Meshes/Vampire_Girl_AllPartsTogether.fbx", "/Meshes/Vampire_Girl_Nightwear.fbx",
                         "/Meshes/Vampire_Girl_Underwear.fbx", "/Materials/M_VG_Nightwear.mat", "/Materials/M_VG_Underwear.mat" })
                if (AssetDatabase.DeleteAsset(dir + junk))
                    Debug.Log("ThirdPartySetup: removed " + dir + junk);
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { dir + "/Textures" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var n = Path.GetFileName(p);
                if (n.StartsWith("T_Nightwear_") || n.StartsWith("T_Underwear_"))
                    AssetDatabase.DeleteAsset(p);
            }
            string tex = dir + "/Textures/", mats = dir + "/Materials/", baked = dir + "/Baked/";
            Directory.CreateDirectory(baked);
            Importers(tex);

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var tint = new Color(0.9063317f, 0.9063317f, 0.9063317f, 1f);   // (every HDRP material's _BaseColor)
            foreach (var part in new[] { "Body", "Head", "Eyes", "Mouth", "Corset", "Pants", "Shoes", "Lace", "ArmsLace" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(mats + "M_VG_" + part + ".mat");
                if (m == null)
                {
                    Debug.LogWarning("ThirdPartySetup: no M_VG_" + part);
                    continue;
                }
                string bc = Find(tex, "T_" + part + "_BaseColor");
                var mg = PackMetalGloss(tex, baked, part);
                var bt = part == "Eyes" ? PackEyes(tex, baked) : Tex(bc);
                Lit(m, lit, bt, tint, Tex(Find(tex, "T_" + part + "_NormalOpenGL")), Tex(Find(tex, "T_" + part + "_AmbientOcclusion")), mg);
                if (part == "Lace")
                    Clip(m, 0.5f, false);   // (HDRP: alpha cutoff 0.5, single-sided)
                Keywords(m);
            }
            // lashes: HDRP "Alpha" graph, transparent, double-sided, base colour 0.906 times the texture
            var lashes = AssetDatabase.LoadAssetAtPath<Material>(mats + "M_VG_Lashes.mat");
            if (lashes != null)
            {
                Lit(lashes, lit, Tex(Find(tex, "T_Lashes_BaseColor")), tint, null, null, null);
                lashes.SetFloat("_Smoothness", 0.3f);
                Blend(lashes);
                Keywords(lashes);
            }
            // hair: HDRP Hair (Kajiya-Kay), transparent with an alpha test and depth pre/post passes, double-sided,
            // base 0.0755 (near-black) times the diffuse, smoothness 0.30-0.32 (Kajiya's lobes read glossier than Lit's)
            var hair = AssetDatabase.LoadAssetAtPath<Material>(mats + "M_VG_Hair.mat");
            Material? soft = null;
            if (hair != null)
            {
                var hb = PackHairBase(tex, baked);
                var hcol = new Color(0.0754717f, 0.0754717f, 0.0754717f, 1f);
                Lit(hair, lit, hb, hcol, Tex(Find(tex, "T_Hair_NormalOpenGL")), Tex(Find(tex, "T_Hair_Depth")), null);
                hair.SetFloat("_Smoothness", 0.42f);
                hair.SetFloat("_OcclusionStrength", 0.6f);
                hair.SetColor("_SpecColor", Color.white);
                Clip(hair, 0.5f, true);
                Keywords(hair);
                // the soft edge pass: the same cards blended over the clipped ones (no depth write), so the strand
                // tips fade instead of ending in hard steps
                string sp = baked + "M_VG_HairSoft.mat";
                soft = AssetDatabase.LoadAssetAtPath<Material>(sp);
                if (soft == null)
                {
                    soft = new Material(lit);
                    AssetDatabase.CreateAsset(soft, sp);
                }
                soft.shader = lit;
                soft.shaderKeywords = new string[0];
                soft.CopyPropertiesFromMaterial(hair);
                Blend(soft);
                soft.SetFloat("_Cull", 0f);
                soft.doubleSidedGI = true;
                Keywords(soft);
                soft.renderQueue = 3001;
                EditorUtility.SetDirty(soft);
            }
            AssetDatabase.SaveAssets();

            // the model: the FBX is a Humanoid (Epic UE5 skeleton), blend shapes on
            string fbx = dir + "/Meshes/Vampire_Girl.fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            bool re = false;
            if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; re = true; }
            if (!mi.importBlendShapes) { mi.importBlendShapes = true; re = true; }
            if (mi.importAnimation) { mi.importAnimation = false; re = true; }
            if (re)
                mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
            Debug.Log("ThirdPartySetup: lilith avatar " + (avatar == null ? "MISSING" : "human " + avatar.isHuman + " valid " + avatar.isValid));
            if (avatar != null)
            {
                var hd = avatar.humanDescription;
                Debug.Log("ThirdPartySetup: lilith human bones (" + hd.human.Length + "): " + string.Join(", ", hd.human.Select(h => h.humanName + "=" + h.boneName)));
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var sm = r is SkinnedMeshRenderer smr ? smr.sharedMesh : null;
                Debug.Log("ThirdPartySetup: lilith renderer " + r.name + " mats [" + string.Join(", ", r.sharedMaterials.Select(x => x == null ? "null" : x.name + "/" + x.shader.name))
                          + "] submeshes " + (sm != null ? sm.subMeshCount : -1) + " verts " + (sm != null ? sm.vertexCount : -1) + " blendshapes " + (sm != null ? sm.blendShapeCount : 0));
                if (sm != null && sm.blendShapeCount > 0)
                    Debug.Log("ThirdPartySetup: lilith blendshapes on " + r.name + ": " + string.Join(", ", Enumerable.Range(0, sm.blendShapeCount).Select(i => sm.GetBlendShapeName(i))));
                if (r is SkinnedMeshRenderer s2)
                {
                    s2.updateWhenOffscreen = false;
                    s2.skinnedMotionVectors = false;
                }
                // the hair's soft pass: a second material on a hair-only renderer (an extra material draws the last
                // submesh again)
                if (soft != null && hair != null)
                {
                    var ms = r.sharedMaterials;
                    if (ms.Length > 0 && ms[ms.Length - 1] == hair)
                        r.sharedMaterials = ms.Concat(new[] { soft }).ToArray();
                }
            }
            var b = new Bounds();
            bool first = true;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            Debug.Log("ThirdPartySetup: lilith bounds " + b.center + " size " + b.size);
            Directory.CreateDirectory(Path.GetDirectoryName(LilithOut)!);
            PrefabUtility.SaveAsPrefabAsset(inst, LilithOut);
            Object.DestroyImmediate(inst);
            Debug.Log("ThirdPartySetup: lilith " + fbx + " -> " + LilithOut);
        }

        static string Find(string dir, string stem)
        {
            foreach (var ext in new[] { ".png", ".PNG" })
                if (File.Exists(dir + stem + ext))
                    return dir + stem + ext;
            return "";
        }

        static Texture2D? Tex(string path) => path == "" ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        /// <summary>Full resolution everywhere (the import default caps at 2048), normal maps as normal maps, masks linear.</summary>
        static void Importers(string dir)
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                var n = Path.GetFileNameWithoutExtension(p);
                bool normal = n.EndsWith("_NormalOpenGL"), color = n.EndsWith("_BaseColor") || n.EndsWith("_Diffuse");
                bool ch = ti.maxTextureSize != 4096;
                ti.maxTextureSize = 4096;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ch = true; }
                if (!normal && !color && ti.sRGBTexture) { ti.sRGBTexture = false; ch = true; }
                if (n == "T_Lashes_BaseColor" || n == "T_Lace_BaseColor")
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; ch = true; }
                if (ch)
                    ti.SaveAndReimport();
            }
        }

        static Texture2D Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        static Texture2D? Save(Texture2D t, string path, bool srgb, bool alpha)
        {
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.maxTextureSize = 4096;
            ti.sRGBTexture = srgb;
            ti.alphaIsTransparency = alpha;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>URP Lit's metallic workflow map: R = the pack's metallic (0 without one), A = its glossiness.</summary>
        static Texture2D? PackMetalGloss(string tex, string outDir, string part)
        {
            string gp = Find(tex, "T_" + part + "_Glossiness"), mp = Find(tex, "T_" + part + "_Metallic");
            if (gp == "")
                return null;
            string o = outDir + "T_" + part + "_MetalGloss.png";
            if (File.Exists(o))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(o);
            var gl = Load(gp);
            var g = gl.GetPixels32();
            Color32[]? m = null;
            if (mp != "")
            {
                var mt = Load(mp);
                if (mt.width == gl.width)
                    m = mt.GetPixels32();
                Object.DestroyImmediate(mt);
            }
            for (int i = 0; i < g.Length; i++)
                g[i] = new Color32(m != null ? m[i].r : (byte)0, 0, 0, g[i].r);
            gl.SetPixels32(g);
            return Save(gl, o, false, false);
        }

        /// <summary>The hair's base: T_Hair_Diffuse, darker towards the roots (T_Hair_Root), alpha = T_Hair_Alpha's alpha.</summary>
        static Texture2D? PackHairBase(string tex, string outDir)
        {
            string o = outDir + "T_Hair_BaseAlpha.png";
            if (File.Exists(o))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(o);
            var d = Load(Find(tex, "T_Hair_Diffuse"));
            var a = Load(Find(tex, "T_Hair_Alpha"));
            string rp = Find(tex, "T_Hair_Root");
            var rt = rp != "" ? Load(rp) : null;
            var dp = d.GetPixels32();
            var ap = a.GetPixels32();
            var rr = rt != null && rt.width == d.width ? rt.GetPixels32() : null;
            for (int i = 0; i < dp.Length; i++)
            {
                float k = rr != null ? 0.6f + 0.4f * (rr[i].r / 255f) : 1f;
                dp[i] = new Color32((byte)(dp[i].r * k), (byte)(dp[i].g * k), (byte)(dp[i].b * k), ap[i].a);
            }
            d.SetPixels32(dp);
            Object.DestroyImmediate(a);
            if (rt != null)
                Object.DestroyImmediate(rt);
            return Save(d, o, true, true);
        }

        /// <summary>The seller's renders have violet eyes; the pack's iris is grey and tinted through its ID map (red =
        /// the iris) by the HDRP graph. Baked: the iris's brightness times <see cref="Iris"/>.</summary>
        static readonly Color Iris = new Color(0.62f, 0.4f, 0.95f);

        static Texture2D? PackEyes(string tex, string outDir)
        {
            string o = outDir + "T_Eyes_Violet.png";
            if (File.Exists(o))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(o);
            var b = Load(Find(tex, "T_Eyes_BaseColor"));
            var id = Load(Find(tex, "T_Eyes_ID"));
            var bp = b.GetPixels32();
            var ip = id.width == b.width ? id.GetPixels32() : null;
            if (ip != null)
                for (int i = 0; i < bp.Length; i++)
                {
                    float k = ip[i].r / 255f;
                    if (k <= 0.001f)
                        continue;
                    float l = Mathf.Clamp01((bp[i].r * 0.3f + bp[i].g * 0.59f + bp[i].b * 0.11f) / 255f * 1.3f);
                    var c = Color.Lerp(new Color(bp[i].r / 255f, bp[i].g / 255f, bp[i].b / 255f), new Color(l * Iris.r, l * Iris.g, l * Iris.b), k);
                    bp[i] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), 255);
                }
            b.SetPixels32(bp);
            Object.DestroyImmediate(id);
            return Save(b, o, true, false);
        }

        static void Lit(Material m, Shader lit, Texture2D? baseMap, Color tint, Texture2D? normal, Texture2D? ao, Texture2D? metalGloss)
        {
            m.shader = lit;
            m.shaderKeywords = new string[0];
            m.SetFloat("_WorkflowMode", 1f);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_AlphaToMask", 0f);
            m.SetFloat("_Cull", 2f);
            m.SetTexture("_BaseMap", baseMap);
            m.SetTexture("_MainTex", baseMap);
            m.SetColor("_BaseColor", tint);
            m.SetColor("_Color", tint);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            m.SetTexture("_OcclusionMap", ao);
            m.SetFloat("_OcclusionStrength", 1f);
            m.SetTexture("_MetallicGlossMap", metalGloss);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 1f);   // (with a gloss map, Lit multiplies its alpha by this)
            m.SetFloat("_GlossMapScale", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetFloat("_EnvironmentReflections", 1f);
            m.SetFloat("_SpecularHighlights", 1f);
            m.SetTexture("_EmissionMap", null);
            m.SetColor("_EmissionColor", Color.black);
            m.renderQueue = -1;
        }

        static void Clip(Material m, float cutoff, bool twoSided)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", cutoff);
            m.SetFloat("_Cull", twoSided ? 0f : 2f);
            m.doubleSidedGI = twoSided;
        }

        static void Blend(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);   // (alpha)
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 0f);   // (else faint edges keep full specular and glow)
        }

        static void Keywords(Material m)
        {
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(m);
        }
    }
}
