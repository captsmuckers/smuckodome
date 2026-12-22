using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Map pass 1 (2026-12-20, ThirdPartySetup.MapsPb.cs): real kit pieces and surfaces for Paintball's five maps and Deadline's floor and its street,
    /// over the boxes the levels build in code (Game/World/Dress.cs fits them into the boxes: the colliders don't change).
    /// <see cref="Fetch"/> copies the listed parts of these Asset Store packs in (<see cref="MapPackages"/>; no scenes, demo
    /// scripts or project settings), then <see cref="MapsPb"/> converts their Built-in materials to URP Lit in place, makes the
    /// tiling surfaces (<c>Resources/Models/surface/*.mat</c>) and the pieces (<c>Resources/Models/kit/*</c>, <c>lab/*</c>).
    /// A missing pack makes nothing and the game keeps its boxes.
    /// </summary>
    public static partial class ThirdPartySetup
    {
        /// <summary>The map packs: (file name, the paths to take, the package folder, its folder under Assets/ThirdParty).</summary>
        static readonly (string pkg, string take, string from, string dest)[] MapPackages =
        {
            ("RPGFPS Game Assets for PCMobile Industrial Set v20.unitypackage",
                @"^Assets/RPG_FPS_game_assets_industrial/(?!Map_v1|Assets_showcase|Particles/|Textures/Skyboxes/)", "Assets/RPG_FPS_game_assets_industrial/", "IndustrialSet"),
            ("Sci-Fi Construction Kit Modular.unitypackage", @"^Assets/SciFi Warehouse Kit/(Art|Prefabs)/", "Assets/SciFi Warehouse Kit/", "SciFiWarehouse"),
            ("Low Poly Vehicle Series 1 Police.unitypackage", @"^Assets/Low Poly Vehicle Series 1_Police/(Materials|Models|Prefabs|Texture)/", "Assets/Low Poly Vehicle Series 1_Police/", "PoliceVehicles"),
            ("Free Pack - Weapon Crate.unitypackage", @"^Assets/PolyOne/Weapon Crate/(Materials|Model|Prefabs|Texture)/", "Assets/PolyOne/Weapon Crate/", "WeaponCrate"),
            ("Military FREE - Low Poly 3D Models Pack.unitypackage", @"^Assets/ithappy/Military_Free/(Materials|Meshes|Prefabs|Textures)/", "Assets/ithappy/Military_Free/", "MilitaryFree"),
        };

        /// <summary>Fetch's copy of the map packs, both passes (this file's and ThirdPartySetup.MapsKart.cs's
        /// <see cref="KartMapPackages"/>; same rules as <see cref="Packages"/>).</summary>
        static int FetchMapPacks(string root)
        {
            int n = 0;
            foreach (var (pkg, take, from, dest) in MapPackages.Concat(KartMapPackages).Concat(KartItemPackages))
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

        const string Ind = "IndustrialSet/";
        const string Sci = "SciFiWarehouse/Prefabs/";
        const string Pol = "PoliceVehicles/Prefabs/";
        const string Mil = "MilitaryFree/Prefabs/";

        /// <summary>The pieces. Wall-like pieces have their long side on X (Dress.Tile lays them along a box); everything faces +Z.</summary>
        static readonly Prop[] MapProps =
        {
            // Industrial Set (Dmitrii Kutsenko): the container yard, concrete, the street's junk
            new Prop { Name = "kit/container", Src = new[] { Ind + "Containers/Cargo_container_v1/Cargo_container_v1_LD1close.prefab" } },
            new Prop { Name = "kit/container_open", Src = new[] { Ind + "Containers/Cargo_container_v1/Cargo_container_v1_LD1open.prefab" } },
            new Prop { Name = "kit/concrete_fence", Src = new[] { Ind + "Fences/Concrete_fences/Concrete_fence_v2/Concrete_fence_v2_S.prefab" } },
            new Prop { Name = "kit/concrete_panel", Src = new[] { Ind + "Fences/Concrete_fences/Concrete_fence_v1/Concrete_fence_v1_s1.prefab" } },
            new Prop { Name = "kit/concrete_low", Src = new[] { Ind + "Fences/Concrete_fences/UNIConcrete_fences/UNIConcrete_fence_v1_s.prefab" } },
            new Prop { Name = "kit/jersey_barrier", Src = new[] { Ind + "Fences/Road_blocks/Road_block_v1/Road_block_v1.prefab" } },
            new Prop { Name = "kit/dumpster", Src = new[] { Ind + "Dumpsters/Dumpsters_v1/Dumpsters_v1_garbadge.prefab" } },
            new Prop { Name = "kit/barrel", Src = new[] { Ind + "Barrels/Barrel_v1/Barrel_v1_LD1.prefab" } },
            new Prop { Name = "kit/drum", Src = new[] { Ind + "Barrels/Barrel_v2/Barrel_v2_single.prefab" } },
            new Prop { Name = "kit/drum_b", Src = new[] { Ind + "Barrels/Barrel_v3/Barrel_v3_single.prefab" } },
            new Prop { Name = "kit/drums", Src = new[] { Ind + "Barrels/Barrel_v2/Barrel_v2_quadro.prefab" } },
            new Prop { Name = "kit/pallet", Src = new[] { Ind + "Other_props/Palets/Palet_v1/Palet_v1_single.prefab" } },
            new Prop { Name = "kit/pallets", Src = new[] { Ind + "Other_props/Palets/Palet_v1/Palet_v1_set.prefab" } },
            new Prop { Name = "kit/bags_pallet", Src = new[] { Ind + "Other_props/Palets/Bags_on_pallet_v1/Bags_on_pallet_v1_1.prefab" } },
            new Prop { Name = "kit/wood_crate", Src = new[] { Ind + "Boxes/Wooden_box_v1/Wooden_box_v1_LD1.prefab" } },
            new Prop { Name = "kit/wood_crate_sq", Src = new[] { Ind + "Boxes/Wooden_box_v1/Wooden_box_v1_LD1square.prefab" } },
            new Prop { Name = "kit/generator", Src = new[] { Ind + "Other_props/Generators/Generator_v1/Generator_v1.prefab" } },
            new Prop { Name = "kit/electric_box", Src = new[] { Ind + "Other_props/Electric_box/Electric_box_v1/Electric_box_v1.prefab" } },
            new Prop { Name = "kit/electric_box_b", Src = new[] { Ind + "Other_props/Electric_box/Electric_box_v2/Electric_box_v2.prefab" } },
            new Prop { Name = "kit/ac_unit", Src = new[] { Ind + "Other_props/Conditioners/Conditioner_v1/Conditioner_v1.prefab" } },
            new Prop { Name = "kit/oil_tank", Src = new[] { Ind + "Oil_tanks/Oil_tank_v1/Oil_tank_v1.prefab" } },
            new Prop { Name = "kit/pipe", Src = new[] { Ind + "Other_props/Pipes/Industrial_pipes/Industrial_pipe_v1/Industrial_pipe_v1.prefab" } },
            new Prop { Name = "kit/hangar", Src = new[] { Ind + "Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_basic.prefab" } },
            new Prop { Name = "kit/hangar_b", Src = new[] { Ind + "Buildings/Industrial/Hangars/Hangar_v3/Hangar_v3_basic.prefab" } },
            new Prop { Name = "kit/shed", Src = new[] { Ind + "Buildings/Industrial/Hangars/Hangar_v2/Hangar_v2_outbuilding.prefab" } },
            // Low Poly Vehicle Series 1 Police (CASTLE BRAVO)
            new Prop { Name = "kit/police_car", Src = new[] { Pol + "Vehicles/Police/Patrol Car_A.prefab" } },
            new Prop { Name = "kit/police_interceptor", Src = new[] { Pol + "Vehicles/Police/Interceptor Car_A.prefab" } },
            new Prop { Name = "kit/police_command", Src = new[] { Pol + "Vehicles/Police/Command Car_A.prefab" } },
            new Prop { Name = "kit/police_bike", Src = new[] { Pol + "Vehicles/Police/Motocycle_A.prefab" } },
            new Prop { Name = "kit/police_barricade", Src = new[] { Pol + "Items/Police Barricade_A.prefab" } },
            new Prop { Name = "kit/police_fence", Src = new[] { Pol + "Items/Fence_A.prefab" } },
            new Prop { Name = "kit/police_fence_b", Src = new[] { Pol + "Items/Fence_B.prefab" } },
            new Prop { Name = "kit/cone", Src = new[] { Pol + "Items/Road Cone_A.prefab" } },
            // Free Pack - Weapon Crate (PolyOne Studio)
            new Prop { Name = "kit/weapon_crate", Src = new[] { "WeaponCrate/Prefabs/SM_WeaponCrate_01.prefab" } },
            new Prop { Name = "kit/weapon_crate_b", Src = new[] { "WeaponCrate/Prefabs/SM_WeaponCrate_02.prefab" } },
            new Prop { Name = "kit/weapon_crate_c", Src = new[] { "WeaponCrate/Prefabs/SM_WeaponCrate_03.prefab" } },
            new Prop { Name = "kit/weapon_crate_d", Src = new[] { "WeaponCrate/Prefabs/SM_WeaponCrate_04.prefab" } },
            new Prop { Name = "kit/weapon_crate_e", Src = new[] { "WeaponCrate/Prefabs/SM_WeaponCrate_05.prefab" } },
            // Military FREE (ithappy): the airsoft field's sandbags, tyres, the watchtower
            new Prop { Name = "kit/sandbags", Src = new[] { Mil + "Decorations/Barrier_004.prefab" } },
            new Prop { Name = "kit/sandbags_b", Src = new[] { Mil + "Decorations/Barrier_006.prefab" } },
            new Prop { Name = "kit/barrier_c", Src = new[] { Mil + "Decorations/Barrier_007.prefab" } },
            new Prop { Name = "kit/barrier_d", Src = new[] { Mil + "Decorations/Barrier_008.prefab" } },
            new Prop { Name = "kit/barrier_e", Src = new[] { Mil + "Decorations/Barrier_009.prefab" } },
            new Prop { Name = "kit/barrier_f", Src = new[] { Mil + "Decorations/Barrier_015.prefab" } },
            new Prop { Name = "kit/tire", Src = new[] { Mil + "Decorations/Tire_001.prefab" } },
            new Prop { Name = "kit/tires", Src = new[] { Mil + "Decorations/Tires_001.prefab" } },
            new Prop { Name = "kit/mil_crate", Src = new[] { Mil + "Decorations/Box_003.prefab" } },
            new Prop { Name = "kit/mil_crate_b", Src = new[] { Mil + "Decorations/Box_005.prefab" } },
            new Prop { Name = "kit/mil_crate_c", Src = new[] { Mil + "Decorations/Box_022.prefab" } },
            new Prop { Name = "kit/watchtower", Src = new[] { Mil + "Buildings/Tower_003.prefab" } },
            new Prop { Name = "kit/tent", Src = new[] { Mil + "Buildings/Tent_002.prefab" } },
            new Prop { Name = "kit/target", Src = new[] { Mil + "Decorations/Target_001.prefab" } },
            new Prop { Name = "kit/hedgehog", Src = new[] { Mil + "Decorations/Hedgehog_001.prefab" } },
            new Prop { Name = "kit/hummer", Src = new[] { Mil + "Vehicles/Hummer_003.prefab" } },
            // Sci-Fi Construction Kit Modular (Sickhead Games): Deadline's lab and warehouse
            new Prop { Name = "lab/shelves", Src = new[] { Sci + "Props/Shelves/Shelf Variation 01.prefab" } },
            new Prop { Name = "lab/shelves_b", Src = new[] { Sci + "Props/Shelves/Shelf Variation 03.prefab" } },
            new Prop { Name = "lab/shelves_c", Src = new[] { Sci + "Props/Shelves/Shelf Variation 05.prefab" } },
            new Prop { Name = "lab/shelves_empty", Src = new[] { Sci + "Props/Shelves/Shelves Empty.prefab" } },
            new Prop { Name = "lab/crate_long", Src = new[] { Sci + "Props/Crates Barrels Pallets/Crate Long.prefab" } },
            new Prop { Name = "lab/crate_short", Src = new[] { Sci + "Props/Crates Barrels Pallets/Crate Short.prefab" } },
            new Prop { Name = "lab/barrel", Src = new[] { Sci + "Props/Crates Barrels Pallets/Barrel.prefab" } },
            new Prop { Name = "lab/pallet_load", Src = new[] { Sci + "Props/Crates Barrels Pallets/Pallet Variations/Pallet Variation 01.prefab" } },
            new Prop { Name = "lab/pallet_load_b", Src = new[] { Sci + "Props/Crates Barrels Pallets/Pallet Variations/Pallet Variation 04.prefab" } },
            new Prop { Name = "lab/cart", Src = new[] { Sci + "Props/Misc Props/Cart.prefab" } },
            new Prop { Name = "lab/extinguisher", Src = new[] { Sci + "Props/Misc Props/Fire Extinguisher.prefab" } },
            new Prop { Name = "lab/garbage_bin", Src = new[] { Sci + "Props/Misc Props/Garbage Bin.prefab" } },
            new Prop { Name = "lab/security_cam", Src = new[] { Sci + "Props/Misc Props/Security Cam.prefab" } },
            new Prop { Name = "lab/wall_light", Src = new[] { Sci + "Props/Misc Props/Wall Light.prefab" } },
            new Prop { Name = "lab/hanging_light", Src = new[] { Sci + "Props/Misc Props/Hanging Light.prefab" } },
            new Prop { Name = "lab/exit_sign", Src = new[] { Sci + "Structures/Structure Props/Exit Sign.prefab" } },
            new Prop { Name = "lab/fusebox", Src = new[] { Sci + "Structures/Structure Props/Fusebox 01.prefab" } },
            new Prop { Name = "lab/fusebox_b", Src = new[] { Sci + "Structures/Structure Props/Fusebox 02.prefab" } },
            new Prop { Name = "lab/duct", Src = new[] { Sci + "Props/Ducts/Duct Straight.prefab" } },
            new Prop { Name = "lab/pipes", Src = new[] { Sci + "Structures/Structure Props/Pipes 01.prefab" } },
            new Prop { Name = "lab/pillar", Src = new[] { Sci + "Structures/Pillars and Beams/Pillar.prefab" } },
            new Prop { Name = "lab/wall_support", Src = new[] { Sci + "Structures/Pillars and Beams/Wall Support.prefab" } },
            new Prop { Name = "lab/wall_door", Src = new[] { Sci + "Structures/Walls/Wall DoorClosed.prefab" } },
            new Prop { Name = "lab/bay_door", Src = new[] { Sci + "Structures/Walls/Wall BayDoor.prefab" } },
            new Prop { Name = "lab/wall_plain", Src = new[] { Sci + "Structures/Walls/Wall Plain.prefab" } },
            new Prop { Name = "lab/wall_window", Src = new[] { Sci + "Structures/Walls/Wall Window.prefab" } },
            new Prop { Name = "lab/floor_tile", Src = new[] { Sci + "Structures/Floor/Floor Tile 01.prefab" } },
            new Prop { Name = "lab/catwalk", Src = new[] { Sci + "Structures/Catwalk/Catwalk Long Rails.prefab" } },
        };

        /// <summary>The surfaces: (name, texture under Assets/ThirdParty, its normal map or null, smoothness, cutout). Colours: <see cref="SurfaceTint"/>.</summary>
        static readonly (string name, string tex, string? normal, float smooth, bool cutout)[] MapSurfaces =
        {
            ("grass", Ind + "Textures/Grass/Grass_v1.tga", null, 0.05f, false),
            ("asphalt", Ind + "Textures/Asphalt/Seamless_asphalt_v1/Seamless_asphalt_v1.tga", null, 0.12f, false),
            ("road", Ind + "Textures/Asphalt/Road_with_pavements_v1/Road_with_pavements_v1.tga", null, 0.12f, false),
            ("concrete", Ind + "Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v1/UNIConcrete_wall_v1.tga", null, 0.1f, false),
            ("concrete_b", Ind + "Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v2/UNIConcrete_wall_v2.tga", null, 0.1f, false),
            ("concrete_c", Ind + "Textures/Concrete_wall/UNIConcrete_walls/UNIConcrete_wall_v3/UNIConcrete_wall_v3.tga", null, 0.1f, false),
            ("chainlink", Ind + "Textures/Transparent/Lattice/Lattice_v1/Lattice_v1.png", null, 0.3f, true),
            ("floor_tile", "SciFiWarehouse/Art/Textures/floor_tile_a.png", "SciFiWarehouse/Art/Textures/floor_tile_n.png", 0.3f, false),
            ("grating", "SciFiWarehouse/Art/Textures/walkway_a.png", "SciFiWarehouse/Art/Textures/walkway_n.png", 0.35f, false),
            ("ceiling_tiles", "SciFiWarehouse/Art/Textures/ceiling_tiles_a.png", "SciFiWarehouse/Art/Textures/ceiling_tiles_n.png", 0.2f, false),
        };

        /// <summary>Base colours over the textures: the Industrial Set's grass is a dry olive (it drew near black under the
        /// game's exposure): lifted to a field green; its asphalt a little lighter.</summary>
        static readonly Dictionary<string, Color> SurfaceTint = new Dictionary<string, Color>
        {
            ["grass"] = new Color(1.55f, 2.0f, 1.05f),
            ["asphalt"] = new Color(1.35f, 1.35f, 1.35f),
            ["road"] = new Color(1.3f, 1.3f, 1.3f),
        };

        /// <summary>Packs made for the Built-in pipeline whose materials become URP Lit in place (the Industrial Set's are Legacy
        /// Bumped Specular: they get the metallic workflow, smoothness from the albedo's alpha, a gloss that suits grime).</summary>
        static readonly string[] MapBuiltInPacks = { "IndustrialSet", "SciFiWarehouse", "PoliceVehicles" };

        static void MapsPb()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var dir in MapBuiltInPacks)
            {
                if (!AssetDatabase.IsValidFolder(Root + "/" + dir))
                    continue;
                foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Root + "/" + dir }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                    if (m == null || m.shader == lit || m.shader == null)
                        continue;
                    var sn = m.shader.name;
                    if (!(sn.StartsWith("Standard", StringComparison.Ordinal) || sn.StartsWith("Legacy", StringComparison.Ordinal) || sn.Contains("InternalErrorShader")
                        || sn.StartsWith("Transparent", StringComparison.Ordinal) || sn.StartsWith("Bumped", StringComparison.Ordinal) || sn.StartsWith("Diffuse", StringComparison.Ordinal)
                        || sn.StartsWith("Specular", StringComparison.Ordinal) || sn.StartsWith("Mobile", StringComparison.Ordinal)))
                        continue;
                    bool legacy = !sn.StartsWith("Standard", StringComparison.Ordinal);
                    bool cut = sn.Contains("Cutout");
                    Debug.Log("ThirdPartySetup: " + dir + " material " + m.name + " (" + sn + ") -> URP Lit");
                    ToUrp(m, lit);
                    if (legacy)
                        Grime(m, cut);
                }
            }
            AssetDatabase.SaveAssets();
            MapSurfacesMake();
            MakeProps(MapProps);
        }

        /// <summary>A converted Legacy material: metallic workflow, not metal, smoothness from the albedo's alpha (the old
        /// specular mask) at most 0.3; cutout kept.</summary>
        static void Grime(Material m, bool cutout)
        {
            m.SetFloat("_WorkflowMode", 1f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.3f);
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_ZWrite", 1f);
            m.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            m.SetColor("_SpecColor", Color.black);
            m.renderQueue = -1;
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(m);
        }

        static void MapSurfacesMake()
        {
            var dir = ModelsOut + "surface/";
            foreach (var (name, tex, normal, smooth, cutout) in MapSurfaces)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/" + tex);
                if (t == null)
                {
                    Debug.Log("ThirdPartySetup: surface " + name + ": no " + tex + "; boxes keep their colour");
                    continue;
                }
                Texture2D? n = null;
                if (normal != null)
                {
                    var np = Root + "/" + normal;
                    if (AssetImporter.GetAtPath(np) is TextureImporter ni && ni.textureType != TextureImporterType.NormalMap)
                    {
                        ni.textureType = TextureImporterType.NormalMap;
                        ni.SaveAndReimport();
                    }
                    n = AssetDatabase.LoadAssetAtPath<Texture2D>(np);
                }
                if (AssetImporter.GetAtPath(Root + "/" + tex) is TextureImporter ti && (ti.wrapMode != TextureWrapMode.Repeat || ti.anisoLevel < 4))
                {
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.anisoLevel = 8;
                    ti.SaveAndReimport();
                }
                Directory.CreateDirectory(dir);
                var path = dir + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, path);
                }
                m.SetColor("_BaseColor", SurfaceTint.TryGetValue(name, out var tint) ? tint : Color.white);
                m.SetTexture("_BaseMap", t);
                m.SetTexture("_BumpMap", n);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.SetFloat("_Surface", 0f);
                m.SetFloat("_AlphaClip", cutout ? 1f : 0f);
                m.SetFloat("_Cutoff", 0.5f);
                m.SetFloat("_Cull", cutout ? 0f : 2f);
                BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
                EditorUtility.SetDirty(m);
                Debug.Log("ThirdPartySetup: surface " + name + " <- " + tex);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
