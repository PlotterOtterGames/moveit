using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>How Boks!'s art comes in (art/ring, tools/ring): the models are only meshes (no materials, rigs or clips), the
    /// light ball is numbers, not colours, the faces and the screen's sheet stay sharp.</summary>
    public sealed class RingArtImport : AssetPostprocessor
    {
        const string Folder = "Assets/Games/Ring/Art/";
        public override uint GetVersion() => 3;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var m = (ModelImporter)assetImporter;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = m.importVisibility = false;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.None;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.weldVertices = true;  // (an FBX lists a corner's numbers face by face)
            m.isReadable = false;
            m.optimizeMeshPolygons = m.optimizeMeshVertices = true;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = false;  // (the colour under the clear is already painted there)
            t.npotScale = TextureImporterNPOTScale.None;
            bool ball = assetPath.EndsWith("ring_light.png"), sheet = assetPath.EndsWith("ring_ui.png");
            t.sRGBTexture = !ball;
            t.mipmapEnabled = !ball;  // (the sheet too: the box draws it at two thirds of its size)
            t.maxTextureSize = 2048;
            t.textureCompression = ball ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 2048,
                format = ball ? TextureImporterFormat.RGBA32 : sheet ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_5x5,
            });
        }
    }
}
