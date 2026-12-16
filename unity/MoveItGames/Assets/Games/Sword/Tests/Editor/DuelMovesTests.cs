using System;
using System.Collections.Generic;
using System.Linq;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;
using Random = System.Random;

namespace MoveIt.Games.Sword.Tests
{
    /// <summary>
    /// <see cref="DuelMoves"/> on simulated sword fighters: a 3D body (two-bone arms with fixed bone lengths) seen by a camera
    /// on the TV at 2.5 m, camera-like noise, 30 samples a second, and the box's glitches (a wrist pulled onto its elbow or
    /// flipped away for a frame or two), like Superboks!'s moves tests.
    /// </summary>
    public sealed class DuelMovesTests
    {
        // ---------------------------------------------------------------- the tests

        [Test]
        public void Slashes_EitherWay_AreSlashes_FromTheirSide()
        {
            foreach (var (name, motion, from) in new (string, Func<float, Body>, int)[]
                     {
                         ("forehand", Cut(1f, true, new Vector3(0.35f, 0.05f, -0.2f), new Vector3(-0.45f, -0.05f, -0.32f)), 1),
                         ("backhand", Cut(1f, true, new Vector3(-0.4f, 0.05f, -0.25f), new Vector3(0.4f, 0f, -0.25f)), -1),
                     })
                for (int seed = 0; seed < 6; seed++)
                {
                    var r = Watch(motion, 2.2f, new Random(seed + 3));
                    var during = r.Cuts.Where(c => c.Time > 0.95 && c.Time < 1.4).ToList();
                    Assert.AreEqual(1, r.Cuts.Count, $"{name} (seed {seed}): {r}");
                    Assert.AreEqual(1, during.Count, $"{name} (seed {seed}): {r}");
                    Assert.AreEqual(Sword.Cut.Slash, during[0].Cut, $"{name} (seed {seed}): {r}");
                    Assert.AreEqual(from, during[0].From, $"{name}: from its side");
                }
        }

        [Test]
        public void AChop_IsAChop_BothHandsDownTogether_IsATwoHandedChop_RaisingTheSwordIsNoCut()
        {
            for (int seed = 0; seed < 6; seed++)
            {
                var chop = Watch(Cut(1f, true, new Vector3(0.05f, 0.4f, -0.1f), new Vector3(0f, -0.4f, -0.35f)), 2.2f, new Random(seed + 10));
                Assert.AreEqual(1, chop.Cuts.Count, $"a chop (seed {seed}): {chop}");
                Assert.AreEqual(Sword.Cut.Chop, chop.Cuts[0].Cut, $"a chop (seed {seed}): {chop}");
                var cleave = Watch(BothDown(1f), 2.2f, new Random(seed + 20));
                Assert.AreEqual(1, cleave.Cuts.Count, $"two hands (seed {seed}): {cleave}");
                Assert.AreEqual(Sword.Cut.Cleave, cleave.Cuts[0].Cut, $"two hands (seed {seed}): {cleave}");
                var raise = Watch(Raise(1f), 2.2f, new Random(seed + 30));
                Assert.AreEqual(0, raise.Cuts.Count, $"raising the sword quickly (seed {seed}): {raise}");
                Assert.Greater(raise.Moves.Raises, 0, "seen as a raise");
            }
        }

        [Test]
        public void TheShieldHand_NeverCuts()
        {
            for (int seed = 0; seed < 6; seed++)
            {
                var r = Watch(Cut(1f, false, new Vector3(0.35f, 0.05f, -0.2f), new Vector3(-0.45f, -0.05f, -0.32f)), 2.2f, new Random(seed + 40));
                Assert.AreEqual(0, r.Cuts.Count, $"the shield hand swinging across (seed {seed}): {r}");
            }
            // a left-handed player (the arms swapped): the left hand cuts, its forehand from the screen's left
            var left = Watch(Cut(1f, true, new Vector3(0.35f, 0.05f, -0.2f), new Vector3(-0.45f, -0.05f, -0.32f)), 2.2f, new Random(50), rightHanded: false);
            Assert.AreEqual(1, left.Cuts.Count, $"left-handed: {left}");
            Assert.AreEqual(-1, left.Cuts[0].From, "a left hand's forehand comes from the screen's left");
        }

