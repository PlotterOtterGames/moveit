using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Paint
{
    /// <summary>The rows of tools/paint/art.py's paint_strokes.png (Tundu/PaintStroke).</summary>
    public enum StrokeTexture
    {
        /// <summary>Gouache from a flat round brush: bristle streaks, a rounded landing, a dry tail.</summary>
        Paint = 0,
        /// <summary>A soft band: the neon's glow, the eraser.</summary>
        Soft = 1,
        /// <summary>A felt-tip marker: flat, round ends.</summary>
        Felt = 2,
        /// <summary>Wax crayon on paper.</summary>
        Crayon = 3,
    }

    /// <summary>
    /// A stroke as a ribbon of triangles along its path, for Tundu/PaintStroke (a vector "art brush": the texture's head at
    /// the start, its body repeated along the length, its tail at the end). The path is in canvas pixels; points are
    /// added along long straight sides (a line or a polygon's side is two points), corners are mitred. On a colouring
    /// page each point may carry the area the brush is colouring there (<see cref="Areas"/>): where it changes, the ribbon
    /// is cut, each piece clipped to its own area by the shader.
    /// </summary>
    public static class PaintRibbon
    {
        public struct Style
        {
            /// <summary>Canvas pixels across.</summary>
            public float Width;
            public StrokeTexture Texture;
            /// <summary>Straight colour, alpha = the opacity.</summary>
            public Color Color;
            /// <summary>The colour's hue goes round along the length (once every <see cref="RainbowPeriod"/> px).</summary>
            public bool Rainbow;
            public float RainbowPeriod;
            /// <summary>A closed shape: its end goes on over its start, so the brush's head and tail make no seam.</summary>
            public bool Closed;
            /// <summary>Colours are converted to linear (the canvas is drawn in a linear project: vertex colours aren't).</summary>
            public bool Linear;
        }

        /// <summary>Builds the ribbon into the lists (cleared first). <paramref name="areas"/>: one per point of
        /// <paramref name="path"/>, or null.</summary>
        public static void Build(IReadOnlyList<Vector2> path, in Style style, IReadOnlyList<int> areas,
                                 List<Vector3> verts, List<Vector2> uv0, List<Vector2> uv1, List<Color> colours, List<int> tris)
        {
            verts.Clear();
            uv0.Clear();
            uv1.Clear();
            colours.Clear();
            tris.Clear();
            if (path == null || path.Count < 2 || style.Width <= 0f) return;
            float width = style.Width;

            // points: the path's own, more along long segments, and (closed) on over the start
            var p = _points;
            var a = _areas;
            p.Clear();
            a.Clear();
            float step = Mathf.Max(2f, width * 0.3f);
            for (int i = 0; i < path.Count; i++)
            {
                int area = areas != null && i < areas.Count ? areas[i] : 0;
                if (i > 0)
                {
                    Vector2 from = path[i - 1], to = path[i];
                    float d = Vector2.Distance(from, to);
                    int extra = Mathf.Min(400, Mathf.FloorToInt(d / step));
                    int areaFrom = a.Count > 0 ? a[a.Count - 1] : area;
                    for (int k = 1; k <= extra; k++)
                    {
                        float t = k / (extra + 1f);
                        p.Add(Vector2.Lerp(from, to, t));
                        a.Add(t < 0.5f ? areaFrom : area);
                    }
                    if (d < 0.01f) continue;   // the same point twice
                }
                p.Add(path[i]);
                a.Add(area);
            }
            if (style.Closed && p.Count > 3)
            {
                // on over the start by the texture's head and tail (2.2 widths): the brush lifts over paint already there,
                // so the ring has no seam where it began
                float want = width * 2.2f, walked = 0f;
                for (int i = 1; i < p.Count && walked < want; i++)
                {
                    walked += Vector2.Distance(p[i - 1], p[i]);
                    p.Add(p[i]);
                    a.Add(a[i]);
                }
            }
            if (p.Count < 2) return;

            float total = 0f;
            for (int i = 1; i < p.Count; i++) total += Vector2.Distance(p[i - 1], p[i]);
            float lengthW = Mathf.Max(total / width, 0.01f);
            int row = (int)style.Texture;
            float half = width * 0.5f;
            var colour = style.Color;
            float s = 0f;
            int last = -1;
            int lastArea = a[0];
            for (int i = 0; i < p.Count; i++)
            {
                if (i > 0) s += Vector2.Distance(p[i - 1], p[i]);
                // the way the path goes here, and the mitre across a corner (at most twice as wide)
                Vector2 before = i > 0 ? (p[i] - p[i - 1]).normalized : (p[1] - p[0]).normalized;
                Vector2 after = i < p.Count - 1 ? (p[i + 1] - p[i]).normalized : before;
                if (before.sqrMagnitude < 0.5f) before = after;
                if (after.sqrMagnitude < 0.5f) after = before;
                Vector2 n0 = new Vector2(-before.y, before.x), n1 = new Vector2(-after.y, after.x);
                Vector2 m = n0 + n1;
                if (m.sqrMagnitude < 1e-6f) m = n0;
                m.Normalize();
                float miter = Mathf.Min(2f, 1f / Mathf.Max(0.5f, Vector2.Dot(m, n0)));
                Vector2 off = m * (half * miter);
                Color c = colour;
                if (style.Rainbow)
                {
                    c = Color.HSVToRGB(Mathf.Repeat(s / Mathf.Max(1f, style.RainbowPeriod), 1f), 0.78f, 1f);
                    c.a = colour.a;
                }
                if (style.Linear) c = new Color(c.r, c.g, c.b).linear.WithAlpha(c.a);
                int area = a[i];
                if (i > 0 && area != lastArea)
                {
                    // the area changes here: the last piece ends here (in its area), the next begins here (in its own)
                    int end = Pair(p[i], off, s, width, row, lastArea, lengthW, c, verts, uv0, uv1, colours);
                    Quad(tris, last, end);
                    last = -1;
                }
                int pair = Pair(p[i], off, s, width, row, area, lengthW, c, verts, uv0, uv1, colours);
                if (last >= 0) Quad(tris, last, pair);
                last = pair;
                lastArea = area;
            }
        }

        static readonly List<Vector2> _points = new List<Vector2>(1024);
        static readonly List<int> _areas = new List<int>(1024);

        static int Pair(Vector2 at, Vector2 off, float s, float width, int row, int area, float lengthW, Color c,
                        List<Vector3> verts, List<Vector2> uv0, List<Vector2> uv1, List<Color> colours)
        {
            int index = verts.Count;
            verts.Add(at + off);
            verts.Add(at - off);
            float along = s / width;
            uv0.Add(new Vector2(along, row + 0.01f));
            uv0.Add(new Vector2(along, row + 0.99f));
            var extra = new Vector2(area, lengthW);
            uv1.Add(extra);
            uv1.Add(extra);
            colours.Add(c);
            colours.Add(c);
            return index;
        }

        static void Quad(List<int> tris, int a, int b)
        {
            tris.Add(a);
            tris.Add(b);
            tris.Add(a + 1);
            tris.Add(a + 1);
            tris.Add(b);
            tris.Add(b + 1);
        }

        /// <summary>
        /// The colouring page's area the brush colours at each point of a path (canvas pixels), the way the brush stroke
        /// does it (<see cref="RegionLock"/>): it stays in the area it is in while it strays less than
        /// <paramref name="slack"/> past a line, and when it goes on into the next area that one is coloured from where
        /// it crossed. <paramref name="secondsPerPoint"/> = how long the hand took from one point to the next.
        /// </summary>
        public static void Areas(PageRegions page, IReadOnlyList<Vector2> path, float slack, float secondsPerPoint, List<int> output)
        {
            output.Clear();
            if (page == null) return;
            var regionLock = new RegionLock { SwitchDistance = slack };
            int outside = -1;
            for (int i = 0; i < path.Count; i++)
            {
                int under = page.At(path[i].x, path[i].y);
                if (regionLock.Region != 0 && under != 0 && under != regionLock.Region)
                {
                    if (outside < 0) outside = i;
                }
                else outside = -1;
                bool switched = regionLock.Step(under, path[i], secondsPerPoint);
                output.Add(regionLock.Region);
                if (switched && outside >= 0)
                {
                    for (int k = outside; k < i; k++) output[k] = regionLock.Region;
                    outside = -1;
                }
            }
        }
    }

    /// <summary>A ribbon's mesh, built again whenever its path changes (one per stroke being drawn or settling).</summary>
    public sealed class RibbonMesh
    {
        public readonly Mesh Mesh;
        readonly List<Vector3> _verts = new List<Vector3>(2048);
        readonly List<Vector2> _uv0 = new List<Vector2>(2048), _uv1 = new List<Vector2>(2048);
        readonly List<Color> _colours = new List<Color>(2048);
        readonly List<int> _tris = new List<int>(6144);

        public RibbonMesh(string name)
        {
            Mesh = new Mesh { name = name };
            Mesh.MarkDynamic();
        }

        public bool Empty => _tris.Count == 0;

        public void Set(IReadOnlyList<Vector2> path, in PaintRibbon.Style style, IReadOnlyList<int> areas, float canvasWidth, float canvasHeight)
        {
            PaintRibbon.Build(path, style, areas, _verts, _uv0, _uv1, _colours, _tris);
            Mesh.Clear();
            if (_tris.Count == 0) return;
            if (_verts.Count > 65000)
            {
                _tris.Clear();
                return;
            }
            Mesh.SetVertices(_verts);
            Mesh.SetUVs(0, _uv0);
            Mesh.SetUVs(1, _uv1);
            Mesh.SetColors(_colours);
            Mesh.SetTriangles(_tris, 0, false);
            Mesh.bounds = new Bounds(new Vector3(canvasWidth / 2f, canvasHeight / 2f, 0f), new Vector3(canvasWidth * 4f, canvasHeight * 4f, 2f));
        }

        public void Clear()
        {
            _tris.Clear();
            Mesh.Clear();
        }

        public void Destroy()
        {
            if (Application.isPlaying) Object.Destroy(Mesh);
            else Object.DestroyImmediate(Mesh);
        }
    }
}
