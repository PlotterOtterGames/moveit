using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// How Iks!'s pictures come in (<c>Assets/Games/Iks/Art</c>): the rendered booth and its lit lamps (art/iks/booth.py: shown at their size, no mipmaps, compressed), the wet
    /// paint (tools/iks/ink.py: heights and gloss, not colours: linear) and the screen's sheet (tools/iks/hud.py), both with mipmaps.
    /// </summary>
    sealed class IksArtImport : AssetPostprocessor
    {
        const string ArtDir = "Assets/Games/Iks/Art/";

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtDir)) return;
            var t = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            t.textureType = TextureImporterType.Default;
            t.npotScale = TextureImporterNPOTScale.None;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.alphaIsTransparency = false;
            t.maxTextureSize = 4096;
            t.sRGBTexture = name != "iks_ink";
            t.mipmapEnabled = name is "iks_ink" or "iks_ui";
            t.textureCompression = name is "iks_booth" or "iks_ink" ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        }
    }
}
