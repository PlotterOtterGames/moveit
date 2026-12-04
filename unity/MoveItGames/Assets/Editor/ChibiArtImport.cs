using System.IO;
using System.Linq;
using MoveIt.Games;
using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Import settings for the chibi characters (art/chibi, exported into <c>Assets/Games/Common/Characters/Resources/Chibi</c>):
    /// no materials (Tundu/Athlete colours them per region), meshes readable and uncompressed (the game merges a
    /// character's pieces into one mesh; the second UV channel holds exact region numbers), bone transforms kept (games
    /// pose the bones). Makes the characters' material next to the model when it is missing, and writes the table of
    /// which pieces are closed surfaces (<see cref="WriteClosedTable"/>) whenever a model there is imported.
    /// </summary>
    sealed class ChibiArtImport : AssetPostprocessor
    {
        public const string ArtDir = "Assets/Games/Common/Characters/Resources/Chibi/";
        const string MaterialPath = ArtDir + "ChibiMaterial.mat";
        const string ClosedTablePath = ArtDir + "ChibiClosed.txt";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ArtDir)) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importAnimation = false;
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.optimizeGameObjects = false;
            importer.animationType = ModelImporterAnimationType.Generic;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!imported.Any(p => p.StartsWith(ArtDir) && p.EndsWith(".fbx"))) return;
            WriteClosedTable();
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) != null) return;
            var shader = Shader.Find("Tundu/Athlete");
            if (shader == null) return;
            var mat = new Material(shader) { name = "ChibiMaterial" };
            mat.SetFloat("_Cull", 0f);   // two-sided: hems and sleeves are open shells
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }

        /// <summary>
        /// Which pieces of every model in the folder are closed surfaces (<see cref="Chibi.IsClosedSurface"/>), into
        /// Resources/Chibi/ChibiClosed.txt for the game (<see cref="Chibi.ClosedTableText"/>): working it out when a
        /// character is made cost the box 0.1-0.65 s for a new look (2026-11-25). Written only when it changed.
        /// </summary>
        [MenuItem("MoveIt/Chibi/Write Closed Table")]
        public static void WriteClosedTable()
        {
            var models = Directory.GetFiles(ArtDir, "*.fbx").Select(p => p.Replace('\\', '/')).OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(m => m != null).ToArray();
            string text = Chibi.ClosedTableText(models);
            if (File.Exists(ClosedTablePath) && File.ReadAllText(ClosedTablePath) == text) return;
            File.WriteAllText(ClosedTablePath, text);
            AssetDatabase.ImportAsset(ClosedTablePath);
            Debug.Log($"[ChibiArtImport] {ClosedTablePath} written ({models.Length} models)");
        }
    }
}
