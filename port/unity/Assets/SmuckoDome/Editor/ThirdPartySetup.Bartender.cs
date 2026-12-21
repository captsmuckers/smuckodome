using System.IO;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// The bartender props (2026-12-20; ThirdPartySetup.Fetch copies them in, git-ignored): GVOZDY's Rag (the red one,
    /// darkened toward LILITH'S blood red, URP Lit) as <c>bar/rag</c>, and BethlehemAssets' Boston Shaker in polished steel (it
    /// catches the amber bar lights; the brass one disappears into them) as <c>bar/shaker</c> (assembled: what she shakes)
    /// and <c>bar/shaker_nested</c> (the tins nested: where it rests on the back counter). No colliders or scripts.
    /// </summary>
    public static partial class ThirdPartySetup
    {
        static void BartenderProps()
        {
            var rag = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Rag/Prefabs/rag_red.prefab");
            if (rag != null)
            {
                var tex = Root + "/Rag/Textures/";
                var norm = Root + "/Rag/Textures/T_ragRed_Normal.png";
                if (AssetImporter.GetAtPath(norm) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.SaveAndReimport();
                }
                var m = LitMat("rag_lilith", new Color(0.62f, 0.16f, 0.17f),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "T_ragRed_AlbedoTransparency.png"),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(norm), 0f, 0.18f);
                SavePiece(rag, "bar/rag", g =>
                {
                    foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                            mats[i] = m;
                        r.sharedMaterials = mats;
                    }
                });
            }
            else
                Debug.Log("ThirdPartySetup: no Rag installed; she does her chores without one (no wiping)");
            foreach (var (src, name) in new[] { ("PF_BostonShaker_Assembled_Steel_Polished", "bar/shaker"), ("PF_BostonShaker_Nested_Steel_Polished", "bar/shaker_nested") })
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/BostonShaker/Prefabs/" + src + ".prefab");
                if (pf != null)
                    SavePiece(pf, name, null);
                else
                    Debug.Log("ThirdPartySetup: no Boston Shaker installed (" + src + ")");
            }
        }

        static void SavePiece(GameObject src, string name, System.Action<GameObject>? prep)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var root = new GameObject(Path.GetFileName(name));
            inst.transform.SetParent(root.transform, false);
            prep?.Invoke(root);
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            var dst = ModelsOut + name + ".prefab";
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            PrefabUtility.SaveAsPrefabAsset(root, dst);
            var b = Bounds(root);
            Object.DestroyImmediate(root);
            Debug.Log("ThirdPartySetup: " + name + " size " + b.size.ToString("0.000"));
        }

        [MenuItem("SmuckoDome/Bartender props")]
        public static void BartenderPropsMenu()
        {
            BartenderProps();
            AssetDatabase.SaveAssets();
        }
    }
}
