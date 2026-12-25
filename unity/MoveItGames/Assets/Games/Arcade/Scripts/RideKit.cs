using System;
using System.Collections.Generic;
using MoveIt.Games.Volley;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Arcade
{
    /// <summary>The ride's models, pictures and materials, given by the scene (Editor/RideSceneBuilder.cs). The models are art/ride's: ride.blend is made to be changed by hand (its README).
    /// The riders are Volejboll!'s people, Dino is Vrapo!'s.</summary>
    [Serializable]
    public sealed class RideKit
    {
        public TextAsset world, things;
        public GameObject people, dino;
        public RuntimeAnimatorController dinoMoves;
        public Texture2D ui;
        public Material place, ground, hills, clouds, sea, sky, toy, folk, shadow, dinoSkin, effects;

        /// <summary>A corner of the fair's meshes as they lie in the file.</summary>
        public struct Corner16 { public long A, B; }
        public struct Corner24 { public long A, B, C; }

        readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();
        readonly Dictionary<Color, Material> _tinted = new Dictionary<Color, Material>();
        VolleyKit _folks;

        /// <summary>What Volejboll!'s figures need of a kit.</summary>
        public VolleyKit Folks => _folks ??= new VolleyKit { people = people, folk = folk, shadow = shadow };

        /// <summary>ride_things.bytes: every mesh in it by its name (togame.py write).</summary>
        public Mesh MeshOf(string name)
        {
            if (_meshes.Count == 0) Read();
            if (_meshes.TryGetValue(name, out var m)) return m;
            Debug.LogError($"[Ride] no model {name}: art/ride/run.sh --things");
            return null;
        }

        void Read()
        {
            var b = things.GetData<byte>();
            int at = 8, count = Int(b, at);
            at += 4;
            for (int i = 0; i < count; i++)
            {
                string name = Text(b, ref at);
                int nv = Int(b, at), ni = Int(b, at + 4);
                at += 8;
                var m = new Mesh { name = name };
                m.SetVertexBufferParams(nv, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
                    new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4));
                m.SetVertexBufferData(b.GetSubArray(at, nv * 24).Reinterpret<Corner24>(1), 0, 0, nv, 0, Quiet);
                at += nv * 24;
                at += Indices(m, b, at, nv, ni);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                _meshes[name] = m;
            }
        }

        public const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

        /// <summary>The triangles that follow a mesh's corners in the file; how many bytes they took.</summary>
        public static int Indices(Mesh m, NativeArray<byte> b, int at, int corners, int count)
        {
            bool wide = corners >= 65536;
            int bytes = count * (wide ? 4 : 2);
            m.SetIndexBufferParams(count, wide ? IndexFormat.UInt32 : IndexFormat.UInt16);
            if (wide) m.SetIndexBufferData(b.GetSubArray(at, bytes).Reinterpret<uint>(1), 0, 0, count, Quiet);
            else m.SetIndexBufferData(b.GetSubArray(at, bytes).Reinterpret<ushort>(1), 0, 0, count, Quiet);
            m.subMeshCount = 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, count), Quiet);
            return bytes;
        }

        public static int Int(NativeArray<byte> b, int at) => b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24;
        public static float Float(NativeArray<byte> b, int at) => BitConverter.Int32BitsToSingle(Int(b, at));
        public static Vector3 Three(NativeArray<byte> b, int at) => new Vector3(Float(b, at), Float(b, at + 4), Float(b, at + 8));
        public static string Text(NativeArray<byte> b, ref int at)
        {
            int n = Int(b, at);
            var c = new char[n];
            for (int i = 0; i < n; i++) c[i] = (char)b[at + 4 + i];
            at += 4 + n;
            return new string(c);
        }

        /// <summary>The toys' material in a colour (one each: whoever has the same is drawn together).</summary>
        public Material Toy(Color tint, float own = 0f)
        {
            var key = new Color(tint.r, tint.g, tint.b, own);
            if (_tinted.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(toy);
            m.SetColor("_Tint", tint);
            m.SetFloat("_Own", own);
            return _tinted[key] = m;
        }

        /// <summary>A mesh in the scene.</summary>
        public static MeshRenderer Put(string name, Mesh mesh, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            VolleyKit.Plain(r);
            return r;
        }
        public MeshRenderer Put(string mesh, Material material, Transform parent) => Put(mesh, MeshOf(mesh), material, parent);

        public void Destroy()
        {
            foreach (var m in _meshes.Values) UnityEngine.Object.Destroy(m);
            foreach (var m in _tinted.Values) UnityEngine.Object.Destroy(m);
            _meshes.Clear();
            _tinted.Clear();
        }
    }
}
