using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Map pass (2026-12-20): Kart's tracks and Sentai's city dressed from free kits (look C, cartoony; no Kenney, no
    /// Quaternius). The sources are copied in by Fetch (ThirdPartySetup.Fetch.cs: Cartoon City FREE and ANIMA PROXIMA Low Poly
    /// Racing Track by their own folders, RPG Tiny Fantasy Forest and Idyllic Fantasy Nature); this writes one prefab per name
    /// the game asks for, under <c>Resources/Models/</c>:
    /// <list type="bullet">
    /// <item><c>kart/&lt;name&gt;</c>: what a Kart track asks for by its old model name (TrackView.Model looks for
    /// <c>kart/&lt;track&gt;/&lt;name&gt;</c>, then <c>kart/&lt;name&gt;</c>, then the name itself), so other modes asking for the same
    /// names (Paintball, Lunch Wars) don't change;</item>
    /// <item><c>kart/bld/*</c>: buildings for the tracks' box buildings (KitView.Building picks the one whose shape is
    /// closest to the box and stretches it in);</item>
    /// <item><c>sentai/bld/*</c>, <c>sentai/tree*</c>, <c>sentai/car*</c>: DAI-YARDOH's city (SentaiMode.AddBuilding).</item>
    /// </list>
    /// No colliders, scripts or rigidbodies are kept: the game's own simple shapes collide.
    /// </summary>
    public static partial class ThirdPartySetup
    {
        /// <summary>The Kart / Sentai map packs, fetched with <see cref="MapPackages"/> by FetchMapPacks (ThirdPartySetup.MapsPb.cs).
        /// Models, materials, textures, prefabs and the packs' own shader graphs only: no scripts, scenes, pipeline assets or nested
        /// packages.</summary>
        static readonly (string pkg, string take, string from, string dest)[] KartMapPackages =
        {
            ("Cartoon City FREE - Low Poly City 3D Models Pack.unitypackage", @"^Assets/ithappy/Cartoon_City_Free/(Prefabs|Meshes|Materials|Textures)/", "Assets/ithappy/Cartoon_City_Free/", "CartoonCity"),
            ("ANIMA PROXIMA - Low Poly Racing Track Starter Pack.unitypackage", @"^Assets/ANIMA_PROXIMA/Racing_Pack/EnvironmentDemo/(Prefabs/(Environment|Props|Roads)/|Materials/|Meshes/|Textures/)", "Assets/ANIMA_PROXIMA/Racing_Pack/EnvironmentDemo/", "AnimaRacing"),
            // the start lights (2026-12-21): Tarbo's black signal heads
            ("City Traffic Lights Pack FREE - Low Poly 3D Art.unitypackage", @"^Assets/Tarbo-CITY-TrafficLights/(Materials/Tarbo|Textures/|Meshes/[^/]*_(4|A|B|C|HSet|VSet)_Black|Prefabs/.*_(4|A|B|C|HSet|VSet)_Black)", "Assets/Tarbo-CITY-TrafficLights/", "TarboTrafficLights"),
            ("RPG Tiny Fantasy Forest PBR.unitypackage", @"^Assets/RPG Tiny Fantasy Forest PBR/(Prefab|Mesh|Material|Texture|Shader)/", "Assets/RPG Tiny Fantasy Forest PBR/", "TinyForest"),
            ("Idyllic Fantasy Nature.unitypackage", @"^Assets/Idyllic Fantasy Nature/(Prefabs/[^/]+$|Models/|Materials/|Textures/|Shader/)", "Assets/Idyllic Fantasy Nature/", "IdyllicNature"),
            // ground pass (2026-12-20): Mount Kaboom's lava and rock (only the files used: no demo scenes, terrain samples,
            // scripts or lightmaps; RekindledFX's LavaFlow is a hand-written URP shader, its ember script is left out)
            ("RekindledFX Lava - LavaParticles and Procedural Lava.unitypackage", @"^Assets/RekindledFX/Elemental/(Shaders/LavaFlow\.shader|Materials/Lava\.mat)$", "Assets/RekindledFX/Elemental/", "RekindledLava"),
            ("Stylized Lava materials.unitypackage", @"^Assets/Stylized Lava Materials/Lava0[145]/T_Lava0?[145]?_(basecolor|normal|emissive)\.png$", "Assets/Stylized Lava Materials/", "StylizedLava"),
            ("Free Lava Shader.unitypackage", @"^Assets/Shaders/Magma/(Magma\.(shadergraph|mat|png)|MagmaEmision\.png|MagmaNormal\.png)$", "Assets/Shaders/", "FreeLavaShader"),
            ("Free Pack - Rocks Stylized.unitypackage", @"^Assets/PolyOne/Rocks Stylized/(Model/|Prefabs/|Texture/|Materials/Rocks Stylized_M\.mat)", "Assets/PolyOne/Rocks Stylized/", "PolyOneRocks"),
            ("Inferno World Free - Low Poly 3D Models.unitypackage", @"^Assets/ithappy/Inferno_World_Free/(Prefabs/(Buildings|Decorations|Mountains|Props|Rocks|Statues)/|Meshes/|Materials/|Textures/|Shaders/)", "Assets/ithappy/Inferno_World_Free/", "InfernoWorld"),
            // Ghoul Manor (the cemetery kit; WillowBox's figures as trackside spectators)
            ("Halloween Pack Cemetery Snap.unitypackage", @"^Assets/Halloween Pack-Cemetery Snap/(FBX/|Materials/|Prefabs/|Texture/)", "Assets/Halloween Pack-Cemetery Snap/", "HalloweenCemetery"),
            // (the manor: Pxltiger's hand-painted tavern and its wall tower, darkened; GameDev 2026-12-20, from the VM's cache)
            ("Fantasy landscape.unitypackage", @"^Assets/FantasyEnvironments/Environments/Town/(Prefabs/(Tavern|House[123]|Wall_tower[12])\.prefab|FBXs/|Materials/|Textures/)", "Assets/FantasyEnvironments/Environments/Town/", "FantasyTown"),
            ("Stylized Halloween Asset Pack.unitypackage", @"^Assets/WillowBoxArt/Free_Halloween_Pack/(Meshes/|Models/|Prefabs/|Textures/|Materials/WBA_MAT_Halloween_Atlas)", "Assets/WillowBoxArt/Free_Halloween_Pack/", "WillowHalloween"),
            // Star Station (alien rocks and crystals; station structures; ships, URP materials only)
            ("Free Demo Of Low Poly Space Alien Worlds 3D Asset Pack.unitypackage", @"^Assets/Free Demo of Low Poly Space Alien Worlds 3D Asset Pack/(Prefabs/Space Forest/|Models/|Meshes/|Texture/|FBX/)", "Assets/Free Demo of Low Poly Space Alien Worlds 3D Asset Pack/", "SpaceAlienWorlds"),
            ("RTS Sci-Fi Game Assets v1.unitypackage", @"^Assets/RTS_Scifi_game_assets/Models/(Structures|Turrets)/.*\.(prefab|FBX|fbx|mat|tga|png)$", "Assets/RTS_Scifi_game_assets/Models/", "RtsScifi"),
            ("Star Sparrow Modular Spaceship.unitypackage", @"^Assets/StarSparrow/(Materials/|Meshes/|Prefabs/(Examples|Modules)/|Shaders/|Textures/)", "Assets/StarSparrow/", "StarSparrow"),
        };

        const string City = "CartoonCity/Prefabs/";
        const string Anima = "AnimaRacing/Prefabs/Environment/";
        const string Forest = "TinyForest/Prefab/";
        const string Idyl = "IdyllicNature/Prefabs/";

        static string[] Car(string n) => new[] { City + "Cars/" + n + ".prefab", City + "Cars/" + n + "_Wheel_Front_Left.prefab",
            City + "Cars/" + n + "_Wheel_Front_Right.prefab", City + "Cars/" + n + "_Wheel_Rear_Left.prefab", City + "Cars/" + n + "_Wheel_Rear_Right.prefab" };

        /// <summary>The map pieces (name, sources, yaw to face +Z).</summary>
        static readonly Prop[] MapPieces =
        {
            // Kart, every track: trees and bushes (Idyllic's broadleaf and firs, Tiny Forest's tree; Cartoon City's bushes)
            new Prop { Name = "kart/nature/tree_oak", Src = new[] { Idyl + "BroadleafTree_01_Green.prefab" } },
            new Prop { Name = "kart/nature/tree_default", Src = new[] { Idyl + "BroadleafTree_02_Green.prefab" } },
            new Prop { Name = "kart/nature/tree_detailed", Src = new[] { Idyl + "BroadleafTree_03_Green.prefab" } },
            new Prop { Name = "kart/nature/tree_fat", Src = new[] { Idyl + "BroadleafTree_04_Green.prefab" } },
            new Prop { Name = "kart/nature/tree_simple", Src = new[] { Idyl + "BroadleafTree_05_Green.prefab" } },
            new Prop { Name = "kart/suburban/tree-large", Src = new[] { Forest + "TreePlants/Tree02.prefab" } },
            new Prop { Name = "kart/nature/tree_pineRoundA", Src = new[] { Idyl + "Fir_01.prefab" } },
            new Prop { Name = "kart/nature/tree_tall", Src = new[] { Idyl + "Fir_03.prefab" } },
            new Prop { Name = "kart/nature/plant_bush", Src = new[] { Idyl + "Bush_01_01.prefab" } },
            new Prop { Name = "kart/nature/plant_bushLarge", Src = new[] { Idyl + "Bush_03_02.prefab" } },
            new Prop { Name = "kart/nature/plant_bushDetailed", Src = new[] { Idyl + "Bush_02_01.prefab" } },
            new Prop { Name = "kart/nature/flower_redA", Src = new[] { Idyl + "Flower_Red.prefab" } },
            new Prop { Name = "kart/nature/flower_yellowA", Src = new[] { Idyl + "Flower_Yellow.prefab" } },
            new Prop { Name = "kart/nature/flower_purpleA", Src = new[] { Idyl + "Flower_Purple.prefab" } },
            new Prop { Name = "kart/nature/lily_large", Src = new[] { Idyl + "LilyPads_01.prefab" } },
            new Prop { Name = "kart/nature/rock_largeA", Src = new[] { Idyl + "Rock_Big_01.prefab" } },
            new Prop { Name = "kart/platformer/hedge", Src = new[] { Idyl + "Bush_03_01.prefab" } },
            new Prop { Name = "kart/furniture/trashcan", Src = new[] { City + "Props/Trash_Can_04.prefab" } },
            new Prop { Name = "kart/survival/barrel", Src = new[] { City + "Props/Trash_Can_06.prefab" } },
            // the start / finish gate and the cars (parked and crossing)
            new Prop { Name = "kart/toycar/gate-finish", Src = new[] { "AnimaRacing/Prefabs/Props/Start_Finish_Gate/Gate_Finish.prefab" }, Yaw = 90f },
            new Prop { Name = "kart/car/sedan", Src = Car("Car_06") },
            new Prop { Name = "kart/car/suv", Src = Car("Car_16") },
            new Prop { Name = "kart/car/hatchback-sports", Src = Car("Car_13") },
            new Prop { Name = "kart/car/taxi", Src = Car("Car_19") },
            new Prop { Name = "kart/car/van", Src = Car("Van") },
            new Prop { Name = "kart/car/truck", Src = Car("Van") },
            new Prop { Name = "kart/car/delivery", Src = Car("Van") },
            new Prop { Name = "kart/car/police", Src = Car("Futuristic_Car_1") },
            // the houses along the streets (no house kit: ANIMA's low beach-town shop and hotels, turned for variety)
            new Prop { Name = "kart/suburban/building-type-a", Src = new[] { Anima + "Buildings/Building_Shop_Mint.prefab" } },
            new Prop { Name = "kart/suburban/building-type-b", Src = new[] { Anima + "Buildings/Building_Hotel_Cream.prefab" } },
            new Prop { Name = "kart/suburban/building-type-c", Src = new[] { Anima + "Buildings/Building_Hotel_Pink.prefab" }, Yaw = 90f },
            new Prop { Name = "kart/suburban/building-type-d", Src = new[] { Anima + "Buildings/Building_Hotel_Pink.prefab" } },
            new Prop { Name = "kart/suburban/building-type-e", Src = new[] { Anima + "Buildings/Building_Shop_Mint.prefab" }, Yaw = 270f },
            new Prop { Name = "kart/suburban/building-type-f", Src = new[] { Anima + "Buildings/Building_Shop_Mint.prefab" }, Yaw = 90f },
            new Prop { Name = "kart/suburban/building-type-h", Src = new[] { Anima + "Buildings/Building_Shop_Mint.prefab" }, Yaw = 90f },
            new Prop { Name = "kart/suburban/building-type-j", Src = new[] { Anima + "Buildings/Building_Hotel_Cream.prefab" }, Yaw = 180f },
            new Prop { Name = "kart/suburban/building-type-k", Src = new[] { Anima + "Buildings/Building_Shop_Mint.prefab" }, Yaw = 180f },
            new Prop { Name = "kart/suburban/building-type-n", Src = new[] { Anima + "Buildings/Building_Hotel_Pink.prefab" }, Yaw = 90f },
            new Prop { Name = "kart/suburban/building-type-o", Src = new[] { Anima + "Buildings/Building_Hotel_Cream.prefab" }, Yaw = 270f },
            new Prop { Name = "kart/suburban/building-type-s", Src = new[] { Anima + "Buildings/Building_Shop_Mint.prefab" } },
            new Prop { Name = "kart/suburban/building-type-t", Src = new[] { Anima + "Buildings/Building_Hotel_Cream.prefab" } },
            new Prop { Name = "kart/suburban/building-type-u", Src = new[] { Anima + "Buildings/Building_Hotel_Pink.prefab" }, Yaw = 180f },
            // the box buildings (KitView.Building / Shop; the neon city takes the night-light ones: the building with its lit-window
            // overlay, which the pack ships as a separate prefab at the same origin)
            new Prop { Name = "kart/bld/shop_mint", Src = new[] { Anima + "Buildings/Building_Shop_Mint.prefab" } },
            new Prop { Name = "kart/bld/hotel_cream", Src = new[] { Anima + "Buildings/Building_Hotel_Cream.prefab" } },
            new Prop { Name = "kart/bld/hotel_pink", Src = new[] { Anima + "Buildings/Building_Hotel_Pink.prefab" } },
            new Prop { Name = "kart/bld/tower_deco", Src = new[] { Anima + "Buildings/Building_Tower_Deco.prefab" } },
            new Prop { Name = "kart/bld/tower_glass", Src = new[] { Anima + "Buildings/Building_Tower_Glass.prefab" } },
            new Prop { Name = "kart/bld/tower_round", Src = new[] { Anima + "Buildings/Building_Tower_Round.prefab" } },
            new Prop { Name = "kart/bld/eco_grid", Src = new[] { City + "Buildings/Eco_Building_Grid.prefab" } },
            new Prop { Name = "kart/bld/eco_slope", Src = new[] { City + "Buildings/Eco_Building_Slope.prefab" } },
            new Prop { Name = "kart/bld/eco_terrace", Src = new[] { City + "Buildings/Eco_Building_Terrace.prefab" } },
            new Prop { Name = "kart/bld/twisted_tower", Src = new[] { City + "Buildings/Regular_Building_TwistedTower_Large.prefab" } },
            new Prop { Name = "kart/bld/night_grid", Src = new[] { City + "Buildings/Eco_Building_Grid.prefab", City + "Buildings/Eco_Building_Grid_NightLight.prefab" } },
            new Prop { Name = "kart/bld/night_terrace", Src = new[] { City + "Buildings/Eco_Building_Terrace.prefab", City + "Buildings/Eco_Building_Terrace_NightLight.prefab" } },
            new Prop { Name = "kart/bld/night_twisted", Src = new[] { City + "Buildings/Regular_Building_TwistedTower_Large.prefab", City + "Buildings/Regular_Building_TwistedTower_Large_NightLight.prefab" } },
            new Prop { Name = "kart/bld/grandstand", Src = new[] { Anima + "Street/Grandstand.prefab" } },
            new Prop { Name = "kart/street_lamp", Src = new[] { Anima + "Street/Street_Lamp.prefab" } },
            new Prop { Name = "kart/skyline_a", Src = new[] { Anima + "Buildings/Skyline_Cluster_A.prefab" } },
            new Prop { Name = "kart/skyline_low", Src = new[] { Anima + "Buildings/Skyline_Cluster_Low.prefab" } },
            new Prop { Name = "kart/skyline_slim", Src = new[] { Anima + "Buildings/Skyline_Tower_Slim.prefab" } },
            // the haunted track: purple / red willows and dead stumps; the volcano: Tiny Forest's rock mountains and cliffs
            new Prop { Name = "kart/haunted/nature/tree_oak", Src = new[] { Idyl + "WillowTree_01_Purple.prefab" } },
            new Prop { Name = "kart/haunted/nature/tree_default", Src = new[] { Idyl + "WillowTree_02_Purple.prefab" } },
            new Prop { Name = "kart/haunted/nature/tree_detailed", Src = new[] { Idyl + "WillowTree_03_Red.prefab" } },
            new Prop { Name = "kart/haunted/nature/tree_fat", Src = new[] { Idyl + "WillowTree_04_Purple.prefab" } },
            new Prop { Name = "kart/haunted/nature/tree_simple", Src = new[] { Idyl + "WillowTree_05_Red.prefab" } },
            new Prop { Name = "kart/haunted/suburban/tree-large", Src = new[] { Idyl + "WillowTree_01_Pink.prefab" } },
            new Prop { Name = "kart/haunted/stump", Src = new[] { Forest + "BuildingUtilityDeco/TreeStump01.prefab" } },
            new Prop { Name = "kart/rock/mountain_a", Src = new[] { Forest + "Mountains/RockMountain01.prefab" } },
            new Prop { Name = "kart/rock/mountain_b", Src = new[] { Forest + "Mountains/RockMountain03.prefab" } },
            new Prop { Name = "kart/rock/cliff_a", Src = new[] { Forest + "Rock/RockCliff05.prefab" } },
            new Prop { Name = "kart/rock/cliff_b", Src = new[] { Forest + "Rock/RockCliff06.prefab" } },
            new Prop { Name = "kart/rock/big_a", Src = new[] { Idyl + "Rock_Big_02.prefab" } },
            new Prop { Name = "kart/rock/big_b", Src = new[] { Idyl + "Rock_Big_03.prefab" } },
            new Prop { Name = "kart/rock/small", Src = new[] { Forest + "Rock/Rock04.prefab" } },
            // Sentai: the city's buildings (stretched into each building's box), park trees, cars in the car park
            new Prop { Name = "sentai/bld/eco_grid", Src = new[] { City + "Buildings/Eco_Building_Grid.prefab" } },
            new Prop { Name = "sentai/bld/eco_slope", Src = new[] { City + "Buildings/Eco_Building_Slope.prefab" } },
            new Prop { Name = "sentai/bld/eco_terrace", Src = new[] { City + "Buildings/Eco_Building_Terrace.prefab" } },
            new Prop { Name = "sentai/bld/twisted_tower", Src = new[] { City + "Buildings/Regular_Building_TwistedTower_Large.prefab" } },
            new Prop { Name = "sentai/bld/hotel_cream", Src = new[] { Anima + "Buildings/Building_Hotel_Cream.prefab" } },
            new Prop { Name = "sentai/bld/hotel_pink", Src = new[] { Anima + "Buildings/Building_Hotel_Pink.prefab" } },
            new Prop { Name = "sentai/bld/shop_mint", Src = new[] { Anima + "Buildings/Building_Shop_Mint.prefab" } },
            new Prop { Name = "sentai/bld/tower_deco", Src = new[] { Anima + "Buildings/Building_Tower_Deco.prefab" } },
            new Prop { Name = "sentai/bld/tower_glass", Src = new[] { Anima + "Buildings/Building_Tower_Glass.prefab" } },
            new Prop { Name = "sentai/bld/tower_round", Src = new[] { Anima + "Buildings/Building_Tower_Round.prefab" } },
            new Prop { Name = "sentai/tree", Src = new[] { Idyl + "BroadleafTree_02_Green.prefab" } },
            new Prop { Name = "sentai/tree_b", Src = new[] { Idyl + "BroadleafTree_04_Green.prefab" } },
            new Prop { Name = "sentai/car_a", Src = Car("Car_06") },
            new Prop { Name = "sentai/car_b", Src = Car("Car_16") },
            new Prop { Name = "sentai/car_c", Src = Car("Car_19") },
            new Prop { Name = "sentai/fountain", Src = new[] { City + "Props/Fountain_03.prefab" } },
        };

        [MenuItem("SmuckoDome/Make the Kart and Sentai map pieces")]
        public static void MapsKart()
        {
            IdyllicKeywords();
            MakeProps(MapPieces);
            KartGround();   // ground pass: surfaces, edge scatter, volcano rock (ThirdPartySetup.MapsKart.Ground.cs)
        }

        /// <summary>Idyllic's Vegetation graph declares URP's own _MAIN_LIGHT_SHADOWS / _CASCADE keywords again (as shader
        /// features), which fails every build with "Keyword ... is duplicated" shader errors. Marked Predefined (URP's own
        /// declaration then serves), in place: the copied pack is ours to fix, like Hovl's materials.</summary>
        static void IdyllicKeywords()
        {
            const string path = Root + "/IdyllicNature/Shader/Vegetation.shadergraph";
            if (!File.Exists(path))
                return;
            string text = File.ReadAllText(path);
            string fixedText = System.Text.RegularExpressions.Regex.Replace(text,
                "(\"m_Name\": \"_MAIN_LIGHT_SHADOWS(_CASCADE)?\",[^{}]*?\"m_KeywordDefinition\": )0", "${1}2");
            if (fixedText == text)
                return;
            File.WriteAllText(path, fixedText);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("ThirdPartySetup: Idyllic Vegetation graph: URP's shadow keywords marked Predefined");
        }
    }
}
