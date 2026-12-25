using System;
using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Import settings for the art in <c>Assets/Games/Runner/Art</c>. Vrapo!'s own since 2026-12-23 (art/vrapo, tools/vrapo): the valley (Vrapo.fbx:
    /// the light painted into the corners, no normals), Dino (Dino.fbx: his clips named and the loops looping; Vishu! and Gara! show him
    /// too), the screen's sheet and the light ball. The old props (Log, Boulders, Fern1... made by art/runner/world.py and sky.py) stay for Gara!'s dino
    /// valley: the palette keeps hard pixels, models bring no materials.
    /// </summary>
    sealed class RunnerArtImport : AssetPostprocessor
    {
        public const string ArtDir = "Assets/Games/Runner/Art/";
        static readonly string[] LoopingClips = { "Idle", "LookAround", "Wave", "Ready", "Run", "Slide", "Dizzy", "Cheer", "Dance", "Fly" };

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtDir)) return;
            var importer = (TextureImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (file == "tundu_palette")
            {
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (file == "vrapo_light")
            {
                // the ball of light: numbers, not colours
                importer.sRGBTexture = false;
                importer.alphaIsTransparency = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (file == "vrapo_ground")
            {
                // the floor's detail: numbers too, seamless both ways
                importer.sRGBTexture = false;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.anisoLevel = 1;    // (far off, where more would show, the haze is)
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            if (file == "vrapo_ui")
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = false;   // (the colour under the clear is painted there: tools/ring/hud.py bleed)
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (file.StartsWith("fx_"))
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
            }
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ArtDir)) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.useFileScale = true;
            importer.globalScale = 1f;
            if (assetPath.EndsWith("Vrapo.fbx") || assetPath.EndsWith("Dino.fbx"))
            {
                // art/vrapo's vertex data exactly as made. The valley's light is in its corners: it needs no normals; Dino's colour,
                // how open he is, his gloss and glow
                importer.meshCompression = ModelImporterMeshCompression.Off;
                importer.importNormals = assetPath.EndsWith("Vrapo.fbx") ? ModelImporterNormals.None : ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.None;
                // corners that share everything become one vertex again (the FBX lists them per corner), in the order the GPU's
                // cache likes
                importer.optimizeMeshVertices = true;
                importer.weldVertices = true;
            }
            if (assetPath.EndsWith("Vrapo.fbx"))
            {
                importer.importVisibility = false;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
            }
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(ArtDir) || !assetPath.EndsWith("Vrapo.fbx")) return;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                if (f.name.StartsWith("v_Stretch")) VrapoPack.Pack(f.sharedMesh);
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(ArtDir) || assetPath.EndsWith("Vrapo.fbx")) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0)
            {
                importer.animationType = ModelImporterAnimationType.None;
                return;
            }
            importer.animationType = ModelImporterAnimationType.Generic;
            foreach (var clip in clips)
            {
                // Blender names takes "Armature|Action"
                string name = clip.takeName;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                if (clips.Length == 1 && assetPath.EndsWith("Ptero.fbx")) name = "Fly";   // single take: its only clip
                clip.name = name;
                clip.loopTime = Array.IndexOf(LoopingClips, name) >= 0;
            }
            importer.clipAnimations = clips;
        }
    }
}
