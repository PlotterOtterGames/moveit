using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>How Boks!'s art comes in (art/boks, tools/boks): the models are only meshes (no materials, rigs or clips), the
    /// light balls are numbers, not colours, the faces and the screen's sheet stay sharp.</summary>
    public sealed class RingArtImport : AssetPostprocessor
    {
        const string Folder = "Assets/Games/Ring/Art/";
        public override uint GetVersion() => 5;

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

        /// <summary>The three places in the parts a camera sees or doesn't (the middle, ahead, behind, left, right: whoever boxes looks along z,
        /// in half a screen hardly aside), and with small corners: 20 bytes (the people 24) instead of 44 and more, the places first, by themselves:
        /// that is all the chip reads of what isn't seen.</summary>
        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(Folder + "Boks")) return;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = f.sharedMesh;
                if (f.name != "Place") { Pack(mesh, mesh, mesh.triangles, f.name.StartsWith("Crowd")); continue; }
                var at = mesh.vertices;
                var all = mesh.triangles;
                var parts = new List<int>[5];
                for (int k = 0; k < parts.Length; k++) parts[k] = new List<int>();
                for (int i = 0; i < all.Length; i += 3)
                {
                    Vector3 a = at[all[i]], b = at[all[i + 1]], c = at[all[i + 2]], low = Vector3.Min(a, Vector3.Min(b, c)), high = Vector3.Max(a, Vector3.Max(b, c));
                    int part = low.z > Ahead ? 1 : high.z < -Ahead ? 2 : high.x < -Aside ? 3 : low.x > Aside ? 4 : 0;
                    for (int k = 0; k < 3; k++) parts[part].Add(all[i + k]);
                }
                var whole = Object.Instantiate(mesh);
                for (int k = 1; k < parts.Length; k++)
                {
                    if (parts[k].Count == 0) continue;
                    var go = new GameObject("Place " + Names[k]);
                    go.transform.SetParent(f.transform.parent, false);
                    go.transform.SetLocalPositionAndRotation(f.transform.localPosition, f.transform.localRotation);
                    go.transform.localScale = f.transform.localScale;
                    var part = new Mesh { name = go.name };
                    Pack(whole, part, parts[k].ToArray(), false);
                    context.AddObjectToAsset(go.name, part);
                    go.AddComponent<MeshFilter>().sharedMesh = part;
                    go.AddComponent<MeshRenderer>();
                }
                Pack(whole, mesh, parts[0].ToArray(), false);
                Object.DestroyImmediate(whole);
            }
        }

        const float Ahead = 2.4f, Aside = 3.2f;
        static readonly string[] Names = { "", "Ahead", "Behind", "Left", "Right" };

        /// <summary>These triangles of one mesh as (or into) another, with small corners.</summary>
        static void Pack(Mesh from, Mesh to, int[] triangles, bool people)
        {
            var at = from.vertices;
            var colour = from.colors;
            var uv = from.uv;
            var who = from.uv2;
            var now = new int[at.Length];
            var used = new List<int>();
            for (int i = 0; i < triangles.Length; i++)
            {
                int v = triangles[i];
                if (now[v] == 0) { used.Add(v); now[v] = used.Count; }
                triangles[i] = now[v] - 1;
            }
            int n = used.Count, each = people ? 3 : 2;
            var place = new NativeArray<Vector3>(n, Allocator.Temp);
            var look = new NativeArray<uint>(n * each, Allocator.Temp);
            var bounds = new Bounds(at[used[0]], Vector3.zero);
            for (int i = 0; i < n; i++)
            {
                int v = used[i];
                place[i] = at[v];
                bounds.Encapsulate(at[v]);
                Color32 c = colour[v];
                look[i * each] = c.r | (uint)c.g << 8 | (uint)c.b << 16 | (uint)c.a << 24;
                look[i * each + 1] = Unit(uv[v].x) | Unit(uv[v].y) << 16;
                if (people) look[i * each + 2] = Mathf.FloatToHalf(who[v].x) | (uint)Mathf.FloatToHalf(who[v].y) << 16;
            }
            to.Clear();
            var layout = new List<VertexAttributeDescriptor>
            {
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 2, 1),
            };
            if (people) layout.Add(new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 2, 1));
            to.SetVertexBufferParams(n, layout.ToArray());
            to.SetVertexBufferData(place, 0, 0, n, 0);
            to.SetVertexBufferData(look, 0, 0, look.Length, 1);
            to.indexFormat = IndexFormat.UInt16;
            to.SetTriangles(triangles, 0, false);
            to.bounds = bounds;
            if (n > 65535) Debug.LogError($"[RingArt] {from.name}: {n} corners in one part");
            place.Dispose();
            look.Dispose();
        }

        static uint Unit(float x) => (uint)Mathf.RoundToInt(Mathf.Clamp01(x) * 65535f);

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
            bool ball = assetPath.EndsWith("_light.png"), sheet = assetPath.EndsWith("_ui.png"), faces = assetPath.EndsWith("_faces.png");
            t.sRGBTexture = !ball;
            t.mipmapEnabled = !ball;  // (the sheet too: the box draws it at two thirds of its size)
            t.maxTextureSize = 4096;
            if (!ball && !sheet && !faces) t.anisoLevel = 4;  // (a canvas and floors, seen flat)
            t.textureCompression = ball ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 4096,
                format = ball ? TextureImporterFormat.RGBA32 : sheet ? TextureImporterFormat.ASTC_4x4 : faces ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6,
            });
        }
    }
}
