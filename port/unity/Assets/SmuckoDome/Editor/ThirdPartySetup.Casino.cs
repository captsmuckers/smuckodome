using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// The casino floor's packs (2026-12-23), copied in by <see cref="Fetch"/> from the Asset Store cache (models, materials,
    /// textures and prefabs only: no scripts, scenes, characters or project settings), then <c>Resources/Models/casino/*.prefab</c>:
    /// <list type="bullet">
    /// <item>Casino FREE (ithappy; URP already): slot cabinets, columns, palm, rope posts, chairs, safe, cash, gold.</item>
    /// <item>PBR Little Games Pack (Ferocious Industries; its Built-in materials become URP Lit in place): chips, dice, a deck, card
    /// fans, a card table.</item>
    /// </list>
    /// The casino's own wood, brass, leather, felt and carpet need no pack: Resources/Casino/Kit (CC0, in git; CasinoKitAssets).
    /// </summary>
    public static partial class ThirdPartySetup
    {
        static readonly (string pkg, string take, string from, string dest)[] CasinoPackages =
        {
            ("Casino FREE - Low Poly Asset Pack.unitypackage", @"^Assets/ithappy/Casino_Free/(Meshes/Assets/|Materials/|Textures/|Prefabs/(Assets|Games)/)[^/]+\.\w+$",
                "Assets/ithappy/Casino_Free/", "CasinoFree"),
            ("PBR Little Games Pack - 4K.unitypackage",
                @"^Assets/SubstanceAssets/LittleGamesPack/(Materials/(CardsAndTables|GamePieces)\.mat|Textures/(CardsAndTables|GamePieces)/|.*/(CardTable|PokerChip_|Dice_|Card_|CardFan)[^/]*\.(fbx|prefab)$)",
                "Assets/SubstanceAssets/LittleGamesPack/", "LittleGames"),
        };

        /// <summary>Fetch's copy of the casino's packs (same rules as <see cref="Packages"/>).</summary>
        static int FetchCasino(string root)
        {
            int n = 0;
            foreach (var (pkg, take, from, dest) in CasinoPackages)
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

        const string Cfa = "CasinoFree/Prefabs/Assets/", Cfg = "CasinoFree/Prefabs/Games/";
        const string Lgp = "LittleGames/Prefabs/Individual Pieces/", Lga = "LittleGames/Prefabs/Assembled Prefabs/";

        /// <summary>The casino's pieces (the code fits them into the space it gives them).</summary>
        static readonly Prop[] CasinoProps =
        {
            new Prop { Name = "casino/slot_a", Src = new[] { Cfg + "Slot_Machine_01.prefab" } },
            new Prop { Name = "casino/slot_b", Src = new[] { Cfg + "Slot_Machine_02.prefab" } },
            new Prop { Name = "casino/slot_aquarium", Src = new[] { Cfg + "Slot_Machine_Aquarium_01.prefab" } },
            new Prop { Name = "casino/column", Src = new[] { Cfa + "Column_17.prefab" } },
            new Prop { Name = "casino/palm", Src = new[] { Cfa + "Flower_03.prefab" } },
            new Prop { Name = "casino/rope_post", Src = new[] { Cfa + "Fence_07.prefab" } },
            new Prop { Name = "casino/rope", Src = new[] { Cfa + "Fence_08.prefab" } },
            new Prop { Name = "casino/rope_slope", Src = new[] { Cfa + "Fence_09.prefab" } },
            new Prop { Name = "casino/couch", Src = new[] { Cfa + "Couch_05.prefab" } },
            new Prop { Name = "casino/chair", Src = new[] { Cfa + "Chair_06.prefab" } },
            new Prop { Name = "casino/safe", Src = new[] { Cfa + "SafeBox_01.prefab" } },
            new Prop { Name = "casino/safe_door", Src = new[] { Cfa + "SafeBox_Door_01.prefab" } },
            new Prop { Name = "casino/gold_bar", Src = new[] { Cfa + "Gold_Ingot_01.prefab" } },
            new Prop { Name = "casino/cash_note", Src = new[] { Cfa + "Cash_02.prefab" } },
            new Prop { Name = "casino/cash_bundle", Src = new[] { Cfa + "Cash_07.prefab" } },
            new Prop { Name = "casino/cash_stack", Src = new[] { Cfa + "Cash_10.prefab" } },
            new Prop { Name = "casino/cash_roll", Src = new[] { Cfa + "Cash_11.prefab" } },
            new Prop { Name = "casino/cash_counter", Src = new[] { Cfa + "Cash_Machine_01.prefab" } },
            new Prop { Name = "casino/atm", Src = new[] { Cfa + "ATM_01.prefab" } },
            new Prop { Name = "casino/lamp", Src = new[] { Cfa + "Lamp_05.prefab" } },
            new Prop { Name = "casino/chip_black", Src = new[] { Lgp + "PokerChips/PokerChip_Black.prefab" } },
            new Prop { Name = "casino/chip_blue", Src = new[] { Lgp + "PokerChips/PokerChip_Blue.prefab" } },
            new Prop { Name = "casino/chip_green", Src = new[] { Lgp + "PokerChips/PokerChip_Green.prefab" } },
            new Prop { Name = "casino/chip_red", Src = new[] { Lgp + "PokerChips/PokerChip_Red.prefab" } },
            new Prop { Name = "casino/die_white", Src = new[] { Lgp + "Dice/Dice_White.prefab" } },
            new Prop { Name = "casino/die_red", Src = new[] { Lgp + "Dice/Dice_Red.prefab" } },
            new Prop { Name = "casino/deck", Src = new[] { Lga + "Card_Deck.prefab" } },
            new Prop { Name = "casino/card_table", Src = new[] { Lgp + "Cards/CardTable.prefab" } },
        };

        /// <summary>The deck, a real card each: casino/card_0..51, numbered as the game does (suit = c / 13: spades, hearts, diamonds, clubs;
        /// rank = c % 13, the ace first).</summary>
        static Prop[] CasinoCards()
        {
            var suits = new[] { "Spade", "Heart", "Diamond", "Club" };
            var ranks = new[] { "Ace", "2", "3", "4", "5", "6", "7", "8", "9", "10", "Jack", "Queen", "King" };
            var o = new Prop[52];
            for (int c = 0; c < 52; c++)
                o[c] = new Prop { Name = "casino/card_" + c, Src = new[] { Lgp + "Cards/" + suits[c / 13] + "s/Card_" + suits[c / 13] + ranks[c % 13] + ".prefab" } };
            return o;
        }

        static void Casino()
        {
            const string games = Root + "/LittleGames";
            if (AssetDatabase.IsValidFolder(games))
            {
                foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { games }))   // (4K for a chip)
                    if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g)) is TextureImporter ti && ti.maxTextureSize > 2048)
                    {
                        ti.maxTextureSize = 2048;
                        ti.SaveAndReimport();
                    }
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { games }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                    if (m == null || m.shader == null || m.shader == lit || !(m.shader.name.StartsWith("Standard", StringComparison.Ordinal) || m.shader.name.StartsWith("Legacy", StringComparison.Ordinal)))
                        continue;
                    Debug.Log("ThirdPartySetup: LittleGames material " + m.name + " (" + m.shader.name + ") -> URP Lit");
                    ToUrp(m, lit);
                }
                AssetDatabase.SaveAssets();
            }
            MakeProps(CasinoProps);
            MakeProps(CasinoCards());
        }

        [MenuItem("SmuckoDome/Casino props")]
        public static void CasinoMenu()
        {
            Fetch();
            Casino();
            AssetDatabase.SaveAssets();
        }
    }
}
