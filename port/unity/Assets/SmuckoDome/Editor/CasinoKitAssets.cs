using System.IO;
using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// The casino kit's surfaces (App/Casino/CasinoKit.cs): <c>Resources/Casino/Kit/&lt;name&gt;.mat</c>, URP Lit, from the pictures beside
    /// them (ambientCG, CC0: models/CREDITS.txt; _c colour, _n normal, _s metal in red and smoothness in alpha). Made here and kept
    /// in git, as MatAssets' templates, so that their shader variants are in every build. Run after changing one:
    /// <c>-executeMethod SmuckoDome.Editor.CasinoKitAssets.Make</c>.
    /// </summary>
    public static class CasinoKitAssets
    {
        const string Dir = "Assets/SmuckoDome/Resources/Casino/Kit/";

        [MenuItem("SmuckoDome/Make the casino kit's materials")]
        public static void Make()
        {
            One("walnut", 0.92f, 0.8f);
            One("mahogany", 0.95f, 0.8f);
            One("leather", 0.85f, 1f);
            One("tufted", 0.85f, 1.3f);
            One("felt", 0.5f, 0.7f);
            One("carpet", 0.6f, 1f);
            One("brass", 0.95f, 0.7f);
            One("steel", 1.1f, 0.6f);
            AssetDatabase.SaveAssets();
        }

        static void One(string name, float smooth, float bump)
        {
            Tex(name + "_c.jpg", false, true);
            Tex(name + "_n.jpg", true, false);
            Tex(name + "_s.png", false, false);
            string path = Dir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
                AssetDatabase.CreateAsset(m = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + name + "_c.jpg"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + name + "_n.jpg"));
            m.SetFloat("_BumpScale", bump);
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + name + "_s.png"));
            m.SetFloat("_Smoothness", Mathf.Min(1f, smooth));   // (times the map's alpha)
            m.enableInstancing = true;
            BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(m);
            Debug.Log("CasinoKitAssets: " + path + " [" + string.Join(" ", m.shaderKeywords) + "]");
        }

        static void Tex(string file, bool normal, bool color)
        {
            if (!(AssetImporter.GetAtPath(Dir + file) is TextureImporter ti))
            {
                Debug.LogError("CasinoKitAssets: no " + Dir + file);
                return;
            }
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = color;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 8;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }
    }
}
