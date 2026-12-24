using System.IO;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Wires installed art packs (Assets/ThirdParty, git-ignored) to the names the game loads. Run after importing a pack:
    /// <c>Unity -batchmode -nographics -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.ThirdPartySetup.Run</c>.
    /// Writes only under Assets/ThirdParty, so nothing it makes can be committed. Without a pack it does nothing.
    /// <list type="bullet">
    /// <item>BoZo Modular Characters (any of its packs): <c>Resources/Models/avatar/base.prefab</c>, a variant of the pack's
    /// BSMC_CharacterBase. The player's avatar (Game/Entities/AvatarSkin.cs) loads it.</item>
    /// <item>Vampire Girl by triangle (Fab; the casino's bartender): <c>Resources/Models/lilith/base.prefab</c>, her
    /// materials converted to URP Lit in place (ThirdPartySetup.Lilith.cs). Game/Entities/Lilith.cs loads it.</item>
    /// <item>Bar Pub Tavern Kit by Brick Project Studio (Asset Store): its materials converted to URP Lit in place and
    /// <c>Resources/Models/bar/*.prefab</c> (ThirdPartySetup.BarKit.cs), EARL'S rebuilt from them.</item>
    /// <item>Import pass 1 (2026-12-19): first the free / owned sources are copied in from the downloads folder and the Asset
    /// Store cache (ThirdPartySetup.Fetch.cs), then the jukebox, pool table, dartboard, blackjack and roulette tables and
    /// the kart are made (ThirdPartySetup.Props.cs).</item>
    /// <item>Import pass 2 (2026-12-20): Deadline's zombies and their clips, Sentai's Giant Mech, the effect packs (Cartoon FX,
    /// Hovl magic) and Paintball's paint decal (ThirdPartySetup.Pass2.cs).</item>
    /// <item>Map pass 1 (2026-12-20): Paintball's five maps and Deadline from the Industrial Set, Sci-Fi Construction Kit, Police
    /// vehicles, Weapon Crate and Military FREE (ThirdPartySetup.MapsPb.cs; Game/World/Dress.cs places them).</item>
    /// <item>Map pass, Kart and Sentai (2026-12-20, made on the gaming PC): Kart's tracks and Sentai's city from Cartoon City, ANIMA PROXIMA, Tiny Forest and Idyllic
    /// Fantasy Nature (ThirdPartySetup.MapsKart.cs).</item>
    /// <item>Kart's weapons (2026-12-21): real guns, a mine, a riot shield and a rocket, repainted bright
    /// (ThirdPartySetup.KartItems.cs).</item>
    /// <item>LILITH'S lounge (2026-12-20): the gothic room's chandelier, sconces, candles, paintings, drapes, armchairs and stools,
    /// mirror, vanity and its wallpaper and floor (ThirdPartySetup.Lounge.cs).</item>
    /// <item>THE YARD (2026-12-23): the free models and each area's pieces (ThirdPartySetup.Yard*.cs).</item>
    /// <item>The casino floor (2026-12-23): slot cabinets, chips, dice, a safe, cash, columns, palms (ThirdPartySetup.Casino.cs).</item>
    /// </list>
    /// </summary>
    public static partial class ThirdPartySetup
    {
        const string Root = "Assets/ThirdParty";
        const string AvatarOut = Root + "/Resources/Models/avatar/base.prefab";

        /// <summary>The models whose source isn't on this machine ("name <- files"), of the last Run.</summary>
        public static readonly System.Collections.Generic.List<string> Missing = new System.Collections.Generic.List<string>();

        [MenuItem("SmuckoDome/Wire third-party packs")]
        public static void Run()
        {
            Missing.Clear();
            Fetch();
            Adopt();
            Avatar();
            Lilith();
            Mixamo();
            BarKit();
            Props();
            Pass2();
            MapsPb();     // map pass 1: Paintball and Deadline (ThirdPartySetup.MapsPb.cs)
            MapsKart();   // map pass (PC): Kart's tracks and Sentai's city (ThirdPartySetup.MapsKart.cs)
            KartItems();  // Kart's weapons (ThirdPartySetup.KartItems.cs)
            BartenderProps();
            Lounge();     // LILITH'S lounge: the gothic room's pieces and surfaces (ThirdPartySetup.Lounge.cs)
            YardPieces();   // THE YARD: the free models and each area's own (ThirdPartySetup.Yard*.cs)
            Casino();     // the casino floor's slot cabinets, chips, dice, safe, palm... (ThirdPartySetup.Casino.cs)
            AssetDatabase.SaveAssets();
            SetupCheck.Write();   // (which sources made this: a build refuses older ones)
            AssetDatabase.Refresh();
            SetupCheck.Say(Missing);
        }

        /// <summary>Packs that import to their own root folder (Assets/BoZo_*, Assets/triangle_*, Assets/Brick Project Studio) move under Assets/ThirdParty (GUIDs kept),
        /// minus what the game doesn't need: the demo, the editor tools, BoZo_AutoIncludeShaders (it edits
        /// ProjectSettings/GraphicsSettings.asset, which is in git, every time the editor loads) and the icon-capture
        /// RenderTexture assets (they fail to create under -nographics, which fails the first PlayMode test).</summary>
        static void Adopt()
        {
            foreach (var dir in AssetDatabase.GetSubFolders("Assets"))
            {
                var name = Path.GetFileName(dir);
                if (!name.StartsWith("BoZo_", System.StringComparison.Ordinal) && !name.StartsWith("triangle_", System.StringComparison.Ordinal) && name != "Brick Project Studio")
                    continue;
                var to = Root + "/" + name;
                if (AssetDatabase.IsValidFolder(to))
                {
                    Debug.LogWarning("ThirdPartySetup: " + to + " already there; merge " + dir + " by hand");
                    continue;
                }
                var err = AssetDatabase.MoveAsset(dir, to);
                Debug.Log("ThirdPartySetup: " + dir + " -> " + to + (string.IsNullOrEmpty(err) ? "" : " FAILED " + err));
            }
            foreach (var dir in AssetDatabase.GetSubFolders(Root))
                foreach (var junk in new[] { "/Demo", "/Scripts/Editor", "/Scripts/CharacterCreator/BoZo_AutoIncludeShaders.cs", "/STYLIZED_Built-In_Shaders.unitypackage", "/Textures/IconRT.asset", "/Textures/OutfitIconRT.asset" })
                    if (AssetDatabase.DeleteAsset(dir + junk))
                        Debug.Log("ThirdPartySetup: removed " + dir + junk);
        }

        static void Avatar()
        {
            string? src = null;
            foreach (var g in AssetDatabase.FindAssets("BSMC_CharacterBase t:Prefab", new[] { Root }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == "BSMC_CharacterBase")
                    src = p;
            }
            if (src == null)
            {
                Debug.Log("ThirdPartySetup: no BoZo character base installed; the avatar stays the default character");
                return;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(src);
            Directory.CreateDirectory(Path.GetDirectoryName(AvatarOut)!);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            // the pack bakes every character's outfits into its own textures, 2048 square by default (tens of MB per
            // player): 1024 is plenty at game distance
            foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>(true))
            {
                var so = new SerializedObject(mb);
                var ts = so.FindProperty("_textureSize");
                if (ts != null && ts.propertyType == SerializedPropertyType.Enum)
                {
                    ts.intValue = 1024;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            PrefabUtility.SaveAsPrefabAsset(inst, AvatarOut);
            Object.DestroyImmediate(inst);
            Debug.Log("ThirdPartySetup: avatar base " + src + " -> " + AvatarOut);
            // the shaders the pack finds by name at runtime (Shader.Find: texture baking, colours, decals). Its own
            // BoZo_AutoIncludeShaders put them in GraphicsSettings (a git file); a material each in Resources keeps them
            // in player builds instead
            var keep = Path.GetDirectoryName(AvatarOut)!.Replace('\\', '/') + "/keep";
            Directory.CreateDirectory(keep);
            foreach (var sh in new[] { "Hidden/TextureLayerer", "BoZo/BakeTexture", "Hidden/BoZo_DecalProjector", "Hidden/BoZo_Decal", "Shader Graphs/BoZo_ColorEditor" })
            {
                var shader = Shader.Find(sh);
                if (shader == null)
                {
                    Debug.LogWarning("ThirdPartySetup: no shader " + sh);
                    continue;
                }
                AssetDatabase.CreateAsset(new Material(shader), keep + "/" + sh.Replace('/', '_').Replace(' ', '_') + ".mat");
            }
        }
    }
}
