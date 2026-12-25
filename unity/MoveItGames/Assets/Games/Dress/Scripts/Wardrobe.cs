using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// The garments (art/dress/pack.py): every item's meshes from one file, made when they're first worn, and its picture (the light is baked into
    /// it: red = the light on the stuff, green = the shine, alpha = 1 where the chosen colour goes; elsewhere the colours as they are).
    /// </summary>
    public sealed class Wardrobe : IDisposable
    {
        [Serializable]
        public sealed class Piece
        {
            public string name, layer, ties, mode;
            public bool both;
            public float alpha;
            public float[] tip, middle;
            public int corners, at, triangles, tat, bone;
            /// <summary>A top's or a skirt's own measures (pack.py reads them off the mesh, torso lengths): how far down its hem is, half its width there, how far along
            /// the arm its sleeve goes. The player's own clothes show from there on.</summary>
            public float hem, wide, sleeve;
            /// <summary>Its sleeves are loose frills: they follow a raised arm only part of the way.</summary>
            public bool frill;
            [NonSerialized] public Mesh Mesh;
            [NonSerialized] public string Item;

            public bool Back => layer == "back";
            /// <summary>One of the doll's eyes or mouths (drawn with her body's material, one of each at a time).</summary>
            public bool Face => layer == "face of the doll";
            public Vector3 Middle => new Vector3(middle[0], middle[1], middle[2]);
            public HandMode Mode => mode switch
            {
                "upright" => HandMode.Upright, "hang" => HandMode.Hang, "float" => HandMode.Float, _ => HandMode.Along,
            };
        }

        [Serializable]
        public sealed class Item
        {
            public string id;
            public int shade;
            public Piece[] pieces;
            [NonSerialized] public Texture2D Picture;
        }

        [Serializable]
        sealed class File
        {
            public string[] bones;
            public Item[] items;
        }

        const int CornerSize = 32;
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),   // the picture
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 2),   // how much it swings, how much it faces the viewer
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.UNorm8, 4),    // four bones
            new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float16, 4),   // their shares
        };
        static readonly VertexAttributeDescriptor[] BodyLayout =
        {
            Layout[0], new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1), Layout[1], Layout[2], Layout[3], Layout[4],
        };

        readonly Dictionary<string, Item> _items = new Dictionary<string, Item>();
        readonly byte[] _data;
        public int PieceCount { get; }
        public IEnumerable<Item> Items => _items.Values;

        public Wardrobe(TextAsset json, TextAsset meshes, Texture2D[] pictures)
        {
            var file = JsonUtility.FromJson<File>(json.text);
            if (file.bones.Length != OutfitBody.BoneCount) throw new InvalidOperationException("The wardrobe's bones aren't the game's: run art/dress/run.sh --export");
            for (int i = 0; i < file.bones.Length; i++)
                if (file.bones[i] != ((Bone)i).ToString()) throw new InvalidOperationException($"Bone {i} is {file.bones[i]} in the wardrobe, {(Bone)i} in the game");
            _data = meshes.bytes;
            foreach (var it in file.items)
            {
                _items[it.id] = it;
                foreach (var p in it.pieces) p.Item = it.id;
                PieceCount += it.pieces.Length;
            }
            if (pictures != null)
                foreach (var t in pictures)
                    if (t != null && _items.TryGetValue(t.name, out var it)) it.Picture = t;
        }

        public Item Get(string id) => id != null && _items.TryGetValue(id, out var it) ? it : null;

        /// <summary>A piece's mesh (made the first time: copied as it lies in the file). The body gets a second set of numbers a corner (its shade)
        /// and its legs apart (submesh 1), so a long dress can hide them.</summary>
        public Mesh Mesh(Piece p)
        {
            if (p.Mesh != null) return p.Mesh;
            bool body = p.layer == "doll";
            var m = new Mesh { name = p.name };
            m.SetVertexBufferParams(p.corners, body || p.Face ? BodyLayout : Layout);
            const MeshUpdateFlags Quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            m.SetVertexBufferData(_data, p.at, 0, p.corners * CornerSize, 0, Quick);
            if (p.Face)     // nothing shades it
            {
                var white = new Color32[p.corners];
                for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
                m.SetVertexBufferData(white, 0, 0, white.Length, 1, Quick);
            }
            int n = p.triangles * 3;
            var tri = new ushort[n];
            Buffer.BlockCopy(_data, p.tat, tri, 0, n * 2);
            int upper = n;
            if (body)
            {
                // the arms, the rest, the legs. (The arms first: a player's body is only a shade laid on the picture, and the trunk's, drawn before an arm that
                // passes in front of it, showed through the arm as cracks)
                var sorted = new ushort[n];
                int a = 0;
                for (int part = 0; part < 3; part++)
                {
                    if (part == 2) upper = a;
                    for (int i = 0; i < n; i += 3)
                    {
                        bool leg = Leg(p, tri[i]) && Leg(p, tri[i + 1]) && Leg(p, tri[i + 2]);
                        if ((leg ? 2 : Arm(p, tri[i]) ? 0 : 1) != part) continue;
                        for (int k = 0; k < 3; k++) sorted[a++] = tri[i + k];
                    }
                }
                tri = sorted;
                m.MarkDynamic();
            }
            m.SetIndexBufferParams(n, IndexFormat.UInt16);
            m.SetIndexBufferData(tri, 0, 0, n, Quick);
            m.subMeshCount = body ? 2 : 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, upper), Quick);
            if (body) m.SetSubMesh(1, new SubMeshDescriptor(upper, n - upper), Quick);
            m.bounds = Everywhere;
            return p.Mesh = m;
        }

        /// <summary>The corners move on the graphics chip: nothing here knows where they end up, so nothing is culled.</summary>
        public static readonly Bounds Everywhere = new Bounds(new Vector3(1000f, 500f, 0f), new Vector3(8000f, 8000f, 4000f));

        /// <summary>A corner's place on the template.</summary>
        public Vector3 Corner(Piece p, int i)
        {
            int at = p.at + i * CornerSize;
            return new Vector3(BitConverter.ToSingle(_data, at), BitConverter.ToSingle(_data, at + 4), BitConverter.ToSingle(_data, at + 8));
        }

        bool Arm(Piece p, int corner)
        {
            int b = _data[p.at + corner * CornerSize + 20];
            return b >= (int)Bone.UpperL && b <= (int)Bone.HandR;
        }

        bool Leg(Piece p, int corner)
        {
            int b = _data[p.at + corner * CornerSize + 20];
            return b >= (int)Bone.ThighL && b <= (int)Bone.ShinR;
        }

        /// <summary>Darkens <paramref name="shade"/> (one byte a corner of the body, 255 = none) by what an item throws on the body.</summary>
        public void AddShade(Item item, byte[] shade)
        {
            if (item == null || item.shade < 0) return;
            for (int i = 0; i < shade.Length; i++) shade[i] = (byte)(shade[i] * _data[item.shade + i] / 255);
        }

        public void Dispose()
        {
            foreach (var it in _items.Values)
                foreach (var p in it.pieces)
                {
                    if (p.Mesh == null) continue;
                    if (Application.isPlaying) UnityEngine.Object.Destroy(p.Mesh);
                    else UnityEngine.Object.DestroyImmediate(p.Mesh);
                }
        }
    }
}
