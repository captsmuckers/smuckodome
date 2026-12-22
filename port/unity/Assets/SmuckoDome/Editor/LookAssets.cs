using System.IO;
using SmuckoDome.Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// The look assets (Game/World/ArtLook.cs: C by default, --art=A|B|0). Run once after changing them:
    /// <c>Unity -batchmode -nographics -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.LookAssets.Make</c>,
    /// then commit what it wrote:
    /// <list type="bullet">
    /// <item>Resources/Mats/Stylized, SkyGradient, EdgeOutline: the shaders' templates (being in Resources, the shaders are
    /// in every player build);</item>
    /// <item>Resources/ArtLook/Renderer: a second URP renderer (renderer index 1 in Settings/URP) with post-process data,
    /// SSAO and the ink pass (both off until a look turns them on). Renderer 0, the game's normal look, is untouched.</item>
    /// </list>
    /// </summary>
    public static class LookAssets
    {
        const string MatDir = "Assets/SmuckoDome/Resources/Mats";
        const string RendererPath = "Assets/SmuckoDome/Resources/" + ArtLook.RendererResource + ".asset";
        const string UrpPath = "Assets/SmuckoDome/Settings/URP.asset";

        [MenuItem("SmuckoDome/Make art look assets")]
        public static void Make()
        {
            var sty = Mat(ArtLook.StylizedName, ArtLook.StylizedShader);
            if (sty != null)
            {
                sty.SetFloat("_Smoothness", 0.2f);
                sty.SetFloat("_Metallic", 0f);
            }
            Mat(ArtLook.SkyName, ArtLook.SkyShader);
            var ink = Mat(ArtLook.InkName, ArtLook.InkShader);
            MakeRenderer(ink);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("LookAssets: done");
        }

        static Material? Mat(string name, string shader)
        {
            var sh = Shader.Find(shader);
            if (sh == null)
            {
                Debug.LogError("LookAssets: no shader " + shader);
                return null;
            }
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = sh;
                EditorUtility.SetDirty(m);
            }
            return m;
        }

        static void MakeRenderer(Material? ink)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RendererPath)!);
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null)
            {
                AssetDatabase.CopyAsset("Assets/SmuckoDome/Settings/URP_Renderer.asset", RendererPath);
                AssetDatabase.ImportAsset(RendererPath);
                data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            }
            data.name = "Renderer";
            var pp = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            data.postProcessData = pp;
            foreach (var f in data.rendererFeatures.ToArray())
                if (f != null)
                    AssetDatabase.RemoveObjectFromAsset(f);
            data.rendererFeatures.Clear();

            var ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            ao.name = ArtLook.AoFeature;
            AssetDatabase.AddObjectToAsset(ao, data);
            var so = new SerializedObject(ao);
            so.FindProperty("m_Settings.Intensity").floatValue = 1.5f;
            so.FindProperty("m_Settings.Radius").floatValue = 0.5f;
            so.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.35f;
            so.FindProperty("m_Settings.Downsample").boolValue = false;
            // (2026-12-22, the owner saw "noise" round the kart: at half size, with blue noise that changes every frame, the shading lay in
            // blotches on pale ground and chewed the edges. Full size, a still pattern, the most samples, lighter)
            so.FindProperty("m_Settings.AOMethod").enumValueIndex = 1;   // InterleavedGradient
            so.FindProperty("m_Settings.Samples").enumValueIndex = 0;   // High
            so.ApplyModifiedPropertiesWithoutUndo();
            ao.SetActive(true);   // (an enabled SSAO feature keeps its shaders in the player build: ArtLook turns it off per look)
            data.rendererFeatures.Add(ao);

            var fs = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            fs.name = ArtLook.InkFeature;
            fs.passMaterial = ink;
            fs.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            fs.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
            fs.fetchColorBuffer = true;
            AssetDatabase.AddObjectToAsset(fs, data);
            fs.SetActive(true);
            data.rendererFeatures.Add(fs);

            // the feature map (the inspector's list of local ids) follows rendererFeatures
            var dso = new SerializedObject(data);
            var map = dso.FindProperty("m_RendererFeatureMap");
            map.arraySize = data.rendererFeatures.Count;
            for (int i = 0; i < data.rendererFeatures.Count; i++)
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.rendererFeatures[i], out _, out long id))
                    map.GetArrayElementAtIndex(i).longValue = id;
            dso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath);
            var uso = new SerializedObject(urp);
            var list = uso.FindProperty("m_RendererDataList");
            bool has = false;
            for (int i = 0; i < list.arraySize; i++)
                has |= list.GetArrayElementAtIndex(i).objectReferenceValue == data;
            if (!has)
            {
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = data;
            }
            // soft shadow variants in the build (the looks turn the sun's shadows on; the normal look has no shadowed
            // light, so it draws as before)
            uso.FindProperty("m_SoftShadowsSupported").boolValue = true;
            uso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
        }
    }
}
