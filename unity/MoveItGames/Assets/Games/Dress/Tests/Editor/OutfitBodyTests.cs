using System;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Dress.Tests
{
    /// <summary>The garments on the body (<see cref="OutfitBody"/>): the same sum as the art's own (art/dress/ties.py), and what it must do.</summary>
    public class OutfitBodyTests
    {
        const string Folder = "Assets/Games/Dress/Tests/Editor/";

#pragma warning disable 649
        [Serializable] sealed class PointJson { public float[] point, shares; public int[] bones; }
        [Serializable] sealed class PoseJson { public string name; public float[] joints, expected; public float yaw, headYaw, headRoll, flap, halfShoulders, halfHips, headScale; }
        [Serializable] sealed class ReferenceJson { public PointJson[] points; public PoseJson[] poses; }
#pragma warning restore 649

        static Vector3 Place(OutfitBody body, PointJson p)
        {
            Vector3 at = Vector3.zero;
            for (int k = 0; k < p.bones.Length; k++) at += body.Bones[p.bones[k]].MultiplyPoint3x4(new Vector3(p.point[0], p.point[1], p.point[2])) * p.shares[k];
            return at;
        }

        [Test]
        public void TheGamesBones_AreTheArtsBones()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "outfit_body_reference.json");
            Assert.IsNotNull(json, "run art/dress/reference.py");
            var reference = JsonUtility.FromJson<ReferenceJson>(json.text);
            Assert.AreEqual(5, reference.poses.Length);
            foreach (var pose in reference.poses)
            {
                Vector3 J(int i) => new Vector3(pose.joints[i * 3], pose.joints[i * 3 + 1], pose.joints[i * 3 + 2]);
                var body = new OutfitBody();
                body.Pose(new OutfitBody.Joints
                {
                    ShoulderL = J(0), ShoulderR = J(1), ElbowL = J(2), ElbowR = J(3), WristL = J(4), WristR = J(5), HipL = J(6), HipR = J(7),
                    KneeL = J(8), KneeR = J(9), AnkleL = J(10), AnkleR = J(11), Head = J(12), Yaw = pose.yaw, HeadYaw = pose.headYaw,
                    HeadRoll = pose.headRoll, Flap = pose.flap, HalfShoulders = pose.halfShoulders, HalfHips = pose.halfHips, HeadScale = pose.headScale,
                });
                for (int i = 0; i < reference.points.Length; i++)
                {
                    Vector3 got = Place(body, reference.points[i]), want = new Vector3(pose.expected[i * 3], pose.expected[i * 3 + 1], pose.expected[i * 3 + 2]);
                    Assert.Less((got - want).magnitude, 2e-3f, $"{pose.name}, point {i}: {got} in the game, {want} in the art");
                }
            }
        }

        // ---------------------------------------------------------------- on a player's joints

        static OutfitBody On(OutfitPose pose, OutfitMotion motion = null)
        {
            var body = new OutfitBody();
            body.Pose(OutfitBody.Reach(pose, 0f));
            return body;
        }

        static Vector3 At(OutfitBody body, Vector3 p, Bone a, float share = 1f, Bone b = Bone.Chest) =>
            body.Bones[(int)a].MultiplyPoint3x4(p) * share + body.Bones[(int)b].MultiplyPoint3x4(p) * (1f - share);

        static void Near(Vector2 want, Vector3 got, string what, float within = 1.5f) =>
            Assert.Less(Vector2.Distance(want, got), within, $"{what}: {(Vector2)got}, expected {want}");

        [Test]
        public void ATop_PutsItsShouldersAndHipsOnTheJoints()
        {
            var pose = DressRulesTests.Pose();
            var body = On(pose);
            Near(pose.J[(int)Joint.LeftShoulder], At(body, new Vector3(-0.40f, 0f, 0f), Bone.Chest), "left shoulder");
            Near(pose.J[(int)Joint.RightShoulder], At(body, new Vector3(0.40f, 0f, 0f), Bone.Chest), "right shoulder");
            Near(pose.J[(int)Joint.LeftHip], At(body, new Vector3(-0.24f, -1f, 0f), Bone.Hips), "left hip");
            Near(pose.J[(int)Joint.RightHip], At(body, new Vector3(0.24f, -1f, 0f), Bone.Hips), "right hip");
        }

        [Test]
        public void ASkirt_StartsWhereTheTopsWaistIs_AndKneesTogetherDontPinchIt()
        {
            var pose = DressRulesTests.Pose();
            var body = On(pose);
            foreach (float x in new[] { -0.27f, 0f, 0.27f })
                Near(At(body, new Vector3(x, -0.8f, 0f), Bone.Hips, 0.8f), At(body, new Vector3(x, -0.8f, 0f), Bone.Waist), $"waist x {x}", 4f);
            float Hem(OutfitBody b) => (At(b, new Vector3(0.9f, -1.92f, 0f), Bone.SkirtLow) - At(b, new Vector3(-0.9f, -1.92f, 0f), Bone.SkirtLow)).magnitude;
            var together = DressRulesTests.Pose(change: j =>
            {
                j[(int)Joint.LeftKnee].x += 40f;
                j[(int)Joint.RightKnee].x -= 40f;
                j[(int)Joint.LeftAnkle].x += 40f;
                j[(int)Joint.RightAnkle].x -= 40f;
            });
            float hem = Hem(body);
            Assert.AreEqual(hem, Hem(On(together)), hem * 0.02f, "a ball gown keeps its width when the knees meet");
        }

        [Test]
        public void ASleeve_FollowsTheArm()
        {
            var pose = DressRulesTests.Pose(change: j =>
            {
                j[(int)Joint.RightElbow] = j[(int)Joint.RightShoulder] + new Vector2(120f, 30f);   // the arm out to the side
                j[(int)Joint.RightWrist] = j[(int)Joint.RightElbow] + new Vector2(110f, 60f);
            });
            var body = On(pose);
            float s = Mathf.Sin(40f * Mathf.Deg2Rad), c = Mathf.Cos(40f * Mathf.Deg2Rad);
            Vector3 Arm(float along, float outward = 0f) => new Vector3(0.40f + s * along + c * outward, -c * along + s * outward, 0f);
            Near(pose.J[(int)Joint.RightShoulder], At(body, Arm(0f), Bone.UpperR), "shoulder");
            Near(pose.J[(int)Joint.RightElbow], At(body, Arm(0.64f), Bone.UpperR), "elbow");
            Near(pose.J[(int)Joint.RightElbow], At(body, Arm(0.64f), Bone.ForeR), "elbow, from the forearm");
            Near(pose.J[(int)Joint.RightWrist], At(body, Arm(1.21f), Bone.ForeR), "wrist");
            float width = ((Vector2)(At(body, Arm(0.9f, 0.1f), Bone.ForeR) - At(body, Arm(0.9f, -0.1f), Bone.ForeR))).magnitude;
            Assert.AreEqual(0.2f * pose.T, width, 0.04f * pose.T, "a sleeve is as wide as the player is big");
        }

        [Test]
        public void AnArmInFrontOfTheBody_IsNearerThanTheDress_AndAFarArmBehindIt()
        {
            var pose = DressRulesTests.Pose(change: j =>
            {
                j[(int)Joint.RightElbow] = j[(int)Joint.RightShoulder] + new Vector2(20f, -120f);
                j[(int)Joint.RightWrist] = j[(int)Joint.RightElbow] + new Vector2(-100f, 20f);     // the hand in front of the belly
            });
            var body = On(pose);
            float dress = At(body, new Vector3(0f, -0.7f, -0.19f), Bone.Hips, 0.7f).z, hand = OutfitBody.Reach(pose, 0f).WristR.z;
            Assert.Less(hand, dress - 0.05f * pose.T, "the hand passes in front of the dress");
            var turned = DressRulesTests.Turned(60f);        // the chest toward the screen's right: that shoulder goes back
            var j2 = OutfitBody.Reach(turned, 0f);
            Assert.Less(j2.WristL.z, 0f, "the near hand in front");
            Assert.Greater(j2.WristR.z, 0f, "the far hand behind");
        }

        [Test]
        public void HeadThings_SitOnTheEyes_AndTiltAndTurnWithTheHead()
        {
            var pose = DressRulesTests.Pose();
            var body = On(pose);
            Near(pose.J[(int)Joint.LeftEye], At(body, new Vector3(-0.064f, 0.47f, -0.15f), Bone.Head), "left eye", 2f);
            Near(pose.J[(int)Joint.RightEye], At(body, new Vector3(0.064f, 0.47f, -0.15f), Bone.Head), "right eye", 2f);

            var tilted = DressRulesTests.Pose(change: j =>
            {
                Vector2 c = (j[(int)Joint.LeftEye] + j[(int)Joint.RightEye]) * 0.5f;
                foreach (var e in new[] { Joint.Nose, Joint.LeftEye, Joint.RightEye, Joint.LeftEar, Joint.RightEar })
                {
                    Vector2 d = j[(int)e] - c;
                    float a = 20f * Mathf.Deg2Rad;
                    j[(int)e] = c + new Vector2(d.x * Mathf.Cos(a) - d.y * Mathf.Sin(a), d.x * Mathf.Sin(a) + d.y * Mathf.Cos(a));
                }
            });
            body = On(tilted);
            Vector2 across = At(body, new Vector3(0.15f, 0.8f, 0f), Bone.Head) - At(body, new Vector3(-0.15f, 0.8f, 0f), Bone.Head);
            Assert.AreEqual(20f, Mathf.Atan2(across.y, across.x) * Mathf.Rad2Deg, 2f, "a crown tilts with the head");

            var look = DressRulesTests.Turned(0f, 40f);
            body = On(look);
            Vector2 eyes = (look.J[(int)Joint.LeftEye] + look.J[(int)Joint.RightEye]) * 0.5f;
            Assert.AreEqual(eyes.x, At(body, new Vector3(0f, 0.47f, -0.15f), Bone.Head).x, 0.05f * look.HeadScale, "glasses between the eyes of a turned face");
            Assert.Greater(At(body, new Vector3(0f, 0.8f, 0.15f), Bone.Head).z, At(body, new Vector3(0f, 0.8f, -0.15f), Bone.Head).z, "a crown's far side is behind the head");

            // from behind: the head is the right way up and turned away
            var back = DressRulesTests.Turned(160f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, back.HeadRoll * Mathf.Rad2Deg), 5f, "the head upright seen from behind");
            Assert.AreEqual(160f, Mathf.DeltaAngle(0f, back.HeadYaw * Mathf.Rad2Deg), 12f, "the head faces away with the body");
            body = On(back);
            Assert.Greater(At(body, new Vector3(0f, 0.8f, 0f), Bone.Head).y, At(body, new Vector3(0f, 0.5f, 0f), Bone.Head).y, "a crown's top is up");
            Assert.Greater(At(body, new Vector3(0f, 0.47f, -0.15f), Bone.Head).z, At(body, new Vector3(0f, 0.47f, 0.15f), Bone.Head).z, "the face looks away");
        }

        [Test]
        public void ATurnedDress_KeepsItsWidth_AndItsFrontGoesWhereTheChestGoes()
        {
            float Width(OutfitPose pose, float depth, out float front)
            {
                var body = On(pose);
                float min = 1e9f, max = -1e9f;
                for (int i = 0; i < 48; i++)
                {
                    float a = i / 48f * Mathf.PI * 2f;
                    float x = At(body, new Vector3(Mathf.Cos(a) * 0.9f, -1.92f, Mathf.Sin(a) * depth), Bone.SkirtLow).x;
                    min = Mathf.Min(min, x);
                    max = Mathf.Max(max, x);
                }
                front = At(body, new Vector3(0f, -1.92f, -depth), Bone.SkirtLow).x - (min + max) * 0.5f;
                return max - min;
            }
            float width = Width(DressRulesTests.Pose(), 0.85f, out float f0);
            Assert.AreEqual(0f, f0, 1f, "facing: the front in the middle");
            foreach (float deg in new[] { 30f, 60f, 90f, -45f, 135f, 180f })
            {
                float w = Width(DressRulesTests.Turned(deg), 0.85f, out float front);
                Assert.That(w, Is.InRange(width * 0.80f, width * 1.05f), $"{deg} deg: a round skirt stays about as wide");
                if (Mathf.Abs(deg) < 90f) Assert.AreEqual(Mathf.Sign(deg), Mathf.Sign(front), $"{deg} deg: the front goes the way the chest turns");
            }
        }

        [Test]
        public void ABalloon_FloatsAboveTheHand_ABagHangsBelowIt()
        {
            var pose = DressRulesTests.Pose();
            var motion = new OutfitMotion();
            for (int k = 0; k < 120; k++) motion.Update(pose, 1f / 60f);
            Vector2 grip = OutfitMotion.Grip(pose, true), knot = motion.BalloonPosition(true);
            Assert.AreEqual(pose.T, (knot - grip).magnitude, 1f, "the string is one torso length");
            Assert.Greater(knot.y, grip.y + 0.8f * pose.T, "the balloon floats up");
            var body = On(pose);
            body.Hold(grip, -motion.BagDirection(true), pose.T);
            Assert.Less(body.Bones[(int)Bone.Held].MultiplyPoint3x4(new Vector3(0f, -0.3f, 0f)).y, grip.y - 0.25f * pose.T, "the bag hangs below the hand");
        }

        [Test]
        public void AHandHangingBesideAWideSkirt_LiesOnIt_FromTheFrontAndFromBehind()
        {
            var pose = DressRulesTests.Pose();
            var body = On(pose);
            // the tutu's frill is the widest thing there is (art/dress/bottoms.py): 0.62 in front of the body's middle
            float frill = At(body, new Vector3(0.45f, -1.2f, -0.50f), Bone.SkirtLow, 0.36f, Bone.Waist).z;
            Assert.Less(body.Bones[(int)Bone.HandR].MultiplyPoint3x4(new Vector3(1.2f, -0.95f, 0f)).z, frill, "the hand is in front of the frill");
            Assert.Less(body.Bones[(int)Bone.HandL].MultiplyPoint3x4(new Vector3(-1.2f, -0.95f, 0f)).z, frill, "the other one too");
            // the forearm itself hardly points at the viewer: nobody looks into a cuff
            var j = OutfitBody.Reach(pose, 0f);
            Assert.Less(Mathf.Abs(j.WristR.z - j.ElbowR.z), 0.25f * pose.T);
            Assert.Greater(j.NearR, 0.3f * pose.T, "what hides what is said apart");
        }

        [Test]
        public void ABalloon_NeverTipsFarOver_HoweverTheHandMoves()
        {
            var pose = DressRulesTests.Pose();
            var motion = new OutfitMotion();
            int wrist = (int)Joint.RightWrist, elbow = (int)Joint.RightElbow;
            Vector3 w = pose.J[wrist], e = pose.J[elbow];
            float late = 0f;
            for (int k = 0; k < 600; k++)
            {
                float t = k / 60f, wave = Mathf.Sin(t * 7f) * 0.6f * pose.T;            // waving hard, then still from 5 s on
                Vector3 off = t < 5f ? new Vector3(wave, 0.3f * wave, 0f) : Vector3.zero;
                pose.J[wrist] = w + off;
                pose.J[elbow] = e + off * 0.5f;
                motion.Update(pose, 1f / 60f);
                Vector2 d = motion.BalloonPosition(true) - OutfitMotion.Grip(pose, true);
                Assert.Less(Vector2.Angle(d, Vector2.up), 36f, $"tipped over at {t:0.0} s");
                if (t > 6f) late = Mathf.Max(late, Vector2.Angle(d, Vector2.up));
            }
            Assert.Less(late, 15f, "a second after the hand stopped it floats upright again");
        }
    }
}
