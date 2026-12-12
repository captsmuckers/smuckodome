using System.IO;
using SmuckoDome.Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmuckoDome.Editor
{
    /// <summary>
    /// Writes the material templates Game/World/Mats.cs loads (Assets/SmuckoDome/Resources/Mats/*.mat). Being assets in
    /// Resources, their URP shaders and keyword variants go into every player build. Run once after changing them:
    /// <c>Unity -batchmode -nographics -quit -projectPath port/unity -executeMethod SmuckoDome.Editor.MatAssets.Make</c>,
    /// then commit the .mat files.
    /// </summary>
    public static class MatAssets
    {
        const string Dir = "Assets/SmuckoDome/Resources/Mats";

        [MenuItem("SmuckoDome/Make material templates")]
        public static void Make()
        {
            Directory.CreateDirectory(Dir);
            Write(Mats.LitName, Mats.LitShader, false, false);
            Write(Mats.LitClearName, Mats.LitShader, true, false);
            Write(Mats.LitGlowName, Mats.LitShader, false, true);
            Write(Mats.LitClearGlowName, Mats.LitShader, true, true);
            Write(Mats.UnlitName, Mats.UnlitShader, false, false);
            Write(Mats.UnlitClearName, Mats.UnlitShader, true, false);
            Write(Mats.UnlitCutoutName, Mats.UnlitShader, false, false, cutout: true);
            Write(Mats.VertexLitName, Mats.VertexLitShader, false, false, twoSided: true);
            Write(Mats.VertexUnlitName, Mats.VertexUnlitShader, true, false, twoSided: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("MatAssets: wrote " + Mats.All.Length + " templates to " + Dir);
        }

        static void Write(string name, string shader, bool clear, bool glow, bool twoSided = false, bool cutout = false)
        {
            var sh = Shader.Find(shader);
            if (sh == null)
            {
                Debug.LogError("MatAssets: no shader " + shader);
                return;
            }
            string path = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool fresh = m == null;
            if (fresh)
                m = new Material(sh);
            else
                m.shader = sh;
            m.name = name;
            m.color = Color.white;
            if (m.HasProperty("_Smoothness"))
                m.SetFloat("_Smoothness", 0.2f);   // (Godot StandardMaterial3D: roughness 1 with a soft specular; URP 0 is chalky)
            if (m.HasProperty("_Metallic"))
                m.SetFloat("_Metallic", 0f);
            if (twoSided && m.HasProperty("_Cull"))
                m.SetFloat("_Cull", (float)CullMode.Off);
            if (clear)
                Mats.SetClear(m);
            if (cutout)
                Mats.SetCutout(m);
            if (glow)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (fresh)
                AssetDatabase.CreateAsset(m, path);
            else
                EditorUtility.SetDirty(m);
        }
    }
}
