using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Paint.Tests
{
    /// <summary>
    /// Pikturo!'s stroke mode on simulated hands (<see cref="StrokeShaper"/>, <see cref="StrokeRecorder"/>): shapes drawn
    /// by a hand in the air, with the camera's wobble on them (a slow drift of ~2.5 % of a torso length, the jitter, and
    /// now and then the pose model's jump), must settle into the shape that was meant, and a stroke that is no shape
    /// must come out smooth, not changed into something else. HUD pixels, y down, 480 px per torso length, 60 points a
    /// second along a path drawn at a hand's speed.
    /// </summary>
    public class StrokeShaperTests
    {
        const float Unit = 480f;

        /// <summary>A hand drawing <paramref name="path"/> (0..1 -> HUD px) at <paramref name="speed"/> torso lengths a
        /// second, with the camera's wobble: a smooth random drift of <paramref name="drift"/> torso lengths, jitter, and
        /// <paramref name="jumps"/> jumps of the pose model (a few frames 60 px off).</summary>
        static List<Vector2> Draw(Func<float, Vector2> path, int seed, float drift = 0.025f, float jitter = 0.005f, int jumps = 0,
                                  float speed = 0.9f)
        {
            float length = 0f;
            Vector2 prev = path(0f);
            for (int i = 1; i <= 400; i++)
            {
                var q = path(i / 400f);
                length += Vector2.Distance(prev, q);
                prev = q;
            }
            int frames = Math.Max(20, (int)(length / (speed * Unit) * 60f));
            var rng = new System.Random(seed);
            float G() => (float)(Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble()));
            // the drift: noise smoothed twice over ~0.2 s (the cursor's filters leave no fast part of it), scaled to its size
            var dx = new float[frames + 1];
            var dy = new float[frames + 1];
            float ax = 0f, ay = 0f, bx = 0f, bY = 0f, sum = 0f;
            for (int i = -60; i <= frames; i++)
            {
                ax = ax * 0.9f + G();
                ay = ay * 0.9f + G();
                bx = bx * 0.9f + ax * 0.1f;
                bY = bY * 0.9f + ay * 0.1f;
                if (i < 0) continue;
                dx[i] = bx;
                dy[i] = bY;
                sum += bx * bx + bY * bY;
            }
            float rms = Mathf.Sqrt(sum / (2f * (frames + 1)));
            for (int i = 0; i <= frames; i++)
            {
                dx[i] /= rms;
                dy[i] /= rms;
            }
            var jumpAt = new HashSet<int>();
            var jumpBy = new Dictionary<int, Vector2>();
            for (int j = 0; j < jumps; j++)
            {
                int at = 10 + rng.Next(Math.Max(1, frames - 20));
                var by = new Vector2(G(), G()).normalized * 60f;
                for (int k = 0; k < 4; k++)
                {
                    jumpAt.Add(at + k);
                    jumpBy[at + k] = by;
                }
            }
            var pts = new List<Vector2>();
            for (int i = 0; i <= frames; i++)
            {
                var p = path(i / (float)frames) + new Vector2(dx[i], dy[i]) * (drift * Unit) + new Vector2(G(), G()) * (jitter * Unit);
                if (jumpAt.Contains(i)) p += jumpBy[i];
                pts.Add(p);
            }
            return pts;
        }

        static Func<float, Vector2> Circle(Vector2 c, float r, float turns = 1f, float start = 0.3f) =>
            t => c + new Vector2(Mathf.Cos(start + t * turns * 2f * Mathf.PI), Mathf.Sin(start + t * turns * 2f * Mathf.PI)) * r;

        static Func<float, Vector2> Polyline(params Vector2[] corners) => t =>
        {
            float total = 0f;
            for (int i = 1; i < corners.Length; i++) total += Vector2.Distance(corners[i - 1], corners[i]);
            float want = t * total;
            for (int i = 1; i < corners.Length; i++)
            {
                float seg = Vector2.Distance(corners[i - 1], corners[i]);
                if (want <= seg || i == corners.Length - 1) return Vector2.Lerp(corners[i - 1], corners[i], seg > 0f ? want / seg : 0f);
                want -= seg;
            }
            return corners[corners.Length - 1];
        };

        static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var d = b - a;
            float k = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + d * k);
        }

        /// <summary>How bumpy a path is: the mean turn (degrees) between steps of 16 px.</summary>
        static float Bumpiness(IReadOnlyList<Vector2> path)
        {
            var even = new List<Vector2>();
            StrokeShaper.Resample(path, 16f, even);
            float sum = 0f;
            int n = 0;
            for (int i = 1; i + 1 < even.Count; i++)
            {
                sum += Vector2.Angle(even[i] - even[i - 1], even[i + 1] - even[i]);
                n++;
            }
            return n > 0 ? sum / n : 0f;
        }

        [Test]
        public void TheCamerasOwnSamples_WithAllTheirNoise_SettleAsTheShapesDrawn()
        {
            // 30 samples a second, 2 % of a torso length of noise on each, one of them a jump of 50-140 px: what the box's model says of a moving hand
            var tri = new[] { new Vector2(900f, 260f), new Vector2(1150f, 700f), new Vector2(650f, 700f), new Vector2(900f, 260f) };
            foreach (var (name, path, kind) in new[]
                     {
                         ("line", Polyline(new Vector2(600f, 300f), new Vector2(1250f, 420f)), StrokeKind.Line),
                         ("circle", Circle(new Vector2(900f, 520f), 200f, 1.04f), StrokeKind.Circle), ("triangle", Polyline(tri), StrokeKind.Polygon),
                     })
            {
                int found = 0;
                for (int seed = 1; seed <= 10; seed++)
                {
                    var full = Draw(path, seed, jitter: 0f);
                    for (int i = 0; i < 12; i++)   // the hand stands still for a moment before and after
                    {
                        full.Insert(0, full[0]);
                        full.Add(full[full.Count - 1]);
                    }
                    var rng = new System.Random(seed + 999);
                    float G() => (float)(Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble()));
                    var points = new List<Vector2>();
                    var times = new List<float>();
                    for (int i = 0; i < full.Count; i += 2)
                    {
                        points.Add(full[i] + new Vector2(G(), G()) * (0.02f * Unit));
                        times.Add(i / 60f);
                    }
                    points[2 + rng.Next(points.Count - 5)] += new Vector2(G(), G()).normalized * (50f + 90f * (float)rng.NextDouble());
                    if (StrokeShaper.Shape(StrokeShaper.Even(points, times, Unit), Unit).Kind == kind) found++;
                }
                Assert.GreaterOrEqual(found, 8, name);
            }
        }

        [Test]
        public void AWobblyLine_SettlesStraight()
        {
            Vector2 a = new Vector2(600f, 300f), b = new Vector2(1250f, 420f);
            for (int seed = 1; seed <= 6; seed++)
            {
                var s = StrokeShaper.Shape(Draw(Polyline(a, b), seed), Unit);
                Assert.AreEqual(StrokeKind.Line, s.Kind, $"seed {seed}");
                Assert.AreEqual(2, s.Points.Count);
                Assert.Less(Vector2.Distance(s.Points[0], a), 0.07f * Unit, $"seed {seed}: it starts where the hand started");
                Assert.Less(Vector2.Distance(s.Points[1], b), 0.07f * Unit, $"seed {seed}: and ends where it ended");
            }
        }

        [Test]
        public void AWobblyCircle_SettlesRound_WhicheverWayItIsDrawn()
        {
            var c = new Vector2(900f, 520f);
            foreach (float r in new[] { 110f, 220f })
            for (int seed = 1; seed <= 6; seed++)
            {
                float turns = seed % 2 == 0 ? 1.06f : -0.96f;   // a little past the start, or a little short, either way round
                var s = StrokeShaper.Shape(Draw(Circle(c, r, turns), seed), Unit);
                Assert.AreEqual(StrokeKind.Circle, s.Kind, $"r {r}, seed {seed}");
                var mid = Vector2.zero;
                for (int i = 0; i + 1 < s.Points.Count; i++) mid += s.Points[i];
                mid /= s.Points.Count - 1;
                float far = 0f, near = float.MaxValue;
                foreach (var p in s.Points)
                {
                    float d = Vector2.Distance(p, mid);
                    far = Mathf.Max(far, d);
                    near = Mathf.Min(near, d);
                }
                Assert.Less(far - near, 0.03f * r, $"r {r}, seed {seed}: perfectly round (its radius {near:0}..{far:0})");
                Assert.Less(Mathf.Abs((far + near) * 0.5f - r), 0.15f * r, $"r {r}, seed {seed}: as big as drawn");
                Assert.Less(Vector2.Distance(mid, c), 0.1f * Unit, $"r {r}, seed {seed}: where it was drawn");
                Assert.Less(Vector2.Distance(s.Points[0], s.Points[s.Points.Count - 1]), 1f, "closed");
            }
        }

        [Test]
        public void AnEgg_StaysLongerThanWide()
        {
            var c = new Vector2(900f, 520f);
            Func<float, Vector2> egg = t =>
            {
                float a = 0.3f + t * 2f * Mathf.PI;
                var u = new Vector2(Mathf.Cos(0.35f), Mathf.Sin(0.35f));
                var v = new Vector2(-u.y, u.x);
                return c + u * (Mathf.Cos(a) * 260f) + v * (Mathf.Sin(a) * 140f);
            };
            int ellipses = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var s = StrokeShaper.Shape(Draw(egg, seed), Unit);
                Assert.AreNotEqual(StrokeKind.Circle, s.Kind, $"seed {seed}: an oval isn't made a circle");
                if (s.Kind == StrokeKind.Ellipse) ellipses++;
            }
            Assert.GreaterOrEqual(ellipses, 5, "and it settles as an ellipse");
        }

        [Test]
        public void ATriangleAndASquare_GetStraightSidesAndSharpCorners()
        {
            var tri = new[] { new Vector2(900f, 260f), new Vector2(1150f, 700f), new Vector2(650f, 700f), new Vector2(900f, 260f) };
            var square = new[] { new Vector2(650f, 300f), new Vector2(1100f, 300f), new Vector2(1100f, 750f), new Vector2(650f, 750f), new Vector2(650f, 300f) };
            foreach (var shape in new[] { tri, square })
            {
                int polygons = 0;
                for (int seed = 1; seed <= 6; seed++)
                {
                    var s = StrokeShaper.Shape(Draw(Polyline(shape), seed, speed: 0.7f), Unit);
                    if (s.Kind != StrokeKind.Polygon) continue;
                    polygons++;
                    Assert.AreEqual(shape.Length - 1, s.Points.Count - 1, $"seed {seed}: as many corners as drawn");
                    for (int i = 0; i + 1 < shape.Length; i++)
                    {
                        float best = float.MaxValue;
                        foreach (var p in s.Points) best = Mathf.Min(best, Vector2.Distance(p, shape[i]));
                        Assert.Less(best, 0.12f * Unit, $"seed {seed}: corner {i} where it was drawn");
                    }
                }
                // (the simulated wobble, 12 px of slow drift, sometimes rounds a right angle off: then the square stays a
                // smooth curve with that corner rounded, never a wrong shape)
                Assert.GreaterOrEqual(polygons, shape.Length == 4 ? 5 : 3, $"a {shape.Length - 1}-sided shape settles with straight sides");
            }
        }

        [Test]
        public void AZigzag_IsStraightLinesWithCorners()
        {
            var zig = new[] { new Vector2(500f, 600f), new Vector2(700f, 300f), new Vector2(900f, 600f), new Vector2(1100f, 300f) };
            int polylines = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var s = StrokeShaper.Shape(Draw(Polyline(zig), seed, speed: 0.7f), Unit);
                if (s.Kind == StrokeKind.Polyline && s.Points.Count == zig.Length) polylines++;
            }
            Assert.GreaterOrEqual(polylines, 5);
        }

        [Test]
        public void ASmile_IsAnArc()
        {
            var c = new Vector2(900f, 400f);
            int arcs = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                // the lower half of a circle, from the left round to the right (y down: angles 160..20 degrees)
                var s = StrokeShaper.Shape(Draw(t => c + new Vector2(Mathf.Cos((160f - 140f * t) * Mathf.Deg2Rad), Mathf.Sin((160f - 140f * t) * Mathf.Deg2Rad)) * 220f, seed), Unit);
                if (s.Kind == StrokeKind.Arc) arcs++;
                Assert.AreNotEqual(StrokeKind.Circle, s.Kind);
            }
            Assert.GreaterOrEqual(arcs, 5);
        }

        [Test]
        public void ASpiralAndAWave_StayWhatTheyAre_ButSmooth()
        {
            var c = new Vector2(900f, 520f);
            Func<float, Vector2> spiral = t => c + new Vector2(Mathf.Cos(t * 4f * Mathf.PI), Mathf.Sin(t * 4f * Mathf.PI)) * (60f + 200f * t);
            Func<float, Vector2> wave = t => new Vector2(500f + 700f * t, 500f + 110f * Mathf.Sin(t * 3f * 2f * Mathf.PI));
            foreach (var (name, path) in new[] { ("spiral", spiral), ("wave", wave) })
            for (int seed = 1; seed <= 4; seed++)
            {
                var drawn = Draw(path, seed);
                var s = StrokeShaper.Shape(drawn, Unit);
                Assert.AreEqual(StrokeKind.Curve, s.Kind, $"{name}, seed {seed}: not made into a circle, line or arc");
                // it keeps its shape: every point of the true path is near the settled one
                for (int i = 0; i <= 40; i++)
                {
                    var p = path(i / 40f);
                    float best = float.MaxValue;
                    for (int k = 1; k < s.Points.Count; k++) best = Mathf.Min(best, DistanceToSegment(p, s.Points[k - 1], s.Points[k]));
                    Assert.Less(best, 0.09f * Unit, $"{name}, seed {seed}: point {i} of the shape is still there");
                }
                Assert.Less(Bumpiness(s.Points), 0.5f * Bumpiness(drawn), $"{name}, seed {seed}: smoother than drawn");
            }
        }

        [Test]
        public void AHeart_KeepsItsPointAndDip()
        {
            var c = new Vector2(900f, 480f);
            Func<float, Vector2> heart = t =>
            {
                // the classic heart curve, from the dip round the left lobe, down to the point, up the right lobe
                float a = Mathf.PI * (1f - 2f * t);
                float x = 16f * Mathf.Pow(Mathf.Sin(a), 3);
                float y = 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a);
                return c + new Vector2(x, -y) * 16f;
            };
            int kept = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var s = StrokeShaper.Shape(Draw(heart, seed, speed: 0.7f), Unit);
                Assert.AreNotEqual(StrokeKind.Circle, s.Kind, $"seed {seed}");
                Assert.AreNotEqual(StrokeKind.Ellipse, s.Kind, $"seed {seed}");
                if (s.Kind == StrokeKind.Curve && s.Corners >= 1) kept++;
            }
            Assert.GreaterOrEqual(kept, 4, "its point stays a corner");
        }

        [Test]
        public void ThePoseModelsJumps_DontBendALine()
        {
            Vector2 a = new Vector2(600f, 500f), b = new Vector2(1300f, 500f);
            int lines = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                // two jumps in one line (the box's model makes one or two a minute)
                var s = StrokeShaper.Shape(Draw(Polyline(a, b), seed, jumps: 2, speed: 0.6f), Unit);
                if (s.Kind == StrokeKind.Line) lines++;
                Assert.AreNotEqual(StrokeKind.Curve, s.Kind, $"seed {seed}: no bend where it jumped");
            }
            Assert.GreaterOrEqual(lines, 5);
        }

        [Test]
        public void AStill_Hand_IsADot_AndOddInputIsSafe()
        {
            var still = new List<Vector2>();
            for (int i = 0; i < 30; i++) still.Add(new Vector2(800f + (i % 3), 400f - (i % 2)));
            var s = StrokeShaper.Shape(still, Unit);
            Assert.AreEqual(StrokeKind.Dot, s.Kind);
            Assert.AreEqual(1, s.Points.Count);
            Assert.Less(Vector2.Distance(s.Points[0], new Vector2(801f, 399.5f)), 2f);

            foreach (var odd in new[]
                     {
                         new List<Vector2>(),
                         new List<Vector2> { new Vector2(10f, 10f) },
                         new List<Vector2> { new Vector2(10f, 10f), new Vector2(400f, 10f) },
                         new List<Vector2> { new Vector2(10f, 10f), new Vector2(400f, 10f), new Vector2(10f, 10f) },   // there and back
                         new List<Vector2> { new Vector2(10f, 10f), new Vector2(10f, 10f), new Vector2(10f, 400f), new Vector2(10f, 400f) },
                     })
            {
                var r = StrokeShaper.Shape(odd, Unit);
                foreach (var p in r.Points) Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsInfinity(p.x), "no NaN");
            }
        }

        // ---------------------------------------------------------------------------------------------- the recorder

        [Test]
        public void ARest_EndsTheStroke_AndMovingOnStartsTheNextWhereItRested()
        {
            var rec = new StrokeRecorder();
            float t = 0f;
            const float dt = 1f / 60f;
            var events = new List<(StrokeEvent e, float t)>();
            rec.Begin(new Vector2(500f, 500f), t, Unit);
            var restAt = new Vector2(900f, 500f);
            // 0.5 s along to the right, rest 0.5 s (a few px of jitter), 0.5 s down
            for (int i = 1; i <= 30; i++) Feed(new Vector2(500f + 400f * i / 30f, 500f));
            for (int i = 0; i < 30; i++) Feed(restAt + new Vector2((i % 3) - 1, (i % 2) * 2 - 1));
            float lengthBefore = -1f;
            for (int i = 1; i <= 30; i++)
            {
                if (i == 1) lengthBefore = rec.Length;
                Feed(new Vector2(900f, 500f + 300f * i / 30f));
            }

            Assert.AreEqual(2, events.Count, string.Join(", ", events));
            Assert.AreEqual(StrokeEvent.Paused, events[0].e);
            Assert.That(events[0].t, Is.InRange(0.5f + rec.PauseSeconds - 0.05f, 0.5f + rec.PauseSeconds + 0.1f), "the rest is noticed soon");
            Assert.AreEqual(StrokeEvent.Resumed, events[1].e);
            Assert.IsTrue(rec.FromRest);
            Assert.Less(Vector2.Distance(rec.Points[0], restAt), 3f, "the next stroke begins where the hand rested");
            Assert.Greater(rec.Length, 250f);

            void Feed(Vector2 p)
            {
                t += dt;
                var e = rec.Add(p, t);
                if (e == StrokeEvent.Paused)
                {
                    Assert.Less(Vector2.Distance(rec.Points[rec.Points.Count - 1], restAt), 6f, "the stroke ends at the rest");
                    Assert.Greater(rec.Points.Count, 20);
                }
                if (e != StrokeEvent.None) events.Add((e, t));
            }
        }

        [Test]
        public void UnsureMoments_AreNoRest_TheStrokeGoesOnWhereTheHandShowsUp()
        {
            // a circle's left half drawn, then 0.6 s in which the camera AI isn't sure of the hand (it passes in front of
            // the body: no new samples, or held ones, so the cursor stands still), then the right half: one stroke, not
            // two (before 2026-11-21 the still cursor was a rest after 0.3 s and the circle was cut in two)
            var rec = new StrokeRecorder();
            const float dt = 1f / 60f;
            var c = new Vector2(900f, 560f);
            Vector2 At(float k) => c + new Vector2(Mathf.Cos(k * 2f * Mathf.PI), Mathf.Sin(k * 2f * Mathf.PI)) * 200f;
            float t = 0f;
            rec.Begin(At(0f), t, Unit);
            var events = new List<StrokeEvent>();
            for (int i = 1; i <= 45; i++) events.Add(rec.Add(At(0.5f * i / 45f), t += dt));
            var held = At(0.5f);
            for (int i = 0; i < 36; i++) events.Add(rec.Add(held, t += dt, sure: false));
            for (int i = 1; i <= 45; i++) events.Add(rec.Add(At(0.5f + 0.5f * i / 45f), t += dt));
            Assert.IsFalse(events.Contains(StrokeEvent.Paused), "no rest while the camera wasn't sure");
            Assert.IsTrue(rec.Recording);
            Assert.Greater(rec.Length, 2f * Mathf.PI * 200f * 0.9f, "the whole circle is one stroke");

            // ...while a real rest (sure samples of a still hand) still ends it
            for (int i = 0; i < 30; i++) events.Add(rec.Add(At(1f), t += dt));
            Assert.IsTrue(events.Contains(StrokeEvent.Paused));
        }

        [Test]
        public void AHandThatComesIn_StopsForAMoment_AndDraws_DrawsOnlyTheShape()
        {
            // the brush goes down as the hand turns in: 0.1 s of its way (100 px), a stop too short to be a rest (0.23 s), then the shape, 30 noisy samples a second
            var shapes = new (StrokeKind Kind, Func<float, Vector2> Path)[]
            {
                (StrokeKind.Line, Polyline(new Vector2(600f, 300f), new Vector2(1250f, 420f))),
                (StrokeKind.Circle, Circle(new Vector2(900f, 520f), 220f, 1.04f)),
            };
            foreach (var (kind, path) in shapes)
            {
                int found = 0;
                for (int seed = 1; seed <= 100; seed++)
                {
                    var rng = new System.Random(seed + 500);
                    float G() => (float)(Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble()));
                    var full = Draw(path, seed, jitter: 0f);
                    var way = new Vector2(G(), G()).normalized * 100f;
                    for (int i = 0; i < 14; i++) full.Insert(0, full[0]);
                    var stop = full[0];
                    for (int i = 1; i <= 6; i++) full.Insert(0, stop + way * (i / 6f));
                    var p = new List<Vector2>();
                    var t = new List<float>();
                    for (int i = 0; i < full.Count; i += 2)
                    {
                        p.Add(full[i] + new Vector2(G(), G()) * (0.02f * Unit));
                        t.Add(i / 60f);
                    }
                    if (StrokeShaper.Shape(StrokeShaper.Even(p, t, Unit), Unit).Kind == kind) found++;
                }
                Assert.GreaterOrEqual(found, 85, $"{kind}: of 100 (with the way in left on it hardly any)");
            }
        }

        static float Length(Func<float, Vector2> path)
        {
            float sum = 0f;
            for (int i = 1; i <= 200; i++) sum += Vector2.Distance(path((i - 1) / 200f), path(i / 200f));
            return sum;
        }

        [Test]
        public void ASlowNoisyStart_KeepsItsBeginning()
        {
            // a hand drawing unhurriedly, with the pose model's noise, looks for a moment as if it stood still a little further on: what it drew before that stays
            // (2026-12-24: a circle came out open and a line short, by up to 120 px, one stroke in 60)
            float worst = 0f;
            int cut = 0;
            foreach (var path in new[] { Polyline(new Vector2(700f, 330f), new Vector2(700f, 700f)), Circle(new Vector2(1050f, 520f), 150f, 1.04f, 0f) })
                for (int seed = 1; seed <= 300; seed++)
                {
                    var rng = new System.Random(seed);
                    float G() => (float)(Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble()));
                    var p = new List<Vector2>();
                    var t = new List<float>();
                    int n = Mathf.RoundToInt(Length(path) / (0.6f * Unit) * 30f);
                    for (int i = 0; i <= n; i++)
                    {
                        p.Add(path(i / (float)n) + new Vector2(G(), G()) * (0.035f * Unit));
                        t.Add(i / 30f);
                    }
                    float lost = Vector2.Distance(StrokeShaper.Even(p, t, Unit)[0], path(0f));
                    worst = Mathf.Max(worst, lost);
                    if (lost > 0.12f * Unit) cut++;
                }
            Assert.LessOrEqual(cut, 6, $"of 600 strokes (72 before), cut at their beginning (the worst by {worst:0} px)");
        }

        [Test]
        public void ALineTurningIntoItsShape_GoesPointForPoint_ByTheShareOfTheLength()
        {
            var from = Draw(Circle(new Vector2(900f, 520f), 150f), 3);
            from.Insert(5, from[5]);   // (two points on one spot)
            var to = new List<Vector2>();
            for (int i = 0; i <= 200; i++) to.Add(Circle(new Vector2(900f, 520f), 150f)(i / 200f));
            var now = new List<Vector2>();
            foreach (var (a, b) in new[] { (from, to), (to, from), (from, new List<Vector2> { new Vector2(1f, 2f), new Vector2(300f, 40f) }), (new List<Vector2> { new Vector2(5f, 5f) }, to) })
            {
                StrokeShaper.Blend(a, b, 0.4f, 400, now);
                Assert.AreEqual(400, now.Count);
                for (int i = 0; i < now.Count; i++)
                {
                    float s = i / 399f;
                    Assert.Less(Vector2.Distance(now[i], Vector2.Lerp(StrokeShaper.At(a, s), StrokeShaper.At(b, s), 0.4f)), 0.02f, $"point {i}");
                }
            }
        }

        [Test]
        public void TheLastOfTheWayIn_IsNoStroke_AShortDashIs()
        {
            // the brush goes down as the hand turns, a tenth of a second before it stands still (as on the TV box, 30 samples a second)
            StrokeEvent Rest(StrokeRecorder r, Vector2 at, float t)
            {
                for (int i = 1; i <= 15; i++)
                    if (r.Add(at + new Vector2(i % 2 * 3f, 0f), t + i / 30f) == StrokeEvent.Paused) return StrokeEvent.Paused;
                return StrokeEvent.None;
            }
            var rec = new StrokeRecorder();
            var to = new Vector2(780f, 440f);
            rec.Begin(to + new Vector2(110f, 30f), 0f, Unit);
            for (int i = 1; i <= 3; i++) rec.Add(to + new Vector2(110f, 30f) * (1f - i / 3f), i / 30f);
            Assert.AreEqual(StrokeEvent.Paused, Rest(rec, to, 0.1f));
            Assert.IsTrue(rec.JustArrived);

            // going on from there is a stroke of its own, however soon it ends
            Assert.AreEqual(StrokeEvent.Resumed, rec.Add(to + new Vector2(60f, 0f), 0.8f));
            rec.Add(to + new Vector2(120f, 0f), 0.833f);
            Assert.AreEqual(StrokeEvent.Paused, Rest(rec, to + new Vector2(120f, 0f), 0.833f));
            Assert.IsFalse(rec.JustArrived);

            // a quick little dash after the brush went down is drawn
            rec.Begin(to, 5f, Unit);
            for (int i = 1; i <= 7; i++) rec.Add(to + new Vector2(16f * i, 0f), 5f + i / 30f);
            Assert.AreEqual(StrokeEvent.Paused, Rest(rec, to + new Vector2(112f, 0f), 5f + 7 / 30f));
            Assert.IsFalse(rec.JustArrived);
        }

        [Test]
        public void TheCamerasOwnSamples_30ASecond_ARestIsOne_AGapIsNone()
        {
            // since 2026-12-24 a stroke is made of the camera's samples (30 a second, their noise on them), not of the brush shown every frame
            var rec = new StrokeRecorder();
            var noise = new System.Random(7);
            Vector2 Noisy(Vector2 p) => p + new Vector2((float)noise.NextDouble() - 0.5f, (float)noise.NextDouble() - 0.5f) * 7f;
            float t = 0f;
            var events = new List<StrokeEvent>();
            rec.Begin(new Vector2(500f, 500f), t, Unit);
            for (int i = 1; i <= 15; i++) events.Add(rec.Add(Noisy(new Vector2(500f + 20f * i, 500f)), t += 1f / 30f));
            t += 0.5f;   // the camera lost the hand for half a second and finds it nearly where it was
            for (int i = 1; i <= 15; i++) events.Add(rec.Add(Noisy(new Vector2(805f + 20f * i, 500f)), t += 1f / 30f));
            Assert.IsFalse(events.Contains(StrokeEvent.Paused), "a hand the camera lost for a moment isn't one that rests");
            Assert.IsTrue(rec.Recording);
            float rests = -1f, from = t;
            for (int i = 0; i < 20 && rests < 0f; i++)
                if (rec.Add(Noisy(new Vector2(1105f, 500f)), t += 1f / 30f) == StrokeEvent.Paused) rests = t - from;
            Assert.That(rests, Is.InRange(0.2f, 0.45f), "...a hand that rests is one");
        }

        [Test]
        public void ASlowCorner_IsNoRest()
        {
            var rec = new StrokeRecorder();
            float t = 0f;
            rec.Begin(new Vector2(500f, 500f), t, Unit);
            // into a corner and out of it at 0.25 torso lengths a second (a careful child)
            var path = Polyline(new Vector2(500f, 500f), new Vector2(700f, 500f), new Vector2(700f, 700f));
            int frames = (int)(400f / (0.25f * Unit) * 60f);
            for (int i = 1; i <= frames; i++)
            {
                t += 1f / 60f;
                Assert.AreEqual(StrokeEvent.None, rec.Add(path(i / (float)frames), t), $"frame {i}");
            }
        }

        [Test]
        public void TheLiveLine_HasItsTipAtTheHand_AndHealsBehindIt()
        {
            var rec = new StrokeRecorder();
            var drawn = Draw(Polyline(new Vector2(500f, 500f), new Vector2(1300f, 500f)), 3, drift: 0.02f);
            float t = 0f;
            rec.Begin(drawn[0], t, Unit);
            for (int i = 1; i < drawn.Count; i++)
            {
                t += 1f / 60f;
                rec.Add(drawn[i], t);
            }
            var live = new List<Vector2>();
            rec.Live(t, live);
            Assert.Less(Vector2.Distance(live[live.Count - 1], drawn[drawn.Count - 1]), 0.5f, "the tip is where the hand is");
            // the old part of the line (more than 0.3 s behind the tip) is calmer than the cursor was
            float liveDev = 0f, drawnDev = 0f;
            int nl = 0, nd = 0;
            foreach (var p in live)
                if (p.x < 1100f) { liveDev += Mathf.Abs(p.y - 500f); nl++; }
            foreach (var p in drawn)
                if (p.x < 1100f) { drawnDev += Mathf.Abs(p.y - 500f); nd++; }
            Assert.Less(liveDev / nl, drawnDev / nd, "calmer behind the tip");
            Assert.Less(Bumpiness(live.GetRange(0, live.Count / 2)), 0.5f * Bumpiness(drawn.GetRange(0, drawn.Count / 2)));
        }

        [Test]
        public void TrimFrom_TakesBackTheArmDropping()
        {
            var rec = new StrokeRecorder();
            float t = 0f;
            rec.Begin(new Vector2(500f, 500f), t, Unit);
            for (int i = 1; i <= 30; i++)
            {
                t += 1f / 60f;
                rec.Add(new Vector2(500f + 10f * i, 500f), t);
            }
            float dropAt = t;
            for (int i = 1; i <= 10; i++)
            {
                t += 1f / 60f;
                rec.Add(new Vector2(800f, 500f + 40f * i), t);
            }
            rec.TrimFrom(dropAt + 0.001f);
            Assert.Less(Vector2.Distance(rec.Points[rec.Points.Count - 1], new Vector2(800f, 500f)), 1f);
            Assert.That(rec.Length, Is.EqualTo(300f).Within(1f));
            var live = new List<Vector2>();
            rec.Live(t, live);
            foreach (var p in live) Assert.Less(p.y, 510f, "the drop is gone from the line shown too");
        }
    }
}
