using System.Collections.Generic;
using MoveIt.Games.Volley;
using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>How Volejboll!'s art comes in (art/volley, tools/volley): the beach is only meshes whose light is in their corners; the light ball, the ground's
    /// picture, the grain and the foam are numbers, not colours. VolleyPlayers.fbx is made by hand in Blender (art/volley/players.blend): each person's materials are
    /// baked into their mesh's colours here (<see cref="VolleyRig"/>), so a new colour, a new shape or new hair needs nothing but an export.</summary>
    public sealed class VolleyArtImport : AssetPostprocessor
    {
        const string Folder = "Assets/Games/Volley/Art/", People = Folder + "VolleyPlayers.fbx";
        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var m = (ModelImporter)assetImporter;
            bool people = assetPath == People;
            m.materialImportMode = people ? ModelImporterMaterialImportMode.ImportStandard : ModelImporterMaterialImportMode.None;
            m.materialLocation = ModelImporterMaterialLocation.InPrefab;
            m.useSRGBMaterialColor = false;   // (Blender writes light, not paint)
            m.animationType = people ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            m.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            m.optimizeGameObjects = false;
            m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = m.importVisibility = false;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.None;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.weldVertices = true;
            m.isReadable = people;
            m.optimizeMeshPolygons = m.optimizeMeshVertices = true;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (assetPath != People) return;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bones = r.bones;
                var map = new int[bones.Length];
                Transform hips = null;
                for (int i = 0; i < bones.Length; i++)
                {
                    map[i] = VolleyRig.BoneOf(bones[i].name);
                    if (map[i] == 0) hips = bones[i];
                    if (map[i] < 0) context.LogImportWarning($"[Volley] {r.name}: the bone {bones[i].name} is none of the skeleton's; what hangs on it follows the hips");
                }
                if (hips == null) { context.LogImportError($"[Volley] {r.name} has no Hips bone"); continue; }
                // where a corner is as the person stands in Blender, their own feet's middle the origin
                var mesh = r.sharedMesh;
                var poses = mesh.bindposes;
                var to = new Matrix4x4[bones.Length];
                var under = Matrix4x4.Translate(-new Vector3(hips.position.x, 0f, hips.position.z));
                for (int i = 0; i < bones.Length; i++) to[i] = under * bones[i].localToWorldMatrix * poses[i];
                Bake(mesh, r.sharedMaterials, to, map);
                var go = r.gameObject;
                Object.DestroyImmediate(r);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>();
            }
        }

        static void Bake(Mesh mesh, Material[] materials, Matrix4x4[] to, int[] map)
        {
            Vector3[] v = mesh.vertices, n = mesh.normals;
            var uv = mesh.uv;
            var w = mesh.boneWeights;
            var at = new List<Vector3>();
            var normal = new List<Vector3>();
            var colour = new List<Color32>();
            var where = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var corners = new List<int>();
            // (the face's skin is the skin's, whatever its own material says)
            Color? skin = null;
            foreach (var m in materials) if (m != null && m.name.IndexOf("Skin", System.StringComparison.OrdinalIgnoreCase) >= 0) skin = m.color;
            var pairs = new List<(int bone, float much)>(4);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var m = s < materials.Length ? materials[s] : null;
                string name = m != null ? m.name : "";
                bool face = VolleyRig.IsFace(name), picture = VolleyRig.HasPicture(name);
                Color32 c = face && skin.HasValue ? skin.Value : m != null ? m.color : Color.white;
                c.a = VolleyRig.StuffOf(name);
                var made = new Dictionary<int, int>();
                foreach (int i in mesh.GetTriangles(s))
                {
                    if (!made.TryGetValue(i, out int k))
                    {
                        k = made[i] = at.Count;
                        colour.Add(c);
                        where.Add(picture && i < uv.Length ? uv[i] : VolleyRig.Clear);
                        if (map == null) { at.Add(to[0].MultiplyPoint3x4(v[i])); normal.Add(to[0].MultiplyVector(n[i]).normalized); }
                        else
                        {
                            var b = w[i];
                            var q = to[b.boneIndex0];   // (everyone stands still: any of its bones will do)
                            at.Add(q.MultiplyPoint3x4(v[i]));
                            normal.Add(q.MultiplyVector(n[i]).normalized);
                            // its two strongest bones, ours
                            pairs.Clear();
                            pairs.Add((Mathf.Max(0, map[b.boneIndex0]), b.weight0));
                            foreach (var (bone, much) in new[] { (b.boneIndex1, b.weight1), (b.boneIndex2, b.weight2), (b.boneIndex3, b.weight3) }) if (much > 0.01f) pairs.Add((Mathf.Max(0, map[bone]), much));
                            float sum = pairs[0].much + (pairs.Count > 1 ? pairs[1].much : 0f);
                            weights.Add(new BoneWeight { boneIndex0 = pairs[0].bone, weight0 = pairs[0].much / sum, boneIndex1 = pairs.Count > 1 ? pairs[1].bone : 0, weight1 = pairs.Count > 1 ? pairs[1].much / sum : 0f });
                        }
                    }
                    corners.Add(k);
                }
            }
            mesh.Clear();
            mesh.SetVertices(at);
            mesh.SetNormals(normal);
            mesh.SetColors(colour);
            mesh.SetUVs(0, where);
            mesh.SetTriangles(corners, 0);
            if (map != null) mesh.boneWeights = weights.ToArray();
            mesh.RecalculateBounds();
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.filterMode = FilterMode.Bilinear;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = false;  // (the colour under the clear is already painted there)
            t.npotScale = TextureImporterNPOTScale.None;
            bool ball = assetPath.EndsWith("_light.png"), ground = assetPath.EndsWith("_ground.png"), grain = assetPath.EndsWith("_sand.png"), foam = assetPath.EndsWith("_sea.png"), sheet = assetPath.EndsWith("_ui.png");
            bool repeats = grain || foam;
            t.sRGBTexture = !(ball || ground || grain || foam);
            t.wrapMode = repeats ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.mipmapEnabled = !ball;
            if (repeats) { t.anisoLevel = 4; }
            t.maxTextureSize = 4096;
            t.textureCompression = ball ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 4096,
                format = ball ? TextureImporterFormat.RGBA32 : sheet ? TextureImporterFormat.ASTC_4x4 : ground || repeats ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_5x5,
            });
        }
    }
}