        [Test]
        public void TheShield_OverTheHeadIsFlat_InFrontIsUpright_DownIsNone()
        {
            var high = Watch(t => Shield(Ready(), new Vector3(-0.08f, 0.42f, -0.15f), Ease(t, 1f, 0.3f)), 2.5f, new Random(1));
            Assert.Greater(high.Share(1.5f, 2.5f, p => p.Shield == Guard.High), 0.95, "over the head: flat");
            Assert.AreEqual(0.0, high.Share(0.2f, 0.9f, p => p.Shield != Guard.Open), "down before");
            var front = Watch(t => Shield(Ready(), new Vector3(-0.15f, 0.08f, -0.32f), Ease(t, 1f, 0.3f)), 2.5f, new Random(2));
            Assert.Greater(front.Share(1.5f, 2.5f, p => p.Shield == Guard.Front), 0.95, "in front: upright");
            Assert.AreEqual(0, high.Cuts.Count + front.Cuts.Count, "raising the shield is no cut");
            var down = Watch(t => Ready(), 2f, new Random(3));
            Assert.AreEqual(0.0, down.Share(0.3f, 2f, p => p.Shield != Guard.Open), "hanging at the side: no shield");
        }

        [Test]
        public void LeaningDuckingJumping_AreSeen()
        {
            foreach (int side in new[] { -1, 1 })
            {
                var r = Watch(t => Lean(Ready(), side * 18f * Ease(t, 1f, 0.25f) * (1f - Ease(t, 2.2f, 0.3f))), 3.5f, new Random(5 + side));
                Assert.Greater(r.Share(1.4f, 2.1f, p => p.Lean == side), 0.95, $"leaning {side}");
                Assert.Greater(r.Mean(1.4f, 2.1f, p => p.HeadX) * side, 0.1f, "the head aside (m)");
                Assert.AreEqual(0, r.Cuts.Count, "leaning is no cut");
            }
            var d = Watch(t => Duck(Ready(), 0.32f * Ease(t, 1f, 0.3f) * (1f - Ease(t, 2.2f, 0.3f))), 3.5f, new Random(9));
            Assert.Greater(d.Share(1.5f, 2.1f, p => p.Duck), 0.95, "ducking");
            Assert.Greater(d.Mean(1.5f, 2.1f, p => p.HeadDrop), 0.1f);
            Assert.AreEqual(0, d.Cuts.Count, "ducking is no cut");
            // a jump: a knee dip, the take-off, ~0.4 s up, the landing
            var j = Watch(t => Jump(Ready(), t, 1.2f), 3f, new Random(11));
            Assert.Greater(j.Share(1.45f, 1.6f, p => p.Jump), 0.6, "in the air");
            Assert.Greater(j.Max(1.3f, 1.8f, p => p.Lift), 0.06f, "the head up (m): over a sweep");
            Assert.AreEqual(0.0, j.Share(0.2f, 1f, p => p.Jump), "not before");
            Assert.Less(j.Share(2.4f, 3f, p => p.Jump), 0.05, "not after");
            Assert.AreEqual(0, j.Cuts.Count, "jumping is no cut: " + j);
        }

        [Test]
        public void BothArmsUp_IsTheSuper_NotACut()
        {
            var r = Watch(t => ArmsUp(Ready(), Ease(t, 1f, 0.35f) * (1f - Ease(t, 2.5f, 0.4f))), 3.5f, new Random(3));
            Assert.Greater(r.Share(1.6f, 2.4f, p => p.ArmsUp), 0.9);
            Assert.AreEqual(0.0, r.Share(0.2f, 0.9f, p => p.ArmsUp));
            Assert.AreEqual(0, r.Cuts.Count, "raising both arms: " + r);
        }

        /// <summary>The box's pose model pulls a wrist onto its elbow or flips it for a frame or two: at two a second, a
        /// still fighter makes at most one phantom cut in twenty glitches.</summary>
        [Test]
        public void TheModelsGlitches_CutNothing()
        {
            int cuts = 0;
            for (int seed = 0; seed < 10; seed++)
                cuts += Watch(t => Ready(), 10f, new Random(seed + 60), glitchesPerSecond: 2f).Cuts.Count;
            Assert.LessOrEqual(cuts, 10, "glitches of a still fighter read as cuts (100 s, 200 glitches)");
        }

