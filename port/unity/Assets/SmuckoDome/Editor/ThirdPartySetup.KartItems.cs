using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// The Kart weapons (2026-12-21, the hooks): real guns from free packs, one prefab per item at
    /// <c>Resources/Models/kart/item/&lt;id&gt;</c> (barrel to +Z). The packs' guns are thin and near-black, made for a hand; on a kart
    /// seen from 7 m they must read at a glance, so each is repainted: its own palette lifted and saturated
    /// (<see cref="Bright"/>), a little of it glowing so it shows in the dark tracks too. Their size is the game's
    /// (Modes/Kart/Items/KartWeaponArt.cs, which also makes a stand-in for each when the pack is missing).
    /// </summary>
    public static partial class ThirdPartySetup
    {
        /// <summary>Fetched with the map packs (ThirdPartySetup.MapsPb.cs): meshes and palettes only.</summary>
        static readonly (string pkg, string take, string from, string dest)[] KartItemPackages =
        {
            ("Low Poly Weapons VOL1.unitypackage", @"^Assets/Low Poly Weapons VOL\.1/(Models/(Bennelli_M4|Uzi|RPG7)\.fbx|Textures_Guns\.png)$", "Assets/Low Poly Weapons VOL.1/", "LowPolyWeaponsVol1"),
            // (wave 2)
            ("Low Poly Weapons VOL1.unitypackage", @"^Assets/Low Poly Weapons VOL\.1/Models/Smoke\.fbx$", "Assets/Low Poly Weapons VOL.1/", "LowPolyWeaponsVol1b"),
            ("Weapons FREE - Low Poly 3D Models Pack.unitypackage", @"^Assets/ithappy/Weapons_FREE/(Meshes/pistol_001\.fbx|Textures/Texture\.png)$", "Assets/ithappy/Weapons_FREE/", "WeaponsFree"),
            ("Low Poly Weapon Series V 1.unitypackage", @"^Assets/Low Poly Weapon Series V 1/(Models/Previous/Grenades/Land Mine_A\.fbx|Texture/Low Poly Weapon\.png)$", "Assets/Low Poly Weapon Series V 1/", "WeaponSeriesV"),
            ("Low Poly Character Series 1 SWAT.unitypackage", @"^Assets/Low Poly Character Series 1_SWAT/(Models/Character_Kits/Ballistic Shield_A\.fbx|Texture/Low Poly Character\.png)$", "Assets/Low Poly Character Series 1_SWAT/", "SwatSeries1"),
            ("Karting Microgame 3D Sample Project.unitypackage", @"^Assets/ModAssets/Models/SpaceProps/Rocket\.fbx$", "Assets/ModAssets/Models/SpaceProps/", "KartingRocket"),
        };

        static readonly Prop[] KartItemProps =
        {
            new Prop { Name = "kart/item/minigun", Src = new[] { "MilitaryFree/Prefabs/Vehicles/Machine_gun_004.prefab" }, Prep = g => Repaint(g, "minigun", null) },
            new Prop { Name = "kart/item/shotgun", Src = new[] { "LowPolyWeaponsVol1/Models/Bennelli_M4.fbx" }, Yaw = 180f, Prep = g => Repaint(g, "guns_vol1", "LowPolyWeaponsVol1/Textures_Guns.png") },
            new Prop { Name = "kart/item/uzis", Src = new[] { "LowPolyWeaponsVol1/Models/Uzi.fbx" }, Yaw = 180f, Prep = g => Repaint(g, "guns_vol1", "LowPolyWeaponsVol1/Textures_Guns.png") },
            new Prop { Name = "kart/item/rpg", Src = new[] { "LowPolyWeaponsVol1/Models/RPG7.fbx" }, Yaw = 180f, Prep = g => Repaint(g, "guns_vol1", "LowPolyWeaponsVol1/Textures_Guns.png") },
            new Prop { Name = "kart/item/mines", Src = new[] { "WeaponSeriesV/Models/Previous/Grenades/Land Mine_A.fbx" }, Prep = g => Repaint(g, "series_v", "WeaponSeriesV/Texture/Low Poly Weapon.png") },
            new Prop { Name = "kart/item/shield", Src = new[] { "SwatSeries1/Models/Character_Kits/Ballistic Shield_A.fbx" }, Prep = g => Repaint(g, "swat", "SwatSeries1/Texture/Low Poly Character.png") },
            new Prop { Name = "kart/item/revolver", Src = new[] { "WeaponsFree/Meshes/pistol_001.fbx" }, Prep = g => Repaint(g, "weapons_free", "WeaponsFree/Textures/Texture.png") },
            new Prop { Name = "kart/item/smoke", Src = new[] { "LowPolyWeaponsVol1b/Models/Smoke.fbx" }, Prep = g => Repaint(g, "guns_vol1", "LowPolyWeaponsVol1/Textures_Guns.png") },
            new Prop { Name = "kart/item/gunship", Src = new[] { "MilitaryFree/Prefabs/Vehicles/Helicopter_001.prefab" }, Prep = g => Repaint(g, "gunship", null) },
            new Prop { Name = "kart/item/tank", Src = new[] { "MilitaryFree/Prefabs/Vehicles/Tank_006.prefab" }, Prep = g => Plain(g, "army", new Color(0.52f, 0.64f, 0.3f)) },
            new Prop { Name = "kart/item/truck", Src = new[] { "MilitaryFree/Prefabs/Vehicles/Hummer_003.prefab" }, Prep = g => Plain(g, "army", new Color(0.52f, 0.64f, 0.3f)) },
            new Prop { Name = "kart/item/police", Src = new[] { "PoliceVehicles/Prefabs/Vehicles/Police/Patrol Car_A.prefab" } },
            new Prop { Name = "kart/item/strapon", Src = new[] { "KartingRocket/Rocket.fbx" } },
        };

        /// <summary>Just these (Run does everything).</summary>
        [MenuItem("SmuckoDome/Make the Kart weapons")]
        public static void KartItemsOnly()
        {
            Fetch();
            KartItems();
            AssetDatabase.SaveAssets();
        }

        static void KartItems()
        {
            MakeProps(KartItemProps);
            foreach (var p in KartItemProps)   // (for tuning: what each is made of)
                if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelsOut + p.Name + ".prefab") is GameObject g)
                    foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                    {
                        var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                        Debug.Log("ThirdPartySetup: kart item " + p.Name + " part " + r.name + " " + r.bounds.center.ToString("0.00") + " " + r.bounds.size.ToString("0.00") + ", "
                            + (mesh != null ? mesh.triangles.Length / 3 : 0) + " tris, " + string.Join("|", Array.ConvertAll(r.sharedMaterials, m => m != null ? m.name : "-")));
                    }
        }

        /// <summary>All of g in one material: palette tex (null: the one it came with), brightened.</summary>
        static void Repaint(GameObject g, string name, string? tex)
        {
            Texture? src = tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/" + tex) : null;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                if (src == null && r.sharedMaterial != null)
                    src = r.sharedMaterial.HasProperty("_BaseMap") && r.sharedMaterial.GetTexture("_BaseMap") is Texture b ? b : r.sharedMaterial.mainTexture;
            if (src == null)
                return;
            var bright = Bright(AssetDatabase.GetAssetPath(src), "kart_" + name);
            var m = LitMat("kart_" + name, Color.white, bright, null, 0.15f, 0.45f, bright, new Color(0.22f, 0.22f, 0.22f));
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    ms[i] = m;
                r.sharedMaterials = ms;
            }
        }

        /// <summary>All of g in one plain color (the army's pieces: their palette, lifted, came out a patchwork; and a tank wears its
        /// driver's color).</summary>
        static void Plain(GameObject g, string name, Color c)
        {
            var m = LitMat("kart_" + name, c, null, null, 0.15f, 0.4f, null, c * 0.12f);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    ms[i] = m;
                r.sharedMaterials = ms;
            }
        }

        /// <summary>A copy of a palette texture with its darks lifted and its colors stronger: gunmetal turns blue steel,
        /// wood turns orange.</summary>
        static Texture2D? Bright(string path, string name)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!File.Exists(path) || !t.LoadImage(File.ReadAllBytes(path)))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var px = t.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                Color.RGBToHSV(px[i], out float h, out float s, out float v);
                v = Mathf.Clamp01(0.3f + 0.7f * Mathf.Pow(v, 0.65f));
                if (s < 0.25f)
                    (h, s) = (0.58f, 0.3f);   // greys: a blue steel that stands out from grey road and grey walls
                else
                    s = Mathf.Clamp01(s * 1.4f);
                var c = Color.HSVToRGB(h, s, v);
                px[i] = new Color(c.r, c.g, c.b, 1f);
            }
            t.SetPixels(px);
            Directory.CreateDirectory(GenDir);
            var dst = GenDir + name + ".png";
            File.WriteAllBytes(dst, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(dst) is TextureImporter ti && (ti.maxTextureSize > 512 || ti.mipmapEnabled))
            {
                ti.maxTextureSize = 512;
                ti.mipmapEnabled = false;   // (a palette: mips would mix its colors)
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }
    }
}
