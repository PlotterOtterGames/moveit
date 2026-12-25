using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// How Pikturo!'s art comes in (<c>Assets/Games/Paint/Art</c>): the brush strokes' texture (paint_strokes.png, tools/paint/art.py: Tundu/PaintStroke picks its
    /// mips from the stroke's own coordinates, so mipmaps on, clamped: the shader repeats the body itself), the room
    /// (paint_room.png, art/paint/studio.py: shown at its size, no mipmaps, compressed: the one big texture), the screen's sheet (paint_ui.png,
    /// tools/paint/hud_art.py: things drawn at about half their size, mipmaps), the light ball (paint_light.png: numbers, not colours), and the character
    /// (PaintPal.fbx, exported by hand from art/paint/pal.blend: meshes and bones, the colours in the corners).
    /// </summary>
    sealed class PaintArtImport : AssetPostprocessor
    {
        public const string ArtDir = "Assets/Games/Paint/Art/";

        public override uint GetVersion() => 3;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ArtDir)) return;
            var m = (ModelImporter)assetImporter;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.animationType = ModelImporterAnimationType.Generic;
            m.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            m.optimizeGameObjects = false;
            m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = m.importVisibility = false;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.None;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.weldVertices = m.optimizeMeshPolygons = m.optimizeMeshVertices = true;
            m.isReadable = false;
        }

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
            importer.alphaIsTransparency = false;   // (the pictures carry their colour out under their clear edges themselves)
            switch (name)
            {
                case "paint_room":
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    importer.maxTextureSize = 4096;
                    break;
                case "paint_light":
                    importer.sRGBTexture = false;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Bilinear;
                    break;
                case "paint_ui":
                    importer.filterMode = FilterMode.Bilinear;
                    break;
            }
        }
    }
}
