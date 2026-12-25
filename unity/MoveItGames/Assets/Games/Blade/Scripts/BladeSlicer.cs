using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// Things that come apart where the sword went through them: a closed mesh cut by a plane into two closed ones, the new faces in the
    /// colours of its inside (a rind of <see cref="BladeLooks.Thing.RindShare"/> round the edge). The meshes come as drawn by
    /// Tundu/BladeFolk: colours in the corners, the stuff's number in their alpha.
    /// </summary>
    public static class BladeSlicer
    {
        const byte Stuff = 64;   // (bare: a little gloss)
        static readonly Dictionary<Mesh, Mesh> Drawn = new Dictionary<Mesh, Mesh>();

        /// <summary>The whole thing as it's drawn (the model's own colours are kept as roots: art/ring/common.py).</summary>
        public static Mesh Whole(Mesh model)
        {
            if (Drawn.TryGetValue(model, out var m) && m != null) return m;
            var from = model.colors;
            var colours = new Color32[from.Length];
            for (int i = 0; i < from.Length; i++) { Color32 c = from[i]; c.a = Stuff; colours[i] = c; }
            var uv = new Vector2[from.Length];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(0.01f, 0.99f);
            m = new Mesh { name = model.name + " drawn", vertices = model.vertices, normals = model.normals, colors32 = colours, uv = uv, triangles = model.triangles };
            m.RecalculateBounds();
            Drawn[model] = m;
            return m;
        }

        sealed class Half
        {
            public readonly List<Vector3> At = new List<Vector3>(), Normal = new List<Vector3>();
            public readonly List<Color32> Colour = new List<Color32>();
            public readonly List<int> Corners = new List<int>();
            readonly Dictionary<int, int> _same = new Dictionary<int, int>();

            public int Take(int i, Vector3[] at, Vector3[] n, Color32[] c)
            {
                if (_same.TryGetValue(i, out int k)) return k;
                k = Add(at[i], n[i], c[i]);
                _same[i] = k;
                return k;
            }
            public int Add(Vector3 at, Vector3 n, Color32 c) { At.Add(at); Normal.Add(n); Colour.Add(c); return At.Count - 1; }
            public void Tri(int a, int b, int c) { Corners.Add(a); Corners.Add(b); Corners.Add(c); }
            public Mesh Finish(string name)
            {
                var uv = new List<Vector2>(At.Count);
                for (int i = 0; i < At.Count; i++) uv.Add(new Vector2(0.01f, 0.99f));
                var m = new Mesh { name = name };
                m.SetVertices(At); m.SetNormals(Normal); m.SetColors(Colour); m.SetUVs(0, uv); m.SetTriangles(Corners, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>Cut by the plane through <paramref name="point"/> square to <paramref name="normal"/> (the mesh's own space): the part
        /// on the normal's side, and the other. Null if the plane misses it.</summary>
        public static (Mesh over, Mesh under)? Cut(Mesh drawn, Vector3 point, Vector3 normal, in BladeLooks.Thing look)
        {
            normal.Normalize();
            var at = drawn.vertices;
            var n = drawn.normals;
            var c = drawn.colors32;
            var tri = drawn.triangles;
            var side = new float[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                side[i] = Vector3.Dot(at[i] - point, normal);
                if (Mathf.Abs(side[i]) < 1e-5f) side[i] = 1e-5f;
            }
            Half over = new Half(), under = new Half();
            var edges = new List<(Vector3 a, Vector3 b)>();
            for (int t = 0; t < tri.Length; t += 3)
            {
                int a = tri[t], b = tri[t + 1], d = tri[t + 2];
                bool pa = side[a] > 0f, pb = side[b] > 0f, pd = side[d] > 0f;
                if (pa == pb && pb == pd)
                {
                    var h = pa ? over : under;
                    h.Tri(h.Take(a, at, n, c), h.Take(b, at, n, c), h.Take(d, at, n, c));
                    continue;
                }
                // turn it so that corner a is alone on its side
                if (pb != pa && pb != pd) (a, b, d) = (b, d, a);
                else if (pd != pa && pd != pb) (a, b, d) = (d, a, b);
                var one = side[a] > 0f ? over : under;
                var two = side[a] > 0f ? under : over;
                float u = side[a] / (side[a] - side[b]), v = side[a] / (side[a] - side[d]);
                Vector3 p = Vector3.Lerp(at[a], at[b], u), q = Vector3.Lerp(at[a], at[d], v);
                Vector3 np = Vector3.Lerp(n[a], n[b], u).normalized, nq = Vector3.Lerp(n[a], n[d], v).normalized;
                Color32 cp = Color32.Lerp(c[a], c[b], u), cq = Color32.Lerp(c[a], c[d], v);
                one.Tri(one.Take(a, at, n, c), one.Add(p, np, cp), one.Add(q, nq, cq));
                int tp = two.Add(p, np, cp), tq = two.Add(q, nq, cq), tb = two.Take(b, at, n, c), td = two.Take(d, at, n, c);
                two.Tri(tp, tb, td);
                two.Tri(tp, td, tq);
                // the edge of the wound, going round one way (the alone corner's side decides which)
                if (side[a] > 0f) edges.Add((p, q)); else edges.Add((q, p));
            }
            if (edges.Count < 3 || over.Corners.Count == 0 || under.Corners.Count == 0) return null;
            foreach (var loop in Loops(edges)) { Cap(over, loop, -normal, look); Cap(under, loop, normal, look); }
            return (over.Finish(drawn.name + " over"), under.Finish(drawn.name + " under"));
        }

        static List<List<Vector3>> Loops(List<(Vector3 a, Vector3 b)> edges)
        {
            // corners that lie together are one (the model lists them per face)
            static Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 4000f), Mathf.RoundToInt(p.y * 4000f), Mathf.RoundToInt(p.z * 4000f));
            var next = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < edges.Count; i++)
            {
                var k = Key(edges[i].a);
                if (Key(edges[i].b) == k) continue;
                if (!next.TryGetValue(k, out var l)) next[k] = l = new List<int>();
                l.Add(i);
            }
            var used = new bool[edges.Count];
            var loops = new List<List<Vector3>>();
            // (an edge nothing leads to first: where the model has a gap, the way round starts there and not in its middle)
            var led = new HashSet<Vector3Int>();
            foreach (var e in edges) led.Add(Key(e.b));
            var order = new List<int>(edges.Count);
            for (int i = 0; i < edges.Count; i++) if (!led.Contains(Key(edges[i].a))) order.Add(i);
            for (int i = 0; i < edges.Count; i++) order.Add(i);
            foreach (int i in order)
            {
                if (used[i] || Key(edges[i].a) == Key(edges[i].b)) continue;
                var loop = new List<Vector3>();
                int e = i;
                while (e >= 0 && !used[e])
                {
                    used[e] = true;
                    loop.Add(edges[e].a);
                    int go = -1;
                    if (next.TryGetValue(Key(edges[e].b), out var l)) foreach (int j in l) if (!used[j]) { go = j; break; }
                    e = go;
                }
                if (loop.Count >= 3) loops.Add(loop);
            }
            return loops;
        }

        static void Cap(Half h, List<Vector3> loop, Vector3 normal, in BladeLooks.Thing look)
        {
            var mid = Vector3.zero;
            foreach (var p in loop) mid += p;
            mid /= loop.Count;
            Color32 inside = look.Inside, rind = look.Rind, core = Color.Lerp(look.Inside, Color.white, 0.10f);
            inside.a = rind.a = core.a = Stuff;
            // which way round shows its face along the normal
            var turn = Vector3.zero;
            for (int i = 0; i < loop.Count; i++) turn += Vector3.Cross(loop[i] - mid, loop[(i + 1) % loop.Count] - mid);
            bool with = Vector3.Dot(turn, normal) > 0f;
            int c = h.Add(mid, normal, core), first = h.At.Count;
            foreach (var p in loop)
            {
                var inner = Vector3.Lerp(p, mid, look.RindShare);
                h.Add(p, normal, rind); h.Add(inner, normal, rind); h.Add(inner, normal, inside);
            }
            for (int i = 0; i < loop.Count; i++)
            {
                int a = first + i * 3, b = first + (i + 1) % loop.Count * 3;
                if (with) { h.Tri(a, b, b + 1); h.Tri(a, b + 1, a + 1); h.Tri(c, a + 2, b + 2); }
                else { h.Tri(a, b + 1, b); h.Tri(a, a + 1, b + 1); h.Tri(c, b + 2, a + 2); }
            }
            if (look.Seeds) Seeds(h, loop, mid, normal, with);
        }

        /// <summary>A melon's: a ring of dark drops round the middle.</summary>
        static void Seeds(Half h, List<Vector3> loop, Vector3 mid, Vector3 normal, bool with)
        {
            Color32 dark = BladeLooks.Hex("#2A1C1C");
            dark.a = Stuff;
            float size = Vector3.Distance(loop[0], mid);
            const int n = 11;
            for (int i = 0; i < n; i++)
            {
                var p = loop[i * loop.Count / n];
                var d = p - mid;
                var at = mid + d * (i % 2 == 0 ? 0.66f : 0.50f) + normal * 0.0025f;
                d.Normalize();
                var s = Vector3.Cross(normal, d) * (size * 0.045f);
                d *= size * 0.095f;
                int a = h.Add(at - d, normal, dark), b = h.Add(at + s, normal, dark), e = h.Add(at + d, normal, dark), f = h.Add(at - s, normal, dark);
                // (seen from the normal's side whichever way the rim runs)
                bool front = Vector3.Dot(Vector3.Cross(h.At[b] - h.At[a], h.At[e] - h.At[a]), normal) > 0f;
                if (front) { h.Tri(a, b, e); h.Tri(a, e, f); } else { h.Tri(a, e, b); h.Tri(a, f, e); }
            }
        }
    }

    /// <summary>A thing on its stump: thrown there, cut, its halves falling.</summary>
    public sealed class BladeThingView
    {
        public readonly Transform Root;
        readonly BladeKit _kit;
        readonly MeshFilter[] _part = new MeshFilter[2];
        readonly Vector3[] _go = new Vector3[2], _spin = new Vector3[2];
        readonly Mesh[] _made = new Mesh[2];
        BladeLooks.Thing _look;
        Mesh _drawn;
        bool _cut;
        float _floor, _t;

        public BladeThingView(BladeKit kit, Transform parent)
        {
            _kit = kit;
            Root = new GameObject("Thing").transform;
            Root.SetParent(parent, false);
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Part");
                go.transform.SetParent(Root, false);
                _part[i] = go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { kit.thing, kit.shadow };
                BladeKit.Plain(r);
                go.SetActive(false);
            }
        }

        public void Destroy() { Drop(); Object.Destroy(Root.gameObject); }
        void Drop() { for (int i = 0; i < 2; i++) if (_made[i] != null) { Object.Destroy(_made[i]); _made[i] = null; } }

        public Vector3 Middle => _part[0].transform.TransformPoint(_drawn != null ? _drawn.bounds.center : Vector3.up * 0.15f);
        public float Size => _drawn != null ? _drawn.bounds.extents.magnitude * _part[0].transform.localScale.x : 0.2f;

        public void Show(in BladeLooks.Thing look)
        {
            Drop();
            _look = look;
            _drawn = BladeSlicer.Whole(_kit.MeshOf(_kit.things, look.Piece));
            _part[0].sharedMesh = _drawn;
            _cut = false;
            _part[0].gameObject.SetActive(true);
            _part[1].gameObject.SetActive(false);
        }
        public void Hide() { foreach (var p in _part) p.gameObject.SetActive(false); }

        /// <summary>Whole, at this place (its foot), squashed by this much.</summary>
        public void Place(Vector3 at, Quaternion turn, float squash = 0f)
        {
            if (_cut) return;
            var t = _part[0].transform;
            t.SetPositionAndRotation(at, turn);
            t.localScale = new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f) * Scale;
        }
        public float Scale = 1.5f;

        /// <summary>Cut along <paramref name="way"/> (over the world's right and up) by a sword coming from <paramref name="eye"/>'s side;
        /// the halves fall to <paramref name="floor"/>.</summary>
        public bool Cut(Vector3 way, Vector3 eye, float floor)
        {
            if (_cut || _drawn == null) return false;
            var t = _part[0].transform;
            var middle = Middle;
            // the blade's flat: its way across, and the line it points along (from above the shoulder)
            var into = (middle - eye).normalized;
            var normal = Vector3.Cross(way, into).normalized;
            if (normal.y < 0f || Mathf.Abs(normal.y) < 0.2f && normal.x < 0f) normal = -normal;
            var made = BladeSlicer.Cut(_drawn, t.InverseTransformPoint(middle), t.InverseTransformDirection(normal), _look);
            if (!made.HasValue) return false;
            _cut = true;
            _t = 0f;
            _floor = floor;
            _made[0] = made.Value.over;
            _made[1] = made.Value.under;
            for (int i = 0; i < 2; i++)
            {
                _part[i].sharedMesh = _made[i];
                _part[i].gameObject.SetActive(true);
                var p = _part[i].transform;
                p.SetPositionAndRotation(t.position, t.rotation);
                p.localScale = Vector3.one * Scale;
                float s = i == 0 ? 1f : -1f;
                bool flat = Mathf.Abs(normal.y) > 0.75f;
                // a level cut: the top slides off along the sword's way, the foot stays; a chop: both fall apart, showing their insides
                _go[i] = flat ? (i == 0 ? way * 1.5f + Vector3.up * 1.9f - into * 0.4f : Vector3.zero) : normal * (s * 1.05f) + way * 0.35f + Vector3.up * (i == 0 ? 1.5f : 0.9f) - into * 0.25f;
                var axis = Vector3.Cross(Vector3.up, flat ? way : normal * s);
                _spin[i] = flat ? (i == 0 ? axis * 210f - into * 60f : Vector3.zero) : axis * 105f + Vector3.up * (s * -38f);
            }
            return true;
        }

        public void Step(float dt)
        {
            if (!_cut) return;
            _t += dt;
            for (int i = 0; i < 2; i++)
            {
                if (_go[i] == Vector3.zero) continue;
                var p = _part[i].transform;
                _go[i] += Vector3.down * (8.2f * dt);
                var middle = p.TransformPoint(_made[i].bounds.center);
                p.position += _go[i] * dt;
                p.RotateAround(middle + _go[i] * dt, _spin[i].normalized, _spin[i].magnitude * dt);
                float low = p.TransformPoint(_made[i].bounds.center).y - _made[i].bounds.extents.magnitude * Scale * 0.55f;
                if (low < _floor && _go[i].y < 0f)
                {
                    p.position += Vector3.up * (_floor - low);
                    _go[i] = new Vector3(_go[i].x * 0.45f, -_go[i].y * 0.28f, _go[i].z * 0.45f);
                    _spin[i] *= 0.35f;
                    if (_go[i].magnitude < 0.35f) { _go[i] = Vector3.zero; }
                }
            }
        }
    }
}
