using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// A stretch of Vrapo!'s valley with small corners (2026-12-23): 16 bytes instead of 24, in two parts. First where the corner is and how much the wind
    /// moves it (four 16-bit numbers): that's all the GPU reads to find out what is seen at all. Then the colour (its square root) and the light (8-bit
    /// numbers), read only for what is. Tundu/VrapoPlace with <c>_PACKED</c> takes them apart again.
    /// </summary>
    static class VrapoPack
    {
        /// <summary>How far from its middle a stretch reaches (m): 16 bits over that are steps of under two millimetres. The shader has the same.</summary>
        static readonly Vector3 Range = new Vector3(48f, 24f, 30f);
        const float Brightest = 1.5f;

        public static void Pack(Mesh mesh)
        {
            mesh.Optimize();        // (triangles that share corners next to each other)
            Vector3[] at = mesh.vertices;
            Color[] colour = mesh.colors;
            Vector2[] light = mesh.uv;
            int[] triangles = mesh.triangles;
            var bounds = mesh.bounds;
            if (at.Length == 0) return;
            if (at.Length > 65535 || colour.Length != at.Length || light.Length != at.Length) { Debug.LogError($"[VrapoPack] {mesh.name}: {at.Length} corners, {colour.Length} colours, {light.Length} lights"); return; }

            var place = new NativeArray<short>(at.Length * 4, Allocator.Temp);
            var look = new NativeArray<Color32>(at.Length * 2, Allocator.Temp);
            float most = 0f;
            for (int i = 0; i < at.Length; i++)
            {
                for (int k = 0; k < 3; k++)
                {
                    float q = at[i][k] / Range[k];
                    most = Mathf.Max(most, Mathf.Abs(q));
                    place[i * 4 + k] = Short(q);
                }
                place[i * 4 + 3] = Short(colour[i].a);
                look[i * 2] = new Color(colour[i].r, colour[i].g, colour[i].b, 1f);
                look[i * 2 + 1] = new Color(light[i].x / Brightest, light[i].y / Brightest, 0f, 0f);
            }
            if (most > 1f) Debug.LogError($"[VrapoPack] {mesh.name} reaches {most:0.00} of the range: make Range larger, here and in VrapoPlace.shader");
            var index = new NativeArray<ushort>(triangles.Length, Allocator.Temp);
            for (int i = 0; i < triangles.Length; i++) index[i] = (ushort)triangles[i];

            mesh.Clear();
            mesh.SetVertexBufferParams(at.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.SNorm16, 4, 0),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4, 1));
            mesh.SetVertexBufferData(place, 0, 0, place.Length, 0);
            mesh.SetVertexBufferData(look, 0, 0, look.Length, 1);
            mesh.SetIndexBufferParams(index.Length, IndexFormat.UInt16);
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            mesh.SetIndexBufferData(index, 0, 0, index.Length, quiet);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, index.Length) { bounds = bounds, firstVertex = 0, vertexCount = at.Length }, quiet);
            mesh.bounds = bounds;
            place.Dispose(); look.Dispose(); index.Dispose();
        }

        static short Short(float q) => (short)Mathf.RoundToInt(Mathf.Clamp(q, -1f, 1f) * 32767f);
    }
}
