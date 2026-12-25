using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Iks
{
    /// <summary>
    /// The wet paint as one mesh, one draw (booth pixels, y down): strokes laid along a way and shown as far as they are painted, splats, drops. The pictures are
    /// tools/iks/ink.py's; their places here and there are the same numbers.
    /// </summary>
    public sealed class IksInk
    {
        const float W = 2048f, H = 1024f, Row = 128f, Short = 400f, Medium = 768f, Long = 1264f, Bar = 2040f, SplatPx = 256f;
        /// <summary>The paint's half width in its row, and where along the row it begins (in widths).</summary>
        public const float Fill = 0.78f;
        const float Starts = 0.09f, Ends = 0.16f;
        /// <summary>A splat's middle blob, as a part of its picture: half as wide.</summary>
        public const float SplatFill = 0.21f;

        readonly Mesh _mesh;
        readonly GameObject _go;
        readonly List<Vector3> _v = new List<Vector3>(1024);
        readonly List<Color32> _c = new List<Color32>(1024);
        readonly List<Vector4> _uv = new List<Vector4>(1024);
        readonly List<Vector2> _more = new List<Vector2>(1024);
        readonly List<int> _t = new List<int>(2048);
        /// <summary>1: what is put now shows only inside the mirror.</summary>
        public float Inside = 1f;

        public Mesh Mesh => _mesh;

        /// <summary><paramref name="parent"/> null: only a mesh, for a photo.</summary>
        public IksInk(Material material, Transform parent, int order)
        {
            _mesh = new Mesh { name = "Ink" };
            _mesh.MarkDynamic();
            if (parent == null) return;
            _go = new GameObject("Ink");
            _go.transform.SetParent(parent, false);
            IksKit.Plain(_go, _mesh, material, order);
        }

        public void Destroy() => Object.Destroy(_mesh);

        public void Begin()
        {
            _v.Clear();
            _c.Clear();
            _uv.Clear();
            _more.Clear();
            _t.Clear();
        }

        public void End()
        {
            _mesh.Clear();
            if (_v.Count == 0) return;
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetUVs(0, _uv);
            _mesh.SetUVs(1, _more);
            _mesh.SetTriangles(_t, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
        }

        static Color32 With(Color c, float alpha) { c.a *= Mathf.Clamp01(alpha); return c; }

        void Vertex(Vector2 p, Color32 c, float px, float py, float along, float across, float painted)
        {
            _v.Add(p);
            _c.Add(c);
            _uv.Add(new Vector4(px / W, 1f - py / H, along, across));
            _more.Add(new Vector2(painted, Inside));
        }

        /// <summary>A stroke along points: <paramref name="r"/> its paint's half width, <paramref name="painted"/> how much of it is there (0 .. 1), <paramref name="look"/> which picture.</summary>
        public void Stroke(IReadOnlyList<Vector2> way, float r, float painted, Color colour, int look, float alpha = 1f)
        {
            if (painted <= 0f || way.Count < 2) return;
            float wide = 2f * r / Fill, length = 0f;                       // (the row's width)
            for (int i = 1; i < way.Count; i++) length += Vector2.Distance(way[i - 1], way[i]);
            // the paint goes on past the way's ends by its round caps
            float from = -r - Starts * wide, to = length + r + Ends * wide, all = (to - from) / wide;
            // the picture nearest in length: its middle is then hardly stretched
            float x0, y0, texture;
            look = Mathf.Abs(look);
            if (all < 4.8f) { x0 = 4f + look % 5 * (Short + 8f); y0 = 4f; texture = Short / Row; }
            else if (all < 7.9f) { x0 = 4f; y0 = (look % 2 + 1) * (Row + 8f) + 4f; texture = Medium / Row; }
            else if (all < 12.8f) { x0 = 12f + Medium; y0 = (look % 2 + 1) * (Row + 8f) + 4f; texture = Long / Row; }
            else { x0 = 4f; y0 = 3f * (Row + 8f) + 4f; texture = Bar / Row; }
            // where along the picture: its two ends as they are, the middle made longer or shorter
            float head = Mathf.Min(1.1f, all * 0.4f, texture * 0.4f), tail = Mathf.Min(1.4f, all * 0.4f, texture * 0.4f);
            float Along(float a) => a < head ? a : a > all - tail ? texture - (all - a) : head + (a - head) / Mathf.Max(1e-3f, all - head - tail) * (texture - head - tail);
            var c = With(colour, alpha);
            // (as far as it is painted: the front runs from its first paint to past its last)
            float front = painted >= 1f ? 99f : Mathf.Lerp(Starts + 0.15f, all, painted);
            int first = _v.Count, rows = 0;
            // bend: how much the way turns there (1 / its radius, + to the right): the paint on the inner side reaches no further than the bend's middle
            void Cut(Vector2 at, Vector2 dir, float a, float bend = 0f)
            {
                var side = new Vector2(-dir.y, dir.x) * (wide * 0.5f);     // (y down: to the right of the way)
                float most = Mathf.Abs(bend) < 1e-5f ? 1f : Mathf.Min(1f, 0.92f / (Mathf.Abs(bend) * wide * 0.5f)), left = bend < 0f ? most : 1f, right = bend > 0f ? most : 1f;
                float px = x0 + Mathf.Clamp(Along(a), 0f, texture) * Row, mid = y0 + Row * 0.5f;
                Vertex(at - side * left, c, px, mid - Row * 0.5f * left, a, -left, front);
                Vertex(at + side * right, c, px, mid + Row * 0.5f * right, a, right, front);
                if (rows++ == 0) return;
                int k = _v.Count - 4;
                _t.Add(k); _t.Add(k + 1); _t.Add(k + 2); _t.Add(k + 2); _t.Add(k + 1); _t.Add(k + 3);
            }
            var d0 = (way[1] - way[0]).normalized;
            Cut(way[0] + d0 * from, d0, 0f);
            float gone = 0f;
            for (int i = 0; i < way.Count - 1; i++)
            {
                var d = way[i + 1] - way[i];
                float l = d.magnitude;
                if (l < 1e-4f) continue;
                d /= l;
                // (cuts where the picture's three parts meet, and on every point of the way)
                int n = Mathf.Max(1, Mathf.CeilToInt(l / wide / 0.55f));
                for (int k = 0; k < n; k++)
                {
                    float at = l * k / n;
                    var dir = d;
                    float bend = 0f;
                    if (k == 0 && i > 0)
                    {
                        var before = way[i] - way[i - 1];
                        float lb = before.magnitude;
                        dir = (before / Mathf.Max(1e-4f, lb) + d).normalized;
                        if (dir.sqrMagnitude < 0.5f) dir = d;
                        else bend = Mathf.Asin(Mathf.Clamp((before.x * d.y - before.y * d.x) / Mathf.Max(1e-4f, lb), -1f, 1f)) / (0.5f * (lb + l));
                    }
                    if (gone + at > 1e-3f) Cut(way[i] + d * at, dir, (gone + at - from) / wide, bend);
                }
                gone += l;
            }
            var d1 = (way[way.Count - 1] - way[way.Count - 2]).normalized;
            Cut(way[way.Count - 1], d1, (length - from) / wide);
            Cut(way[way.Count - 1] + d1 * (to - length), d1, all);
        }

        readonly Vector2[] _two = new Vector2[2];
        public void Stroke(Vector2 a, Vector2 b, float r, float painted, Color colour, int look, float alpha = 1f)
        {
            // (the capsule's ends are the paint's)
            _two[0] = a;
            _two[1] = b;
            Stroke(_two, r, painted, colour, look, alpha);
        }

        void Picture(Vector2 at, float size, float x, float y, float px, float turn, Color colour, float alpha, float wide, float high)
        {
            float a = turn * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a), h = size * 0.5f;
            var c = With(colour, alpha);
            int k = _v.Count;
            for (int i = 0; i < 4; i++)
            {
                float qx = i % 2, qy = i / 2;
                float dx = (qx - 0.5f) * 2f * h * wide, dy = (qy - 0.5f) * 2f * h * high;
                Vertex(at + new Vector2(dx * ca - dy * sa, dx * sa + dy * ca), c, x + 0.5f + qx * (px - 1f), y + 0.5f + qy * (px - 1f), 0f, 0f, 99f);
            }
            _t.Add(k); _t.Add(k + 1); _t.Add(k + 2); _t.Add(k + 2); _t.Add(k + 1); _t.Add(k + 3);
        }

        const float Below = 4f * (Row + 8f) + 12f;

        /// <summary>A splat; <paramref name="size"/>: its whole picture.</summary>
        public void Splat(Vector2 at, float size, int look, float turn, Color colour, float alpha = 1f) =>
            Picture(at, size, Mathf.Abs(look) % 6 * (SplatPx + 8f), Below, SplatPx, turn, colour, alpha, 1f, 1f);

        /// <summary>A drop on its way.</summary>
        public void Drop(Vector2 at, float size, int look, float turn, Color colour, float alpha = 1f, float longer = 1f) =>
            Picture(at, size, 1600f + Mathf.Abs(look) % 4 * 72f, Below, 64f, turn, colour, alpha, 1f / Mathf.Sqrt(longer), longer);
    }
}
