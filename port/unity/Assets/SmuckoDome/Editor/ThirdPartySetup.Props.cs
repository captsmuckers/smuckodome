using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Import pass 1 (2026-12-19), the prefabs: real models for props that were code-made boxes, from the sources
    /// <see cref="Fetch"/> copied in. One prefab per name the game asks for, <c>Resources/Models/&lt;group&gt;/&lt;name&gt;.prefab</c>,
    /// upright and facing +Z (the game fits it into its box), no colliders or scripts (the game's own shapes collide). A
    /// missing source makes nothing and the game keeps its box.
    /// </summary>
    public static partial class ThirdPartySetup
    {
        const string ModelsOut = Root + "/Resources/Models/";

        /// <summary>One prop: the model name, its source files (paths under Assets/ThirdParty; several are put together at
        /// their own origins), the yaw that turns its front to +Z, and an optional clean-up of the instance.</summary>
        sealed class Prop
        {
            public string Name = "";
            public string[] Src = Array.Empty<string>();
            public float Yaw;
            public Action<GameObject>? Prep;
        }

        /// <summary>The props (chosen 2026-12-19 from the candidates in pc_run and the store cache; see the README):</summary>
        static readonly Prop[] Props1 =
        {
            // LILITH'S: the 1950s diner's Wurlitzer-style "Starlane" jukebox (it glows: the casino's mood), the traditional
            // pool table (balls and cues on it) with its green-shaded lamp as its own piece, Poly Haven's dartboard
            new Prop { Name = "bar/jukebox", Src = new[] { "DinerInterior/Prefabs/SM_F14_Jukebox_Starlane_40.prefab" } },
            new Prop { Name = "bar/pool_table", Src = new[] { PoolSrc }, Prep = g => { Keep(g, "pooltable_low", "pool_cue", "billiard_ball"); PoolMats(g); } },
            new Prop { Name = "bar/pool_lamp", Src = new[] { PoolSrc }, Prep = g => { Keep(g, "ceiling_light_low"); PoolMats(g); } },
            new Prop { Name = "bar/dartboard", Src = new[] { "PolyHaven/dartboard/dartboard_4k.gltf" }, Yaw = 180f },
            // the casino's tables: the half-moon blackjack table, its curve to the players (-Z); the roulette table's body only
            // (its own 37-number layout and wheel don't match the game's 19-pocket roulette: the game's felt and wheel stay)
            new Prop { Name = "casino/blackjack_table", Src = new[] { "Sketchfab/blackjack_table/scene.gltf" }, Yaw = 180f },
            new Prop { Name = "casino/roulette_table", Src = new[] { "Sketchfab/roulette_table/scene.gltf" }, Prep = g => { RouletteBody(g); RouletteMats(g); } },
            // Kart: the Karting Microgame's classic kart (cartoony; separate wheels), front to +X (the kart data's model_yaw 90)
            new Prop { Name = "car/gokart", Src = new[] { KartingDir + "Models/Kart_Classic/KartClassic_Body.fbx", KartingDir + "Models/Kart_Classic/KartClassic_Wheels.fbx" },
                Yaw = 90f, Prep = KartingKart },
        };

        const string PoolSrc = "Sketchfab/pool_table_traditional/scene.gltf";
        const string KartingDir = "KartingMicrogame/Art/";

        /// <summary>Only the named nodes (and what's under them) of a model with several things in one file.</summary>
        static void Keep(GameObject g, params string[] names)
        {
            var keep = new HashSet<Transform>();
            foreach (var t in g.GetComponentsInChildren<Transform>(true))
                foreach (var n in names)
                    if (t.name == n || t.name.StartsWith(n, StringComparison.Ordinal) && n == "billiard_ball")
                        foreach (var c in t.GetComponentsInChildren<Transform>(true))
                        {
                            keep.Add(c);
                            for (var u = c.parent; u != null; u = u.parent)
                                keep.Add(u);
                        }
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                if (!keep.Contains(r.transform))
                    UnityEngine.Object.DestroyImmediate(r.gameObject);
        }

        /// <summary>The roulette table without its wheel (polySurface2555-2573 but 2558, the table) and its printed layout (the
        /// felt's decals on 2558).</summary>
        static void RouletteBody(GameObject g)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var n = r.name;
                int k = n.StartsWith("polySurface", StringComparison.Ordinal) && n.Length >= 15 && int.TryParse(n.Substring(11, 4), out var v) ? v : 0;
                if (k >= 2555 && k <= 2573 && k != 2558 || n.Contains("lambert22") || n.Contains("lambert7") || n.Contains("aiStandardSurface53") || n.Contains("phong6"))
                    UnityEngine.Object.DestroyImmediate(r.gameObject);
            }
        }

        const string GenDir = Root + "/Generated/";

        /// <summary>A URP Lit material made here (Assets/ThirdParty/Generated, git-ignored), for glTF materials that don't
        /// suit the casino as imported (glTFast keeps the source's alpha blend, transmission, clear coat and mirror metals).</summary>
        static Material LitMat(string name, Color col, Texture? baseMap, Texture? normal, float metal, float smooth, Texture? emit = null, Color emitCol = default)
        {
            Directory.CreateDirectory(GenDir);
            var path = GenDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", col);
            m.SetTexture("_BaseMap", baseMap);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            m.SetTexture("_EmissionMap", emit);
            m.SetColor("_EmissionColor", emitCol);
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Cull", 2f);
            m.globalIlluminationFlags = emit != null ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            BaseShaderGUI.SetMaterialKeywords(m, LitGUI.SetMaterialKeywords);
            if (emit != null)
                m.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A texture next to a glTF file (its textures/ folder), or null; normal maps get the normal-map import.</summary>
        static Texture2D? Tex(string dir, string file, bool normal = false)
        {
            var path = Root + "/" + dir + "/textures/" + file;
            if (normal && AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Every material slot whose (glTF) material name is in map gets the given material.</summary>
        static void Swap(GameObject g, Dictionary<string, Material> map)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i] != null && map.TryGetValue(ms[i].name, out var to))
                    {
                        Debug.Log("ThirdPartySetup: " + r.name + " material " + ms[i].name + " -> " + to.name);
                        ms[i] = to;
                    }
                r.sharedMaterials = ms;
            }
        }

        /// <summary>The pool table's wood-and-felt material is alpha-blended with full transmission in the source (it drew
        /// as see-through glass): opaque Lit with its colour and normal maps. The lamp: its dark green shade a little lighter (it sank into the dark room), its diffuser glowing.</summary>
        static void PoolMats(GameObject g)
        {
            const string d = "Sketchfab/pool_table_traditional";
            Swap(g, new Dictionary<string, Material>
            {
                ["pool_table_mat"] = LitMat("pool_table", Color.white, Tex(d, "pool_table_mat_baseColor.png"), Tex(d, "pool_table_mat_normal.png", true), 0f, 0.35f),
                ["light_mat"] = LitMat("pool_lamp", new Color(1.6f, 1.6f, 1.6f), Tex(d, "light_mat_baseColor.png"), null, 0f, 0.55f, Tex(d, "light_mat_emissive.png"), Color.white * 1.2f),
            });
        }

        /// <summary>The roulette table's body is a mirror (metallic, roughness 0, clear coat) in the source: dark polished wood,
        /// and brass for the rail and the legs.</summary>
        static void RouletteMats(GameObject g)
        {
            var brass = LitMat("roulette_brass", new Color(0.85f, 0.65f, 0.3f), null, null, 1f, 0.6f);
            Swap(g, new Dictionary<string, Material>
            {
                ["phong5"] = LitMat("roulette_wood", new Color(0.2f, 0.09f, 0.04f), null, null, 0f, 0.6f),
                ["phong7"] = brass,
                ["phong10"] = brass,
            });
        }

        /// <summary>The Karting Microgame kart: its FBX files point at a material the sample doesn't ship (its prefab sets
        /// them), so the body and wheel materials go on by part. The body is "tint_body" (the vehicle's colour goes on it);
        /// each wheel gets a pivot at its centre, "wheel_fl / fr / rl / rr" (the vehicle spins them, and turns the front
        /// ones with its steering), and "seat" marks where a seated rider's centre goes (Game/Entities/VehicleLook.cs).</summary>
        static void KartingKart(GameObject g)
        {
            const string dir = Root + "/" + KartingDir + "Materials/Kart_Classic/";
            var body = AssetDatabase.LoadAssetAtPath<Material>(dir + "KartBody.mat");
            var wheels = AssetDatabase.LoadAssetAtPath<Material>(dir + "KartWheels.mat");
            // the body is skinned (the sample's idle bounce): a plain mesh here, so its bounds are the kart's (a skinned
            // renderer's bounds are its animation box, 1.4 m tall) and nothing animates it
            foreach (var smr in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var go = smr.gameObject;
                var mesh = smr.sharedMesh;
                var mats = smr.sharedMaterials;
                UnityEngine.Object.DestroyImmediate(smr);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            }
            foreach (var an in g.GetComponentsInChildren<Animator>(true))
                UnityEngine.Object.DestroyImmediate(an);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                bool wheel = n.Contains("wheel");
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    ms[i] = wheel ? wheels : body;
                r.sharedMaterials = ms;
                var b = r.bounds;
                Debug.Log("ThirdPartySetup: karting part " + r.name + " bounds " + b.center.ToString("0.00") + " " + b.size.ToString("0.00"));
                if (!wheel)
                {
                    r.gameObject.name = "tint_body";
                    continue;
                }
                string tag = (n.Contains("front") ? "f" : "r") + (n.Contains("left") ? "l" : "r");
                var pivot = new GameObject("wheel_" + tag).transform;
                pivot.SetParent(r.transform.parent, false);
                pivot.position = b.center;
                pivot.rotation = r.transform.parent.rotation;
                r.transform.SetParent(pivot, true);
            }
            // where a seated rider's centre goes (VehicleLook lowers riders onto it): over the seat's cushion (0.18 up, 0.2
            // behind the middle, found by casting down through the body), by the sitting pose's hip height
            var seat = new GameObject("seat").transform;
            seat.SetParent(g.transform, false);
            seat.localPosition = new Vector3(-0.2f, 0.18f + 0.4f, 0f);
        }

        /// <summary>Packs made for the Built-in pipeline (the diner's jukebox): their Standard materials become URP Lit in place.</summary>
        static readonly string[] BuiltInPacks = { "DinerInterior" };

        static void Props()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var dir in BuiltInPacks)
            {
                if (!AssetDatabase.IsValidFolder(Root + "/" + dir))
                    continue;
                foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Root + "/" + dir }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                    if (m != null && m.shader != lit && m.shader != null && (m.shader.name.StartsWith("Standard", StringComparison.Ordinal) || m.shader.name.StartsWith("Legacy", StringComparison.Ordinal) || m.shader.name.Contains("InternalErrorShader")))
                    {
                        Debug.Log("ThirdPartySetup: " + dir + " material " + m.name + " (" + m.shader.name + ") -> URP Lit");
                        ToUrp(m, lit);
                    }
                }
            }
            AssetDatabase.SaveAssets();
            MakeProps(Props1);
        }

        /// <summary>One prefab per prop (its sources put together, turned to face +Z, no scripts / colliders / bodies).</summary>
        static void MakeProps(Prop[] list)
        {
            foreach (var p in list)
            {
                var parts = new List<GameObject>();
                foreach (var s in p.Src)
                {
                    var a = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/" + s);
                    if (a != null)
                        parts.Add(a);
                }
                if (parts.Count < p.Src.Length)
                {
                    if (parts.Count > 0 || p.Src.Length > 0)
                    {
                        Missing.Add(p.Name + " <- " + string.Join(", ", p.Src));
                        Debug.Log("ThirdPartySetup: " + p.Name + ": source not installed (" + string.Join(", ", p.Src) + "); the game keeps its box");
                    }
                    continue;
                }
                var root = new GameObject(Path.GetFileName(p.Name));
                var turn = new GameObject("model").transform;
                turn.SetParent(root.transform, false);
                turn.localRotation = Quaternion.Euler(0, p.Yaw, 0);
                foreach (var a in parts)
                {
                    var inst = PrefabUtility.InstantiatePrefab(a) as GameObject ?? UnityEngine.Object.Instantiate(a);
                    inst.transform.SetParent(turn, false);
                }
                p.Prep?.Invoke(root);
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);   // (a pack's scripts that weren't copied in)
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                    UnityEngine.Object.DestroyImmediate(mb);
                foreach (var c in root.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
                foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true))
                    UnityEngine.Object.DestroyImmediate(rb);
                var dst = ModelsOut + p.Name + ".prefab";
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                PrefabUtility.SaveAsPrefabAsset(root, dst);
                var b = Bounds(root);
                UnityEngine.Object.DestroyImmediate(root);
                Debug.Log("ThirdPartySetup: " + p.Name + " size " + b.size.ToString("0.00") + " center " + b.center.ToString("0.00"));
            }
        }
    }
}
