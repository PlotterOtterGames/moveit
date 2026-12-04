using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Tests
{
    /// <summary>
    /// Making a chibi the cheap way (2026-11-25: each character a copy of its model's armature, the pieces read from the
    /// model, which pieces are closed from the import's table) gives exactly what the old way gave: for every piece of every
    /// model, and whole looks, the same merged mesh value for value with the same bones; a character is its armature and its
    /// merged mesh, nothing else. The old way is kept here as the reference (<see cref="OldMerge"/>, the code as it was).
    /// </summary>
    public sealed class ChibiBuildTests
    {
        static readonly string[] ModelNames = { "Chibi", "Chibi_Low", "Heroine" };

        static GameObject Asset(string model)
        {
            var asset = Resources.Load<GameObject>($"Chibi/{model}");
            Assert.IsNotNull(asset, $"Resources/Chibi/{model}");
            return asset;
        }

        static string[] PiecesOf(string model) =>
            Asset(model).GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r => r.name).ToArray();

        static string[] Outermost(ChibiLook look) => look.Pieces().Reverse().ToArray();

        static readonly ChibiLook[] Looks =
            { ChibiLook.CapKid(), ChibiLook.CatGirl(), ChibiLook.DevilGirl(), ChibiLook.HeadphonesKid(), new ChibiLook() };

        [TearDown]
        public void TearDown() => Chibi.ForgetArmatures();

        [Test]
        public void TheImportsTable_SaysWhichPiecesAreClosed_EveryPieceOfEveryModel()
        {
            int closed = 0, pieces = 0;
            foreach (string model in ModelNames)
                foreach (var smr in Asset(model).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Assert.IsTrue(Chibi.ClosedInTable(model, smr.name, smr.sharedMesh, out bool inTable),
                                  $"{model}'s {smr.name} isn't in Resources/Chibi/ChibiClosed as it is now (MoveIt → Chibi → Write Closed Table)");
                    Assert.AreEqual(Chibi.IsClosedSurface(smr.sharedMesh), inTable, $"{model}'s {smr.name}");
                    pieces++;
                    if (inTable) closed++;
                }
            Debug.Log($"[ChibiBuildTests] {pieces} pieces, {closed} closed");
            Assert.Greater(closed, 0);
            Assert.Less(closed, pieces);
        }

        [Test]
        public void EveryPiece_AndWholeLooks_MergeExactlyAsTheOldWayDid()
        {
            foreach (string model in ModelNames)
            {
                bool split = model != "Chibi_Low";   // the low-detail copy is one submesh
                var all = PiecesOf(model);
                var sets = all.Select(p => new[] { p }).ToList();
                sets.Add(all.Reverse().ToArray());   // every piece in one mesh: past 65,000 vertices, 32-bit indices
                if (model != "Heroine") sets.AddRange(Looks.Select(Outermost));
                foreach (var pieces in sets) SameMesh(model, pieces, split);
            }
        }

        static readonly ChibiLook Fairy = new ChibiLook
        {
            Name = "Fairy", Model = "Heroine", Hair = "Wavy", Hat = "Tiara", Ears = null, Accessory = "Choker", Top = "Bodice",
            Bottom = "PetalSkirt", Shoes = "Boots", Back = null,
        };

        [Test]
        public void ACharacter_IsItsArmatureAndItsMesh_ItsHeadAndFaceWork()
        {
            foreach (var look in Looks.Append(Fairy))
            {
                string model = look.IsChibi ? "Chibi" : look.Model;
                var chibi = Chibi.Create("Test", look, null);
                try
                {
                    Assert.IsTrue(chibi.gameObject.activeSelf);
                    Assert.IsNull(chibi.GetComponent<Animator>());
                    var renderers = chibi.GetComponentsInChildren<Renderer>(true);
                    Assert.AreEqual(1, renderers.Length, $"{look.Name}: only the merged mesh, none of the wardrobe");
                    var smr = (SkinnedMeshRenderer)renderers[0];
                    var mesh = Chibi.MergeForTests(model, Outermost(look), true, out var bones);
                    Object.DestroyImmediate(mesh);
                    CollectionAssert.AreEqual(bones, smr.bones.Select(b => b.name).ToArray(), look.Name);
                    foreach (var b in smr.bones) Assert.IsTrue(b != null && b.IsChildOf(chibi.transform), $"{look.Name}: bones");
                    // a bone found by name is that bone: the names are unique
                    var names = chibi.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList();
                    Assert.AreEqual(names.Count, names.Distinct().Count(), $"{look.Name}: names twice");
                    BonesFound(model, chibi);
                    FaceAndHeadWork(chibi, look.Name);
                    if (!look.IsChibi) continue;
                    chibi.Low = true;
                    var low = (SkinnedMeshRenderer)chibi.Renderer;
                    Assert.AreNotSame(smr, low);
                    foreach (var b in low.bones) Assert.IsTrue(b != null && b.IsChildOf(chibi.transform), $"{look.Name}: low-detail bones");
                }
                finally
                {
                    Object.DestroyImmediate(chibi.gameObject);
                }
            }
        }

        /// <summary>
        /// Every bone a character poses, and the face's, is found: the model's bone of that name, at the same place in its
        /// armature (until 2026-11-26 the head and the face's bones were the wardrobe's pieces of those names, which went at
        /// the frame's end: on the chibi "Head", "Eyes", "EyesHappy", "Mouth", "MouthOpen", "MouthSad").
        /// </summary>
        static void BonesFound(string model, Chibi chibi)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var smr in Asset(model).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var b in smr.bones)
                    if (b != null) bones[b.name] = b;
            foreach (var kv in chibi.NamedBonesForTests())
            {
                Assert.IsTrue(kv.Value != null, $"{model}'s {kv.Key} isn't found");
                Assert.IsNull(kv.Value.GetComponent<Renderer>(), $"{model}'s {kv.Key} is a piece, not the bone");
                Assert.IsTrue(bones.TryGetValue(kv.Value.name, out var bone), $"{model}'s {kv.Key} ({kv.Value.name}) is no bone of its pieces");
                Assert.AreEqual(PathOf(bone), PathOf(kv.Value), $"{model}'s {kv.Key}");
            }
        }

        /// <summary>One expression at a time (each face bone's scale shows or hides its part), the eyes blink by
        /// themselves, the head turns; the head's middle is where the cameras and effects aim (its old fallback, 1.175 m up,
        /// was all they ever got before 2026-11-26).</summary>
        static void FaceAndHeadWork(Chibi chibi, string who)
        {
            var bone = chibi.NamedBonesForTests();
            bool Shown(string part) => bone[part].localScale.x > 0.5f;
            var faces = new (Chibi.Face face, string[] shown)[]
            {
                (Chibi.Face.Smile, new[] { "Eyes", "Mouth" }), (Chibi.Face.Grin, new[] { "Eyes", "MouthOpen" }),
                (Chibi.Face.Happy, new[] { "EyesHappy", "MouthOpen" }), (Chibi.Face.Sad, new[] { "Eyes", "MouthSad" }),
            };
            foreach (var (face, shown) in faces)
            {
                chibi.SetFace(face);
                foreach (string part in new[] { "Eyes", "EyesHappy", "Mouth", "MouthOpen", "MouthSad" })
                    Assert.AreEqual(shown.Contains(part), Shown(part), $"{who}, {face}: {part}");
            }
            chibi.SetFace(Chibi.Face.Smile);
            var rest = bone["Head"].rotation;
            chibi.TurnHead(20f, 0f);
            Assert.AreEqual(20f, Quaternion.Angle(rest, bone["Head"].rotation), 0.5f, $"{who}: the head turns");
            // the games' look-at maths: yaw + = toward its right (+X, it faces +Z), pitch + = down. A point a metre ahead of
            // the head at rest, carried with the head bone
            var head = bone["Head"];
            var root = chibi.transform;
            chibi.TurnHead(0f, 0f);
            var ahead = head.InverseTransformPoint(head.position + root.forward);
            Vector3 Looking() => root.InverseTransformDirection(head.TransformPoint(ahead) - head.position);
            chibi.TurnHead(30f, 0f);
            Assert.AreEqual(0.5f, Looking().x, 0.02f, $"{who}: yaw + turns the face to its right");
            chibi.TurnHead(0f, 25f);
            Assert.AreEqual(-Mathf.Sin(25f * Mathf.Deg2Rad), Looking().y, 0.02f, $"{who}: pitch + bows the head");
            chibi.TurnHead(0f, 0f);
            var fallback = chibi.transform.position + chibi.transform.up * 1.175f * chibi.transform.lossyScale.y;
            Debug.Log($"[ChibiBuildTests] {who}: the head's middle {chibi.HeadPosition:F3}, the old fallback {fallback:F3} " +
                      $"({Vector3.Distance(chibi.HeadPosition, fallback):F3} m apart)");
        }

        static string PathOf(Transform t)
        {
            string path = "";
            for (; t.parent != null; t = t.parent) path = "/" + t.name + path;
            return path;
        }

        // ---------------------------------------------------------------- comparing with the old way

        static void SameMesh(string model, string[] pieces, bool split)
        {
            string what = $"{model}: {string.Join("+", pieces)}";
            var old = OldMerge(model, pieces, split, out var oldBones);
            var now = Chibi.MergeForTests(model, pieces, split, out var newBones);
            try
            {
                CollectionAssert.AreEqual(oldBones, newBones, $"{what}: the bones");
                Assert.AreEqual(old.indexFormat, now.indexFormat, $"{what}: the index format");
                Assert.AreEqual(old.subMeshCount, now.subMeshCount, $"{what}: submeshes");
                Same(old.vertices, now.vertices, what, "vertices");
                Same(old.normals, now.normals, what, "normals");
                var a = new List<Vector2>();
                var b = new List<Vector2>();
                old.GetUVs(1, a);
                now.GetUVs(1, b);
                Same(a.ToArray(), b.ToArray(), what, "uv1");
                for (int sub = 0; sub < old.subMeshCount; sub++)
                {
                    Same(old.GetTriangles(sub), now.GetTriangles(sub), what, $"submesh {sub}'s triangles");
                    SubMeshDescriptor x = old.GetSubMesh(sub), y = now.GetSubMesh(sub);
                    Assert.AreEqual(x.indexStart, y.indexStart, what);
                    Assert.AreEqual(x.indexCount, y.indexCount, what);
                    Assert.AreEqual(x.firstVertex, y.firstVertex, what);
                    Assert.AreEqual(x.vertexCount, y.vertexCount, what);
                    Assert.AreEqual(x.topology, y.topology, what);
                    Assert.IsTrue(x.bounds.Equals(y.bounds), $"{what}: submesh {sub}'s bounds");
                }
                Same(old.bindposes, now.bindposes, what, "bind poses");
                Same(old.GetBonesPerVertex().ToArray(), now.GetBonesPerVertex().ToArray(), what, "bones a vertex");
                Same(old.GetAllBoneWeights().ToArray(), now.GetAllBoneWeights().ToArray(), what, "bone weights");
                Assert.IsTrue(old.bounds.Equals(now.bounds), $"{what}: the bounds");
            }
            finally
            {
                Object.DestroyImmediate(old);
                Object.DestroyImmediate(now);
            }
        }

        static void Same<T>(T[] expected, T[] actual, string what, string part) where T : IEquatable<T>
        {
            Assert.AreEqual(expected.Length, actual.Length, $"{what}: {part}' count");
            for (int i = 0; i < expected.Length; i++)
                if (!expected[i].Equals(actual[i]))
                    Assert.Fail($"{what}: {part}[{i}] {actual[i]}, the old way {expected[i]}");
        }

        static readonly Dictionary<Mesh, bool> Closed = new Dictionary<Mesh, bool>();

        /// <summary>The merge as Chibi did it until 2026-11-25 (the pieces of the model itself, bones the model's own
        /// transforms, closedness worked out), the mesh kept readable.</summary>
        static Mesh OldMerge(string model, string[] pieces, bool split, out string[] boneNames)
        {
            var all = Asset(model).GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var parts = new List<SkinnedMeshRenderer>();
            foreach (string piece in pieces)
            {
                var smr = Array.Find(all, r => r.name == piece);
                if (smr != null) parts.Add(smr);
            }
            var bones = new List<Transform>();
            foreach (var smr in parts)
                foreach (var t in smr.bones)
                    if (!bones.Contains(t)) bones.Add(t);
            boneNames = bones.Select(t => t.name).ToArray();
            var index = new Dictionary<Transform, int>();
            for (int i = 0; i < bones.Count; i++) index[bones[i]] = i;
            var bind = new Matrix4x4[bones.Count];
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv1 = new List<Vector2>();
            var tris = new List<int>();
            var closedTris = new List<int>();
            var perVertex = new List<byte>();
            var weights = new List<BoneWeight1>();
            var tv = new List<Vector3>();
            var tn = new List<Vector3>();
            var tu = new List<Vector2>();
            var tt = new List<int>();
            foreach (var smr in parts)
            {
                var m = smr.sharedMesh;
                var map = new int[smr.bones.Length];
                for (int i = 0; i < smr.bones.Length; i++)
                {
                    map[i] = index[smr.bones[i]];
                    bind[map[i]] = m.bindposes[i];
                }
                int start = verts.Count;
                m.GetVertices(tv);
                verts.AddRange(tv);
                m.GetNormals(tn);
                normals.AddRange(tn);
                m.GetUVs(1, tu);
                if (tu.Count != tv.Count) tu = new List<Vector2>(new Vector2[tv.Count]);
                uv1.AddRange(tu);
                if (!Closed.TryGetValue(m, out bool closed)) Closed[m] = closed = Chibi.IsClosedSurface(m);
                var into = split && closed ? closedTris : tris;
                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    m.GetTriangles(tt, sub);
                    foreach (int i in tt) into.Add(start + i);
                }
                var counts = m.GetBonesPerVertex();
                var allWeights = m.GetAllBoneWeights();
                perVertex.AddRange(counts);
                foreach (var w in allWeights) weights.Add(new BoneWeight1 { boneIndex = map[w.boneIndex], weight = w.weight });
            }
            var mesh = new Mesh { name = "old way" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(1, uv1);
            mesh.subMeshCount = split ? 2 : 1;
            mesh.SetTriangles(tris, 0);
            if (split) mesh.SetTriangles(closedTris, 1);
            using (var c = new NativeArray<byte>(perVertex.ToArray(), Allocator.Temp))
            using (var w = new NativeArray<BoneWeight1>(weights.ToArray(), Allocator.Temp))
                mesh.SetBoneWeights(c, w);
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
