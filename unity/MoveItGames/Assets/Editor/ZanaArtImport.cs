using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// How Zana!'s art comes in (<c>Assets/Games/Fairy/Art</c>): the garden's rendered pictures (zana_garden_*.png and what stands before everybody,
    /// zana_front_*.png, art/zana/garden.py: shown at about their size, no mipmaps, compressed), the hours' light on a ball (zana_light.png,
    /// tools/zana/light.py: read by the game, which mixes two of them while the hour turns), the screen's sheet (zana_ui.png, tools/zana/hud.py: mipmaps), the panes of
    /// her wings (zana_wings.png, tools/zana/wings.py), and
    /// Zana.fbx and Folk.fbx (exported from art/zana/zana.blend and folk.blend: meshes and bones, the colours in the corners; the animals' and shadows'
    /// meshes whole, the goats' and hers on bones).
    /// </summary>
    sealed class ZanaArtImport : AssetPostprocessor
    {
        public const string ArtDir = "Assets/Games/Fairy/Art/";

        public override uint GetVersion() => 2;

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
            var t = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            t.textureType = TextureImporterType.Default;
            t.npotScale = TextureImporterNPOTScale.None;
            t.sRGBTexture = true;
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.alphaIsTransparency = false;          // (they carry their colour out under their clear edges themselves)
            t.maxTextureSize = 4096;
            t.isReadable = name == "zana_light";
            t.mipmapEnabled = name is "zana_ui" or "zana_wings";
            bool plate = name.StartsWith("zana_garden") || name.StartsWith("zana_front");
            t.textureCompression = plate || name == "zana_wings" ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        }
    }
}
