using System;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;
using Random = System.Random;

namespace MoveIt.Games.Space.Tests
{
    /// <summary>Simulated bodies with the box camera's noise and glitches, thirty pictures a second.</summary>
    public class WingReaderTests
    {
        const float Torso = 0.2f;

        sealed class Body
        {
            public readonly Vector3[] Joints = new Vector3[Skeleton.JointCount];
            public readonly float[] Visible = new float[Skeleton.JointCount];
            readonly Random _rng = new Random(4);
            float N(float s) => ((float)_rng.NextDouble() + (float)_rng.NextDouble() + (float)_rng.NextDouble() - 1.5f) * s * Torso;

            /// <summary>Arms' angles from straight out to the sides (degrees, + up), how far stretched (torso lengths).</summary>
            public void Pose(float left, float right, float reach = 1.15f, float noise = 0.025f, bool glitch = false, float wide = 0.42f)
            {
                for (int i = 0; i < Visible.Length; i++) Visible[i] = 0.95f;
                var s = new Vector3(0.9f, 0.6f, 0f);
                void Set(Joint j, float x, float y) => Joints[(int)j] = s + new Vector3(x * Torso + N(noise), y * Torso + N(noise), 0f);
                Set(Joint.LeftShoulder, -0.4f, 0f); Set(Joint.RightShoulder, 0.4f, 0f);
                Set(Joint.LeftHip, -0.24f, -1f); Set(Joint.RightHip, 0.24f, -1f);
                float l = left * Mathf.Deg2Rad, r = right * Mathf.Deg2Rad;
                Set(Joint.LeftWrist, -wide - reach * Mathf.Cos(l), reach * Mathf.Sin(l)); Set(Joint.RightWrist, wide + reach * Mathf.Cos(r), reach * Mathf.Sin(r));
                if (glitch) Joints[(int)(_rng.Next(2) == 0 ? Joint.LeftWrist : Joint.RightWrist)] += new Vector3(N(4f), N(4f), 0f);
            }
        }

        static WingReader Held(Action<Body, float> pose, float seconds, out float shake)
        {
            var w = new WingReader();
            var b = new Body();
            float last = 0f;
            shake = 0f;
            for (int i = 0; i < seconds * 30f; i++)
            {
                pose(b, i / 30f);
                w.Read(100.0 + i / 30.0, b.Joints, b.Visible);
                if (i > 15) shake = Mathf.Max(shake, Mathf.Abs(w.Roll - last));
                last = w.Roll;
            }
            return w;
        }

        [Test]
        public void ArmsOut_FliesLevel_OneArmDown_TipsThatWay()
        {
            var w = Held((b, t) => b.Pose(0f, 0f), 2f, out float shake);
            Assert.IsFalse(w.Resting);
            Assert.AreEqual(0f, w.Roll, 0.08f);
            Assert.AreEqual(0f, w.Climb, 0.18f);
            Assert.Less(shake, 0.06f);
            w = Held((b, t) => b.Pose(25f, -25f), 1f, out _);
            Assert.Greater(w.Roll, 0.55f, "the right arm down: to the right");
            Assert.AreEqual(0f, w.Climb, 0.2f);
            w = Held((b, t) => b.Pose(-45f, 45f), 1f, out _);
            Assert.Less(w.Roll, -0.95f, "the left arm down, fully");
            // droopy arms are still level
            w = Held((b, t) => b.Pose(-14f, -14f), 1f, out _);
            Assert.AreEqual(0f, w.Climb, 0.15f);
        }

        [Test]
        public void BothArmsUp_Climbs_BothLow_Dives_Hanging_Rests()
        {
            Assert.Greater(Held((b, t) => b.Pose(35f, 35f), 1f, out _).Climb, 0.9f);
            Assert.Less(Held((b, t) => b.Pose(-42f, -42f), 1f, out _).Climb, -0.8f);
            Assert.IsFalse(Held((b, t) => b.Pose(-55f, -55f), 1f, out _).Resting, "stretched out low is a dive");
            var w = Held((b, t) => b.Pose(-86f, -86f, 1.2f, wide: 0.38f), 2f, out _);
            Assert.IsTrue(w.Resting);
            Assert.Greater(w.Rested, 1.5f);
            Assert.AreEqual(0f, w.Roll, 0.02f);
        }