        /// <summary>
        /// Speed Slice's arrows (2026-12-08): every way is read close to the way it was cut, the diagonals too, by a
        /// right-hander with loose arcs (each end of the cut 8 cm off either way, a bow of up to 8 cm, 0.18-0.3 s) and the
        /// box's glitches. Prints the angles; each way must land within its difficulty's tolerance 9 times in 10.
        /// </summary>
        [Test]
        public void SpeedSlicesWays_AreReadWithinTheirTolerance()
        {
            var ways = new (SliceWay way, Vector3 from, Vector3 to)[]
            {
                (SliceWay.Left, new Vector3(0.35f, 0.08f, -0.2f), new Vector3(-0.45f, -0.05f, -0.32f)),
                (SliceWay.Right, new Vector3(-0.4f, 0.08f, -0.25f), new Vector3(0.4f, -0.02f, -0.25f)),
                (SliceWay.Down, new Vector3(0.05f, 0.4f, -0.1f), new Vector3(0f, -0.4f, -0.35f)),
                (SliceWay.DownLeft, new Vector3(0.35f, 0.4f, -0.1f), new Vector3(-0.35f, -0.35f, -0.35f)),
                (SliceWay.DownRight, new Vector3(-0.3f, 0.4f, -0.1f), new Vector3(0.38f, -0.35f, -0.35f)),
            };
            var log = new System.Text.StringBuilder("Speed Slice's ways as read (30 cuts each, glitches 0.5/s): mean / 90th percentile / worst error (deg), read\n");
            var medium = SliceLevel.For(SwordDifficulty.Medium, 0);
            var easy = SliceLevel.For(SwordDifficulty.Easy, 0);
            foreach (var (way, from, to) in ways)
            {
                var errors = new List<float>();
                int none = 0, inTolerance = 0;
                for (int seed = 0; seed < 30; seed++)
                {
                    var rng = new Random(seed * 7 + (int)way * 101);
                    Vector3 J() => new Vector3((float)(rng.NextDouble() - 0.5) * 0.16f, (float)(rng.NextDouble() - 0.5) * 0.16f, (float)(rng.NextDouble() - 0.5) * 0.08f);
                    var f = from + J();
                    var t = to + J();
                    var along = (t - f).normalized;
                    var bow = Vector3.Cross(along, Vector3.forward).normalized * (float)(rng.NextDouble() - 0.5) * 0.16f;
                    float length = 0.18f + 0.12f * (float)rng.NextDouble();
                    var r = Watch(Arc(1f, f, t, bow, length), 2.2f, rng, glitchesPerSecond: 0.5f);
                    var cut = r.Cuts.Where(c => c.Time > 0.9 && c.Time < 1.5).ToList();
                    if (cut.Count == 0) { none++; continue; }
                    float error = Vector2.Angle(cut[0].Direction, SliceLevel.DirectionOf(way));
                    errors.Add(error);
                    var level = way is SliceWay.DownLeft or SliceWay.DownRight ? medium : easy;
                    if (level.Matches(way, cut[0].Direction)) inTolerance++;
                }
                errors.Sort();
                float p90 = errors.Count == 0 ? 180f : errors[Math.Min(errors.Count - 1, (int)(errors.Count * 0.9f))];
                log.Append($"  {way,-9} {(errors.Count == 0 ? 0f : errors.Average()):0.0} / {p90:0.0} / {(errors.Count == 0 ? 0f : errors.Max()):0.0}, {30 - none}/30 read, " +
                           $"{inTolerance}/30 within {(way is SliceWay.DownLeft or SliceWay.DownRight ? medium.Tolerance : easy.Tolerance):0} deg\n");
                Assert.GreaterOrEqual(30 - none, 28, $"{way}: read as a cut");
                Assert.GreaterOrEqual(inTolerance, 27, $"{way}: within its tolerance");
                // Medium's and Hard's tighter tolerance for the straight ways too
                if (way is SliceWay.Left or SliceWay.Right or SliceWay.Down)
                    Assert.GreaterOrEqual(errors.Count(e => e <= medium.Tolerance), 26, $"{way}: within Medium's {medium.Tolerance} deg");
            }
            Debug.Log(log.ToString());
        }

