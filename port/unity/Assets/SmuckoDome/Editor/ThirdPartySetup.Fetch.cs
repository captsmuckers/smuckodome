using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Import pass 1 (2026-12-19), the copy-in step: the free / owned packs the props below need, copied straight from where
    /// they sit on a machine into Assets/ThirdParty (git-ignored), so a fresh checkout reproduces the setup with one
    /// <c>ThirdPartySetup.Run</c> and no editor import dialogs:
    /// <list type="bullet">
    /// <item>the downloads folder (<c>SMUCKO_PC_RUN</c>, default ~/Projects/smuckodome-shots/pc_run; its assets/ and assets2/):
    /// the Sketchfab / Poly Haven zips are unpacked as they are (glTF + textures + licence; glTFast imports them);</item>
    /// <item>the Asset Store cache (<c>SMUCKO_ASSET_STORE</c>, default the editor's own: ~/.local/share/unity3d/Asset Store-5.x,
    /// %APPDATA%/Unity/Asset Store-5.x, ~/Library/Unity/Asset Store-5.x) and the downloads folder's .unitypackage files: only
    /// the listed model / material / texture / prefab files are taken out of the package (with their .meta, so GUIDs and the
    /// pack's own prefabs hold). No scripts, scenes or project settings come in, so nothing outside Assets/ThirdParty changes.</item>
    /// </list>
    /// A source already copied (its folder exists) or missing on this machine is skipped.
    /// </summary>
    public static partial class ThirdPartySetup
    {
        /// <summary>Zips from the downloads folder: (file name, folder under Assets/ThirdParty).</summary>
        static readonly (string zip, string dest)[] Zips =
        {
            ("blackjack_table.zip", "Sketchfab/blackjack_table"),
            ("roulette_table.zip", "Sketchfab/roulette_table"),
            ("pool_table_traditional.zip", "Sketchfab/pool_table_traditional"),
            ("dartboard_4k.gltf.zip", "PolyHaven/dartboard"),
        };

        /// <summary>Unity packages: (file name, the paths to take (regex on the package path), the package folder, its folder
        /// under Assets/ThirdParty).</summary>
        static readonly (string pkg, string take, string from, string dest)[] Packages =
        {
            ("Karting Microgame 3D Sample Project.unitypackage", @"^Assets/Karting/Art/(Models|Materials)/Kart_Classic/", "Assets/Karting/", "KartingMicrogame"),
            ("f14_dinerinterior_v110.unitypackage", @"^Assets/AtlasKits/DinerInterior/(Models|Materials|Textures|Prefabs)/[^/]*(Jukebox|Glass_Clear)", "Assets/AtlasKits/DinerInterior/", "DinerInterior"),
            // import pass 2 (2026-12-20): Deadline's zombies (models + Kevin Iglesias clips), Sentai's Giant Mech, the effects
            // (Cartoon FX Remaster: its shader importer comes along, it is editor-only and makes the .cfxrshader shaders; no
            // runtime scripts, no upgrade check), Hovl's magic and the paint-splatter decal
            ("FREE Shirtless Zombie.unitypackage", @"^Assets/NewPunch/ShirtlessZombieFree/(Models/ShirtlessZombie_FREE\.fbx|Materials/URP/ZombieBB_(Body|Clothes)_URP\.mat|Textures/ZombieBB_(Body|Clothes)_(AlbedoTransparency|Normal|MetallicSmoothness|AO)\.png)", "Assets/NewPunch/ShirtlessZombieFree/", "ShirtlessZombie"),
            ("Zombie Monster Animations FREE.unitypackage", @"^Assets/Kevin Iglesias/Zombie Animations/(Animations|Model|Materials)/", "Assets/Kevin Iglesias/Zombie Animations/", "KevinIglesiasZombie"),
            ("Giant Mech Pilot.unitypackage", @"^Assets/Robot&Pilot/Assets/(Meshes/(Mech|Cannon)\.fbx|Materials/(ArtilleryMech|CannoRifle)\.mat|Textures/(Robot|Cannon)/|Controllers/Mech\.controller|ReadMe/)", "Assets/Robot&Pilot/Assets/", "GiantMech"),
            ("Cartoon FX Remaster Free.unitypackage", @"^Assets/JMO Assets/Cartoon FX Remaster/CFXR (Assets/(Editor/(?!CFXR_UpgradeCheck)[^/]+$|Shaders/|Graphics/|Meshes/)|Prefabs/)", "Assets/JMO Assets/Cartoon FX Remaster/", "CartoonFX"),
            ("Magic Effects FREE.unitypackage", @"^Assets/Hovl Studio/Magic effects pack/(Materials|Models|Prefabs|Textures)/", "Assets/Hovl Studio/Magic effects pack/", "HovlMagic"),
            ("freesurfacedecals5pack.unitypackage", @"^Assets/FreeSurfaceDecals5Pack/(Textures/T_Decal_PaintSplatter_|README)", "Assets/FreeSurfaceDecals5Pack/", "SurfaceDecals"),
            // bartender clips (2026-12-20, bought / free, git-ignored): The Mighty Cat's Bartender Animation Pack (only its
            // bartender FBXs: no MightyCat_Queen, scripts, prefabs, nor the Special_Pistol take), GVOZDY's Rag (no scene),
            // BethlehemAssets' Boston Shaker (meshes, prefabs, its three finishes: no studio materials, exr, scene or
            // Packages/manifest.json), Kevin Iglesias' Human Dance Animations FREE (only HumanF@Idle01)
            ("Bartender Animation Pack.unitypackage", @"^Assets/TheMightyCat/BartenderAnimationPack/Animations/AS_Bartender_(?!Special_Pistol)[^/]*\.FBX$", "Assets/TheMightyCat/BartenderAnimationPack/Animations/", "MightyCat"),
            ("Rag.unitypackage", @"^Assets/GVOZDY/Rag/(Geometry|Materials|Prefabs|Textures)/", "Assets/GVOZDY/Rag/", "Rag"),
            ("Boston Shaker - Polished Steel Satin Steel Brass.unitypackage", @"^Assets/BethlehemAssets/BostonShaker/(Meshes/|Prefabs/|Materials/M_BostonShaker_)", "Assets/BethlehemAssets/BostonShaker/", "BostonShaker"),
            ("Human Dance Animations FREE.unitypackage", @"^Assets/Kevin Iglesias/Human Animations/Animations/Female/Idles/HumanF@Idle01\.fbx$", "Assets/Kevin Iglesias/Human Animations/Animations/Female/Idles/", "KevinIglesiasHuman"),
        };

        static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        static string PcRun => Environment.GetEnvironmentVariable("SMUCKO_PC_RUN") is string s && s != ""
            ? s : Path.Combine(Home, "Projects", "smuckodome-shots", "pc_run");

        static string StoreCache
        {
            get
            {
                if (Environment.GetEnvironmentVariable("SMUCKO_ASSET_STORE") is string s && s != "")
                    return s;
                if (Application.platform == RuntimePlatform.WindowsEditor)
                    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Unity", "Asset Store-5.x");
                if (Application.platform == RuntimePlatform.OSXEditor)
                    return Path.Combine(Home, "Library", "Unity", "Asset Store-5.x");
                return Path.Combine(Home, ".local", "share", "unity3d", "Asset Store-5.x");
            }
        }

        /// <summary>The first file called name under the downloads folder or the store cache (any depth), or null.</summary>
        static string? FindSource(string name)
        {
            foreach (var dir in new[] { PcRun, StoreCache })
            {
                if (!Directory.Exists(dir))
                    continue;
                foreach (var f in Directory.EnumerateFiles(dir, name, SearchOption.AllDirectories))
                    return f;
            }
            return null;
        }

        [MenuItem("SmuckoDome/Copy in third-party sources")]
        public static void Fetch()
        {
            string root = Path.GetFullPath(Root);
            int n = 0;
            foreach (var (zip, dest) in Zips)
            {
                var to = Path.Combine(root, dest);
                if (Directory.Exists(to))
                    continue;
                var src = FindSource(zip);
                if (src == null)
                {
                    Debug.Log("ThirdPartySetup: no " + zip + " on this machine (" + PcRun + ")");
                    continue;
                }
                ZipFile.ExtractToDirectory(src, to);
                Debug.Log("ThirdPartySetup: " + src + " -> " + to);
                n++;
            }
            foreach (var (pkg, take, from, dest) in Packages)
            {
                var to = Path.Combine(root, dest);
                if (Directory.Exists(to))
                    continue;
                var src = FindSource(pkg);
                if (src == null)
                {
                    Debug.Log("ThirdPartySetup: no " + pkg + " on this machine (" + PcRun + ", " + StoreCache + ")");
                    continue;
                }
                int k = UnpackPackage(src, new Regex(take), from, to);
                Debug.Log("ThirdPartySetup: " + src + " -> " + to + " (" + k + " files)");
                n++;
            }
            n += FetchMixamo(root);
            n += FetchZombieClips(root);
            n += FetchMapPacks(root);   // (both map passes: ThirdPartySetup.MapsPb.cs, ThirdPartySetup.MapsKart.cs)
            n += FetchRokoko(root);
            n += FetchActorCore(root);
            n += FetchYard(root);
            n += FetchLounge(root);   // (LILITH'S lounge: ThirdPartySetup.Lounge.cs)
            n += FetchCasino(root);   // (the casino floor: ThirdPartySetup.Casino.cs)
            if (n > 0)
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        /// <summary>Rokoko Studio's free mocap (2026-12-20; the downloads folder's Rokoko_Free_Mocap_FBX_263.zip, git-ignored
        /// like Mixamo): only these entries come out of the 2 GB zip, as Assets/ThirdParty/Rokoko/Rokoko@&lt;name&gt;.fbx (Mixamo
        /// rigged; the legacy takes on the HumanIK rig import as Humanoids too). Trims and loops: ThirdPartySetup.Mixamo.cs
        /// <see cref="RokokoClips"/>.</summary>
        public static readonly (string Entry, string Name)[] RokokoFetch =
        {
            ("Rokoko Studio (Mocap)/Dancing/GentleSwayingDancing_mixamo.fbx", "GentleSwayingDancing"),
            ("Rokoko Studio (Mocap)/RokokoTVContest_MocapAssets/ClassicTV_Shots/Mixamo/Flirty_mixamo.fbx", "Flirty"),
            ("Rokoko Studio (Mocap)/RokokoTVContest_MocapAssets/ClassicTV_Shots/Mixamo/HeadTilts_mixamo.fbx", "HeadTilts"),
            ("Rokoko Studio Legacy Mocap (older)/Movement/LookingTouchingMirrorReflection_HUMANIK_769.fbx", "LookingTouchingMirrorReflection"),
            ("Rokoko Studio Legacy Mocap (older)/Movement/Leaning_Idle01_HUMANIK_769.fbx", "Leaning_Idle01"),
            ("Rokoko Studio Legacy Mocap (older)/Movement/Sitting_Idle01_HUMANIK_769.fbx", "Sitting_Idle01"),
            ("Rokoko Studio Legacy Mocap (older)/Movement/Sitting_Idle02_HUMANIK_769.fbx", "Sitting_Idle02"),
        };

        /// <summary>ActorCore motions (2026-12-20, the owner's; the downloads folder's Transfer-Animations/*.zip, each a
        /// Motion/&lt;name&gt;.fbx for Unity): licensed to ship inside the built game, never as raw files, so only in the git-ignored
        /// Assets/ThirdParty/ActorCore/ as ActorCore@&lt;clip&gt;.fbx.</summary>
        public static readonly (string Zip, string Clip)[] ActorCoreFetch =
        {
            ("Actorcore-Unity-front-bar-chat-lean.zip", "BarChatLean"),
            ("Actorcore-Unity-ego-talk-fem.zip", "TalkFem"),
        };

        static int FetchActorCore(string root)
        {
            var dir = Path.Combine(root, "ActorCore");
            int n = 0;
            foreach (var (zipName, clip) in ActorCoreFetch)
            {
                var to = Path.Combine(dir, "ActorCore@" + clip + ".fbx");
                if (File.Exists(to))
                    continue;
                var zip = FindSource(zipName);
                if (zip == null)
                    continue;
                using var z = ZipFile.OpenRead(zip);
                foreach (var e in z.Entries)
                    if (e.FullName.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                    {
                        Directory.CreateDirectory(dir);
                        e.ExtractToFile(to);
                        n++;
                        break;
                    }
            }
            if (n > 0)
                Debug.Log("ThirdPartySetup: " + n + " ActorCore motions");
            return n;
        }

        static int FetchRokoko(string root)
        {
            var dir = Path.Combine(root, "Rokoko");
            var zip = FindSource("Rokoko_Free_Mocap_FBX_263.zip");
            if (zip == null)
                return 0;
            int n = 0;
            using var z = ZipFile.OpenRead(zip);
            foreach (var (entry, name) in RokokoFetch)
            {
                var to = Path.Combine(dir, "Rokoko@" + name + ".fbx");
                if (File.Exists(to))
                    continue;
                var e = z.GetEntry(entry);
                if (e == null)
                {
                    Debug.LogWarning("ThirdPartySetup: no " + entry + " in " + zip);
                    continue;
                }
                Directory.CreateDirectory(dir);
                e.ExtractToFile(to);
                n++;
            }
            if (n > 0)
                Debug.Log("ThirdPartySetup: " + n + " Rokoko clips from " + zip);
            return n;
        }

        /// <summary>Lilith's Mixamo clips that sit loose in the downloads folder's <c>mixamo/</c> as <c>X Bot@&lt;Clip&gt;.fbx</c>
        /// (the catwalk set, 2026-12-20: her walk, its start / stop / turn-around and the catwalk idle). Each is copied into
        /// Assets/ThirdParty/Mixamo when it isn't there yet (the older 35 were copied in by hand; any of them found loose here
        /// is copied too).</summary>
        public static readonly string[] MixamoFetch =
        {
            "Catwalk Walk Forward", "Catwalk Walk Stop", "Catwalk Walk Start Backwards 180L", "Catwalk Walk Start Backwards 180R",
            "Catwalk Idle", "Female Start Walking", "Catwalk Sequence 01", "Catwalk Sequence 03",
            "Bartending", "Blow A Kiss", "Bored", "Breathing Idle", "Dismissing Gesture", "Dismissing Gesture (1)", "Idle",
            "Laughing", "Leaning", "Leaning (1)", "Look Around", "Look Around (1)", "Picking Up", "Picking Up Object",
            "Sarcastic Head Nod", "Shaking Head No", "Shaking Head No (1)", "Standing Yell", "Talking", "Talking (1)", "Thankful",
        };

        static int FetchMixamo(string root)
        {
            var src = Path.Combine(PcRun, "mixamo");
            if (!Directory.Exists(src))
                return 0;
            var to = Path.Combine(root, "Mixamo");
            int n = 0;
            foreach (var clip in MixamoFetch)
            {
                var f = Path.Combine(src, "X Bot@" + clip + ".fbx");
                var dst = Path.Combine(to, "X Bot@" + clip + ".fbx");
                if (!File.Exists(f) || File.Exists(dst))
                    continue;
                Directory.CreateDirectory(to);
                File.Copy(f, dst);
                Debug.Log("ThirdPartySetup: " + f + " -> " + dst);
                n++;
            }
            return n;
        }

        /// <summary>Deadline's Mixamo zombie clips (import pass 2), from the downloads folder's <c>zombie-mixamo/</c>: the loose
        /// FBX clips ("Zombie Attack.fbx", ...) and the "Scary Zombie Pack.zip" set (its X Bot skin left out), into
        /// Assets/ThirdParty/ZombieMixamo (Scary/ for the zip's). Animations only, no skins: they play on the zombie models.</summary>
        static int FetchZombieClips(string root)
        {
            var src = Path.Combine(PcRun, "zombie-mixamo");
            var to = Path.Combine(root, "ZombieMixamo");
            if (!Directory.Exists(src) || Directory.Exists(to))
                return 0;
            Directory.CreateDirectory(to);
            int n = 0;
            foreach (var f in Directory.GetFiles(src, "*.fbx"))
            {
                File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
                n++;
            }
            var zip = Path.Combine(src, "Scary Zombie Pack.zip");
            if (File.Exists(zip))
            {
                var scary = Path.Combine(to, "Scary");
                Directory.CreateDirectory(scary);
                using var z = ZipFile.OpenRead(zip);
                foreach (var e in z.Entries)
                    if (e.Name.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) && e.Name != "X Bot.fbx")
                    {
                        e.ExtractToFile(Path.Combine(scary, e.Name));
                        n++;
                    }
            }
            Debug.Log("ThirdPartySetup: " + src + " -> " + to + " (" + n + " clips)");
            return n;
        }

        /// <summary>Copies the files of a .unitypackage (a gzipped tar of &lt;guid&gt;/{asset, asset.meta, pathname}) whose path
        /// matches take, from the package folder from to the folder to (their .meta files too). Two passes over the stream:
        /// the paths first, then the wanted files, so big packs never sit in memory.</summary>
        static int UnpackPackage(string pkg, Regex take, string from, string to)
        {
            var want = new Dictionary<string, string>();
            foreach (var (name, data) in TarEntries(pkg, n => n.EndsWith("/pathname", StringComparison.Ordinal)))
            {
                var path = Encoding.UTF8.GetString(data).Split('\n')[0].Trim();
                if (take.IsMatch(path) && path.StartsWith(from, StringComparison.Ordinal))
                    want[name.Substring(0, name.IndexOf('/'))] = path.Substring(from.Length);
            }
            int k = 0;
            foreach (var (name, data) in TarEntries(pkg, n => want.ContainsKey(n.Split('/')[0]) && (n.EndsWith("/asset", StringComparison.Ordinal) || n.EndsWith("/asset.meta", StringComparison.Ordinal))))
            {
                var rel = want[name.Split('/')[0]];
                var dst = Path.Combine(to, rel) + (name.EndsWith(".meta", StringComparison.Ordinal) ? ".meta" : "");
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                File.WriteAllBytes(dst, data);
                if (!name.EndsWith(".meta", StringComparison.Ordinal))
                    k++;
            }
            // (folders come as guid entries with a .meta and no asset; their metas are optional, Unity makes new ones)
            return k;
        }

        /// <summary>The regular files of a .tar.gz whose name (without a leading "./") passes keep, with their bytes.</summary>
        static IEnumerable<(string name, byte[] data)> TarEntries(string path, Func<string, bool> keep)
        {
            using var fs = File.OpenRead(path);
            using var gz = new GZipStream(fs, CompressionMode.Decompress);
            var head = new byte[512];
            string? longName = null;
            while (true)
            {
                if (!ReadFull(gz, head, 512))
                    yield break;
                bool empty = true;
                for (int i = 0; i < 512 && empty; i++)
                    empty = head[i] == 0;
                if (empty)
                    yield break;
                string name = longName ?? Field(head, 0, 100);
                longName = null;
                string prefix = Field(head, 345, 155);
                if (prefix != "" && Encoding.ASCII.GetString(head, 257, 5) == "ustar")
                    name = prefix + "/" + name;
                long size = Convert.ToInt64(Field(head, 124, 12).Trim() is string sz && sz != "" ? sz : "0", 8);
                char type = (char)head[156];
                long padded = (size + 511) / 512 * 512;
                if (name.StartsWith("./", StringComparison.Ordinal))
                    name = name.Substring(2);
                if (type == 'L')   // (GNU long name: the next entry's name)
                {
                    var ln = new byte[padded];
                    ReadFull(gz, ln, (int)padded);
                    longName = Encoding.UTF8.GetString(ln, 0, (int)size).TrimEnd('\0');
                    continue;
                }
                if ((type == '0' || type == '\0') && keep(name))
                {
                    var data = new byte[size];
                    ReadFull(gz, data, (int)size);
                    Skip(gz, padded - size);
                    yield return (name, data);
                }
                else
                    Skip(gz, padded);
            }
        }

        static string Field(byte[] b, int at, int len)
        {
            int end = at;
            while (end < at + len && b[end] != 0)
                end++;
            return Encoding.UTF8.GetString(b, at, end - at);
        }

        static bool ReadFull(Stream s, byte[] buf, int n)
        {
            int got = 0;
            while (got < n)
            {
                int r = s.Read(buf, got, n - got);
                if (r <= 0)
                    return false;
                got += r;
            }
            return true;
        }

        static void Skip(Stream s, long n)
        {
            var buf = new byte[81920];
            while (n > 0)
            {
                int r = s.Read(buf, 0, (int)Math.Min(buf.Length, n));
                if (r <= 0)
                    return;
                n -= r;
            }
        }
    }
}