        [Test]
        public void HandsInFront_LikeASteeringWheel_FlyToo()
        {
            // forearms bent up, the hands a shoulder's width apart in front of the chest
            void Wheel(Body b, float degrees)
            {
                b.Pose(0f, 0f, noise: 0.03f);
                var m = new Vector3(0.9f, 0.6f - 0.25f * Torso, 0f);
                float a = degrees * Mathf.Deg2Rad;
                var h = new Vector3(Mathf.Cos(a), -Mathf.Sin(a), 0f) * 0.42f * Torso;
                b.Joints[(int)Joint.LeftWrist] = m - h;
                b.Joints[(int)Joint.RightWrist] = m + h;
            }
            Assert.AreEqual(0f, Held((b, t) => Wheel(b, 0f), 1f, out _).Roll, 0.1f);
            Assert.Greater(Held((b, t) => Wheel(b, 35f), 1f, out _).Roll, 0.7f);
            Assert.Less(Held((b, t) => Wheel(b, -35f), 1f, out _).Roll, -0.7f);
        }

        [Test]
        public void TheCamerasGlitches_DontShakeThePlane()
        {
            var rng = new Random(8);
            int left = 0;
            Held((b, t) => { if (left == 0 && rng.NextDouble() < 0.03) left = 1; b.Pose(0f, 0f, glitch: left-- > 0); left = Math.Max(0, left); }, 40f, out float shake);
            Assert.Less(shake, 0.25f, "a wrist that jumps away for one picture");
        }

        [Test]
        public void ItAnswersAtOnce()
        {
            // the arms go over within a fifth of a second: how long till the wings are half over?
            var w = new WingReader();
            var b = new Body();
            float half = -1f;
            for (int i = 0; i < 60; i++)
            {
                float t = i / 30f, k = Mathf.Clamp01((t - 1f) / 0.2f);
                b.Pose(40f * k, -40f * k);
                w.Read(10.0 + t, b.Joints, b.Visible);
                if (half < 0f && w.Roll > 0.5f) half = t - 1.1f;
            }
            Console.WriteLine($"half over {half * 1000f:0} ms after the arms were");
            Assert.Less(half, 0.11f);
        }

        [Test]
        public void ArmsFlungOver_IsARoll_SteeringIsNot()
        {
            var w = new WingReader();
            var b = new Body();
            int rolls = 0;
            for (int i = 0; i < 30 * 30; i++)
            {
                float t = i / 30f;
                float a = 38f * Mathf.Sin(t * 2f * Mathf.PI / 1.6f);        // (quick steering from side to side)
                b.Pose(a, -a);
                w.Read(10.0 + t, b.Joints, b.Visible);
                if (w.TakeFling() != 0) rolls++;
            }
            Assert.AreEqual(0, rolls, "steering to and fro");
            for (int i = 0; i < 60; i++)
            {
                float t = i / 30f, a = Mathf.Lerp(-45f, 45f, Mathf.Clamp01((t - 1f) / 0.18f));
                b.Pose(a, -a);
                w.Read(50.0 + t, b.Joints, b.Visible);
                int f = w.TakeFling();
                if (f != 0) { rolls++; Assert.AreEqual(1, f); }
            }
            Assert.AreEqual(1, rolls);
        }

        [Test]
        public void LostArms_LevelThePlane()
        {
            var w = new WingReader();
            var b = new Body();
            for (int i = 0; i < 90; i++)
            {
                b.Pose(40f, -40f);
                if (i > 30) b.Visible[(int)Joint.RightWrist] = 0.1f;
                w.Read(10.0 + i / 30.0, b.Joints, b.Visible);
                if (i == 30) Assert.Greater(w.Roll, 0.9f);
                if (i == 38) Assert.Greater(w.Roll, 0.7f, "a moment without them changes nothing");
            }
            Assert.Less(w.Roll, 0.05f);
            Assert.Less(w.Sure, 0.05f);
        }
    }
}
