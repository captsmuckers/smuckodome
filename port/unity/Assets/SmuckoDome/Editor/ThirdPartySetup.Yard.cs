using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// THE YARD (2026-12-23): the roadhouse's back lot. The yard is built by several hands, so each area has a file of its own with
    /// its packages (taken out of the Asset Store cache like the maps' <c>MapPackages</c>), its pieces
    /// (<c>Resources/Models/yard/*</c>) and what else it makes: YardLot, YardGarage, YardToys, YardGames. The free models all of them
    /// may use are in <see cref="YardZips"/>.
    /// </summary>
    public static partial class ThirdPartySetup
    {
        /// <summary>Free models from the downloads folder (tools/yard_models.sh gets them): (zip, folder under Assets/ThirdParty).</summary>
        static readonly (string zip, string dest)[] YardZips =
        {
            ("barrel_stove_1k.gltf.zip", "PolyHaven/barrel_stove"),
            ("stone_fire_pit_1k.gltf.zip", "PolyHaven/stone_fire_pit"),
            ("plastic_monobloc_chair_01_1k.gltf.zip", "PolyHaven/plastic_monobloc_chair_01"),
            ("outdoor_table_chair_set_01_1k.gltf.zip", "PolyHaven/outdoor_table_chair_set_01"),
            ("wooden_picnic_table_1k.gltf.zip", "PolyHaven/wooden_picnic_table"),
            ("boombox_1k.gltf.zip", "PolyHaven/boombox"),
            ("metal_trash_can_1k.gltf.zip", "PolyHaven/metal_trash_can"),
            ("cardboard_box_01_1k.gltf.zip", "PolyHaven/cardboard_box_01"),
            ("metal_tool_chest_1k.gltf.zip", "PolyHaven/metal_tool_chest"),
            ("standing_chalkboard_01_1k.gltf.zip", "PolyHaven/standing_chalkboard_01"),
            ("can_rusted_1k.gltf.zip", "PolyHaven/can_rusted"),
            ("propane_tank_1k.gltf.zip", "PolyHaven/propane_tank"),
            ("old_tyre_1k.gltf.zip", "PolyHaven/old_tyre"),
            ("painted_wooden_bench_1k.gltf.zip", "PolyHaven/painted_wooden_bench"),
            ("trashbag_1k.gltf.zip", "PolyHaven/trashbag"),
            ("hand_truck_1k.gltf.zip", "PolyHaven/hand_truck"),
            ("ornate_mirror_01_1k.gltf.zip", "PolyHaven/ornate_mirror_01"),
            ("hanging_industrial_lamp_1k.gltf.zip", "PolyHaven/hanging_industrial_lamp"),
            ("caged_hanging_light_1k.gltf.zip", "PolyHaven/caged_hanging_light"),
            ("security_light_1k.gltf.zip", "PolyHaven/security_light"),
            ("portable_generator_1k.gltf.zip", "PolyHaven/portable_generator"),
            ("plastic_crate_01_1k.gltf.zip", "PolyHaven/plastic_crate_01"),
            ("plastic_crate_02_1k.gltf.zip", "PolyHaven/plastic_crate_02"),
            ("wine_barrel_01_1k.gltf.zip", "PolyHaven/wine_barrel_01"),
            ("wooden_barrels_01_1k.gltf.zip", "PolyHaven/wooden_barrels_01"),
            ("tool_cart_1k.gltf.zip", "PolyHaven/tool_cart"),
            ("metal_stool_01_1k.gltf.zip", "PolyHaven/metal_stool_01"),
            ("industrial_wall_lamp_1k.gltf.zip", "PolyHaven/industrial_wall_lamp"),
            ("spray_paint_bottles_1k.gltf.zip", "PolyHaven/spray_paint_bottles"),
            ("wheelchair_01_1k.gltf.zip", "PolyHaven/wheelchair_01"),
            ("sofa_03_1k.gltf.zip", "PolyHaven/sofa_03"),
        };

        /// <summary>A Poly Haven model as <c>yard/name</c>: the whole file, or only the named nodes of it.</summary>
        static Prop Free(string name, string id, params string[] nodes) => new Prop
        {
            Name = "yard/" + name, Src = new[] { "PolyHaven/" + id + "/" + id + "_1k.gltf" },
            Prep = g => { if (nodes.Length > 0) Keep(g, nodes); FarMeshes(g, name); },
        };

        /// <summary>The free models anyone may place (each looked at in the yard's own light: yard_stock/free_models.png).</summary>
        static readonly Prop[] YardFreeProps =
        {
            Free("barrel_stove", "barrel_stove"),
            Free("fire_pit", "stone_fire_pit"),
            Free("plastic_chair", "plastic_monobloc_chair_01"),
            Free("picnic_table", "wooden_picnic_table"),
            Free("boombox", "boombox"),
            Free("cardboard_box", "cardboard_box_01"),
            Free("tool_chest", "metal_tool_chest"),
            Free("chalkboard", "standing_chalkboard_01"),
            Free("can", "can_rusted"),
            Free("propane", "propane_tank"),
            Free("tyre", "old_tyre"),
            Free("bench", "painted_wooden_bench"),
            Free("trashbag", "trashbag"),
            Free("hand_truck", "hand_truck"),
            Free("mirror", "ornate_mirror_01"),
            Free("lamp_industrial", "hanging_industrial_lamp"),
            Free("lamp_caged", "caged_hanging_light"),
            Free("security_light", "security_light"),
            Free("generator", "portable_generator"),
            Free("beer_crate_a", "plastic_crate_01"),
            Free("beer_crate_b", "plastic_crate_02"),
            Free("wine_barrel", "wine_barrel_01"),
            Free("tool_cart", "tool_cart"),
            Free("metal_stool", "metal_stool_01"),
            Free("wall_lamp", "industrial_wall_lamp"),
            Free("wheelchair", "wheelchair_01"),
            Free("sofa", "sofa_03"),
            Free("table", "outdoor_table_chair_set_01", "outdoor_table_chair_set_01_table"),
            Free("folding_chair", "outdoor_table_chair_set_01", "outdoor_table_chair_set_01_chair_01"),
            Free("trash_can", "metal_trash_can", "metal_trash_can", "metal_trash_can_lid", "metal_trash_can_handle_left", "metal_trash_can_handle_right"),
            Free("trash_can_rust", "metal_trash_can", "metal_trash_can_rust", "metal_trash_can_rust_lid", "metal_trash_can_rust_handle_left", "metal_trash_can_rust_handle_right"),
            Free("barrel_old", "wooden_barrels_01", "wooden_barrels_01_barrel01"),
            Free("spray_can", "spray_paint_bottles", "spray_paint_bottles_dirty"),
        };

        /// <summary>Scanned models have ten thousand triangles in a stool: a copy of each mesh that carries its own coarser versions,
        /// which Unity picks by the size on the screen (Mesh LOD).</summary>
        static void FarMeshes(GameObject g, string name)
        {
            Directory.CreateDirectory(GenDir + "yard");
            foreach (var f in g.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || f.sharedMesh.vertexCount < 600)
                    continue;
                var path = GenDir + "yard/" + name + "_" + f.name + ".asset";
                AssetDatabase.DeleteAsset(path);
                var m = Object.Instantiate(f.sharedMesh);
                m.name = f.sharedMesh.name;
                MeshLodUtility.GenerateMeshLods(m, -1);
                AssetDatabase.CreateAsset(m, path);
                f.sharedMesh = m;
            }
        }

        static int FetchYard(string root)
        {
            int n = 0;
            foreach (var (zip, dest) in YardZips)
            {
                var to = Path.Combine(root, dest);
                if (Directory.Exists(to))
                    continue;
                if (!(FindSource(zip) is string src))
                {
                    Debug.Log("ThirdPartySetup: no " + zip + " on this machine (tools/yard_models.sh)");
                    continue;
                }
                ZipFile.ExtractToDirectory(src, to);
                n++;
            }
            foreach (var (pkg, take, from, dest) in YardLotPackages.Concat(YardGaragePackages).Concat(YardToysPackages).Concat(YardGamesPackages))
            {
                var to = Path.Combine(root, dest);
                if (Directory.Exists(to))
                    continue;
                if (!(FindSource(pkg) is string src))
                {
                    Debug.Log("ThirdPartySetup: no " + pkg + " on this machine (" + StoreCache + ")");
                    continue;
                }
                Debug.Log("ThirdPartySetup: " + src + " -> " + to + " (" + UnpackPackage(src, new Regex(take), from, to) + " files)");
                n++;
            }
            return n;
        }

        /// <summary>A Built-in pack's Standard materials become URP Lit in place.</summary>
        static void YardToUrp(IEnumerable<string> folders)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var dir in folders.Distinct().Where(d => AssetDatabase.IsValidFolder(Root + "/" + d)))
                foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Root + "/" + dir }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                    if (m != null && m.shader != null && (m.shader.name.StartsWith("Standard", System.StringComparison.Ordinal) || m.shader.name.StartsWith("Legacy", System.StringComparison.Ordinal)))
                        ToUrp(m, lit);
                }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("SmuckoDome/Make the yard's pieces")]
        public static void YardPieces()
        {
            YardToUrp(YardLotPackages.Concat(YardGaragePackages).Concat(YardToysPackages).Concat(YardGamesPackages).Select(p => p.dest));
            MakeProps(YardFreeProps);
            YardLot();
            YardGarage();
            YardToys();
            YardGames();
        }
    }
}
