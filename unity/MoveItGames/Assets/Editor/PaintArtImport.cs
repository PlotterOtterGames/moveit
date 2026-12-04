using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Import settings for Pikturo!'s art in <c>Assets/Games/Paint/Art</c> (tools/paint/art.py): the brush strokes'
    /// texture (paint_strokes.png: Tundu/PaintStroke picks its mips from the stroke's own coordinates, so mipmaps on,
    /// clamped: the shader repeats the body itself), the paper's grain (paper.png, repeated), the drawing board
    /// (board.png, nine pieces), the room (studio.png: shown at its size, no mipmaps, compressed: the one big texture) and
    /// the HUD's sheet (paint_ui.png: Vrapo!'s settings). The small ones uncompressed: soft edges and fine grain would band.
    /// </summary>
    sealed class PaintArtImport : AssetPostprocessor
    {
        public const string ArtDir = "Assets/Games/Paint/Art/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtDir)) return;
            var importer = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.isReadable = false;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = name == "paint_ui" || name == "board";
            switch (name)
            {
                case "paper":
                    importer.wrapMode = TextureWrapMode.Repeat;
                    break;
                case "studio":
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    break;
                case "paint_ui":
                    importer.filterMode = FilterMode.Bilinear;
                    break;
            }
        }
    }
}
