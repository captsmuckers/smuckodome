using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// The minigames' sets' surfaces (Game/World/Sets): <c>Resources/Sets/&lt;name&gt;.mat</c>, URP Lit, from the pictures beside them (ambientCG,
    /// CC0: models/CREDITS.txt; _c colour, _n normal). Made here and kept in git, as the casino kit's are, so that they and their shader
    /// variants are in every build. After changing one: <c>-executeMethod SmuckoDome.Editor.SetAssets.Make</c>.
    /// </summary>
    public static class SetAssets
    {
        const string Dir = "Assets/SmuckoDome/Resources/Sets/";

        [MenuItem("SmuckoDome/Make the minigame sets' materials")]
        public static void Make()
        {
            One("concrete", 0.30f, 0f, 0.7f);
            One("asphalt", 0.22f, 0f, 1f);
            One("dirt", 0.12f, 0f, 1f);
            One("sand", 0.10f, 0f, 1f);
            One("plate", 0.55f, 0.55f, 1f);
            One("rust", 0.38f, 0.35f, 0.8f);
            One("planks", 0.35f, 0f, 1f);
            One("brick", 0.18f, 0f, 1f);
            One("tiles", 0.72f, 0f, 0.8f);
            AssetDatabase.SaveAssets();
        }

        static void One(string name, float smooth, float metal, float bump)
        {
            Tex(name + "_c.jpg", false);
            Tex(name + "_n.jpg", true);
            string path = Dir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
                AssetDatabase.CreateAsset(m = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + name + "_c.jpg"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + name + "_n.jpg"));
            m.SetFloat("_BumpScale", bump);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
            BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(m);
            Debug.Log("SetAssets: " + path + " [" + string.Join(" ", m.shaderKeywords) + "]");
        }

        static void Tex(string file, bool normal)
        {
            if (!(AssetImporter.GetAtPath(Dir + file) is TextureImporter ti))
            {
                Debug.LogError("SetAssets: no " + Dir + file);
                return;
            }
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 8;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }
    }
}
