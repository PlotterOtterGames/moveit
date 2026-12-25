using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Fairy.Tests
{
    /// <summary>How somebody draws: sizes in torso lengths, speeds in torso lengths a second.</summary>
    public sealed class Drawer
    {
        public string Name;
        public float Small, Big, Slow, Quick, Tilt, Wobble, Round, Uneven, Open;
        /// <summary>The camera: its noise (torso lengths), its jumps a second, its samples a second.</summary>
        public float Noise = 0.012f, Jumps = 0.02f, Rate = 30f;

        public static readonly Drawer Adult = new Drawer { Name = "grown-up", Small = 0.6f, Big = 0.95f, Slow = 2.4f, Quick = 4f, Tilt = 7, Wobble = 0.012f, Round = 0.05f, Uneven = 0.12f, Open = 0.06f };
        public static readonly Drawer Swisher = new Drawer { Name = "swisher", Small = 0.8f, Big = 1.3f, Slow = 5f, Quick = 8f, Tilt = 10, Wobble = 0.02f, Round = 0.10f, Uneven = 0.2f, Open = 0.12f, Noise = 0.02f };
        public static readonly Drawer Child = new Drawer { Name = "child", Small = 0.45f, Big = 0.95f, Slow = 1.4f, Quick = 3.6f, Tilt = 13, Wobble = 0.035f, Round = 0.12f, Uneven = 0.28f, Open = 0.16f, Noise = 0.016f };
        public static readonly Drawer Small5 = new Drawer { Name = "small child", Small = 0.38f, Big = 0.9f, Slow = 1.0f, Quick = 3f, Tilt = 17, Wobble = 0.05f, Round = 0.16f, Uneven = 0.36f, Open = 0.22f, Noise = 0.02f, Jumps = 0.05f };
        public static readonly Drawer[] All = { Adult, Swisher, Child, Small5 };
    }

    /// <summary>A simulated hand that draws signs, rests and travels, seen by the box's camera.</summary>
    public sealed class SignDrawer
    {
        public readonly List<(double t, Vector2 p)> Samples = new List<(double, Vector2)>();
        public double Now { get; private set; }
        public Vector2 At { get; private set; }
        readonly System.Random _r;
        readonly Drawer _d;
        readonly List<(double t, Vector2 p)> _path = new List<(double, Vector2)>();
        double _next;

        public SignDrawer(Drawer d, int seed, Vector2? at = null)
        {
            _d = d;
            _r = new System.Random(seed);
            At = at ?? new Vector2(0.4f, -0.3f);
            _path.Add((0, At));
        }

        float U(float a, float b) => a + (b - a) * (float)_r.NextDouble();
        float N(float s) => s * (float)(Math.Sqrt(-2 * Math.Log(1 - _r.NextDouble())) * Math.Cos(6.2831853 * _r.NextDouble()));

        public void Rest(float seconds)
        {
            for (double e = Now + seconds; Now < e;) { Now += 1.0 / 240; _path.Add((Now, At)); }
        }

        /// <summary>The corners of a sign, one unit high or wide round its middle.</summary>
        public static Vector2[] Corners(Sign s) => s switch
        {
            Sign.Dash => new[] { new Vector2(-0.5f, 0), new Vector2(0.5f, 0) },
            Sign.Bar => new[] { new Vector2(0, 0.5f), new Vector2(0, -0.5f) },
            Sign.Vee => new[] { new Vector2(-0.42f, 0.5f), new Vector2(0, -0.5f), new Vector2(0.42f, 0.5f) },
            Sign.Roof => new[] { new Vector2(-0.42f, -0.5f), new Vector2(0, 0.5f), new Vector2(0.42f, -0.5f) },
            Sign.Bolt => new[] { new Vector2(0.25f, 0.5f), new Vector2(-0.25f, -0.02f), new Vector2(0.25f, 0.06f), new Vector2(-0.2f, -0.5f) },
            _ => null,
        };

        /// <summary>Draws one sign (from its start after a move there of <paramref name="travel"/> seconds; none: right from where the hand is). Returns when its drawing began and ended.</summary>
        public (double from, double to) Draw(Sign s, float travel = 0f)
        {
            float size = U(_d.Small, _d.Big), tilt = N(_d.Tilt * 0.6f) * Mathf.Deg2Rad;
            bool back = _r.NextDouble() < 0.5;
            var pts = new List<Vector2>();
            if (s == Sign.Ring)
            {
                float a0 = U(0.3f, 2.8f), round = 6.2831853f * (1f - U(-0.12f, 1f) * _d.Open), flat = 1f - U(-1f, 1f) * _d.Uneven * 0.7f, dir = back ? -1 : 1, drift = U(-1, 1) * _d.Open * 0.5f;
                for (int i = 0; i <= 60; i++) { float a = a0 + dir * round * i / 60; pts.Add(new Vector2(Mathf.Cos(a) * 0.5f * flat, Mathf.Sin(a) * 0.5f * (1f + drift * i / 60))); }
            }
            else
            {
                var c = Corners(s);
                for (int i = 0; i < c.Length; i++) c[i] = new Vector2(c[i].x * (1f + U(-1, 1) * _d.Uneven), c[i].y * (1f + U(-1, 1) * _d.Uneven));
                if (back) Array.Reverse(c);
                for (int i = 0; i + 1 < c.Length; i++) for (int k = 0; k < 20; k++) pts.Add(Vector2.Lerp(c[i], c[i + 1], k / 20f));
                pts.Add(c[c.Length - 1]);
                // rounded corners
                int w = Mathf.RoundToInt(_d.Round * 40);
                if (w > 0 && c.Length > 2)
                {
                    var q = new List<Vector2>(pts);
                    for (int i = 0; i < pts.Count; i++) { Vector2 m = default; int n = 0; int ww = Mathf.Min(w, Mathf.Min(i, pts.Count - 1 - i)); for (int k = -ww; k <= ww; k++) { m += q[i + k]; n++; } pts[i] = m / n; }
                }
            }
            float phase = U(0, 6), wob = _d.Wobble;
            float ca = Mathf.Cos(tilt), sa = Mathf.Sin(tilt);
            var start = travel > 0 ? new Vector2(U(-0.2f, 0.9f), U(-0.1f, 0.5f)) : At;
            for (int i = 0; i < pts.Count; i++)
            {
                var q = pts[i] * size;
                q += new Vector2(Mathf.Sin(i * 0.17f + phase), Mathf.Cos(i * 0.13f + phase * 2)) * wob;
                pts[i] = new Vector2(q.x * ca - q.y * sa, q.x * sa + q.y * ca);
            }
            var off = start - pts[0];
            for (int i = 0; i < pts.Count; i++) pts[i] += off;
            if (travel > 0) Go(new List<Vector2> { At, pts[0] }, Vector2.Distance(At, pts[0]) / travel);
            double from = Now;
            Go(pts, U(_d.Slow, _d.Quick));
            return (from, Now);
        }

        public void MoveTo(Vector2 p, float seconds) => Go(new List<Vector2> { At, p }, Vector2.Distance(At, p) / seconds);

        /// <summary>Along the points: easing in and out, slower round tight corners (a hand's own law).</summary>
        void Go(List<Vector2> pts, float speed)
        {
            int n = pts.Count;
            var along = new float[n];
            for (int i = 1; i < n; i++) along[i] = along[i - 1] + Vector2.Distance(pts[i], pts[i - 1]);
            float all = along[n - 1];
            if (all < 1e-4f) return;
            var corner = new List<float>();
            for (int i = 3; i + 3 < n; i++)
            {
                Vector2 a = pts[i] - pts[i - 3], b = pts[i + 3] - pts[i];
                if (Vector2.Angle(a, b) > 50f && (corner.Count == 0 || along[i] - corner[corner.Count - 1] > 0.12f * all)) corner.Add(along[i]);
            }
            float s = 0f;
            int at = 1;
            while (s < all)
            {
                float ends = Mathf.Min(s, all - s) / (0.16f * all);
                float v = speed * Mathf.Clamp(0.12f + ends, 0f, 1f);
                foreach (var c in corner) v = Mathf.Min(v, speed * (0.18f + Mathf.Abs(s - c) / (0.14f * all)));
                s += v / 240f;
                Now += 1.0 / 240;
                while (at < n - 1 && along[at] < s) at++;
                At = Vector2.Lerp(pts[at - 1], pts[at], Mathf.Clamp01((s - along[at - 1]) / Mathf.Max(1e-5f, along[at] - along[at - 1])));
                _path.Add((Now, At));
            }
        }

        /// <summary>What the camera saw of it.</summary>
        public List<(double t, Vector2 p)> Camera()
        {
            var o = new List<(double, Vector2)>();
            int i = 0;
            int jump = 0;
            Vector2 off = default;
            for (double t = 0.01; t < Now; t += (1.0 / _d.Rate) * (1 + 0.12 * (_r.NextDouble() - 0.5)))
            {
                while (i < _path.Count - 1 && _path[i].t < t) i++;
                if (jump == 0 && _r.NextDouble() < _d.Jumps / _d.Rate) { jump = 1 + _r.Next(2); off = new Vector2(N(0.35f), N(0.35f)); }
                var p = _path[i].p + new Vector2(N(_d.Noise), N(_d.Noise));
                if (jump > 0) { p += off; jump--; }
                o.Add((t, p));
            }
            return o;
        }
    }
}
