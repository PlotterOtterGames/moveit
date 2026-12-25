using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>How Yjet!'s art comes in (art/space, tools/space): the models are meshes only and stay readable (nothing is worked out on them, but the instanced ones are
    /// drawn from the file's own mesh); the planets' maps are one array of cube faces, numbers and not colours; the pictures of light keep only their alpha.</summary>
    public sealed class SpaceArtImport : AssetPostprocessor
    {
        const string Folder = "Assets/Games/Space/Art/";
        public override uint GetVersion() => 13;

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
            m.weldVertices = true;
            m.isReadable = false;
            m.optimizeMeshPolygons = m.optimizeMeshVertices = true;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var t = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            t.textureType = TextureImporterType.Default;
            t.npotScale = TextureImporterNPOTScale.None;
            t.alphaIsTransparency = false;
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.mipmapEnabled = true;
            t.maxTextureSize = 2048;
            t.sRGBTexture = file is "yjet_ui" or "rings";
            var box = TextureImporterFormat.ASTC_4x4;
            var here = TextureImporterFormat.RGBA32;
            int most = 2048;
            switch (file)
            {
                case "planet_faces":
                {
                    // eight planets' maps and the clouds under one another, six faces each
                    t.alphaSource = TextureImporterAlphaSource.None;
                    t.filterMode = FilterMode.Trilinear;
                    var s = new TextureImporterSettings();
                    t.ReadTextureSettings(s);
                    s.textureShape = TextureImporterShape.Texture2DArray;
                    s.flipbookColumns = 6;
                    s.flipbookRows = 9;
                    t.SetTextureSettings(s);
                    t.maxTextureSize = most = 8192;
                    box = TextureImporterFormat.EAC_R;
                    here = TextureImporterFormat.R8;
                    break;
                }
                case "yjet_dabs":
                    t.wrapMode = TextureWrapMode.Repeat;
                    t.alphaSource = TextureImporterAlphaSource.None;
                    t.filterMode = FilterMode.Trilinear;
                    break;
                case "yjet_fx": box = TextureImporterFormat.ASTC_5x5; break;
            }
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = most, format = box });
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = most, format = here });
        }
    }
}
