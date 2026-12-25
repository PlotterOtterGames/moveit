using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Paint
{
    /// <summary>What a stroke settled into.</summary>
    public enum StrokeKind
    {
        /// <summary>A rest without a movement: a dab of paint.</summary>
        Dot,
        Line,
        /// <summary>A part of a circle (a smile, a rainbow).</summary>
        Arc,
        Circle,
        Ellipse,
        /// <summary>A closed shape of straight sides (triangle, square, ...).</summary>
        Polygon,
        /// <summary>Straight lines with corners (a zigzag, a roof).</summary>
        Polyline,
        /// <summary>Anything else: smoothed, its corners kept, its straight parts straight.</summary>
        Curve,
    }

    /// <summary>A stroke as it settles: its kind and its path (the same units as the points it was made from).</summary>
    public sealed class ShapedStroke
    {
        public StrokeKind Kind;
        /// <summary>The path, first point = where the stroke began (a dot: one point). Closed shapes end where they
        /// begin.</summary>
        public readonly List<Vector2> Points = new List<Vector2>();
        /// <summary>Corners kept in a curve, or a polygon's / polyline's corners.</summary>
        public int Corners;
        public bool Closed => Kind == StrokeKind.Circle || Kind == StrokeKind.Ellipse || Kind == StrokeKind.Polygon;
        /// <summary>Snapped to an exact shape (the game makes a little more of it).</summary>
        public bool Snapped => Kind != StrokeKind.Curve && Kind != StrokeKind.Dot;
    }

    /// <summary>
    /// Pikturo!'s stroke mode (2026-11-20, the user: "I don't want that exact hand precision ... the drawings are all
    /// wobbly"): a finished stroke is cleaned up the way drawing programs clean a shaky pen, then painted.
    ///
    /// The camera's hand point wobbles (the pose model: ~0.5 % of a torso length still, 2.5-3 % moving slowly, more when
    /// fast, and now and then a jump of 50-80 px as the hand passes in front of the chest). So: the path is resampled
    /// evenly, smoothed with a Gaussian along its length that isn't pulled by jumps (a robust pass: points far from the
    /// smooth path count less), its corners are found on a lightly smoothed copy and kept sharp (each piece between two
    /// corners is smoothed on its own), straight pieces become straight, and a stroke that is clearly a line, a circle, an
    /// ellipse, an arc or a polygon becomes exactly that (Procreate's QuickShape, Arvo and Novins' Fluid Sketches).
    ///
    /// Tuned on the box's recordings with tools/motion/stroke_shaper.py, the Python reference of this class: keep the two
    /// in step. Lengths are given in torso lengths (<c>unit</c> = the points' units per torso length).
    /// </summary>
    public static class StrokeShaper
    {
        /// <summary>The path is resampled every this much (torso lengths: 4 px on the paper).</summary>
        public const float Step = 0.008f;
        /// <summary>The smoothing's Gaussian, this wide along the path (22 px on the paper): the camera's wobble is gone,
        /// shapes bigger than a few times this stay.</summary>
        public const float Sigma = 0.045f;
        /// <summary>A corner's turn is measured between the chords this long before and after it...</summary>
        public const float CornerReach = 0.07f;
        /// <summary>...and a turn sharper than this (degrees) is a corner.</summary>
        public const float CornerDegrees = 55f;
        /// <summary>...that still turns this much measured twice as far: a real corner keeps turning (its sides go their
        /// ways: 75-130 degrees on simulated triangles), the camera's wobble and the pose model's jumps come back (under
        /// 60).</summary>
        public const float CornerDegreesFar = 70f;
        /// <summary>A piece is straight when no point is farther from its chord than this share of it...</summary>
        public const float StraightShare = 0.07f;
        /// <summary>...or than this (short pieces).</summary>
        public const float StraightMin = 0.018f;
        /// <summary>Two sides of a polygon or polyline turning less than this (degrees) are one side.</summary>
        public const float MinSideTurn = 30f;
        /// <summary>The sides of a polygon or a polyline may bow this much (a share of their length).</summary>
        public const float SideShare = 0.11f;
        /// <summary>A point this far from the robustly smoothed path is the pose model's jump (torso lengths).</summary>
        public const float SpikeDistance = 0.07f;
        /// <summary>A stroke shorter than this is a dab.</summary>
        public const float DotLength = 0.05f;
        /// <summary>Closed when its ends are within this share of its size.</summary>
        public const float CloseGap = 0.3f;
        /// <summary>A circle when its radius wobbles less than this share (RMS)...</summary>
        public const float CircleFit = 0.11f;
        /// <summary>...and nowhere more than this.</summary>
        public const float CircleWorst = 0.28f;
        /// <summary>An ellipse (rather than a circle) when it is this much longer than wide and fits this well.</summary>
        public const float EllipseAspect = 1.3f, EllipseFit = 0.14f;
        /// <summary>An open stroke is an arc when it is this close to a circle...</summary>
        public const float ArcFit = 0.07f;
        /// <summary>...and turns between these (degrees).</summary>
        public const float ArcMinDegrees = 60f, ArcMaxDegrees = 300f;

        // ------------------------------------------------------------------------------------------------ the shaper

        /// <summary>A finished stroke (the cursor's points) as it settles. <paramref name="unit"/> = the points' units per
        /// torso length.</summary>
        public static ShapedStroke Shape(IReadOnlyList<Vector2> raw, float unit, ShapedStroke into = null)
        {
            var result = into ?? new ShapedStroke();
            result.Points.Clear();
            result.Corners = 0;
            if (raw == null || raw.Count == 0)
            {
                result.Kind = StrokeKind.Dot;
                return result;
            }
            float length = Length(raw);
            Vector2 lo = raw[0], hi = raw[0];
            foreach (var q in raw)
            {
                lo = Vector2.Min(lo, q);
                hi = Vector2.Max(hi, q);
            }
            if ((hi - lo).magnitude < DotLength * unit || raw.Count < 2)
            {
                result.Kind = StrokeKind.Dot;
                Vector2 mean = Vector2.zero;
                foreach (var q in raw) mean += q;
                result.Points.Add(mean / raw.Count);
                return result;
            }
            float step = Step * unit;
            var p = new List<Vector2>();
            Resample(Despike(raw, unit), step, p);
            float sigmaN = Sigma * unit / step;
            int reachN = Math.Max(3, Mathf.RoundToInt(CornerReach * unit / step));

            // corners, found on a lightly smoothed path (the jitter would make corners everywhere)
            var light = Smooth(p, sigmaN * 0.45f);
            var corners = Corners(light, reachN, CornerDegrees);
            Bounds(p, out var min, out var max);
            float size = Mathf.Max(max.x - min.x, max.y - min.y);
            float gap = Vector2.Distance(p[p.Count - 1], p[0]);

            // closed shapes: circles, ellipses, polygons
            if (gap < CloseGap * size && length > 2.2f * size)
            {
                FitCircle(p, out var c, out float r);
                float turned = Winding(p, c, null);
                if (Mathf.Abs(turned) >= 280f && Mathf.Abs(turned) <= 450f)
                {
                    // the loop once round (an end drawn past the start is cut where it comes back), its corners found
                    // all the way round (where it closes too)
                    var loop = Loop(p);
                    FitCircle(loop, out c, out r);
                    var lightLoop = SmoothLoop(loop, sigmaN * 0.45f);
                    var loopCorners = LoopCorners(lightLoop, reachN, CornerDegrees);
                    var q = RobustSmooth(loop, sigmaN);
                    RadiusSpread(q, c, r, out float spread, out float worst);
                    float start = Mathf.Atan2(p[0].y - c.y, p[0].x - c.x);
                    if (loopCorners.Count <= 1)
                    {
                        // an oval long enough to tell is an ellipse; otherwise a circle, if it is round enough
                        if (FitEllipse(q, out var ec, out var ax, out var ay, out float a, out float b, out float err) &&
                            Mathf.Max(a, b) / Mathf.Min(a, b) > EllipseAspect && err < EllipseFit)
                        {
                            Vector2 d = p[0] - ec;
                            float s0 = Mathf.Atan2(Vector2.Dot(d, ay) / b, Vector2.Dot(d, ax) / a);
                            result.Kind = StrokeKind.Ellipse;
                            Ring(ec, ax, ay, a, b, s0, 360f * Mathf.Sign(turned), step, result.Points);
                            return result;
                        }
                        if (spread < CircleFit && worst < CircleWorst)
                        {
                            result.Kind = StrokeKind.Circle;
                            Ring(c, Vector2.right, Vector2.up, r, r, start, 360f * Mathf.Sign(turned), step, result.Points);
                            return result;
                        }
                    }
                    if (loopCorners.Count >= 3 && loopCorners.Count <= 6 && Polygon(lightLoop, loopCorners, unit, true, result.Points))
                    {
                        result.Kind = StrokeKind.Polygon;
                        result.Corners = loopCorners.Count;
                        StartNear(result.Points, p[0]);
                        return result;
                    }
                    result.Points.Clear();
                }
            }

            // open: a line, an arc, a polyline, or a smooth curve with its corners kept
            if (corners.Count == 0)
            {
                var q = RobustSmooth(p, sigmaN);
                if (Straight(q, 0, q.Count - 1, unit))
                {
                    FitLine(p, 0, p.Count - 1, out var c0, out var d0);
                    result.Kind = StrokeKind.Line;
                    result.Points.Add(Project(c0, d0, p[0]));
                    result.Points.Add(Project(c0, d0, p[p.Count - 1]));
                    return result;
                }
                FitCircle(q, out var c, out float r);
                var angles = new List<float>(q.Count);
                float turned = Winding(q, c, angles);
                RadiusSpread(q, c, r, out float spread, out _);
                if (Mathf.Abs(turned) >= ArcMinDegrees && Mathf.Abs(turned) <= ArcMaxDegrees && spread < ArcFit && r < 3f * size)
                {
                    result.Kind = StrokeKind.Arc;
                    Ring(c, Vector2.right, Vector2.up, r, r, angles[0], turned, step, result.Points);
                    return result;
                }
            }
            else
            {
                bool allStraight = true;
                int from = 0;
                for (int i = 0; i <= corners.Count && allStraight; i++)
                {
                    int to = i < corners.Count ? corners[i] : p.Count - 1;
                    if (to - from > 1) allStraight = Straight(RobustSmooth(Slice(p, from, to), sigmaN), 0, to - from, unit, 1f, SideShare);
                    from = to;
                }
                if (allStraight && Polygon(light, corners, unit, false, result.Points))
                {
                    // (its corners may all have gone: sides that hardly turned are one side)
                    result.Kind = result.Points.Count > 2 ? StrokeKind.Polyline : StrokeKind.Line;
                    result.Corners = result.Points.Count - 2;
                    return result;
                }
                result.Points.Clear();
            }

            // a smooth curve: each piece between corners smoothed on its own (the corners stay sharp), straight pieces straight
            result.Kind = StrokeKind.Curve;
            result.Corners = corners.Count;
            int a0 = 0;
            for (int i = 0; i <= corners.Count; i++)
            {
                int b0 = i < corners.Count ? corners[i] : p.Count - 1;
                var piece = Slice(p, a0, b0);
                if (a0 > 0) piece[0] = light[a0];                       // a corner: where the light smoothing has it
                if (b0 < p.Count - 1) piece[piece.Count - 1] = light[b0];
                if (piece.Count >= 3)
                {
                    var smooth = RobustSmooth(piece, sigmaN);
                    if (Straight(smooth, 0, smooth.Count - 1, unit))
                    {
                        smooth.Clear();
                        smooth.Add(piece[0]);
                        smooth.Add(piece[piece.Count - 1]);
                    }
                    piece = smooth;
                }
                for (int k = result.Points.Count == 0 ? 0 : 1; k < piece.Count; k++) result.Points.Add(piece[k]);
                a0 = b0;
            }
            return result;
        }

        // ------------------------------------------------------------------------------------------------ live

        /// <summary>
        /// The stroke being drawn as it is shown: the tip right where the cursor is (no lag), and behind it the line heals
        /// (each point blends from where the cursor drew it to the smoothed path over <paramref name="healSeconds"/>).
        /// <paramref name="points"/> and <paramref name="times"/> = the stroke's resampled points (see
        /// <see cref="StrokeRecorder"/>), <paramref name="smoothed"/> = their smoothed path.
        /// </summary>
        public static void Heal(IReadOnlyList<Vector2> points, IReadOnlyList<float> times, IReadOnlyList<Vector2> smoothed,
                                float now, float healSeconds, List<Vector2> output)
        {
            output.Clear();
            int n = Math.Min(points.Count, smoothed.Count);
            for (int i = 0; i < n; i++)
            {
                float age = now - times[i];
                float k = healSeconds <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / healSeconds));
                output.Add(Vector2.LerpUnclamped(points[i], smoothed[i], k));
            }
        }

        /// <summary>
        /// The settling animation's path: <paramref name="from"/> (as it was shown) turning into <paramref name="to"/> (as it
        /// settled), point for point by their share of the length; <paramref name="t"/> 0..1.
        /// </summary>
        public static void Blend(IReadOnlyList<Vector2> from, IReadOnlyList<Vector2> to, float t, int count, List<Vector2> output)
        {
            output.Clear();
            if (to.Count == 0) return;
            if (from.Count == 0 || t >= 1f)
            {
                for (int i = 0; i < to.Count; i++) output.Add(to[i]);
                return;
            }
            count = Math.Max(2, count);
            var a = new Walk(from);
            var b = new Walk(to);
            for (int i = 0; i < count; i++)
            {
                float s = i / (float)(count - 1);
                output.Add(Vector2.LerpUnclamped(a.To(s), b.To(s), t));
            }
        }

        /// <summary><see cref="At"/> for shares that only grow: goes along the polyline once (from its start for every point, a circle turning round took the TV box 60-100 ms a
        /// frame).</summary>
        struct Walk
        {
            readonly IReadOnlyList<Vector2> _pts;
            readonly float _total;
            float _walked;
            int _i;

            public Walk(IReadOnlyList<Vector2> pts)
            {
                _pts = pts;
                _total = Length(pts);
                _walked = 0f;
                _i = 1;
            }

            public Vector2 To(float s)
            {
                if (_total <= 0f) return _pts[0];
                float want = Mathf.Clamp01(s) * _total;
                for (; _i < _pts.Count; _i++)
                {
                    float seg = Vector2.Distance(_pts[_i - 1], _pts[_i]);
                    if (_walked + seg >= want && seg > 0f) return Vector2.Lerp(_pts[_i - 1], _pts[_i], (want - _walked) / seg);
                    _walked += seg;
                }
                return _pts[_pts.Count - 1];
            }
        }

        /// <summary>The point at share <paramref name="s"/> of a polyline's length.</summary>
        public static Vector2 At(IReadOnlyList<Vector2> pts, float s)
        {
            if (pts.Count == 1) return pts[0];
            float total = Length(pts);
            if (total <= 0f) return pts[0];
            float want = Mathf.Clamp01(s) * total, walked = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                float seg = Vector2.Distance(pts[i - 1], pts[i]);
                if (walked + seg >= want && seg > 0f) return Vector2.Lerp(pts[i - 1], pts[i], (want - walked) / seg);
                walked += seg;
            }
            return pts[pts.Count - 1];
        }

        // ------------------------------------------------------------------------------------------------ pieces

        public static float Length(IReadOnlyList<Vector2> pts)
        {
            float l = 0f;
            for (int i = 1; i < pts.Count; i++) l += Vector2.Distance(pts[i - 1], pts[i]);
            return l;
        }

        /// <summary>Points every <paramref name="step"/> of arc length along the polyline (first and last kept).</summary>
        public static void Resample(IReadOnlyList<Vector2> pts, float step, List<Vector2> output)
        {
            output.Clear();
            if (pts.Count == 0) return;
            output.Add(pts[0]);
            float carry = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                Vector2 a = pts[i - 1], b = pts[i];
                float seg = Vector2.Distance(a, b);
                if (seg <= 1e-6f) continue;
                float d = step - carry;
                while (d <= seg)
                {
                    output.Add(Vector2.LerpUnclamped(a, b, d / seg));
                    d += step;
                }
                carry = seg - (d - step);
            }
            if (Vector2.Distance(output[output.Count - 1], pts[pts.Count - 1]) > step * 0.25f) output.Add(pts[pts.Count - 1]);
        }

        static List<Vector2> Slice(List<Vector2> p, int from, int to)
        {
            var s = new List<Vector2>(to - from + 1);
            for (int i = from; i <= to; i++) s.Add(p[i]);
            return s;
        }

        static void Bounds(List<Vector2> p, out Vector2 min, out Vector2 max)
        {
            min = max = p[0];
            foreach (var q in p)
            {
                min = Vector2.Min(min, q);
                max = Vector2.Max(max, q);
            }
        }

        /// <summary>
        /// A Gaussian over evenly spaced points, <paramref name="sigmaN"/> in points. The ends stay where they are (the
        /// path is mirrored through each end, so it neither curls nor shrinks toward them); <paramref name="weights"/>
        /// (the robust pass) let outliers count less.
        /// </summary>
        public static List<Vector2> Smooth(List<Vector2> p, float sigmaN, float[] weights = null, List<Vector2> output = null)
        {
            int n = p.Count;
            var o = output ?? new List<Vector2>(n);
            o.Clear();
            if (n < 3 || sigmaN < 0.5f)
            {
                o.AddRange(p);
                return o;
            }
            int r = Math.Min((int)Math.Ceiling(3f * sigmaN), n - 1);
            var kernel = Kernel(r, sigmaN);
            Vector2 first = p[0], last = p[n - 1];
            for (int i = 0; i < n; i++)
            {
                Vector2 sum = Vector2.zero;
                float wsum = 0f;
                for (int j = -r; j <= r; j++)
                {
                    int k = i + j;
                    Vector2 q;
                    float w;
                    if (k < 0)
                    {
                        q = 2f * first - p[-k];       // odd reflection through the first point
                        w = weights != null ? weights[-k] : 1f;
                    }
                    else if (k >= n)
                    {
                        int m = 2 * (n - 1) - k;
                        q = 2f * last - p[m];
                        w = weights != null ? weights[m] : 1f;
                    }
                    else
                    {
                        q = p[k];
                        w = weights != null ? weights[k] : 1f;
                    }
                    float kw = kernel[j + r] * w;
                    sum += q * kw;
                    wsum += kw;
                }
                o.Add(wsum > 1e-9f ? sum / wsum : p[i]);
            }
            o[0] = first;
            o[n - 1] = last;
            return o;
        }

        static float[] Kernel(int r, float sigmaN)
        {
            var k = new float[2 * r + 1];
            for (int j = -r; j <= r; j++) k[j + r] = Mathf.Exp(-0.5f * (j / sigmaN) * (j / sigmaN));
            return k;
        }

        /// <summary>Smoothing the pose model's jumps can't pull: smooth, weigh each point by how far it is from the smooth
        /// path (Tukey's biweight at 4.5 median distances), smooth again (twice).</summary>
        public static List<Vector2> RobustSmooth(List<Vector2> p, float sigmaN, int iterations = 2)
        {
            var s = Smooth(p, sigmaN);
            if (p.Count < 3) return s;
            var w = new float[p.Count];
            var res = new float[p.Count];
            for (int it = 0; it < iterations; it++)
            {
                for (int i = 0; i < p.Count; i++) res[i] = Vector2.Distance(p[i], s[i]);
                float mad = Median(res) + 1e-6f;
                for (int i = 0; i < p.Count; i++)
                {
                    float u = Mathf.Clamp01(res[i] / (4.5f * mad));
                    w[i] = (1f - u * u) * (1f - u * u) + 0.02f;
                }
                s = Smooth(p, sigmaN, w, s);
            }
            return s;
        }

        static float Median(float[] values)
        {
            var copy = (float[])values.Clone();
            Array.Sort(copy);
            int n = copy.Length;
            return n == 0 ? 0f : (n & 1) == 1 ? copy[n / 2] : 0.5f * (copy[n / 2 - 1] + copy[n / 2]);
        }

        /// <summary>At each point, the angle (degrees) between the way the path goes over the <paramref name="reachN"/>
        /// points before it and over the <paramref name="reachN"/> after it (the best line through each, so the camera's
        /// jitter on single points doesn't count; 0 where it can't be told).</summary>
        public static float[] TurnAngles(List<Vector2> p, int reachN)
        {
            int n = p.Count;
            var ang = new float[n];
            for (int i = 0; i < n; i++)
            {
                int a = Math.Max(0, i - reachN), b = Math.Min(n - 1, i + reachN);
                if (i - a < reachN / 2 || b - i < reachN / 2) continue;
                ang[i] = Vector2.Angle(Heading(p, a, i, n), Heading(p, i, b, n));
            }
            return ang;
        }

        /// <summary>The way the path goes from point <paramref name="from"/> to point <paramref name="to"/> (indices round a
        /// loop of <paramref name="n"/>): the best line through them, pointing from the first to the last.</summary>
        static Vector2 Heading(List<Vector2> p, int from, int to, int n)
        {
            int count = ((to - from) % n + n) % n + 1;
            if (count < 2) return Vector2.zero;
            Vector2 mean = Vector2.zero;
            for (int k = 0; k < count; k++) mean += p[(from + k) % n];
            mean /= count;
            float sxx = 0f, sxy = 0f, syy = 0f;
            for (int k = 0; k < count; k++)
            {
                Vector2 q = p[(from + k) % n] - mean;
                sxx += q.x * q.x;
                sxy += q.x * q.y;
                syy += q.y * q.y;
            }
            float angle = 0.5f * Mathf.Atan2(2f * sxy, sxx - syy);
            var d = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            return Vector2.Dot(p[(from + count - 1) % n] - p[from % n], d) < 0f ? -d : d;
        }

        /// <summary>
        /// Indices of the corners of <paramref name="p"/> (lightly smoothed): the sharpest point of each run of turns sharper
        /// than <paramref name="degrees"/>, if the path still turns <see cref="CornerDegreesFar"/> measured twice as far
        /// (the camera's wobble and the pose model's jumps turn as sharply now and then, but they come back).
        /// </summary>
        public static List<int> Corners(List<Vector2> p, int reachN, float degrees)
        {
            var ang = TurnAngles(p, reachN);
            var far = TurnAngles(p, 2 * reachN);
            var output = new List<int>();
            int n = p.Count;
            for (int i = 0; i < n;)
            {
                if (ang[i] <= degrees)
                {
                    i++;
                    continue;
                }
                int j = i;
                while (j < n && ang[j] > degrees * 0.8f) j++;
                int k = i;
                for (int m = i; m < j; m++)
                    if (ang[m] > ang[k]) k = m;
                bool real = far[k] > CornerDegreesFar;
                if (real && (output.Count == 0 || k - output[output.Count - 1] > reachN)) output.Add(k);
                i = j;
            }
            return output;
        }

        /// <summary>
        /// The camera's samples of a finished stroke (30 a second, each with the pose model's noise: 1-3 % of a torso length, now and then a jump) as a hand's
        /// way, <see cref="EvenRate"/> points a second, which is what <see cref="Shape"/> cleans: at every moment a line laid through the samples before and after
        /// it (weighted by a bell of <paramref name="sigma"/> seconds; the ones far from it count less, then not at all). The stroke is finished, so looking both
        /// ways costs no time. (2026-12-24, simulated hands with that noise: circles of 110 px found again 76 % of the time, triangles 86 %, lines 100 %; raw none, from the
        /// brush shown as before 46, 50 and 60 %. A wider bell rounds squares and zigzags off.)
        /// </summary>
        public static List<Vector2> Even(IReadOnlyList<Vector2> points, IReadOnlyList<float> times, float unit, float sigma = EvenSigma, List<Vector2> output = null)
        {
            var o = output ?? new List<Vector2>();
            o.Clear();
            int n = points.Count;
            if (n < 4 || times[n - 1] - times[0] < 0.1f)
            {
                for (int i = 0; i < n; i++) o.Add(points[i]);
                return o;
            }
            float t0 = times[0], t1 = times[n - 1];
            int count = Math.Max(2, Mathf.CeilToInt((t1 - t0) * EvenRate));
            var weights = new float[n];
            for (int i = 0; i < n; i++) weights[i] = 1f;
            for (int round = 0; round < 2; round++)   // how far each sample lies from the line through its neighbours
                for (int i = 0; i < n; i++)
                {
                    float d = Vector2.Distance(points[i], Local(points, times, weights, times[i], sigma * 1.5f, i)) / (SpikeDistance * 1.6f * unit);
                    weights[i] = d >= 1f ? 0f : (1f - d * d) * (1f - d * d);
                }
            weights[0] = Mathf.Max(weights[0], 0.5f);
            weights[n - 1] = Mathf.Max(weights[n - 1], 0.5f);
            for (int k = 0; k <= count; k++) o.Add(Local(points, times, weights, Mathf.Lerp(t0, t1, k / (float)count), sigma, -1));
            Settle(o, unit, arriving: true);
            o.Reverse();
            Settle(o, unit, arriving: false);
            o.Reverse();
            return o;
        }

        public const float EvenRate = 60f, EvenSigma = 0.04f;

        /// <summary>A hand stands while it stays this close (torso lengths) for this long (seconds); samples in a row (<see cref="EvenRate"/>) may lie further off, up to twice that.</summary>
        const float StillRadius = 0.05f, StillSeconds = 0.18f;
        const int Excursion = 5;
        /// <summary>To drop what came before a stop takes a surer one: this long (seconds), its two halves no further apart than this. A slow, noisy start looks like a stop for a
        /// moment (without this one stroke in 60 lost up to 120 px of its beginning; a drift of 0.04 lets that back in).</summary>
        const float ArrivedSeconds = 0.22f, StillDrift = 0.03f;

        /// <summary>
        /// A hand that stood still for a moment before it drew (or after): that is one point, not a knot of noise (a line got a hook from it).
        /// <paramref name="arriving"/>: it may also have come to that stop in the stroke's first moment, the last of its way in; that goes too.
        /// </summary>
        static void Settle(List<Vector2> o, float unit, bool arriving)
        {
            int last = arriving ? Mathf.Min((int)(StrokeRecorder.ArrivingSeconds * EvenRate), o.Count - 2) : 0;
            for (int from = 0; from <= last; from++)
            {
                Vector2 sum = o[from];
                int stayed = from + 1;   // up to where it stood
                for (int k = stayed; k < o.Count && k - stayed <= Excursion; k++)
                {
                    float d = Vector2.Distance(o[k], sum / (stayed - from));
                    if (d > 2f * StillRadius * unit) break;
                    if (d > StillRadius * unit) continue;   // (off for a moment: it still stands if it comes back)
                    for (int m = stayed; m <= k; m++) sum += o[m];
                    stayed = k + 1;
                }
                int n = stayed - from;
                if (n < (from > 0 ? ArrivedSeconds : StillSeconds) * EvenRate || stayed >= o.Count) continue;
                if (from > 0 && Drift(o, from, stayed) > StillDrift * unit) continue;
                o.RemoveRange(0, stayed - 1);
                o[0] = sum / n;
                return;
            }
        }

        /// <summary>How far apart the middles of the first and the second half of these points lie.</summary>
        static float Drift(List<Vector2> o, int from, int to)
        {
            int half = (to - from) / 2;
            Vector2 a = Vector2.zero, b = Vector2.zero;
            for (int i = 0; i < half; i++)
            {
                a += o[from + i];
                b += o[to - 1 - i];
            }
            return Vector2.Distance(a, b) / half;
        }

        /// <summary>A line through the samples round a moment (weighted least squares), at that moment; without sample <paramref name="skip"/>.</summary>
        static Vector2 Local(IReadOnlyList<Vector2> p, IReadOnlyList<float> t, float[] w, float at, float sigma, int skip)
        {
            int n = p.Count, lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int m = (lo + hi) / 2;
                if (t[m] <= at) lo = m;
                else hi = m;
            }
            float s0 = 0f, s1 = 0f, s2 = 0f;
            Vector2 a = Vector2.zero, b = Vector2.zero;
            int seen = 0;
            for (int way = 0; way < 2; way++)
                for (int i = way == 0 ? lo : lo + 1; i >= 0 && i < n; i += way == 0 ? -1 : 1)
                {
                    float d = t[i] - at;
                    if (Mathf.Abs(d) > 3f * sigma) break;
                    if (i == skip || w[i] <= 0f) continue;
                    float k = w[i] * Mathf.Exp(-0.5f * d * d / (sigma * sigma));
                    s0 += k;
                    s1 += k * d;
                    s2 += k * d * d;
                    a += p[i] * k;
                    b += p[i] * (k * d);
                    seen++;
                }
            float det = s0 * s2 - s1 * s1;
            if (seen >= 3 && s0 > 0.15f && det > 1e-3f * s0 * s0 * sigma * sigma) return (a * s2 - b * s1) / det;
            // too few round it (the camera didn't see the hand for a moment): straight across
            while (lo > 0 && (lo == skip || w[lo] <= 0f)) lo--;
            while (hi < n - 1 && (hi == skip || w[hi] <= 0f)) hi++;
            float span = t[hi] - t[lo];
            return span <= 1e-5f ? p[lo] : Vector2.Lerp(p[lo], p[hi], (at - t[lo]) / span);
        }

        /// <summary>
        /// The pose model's jumps taken out of the cursor's points (a frame apart): a point farther than
        /// <see cref="SpikeDistance"/> (and five median distances) from the points around it in time (robustly smoothed,
        /// 2.5 frames) is put back on their path. A jump lasts a few frames and goes 50-80 px out and back; a drawn corner
        /// is never cut that much at a hand's speeds. (Along the path instead of in time, a jump's way out and back is as
        /// long as a real part of the stroke and the smoothing follows it.)
        /// </summary>
        public static List<Vector2> Despike(IReadOnlyList<Vector2> raw, float unit)
        {
            var p = new List<Vector2>(raw.Count);
            for (int i = 0; i < raw.Count; i++) p.Add(raw[i]);
            if (p.Count < 7) return p;
            var smooth = RobustSmooth(p, 2.5f);
            var res = new float[p.Count];
            for (int i = 0; i < p.Count; i++) res[i] = Vector2.Distance(p[i], smooth[i]);
            float limit = Mathf.Max(5f * Median(res), SpikeDistance * unit);
            for (int i = 1; i < p.Count - 1; i++)
                if (res[i] > limit) p[i] = smooth[i];
            return p;
        }

        /// <summary>A closed stroke once round: cut where it comes back nearest its start after half its length (a gap
        /// that is left is closed by going round).</summary>
        static List<Vector2> Loop(List<Vector2> p)
        {
            int n = p.Count, best = n - 1;
            float bestD = float.MaxValue;
            for (int i = n / 2; i < n; i++)
            {
                float d = Vector2.Distance(p[i], p[0]);
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            var loop = Slice(p, 0, best);
            if (loop.Count > 2 && Vector2.Distance(loop[loop.Count - 1], loop[0]) < 1e-3f) loop.RemoveAt(loop.Count - 1);
            return loop;
        }

        /// <summary><see cref="Smooth"/> round a loop (no ends).</summary>
        static List<Vector2> SmoothLoop(List<Vector2> p, float sigmaN)
        {
            int n = p.Count;
            var o = new List<Vector2>(n);
            if (n < 3 || sigmaN < 0.5f)
            {
                o.AddRange(p);
                return o;
            }
            int r = Math.Min((int)Math.Ceiling(3f * sigmaN), n / 2);
            var kernel = Kernel(r, sigmaN);
            for (int i = 0; i < n; i++)
            {
                Vector2 sum = Vector2.zero;
                float wsum = 0f;
                for (int j = -r; j <= r; j++)
                {
                    sum += p[((i + j) % n + n) % n] * kernel[j + r];
                    wsum += kernel[j + r];
                }
                o.Add(sum / wsum);
            }
            return o;
        }

        /// <summary><see cref="TurnAngles"/> round a loop.</summary>
        static float[] LoopTurnAngles(List<Vector2> p, int reachN)
        {
            int n = p.Count;
            var ang = new float[n];
            reachN = Math.Min(reachN, Math.Max(1, n / 3));
            for (int i = 0; i < n; i++) ang[i] = Vector2.Angle(Heading(p, i - reachN + n, i, n), Heading(p, i, i + reachN, n));
            return ang;
        }

        /// <summary><see cref="Corners"/> round a loop (where it closes too), in order round it.</summary>
        static List<int> LoopCorners(List<Vector2> p, int reachN, float degrees)
        {
            int n = p.Count;
            var ang = LoopTurnAngles(p, reachN);
            var far = LoopTurnAngles(p, 2 * reachN);
            // start the search at the flattest place, so no run of turns is cut in two
            int flat = 0;
            for (int i = 1; i < n; i++)
                if (ang[i] < ang[flat]) flat = i;
            var output = new List<int>();
            for (int i = 0; i < n;)
            {
                int at = (flat + i) % n;
                if (ang[at] <= degrees)
                {
                    i++;
                    continue;
                }
                int j = i, k = at;
                while (j < n && ang[(flat + j) % n] > degrees * 0.8f)
                {
                    if (ang[(flat + j) % n] > ang[k]) k = (flat + j) % n;
                    j++;
                }
                if (far[k] > CornerDegreesFar && (output.Count == 0 || Gap(output[output.Count - 1], k, n) > reachN)) output.Add(k);
                i = j;
            }
            if (output.Count > 1 && Gap(output[output.Count - 1], output[0], n) <= reachN) output.RemoveAt(output.Count - 1);
            output.Sort();
            return output;
        }

        static int Gap(int a, int b, int n) => ((b - a) % n + n) % n;

        /// <summary>A closed path (first point = last) turned to begin at its point nearest <paramref name="start"/>.</summary>
        static void StartNear(List<Vector2> closed, Vector2 start)
        {
            int n = closed.Count - 1;
            if (n < 2) return;
            int best = 0;
            for (int i = 1; i < n; i++)
                if (Vector2.Distance(closed[i], start) < Vector2.Distance(closed[best], start)) best = i;
            if (best == 0) return;
            var turned = new List<Vector2>(n + 1);
            for (int i = 0; i < n; i++) turned.Add(closed[(best + i) % n]);
            turned.Add(turned[0]);
            closed.Clear();
            closed.AddRange(turned);
        }

        /// <summary>Is the piece from <paramref name="from"/> to <paramref name="to"/> straight: no point farther from its
        /// chord than <see cref="StraightShare"/> of it (or <see cref="StraightMin"/>)?</summary>
        static bool Straight(List<Vector2> p, int from, int to, float unit, float looser = 1f, float share = StraightShare)
        {
            Vector2 a = p[from], b = p[to], d = b - a;
            float len = d.magnitude, dev = 0f;
            if (len < 1e-5f)
            {
                for (int i = from; i <= to; i++) dev = Mathf.Max(dev, Vector2.Distance(p[i], a));
            }
            else
            {
                var normal = new Vector2(-d.y, d.x) / len;
                for (int i = from; i <= to; i++) dev = Mathf.Max(dev, Mathf.Abs(Vector2.Dot(p[i] - a, normal)));
            }
            return dev <= Mathf.Max(StraightMin * unit * looser, share * len);
        }

        /// <summary>The best line through the points (total least squares): a point on it and its direction.</summary>
        static void FitLine(List<Vector2> p, int from, int to, out Vector2 centre, out Vector2 direction)
        {
            centre = Vector2.zero;
            int n = to - from + 1;
            for (int i = from; i <= to; i++) centre += p[i];
            centre /= n;
            float sxx = 0f, sxy = 0f, syy = 0f;
            for (int i = from; i <= to; i++)
            {
                Vector2 q = p[i] - centre;
                sxx += q.x * q.x;
                sxy += q.x * q.y;
                syy += q.y * q.y;
            }
            float angle = 0.5f * Mathf.Atan2(2f * sxy, sxx - syy);
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        static Vector2 Project(Vector2 c, Vector2 d, Vector2 p) => c + d * Vector2.Dot(p - c, d);

        static bool Intersect(Vector2 c1, Vector2 d1, Vector2 c2, Vector2 d2, out Vector2 x)
        {
            float det = -d1.x * d2.y + d2.x * d1.y;
            x = default;
            if (Mathf.Abs(det) < 1e-6f) return false;
            Vector2 e = c2 - c1;
            float s = (-e.x * d2.y + d2.x * e.y) / det;
            x = c1 + d1 * s;
            return true;
        }

        /// <summary>Kasa's algebraic circle through the points.</summary>
        static void FitCircle(List<Vector2> p, out Vector2 centre, out float radius)
        {
            Vector2 mean = Vector2.zero;
            foreach (var q in p) mean += q;
            mean /= p.Count;
            // least squares of 2 cx x + 2 cy y + k = x^2 + y^2 about the mean (better conditioned)
            double sxx = 0, sxy = 0, syy = 0, sx = 0, sy = 0, sz = 0, sxz = 0, syz = 0;
            int n = p.Count;
            foreach (var q in p)
            {
                double x = q.x - mean.x, y = q.y - mean.y, z = x * x + y * y;
                sxx += x * x; sxy += x * y; syy += y * y; sx += x; sy += y; sz += z; sxz += x * z; syz += y * z;
            }
            // normal equations for (A, B, C) with A x + B y + C = z
            double[,] m = { { sxx, sxy, sx }, { sxy, syy, sy }, { sx, sy, n } };
            double[] rhs = { sxz, syz, sz };
            if (!Solve3(m, rhs, out var sol))
            {
                centre = mean;
                radius = 0f;
                foreach (var q in p) radius += Vector2.Distance(q, mean);
                radius /= n;
                return;
            }
            double cx = sol[0] / 2, cy = sol[1] / 2;
            centre = new Vector2((float)cx + mean.x, (float)cy + mean.y);
            radius = (float)Math.Sqrt(Math.Max(sol[2] + cx * cx + cy * cy, 1e-9));
        }

        static bool Solve3(double[,] m, double[] b, out double[] x)
        {
            x = new double[3];
            var a = new double[3, 4];
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++) a[i, j] = m[i, j];
                a[i, 3] = b[i];
            }
            for (int c = 0; c < 3; c++)
            {
                int pivot = c;
                for (int r = c + 1; r < 3; r++)
                    if (Math.Abs(a[r, c]) > Math.Abs(a[pivot, c])) pivot = r;
                if (Math.Abs(a[pivot, c]) < 1e-12) return false;
                if (pivot != c)
                    for (int j = 0; j < 4; j++) (a[c, j], a[pivot, j]) = (a[pivot, j], a[c, j]);
                for (int r = 0; r < 3; r++)
                {
                    if (r == c) continue;
                    double f = a[r, c] / a[c, c];
                    for (int j = c; j < 4; j++) a[r, j] -= f * a[c, j];
                }
            }
            for (int i = 0; i < 3; i++) x[i] = a[i, 3] / a[i, i];
            return true;
        }

        static void RadiusSpread(List<Vector2> q, Vector2 c, float r, out float spread, out float worst)
        {
            double sum = 0;
            worst = 0f;
            foreach (var p in q)
            {
                float d = Vector2.Distance(p, c) - r;
                sum += d * d;
                worst = Mathf.Max(worst, Mathf.Abs(d));
            }
            spread = r > 0f ? (float)Math.Sqrt(sum / q.Count) / r : float.MaxValue;
            worst = r > 0f ? worst / r : float.MaxValue;
        }

        /// <summary>The signed angle (degrees) the path turns around <paramref name="c"/>; each point's unwrapped angle
        /// (radians) into <paramref name="angles"/> if given.</summary>
        static float Winding(List<Vector2> p, Vector2 c, List<float> angles)
        {
            float first = Mathf.Atan2(p[0].y - c.y, p[0].x - c.x), previous = first, total = 0f;
            angles?.Add(first);
            for (int i = 1; i < p.Count; i++)
            {
                float a = Mathf.Atan2(p[i].y - c.y, p[i].x - c.x);
                float d = a - previous;
                while (d > Mathf.PI) d -= 2f * Mathf.PI;
                while (d < -Mathf.PI) d += 2f * Mathf.PI;
                total += d;
                previous = a;
                angles?.Add(first + total);
            }
            return total * Mathf.Rad2Deg;
        }

        /// <summary>An ellipse through the points: its axes from their spread, then least squares for 1/a^2 and 1/b^2;
        /// <paramref name="err"/> = how far the points are from it (RMS, a share of its size).</summary>
        static bool FitEllipse(List<Vector2> p, out Vector2 centre, out Vector2 ax, out Vector2 ay, out float a, out float b, out float err)
        {
            FitLine(p, 0, p.Count - 1, out centre, out ax);
            ay = new Vector2(-ax.y, ax.x);
            double suu = 0, suv = 0, svv = 0, su = 0, sv = 0;
            foreach (var q in p)
            {
                Vector2 d = q - centre;
                double u = Vector2.Dot(d, ax), v = Vector2.Dot(d, ay), u2 = u * u, v2 = v * v;
                suu += u2 * u2; suv += u2 * v2; svv += v2 * v2; su += u2; sv += v2;
            }
            double det = suu * svv - suv * suv;
            a = b = err = 0f;
            if (Math.Abs(det) < 1e-12) return false;
            double A = (su * svv - sv * suv) / det, B = (suu * sv - suv * su) / det;
            if (A <= 0 || B <= 0) return false;
            a = (float)(1 / Math.Sqrt(A));
            b = (float)(1 / Math.Sqrt(B));
            double sum = 0;
            foreach (var q in p)
            {
                Vector2 d = q - centre;
                double u = Vector2.Dot(d, ax), v = Vector2.Dot(d, ay);
                double e = Math.Sqrt(u * u / (a * a) + v * v / (b * b)) - 1;
                sum += e * e;
            }
            err = (float)Math.Sqrt(sum / p.Count);
            return true;
        }

        /// <summary>Points along an ellipse (a circle when a == b) from <paramref name="start"/> (radians, in the axes'
        /// frame) turning <paramref name="sweepDegrees"/> (signed), about every <paramref name="step"/>.</summary>
        static void Ring(Vector2 c, Vector2 ax, Vector2 ay, float a, float b, float start, float sweepDegrees, float step, List<Vector2> output)
        {
            float perimeter = Mathf.PI * (3f * (a + b) - Mathf.Sqrt((3f * a + b) * (a + 3f * b)));
            int n = Math.Max(12, (int)(perimeter * Mathf.Abs(sweepDegrees) / 360f / step));
            float sweep = sweepDegrees * Mathf.Deg2Rad;
            for (int i = 0; i <= n; i++)
            {
                float t = start + sweep * i / n;
                output.Add(c + ax * (a * Mathf.Cos(t)) + ay * (b * Mathf.Sin(t)));
            }
        }

        /// <summary>
        /// Straight sides between the corners, each the best line through its points (without the rounded bit at each
        /// corner), the corners where the lines meet (or the drawn corner, when they'd meet far from it). False when a side
        /// isn't straight.
        /// </summary>
        static bool Polygon(List<Vector2> p, List<int> found, float unit, bool closed, List<Vector2> output)
        {
            output.Clear();
            var corners = new List<int>(found);
            var idx = new List<int>();
            var sides = new List<(Vector2 c, Vector2 d)>();
            // sides meeting at less than MinSideTurn aren't two sides (a kink of the camera's wobble): their corner goes
            while (true)
            {
                if (!Sides(p, corners, unit, closed, idx, sides)) return false;
                int weakest = -1;
                float least = MinSideTurn;
                for (int i = closed ? 0 : 1; i < sides.Count; i++)
                {
                    float turn = Vector2.Angle(sides[(i - 1 + sides.Count) % sides.Count].d, sides[i].d);
                    if (turn < least)
                    {
                        least = turn;
                        weakest = i;
                    }
                }
                if (weakest < 0) break;
                // the corner between sides weakest - 1 and weakest: idx[weakest]
                corners.Remove(idx[weakest]);
                if (closed && corners.Count < 3) return false;
            }
            Vector2 Meet(int i, Vector2 drawn)
            {
                var (c1, d1) = sides[(i - 1 + sides.Count) % sides.Count];
                var (c2, d2) = sides[i];
                return Intersect(c1, d1, c2, d2, out var x) && Vector2.Distance(x, drawn) < 0.25f * unit ? x : drawn;
            }
            if (closed)
            {
                for (int i = 0; i < sides.Count; i++) output.Add(Meet(i, p[idx[i]]));
                output.Add(output[0]);
            }
            else
            {
                output.Add(Project(sides[0].c, sides[0].d, p[0]));
                for (int i = 1; i < sides.Count; i++) output.Add(Meet(i, p[idx[i]]));
                output.Add(Project(sides[sides.Count - 1].c, sides[sides.Count - 1].d, p[p.Count - 1]));
            }
            return true;
        }

        /// <summary>The sides between the corners (closed: round the loop, from the last corner), each the best line
        /// through its points without the rounded bit at each corner, pointing along the path. False when one isn't straight.
        /// <paramref name="idx"/> = the corners' indices in order, each side from idx[i] to idx[i + 1].</summary>
        static bool Sides(List<Vector2> p, List<int> corners, float unit, bool closed, List<int> idx, List<(Vector2 c, Vector2 d)> sides)
        {
            idx.Clear();
            sides.Clear();
            if (closed)
            {
                idx.Add(corners[corners.Count - 1]);
                idx.AddRange(corners);
            }
            else
            {
                idx.Add(0);
                idx.AddRange(corners);
                idx.Add(p.Count - 1);
            }
            for (int s = 0; s + 1 < idx.Count; s++)
            {
                int a = idx[s], b = idx[s + 1];
                var seg = new List<Vector2>();
                if (closed && a >= b)
                {
                    for (int i = a; i < p.Count; i++) seg.Add(p[i]);
                    for (int i = 0; i <= b; i++) seg.Add(p[i]);
                }
                else
                    for (int i = a; i <= b; i++) seg.Add(p[i]);
                if (seg.Count < 3) return false;
                if (!Straight(seg, 0, seg.Count - 1, unit, 1.6f, SideShare)) return false;
                int trim = Math.Max(1, seg.Count / 6);
                Vector2 c, d;
                if (seg.Count > 2 * trim + 2) FitLine(seg, trim, seg.Count - 1 - trim, out c, out d);
                else FitLine(seg, 0, seg.Count - 1, out c, out d);
                if (Vector2.Dot(seg[seg.Count - 1] - seg[0], d) < 0f) d = -d;
                sides.Add((c, d));
            }
            return true;
        }
    }
}
