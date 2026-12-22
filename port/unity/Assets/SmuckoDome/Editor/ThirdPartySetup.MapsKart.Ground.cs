using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Kart ground pass (2026-12-20, PC): what the tracks' floors draw with, under <c>Resources/Models/</c> (git-ignored, like
    /// every made piece). The tracks keep their own boxes and colliders; Modes/Kart/Tracks/TrackView.Ground.cs lays these over
    /// them where they're installed, and draws as before where they aren't.
    /// <list type="bullet">
    /// <item><c>surface/kart_*</c>: tiling surfaces (Idyllic's painted grass, worn grass and dirt; the Stylized Lava rock with
    /// its glowing cracks; RekindledFX's flowing lava in world space), plus three made from them with an alpha edge: the
    /// soft dirt verge where grass meets the road, worn patches, cooled crust.</item>
    /// <item><c>kart/scatter/*</c>: Idyllic's grass tufts, flowers, meadow clumps, pebbles and small plants, scattered along the
    /// track edges (never on the road; visual only, merged into a few meshes at run time).</item>
    /// <item><c>kart/volcano/*</c>: Idyllic's cliffs and boulders and PolyOne's stylized rocks in a dark basalt (their own
    /// materials copied and darkened), for Mount Kaboom's rock in place of the stretched spires.</item>
    /// </list>
    /// </summary>
    public static partial class ThirdPartySetup
    {
        const string IdylTex = "IdyllicNature/Textures/Ground/";
        const string LavaTex = "StylizedLava/";
        const string KartSurfaceDir = ModelsOut + "surface/";

        /// <summary>The plain tiling surfaces: (name, albedo, normal or null, emission or null, base tint, smoothness).</summary>
        static readonly (string name, string tex, string? normal, string? emit, Color tint, float smooth)[] KartSurfaces =
        {
            // (Idyllic's grass is a yellow-green: pulled toward the game's field green)
            ("kart_grass", IdylTex + "Grass/Grass_Albedo.png", IdylTex + "Grass/Grass_Normal.png", null, new Color(0.72f, 0.98f, 0.52f), 0.04f),
            ("kart_grass_worn", IdylTex + "Forest/Forest_Albedo.png", IdylTex + "Forest/Forest_Normal.png", null, new Color(0.9f, 1.0f, 0.72f), 0.04f),
            ("kart_dirt", IdylTex + "Dirt/Dirt_01_Albedo.png", IdylTex + "Dirt/Dirt_Normal.png", null, new Color(0.82f, 0.74f, 0.66f), 0.06f),
            // (Star Station's ground off the deck: Idyllic's cracked rock, a cold violet grey)
            ("kart_moon", IdylTex + "Rock/Rock_Albedo.png", IdylTex + "Rock/Rock_Normal.png", null, new Color(0.42f, 0.4f, 0.55f), 0.18f),
            ("kart_lava_rock", LavaTex + "Lava01/T_Lava01_basecolor.png", LavaTex + "Lava01/T_Lava01_normal.png", LavaTex + "Lava01/T_Lava01_emissive.png",
                new Color(0.3f, 0.26f, 0.28f), 0.12f),
        };

        /// <summary>Made with an alpha: (name, from, alpha shape, base tint, cutout). "edge": opaque at v = 0 fading out by v = 1
        /// (ribbons: u runs along, v across); "blob": a ragged round patch.</summary>
        static readonly (string name, string from, string shape, Color tint, bool cutout)[] KartDecals =
        {
            ("kart_verge", IdylTex + "Dirt/Dirt_02_Albedo.png", "edge", new Color(0.78f, 0.68f, 0.56f), false),
            ("kart_worn", IdylTex + "Dirt/Dirt_01_Albedo.png", "blob", new Color(0.76f, 0.66f, 0.54f), false),
            ("kart_crust", LavaTex + "Lava05/T_Lava0_basecolor.png", "blob", new Color(0.5f, 0.44f, 0.46f), true),
        };

        const string Scat = "kart/scatter/";

        /// <summary>The edge scatter: grass tufts, flowers, meadow clumps, pebbles, small plants (Idyllic).</summary>
        static readonly Prop[] KartScatter =
        {
            new Prop { Name = Scat + "grass_a", Src = new[] { Idyl + "Grass_01.prefab" } },
            new Prop { Name = Scat + "grass_b", Src = new[] { Idyl + "Grass_02.prefab" } },
            new Prop { Name = Scat + "grass_c", Src = new[] { Idyl + "Grass_03.prefab" } },
            new Prop { Name = Scat + "flower_red", Src = new[] { Idyl + "Flower_Red.prefab" } },
            new Prop { Name = Scat + "flower_yellow", Src = new[] { Idyl + "Flower_Yellow.prefab" } },
            new Prop { Name = Scat + "flower_white", Src = new[] { Idyl + "Flower_White.prefab" } },
            new Prop { Name = Scat + "flower_purple", Src = new[] { Idyl + "Flower_Purple.prefab" } },
            new Prop { Name = Scat + "flower_blue", Src = new[] { Idyl + "Flower_Blue_01.prefab" } },
            new Prop { Name = Scat + "flower_pink", Src = new[] { Idyl + "Flower_Pink.prefab" } },
            new Prop { Name = Scat + "meadow_a", Src = new[] { Idyl + "FlowerMeadow_RedPink.prefab" } },
            new Prop { Name = Scat + "meadow_b", Src = new[] { Idyl + "FlowerMeadow_BluePurple.prefab" } },
            new Prop { Name = Scat + "meadow_c", Src = new[] { Idyl + "FlowerMeadow_White.prefab" } },
            new Prop { Name = Scat + "meadow_d", Src = new[] { Idyl + "FlowerMeadow_Orange.prefab" } },
            new Prop { Name = Scat + "pebbles_a", Src = new[] { Idyl + "Stones_01.prefab" } },
            new Prop { Name = Scat + "pebbles_b", Src = new[] { Idyl + "Stones_02.prefab" } },
            new Prop { Name = Scat + "pebbles_c", Src = new[] { Idyl + "Stones_03.prefab" } },
            new Prop { Name = Scat + "stone", Src = new[] { Idyl + "Stone_Medium_01.prefab" } },
            new Prop { Name = Scat + "plant_a", Src = new[] { Idyl + "Plant_01.prefab" } },
            new Prop { Name = Scat + "plant_b", Src = new[] { Idyl + "Plant_03.prefab" } },
            new Prop { Name = Scat + "plant_c", Src = new[] { Idyl + "Plant_05.prefab" } },
        };

        const string Poly = "PolyOneRocks/Prefabs/";

        /// <summary>Mount Kaboom's rock, darkened to basalt (<see cref="Basalt"/>).</summary>
        static readonly Prop[] KartVolcano =
        {
            new Prop { Name = "kart/volcano/cliff_a", Src = new[] { Idyl + "Cliff_01.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/cliff_b", Src = new[] { Idyl + "Cliff_02.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/cliff_c", Src = new[] { Idyl + "Cliff_03.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/cliff_d", Src = new[] { Idyl + "Cliff_04.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/cliff_e", Src = new[] { Idyl + "Cliff_05.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/boulder_a", Src = new[] { Idyl + "Rock_Big_01.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/boulder_b", Src = new[] { Idyl + "Rock_Big_02.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/boulder_c", Src = new[] { Idyl + "Rock_Big_03.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_a", Src = new[] { Poly + "SM_Rocks_01.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_b", Src = new[] { Poly + "SM_Rocks_02.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_c", Src = new[] { Poly + "SM_Rocks_03.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_d", Src = new[] { Poly + "SM_Rocks_04.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_e", Src = new[] { Poly + "SM_Rocks_05.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_f", Src = new[] { Poly + "SM_Rocks_06.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_g", Src = new[] { Poly + "SM_Rocks_07.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_h", Src = new[] { Poly + "SM_Rocks_08.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_i", Src = new[] { Poly + "SM_Rocks_09.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_j", Src = new[] { Poly + "SM_Rocks_10.prefab" }, Prep = Basalt },
            new Prop { Name = "kart/volcano/rock_k", Src = new[] { Poly + "SM_Rocks_11.prefab" }, Prep = Basalt },
        };

        const string Inf = "InfernoWorld/Prefabs/";
        const string Cem = "HalloweenCemetery/Prefabs/";
        const string Wba = "WillowHalloween/Prefabs/WBA_";
        const string Alien = "SpaceAlienWorlds/Prefabs/Space Forest/";
        const string Rts = "RtsScifi/";
        const string Spar = "StarSparrow/Prefabs/Examples/StarSparrow";

        /// <summary>Mount Kaboom's ruins (Inferno World: columns, a tower, braziers, a knight, bones, crags).</summary>
        static readonly Prop[] KartInferno =
        {
            new Prop { Name = "kart/volcano/column", Src = new[] { Inf + "Decorations/ColumnBig_001.prefab" } },
            new Prop { Name = "kart/volcano/column_broken_a", Src = new[] { Inf + "Decorations/ColumnBigBroken_001.prefab" } },
            new Prop { Name = "kart/volcano/column_broken_b", Src = new[] { Inf + "Decorations/ColumnBigBroken_002.prefab" } },
            new Prop { Name = "kart/volcano/tower", Src = new[] { Inf + "Buildings/TowerBig_001.prefab" } },
            new Prop { Name = "kart/volcano/statue", Src = new[] { Inf + "Statues/StatueKnight_002.prefab" } },
            new Prop { Name = "kart/volcano/pedestal", Src = new[] { Inf + "Decorations/PedestalBig_001.prefab" } },
            new Prop { Name = "kart/volcano/stairs", Src = new[] { Inf + "Decorations/PlatformStair_001.prefab" } },
            new Prop { Name = "kart/volcano/brazier_a", Src = new[] { Inf + "Props/Brazier_002.prefab" } },
            new Prop { Name = "kart/volcano/brazier_b", Src = new[] { Inf + "Props/Brazier_004.prefab" } },
            new Prop { Name = "kart/volcano/bones_a", Src = new[] { Inf + "Decorations/Bone_003.prefab" } },
            new Prop { Name = "kart/volcano/bones_b", Src = new[] { Inf + "Decorations/Bone_006.prefab" } },
            new Prop { Name = "kart/volcano/crag_a", Src = new[] { Inf + "Rocks/Crag_001.prefab" } },
            new Prop { Name = "kart/volcano/crag_b", Src = new[] { Inf + "Rocks/Crag_003.prefab" } },
            new Prop { Name = "kart/volcano/inf_cliff_a", Src = new[] { Inf + "Mountains/Cliff_003.prefab" } },
            new Prop { Name = "kart/volcano/inf_cliff_b", Src = new[] { Inf + "Mountains/Cliff_004.prefab" } },
            new Prop { Name = "kart/volcano/inf_cliff_c", Src = new[] { Inf + "Mountains/Cliff_005.prefab" } },
        };

        /// <summary>Ghoul Manor (the cemetery kit; WillowBox's figures).</summary>
        static readonly Prop[] KartHaunted =
        {
            new Prop { Name = "kart/haunted/grave_a", Src = new[] { Cem + "Gravestone_A.prefab" } },
            new Prop { Name = "kart/haunted/grave_b", Src = new[] { Cem + "Gravestone_B.prefab" } },
            new Prop { Name = "kart/haunted/grave_c", Src = new[] { Cem + "Gravestone_C.prefab" } },
            new Prop { Name = "kart/haunted/grave_d", Src = new[] { Cem + "Gravestone_D.prefab" } },
            new Prop { Name = "kart/haunted/grave_e", Src = new[] { Cem + "Gravestone_E_Destroyed.prefab" } },
            new Prop { Name = "kart/haunted/grave_f", Src = new[] { Cem + "Gravestone_F.prefab" } },
            new Prop { Name = "kart/haunted/grave_g", Src = new[] { Cem + "Gravestone_G.prefab" } },
            new Prop { Name = "kart/haunted/grave_h", Src = new[] { Cem + "Gravestone_H_Destroyed.prefab" } },
            new Prop { Name = "kart/haunted/cross_a", Src = new[] { Cem + "Gravestone S1.prefab" } },
            new Prop { Name = "kart/haunted/cross_b", Src = new[] { Cem + "Gravestone S3.prefab" } },
            new Prop { Name = "kart/haunted/crypt", Src = new[] { Cem + "Large Crypt.prefab" } },
            new Prop { Name = "kart/haunted/crypt_small", Src = new[] { Cem + "Small Crypt.prefab" } },
            new Prop { Name = "kart/haunted/fence", Src = new[] { Cem + "Fence Wall A.prefab" } },
            new Prop { Name = "kart/haunted/fence_b", Src = new[] { Cem + "Fence Wall B.prefab" } },
            new Prop { Name = "kart/haunted/gate", Src = new[] { Cem + "Cemetery_Gate.prefab" } },
            new Prop { Name = "kart/haunted/pillar", Src = new[] { Cem + "Cemetery_Pillar A.prefab" } },
            new Prop { Name = "kart/haunted/lamp_post", Src = new[] { Cem + "Street lamp_A.prefab" } },
            new Prop { Name = "kart/haunted/lamp_post_b", Src = new[] { Cem + "Street lamp_C.prefab" } },
            new Prop { Name = "kart/haunted/spooky_a", Src = new[] { Cem + "Spooky Tree_ A.prefab" } },
            new Prop { Name = "kart/haunted/spooky_b", Src = new[] { Cem + "Spooky Tree_ B.prefab" } },
            new Prop { Name = "kart/haunted/spooky_c", Src = new[] { Cem + "Spooky Tree_ C.prefab" } },
            new Prop { Name = "kart/haunted/spooky_d", Src = new[] { Cem + "Spooky Tree_ D.prefab" } },
            new Prop { Name = "kart/haunted/spooky_e", Src = new[] { Cem + "Spooky Tree_ E.prefab" } },
            new Prop { Name = "kart/haunted/spooky_f", Src = new[] { Cem + "Spooky Tree_ F.prefab" } },
            new Prop { Name = "kart/haunted/spooky_g", Src = new[] { Cem + "Spooky Tree_ G.prefab" } },
            new Prop { Name = "kart/haunted/spooky_h", Src = new[] { Cem + "Spooky Tree_ H.prefab" } },
            new Prop { Name = "kart/haunted/pumpkin_a", Src = new[] { Cem + "Pumpkin_A.prefab" } },
            new Prop { Name = "kart/haunted/pumpkin_b", Src = new[] { Cem + "Pumpkin_B.prefab" } },
            new Prop { Name = "kart/haunted/pumpkin_c", Src = new[] { Cem + "Pumpkin_C.prefab" } },
            new Prop { Name = "kart/haunted/pumpkin_d", Src = new[] { Cem + "Pumpkin_D.prefab" } },
            new Prop { Name = "kart/haunted/pumpkin_e", Src = new[] { Cem + "Pumpkin_E.prefab" } },
            new Prop { Name = "kart/haunted/candles", Src = new[] { Cem + "Candle_Group_A.prefab" } },
            new Prop { Name = "kart/haunted/candles_b", Src = new[] { Cem + "Candle_Group_B.prefab" } },
            new Prop { Name = "kart/haunted/lantern", Src = new[] { Cem + "Lantren_A.prefab" } },
            new Prop { Name = "kart/haunted/sarcophagus", Src = new[] { Cem + "Sarcophagus_A.prefab" } },
            new Prop { Name = "kart/haunted/coffin", Src = new[] { Cem + "Wooden Coffin A.prefab" } },
            new Prop { Name = "kart/haunted/mushroom", Src = new[] { Cem + "Spooky_Mushroom_A.prefab" } },
            new Prop { Name = "kart/haunted/zombie_hand", Src = new[] { Cem + "Zombie_Hand.prefab" } },
            new Prop { Name = "kart/haunted/skeleton_lying", Src = new[] { Cem + "Skeleton.prefab" } },
            new Prop { Name = "kart/haunted/fan_skeleton", Src = new[] { Wba + "Character_Skeleton_01.prefab" } },
            new Prop { Name = "kart/haunted/fan_mummy", Src = new[] { Wba + "Character_Mummy_01.prefab" } },
            new Prop { Name = "kart/haunted/fan_witch", Src = new[] { Wba + "Character_Witch_01.prefab" } },
            new Prop { Name = "kart/haunted/fan_zombie", Src = new[] { Wba + "Character_zombie_01.prefab" } },
            new Prop { Name = "kart/haunted/fan_cat", Src = new[] { Wba + "Character_WitchCat_01.prefab" } },
            new Prop { Name = "kart/haunted/fan_ghost", Src = new[] { Wba + "Ghost_Cute_01.prefab" } },
            new Prop { Name = "kart/haunted/fan_ghost_b", Src = new[] { Wba + "Ghost_Cute_02.prefab" } },
            new Prop { Name = "kart/haunted/cauldron", Src = new[] { Wba + "Witch_Cauldron_Large_01.prefab" } },
            new Prop { Name = "kart/haunted/sign", Src = new[] { Wba + "Sign_Halloween_01.prefab" } },
        };

        const string Town = "FantasyTown/Prefabs/";

        /// <summary>Ghoul Manor's house: the tavern and its tower, haunted (darkened toward violet: <see cref="Haunt"/>).</summary>
        static readonly Prop[] KartManor =
        {
            new Prop { Name = "kart/haunted/manor", Src = new[] { Town + "Tavern.prefab" }, Prep = Haunt },
            new Prop { Name = "kart/haunted/manor_house", Src = new[] { Town + "House2.prefab" }, Prep = Haunt },
            new Prop { Name = "kart/haunted/manor_tower", Src = new[] { Town + "Wall_tower1.prefab" }, Prep = Haunt },
        };

        /// <summary>The piece's materials swapped for darkened, violet copies (a haunted house at midnight), saved beside it.</summary>
        static void Haunt(GameObject g)
        {
            var dir = ModelsOut + "kart/haunted/mat/";
            Directory.CreateDirectory(dir);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null)
                        continue;
                    var path = dir + src.name + "_haunted.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null)
                    {
                        m = new Material(src) { name = src.name + "_haunted" };
                        foreach (var prop in new[] { "_BaseColor", "_Color" })
                            if (m.HasProperty(prop))
                                m.SetColor(prop, m.GetColor(prop) * new Color(0.42f, 0.36f, 0.52f, 1f));
                        AssetDatabase.CreateAsset(m, path);
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Star Station (Draftpunk's alien rocks, crystals and plants; the RTS kit's structures; Star Sparrow ships).</summary>
        static readonly Prop[] KartSpace =
        {
            new Prop { Name = "kart/space/rock_a", Src = new[] { Alien + "SP_Rocks/SP_Rock01.prefab" } },
            new Prop { Name = "kart/space/rock_b", Src = new[] { Alien + "SP_Rocks/SP_Rock03.prefab" } },
            new Prop { Name = "kart/space/rock_c", Src = new[] { Alien + "SP_Rocks/SP_Rock05.prefab" } },
            new Prop { Name = "kart/space/rock_d", Src = new[] { Alien + "SP_Rocks/SP_Rock07.prefab" } },
            new Prop { Name = "kart/space/rock_e", Src = new[] { Alien + "SP_Rocks/SP_Rock09.prefab" } },
            new Prop { Name = "kart/space/stone_a", Src = new[] { Alien + "SP_Stones/SP_Stone01.prefab" } },
            new Prop { Name = "kart/space/stone_b", Src = new[] { Alien + "SP_Stones/SP_Stone02.prefab" } },
            new Prop { Name = "kart/space/crystal_a", Src = new[] { Alien + "SP_Crystals/SP_Crystal01.prefab" } },
            new Prop { Name = "kart/space/crystal_b", Src = new[] { Alien + "SP_Crystals/SP_Crystal02.prefab" } },
            new Prop { Name = "kart/space/plant_a", Src = new[] { Alien + "SP_Plants/SP_Plant01.prefab" } },
            new Prop { Name = "kart/space/plant_b", Src = new[] { Alien + "SP_Plants/SP_Plant04.prefab" } },
            new Prop { Name = "kart/space/plant_c", Src = new[] { Alien + "SP_Plants/SP_Plant07.prefab" } },
            new Prop { Name = "kart/space/tree_a", Src = new[] { Alien + "SP_Trees/SP_Tree01.prefab" } },
            new Prop { Name = "kart/space/tree_b", Src = new[] { Alien + "SP_Trees/SP_Tree03.prefab" } },
            new Prop { Name = "kart/space/mountain_a", Src = new[] { Alien + "SP_Mountains/SP_Mountain01.prefab" } },
            new Prop { Name = "kart/space/mountain_b", Src = new[] { Alien + "SP_Mountains/SP_Mountain02.prefab" } },
            new Prop { Name = "kart/space/mountain_c", Src = new[] { Alien + "SP_Mountains/SP_Mountain03.prefab" } },
            new Prop { Name = "kart/space/antenna", Src = new[] { Alien + "SP_Sci-fi_Antenna.prefab" } },
            new Prop { Name = "kart/space/planet", Src = new[] { Alien + "SP_Planet.prefab" } },
            new Prop { Name = "kart/space/structure_a", Src = new[] { Rts + "Structures/Structure_v1/Structure_v1.prefab" } },
            new Prop { Name = "kart/space/structure_b", Src = new[] { Rts + "Structures/Structure_v2/Structure_v2.prefab" } },
            new Prop { Name = "kart/space/structure_c", Src = new[] { Rts + "Structures/Structure_v3/Structure_v3_1.prefab" } },
            new Prop { Name = "kart/space/structure_d", Src = new[] { Rts + "Structures/Structure_v3/Structure_v3_2.prefab" } },
            new Prop { Name = "kart/space/turret", Src = new[] { Rts + "Turrets/Turret_v1.prefab" } },
            new Prop { Name = "kart/space/ship_a", Src = new[] { Spar + "1.prefab" } },
            new Prop { Name = "kart/space/ship_b", Src = new[] { Spar + "5.prefab" } },
            new Prop { Name = "kart/space/ship_c", Src = new[] { Spar + "9.prefab" } },
            new Prop { Name = "kart/space/ship_d", Src = new[] { Spar + "14.prefab" } },
            new Prop { Name = "kart/space/ship_e", Src = new[] { Spar + "21.prefab" } },
            new Prop { Name = "kart/space/ship_f", Src = new[] { Spar + "30.prefab" } },
        };

        /// <summary>Packs made for the Built-in pipeline among these (the RTS kit, WillowBox): Standard materials to URP Lit.</summary>
        static void KartToUrp()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var dir in new[] { "RtsScifi", "WillowHalloween", "FantasyTown", "TarboTrafficLights" })
            {
                if (!AssetDatabase.IsValidFolder(Root + "/" + dir))
                    continue;
                foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Root + "/" + dir }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                    if (m == null || m.shader == lit)
                        continue;
                    var sn = m.shader != null ? m.shader.name : "";
                    if (sn.StartsWith("Standard", StringComparison.Ordinal) || sn.StartsWith("Legacy", StringComparison.Ordinal) || sn.Contains("InternalErrorShader") || sn == "")
                    {
                        ToUrp(m, lit);
                        EditorUtility.SetDirty(m);
                        Debug.Log("ThirdPartySetup: " + dir + " material " + m.name + " (" + sn + ") -> URP Lit");
                    }
                }
            }
            AssetDatabase.SaveAssets();
        }

        const string HovlFx = "HovlMagic/Prefabs/";

        /// <summary>Atmosphere: crater smoke, steam from the neon city's vents, low ground mist, embers (Hovl's smoke and sparks
        /// loops, recoloured, made to loop and to scale with their holder).</summary>
        static readonly Prop[] KartFx =
        {
            new Prop { Name = "kart/fx/crater_smoke", Src = new[] { HovlFx + "Smoke effects/Smoke loop.prefab" }, Prep = g => Fx(g, new Color(0.22f, 0.18f, 0.17f, 0.85f)) },
            new Prop { Name = "kart/fx/steam", Src = new[] { HovlFx + "Smoke effects/Smoke loop.prefab" }, Prep = g => Fx(g, new Color(0.85f, 0.85f, 0.92f, 0.35f)) },
            new Prop { Name = "kart/fx/mist", Src = new[] { HovlFx + "Smoke effects/Smoke ground.prefab" }, Prep = g => Fx(g, new Color(0.6f, 0.7f, 0.65f, 0.3f)) },
            new Prop { Name = "kart/fx/embers", Src = new[] { HovlFx + "Sparks/Sparks red.prefab" }, Prep = g => Fx(g, new Color(1f, 0.55f, 0.15f, 1f)) },
        };

        /// <summary>Every particle system in the piece: looping, playing on start, scaled by its holder, tinted c.</summary>
        static void Fx(GameObject g, Color c)
        {
            foreach (var ps in g.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.prewarm = true;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startColor = c;
            }
        }

        /// <summary>The start lights (TrackView.Start.cs draws its lamps over its lenses): Tarbo's three-lamp signal head, facing +Z.</summary>
        static readonly Prop[] KartStart =
        {
            new Prop { Name = "kart/start/signal", Src = new[] { "TarboTrafficLights/Prefabs/Props/Road/TB_CITY_Prop_TrafficLight_B_Black.prefab" }, Yaw = 180f },
        };

        [MenuItem("SmuckoDome/Make the Kart ground surfaces and scatter")]
        public static void KartGround()
        {
            foreach (var s in KartSurfaces)
                KartSurface(s.name, s.tex, s.normal, s.emit, s.tint, s.smooth);
            foreach (var d in KartDecals)
                KartDecal(d.name, d.from, d.shape, d.tint, d.cutout);
            KartLava();
            MakeProps(KartScatter);
            ScatterInstancing();
            MakeProps(KartVolcano);
            MakeProps(KartFx);
            KartToUrp();
            MakeProps(KartStart);
            MakeProps(KartInferno);
            MakeProps(KartHaunted);
            MakeProps(KartManor);
            ScatterInstancing();
            MakeProps(KartSpace);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The scatter's materials (and the volcano's and the space ground's rocks, scattered too) get GPU instancing on,
        /// so the build keeps their instanced shader variant: the track draws them instanced (TrackView.Ground.cs ScatterDrawer;
        /// a variant no material used would be stripped and the scatter wouldn't draw).</summary>
        static void ScatterInstancing()
        {
            int n = 0;
            foreach (var dir in new[] { ModelsOut + "kart/scatter", ModelsOut + "kart/volcano", ModelsOut + "kart/space", ModelsOut + "kart/haunted" })
            {
                if (!AssetDatabase.IsValidFolder(dir.TrimEnd('/')))
                    continue;
                foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { dir.TrimEnd('/') }))
                {
                    var p = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));
                    if (p == null)
                        continue;
                    foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials)
                            if (m != null && !m.enableInstancing && AssetDatabase.Contains(m))
                            {
                                m.enableInstancing = true;
                                EditorUtility.SetDirty(m);
                                n++;
                            }
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("ThirdPartySetup: kart scatter: GPU instancing on for " + n + " materials");
        }

        static Texture2D? KartTex(string rel, bool normal = false)
        {
            var path = Root + "/" + rel;
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null)
                return null;
            // (as MapSurfacesMake: loaded first, then the import settings; the reference stays good)
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (ti.anisoLevel < 8) { ti.anisoLevel = 8; dirty = true; }
                if (ti.maxTextureSize > 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (dirty)
                    ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? t;
        }

        static Material SurfaceMat(string name, bool clear, bool cutout)
        {
            Directory.CreateDirectory(KartSurfaceDir);
            var path = KartSurfaceDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null)
            {
                m = new Material(lit);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = lit;
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetFloat("_Surface", clear ? 1f : 0f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Cull", 2f);
            m.SetFloat("_ReceiveShadows", 1f);
            return m;
        }

        static void KartSurface(string name, string tex, string? normal, string? emit, Color tint, float smooth)
        {
            var t = KartTex(tex);
            if (t == null)
            {
                Debug.Log("ThirdPartySetup: kart surface " + name + ": no " + tex + "; the track keeps its colour");
                return;
            }
            var m = SurfaceMat(name, false, false);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", t);
            m.SetTexture("_BumpMap", normal != null ? KartTex(normal, true) : null);
            m.SetFloat("_BumpScale", 1f);
            m.SetFloat("_Smoothness", smooth);
            var e = emit != null ? KartTex(emit) : null;
            m.SetTexture("_EmissionMap", e);
            m.SetColor("_EmissionColor", e != null ? new Color(0.38f, 0.3f, 0.28f) : Color.black);   // (the cracks glow; the rock stays black)
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            if (e != null)
                m.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            Debug.Log("ThirdPartySetup: kart surface " + name + " <- " + tex);
        }

        /// <summary>A surface with an alpha made from a pack texture (read from its file, so nothing needs a GPU): "edge" fades
        /// from v = 0 to 1 with a ragged edge, "blob" is a ragged round patch.</summary>
        static void KartDecal(string name, string from, string shape, Color tint, bool cutout)
        {
            var src = Root + "/" + from;
            if (!File.Exists(src))
            {
                Debug.Log("ThirdPartySetup: kart decal " + name + ": no " + from);
                return;
            }
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(src));
            int w = Math.Min(t.width, 1024), h = Math.Min(t.height, 1024);
            var px = t.GetPixels32();
            var o = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = px[(y * t.height / h) * t.width + x * t.width / w];
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    float a;
                    if (shape == "edge")
                    {
                        // ragged along u (tiles: periodic noise), solid near the road (v = 0)
                        float n = 0.5f + 0.25f * Mathf.Sin(u * Mathf.PI * 2f * 3f) + 0.15f * Mathf.Sin(u * Mathf.PI * 2f * 7f + 1.3f)
                            + 0.1f * Mathf.Sin(u * Mathf.PI * 2f * 17f + 0.4f);
                        a = 1f - Mathf.SmoothStep(0.25f + 0.35f * n, 0.6f + 0.35f * n, v);
                    }
                    else
                    {
                        float dx = u - 0.5f, dy = v - 0.5f;
                        float ang = Mathf.Atan2(dy, dx);
                        float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                        float edge = 0.78f + 0.1f * Mathf.Sin(ang * 3f + 0.7f) + 0.07f * Mathf.Sin(ang * 7f + 2.1f) + 0.04f * Mathf.Sin(ang * 13f);
                        a = 1f - Mathf.SmoothStep(edge - (cutout ? 0.02f : 0.25f), edge, r);
                    }
                    o[y * w + x] = new Color32(c.r, c.g, c.b, (byte)Mathf.Clamp(a * 255f, 0f, 255f));
                }
            UnityEngine.Object.DestroyImmediate(t);
            var outT = new Texture2D(w, h, TextureFormat.RGBA32, false);
            outT.SetPixels32(o);
            Directory.CreateDirectory(KartSurfaceDir + "made/");
            var png = KartSurfaceDir + "made/" + name + ".png";
            File.WriteAllBytes(png, outT.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(outT);
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(png) is TextureImporter ti)
            {
                ti.alphaIsTransparency = true;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = shape == "edge" ? TextureWrapMode.Clamp : TextureWrapMode.Clamp;
                if (shape == "blob")
                    ti.wrapModeU = TextureWrapMode.Clamp;
                ti.anisoLevel = 8;
                ti.SaveAndReimport();
            }
            var m = SurfaceMat(name, !cutout, cutout);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            m.SetFloat("_Smoothness", 0.05f);
            m.SetFloat("_Cutoff", 0.5f);
            if (!cutout)
            {
                m.SetFloat("_ZWrite", 0f);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 50;   // (under the karts' own transparent bits)
            }
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(m);
            Debug.Log("ThirdPartySetup: kart decal " + name + " <- " + from + " (" + shape + ")");
        }

        /// <summary>RekindledFX's procedural flowing lava (its own URP shader), laid in world space so every pool and the channel
        /// flow as one; slower and hotter than the pack's demo.</summary>
        static void KartLava()
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(Root + "/RekindledLava/Materials/Lava.mat");
            if (src == null || src.shader == null || !src.shader.isSupported)
            {
                Debug.Log("ThirdPartySetup: kart_lava: RekindledFX lava not installed (or its shader doesn't compile here); the pools keep their glow");
                return;
            }
            Directory.CreateDirectory(KartSurfaceDir);
            var path = KartSurfaceDir + "kart_lava.mat";
            AssetDatabase.DeleteAsset(path);
            var m = new Material(src);
            m.SetFloat("_WorldSpaceFlow", 1f);
            m.EnableKeyword("_WORLDSPACE_FLOW");
            m.SetFloat("_WorldScale", 0.12f);
            m.SetFloat("_FlowSpeed", 0.25f);
            m.SetFloat("_DisplacementAmp", 0f);   // (flat boxes: no vertex wobble at the rims)
            m.SetFloat("_CrustPlateAmount", 0.35f);
            m.SetFloat("_EmissionIntensity", 5f);
            AssetDatabase.CreateAsset(m, path);
            Debug.Log("ThirdPartySetup: kart_lava <- RekindledFX LavaFlow (world space)");
        }

        /// <summary>The piece's materials swapped for darkened copies (basalt: the moss / grass coverage on top turned to soot),
        /// saved beside the piece.</summary>
        static void Basalt(GameObject g)
        {
            var dir = ModelsOut + "kart/volcano/mat/";
            Directory.CreateDirectory(dir);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null)
                        continue;
                    var path = dir + src.name + "_basalt.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null)
                    {
                        m = new Material(src) { name = src.name + "_basalt" };
                        foreach (var (prop, c) in new[] { ("_Color", new Color(0.24f, 0.2f, 0.2f)), ("_BaseColor", new Color(0.3f, 0.26f, 0.26f)),
                            ("_Coverage_Color", new Color(0.1f, 0.08f, 0.08f)) })
                            if (m.HasProperty(prop))
                                m.SetColor(prop, c * (prop == "_BaseColor" && m.HasProperty("_Color") ? 3.2f : 1f));
                        AssetDatabase.CreateAsset(m, path);
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }
    }
}
