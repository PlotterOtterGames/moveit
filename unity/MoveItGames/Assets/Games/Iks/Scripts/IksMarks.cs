using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Iks
{
    /// <summary>One movement of the brush: a way on the screen and when it is painted.</summary>
    public sealed class Sweep
    {
        public Vector2[] Way;
        public float Begin, End, R;
        public Color Colour;
        public int Look;
        /// <summary>The mark it belongs to (-1: the name's).</summary>
        public int Mark = -1;
        /// <summary>Not a stroke: a splat of this size where the way ends.</summary>
        public float Splat;

        float[] _long;

        public float Painted(float t) => End <= Begin ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Begin) / (End - Begin)));

        /// <summary>Where the brush is, that far along.</summary>
        public Vector2 At(float k)
        {
            if (_long == null)
            {
                _long = new float[Way.Length];
                for (int i = 1; i < Way.Length; i++) _long[i] = _long[i - 1] + Vector2.Distance(Way[i - 1], Way[i]);
            }
            float d = Mathf.Clamp01(k) * _long[_long.Length - 1];
            for (int i = 1; i < Way.Length; i++)
                if (d <= _long[i]) return Vector2.Lerp(Way[i - 1], Way[i], (d - _long[i - 1]) / Mathf.Max(1e-4f, _long[i] - _long[i - 1]));
            return Way[Way.Length - 1];
        }
    }

    /// <summary>What the living paintbrush paints: a page's marks or the game's name, as sweeps one after another. Where its hair is at any moment, and the paint so far.</summary>
    public sealed class IksMarks
    {
        public readonly List<Sweep> All = new List<Sweep>(24);
        public float Done => All.Count == 0 ? 0f : All[All.Count - 1].End;

        /// <summary>A page's marks on the screen.</summary>
        public void Of(Page page, IksMirror mirror)
        {
            All.Clear();
            float px = mirror.PerUnit;
            for (int i = 0; i < page.Marks.Count; i++)
            {
                var m = page.Marks[i];
                float all = m.End - m.Begin;
                if (m.Kind == Kind.O)
                {
                    const int n = 26;
                    var way = new Vector2[n];
                    for (int k = 0; k < n; k++)
                    {
                        float a = (m.Turn + 352f * k / (n - 1)) * Mathf.Deg2Rad;
                        way[k] = mirror.Px(m.At + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (m.Size - m.R));
                    }
                    All.Add(new Sweep { Way = way, Begin = m.Begin, End = m.End, R = m.R * px, Colour = IksKit.Green, Look = i, Mark = i });
                    continue;
                }
                int strokes = m.Strokes;
                float one = strokes == 1 ? all : all * 0.41f;
                for (int s = 0; s < strokes; s++)
                {
                    var c = m.Stroke(s);
                    float begin = m.Begin + s * (all - one);
                    All.Add(new Sweep { Way = new[] { mirror.Px(c.A), mirror.Px(c.B) }, Begin = begin, End = begin + one, R = c.R * px, Colour = IksKit.Red, Look = i * 2 + s, Mark = i });
                }
            }
        }

        // ---- the name

        static readonly Vector2[][] Letters =
        {
            new[] { new Vector2(-360, -205), new Vector2(-356, 205) },
            new[] { new Vector2(-448, -212), new Vector2(-272, -218) },      // (its two bars: without them it reads as an l)
            new[] { new Vector2(-444, 216), new Vector2(-266, 210) },
            new[] { new Vector2(-172, -235), new Vector2(-164, 222) },
            new[] { new Vector2(46, -72), new Vector2(-136, 92) },
            new[] { new Vector2(-92, 40), new Vector2(76, 222) },
            new[] { new Vector2(330, -28), new Vector2(276, -74), new Vector2(208, -66), new Vector2(180, -8), new Vector2(216, 44), new Vector2(286, 78), new Vector2(326, 130), new Vector2(304, 196), new Vector2(236, 224), new Vector2(162, 194) },
            new[] { new Vector2(486, -238), new Vector2(474, 78) },
            new[] { new Vector2(470, 192), new Vector2(471, 194) },
        };
        const float Pen = 47f, Thin = 35f, Middle = 22f;

        public void Name(Vector2 at, float size, float begin, float seconds)
        {
            All.Clear();
            float ink = 0f;
            var ways = new List<Vector2[]>();
            foreach (var l in Letters)
            {
                var way = l.Length > 2 ? Round(l) : l;
                var w = new Vector2[way.Length];
                for (int i = 0; i < w.Length; i++) w[i] = at + (way[i] - new Vector2(Middle, 0f)) * size;
                ways.Add(w);
                for (int i = 1; i < l.Length; i++) ink += Vector2.Distance(l[i - 1], l[i]);
            }
            const float hop = 0.42f;            // (parts of the time in the air between letters)
            float t = begin, air = seconds * hop / ways.Count;
            for (int i = 0; i < ways.Count; i++)
            {
                float l = 0f;
                for (int k = 1; k < Letters[i].Length; k++) l += Vector2.Distance(Letters[i][k - 1], Letters[i][k]);
                float end = t + seconds * (1f - hop) * l / ink;
                bool dot = i == ways.Count - 1;
                All.Add(new Sweep { Way = ways[i], Begin = t, End = Mathf.Max(end, t + 0.04f), R = (i == 1 || i == 2 ? Thin : Pen) * size, Colour = IksKit.Red, Look = i, Splat = dot ? 215f * size : 0f });
                t = All[i].End + air;
            }
        }

        static Vector2[] Round(Vector2[] p)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector2 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)];
                for (int k = 0; k < 5; k++)
                {
                    float t = k / 5f;
                    o.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
                }
            }
            o.Add(p[p.Length - 1]);
            return o.ToArray();
        }

        // ---- the brush

        /// <summary>Where the hair's tip is at a moment; before the first sweep it comes from <paramref name="from"/>, setting off at <paramref name="off"/>. The sweep it is on or on its way to.</summary>
        public Vector2 Tip(float t, Vector2 from, float off, out Sweep on, out bool paints)
        {
            on = null;
            paints = false;
            Vector2 last = from;
            float left = off;
            foreach (var s in All)
            {
                on = s;
                if (t < s.Begin)
                {
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(left, s.Begin, t));
                    var to = s.Way[0];
                    // (in an arc, off the glass)
                    return Vector2.Lerp(last, to, k) + new Vector2(0f, -Mathf.Min(110f, 0.35f * Vector2.Distance(last, to)) * Mathf.Sin(k * Mathf.PI));
                }
                if (t <= s.End)
                {
                    paints = true;
                    return s.At(s.Painted(t));
                }
                last = s.Way[s.Way.Length - 1];
                left = s.End;
            }
            return last;
        }

        static readonly Vector2[] Moved = new Vector2[64];

        /// <summary>The paint at a moment. <paramref name="move"/>: what each mark does (its middle's shift, its size), null: they lie still.</summary>
        public void Draw(IksInk ink, float t, float alpha = 1f, System.Func<int, (Vector2 shift, float size)> move = null)
        {
            foreach (var s in All)
            {
                float painted = s.Painted(t);
                if (t < s.Begin) continue;
                var way = s.Way;
                if (move != null && s.Mark >= 0)
                {
                    var (shift, size) = move(s.Mark);
                    var mid = Centre(s.Mark);
                    for (int i = 0; i < way.Length; i++) Moved[i] = mid + (way[i] - mid) * size + shift;
                    _part.Take(Moved, way.Length);
                    ink.Stroke(_part, s.R * size, painted, s.Colour, s.Look, alpha);
                }
                else if (s.Splat > 0f) ink.Splat(way[way.Length - 1], s.Splat * Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((t - s.Begin) / 0.12f)), 1, 20f, s.Colour, alpha);
                else ink.Stroke(way, s.R, painted, s.Colour, s.Look, alpha);
            }
        }

        Vector2 Centre(int mark)
        {
            Vector2 sum = Vector2.zero;
            int n = 0;
            foreach (var s in All)
                if (s.Mark == mark) { sum += s.Way[0] + s.Way[s.Way.Length / 2] + s.Way[s.Way.Length - 1]; n += 3; }
            return n == 0 ? Vector2.zero : sum / n;
        }

        /// <summary>The first points of an array, as a list.</summary>
        sealed class Part2 : IReadOnlyList<Vector2>
        {
            Vector2[] _a;
            public int Count { get; private set; }
            public void Take(Vector2[] a, int n) { _a = a; Count = n; }
            public Vector2 this[int i] => _a[i];
            public IEnumerator<Vector2> GetEnumerator() { for (int i = 0; i < Count; i++) yield return _a[i]; }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
        readonly Part2 _part = new Part2();
    }
}
