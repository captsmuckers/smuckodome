using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// P4-S-AUD-01: the sound banks stay where they are in the Godot tree (CONVENTIONS "Assets": never committed twice).
    /// On editor load and before a build this copies the repo's audio/&lt;event&gt;/*.ogg (the events, audio/music/ and
    /// music.txt) and games/&lt;id&gt;/*.ogg into the git-ignored Assets/External/Resources/Audio/ with the same names, and
    /// writes Audio/manifest.txt ("event|clip" per line; games' own sounds as "games/&lt;id&gt;|clip"), which the runtime
    /// (Game/Audio/AudioSystem) loads through Resources. Only changed files are copied (size + time).
    /// Also models/characters/*.glb into Assets/External/Resources/Models/characters/ (glTFast imports them: the player rig),
    /// models/wear/*.glb into Resources/Models/wear/ (the shop's hats, glasses and packs: rig part c4),
    /// and the playing-card atlas games/blackjack/cards.png into Assets/External/Resources/Cards/ (P4-CAS-36; imported
    /// readable and unscaled by <see cref="CardsImport"/>: the casino's Card composes its faces from the cells).
    /// </summary>
    [InitializeOnLoad]
    public static class AssetSync
    {
        public const string Dest = "Assets/External/Resources/Audio";
        /// <summary>The Godot models/ tree's parts the port draws (models/characters: the player rig).</summary>
        public const string ModelsDest = "Assets/External/Resources/Models";
        /// <summary>The playing-card atlas (CAS-36).</summary>
        public const string CardsDest = "Assets/External/Resources/Cards";
        /// <summary>UI pictures from the Godot ui/ tree (Lunch Wars' icons).</summary>
        public const string UiDest = "Assets/External/Resources/UI";
        /// <summary>The CREDITS.txt files (credits.gd FILES) as Resources/Credits/&lt;name&gt;.txt text assets.</summary>
        public const string CreditsDest = "Assets/External/Resources/Credits";

        /// <summary>Single models the casino draws (CC0, models/CREDITS.txt).</summary>
        static readonly string[] CasinoModels = { "food/hot-dog", "food/donut-sprinkles", "food/pie", "food/burger", "food/cake-birthday", "furniture/toilet" };

        static AssetSync()
        {
            try
            {
                if (Sync() > 0)
                    AssetDatabase.Refresh();
            }
            catch (Exception e)
            {
                Debug.LogWarning("AssetSync: " + e.Message);
            }
        }

        /// <summary>The Godot project's root (port/unity/../..).</summary>
        public static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        /// <summary>Copy what changed and rewrite the manifest. Returns how many files were copied.</summary>
        public static int Sync()
        {
            string root = RepoRoot;
            string src = Path.Combine(root, "audio");
            string dest = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Dest));
            if (!Directory.Exists(src))
                return 0;
            int copied = 0;
            var manifest = new StringBuilder();
            foreach (var dir in SortedDirs(src))
            {
                string ev = Path.GetFileName(dir);
                foreach (var f in SortedFiles(dir, "*.ogg"))
                {
                    copied += Copy(f, Path.Combine(dest, ev, Path.GetFileName(f)));
                    manifest.Append(ev).Append('|').Append(Path.GetFileNameWithoutExtension(f)).Append('\n');
                }
            }
            string mt = Path.Combine(src, "music.txt");
            if (File.Exists(mt))
                copied += Copy(mt, Path.Combine(dest, "music.txt"));
            string games = Path.Combine(root, "games");
            if (Directory.Exists(games))
                foreach (var g in SortedDirs(games))
                    foreach (var f in SortedFiles(g, "*.ogg"))
                    {
                        string id = Path.GetFileName(g);
                        copied += Copy(f, Path.Combine(dest, "games", id, Path.GetFileName(f)));
                        manifest.Append("games/").Append(id).Append('|').Append(Path.GetFileNameWithoutExtension(f)).Append('\n');
                    }
            // The character models (rig part a: glTFast imports the .glb, textures embedded) under Resources/Models.
            string chars = Path.Combine(root, "models", "characters");
            string mdest = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ModelsDest, "characters"));
            if (Directory.Exists(chars))
                foreach (var f in SortedFiles(chars, "*.glb"))
                {
                    string to = Path.Combine(mdest, Path.GetFileName(f));
                    copied += Copy(f, to);
                    copied += LegacyAnimations(to + ".meta");
                }
            // The shop's wearables (rig part c4: Game/Entities/Wear puts them on the head / chest bones).
            string wear = Path.Combine(root, "models", "wear");
            string wdest = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ModelsDest, "wear"));
            if (Directory.Exists(wear))
                foreach (var f in SortedFiles(wear, "*.glb"))
                {
                    string to = Path.Combine(wdest, Path.GetFileName(f));
                    copied += Copy(f, to);
                    copied += MarkImport(to + ".meta");
                }
            // The casino's slot symbols and the prize cage's hat (App/Casino, 2026-12-23): only these.
            foreach (var name in CasinoModels)
            {
                string f = Path.Combine(root, "models", name + ".glb");
                if (!File.Exists(f))
                    continue;
                string to = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ModelsDest, name + ".glb"));
                string skin = Path.Combine(Path.GetDirectoryName(f)!, "Textures", "colormap.png");
                if (name.StartsWith("food/", StringComparison.Ordinal) && File.Exists(skin))   // (the food's one texture sits next to it: first, so it's there when the model is imported)
                    copied += Copy(skin, Path.Combine(Path.GetDirectoryName(to)!, "Textures", "colormap.png"));
                copied += Copy(f, to);
            }
            // Lunch Wars' item / ability icons (ui/lunch/*.png, LW-34..37: the HUD's squares; Resources/UI/lunch/<key>).
            string icons = Path.Combine(root, "ui", "lunch");
            string idest = Path.GetFullPath(Path.Combine(Application.dataPath, "..", UiDest, "lunch"));
            if (Directory.Exists(icons))
                foreach (var f in SortedFiles(icons, "*.png"))
                    copied += Copy(f, Path.Combine(idest, Path.GetFileName(f)));
            // The sound / model credits (credits.gd FILES: the Credits page's MODELS (CC BY) and SOUNDS AND MODELS).
            foreach (var res in SmuckoDome.Core.Credits.CreditsText.Files)
            {
                string from = Path.Combine(root, res.Substring("res://".Length));
                if (File.Exists(from))
                    copied += Copy(from, Path.GetFullPath(Path.Combine(Application.dataPath, "..", CreditsDest,
                        SmuckoDome.Core.Credits.CreditsText.ResourceName(res) + ".txt")));
            }
            // The card atlas (CAS-36: Lobby.Card cuts each suit's face and the back out of it).
            string atlas = Path.Combine(root, "games", "blackjack", "cards.png");
            if (File.Exists(atlas))
                copied += Copy(atlas, Path.GetFullPath(Path.Combine(Application.dataPath, "..", CardsDest, "cards.png")));
            string mf = Path.Combine(dest, "manifest.txt");
            string text = manifest.ToString();
            if (!File.Exists(mf) || File.ReadAllText(mf) != text)
            {
                Directory.CreateDirectory(dest);
                File.WriteAllText(mf, text);
                copied++;
            }
            return copied;
        }

        /// <summary>glTFast's importer (com.unity.cloud.gltfast GltfImporter) defaults the editor import to Mecanim; the rig
        /// plays legacy Animation clips (CrossFade, like Godot's AnimationPlayer). A new model gets a full meta with
        /// animationMethod 1 (Legacy) before Unity first imports it; an existing one is switched (Unity reimports it).</summary>
        static int LegacyAnimations(string meta)
        {
            if (!File.Exists(meta))
            {
                File.WriteAllText(meta, MetaTemplate.Replace("%GUID%", Guid.NewGuid().ToString("N")));
                return 1;
            }
            string t = File.ReadAllText(meta);
            if (t.Contains("animationMethod: 1") && t.Contains("userData: " + ImportMark))
                return 0;
            var lines = t.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("animationMethod:", StringComparison.Ordinal))
                    lines[i] = lines[i].Substring(0, lines[i].IndexOf('a')) + "animationMethod: 1";
                if (lines[i].StartsWith("  userData:", StringComparison.Ordinal))
                    lines[i] = "  userData: " + ImportMark;
            }
            File.WriteAllText(meta, string.Join("\n", lines));
            return 1;
        }

        /// <summary>An existing meta without the <see cref="ImportMark"/> gets it (so Unity imports the model again).</summary>
        static int MarkImport(string meta)
        {
            if (!File.Exists(meta))
                return 0;
            string t = File.ReadAllText(meta);
            if (t.Contains("userData: " + ImportMark))
                return 0;
            var lines = t.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                if (lines[i].StartsWith("  userData:", StringComparison.Ordinal))
                    lines[i] = "  userData: " + ImportMark;
            File.WriteAllText(meta, string.Join("\n", lines));
            return 1;
        }

        /// <summary>Written into each model's meta (userData): a model imported before the mark changed is imported again.
        /// "tex1": the first import with the Image Conversion module (glTFast needs it to decode the embedded PNG
        /// textures; without it the characters drew untextured white).</summary>
        const string ImportMark = "tex1";

        const string MetaTemplate = "fileFormatVersion: 2\nguid: %GUID%\nScriptedImporter:\n  internalIDToNameTable: []\n  externalObjects: {}\n"
            + "  serializedVersion: 2\n  userData: " + ImportMark + "\n  assetBundleName: \n  assetBundleVariant: \n"
            + "  script: {fileID: 11500000, guid: 715df9372183c47e389bb6e19fbc3b52, type: 3}\n"
            + "  editorImportSettings:\n    generateSecondaryUVSet: 0\n"
            + "  importSettings:\n    nodeNameMethod: 1\n    animationMethod: 1\n    generateMipMaps: 1\n    texturesReadable: 0\n"
            + "    defaultMinFilterMode: 9729\n    defaultMagFilterMode: 9729\n    anisotropicFilterLevel: 1\n"
            + "  instantiationSettings:\n    mask: -1\n    layer: 0\n    skinUpdateWhenOffscreen: 1\n    lightIntensityFactor: 1\n"
            + "    sceneObjectCreation: 2\n  assetDependencies: []\n";

        static List<string> SortedDirs(string d)
        {
            var l = new List<string>(Directory.GetDirectories(d));
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        static List<string> SortedFiles(string d, string pat)
        {
            var l = new List<string>(Directory.GetFiles(d, pat));
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        static int Copy(string from, string to)
        {
            var fi = new FileInfo(from);
            var ti = new FileInfo(to);
            if (ti.Exists && ti.Length == fi.Length && ti.LastWriteTimeUtc >= fi.LastWriteTimeUtc)
                return 0;
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(from, to, true);
            File.SetLastWriteTimeUtc(to, fi.LastWriteTimeUtc);
            return 1;
        }
    }

    /// <summary>The card atlas imports readable (Card reads its cells with GetPixels), uncompressed and at its own size
    /// (the cells are cut by pixel), no mipmaps (each composed face makes its own).</summary>
    public sealed class CardsImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("External/Resources/Cards/"))
                return;
            var ti = (TextureImporter)assetImporter;
            ti.isReadable = true;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
        }
    }
}