        /// <summary>A cut along a bow: slowly from ready to <paramref name="from"/>, then quickly through the bow to
        /// <paramref name="to"/> in <paramref name="length"/> s from <paramref name="start"/>, then slowly back.</summary>
        static Func<float, Body> Arc(float start, Vector3 from, Vector3 to, Vector3 bow, float length) => t =>
        {
            var b = Ready();
            var rest = b.RightWrist;
            Vector3 w;
            if (t < start) w = Vector3.Lerp(rest, from, Ease(t, start - 0.95f, 0.9f));
            else
            {
                float u = Ease(t, start, length);
                var along = Vector3.Lerp(from, to, u) + bow * (4f * u * (1f - u));
                w = Vector3.Lerp(along, rest, Ease(t, start + length + 0.2f, 0.6f));
            }
            b.RightWrist = w;
            return b;
        };

        // ---------------------------------------------------------------- the simulated fighter

        const float CameraHeight = 0.95f, Distance = 2.5f, FovY = 50f, Aspect = 16f / 9f;
        const float UpperArm = 0.30f, Forearm = 0.28f, TorsoLength = 0.47f;

        /// <summary>A body at one moment (metres, mirrored: x = the screen's right = the player's right, y up, z negative =
        /// toward the camera): its offset, the upper body's tilt, each wrist relative to its shoulder (x outward).</summary>
        struct Body
        {
            public Vector3 Offset;
            public float Tilt;
            public Vector3 LeftWrist, RightWrist;
        }

        static readonly Vector3 HipL = new Vector3(-0.11f, 0.95f, 0f), HipR = new Vector3(0.11f, 0.95f, 0f);

        /// <summary>Ready: the sword hand in front a little low, the shield hand at the side.</summary>
        static Body Ready() => new Body { RightWrist = new Vector3(0.08f, -0.15f, -0.25f), LeftWrist = new Vector3(0.05f, -0.52f, -0.05f) };

        static float MinJerk(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * u * (10f + u * (-15f + 6f * u));
        }

        static float Ease(float t, float start, float length) => MinJerk((t - start) / length);

        /// <summary>A cut: the hand goes slowly (0.9 s) from ready to <paramref name="from"/>, then quickly to
        /// <paramref name="to"/> from <paramref name="start"/> in 0.22 s, then slowly back.</summary>
        static Func<float, Body> Cut(float start, bool right, Vector3 from, Vector3 to) => t =>
        {
            var b = Ready();
            var rest = right ? b.RightWrist : b.LeftWrist;
            Vector3 w;
            if (t < start) w = Vector3.Lerp(rest, from, Ease(t, start - 0.95f, 0.9f));
            else w = Vector3.Lerp(Vector3.Lerp(from, to, Ease(t, start, 0.22f)), rest, Ease(t, start + 0.4f, 0.6f));
            if (right) b.RightWrist = w;
            else b.LeftWrist = w;
            return b;
        };

        /// <summary>Both hands together over the head (slowly), then down together quickly: the two-handed chop.</summary>
        static Func<float, Body> BothDown(float start) => t =>
        {
            var b = Ready();
            var up = new Vector3(-0.12f, 0.42f, -0.1f);
            var down = new Vector3(-0.15f, -0.35f, -0.35f);
            Vector3 W(Vector3 rest) => t < start ? Vector3.Lerp(rest, up, Ease(t, start - 0.95f, 0.9f))
                                                 : Vector3.Lerp(Vector3.Lerp(up, down, Ease(t, start, 0.22f)), rest, Ease(t, start + 0.45f, 0.6f));
            b.RightWrist = W(b.RightWrist);
            b.LeftWrist = W(b.LeftWrist);
            return b;
        };

        /// <summary>The sword raised quickly over the head (getting a chop ready), held there.</summary>
        static Func<float, Body> Raise(float start) => t =>
        {
            var b = Ready();
            b.RightWrist = Vector3.Lerp(b.RightWrist, new Vector3(0.05f, 0.45f, -0.1f), Ease(t, start, 0.25f));
            return b;
        };

