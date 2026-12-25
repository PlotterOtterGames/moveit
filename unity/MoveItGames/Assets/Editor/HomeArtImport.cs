using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// How the home screen's pictures come in (Assets/Shell/Art, Assets/Shell/Resources/Home: art/home/pack.py, tools/home/hud.py). The worlds with mipmaps (they blur behind a panel), the figures'
    /// loops without (they show at their size), both ASTC on the box; the sheet of names and signs ASTC 4x4, so its edges stay sharp.
    /// </summary>
    sealed class HomeArtImport : AssetPostprocessor
    {
        const string ArtDir = "Assets/Shell/Art/", Loops = "Assets/Shell/Resources/Home/loop_";

        public override uint GetVersion() => 3;

        void OnPreprocessTexture()
        {
            bool loop = assetPath.StartsWith(Loops);
            if (!loop && !assetPath.StartsWith(ArtDir)) return;
            var t = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool world = name.StartsWith("home_world_"), sheet = name == "home_ui";
            t.textureType = TextureImporterType.Default;
            t.npotScale = TextureImporterNPOTScale.None;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = world || !loop ? FilterMode.Trilinear : FilterMode.Bilinear;
            t.alphaIsTransparency = false;
            t.sRGBTexture = true;
            t.maxTextureSize = 4096;
            t.mipmapEnabled = !loop;
            t.isReadable = false;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 4096, compressionQuality = 80,
                format = sheet ? TextureImporterFormat.ASTC_4x4 : world || name == "home_cards" ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6,
            });
        }
    }
}
