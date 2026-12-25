using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>Pictures of the sheet (<see cref="ZanaSheet"/>) as one mesh, one draw: placed in pixels of a screen 1080 high, y down.</summary>
    public sealed class ZanaPaint
    {
        readonly Mesh _mesh;
        readonly Material _material;
        readonly GameObject _go;
        readonly List<Vector3> _v = new List<Vector3>(2048);
        readonly List<Color32> _c = new List<Color32>(2048);
        readonly List<Vector3> _uv = new List<Vector3>(2048);
        readonly List<int> _t = new List<int>(3072);

        public ZanaPaint(ZanaKit kit, string name, int queue, Transform parent)
        {
            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            _material = new Material(kit.ink) { renderQueue = queue };
            _go = new GameObject(name);
            _go.transform.SetParent(parent, false);
            _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = _go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _material;
            ZanaKit.Plain(r);
        }

        public void Destroy()
        {
            Object.Destroy(_mesh);
            Object.Destroy(_material);
        }

        public void Begin()
        {
            _v.Clear();
            _c.Clear();
            _uv.Clear();
            _t.Clear();
        }

        public void End()
        {
            _mesh.Clear();
            if (_v.Count == 0) return;
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_t, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        }

        static Color32 With(Color c, float alpha) => new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(alpha));

        /// <summary>A picture round its middle. turn: degrees, clockwise. light: 1 = added as light. pivot: where in the picture <paramref name="at"/> is (0 .. 1, y down).</summary>
        public void Put(in Pic p, Vector2 at, float size, float alpha = 1f, float turn = 0f, Color? tint = null, float light = 0f, float wide = 1f, float high = 1f, Vector2? pivot = null)
        {
            if (alpha <= 0.004f || size <= 0.004f) return;
            float w = p.W * size * wide, h = p.H * size * high;
            var o = pivot ?? new Vector2(0.5f, 0.5f);
            float a = turn * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            Vector3 P(float x, float y) { x = (x - o.x) * w; y = (y - o.y) * h; return new Vector3(at.x + x * ca - y * sa, at.y + x * sa + y * ca); }
            Quad(P(0, 0), P(1, 0), P(1, 1), P(0, 1), p.Uv, With(tint ?? Color.white, alpha), light);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv, Color32 colour, float light)
        {
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++) _c.Add(colour);
            _uv.Add(new Vector3(uv.xMin, uv.yMax, light)); _uv.Add(new Vector3(uv.xMax, uv.yMax, light)); _uv.Add(new Vector3(uv.xMax, uv.yMin, light)); _uv.Add(new Vector3(uv.xMin, uv.yMin, light));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        /// <summary>A band along points, its picture across it (the sheet's Band or Core), its ends round. width and alpha by how far along (0 the first point .. 1 the last).</summary>
        public void Ribbon(IReadOnlyList<Vector2> pts, int from, int to, Pic p, System.Func<float, float> width, System.Func<float, float> alpha, Color tint, float light = 0f, bool soft = false)
        {
            // (points lying on each other have no way to go: left out)
            _keep.Clear();
            for (int i = from; i < to; i++)
                if (_keep.Count == 0 || (pts[i] - pts[_keep[^1]]).sqrMagnitude > 9f) _keep.Add(i);
            int n = _keep.Count;
            if (n < 2) return;
            int rows = 0;
            float v = p.Uv.center.y;
            void Row(Vector2 q, Vector2 along, float w, float a)
            {
                var c = With(tint, a);
                var side = new Vector2(-along.y, along.x) * (w * 0.5f);
                _v.Add(q + side); _v.Add(q - side);
                _c.Add(c); _c.Add(c);
                _uv.Add(new Vector3(p.Uv.xMin, v, light)); _uv.Add(new Vector3(p.Uv.xMax, v, light));
                if (rows++ == 0) return;
                int k = _v.Count - 2;
                _t.Add(k - 2); _t.Add(k - 1); _t.Add(k); _t.Add(k); _t.Add(k - 1); _t.Add(k + 1);
            }
            // (a round end: rows of a half circle, the light in them dying away as it does across the band)
            void End(Vector2 q, Vector2 along, float w, float a, bool first)
            {
                if (w > 6f)
                    for (int j = 0; j < 5; j++)
                    {
                        float d = (first ? 5 - j : j + 1) * Mathf.PI * 0.1f;
                        Row(q + along * ((first ? -1f : 1f) * Mathf.Sin(d) * w * 0.5f), along, w * Mathf.Cos(d), a * (soft ? 1f - Mathf.Sin(d) : 1f));
                    }
            }
            for (int i = 0; i < n; i++)
            {
                var q = pts[_keep[i]];
                float t = (float)(_keep[i] - from) / Mathf.Max(1, to - from - 1), w = width(t), al = alpha(t);
                Vector2 came = i > 0 ? (q - pts[_keep[i - 1]]).normalized : default, goes = i < n - 1 ? (pts[_keep[i + 1]] - q).normalized : default;
                if (i == 0) { End(q, goes, w, al, true); Row(q, goes, w, al); }
                else if (i == n - 1) { Row(q, came, w, al); End(q, came, w, al, false); }
                // (a sharp corner: the band would pinch: it ends round and begins again)
                else if (Vector2.Dot(came, goes) < 0.2f) { Row(q, came, w, al); End(q, came, w, al, false); rows = 0; End(q, goes, w, al, true); Row(q, goes, w, al); }
                else Row(q, (came + goes).normalized, w, al);
            }
        }
        readonly List<int> _keep = new List<int>(256);

        /// <summary>A number with its middle at a point.</summary>
        public void Number(int value, Vector2 at, float size, float alpha = 1f)
        {
            const float overlap = 16f;
            string s = value.ToString();
            float w = 0f;
            foreach (char c in s) w += (ZanaSheet.Digits[c - '0'].W - overlap) * size;
            float x = at.x - (w + overlap * size) * 0.5f;
            foreach (char c in s)
            {
                var d = ZanaSheet.Digits[c - '0'];
                Put(d, new Vector2(x + d.W * size * 0.5f, at.y), size, alpha);
                x += (d.W - overlap) * size;
            }
        }
        /// <summary>How wide <see cref="Number"/> is.</summary>
        public static float Wide(int value, float size)
        {
            float w = 16f;
            foreach (char c in value.ToString()) w += ZanaSheet.Digits[c - '0'].W - 16f;
            return w * size;
        }
    }
}
