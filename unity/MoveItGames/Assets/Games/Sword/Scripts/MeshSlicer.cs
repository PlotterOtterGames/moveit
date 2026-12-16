using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// Cuts a closed, vertex-coloured mesh (Speed Slice's things, art/sword/slice.py) in two along a plane at runtime: each
    /// triangle goes to its side or is split, and the cut face is filled on both halves, its rim in one colour and its
    /// middle in another (a watermelon's pale rind round its red flesh, an egg's white round its yolk). Each half comes back
    /// with its pivot at its own middle (<paramref name="centreA"/>, <paramref name="centreB"/>: where it was in the
    /// thing's space), ready to tumble. A thing of ~1000 triangles takes well under a millisecond.
    /// </summary>
    public static class MeshSlicer
    {
        sealed class Half
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            public readonly Dictionary<int, int> Kept = new Dictionary<int, int>();
            public readonly Dictionary<long, int> OnEdge = new Dictionary<long, int>();
        }

        /// <summary>The plane (a point and a normal, in the mesh's space). Half A is on the normal's side.</summary>
        public static bool Cut(Mesh src, Vector3 point, Vector3 normal, Color rim, Color middle, out Mesh a, out Mesh b,
                               out Vector3 centreA, out Vector3 centreB)
        {
            a = b = null;
            centreA = centreB = Vector3.zero;
            if (src == null || !src.isReadable) return false;
            var verts = src.vertices;
            var norms = src.normals;
            var cols = src.colors;
            var uvs = src.uv;
            var tris = src.triangles;
            int n = verts.Length;
            bool hasN = norms.Length == n, hasC = cols.Length == n, hasU = uvs.Length == n;
            normal = normal.normalized;
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Vector3.Dot(verts[i] - point, normal);
            var A = new Half();
            var B = new Half();
            var segments = new List<(Vector3 p, Vector3 q)>();

            int Keep(Half h, int i)
            {
                if (h.Kept.TryGetValue(i, out int k)) return k;
                k = h.V.Count;
                h.V.Add(verts[i]);
                h.N.Add(hasN ? norms[i] : Vector3.up);
                h.C.Add(hasC ? cols[i] : Color.white);
                h.U.Add(hasU ? uvs[i] : Vector2.zero);
                h.Kept[i] = k;
                return k;
            }

            Vector3 Cross(int i, int j, out float t)
            {
                t = d[i] / (d[i] - d[j]);
                return Vector3.Lerp(verts[i], verts[j], t);
            }

            int Edge(Half h, int i, int j)
            {
                long key = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i;
                if (h.OnEdge.TryGetValue(key, out int k)) return k;
                var p = Cross(i, j, out float t);
                k = h.V.Count;
                h.V.Add(p);
                h.N.Add(hasN ? Vector3.Lerp(norms[i], norms[j], t).normalized : Vector3.up);
                h.C.Add(hasC ? Color.Lerp(cols[i], cols[j], t) : Color.white);
                h.U.Add(hasU ? Vector2.Lerp(uvs[i], uvs[j], t) : Vector2.zero);
                h.OnEdge[key] = k;
                return k;
            }

            void Tri(Half h, int x, int y, int z)
            {
                h.T.Add(x);
                h.T.Add(y);
                h.T.Add(z);
            }

            for (int t = 0; t < tris.Length; t += 3)
            {
                int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                bool s0 = d[i0] >= 0f, s1 = d[i1] >= 0f, s2 = d[i2] >= 0f;
                if (s0 == s1 && s1 == s2)
                {
                    var h = s0 ? A : B;
                    Tri(h, Keep(h, i0), Keep(h, i1), Keep(h, i2));
                    continue;
                }
                // rotate so the lone vertex comes first (the winding kept)
                int lone, x, y;
                if (s0 != s1 && s0 != s2) { lone = i0; x = i1; y = i2; }
                else if (s1 != s0 && s1 != s2) { lone = i1; x = i2; y = i0; }
                else { lone = i2; x = i0; y = i1; }
                bool loneA = d[lone] >= 0f;
                var hl = loneA ? A : B;
                var ho = loneA ? B : A;
                // the lone side: one triangle
                Tri(hl, Keep(hl, lone), Edge(hl, lone, x), Edge(hl, lone, y));
                // the other side: a quad
                int ex = Edge(ho, lone, x), ey = Edge(ho, lone, y);
                Tri(ho, ex, Keep(ho, x), Keep(ho, y));
                Tri(ho, ex, Keep(ho, y), ey);
                segments.Add((Cross(lone, x, out _), Cross(lone, y, out _)));
            }
            if (A.T.Count == 0 || B.T.Count == 0) return false;
            foreach (var loop in Loops(segments))
            {
                Cap(A, loop, -normal, rim, middle);
                Cap(B, loop, normal, rim, middle);
            }
            a = Build(A, src.name + " A", out centreA);
            b = Build(B, src.name + " B", out centreB);
            return true;
        }

        /// <summary>The cut's segments joined end to end into closed loops (ends matched by position).</summary>
        static List<List<Vector3>> Loops(List<(Vector3 p, Vector3 q)> segments)
        {
            var loops = new List<List<Vector3>>();
            var byEnd = new Dictionary<Vector3Int, List<int>>();
            Vector3Int K(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x * 2e4f), Mathf.RoundToInt(v.y * 2e4f), Mathf.RoundToInt(v.z * 2e4f));
            for (int i = 0; i < segments.Count; i++)
                foreach (var e in new[] { segments[i].p, segments[i].q })
                {
                    var k = K(e);
                    if (!byEnd.TryGetValue(k, out var l)) byEnd[k] = l = new List<int>();
                    l.Add(i);
                }
            var used = new bool[segments.Count];
            for (int s = 0; s < segments.Count; s++)
            {
                if (used[s]) continue;
                used[s] = true;
                var loop = new List<Vector3> { segments[s].p };
                var at = segments[s].q;
                for (int guard = 0; guard < segments.Count; guard++)
                {
                    loop.Add(at);
                    int next = -1;
                    foreach (int c in byEnd[K(at)])
                        if (!used[c]) { next = c; break; }
                    if (next < 0) break;
                    used[next] = true;
                    at = K(segments[next].p) == K(at) ? segments[next].q : segments[next].p;
                }
                if (loop.Count >= 3) loops.Add(loop);
            }
            return loops;
        }

        /// <summary>A loop filled as a fan from its middle, facing <paramref name="facing"/>: the rim's colour round its
        /// edge, the middle's at its centre.</summary>
        static void Cap(Half h, List<Vector3> loop, Vector3 facing, Color rim, Color middle)
        {
            var centre = Vector3.zero;
            foreach (var p in loop) centre += p;
            centre /= loop.Count;
            int c = h.V.Count;
            h.V.Add(centre);
            h.N.Add(facing);
            h.C.Add(middle);
            h.U.Add(Vector2.zero);
            int first = h.V.Count;
            foreach (var p in loop)
            {
                // a ring a little inside the edge keeps the rim a band, not a gradient all the way
                h.V.Add(p);
                h.N.Add(facing);
                h.C.Add(rim);
                h.U.Add(Vector2.zero);
            }
            int inner = h.V.Count;
            foreach (var p in loop)
            {
                h.V.Add(Vector3.Lerp(p, centre, 0.16f));
                h.N.Add(facing);
                h.C.Add(Color.Lerp(rim, middle, 0.85f));
                h.U.Add(Vector2.zero);
            }
            int n = loop.Count;
            void Face(int x, int y, int z)
            {
                var nrm = Vector3.Cross(h.V[y] - h.V[x], h.V[z] - h.V[x]);
                if (Vector3.Dot(nrm, facing) < 0f) { h.T.Add(x); h.T.Add(z); h.T.Add(y); }
                else { h.T.Add(x); h.T.Add(y); h.T.Add(z); }
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Face(first + i, first + j, inner + j);
                Face(first + i, inner + j, inner + i);
                Face(c, inner + i, inner + j);
            }
        }

        static Mesh Build(Half h, string name, out Vector3 centre)
        {
            var bounds = new Bounds(h.V[0], Vector3.zero);
            foreach (var v in h.V) bounds.Encapsulate(v);
            centre = bounds.center;
            for (int i = 0; i < h.V.Count; i++) h.V[i] -= centre;
            var m = new Mesh { name = name };
            if (h.V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(h.V);
            m.SetNormals(h.N);
            m.SetColors(h.C);
            m.SetUVs(0, h.U);
            m.SetTriangles(h.T, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