        static Body Shield(Body b, Vector3 at, float amount)
        {
            b.LeftWrist = Vector3.Lerp(b.LeftWrist, at, amount);
            return b;
        }

        static Body Lean(Body b, float degrees)
        {
            b.Tilt = degrees;
            return b;
        }

        static Body Duck(Body b, float metres)
        {
            b.Offset.y -= metres;
            return b;
        }

        /// <summary>A jump taking off at <paramref name="start"/>: a 0.2 s knee dip of 8 cm before, 0.42 s in the air (up to
        /// 18 cm), a dip on landing.</summary>
        static Body Jump(Body b, float t, float start)
        {
            float y;
            if (t < start) y = -0.08f * Mathf.Sin(Mathf.Clamp01((t - (start - 0.25f)) / 0.25f) * Mathf.PI * 0.5f);
            else if (t < start + 0.42f)
            {
                float u = (t - start) / 0.42f;
                y = -0.08f + (0.26f) * Mathf.Sin(u * Mathf.PI) + 0.08f * Mathf.Clamp01(u * 4f);
            }
            else y = -0.06f * Mathf.Max(0f, 1f - (t - start - 0.42f) / 0.3f);
            b.Offset.y += y;
            return b;
        }

        static Body ArmsUp(Body b, float amount)
        {
            var up = new Vector3(0.06f, 0.56f, -0.02f);
            b.LeftWrist = Vector3.Lerp(b.LeftWrist, up, amount);
            b.RightWrist = Vector3.Lerp(b.RightWrist, up, amount);
            return b;
        }

        sealed class Seen
        {
            public readonly List<SwordCut> Cuts = new List<SwordCut>();
            public DuelMoves Moves;
            public readonly List<(double t, DuelPose pose)> Poses = new List<(double, DuelPose)>();

            public double Share(float from, float to, Func<DuelPose, bool> f)
            {
                var span = Poses.Where(p => p.t >= from && p.t <= to).ToList();
                return span.Count == 0 ? 0 : span.Count(p => f(p.pose)) / (double)span.Count;
            }

            public float Mean(float from, float to, Func<DuelPose, float> of)
            {
                var span = Poses.Where(p => p.t >= from && p.t <= to).ToList();
                return span.Count == 0 ? 0f : span.Average(p => of(p.pose));
            }

            public float Max(float from, float to, Func<DuelPose, float> of)
            {
                var span = Poses.Where(p => p.t >= from && p.t <= to).ToList();
                return span.Count == 0 ? 0f : span.Max(p => of(p.pose));
            }

            public override string ToString() =>
                string.Join(", ", Cuts.Select(c => $"{c.Cut} from {c.From} at {c.Time:0.00} ({c.Direction.x:0.0},{c.Direction.y:0.0}) {c.Speed:0.0}"))
                + $" [raises {Moves.Raises}, ignored {Moves.Swings.Ignored}]";
        }

