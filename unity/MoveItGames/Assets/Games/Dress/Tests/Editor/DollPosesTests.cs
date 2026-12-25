using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Dress.Tests
{
    /// <summary>The paper doll's routine in the boutique (DollPoses): a model's poses, not a broken puppet.</summary>
    public class DollPosesTests
    {
        [Test]
        public void TheDoll_KeepsHerArms_TurnsButNeverPastThreeQuarters_AndStrikesTheRunwaysPoses()
        {
            var joints = new Vector2[Skeleton.JointCount];
            var visibility = new float[Skeleton.JointCount];
            const float T = 200f;
            float maxYaw = 0f, minYaw = 0f, bestStar = 0f, bestHeart = 0f, bestHips = 0f;
            bool raised = false;
            for (float time = 0f; time < DollPoses.Length * 1.5f; time += 0.04f)
            {
                float yaw = DollPoses.Joints(new Vector2(500f, 700f), T, time, joints, visibility);
                maxYaw = Mathf.Max(maxYaw, yaw);
                minYaw = Mathf.Min(minYaw, yaw);
                foreach (var (s, e, w) in new[] { (Joint.LeftShoulder, Joint.LeftElbow, Joint.LeftWrist), (Joint.RightShoulder, Joint.RightElbow, Joint.RightWrist) })
                {
                    Assert.AreEqual(DollPoses.UpperArm, Vector2.Distance(joints[(int)s], joints[(int)e]) / T, 0.01f, $"upper arm at {time:0.00} s");
                    Assert.AreEqual(DollPoses.Forearm, Vector2.Distance(joints[(int)e], joints[(int)w]) / T, 0.01f, $"forearm at {time:0.00} s");
                    if (joints[(int)w].y > joints[(int)s].y + 0.5f * T) raised = true;
                }
                foreach (float v in visibility) Assert.AreEqual(1f, v);
                bestStar = Mathf.Max(bestStar, PoseCheck.Score(ShowPose.Star, joints, T));
                bestHeart = Mathf.Max(bestHeart, PoseCheck.Score(ShowPose.Heart, joints, T));
                bestHips = Mathf.Max(bestHips, PoseCheck.Score(ShowPose.Hips, joints, T));
            }
            Assert.LessOrEqual(maxYaw, 0.62f, "she shows her outfit: never past a three-quarter turn");
            Assert.GreaterOrEqual(-minYaw, 0.5f, "she turns to her left to show the outfit");
            Assert.GreaterOrEqual(maxYaw, 0.5f, "and to her right");
            Assert.IsTrue(raised, "an arm goes up (the wave, the star, the heart)");
            Assert.GreaterOrEqual(bestStar, PoseCheck.Pass, "the runway's star");
            Assert.GreaterOrEqual(bestHeart, PoseCheck.Pass, "the runway's heart");
            Assert.Greater(bestHips, 0.3f, "a hand on her hip");
        }

        [Test]
        public void HerFeet_StayWhereTheyStand()
        {
            var joints = new Vector2[Skeleton.JointCount];
            var visibility = new float[Skeleton.JointCount];
            for (float time = 0f; time < DollPoses.Length; time += 0.04f)
            {
                float yaw = DollPoses.Joints(new Vector2(500f, 700f), 200f, time, joints, visibility);
                Vector2 middle = (joints[(int)Joint.LeftAnkle] + joints[(int)Joint.RightAnkle]) * 0.5f;
                Assert.AreEqual(500f, middle.x, 0.5f, $"at {time:0.00} s (turned {yaw:0.00})");
                Assert.AreEqual(700f - 2.58f * 200f, middle.y, 0.5f, $"at {time:0.00} s");
            }
        }

        [Test]
        public void HerFace_Blinks_SmilesAsSheWaves_AndIsGladAboutSomethingNew()
        {
            const float Never = 999f, Step = 1f / 60f;
            int blinks = 0, shut = 0, longest = 0, frames = 0;
            bool waved = false, laughed = false;
            for (float time = 0f; time < DollPoses.Length * 3f; time += Step, frames++)
            {
                var (eyes, mouth) = DollPoses.Face(time, Never);
                shut = eyes == DollEyes.Shut ? shut + 1 : 0;
                if (shut == 1) blinks++;
                longest = Mathf.Max(longest, shut);
                waved |= DollPoses.At(time).Wave > 0.9f && mouth == DollMouth.Grin;
                laughed |= eyes == DollEyes.Happy;
                Assert.AreNotEqual(DollMouth.Oh, mouth, "nothing new: nothing to wonder at");
            }
            float minutes = frames * Step / 60f;
            Assert.That(blinks / minutes, Is.InRange(12f, 40f), "blinks a minute, as people do");
            Assert.LessOrEqual(longest * Step, 0.3f, "a blink is short");
            Assert.IsTrue(waved, "a wide smile as she waves");
            Assert.IsTrue(laughed, "she laughs now and then");
            Assert.AreEqual(DollMouth.Oh, DollPoses.Face(5f, 0.1f).mouth, "oh!");
            Assert.AreEqual(DollMouth.Grin, DollPoses.Face(5f, 1f).mouth, "then a wide smile");
            Assert.AreEqual(DollPoses.Face(5f, Never), DollPoses.Face(5f, 10f), "then as before");
        }
    }
}
