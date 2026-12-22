using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// LILITH'S lounge (2026-12-20, the owner: "her bar is a gothic vampire lounge... in its own room in the casino"): the
    /// seventh haul's gothic packs, copied in by <see cref="Fetch"/> (<see cref="LoungePackages"/>: only models, materials,
    /// textures, prefabs and the two flame shaders; no scenes, demo scripts, nested pipeline packages or Packages/manifest.json),
    /// their Built-in materials converted to URP Lit in place, then <c>Resources/Models/lounge/*.prefab</c> and the lounge's
    /// surfaces (<c>Resources/Models/surface/lounge_*.mat</c>). App/Casino/CasinoRoom.Lounge.cs dresses THE LOUNGE with them;
    /// without them it draws its own shapes.
    /// </summary>
    public static partial class ThirdPartySetup
    {
        /// <summary>The lounge's packs: (file name, the paths to take, the package folder, its folder under Assets/ThirdParty).</summary>
        static readonly (string pkg, string take, string from, string dest)[] LoungePackages =
        {
            // Elegant Interior Decor (Pegasus Studios): the chandelier, the sconce, candle stand, the painting's frame and its rose
            // (not its portraits, 2026-12-21: they look like photographs of people; ours: Resources/Lounge), the ornate door,
            // the royal table, wine. (Its own folder is called Resources: it lands as ElegantDecor/, out of any Resources path)
            ("Elegant Interior Decor 3D Models Pack.unitypackage", @"^Assets/Pegasus Studios/Elegant Interior Decor 3D Models Pack/Resources/(Materials/|Models/|Prefabs/|Textures/(?!Paintings/(Old Man|Young Man|Young Bride|Family Potrait|Handsome man)))",
                "Assets/Pegasus Studios/Elegant Interior Decor 3D Models Pack/Resources/", "ElegantDecor"),
            // Free Vintage Victorian Wallpaper Pack (Nowe): the wallpapers, the dark floor and baseboard (URP already)
            ("Free Vintage Victorian Wallpaper Pack.unitypackage", @"^Assets/VintageVictorianWallpapersFree/(Materials|Textures)/", "Assets/VintageVictorianWallpapersFree/", "VictorianWallpaper"),
            // Animated Candles & Lanterns (PolyKebap): candles, candelabras, its flame shader (no FaceCamera script, no demo)
            ("Animated Candles Lanterns.unitypackage", @"^Assets/PolyKebap/Candles/(Materials|Meshes|Prefabs|Shaders|Textures)/", "Assets/PolyKebap/Candles/", "PolyKebapCandles"),
            // Candle Flame Shader (Neko Legends): its URP flame shader, the skull candle, the three-arm holders (no demo scene,
            // post-processing profile or skybox)
            ("Candle Flame Shader.unitypackage", @"^Assets/NekoLegends/Shaders/ShaderCandle/(CandleFlame\.shader|MaterialsAndTextures/(?!skybox)|Models/|Prefabs/)",
                "Assets/NekoLegends/Shaders/ShaderCandle/", "NekoCandle"),
            // Old Classical Chair (SimViz): the armchair and the stool (its root folder is Assets/Resources: it lands as
            // OldClassicalChair/, out of any Resources path)
            ("Old Classical Chair.unitypackage", @"^Assets/Resources/(Models|Prefabs|Textures)/", "Assets/Resources/", "OldClassicalChair"),
            // Bedroom Set - Interior (Geniuscrate): only the curtains (the drapes at the doorway)
            ("Bedroom Set - Interior.unitypackage", @"^Assets/GeniusCrate_Games/Bedroom_Set/(Model/Bedroom_Set/Curtain\.fbx|Material/Bedroom_Set/Curtain[A-G]_mat\.mat|Prefab/Bedroom_Set/Curtain[A-G]\.prefab|Texture Maps/Bedroom_Set/Curtain/)",
                "Assets/GeniusCrate_Games/Bedroom_Set/", "BedroomCurtains"),
            // Cheval Mirror (AK Studio Art): the model and its own materials (no nested pipeline packages, probes or demo)
            ("Cheval Mirror.unitypackage", @"^Assets/AK Studio Art/Cheval Mirror/(Models|Prefabs)/", "Assets/AK Studio Art/Cheval Mirror/", "ChevalMirror"),
            // Antique Vanity Desk Set (Pixelwhat): the brown vanity (no studio, scene)
            ("Antique Vanity Desk Set.unitypackage", @"^Assets/VanityDesk/(mat/|models/|textures/|prefVanityDeskBrown\.prefab)", "Assets/VanityDesk/", "VanityDesk"),
        };

        /// <summary>Fetch's copy of the lounge's packs (same rules as <see cref="Packages"/>).</summary>
        static int FetchLounge(string root)
        {
            int n = 0;
            foreach (var (pkg, take, from, dest) in LoungePackages)
            {
                var to = Path.Combine(root, dest);
                if (Directory.Exists(to))
                    continue;
                var src = FindSource(pkg);
                if (src == null)
                {
                    Debug.Log("ThirdPartySetup: no " + pkg + " on this machine (" + StoreCache + ")");
                    continue;
                }
                int k = UnpackPackage(src, new Regex(take), from, to);
                Debug.Log("ThirdPartySetup: " + src + " -> " + to + " (" + k + " files)");
                n++;
            }
            return n;
        }

        const string Eld = "ElegantDecor/Prefabs/";
        const string Pkc = "PolyKebapCandles/Prefabs/";
        const string Nko = "NekoCandle/Prefabs/";

        /// <summary>The lounge's pieces (all face +Z; the code fits them into the space it gives them).</summary>
        static readonly Prop[] LoungeProps =
        {
            new Prop { Name = "lounge/chandelier", Src = new[] { Eld + "Chandelier.prefab" } },
            new Prop { Name = "lounge/sconce", Src = new[] { Eld + "Old Wall Sconce.prefab" }, Yaw = 90f },
            new Prop { Name = "lounge/candle_stand", Src = new[] { Eld + "Candle Stand.prefab" } },
            new Prop { Name = "lounge/pillar_lamp", Src = new[] { Eld + "Pillar Lamp.prefab" } },
            new Prop { Name = "lounge/royal_table", Src = new[] { Eld + "Royal Table.prefab" } },
            new Prop { Name = "lounge/wine_bottle", Src = new[] { Eld + "Wine Bottle.prefab" } },
            new Prop { Name = "lounge/wine_glass", Src = new[] { Eld + "Wine Glass.prefab" } },
            new Prop { Name = "lounge/vase", Src = new[] { Eld + "Vase.prefab" } },
            new Prop { Name = "lounge/door", Src = new[] { Eld + "Door.prefab" } },
            new Prop { Name = "lounge/painting", Src = new[] { Eld + "Painting.prefab" }, Yaw = 90f },
            new Prop { Name = "lounge/painting_rose", Src = new[] { Eld + "Painting.prefab" }, Yaw = 90f, Prep = g => Painting(g, "Painting (Rose)") },
            // PolyKebap: lit candles (their flame is a camera-facing card; its script isn't copied in, so it stands still),
            // candelabras, a candle chandelier
            new Prop { Name = "lounge/candle_red", Src = new[] { Pkc + "Candles_Lit/Candle_Tall_Red.prefab" } },
            new Prop { Name = "lounge/candle_black", Src = new[] { Pkc + "Candles_Lit/Candle_Tall_Black.prefab" } },
            new Prop { Name = "lounge/candle_short", Src = new[] { Pkc + "Candles_Lit/Candle_1_Red.prefab" } },
            new Prop { Name = "lounge/tealight", Src = new[] { Pkc + "Candles_Lit/TeaLight_1.prefab" } },
            new Prop { Name = "lounge/candelabra", Src = new[] { Pkc + "ReadyToGo/Candelabra_Set_2_Silver.prefab" } },
            new Prop { Name = "lounge/candelabra_b", Src = new[] { Pkc + "ReadyToGo/Candelabra_Set_1.prefab" } },
            new Prop { Name = "lounge/candle_set", Src = new[] { Pkc + "ReadyToGo/Candle_Set_3.prefab" } },
            new Prop { Name = "lounge/lantern", Src = new[] { Pkc + "ReadyToGo/Lantern_Set_1.prefab" } },
            // Neko Legends: the skull candle (her counter) and the golden three-arm holder, lit by the pack's URP flame shader
            new Prop { Name = "lounge/skull_candle", Src = new[] { Nko + "skullCandle_withCandleAndFlame_LOD.prefab" } },
            new Prop { Name = "lounge/candelabra3", Src = new[] { Nko + "threeArmCandleHolder_withCandleAndFlame_golden_1_light_LOD.prefab" } },
            // Old Classical Chair (SimViz): the red velvet armchair, the stool (her bar's stools)
            new Prop { Name = "lounge/armchair", Src = new[] { "OldClassicalChair/Prefabs/chair_big_01.prefab" } },
            new Prop { Name = "lounge/stool", Src = new[] { "OldClassicalChair/Prefabs/stool.prefab" } },
            // the drapes (Bedroom Set's curtain, its fabric dyed blood-red velvet), the Cheval mirror, the vanity
            new Prop { Name = "lounge/drape", Src = new[] { "BedroomCurtains/Prefab/Bedroom_Set/CurtainA.prefab" }, Prep = Velvet },
            new Prop { Name = "lounge/cheval", Src = new[] { "ChevalMirror/Prefabs/Cheval Mirror 1.prefab" } },
            new Prop { Name = "lounge/vanity", Src = new[] { "VanityDesk/prefVanityDeskBrown.prefab" } },
        };

        /// <summary>The lounge's packs whose materials were made for the Built-in pipeline (URP Lit in place).</summary>
        static readonly string[] LoungeBuiltInPacks = { "OldClassicalChair", "BedroomCurtains", "ChevalMirror", "VanityDesk", "ElegantDecor", "PolyKebapCandles" };

        /// <summary>The lounge's tiling surfaces: (name, the pack's material under Assets/ThirdParty, tint).</summary>
        static readonly (string name, string mat, Color tint)[] LoungeSurfaces =
        {
            ("lounge_wallpaper", "VictorianWallpaper/Materials/Wallpapers/M_Wallpaper_04_RedGold_URP.mat", new Color(0.62f, 0.5f, 0.52f)),
            ("lounge_wallpaper_dark", "VictorianWallpaper/Materials/Wallpapers/M_Wallpaper_10_DarkGreen_URP.mat", new Color(0.55f, 0.55f, 0.55f)),
            ("lounge_floor", "VictorianWallpaper/Materials/Bonus/M_DemoFloor_DarkBrown.mat", new Color(0.7f, 0.62f, 0.6f)),
            ("lounge_baseboard", "VictorianWallpaper/Materials/Bonus/M_Demo_DarkBaseboard.mat", Color.white),
        };

        static void Lounge()
        {
            // the decor pack's portraits, where an earlier setup put them: they look like photographs of people, so they don't ship
            foreach (var old in new[] { "Old Man", "Young Man", "Young Bride", "Family Potrait", "Handsome man" })
                AssetDatabase.DeleteAsset(Root + "/ElegantDecor/Textures/Paintings/" + old + ".png");
            foreach (var old in new[] { "women", "old_man", "family", "young_man" })
                AssetDatabase.DeleteAsset(Root + "/Resources/Models/lounge/painting_" + old + ".prefab");
            // the armchair's and the stool's pictures come uncompressed, 4096 a side: eight of them were 372 MB of the game's 3.1 GB
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/OldClassicalChair", Root + "/NekoCandle" }))
                if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g)) is TextureImporter big
                    && (big.textureCompression != TextureImporterCompression.CompressedHQ || big.maxTextureSize > 2048))
                {
                    big.maxTextureSize = 2048;
                    big.textureCompression = TextureImporterCompression.CompressedHQ;
                    big.SaveAndReimport();
                }
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var dir in LoungeBuiltInPacks)
            {
                if (!AssetDatabase.IsValidFolder(Root + "/" + dir))
                    continue;
                foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Root + "/" + dir }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                    if (m == null || m.shader == lit || m.shader == null)
                        continue;
                    var sn = m.shader.name;
                    if (!(sn.StartsWith("Standard", StringComparison.Ordinal) || sn.StartsWith("Legacy", StringComparison.Ordinal) || sn.Contains("InternalErrorShader")))
                        continue;
                    Debug.Log("ThirdPartySetup: " + dir + " material " + m.name + " (" + sn + ") -> URP Lit");
                    ToUrp(m, lit);
                }
            }
            NekoMats(lit);
            AssetDatabase.SaveAssets();
            foreach (var (name, mat, tint) in LoungeSurfaces)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>(Root + "/" + mat);
                if (src == null)
                {
                    Debug.Log("ThirdPartySetup: surface " + name + ": no " + mat + "; the lounge keeps its colours");
                    continue;
                }
                var tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
                if (tex != null && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Repeat || ti.anisoLevel < 4))
                {
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.anisoLevel = 8;
                    ti.SaveAndReimport();
                }
                var dir = ModelsOut + "surface/";
                Directory.CreateDirectory(dir);
                var path = dir + name + ".mat";
                AssetDatabase.DeleteAsset(path);
                var m = new Material(src) { name = name };
                if (m.HasProperty("_BaseColor"))
                    m.SetColor("_BaseColor", src.GetColor("_BaseColor") * tint);
                m.SetTextureScale("_BaseMap", Vector2.one);
                AssetDatabase.CreateAsset(m, path);
                Debug.Log("ThirdPartySetup: surface " + name + " <- " + mat);
            }
            AssetDatabase.SaveAssets();
            MakeProps(LoungeProps);
        }

        /// <summary>Neko Legends' wax, skull and holder materials use the pack's other (not included) shaders: URP Lit from their own
        /// textures, by name. Its flames keep the pack's URP flame shader.</summary>
        static void NekoMats(Shader lit)
        {
            const string dir = Root + "/NekoCandle/MaterialsAndTextures/";
            if (!AssetDatabase.IsValidFolder(Root + "/NekoCandle"))
                return;
            var tex = new Dictionary<string, string>
            {
                ["Candle Skull"] = "Candle Skull.png", ["Candle Wax"] = "candle.png", ["ShortCandle"] = "shortCandle.png", ["candleHolder"] = "candleHolder.png",
                ["threeArmCandleHolder"] = "threeArmCandleHolder.png", ["threeArmCandleHolderGold"] = "threeArmCandleHolder.png", ["woodenTableRusticTop"] = "woodenTableRusticTop.png",
            };
            foreach (var kv in tex)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(dir + kv.Key + ".mat");
                if (m == null || m.shader == lit)
                    continue;
                if (m.shader != null && !m.shader.name.Contains("InternalErrorShader") && m.shader.isSupported)
                    continue;
                m.shader = lit;
                m.shaderKeywords = new string[0];
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + kv.Value));
                bool gold = kv.Key.EndsWith("Gold", StringComparison.Ordinal);
                m.SetColor("_BaseColor", gold ? new Color(1f, 0.78f, 0.4f) : Color.white);
                m.SetFloat("_Metallic", kv.Key.Contains("Holder") ? (gold ? 0.9f : 0.6f) : 0f);
                m.SetFloat("_Smoothness", kv.Key.Contains("Holder") ? 0.55f : 0.3f);
                m.SetFloat("_Surface", 0f);
                m.SetFloat("_Cull", 2f);
                UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
                EditorUtility.SetDirty(m);
                Debug.Log("ThirdPartySetup: NekoCandle " + kv.Key + " -> URP Lit (" + kv.Value + ")");
            }
        }

        /// <summary>The painting prefab with another of the pack's canvases.</summary>
        static void Painting(GameObject g, string canvas)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Root + "/ElegantDecor/Materials/" + canvas + ".mat");
            if (m == null)
                return;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.StartsWith("Painting (", StringComparison.Ordinal))
                        mats[i] = m;
                r.sharedMaterials = mats;
            }
        }

        /// <summary>The curtain's fabric dyed a deep blood-red velvet (its weave and folds kept: the texture times the colour).</summary>
        static void Velvet(GameObject g)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null)
                        continue;
                    var path = GenDir + "lounge_velvet_" + i + ".mat";
                    Directory.CreateDirectory(GenDir);
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null)
                    {
                        m = new Material(src);
                        AssetDatabase.CreateAsset(m, path);
                    }
                    else
                        m.CopyPropertiesFromMaterial(src);
                    m.SetColor("_BaseColor", new Color(0.5f, 0.04f, 0.07f));
                    m.SetTexture("_MetallicGlossMap", null);
                    m.SetTexture("_SpecGlossMap", null);
                    m.SetFloat("_Metallic", 0f);
                    m.SetFloat("_Smoothness", 0.28f);
                    m.SetFloat("_Cull", 0f);   // (both faces: the drape is a single sheet)
                    UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
                    EditorUtility.SetDirty(m);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        [MenuItem("SmuckoDome/Lounge props")]
        public static void LoungeMenu()
        {
            Lounge();
            AssetDatabase.SaveAssets();
        }
    }
}