        /// <summary>Watches a body move for <paramref name="seconds"/> through the camera and <see cref="DuelMoves"/>.</summary>
        static Seen Watch(Func<float, Body> motion, float seconds, Random rng, float glitchesPerSecond = 0f, bool rightHanded = true)
        {
            var moves = new DuelMoves { RightHanded = rightHanded };
            var seen = new Seen { Moves = moves };
            var raw = new Vector3[Skeleton.JointCount];
            var vis = new float[Skeleton.JointCount];
            float tan = Mathf.Tan(FovY * 0.5f * Mathf.Deg2Rad);
            int glitchLeft = 0;
            bool glitchRight = false, glitchFlip = false;
            Vector3 flip = Vector3.zero;
            for (int frame = 0; ; frame++)
            {
                double t = frame / 30.0 + (rng.NextDouble() - 0.5) * 0.008;
                if (t > seconds) break;
                var b = motion((float)t);
                if (!rightHanded)
                {
                    // a left-handed fighter: the arms swap
                    (b.LeftWrist, b.RightWrist) = (b.RightWrist, b.LeftWrist);
                }
                var joints = Joints(b);
                if (glitchLeft <= 0 && glitchesPerSecond > 0f && rng.NextDouble() < glitchesPerSecond / 30.0)
                {
                    glitchLeft = 1 + rng.Next(2);
                    glitchRight = rng.NextDouble() < 0.5;
                    glitchFlip = rng.NextDouble() < 0.4;
                    flip = new Vector3((float)(rng.NextDouble() - 0.5) * 0.8f, (float)(rng.NextDouble() - 0.5) * 0.8f, 0f);
                }
                if (glitchLeft > 0)
                {
                    glitchLeft--;
                    var w = glitchRight ? Joint.RightWrist : Joint.LeftWrist;
                    var e = glitchRight ? Joint.RightElbow : Joint.LeftElbow;
                    joints[(int)w] = glitchFlip ? joints[(int)w] + flip : Vector3.Lerp(joints[(int)w], joints[(int)e], 0.85f);
                }
                for (int i = 0; i < Skeleton.JointCount; i++)
                {
                    var p = joints[i];
                    float depth = Distance + p.z;
                    raw[i] = new Vector3(Aspect * 0.5f + p.x / (2f * depth * tan) + Gauss(rng, 0.003f),
                                         0.5f + (p.y - CameraHeight) / (2f * depth * tan) + Gauss(rng, 0.003f), 0f);
                    vis[i] = 0.95f;
                }
                var cuts = new List<SwordCut>();
                moves.Update(t, raw, vis, cuts);
                seen.Cuts.AddRange(cuts);
                if (!double.IsNegativeInfinity(moves.Settled)) seen.Poses.Add((moves.Settled, moves.Pose));
            }
            return seen;
        }

        /// <summary>All joints (metres) of a body: the upper body leaned round the hips, the elbows by two-bone IK.</summary>
        static Vector3[] Joints(Body b)
        {
            var j = new Vector3[Skeleton.JointCount];
            var hipMid = (HipL + HipR) * 0.5f + b.Offset;
            j[(int)Joint.LeftHip] = HipL + b.Offset;
            j[(int)Joint.RightHip] = HipR + b.Offset;
            float a = b.Tilt * Mathf.Deg2Rad;
            Vector3 Up(Vector3 rel) => hipMid + new Vector3(rel.x * Mathf.Cos(a) + rel.y * Mathf.Sin(a), -rel.x * Mathf.Sin(a) + rel.y * Mathf.Cos(a), rel.z);
            var sl = Up(new Vector3(-0.18f, TorsoLength, 0f));
            var sr = Up(new Vector3(0.18f, TorsoLength, 0f));
            j[(int)Joint.LeftShoulder] = sl;
            j[(int)Joint.RightShoulder] = sr;
            j[(int)Joint.Nose] = Up(new Vector3(0f, TorsoLength + 0.2f, -0.08f));
            j[(int)Joint.LeftEye] = j[(int)Joint.RightEye] = j[(int)Joint.Nose];
            j[(int)Joint.LeftEar] = j[(int)Joint.RightEar] = j[(int)Joint.Nose];
            foreach (var (side, s, rel) in new[] { (-1f, sl, b.LeftWrist), (1f, sr, b.RightWrist) })
            {
                var r = rel;
                r.x *= side;
                var wrist = s + r;
                var elbow = Elbow(s, wrist, UpperArm, Forearm, new Vector3(0.45f * side, -1f, 0.35f));
                j[(int)(side < 0 ? Joint.LeftWrist : Joint.RightWrist)] = wrist;
                j[(int)(side < 0 ? Joint.LeftElbow : Joint.RightElbow)] = elbow;
            }
            for (int i = (int)Joint.LeftKnee; i <= (int)Joint.RightAnkle; i++) j[i] = hipMid + new Vector3(0f, -0.5f, 0f);
            return j;
        }

        static Vector3 Elbow(Vector3 s, Vector3 w, float a, float b, Vector3 pole)
        {
            var d = w - s;
            float len = Mathf.Clamp(d.magnitude, 1e-4f, (a + b) * 0.998f);
            var u = d.normalized;
            float x = (a * a - b * b + len * len) / (2f * len);
            float h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            var p = (pole - u * Vector3.Dot(pole, u)).normalized;
            return s + u * x + p * h;
        }

        static float Gauss(Random rng, float sigma)
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2)) * sigma;
        }
    }
}
