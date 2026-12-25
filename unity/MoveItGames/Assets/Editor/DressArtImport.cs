using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Vishu!'s art (<c>Assets/Games/Dress/Art</c>). The garments' pictures (<c>Wardrobe</c>, made by art/dress): colour with mipmaps and, in alpha, where
    /// the chosen colour goes (data, not transparency). The interface's sheets and the painted rooms (tools/dress/hud_art.py). ASTC on Android.
    /// </summary>
    sealed class DressArtImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Games/Dress/Art/";

        // 4: the garments are 3D now, a picture each
        public override uint GetVersion() => 4;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder) || !assetPath.EndsWith(".png")) return;
            var importer = (TextureImporter)assetImporter;
            bool garment = assetPath.StartsWith(Folder + "Wardrobe/");
            // the interface's sheets: lettering and thin gold lines, ASTC 4 x 4 on the box (6 x 6 smeared them); the painted
            // boutique and stage fill the screen 1:1: no mipmaps (a third less memory, never drawn smaller)
            bool sheet = assetPath.EndsWith("dress_ui.png") || assetPath.EndsWith("dress_show.png");
            bool backdrop = assetPath.EndsWith("boutique.png") || assetPath.EndsWith("stage.png") || assetPath.EndsWith("stage_open.png");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = !garment;
            importer.mipmapEnabled = !backdrop;
            importer.filterMode = backdrop || garment ? FilterMode.Bilinear : FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 4096,
                format = sheet ? TextureImporterFormat.ASTC_4x4 : garment ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6,
                compressionQuality = 60,
            });
        }
    }
}
