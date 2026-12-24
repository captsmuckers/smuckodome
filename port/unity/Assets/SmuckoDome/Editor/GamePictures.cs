using UnityEditor;
using UnityEngine;

namespace SmuckoDome.Editor
{
    /// <summary>The vote menu's pictures (Resources/UI/Games/&lt;game id&gt;.jpg) come in as they are, whoever drops one there: their own
    /// size, no mip maps, clamped.</summary>
    sealed class GamePictures : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/UI/Games/"))
                return;
            var t = (TextureImporter)assetImporter;
            t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = false;
            t.wrapMode = TextureWrapMode.Clamp;
            t.maxTextureSize = 1024;
        }
    }
}
