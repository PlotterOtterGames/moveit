using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Sports
{
    /// <summary>
    /// A venue's crowd: one quad a taken seat (Tundu/Crowd draws a person from the atlas rendered from the athletes'
    /// model), a few big meshes. They bob along all the time; <see cref="Cheer"/> makes them stand and jump with their
    /// arms up (the keenest first) and settles back over a few seconds. One crowd at a time sets the global
    /// _CrowdCheer.
    /// </summary>
    public sealed class Fans : MonoBehaviour
    {
        const float Width = 1.05f, Height = 1.45f, Below = 0.27f, DepthStep = 0.03f;
        const int PerMesh = 15000;

        float _level, _target, _holdUntil;
        float _base = 0.04f;
        public int People { get; private set; }

        static readonly int ClapBoxId = Shader.PropertyToID("_ClapBox"), CheerBoxId = Shader.PropertyToID("_CheerBox");

        /// <summary>
        /// Where the people are in an atlas's cells (x0, y0, x1, y1, y up from the cell's bottom), clapping and cheering:
        /// Tundu/Crowd draws only that part of each quad. Measured from the atlases' alpha (at least half: what the shader
        /// keeps) and widened ~5 texels for the smaller mip levels: Sporte!'s crowd (art/sports/crowd.py, also Volejboll!'s,
        /// Gara!'s and Superboks!'s) claps in 0.219-0.781 x 0-0.847 of a cell and cheers in 0.055-0.945 x 0-0.994 (2026-11-26).
        /// Shpata!'s chibi crowds fill their cells: not listed, drawn whole.
        /// </summary>
        static (Vector4 clap, Vector4 cheer)? BoxesFor(Material material)
        {
            var atlas = material != null && material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
            if (atlas == null) return null;
            return atlas.name == "crowd_atlas"
                ? (new Vector4(0.18f, 0f, 0.82f, 0.88f), new Vector4(0.02f, 0f, 0.98f, 1f))
                : ((Vector4, Vector4)?)null;
        }

        public static Fans Build(Transform parent, string seatsText, Material material, int seed, float occupancy)
        {
            var go = new GameObject("Fans");
            go.transform.SetParent(parent, false);
            var fans = go.AddComponent<Fans>();
            var seats = Venue.ParseSeats(seatsText);
            // Lower rows first: they're nearer every camera on the field, and an alpha-tested quad writes its depth only
            // after it's shaded, so drawing them first lets the depth test skip the parts of the rows behind they hide.
            // Sorted through their indices (the same comparisons, so the same order as sorting the seats themselves, and
            // the same people on the same seats), so each seat keeps its place in the file for the depth step below
            var order = new List<int>(seats.Count);
            for (int i = 0; i < seats.Count; i++) order.Add(i);
            order.Sort((a, b) => seats[a].y.CompareTo(seats[b].y));
            var rng = new System.Random(seed);
            var verts = new List<Vector3>();
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var uv2 = new List<Vector3>();
            var tris = new List<int>();
            int chunk = 0;
            var boxes = BoxesFor(material);

            void Flush()
            {
                if (verts.Count == 0) return;
                var mesh = new Mesh { name = $"Fans {chunk}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uv0);
                mesh.SetUVs(1, uv1);
                mesh.SetUVs(2, uv2);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                var part = new GameObject($"Fans {chunk++}");
                part.transform.SetParent(go.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = part.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                if (boxes.HasValue)
                {
                    // on the renderers, not the material: several games draw their crowds with the same material asset
                    var block = new MaterialPropertyBlock();
                    block.SetVector(ClapBoxId, boxes.Value.clap);
                    block.SetVector(CheerBoxId, boxes.Value.cheer);
                    r.SetPropertyBlock(block);
                }
                verts.Clear();
                uv0.Clear();
                uv1.Clear();
                uv2.Clear();
                tris.Clear();
            }

            foreach (int i in order)
            {
                var s = seats[i];
                if (rng.NextDouble() > occupancy) continue;
                float yaw = s.w * Mathf.Deg2Rad;
                var right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw)) * (Width / 2f);
                // Neighbours on a row (next to each other in the file) a few centimetres apart in depth: their quads
                // overlap (the chibis' big heads in Shpata!'s crowds fill their quads' width), and two quads in one plane
                // fight over the depth wherever both are opaque (speckled blocks on the box, 2026-11-26)
                var step = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * (DepthStep * (i % 3));
                var bottom = new Vector3(s.x, s.y - Below, s.z) + step;
                var up = Vector3.up * Height;
                int b = verts.Count;
                verts.Add(bottom - right);
                verts.Add(bottom - right + up);
                verts.Add(bottom + right + up);
                verts.Add(bottom + right);
                uv0.Add(new Vector2(0f, 0f));
                uv0.Add(new Vector2(0f, 1f));
                uv0.Add(new Vector2(1f, 1f));
                uv0.Add(new Vector2(1f, 0f));
                var person = new Vector2(rng.Next(16), (float)rng.NextDouble());
                // the quad's width along the world (left edge to right) and its height: Tundu/Crowd shrinks it to where
                // the person is in the cell
                var quad = new Vector3(right.x * 2f, right.z * 2f, Height);
                for (int k = 0; k < 4; k++)
                {
                    uv1.Add(person);
                    uv2.Add(quad);
                }
                tris.Add(b);
                tris.Add(b + 1);
                tris.Add(b + 2);
                tris.Add(b);
                tris.Add(b + 2);
                tris.Add(b + 3);
                fans.People++;
                if (verts.Count >= PerMesh * 4) Flush();
            }
            Flush();
            return fans;
        }

        /// <summary>The crowd cheers: <paramref name="amount"/> 0..1 of them on their feet, for a few seconds.</summary>
        public void Cheer(float amount = 1f, float seconds = 2.5f)
        {
            _target = Mathf.Max(_target, Mathf.Clamp01(amount));
            _holdUntil = Mathf.Max(_holdUntil, Time.time + seconds);
        }

        /// <summary>How excited they are when nothing happens (a tense moment: a little more).</summary>
        public void Buzz(float level) => _base = Mathf.Clamp01(level);

        void Update()
        {
            if (Time.time > _holdUntil) _target = _base;
            _level = Mathf.MoveTowards(_level, _target, Time.deltaTime * (_target > _level ? 3f : 0.6f));
            Shader.SetGlobalFloat("_CrowdCheer", _level);
        }
    }
}
