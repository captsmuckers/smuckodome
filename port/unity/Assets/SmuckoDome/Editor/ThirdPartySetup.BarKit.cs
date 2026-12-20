using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// "Bar Pub Tavern Kit" by Brick Project Studio (Asset Store; Built-in pipeline): imported to Assets/Brick Project
    /// Studio, moved to Assets/ThirdParty by <see cref="ThirdPartySetup.Adopt"/>. Its demo scenes and first-person scripts
    /// go; its Standard / Standard (Specular) / legacy materials become URP Lit in place (same textures and values:
    /// the kit's own look). Then one prefab per piece the casino's bar asks for, <c>Resources/Models/bar/&lt;name&gt;.prefab</c>
    /// (see <see cref="BarPieces"/>), each the kit's prefab as it is. Without the kit nothing is made and EARL'S stays the
    /// code-made bar (App/Casino/CasinoRoom.Decor.cs).
    /// </summary>
    public static partial class ThirdPartySetup
    {
        const string BarKitDir = Root + "/Brick Project Studio";
        const string BarOut = Root + "/Resources/Models/bar/";
        const string EmissionLabel = "sd-emission-scaled";
        const float EmissionScale = 0.25f;

        /// <summary>Model name (Resources/Models/bar/...) -> the kit prefab (path under Brick Project Studio/).</summary>
        public static readonly (string name, string src)[] BarPieces =
        {
            ("counter", "Bar Pub Tavern Kit/_Prefabs/Furniture/Tables/Bar/01/Bar Base_WBG_01_01.prefab"),
            ("counter_door", "Bar Pub Tavern Kit/_Prefabs/Furniture/Tables/Bar/01/Bar Base Door_WBG_01_01.prefab"),
            ("counter_end", "Bar Pub Tavern Kit/_Prefabs/Furniture/Tables/Bar/01/Bar Base_WBG_01_03.prefab"),
            ("stool", "Bar Pub Tavern Kit/_Prefabs/Furniture/Seating/Stool_WBG_01_01.prefab"),
            ("back_shelf", "Bar Pub Tavern Kit/_Prefabs/Furniture/Cabinet/01/CabinetShelf_Tall_WBG_01_01_Setup.prefab"),
            ("back_cabinet", "Bar Pub Tavern Kit/_Prefabs/Furniture/Cabinet/01/CabinetShelf_WBG_01_01_Setup.prefab"),
            ("liquor_shelf", "Bar Pub Tavern Kit/_Prefabs/Props/Bottles/Liquor Bottle_Setup_01.prefab"),
            ("liquor_shelf2", "Bar Pub Tavern Kit/_Prefabs/Props/Bottles/Liquor Bottle_Setup_02.prefab"),
            ("wine_shelf", "Bar Pub Tavern Kit/_Prefabs/Props/Bottles/Wine Bottle_Setup_01.prefab"),
            ("taps", "Bar Pub Tavern Kit/_Prefabs/Props/Tap/TapWithBase_01.prefab"),
            ("glass_rack", "Bar Pub Tavern Kit/_Prefabs/Furniture/Display/DisplayGlasses_01_Setup.prefab"),
            ("glassware", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Glassware_Setup_01.prefab"),
            ("glassware2", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Glassware_Setup_02.prefab"),
            ("register", "Bar Pub Tavern Kit/_Prefabs/Props/Electronics/Register Setup.prefab"),
            ("sink", "Bar Pub Tavern Kit/_Prefabs/Furniture/Equipment/Cabinet Sink_WBG_01_01.prefab"),
            ("fridge", "Bar Pub Tavern Kit/_Prefabs/Furniture/Equipment/Fridge_WBG_01.prefab"),
            ("pendant", "Bar Pub Tavern Kit/_Prefabs/Furniture/Lamps/CeilingLamp_01_01.prefab"),
            ("pendant_long", "Bar Pub Tavern Kit/_Prefabs/Furniture/Lamps/CeilingLampLong_01_01.prefab"),
            ("wall_lamp", "Bar Pub Tavern Kit/_Prefabs/Furniture/Lamps/Lamp_Wall_WBG_01_01.prefab"),
            ("chalkboard", "Bar Pub Tavern Kit/_Prefabs/Props/Signs/Misc/Chalk Board_01_01.prefab"),
            ("menu", "Bar Pub Tavern Kit/_Prefabs/Props/Menu/Menu_01_03_StandingR.prefab"),
            ("sign1", "Bar Pub Tavern Kit/_Prefabs/Props/Signs/Bar Signs/SignBar_01.prefab"),
            ("sign2", "Bar Pub Tavern Kit/_Prefabs/Props/Signs/Bar Signs/SignBar_02.prefab"),
            ("sign3", "Bar Pub Tavern Kit/_Prefabs/Props/Signs/Bar Signs/SignBar_03.prefab"),
            ("neon", "Bar Pub Tavern Kit/_Prefabs/WBG Build Kit/Exteriors/Neon Signs/Wall Sign Neon Sign Base_01_01.prefab"),
            // held / served props
            ("candle", "Bar Pub Tavern Kit/_Prefabs/Furniture/Lamps/Candel Tabel_01.prefab"),
            ("decanter", "Bar Pub Tavern Kit/_Prefabs/Props/Bottles/Decanter/Wine Decanter.prefab"),
            ("bottle", "Bar Pub Tavern Kit/_Prefabs/Props/Bottles/Liquor Bottles/Liquor Bottle_01.prefab"),
            ("beer_bottle", "Bar Pub Tavern Kit/_Prefabs/Props/Bottles/Beer Bottles/Beer_Bottle_01_01.prefab"),
            ("glass", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Beer Glasses/Beer Glass Basic.prefab"),
            ("beer", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Beer Glasses/Beer Glass Filled_BeerLight.prefab"),
            ("beer_dark", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Beer Glasses/Beer Glass Filled_BeerDark.prefab"),
            ("mug", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Beer Glasses/Beer Mug_LightBeer.prefab"),
            ("whisky", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Fancy Mixed Drink Glasses/Whisky Glass.prefab"),
            ("shot", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Fancy Mixed Drink Glasses/Shot Glass_DarkLiquor.prefab"),
            ("cocktail", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Fancy Mixed Drink Glasses/Cocktail Glass_RedDrink.prefab"),
            ("flute", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Wine Champ Glasses/Flute Glass_01_WhiteWine.prefab"),
            ("wine", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Wine Champ Glasses/Wine Glass_RedWine.prefab"),
            // (2026-12-20: coffee's cup; the kit has no mug for it. No rag, towel or shaker anywhere in the kit)
            ("cup", "Bar Pub Tavern Kit/_Prefabs/Props/Glassware/Fancy Mixed Drink Glasses/cup curved glass.prefab"),
        };

        static void BarKit()
        {
            if (!AssetDatabase.IsValidFolder(BarKitDir))
            {
                Debug.Log("ThirdPartySetup: no Bar Pub Tavern Kit; EARL'S stays the code-made bar");
                return;
            }
            foreach (var junk in new[] { "/Bar Pub Tavern Kit/Scenes", "/_BPS Basic Assets/Common/Scripts and Animations/First Person Player" })
                if (AssetDatabase.DeleteAsset(BarKitDir + junk))
                    Debug.Log("ThirdPartySetup: removed " + BarKitDir + junk);
            int n = 0;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { BarKitDir }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m != null && m.shader != lit && ToUrp(m, lit))
                    n++;
            }
            Debug.Log("ThirdPartySetup: bar kit materials converted to URP Lit: " + n);
            // the drinks' liquids are metallic in the kit (a Built-in trick for a glassy sheen): under URP's lights and bloom
            // they glow white like lamps; plain glossy liquid instead (their colour textures kept)
            foreach (var g in AssetDatabase.FindAssets("Liquid_ t:Material", new[] { BarKitDir }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m == null || m.GetFloat("_Metallic") < 0.01f)
                    continue;
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", 0.8f);
                EditorUtility.SetDirty(m);
            }
            // the flames (candles, torches) were legacy particle shaders: URP's particle shader, additive or blended
            var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { BarKitDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || particles == null || !path.Contains("/Materials/Fire/"))
                    continue;
                var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                bool add = !m.name.Contains("Alpha");
                m.shader = particles;
                m.shaderKeywords = new string[0];
                m.SetTexture("_BaseMap", tex);
                m.SetColor("_BaseColor", add ? new Color(1f, 0.7f, 0.4f, 0.22f) : new Color(1f, 0.8f, 0.55f, 0.5f));   // (soft: the casino blooms hard)
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", add ? 2f : 0f);   // (additive / alpha)
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", 0f);
                ParticleGUI.SetMaterialKeywords(m);
                BaseShaderGUI.SetMaterialKeywords(m);
                EditorUtility.SetDirty(m);
                Debug.Log("ThirdPartySetup: bar kit flame -> URP particles " + (add ? "additive" : "blended") + ": " + m.name);
            }
            // emission: the kit was made for the Built-in pipeline without HDR bloom; under the casino's strong bloom its lamp
            // shades and candle flames flare into white blobs. Once per material (an asset label marks it): a quarter
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { BarKitDir }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m == null || !m.IsKeywordEnabled("_EMISSION") || AssetDatabase.GetLabels(m).Contains(EmissionLabel))
                    continue;
                m.SetColor("_EmissionColor", m.GetColor("_EmissionColor") * EmissionScale);
                AssetDatabase.SetLabels(m, AssetDatabase.GetLabels(m).Concat(new[] { EmissionLabel }).ToArray());
                EditorUtility.SetDirty(m);
                Debug.Log("ThirdPartySetup: bar kit emission x" + EmissionScale + ": " + m.name);
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(BarOut);
            foreach (var (name, src) in BarPieces)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BarKitDir + "/" + src);
                if (prefab == null)
                {
                    Debug.LogWarning("ThirdPartySetup: no kit piece " + src);
                    continue;
                }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                // (the kit's scripts: doors and drawers that open on a click, with the old input; not wanted here)
                foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true))
                    Object.DestroyImmediate(mb);
                // flames shrink with the piece (the game scales pieces to fit; particles keep their own size otherwise)
                foreach (var ps in inst.GetComponentsInChildren<ParticleSystem>(true))
                {
                    // (the flames' big soft glow sprite turns into a white ball under the casino's bloom: the flame stays)
                    var pr = ps.GetComponent<ParticleSystemRenderer>();
                    if (pr != null && pr.sharedMaterial != null && pr.sharedMaterial.name.Contains("Glow"))
                    {
                        Object.DestroyImmediate(ps.gameObject);
                        continue;
                    }
                    var main = ps.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
                var b = Bounds(inst);
                if (name.StartsWith("back_", System.StringComparison.Ordinal))
                    Slots(inst, b);
                // visual only: the casino's own boxes collide (gameplay never depends on a pack)
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);
                foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true))
                    Object.DestroyImmediate(rb);
                PrefabUtility.SaveAsPrefabAsset(inst, BarOut + name + ".prefab");
                Object.DestroyImmediate(inst);
                Debug.Log("ThirdPartySetup: bar/" + name + " size " + b.size.ToString("0.00") + " center " + b.center.ToString("0.00"));
            }
        }

        /// <summary>The shelves of a back-bar piece, found by casting down through it (temporary mesh colliders) at its middle:
        /// an empty child "slot_k" on each shelf surface (bottom up), where the bar puts its rows of bottles.</summary>
        static void Slots(GameObject inst, Bounds b)
        {
            var tmp = new System.Collections.Generic.List<MeshCollider>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    tmp.Add(mc);
                }
            Physics.SyncTransforms();
            var ys = new List<float>();
            var hitsAt = new Dictionary<int, int>();
            foreach (float fx in new[] { -0.3f, -0.15f, 0f, 0.15f, 0.3f })
                foreach (float fz in new[] { -0.25f, 0f, 0.25f })
                {
                    var o = new Vector3(b.center.x + b.size.x * fx, b.max.y + 0.5f, b.center.z + b.size.z * fz);
                    foreach (var h in Physics.RaycastAll(o, Vector3.down, b.size.y + 1f))
                        if (h.normal.y > 0.7f && h.point.y > b.min.y + 0.2f && h.point.y < b.max.y - 0.15f)
                        {
                            int key = Mathf.RoundToInt(h.point.y * 10f);
                            hitsAt[key] = hitsAt.TryGetValue(key, out var c) ? c + 1 : 1;
                        }
                }
            // a shelf is a height many of the rays stop at
            foreach (var kv in hitsAt.OrderBy(kv => kv.Key))
                if (kv.Value >= 4 && !ys.Any(y => Mathf.Abs(y - kv.Key / 10f) < 0.2f))
                    ys.Add(kv.Key / 10f);
            foreach (var mc in tmp)
                Object.DestroyImmediate(mc);
            ys.Sort();
            for (int i = 0; i < ys.Count; i++)
            {
                var t = new GameObject("slot_" + i).transform;
                t.SetParent(inst.transform, false);
                t.position = new Vector3(b.center.x, ys[i], b.center.z);
            }
            Debug.Log("ThirdPartySetup: " + inst.name + " shelves at " + string.Join(", ", ys.Select(y => y.ToString("0.00"))));
        }

        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0)
                return new Bounds();
            var b = rs[0].bounds;
            foreach (var r in rs)
                b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Standard (46), Standard (Specular setup) (45) and the legacy shaders -> URP Lit, values kept.</summary>
        static bool ToUrp(Material m, Shader lit)
        {
            string old = m.shader != null ? m.shader.name : "";
            bool spec = old.Contains("Specular");
            Texture? T(string p) => m.HasProperty(p) ? m.GetTexture(p) : null;
            float F(string p, float d) => m.HasProperty(p) ? m.GetFloat(p) : d;
            Color C(string p, Color d) => m.HasProperty(p) ? m.GetColor(p) : d;
            var main = T("_MainTex");
            var mainSt = m.HasProperty("_MainTex") ? new Vector4(m.mainTextureScale.x, m.mainTextureScale.y, m.mainTextureOffset.x, m.mainTextureOffset.y) : new Vector4(1, 1, 0, 0);
            var col = C("_Color", Color.white);
            var bump = T("_BumpMap");
            float bumpS = F("_BumpScale", 1f);
            var mg = T("_MetallicGlossMap");
            var sg = T("_SpecGlossMap");
            var specCol = C("_SpecColor", new Color(0.2f, 0.2f, 0.2f));
            float metal = F("_Metallic", 0f), gloss = F("_Glossiness", 0.5f), glossScale = F("_GlossMapScale", 1f), chan = F("_SmoothnessTextureChannel", 0f);
            var occ = T("_OcclusionMap");
            float occS = F("_OcclusionStrength", 1f);
            var em = T("_EmissionMap");
            var emCol = C("_EmissionColor", Color.black);
            float mode = F("_Mode", 0f), cutoff = F("_Cutoff", 0.5f);
            bool legacyTransparent = old.Contains("Transparent");
            m.shader = lit;
            m.shaderKeywords = new string[0];
            m.SetFloat("_WorkflowMode", spec ? 0f : 1f);
            m.SetTexture("_BaseMap", main);
            m.SetTextureScale("_BaseMap", new Vector2(mainSt.x, mainSt.y));
            m.SetTextureOffset("_BaseMap", new Vector2(mainSt.z, mainSt.w));
            m.SetColor("_BaseColor", col);
            m.SetTexture("_BumpMap", bump);
            m.SetFloat("_BumpScale", bumpS);
            m.SetTexture("_MetallicGlossMap", mg);
            m.SetTexture("_SpecGlossMap", sg);
            m.SetColor("_SpecColor", specCol);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", (mg != null || sg != null) ? glossScale : gloss);
            m.SetFloat("_SmoothnessTextureChannel", chan);
            m.SetTexture("_OcclusionMap", occ);
            m.SetFloat("_OcclusionStrength", occS);
            m.SetTexture("_EmissionMap", em);
            m.SetColor("_EmissionColor", emCol);
            bool emits = emCol.maxColorComponent > 0.01f;
            m.globalIlluminationFlags = emits ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.SetFloat("_Cull", 2f);
            m.SetFloat("_AlphaClip", mode == 1f ? 1f : 0f);
            m.SetFloat("_Cutoff", cutoff);
            bool transparent = mode >= 2f || legacyTransparent;
            m.SetFloat("_Surface", transparent ? 1f : 0f);
            m.SetFloat("_Blend", mode == 3f ? 1f : 0f);   // (Standard "Transparent" = premultiplied, "Fade" = alpha)
            m.SetFloat("_ZWrite", transparent ? 0f : 1f);
            m.renderQueue = -1;
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            if (emits)
                m.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return true;
        }
    }
}
