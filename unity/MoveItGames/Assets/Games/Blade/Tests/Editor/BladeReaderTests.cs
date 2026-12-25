using System.Collections.Generic;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>The camera's reading of a simulated person (30 samples a second, a little noise): both hands up and apart are a
    /// guard whose line is the blade, turned with the hands at once; a hand (or both together) swung fast and far is a cut going
    /// its way, also breaking out of a guard; the sword is the arm; raising the sword slowly, spreading the hands into a guard
    /// and the pose model's one-sample jumps are nothing.</summary>
    public class BladeReaderTests
    {
        const float Torso = 0.235f, Cx = 0.5f, ShoulderY = 0.7f, Fps = 30f;

        sealed class Person
        {
            public readonly BladeReader Reader = new BladeReader();
            public Vector2 Left = new Vector2(-0.4f, -1.05f), Right = new Vector2(0.4f, -1.05f);  // torso lengths about the shoulders: hanging
            public double Time = 50;
            public readonly List<SeenCut> Seen = new List<SeenCut>();
            public float Noise = 0.008f;
            public bool GlitchRight;
            readonly Vector3[] _raw = new Vector3[Skeleton.JointCount];
            readonly float[] _visibility = new float[Skeleton.JointCount];
            readonly System.Random _random = new System.Random(9);

            float N() => (float)(_random.NextDouble() * 2 - 1) * Noise;

            public void Sample()
            {
                for (int i = 0; i < _visibility.Length; i++) _visibility[i] = 0.95f;
                var s = new Vector3(Cx, ShoulderY, 0f);
                void Set(Joint j, float x, float y) => _raw[(int)j] = s + new Vector3(x + N(), y + N(), 0f) * Torso;
                Set(Joint.LeftShoulder, -0.3f, 0f);
                Set(Joint.RightShoulder, 0.3f, 0f);
                Set(Joint.LeftHip, -0.2f, -1f);
                Set(Joint.RightHip, 0.2f, -1f);
                Set(Joint.LeftWrist, Left.x, Left.y);
                var r = GlitchRight ? new Vector2(Right.x - 1.2f, Right.y - 0.9f) : Right;
                Set(Joint.RightWrist, r.x, r.y);
                Time += 1 / Fps;
                Reader.Read(Time, _raw, _raw, _visibility);
                Seen.AddRange(Reader.Cuts);
            }

            /// <summary>The sword as the game draws it, a frame at a time for a little while (its smoothing settles).</summary>
            public SwordPose Pose()
            {
                var pose = default(SwordPose);
                for (int i = 0; i < 30; i++) pose = Reader.PoseAt(Time, 1f / 60f);
                return pose;
            }

            public void Hold(float seconds)
            {
                for (int i = 0; i < Mathf.RoundToInt(seconds * Fps); i++) Sample();
            }

            public void Move(Vector2 left, Vector2 right, float seconds)
            {
                Vector2 l = Left, r = Right;
                int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
                for (int i = 1; i <= n; i++)
                {
                    float u = i / (float)n, e = u * u * (3f - 2f * u);
                    Left = Vector2.Lerp(l, left, e);
                    Right = Vector2.Lerp(r, right, e);
                    Sample();
                }
            }
        }

        [Test]
        public void BothHandsUpAndApart_HeldStill_IsAGuard_TheLineBetweenThemIsTheBlade()
        {
            var cases = new[]
            {
                (l: new Vector2(-0.5f, 0.6f), r: new Vector2(0.5f, 0.6f), angle: 0f),     // level over the head: stops chops
                (l: new Vector2(0.35f, -0.6f), r: new Vector2(0.35f, 0.4f), angle: 90f),  // upright at the right: stops slashes
                (l: new Vector2(-0.4f, -0.5f), r: new Vector2(0.4f, 0.3f), angle: 45f),
                (l: new Vector2(-0.4f, 0.3f), r: new Vector2(0.4f, -0.5f), angle: 135f),
            };
            foreach (var c in cases)
            {
                var p = new Person();
                p.Hold(0.3f);
                Assert.IsFalse(p.Reader.Guard, "hands hanging: no guard");
                p.Move(c.l, c.r, 0.45f);
                p.Hold(0.3f);
                Assert.IsTrue(p.Reader.Guard, $"guard {c.angle}");
                Assert.AreEqual(0f, BladeRules.Crossing(p.Reader.GuardAngle, c.angle), 8f, $"guard {c.angle}: read {p.Reader.GuardAngle:0}");
                Assert.AreEqual(0, p.Seen.Count, "raising the guard is no cut");
                p.Move(new Vector2(-0.4f, -1.05f), new Vector2(0.4f, -1.05f), 0.4f);
                p.Hold(0.2f);
                Assert.IsFalse(p.Reader.Guard, "hands down: the guard goes");
            }
        }

        [Test]
        public void TheGuard_TurnsWithTheHands_AtOnce_NothingHasToBeHeldStill()
        {
            var p = new Person();
            p.Hold(0.2f);
            p.Move(new Vector2(-0.5f, 0.4f), new Vector2(0.5f, 0.4f), 0.35f);  // level over the head
            p.Hold(0.1f);
            Assert.IsTrue(p.Reader.Guard);
            Assert.AreEqual(0f, BladeRules.Crossing(p.Reader.GuardAngle, 0f), 10f);
            // turned upright quickly, across a slash that's coming: both hands move fast, the guard goes with them
            Vector2 l = p.Left, r = p.Right;
            var toL = new Vector2(0.2f, -0.55f);
            var toR = new Vector2(0.2f, 0.75f);
            int n = Mathf.RoundToInt(0.2f * Fps);
            for (int i = 1; i <= n; i++)
            {
                p.Left = Vector2.Lerp(l, toL, i / (float)n);
                p.Right = Vector2.Lerp(r, toR, i / (float)n);
                p.Sample();
                Assert.IsTrue(p.Reader.Guard, $"still a guard {i}/{n}");
            }
            p.Hold(0.1f);
            Assert.AreEqual(0f, BladeRules.Crossing(p.Reader.GuardAngle, 90f), 10f, $"read {p.Reader.GuardAngle:0}");
            Assert.AreEqual(0, p.Seen.Count, "turning the guard is no cut");
        }

        [Test]
        public void OneHand_BreakingOutOfTheGuard_IsACut()
        {
            var p = new Person();
            p.Move(new Vector2(-0.5f, 0.4f), new Vector2(0.5f, 0.4f), 0.4f);
            p.Hold(0.2f);
            Assert.IsTrue(p.Reader.Guard);
            // the other hand stays where it was; the sword hand chops down across
            p.Move(p.Left, new Vector2(-0.1f, -0.7f), 0.22f);
            Assert.AreEqual(1, p.Seen.Count);
            Assert.AreEqual(1, p.Seen[0].Hand);
            Assert.Less(p.Seen[0].Cut.Way.y, -0.6f);
            Assert.IsFalse(p.Reader.Guard, "the guard is let go for the cut");
        }

        [Test]
        public void TheSword_IsTheArm()
        {
            var p = new Person();
            p.Hold(0.2f);
            // the right hand up alone: the sword upright
            p.Move(p.Left, new Vector2(0.3f, 0.9f), 0.6f);
            p.Hold(0.3f);
            Assert.AreEqual(1, p.Reader.SwordHand);
            Assert.AreEqual(0f, BladeRules.Crossing(p.Reader.SwordAngle, 90f), 15f, $"upright: {p.Reader.SwordAngle:0}");
            var pose = p.Pose();
            Assert.Greater(pose.Blade.y, 0.6f);
            Assert.IsFalse(pose.Guard);
            // out to the side: level
            p.Move(p.Left, new Vector2(1.3f, 0.05f), 0.8f);
            p.Hold(0.3f);
            Assert.AreEqual(0f, BladeRules.Crossing(p.Reader.SwordAngle, 0f), 25f, $"level: {p.Reader.SwordAngle:0}");
            Assert.Greater(p.Pose().Blade.x, 0.6f);
            // the hand in front of the shoulder, the arm short in the picture: it points at the other
            p.Move(p.Left, new Vector2(0.35f, -0.2f), 0.8f);
            p.Hold(0.3f);
            Assert.Less(p.Reader.SwordShown, 0.4f);
            Assert.Greater(p.Pose().Blade.z, 0.85f);
            // the left hand raised alone: the sword changes hands
            p.Move(new Vector2(-1.1f, 0.1f), new Vector2(0.4f, -1.05f), 0.8f);
            p.Hold(0.3f);
            Assert.AreEqual(-1, p.Reader.SwordHand);
            Assert.Less(p.Pose().Blade.x, -0.5f);
            Assert.IsFalse(p.Reader.Guard, "one hand up, the other hanging: no guard");
        }

        [Test]
        public void AHandSwungFastAndFar_IsACut_GoingItsWay()
        {
            var cases = new[]
            {
                (from: new Vector2(1f, 0f), to: new Vector2(-0.6f, -0.2f), way: 180f, name: "slash to the left"),
                (from: new Vector2(-0.4f, 0.1f), to: new Vector2(1.1f, -0.2f), way: 0f, name: "slash to the right"),
                (from: new Vector2(0.3f, 0.8f), to: new Vector2(0.1f, -0.8f), way: -90f, name: "chop"),
                (from: new Vector2(0.9f, 0.7f), to: new Vector2(-0.5f, -0.7f), way: -135f, name: "diagonal down to the left"),
            };
            foreach (var c in cases)
            {
                var p = new Person();
                p.Hold(0.2f);
                p.Move(p.Left, c.from, 0.6f);  // the sword drawn back, at a person's pace
                p.Hold(0.15f);
                Assert.AreEqual(0, p.Seen.Count, $"{c.name}: drawing back is no cut");
                p.Move(p.Left, c.to, 0.25f);
                Assert.AreEqual(1, p.Seen.Count, c.name);
                float way = Mathf.Atan2(p.Seen[0].Cut.Way.y, p.Seen[0].Cut.Way.x) * Mathf.Rad2Deg;
                Assert.AreEqual(0f, Mathf.DeltaAngle(way, c.way), 25f, $"{c.name}: read {way:0}");
                Assert.AreEqual(1, p.Seen[0].Hand);
                p.Hold(0.3f);
                p.Move(new Vector2(-0.4f, -1.05f), new Vector2(0.4f, -1.05f), 0.35f);  // the arm dropped back to rest, briskly
                p.Hold(0.3f);
                Assert.AreEqual(1, p.Seen.Count, $"{c.name}: one cut, the arm coming back is none");
            }
        }

        [Test]
        public void QuickerSwings_AreHarder()
        {
            float Speed(float seconds)
            {
                var p = new Person();
                p.Move(p.Left, new Vector2(1f, 0.1f), 0.6f);
                p.Hold(0.15f);
                p.Move(p.Left, new Vector2(-0.6f, -0.2f), seconds);
                Assert.AreEqual(1, p.Seen.Count);
                return p.Seen[0].Cut.Speed;
            }
            float slow = Speed(0.45f), quick = Speed(0.2f);
            Assert.Less(slow, quick);
            Assert.GreaterOrEqual(BladeRules.ClassOf(quick), 2);
        }

        [Test]
        public void BothHandsTogetherSwung_IsOneTwoHandedCut()
        {
            var p = new Person();
            p.Move(new Vector2(0.05f, 0.75f), new Vector2(0.25f, 0.75f), 0.6f);  // a two-handed sword raised
            p.Hold(0.15f);
            p.Move(new Vector2(-0.05f, -0.8f), new Vector2(0.15f, -0.8f), 0.25f);
            Assert.AreEqual(1, p.Seen.Count);
            Assert.AreEqual(0, p.Seen[0].Hand);
            Assert.Less(p.Seen[0].Cut.Way.y, -0.8f, "a chop");
        }

        [Test]
        public void ASlash_CountsWhateverTheOtherHandDoes()
        {
            // as people really swing (their own fast arms on the box, 2026-12-21..22): the free hand up before the chest, or thrown
            // back the other way for balance; the reader before 2026-12-23 lost these
            var others = new[] { (from: new Vector2(-0.3f, -0.35f), to: new Vector2(-0.3f, -0.35f), name: "held before the chest"), (from: new Vector2(-0.4f, -0.5f), to: new Vector2(-1.0f, -0.4f), name: "thrown back"), (from: new Vector2(-0.6f, -0.2f), to: new Vector2(-0.9f, -0.6f), name: "going along") };
            foreach (var o in others)
            {
                var p = new Person();
                p.Move(o.from, new Vector2(1.0f, 0.1f), 0.6f);
                p.Hold(0.1f);
                p.Move(o.to, new Vector2(-0.5f, -0.2f), 0.22f);
                p.Hold(0.1f);
                Assert.AreEqual(1, p.Seen.Count, o.name);
                Assert.Less(p.Seen[0].Cut.Way.x, -0.8f, o.name);
            }
        }

        [Test]
        public void DrawingBack_AndStrikingAtOnce_IsOneCut_TheStrikes()
        {
            var p = new Person();
            p.Move(p.Left, new Vector2(0.3f, -0.3f), 0.5f);
            p.Hold(0.2f);
            p.Move(p.Left, new Vector2(1.1f, 0f), 0.24f);    // out, quickly
            p.Move(p.Left, new Vector2(-0.4f, -0.2f), 0.2f);  // and through, no stop between
            p.Hold(0.1f);
            Assert.AreEqual(1, p.Seen.Count);
            Assert.Less(p.Seen[0].Cut.Way.x, -0.8f);
        }

        [Test]
        public void ToAndFro_IsACutEachWay()
        {
            var p = new Person();
            p.Move(p.Left, new Vector2(1f, 0f), 0.6f);
            for (int i = 0; i < 4; i++) p.Move(p.Left, new Vector2(i % 2 == 0 ? -0.8f : 1f, 0f), 0.22f);
            Assert.AreEqual(4, p.Seen.Count);
            for (int i = 0; i < 4; i++) Assert.Less(p.Seen[i].Cut.Way.x * (i % 2 == 0 ? 1f : -1f), -0.8f, $"cut {i}");
        }

        [Test]
        public void TheArmSinking_AfterACut_IsNoCut_ACutDrawnBackForIs()
        {
            var p = new Person();
            p.Move(p.Left, new Vector2(1.0f, 0.1f), 0.7f);
            p.Move(p.Left, new Vector2(-0.6f, -0.2f), 0.2f);
            p.Hold(0.25f);
            Assert.AreEqual(1, p.Seen.Count, "the slash");
            p.Move(p.Left, new Vector2(-0.2f, -1.3f), 0.4f);
            p.Hold(0.2f);
            Assert.AreEqual(1, p.Seen.Count, "its arm sinks");
            p.Move(p.Left, new Vector2(0.9f, 0.1f), 0.7f);
            p.Move(p.Left, new Vector2(-0.6f, -0.1f), 0.2f);
            p.Move(p.Left, new Vector2(-0.1f, 0.6f), 0.45f);
            p.Move(p.Left, new Vector2(-0.1f, -0.9f), 0.35f);
            Assert.AreEqual(3, p.Seen.Count, "a slash, the hand up again, an easy chop");
            Assert.Less(p.Seen[2].Cut.Way.y, -0.9f);
        }

        [Test]
        public void RaisingTheSwordSlowly_AndOneSampleJumps_AreNoCuts()
        {
            var p = new Person();
            p.Hold(0.3f);
            p.Move(p.Left, new Vector2(0.4f, 0.9f), 0.7f);
            p.Hold(0.3f);
            for (int i = 0; i < 6; i++)
            {
                p.GlitchRight = true;
                p.Sample();
                p.GlitchRight = false;
                p.Hold(0.3f);
            }
            Assert.AreEqual(0, p.Seen.Count);
            Assert.Greater(p.Reader.Jumps, 0);
        }
    }
}
