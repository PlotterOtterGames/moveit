using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Lunapark!'s art (<c>Assets/Games/Arcade/Art</c>). The 3D kit since the rework of 2026-11-22 (art/arcade/build.py:
    /// Lunapark.fbx, the fair; LunaparkItems.fbx, the machines and the games' things): vertex colours with the AO in alpha,
    /// uv0 = (a bulb's chase group, glow), custom normals, imported exactly, no materials (the scene builder gives them
    /// Tundu/Fair); corners that share everything welded back into one vertex (on the box every vertex runs the whole
    /// light). The pictures: the HUD's sheet (tools/arcade/hud_art.py: arcade_ui.png, ASTC 4x4 on Android so its edges
    /// stay clean) and Muri!'s wall board (tools/arcade/art.py), sRGB with mipmaps, clamped; the old sprite sheet
    /// (arcade_sprites.png) ASTC 6x6.
    /// </summary>
    sealed class ArcadeArtImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Games/Arcade/Art/";

        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.isReadable = false;
            importer.optimizeMeshVertices = true;
            importer.weldVertices = true;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder) || !assetPath.EndsWith(".png")) return;
            var importer = (TextureImporter)assetImporter;
            bool ui = assetPath.EndsWith("arcade_ui.png");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 4096, format = ui ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6,
                compressionQuality = 60,
            });
        }
    }
}
