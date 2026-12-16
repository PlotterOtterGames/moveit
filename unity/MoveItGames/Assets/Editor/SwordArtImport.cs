using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Import settings for Shpata!'s art in <c>Assets/Games/Sword/Art</c> (the overhaul of 2026-11-24): the kit
    /// (SwordKit.fbx, art/sword/swords.py: the swords, the staff and the shields, coloured by Tundu/Athlete's regions: the
    /// second UV channel holds exact region numbers and the baked occlusion, so no mesh compression), the places
    /// (Places.fbx, art/sword/places.py: vertex colours with the AO in alpha (the water's: its foam), uv0 = (plank index,
    /// glow), custom normals, imported exactly; corners that share everything welded back into one vertex: on the box
    /// every vertex runs the whole light), the HUD's sheet (sword_ui.png, tools/sword/art.py: Superboks!'s settings, up to 4096 px). No
    /// materials from the models: the scene builder gives them theirs.
    /// </summary>
    sealed class SwordArtImport : AssetPostprocessor
    {
        public const string ArtDir = "Assets/Games/Sword/Art/";
        const string SliceModel = "Assets/Games/Sword/Resources/Slice.fbx";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ArtDir) && assetPath != SliceModel) return;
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
            if (assetPath.EndsWith("Places.fbx"))
            {
                importer.optimizeMeshVertices = true;
                importer.weldVertices = true;
            }
            // Speed Slice's things (art/sword/slice.py, 2026-12-08): loaded by name, cut open at runtime (MeshSlicer reads them)
            if (assetPath == SliceModel)
            {
                importer.isReadable = true;
                importer.weldVertices = true;
            }
        }

        void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            // the crowds (art/sword/crowd.py): cut out by their alpha like Sporte!'s atlas, its coverage kept in the mips
            if (assetPath.StartsWith("Assets/Games/Sword/Resources/sword_crowd_"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = 0.5f;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.npotScale = TextureImporterNPOTScale.None;
                return;
            }
            if (!assetPath.StartsWith(ArtDir)) return;
            if (System.IO.Path.GetFileNameWithoutExtension(assetPath) != "sword_ui") return;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            // 2048 x 3024 since the console polish (2026-11-25: our lettering's glyphs, twice, and the knight's pieces)
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
