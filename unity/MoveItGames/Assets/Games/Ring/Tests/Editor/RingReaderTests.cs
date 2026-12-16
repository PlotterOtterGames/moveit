using System;
using System.Collections.Generic;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Ring.Tests
{
    /// <summary>The camera's reading (RingReader) on a simulated person who moves as the recorded one did (2026-12-15: hands
    /// hanging before the belly, punches coming up from there and across, the idle hand swinging forward as the body turns,
    /// the pose model losing a hand to the hip): the gloves are the hands all the time, a punch is a hand rushing at the
    /// other, and nothing else is.</summary>
    public class RingReaderTests
    {
        const float Torso = 0.235f, WorldTorso = 0.49f, Cx = 0.67f, ShoulderY = 0.7f, Fps = 30f;

        static readonly Vector3 BellyL = new Vector3(-0.4f, -0.5f, 0.3f), BellyR = new Vector3(0.4f, -0.5f, 0.3f);
        static readonly Vector3 ChinL = new Vector3(-0.15f, 0.04f, 0.55f), ChinR = new Vector3(0.12f, 0.04f, 0.55f);

        sealed class Person
        {
            public readonly RingReader Reader = new RingReader();
            public Vector3 Left = BellyL, Right = BellyR;   // torso lengths about the shoulders' middle, z ahead of the hips
            public float Lean, Drop, Turn;                  // torso lengths; the shoulders' turn: the right one ahead
            public bool LeftToHip;
            public float Visible = 1f;
            public double Time = 100;
            public readonly List<SeenPunch> Seen = new List<SeenPunch>();
            readonly Vector3[] _raw = new Vector3[Skeleton.JointCount], _world = new Vector3[Skeleton.JointCount];
            readonly float[] _visibility = new float[Skeleton.JointCount];
            readonly System.Random _random = new System.Random(4);
            public float Noise = 0.01f;

            float N() => (float)(_random.NextDouble() * 2 - 1) * Noise;

            public FighterInput Sample()
            {
                for (int i = 0; i < _visibility.Length; i++) _visibility[i] = Visible;
                var s = new Vector3(Cx + Lean * Torso, ShoulderY - Drop * Torso, 0f);
                void Set(Joint j, float x, float y, float ahead)
                {
                    _raw[(int)j] = s + new Vector3(x + N(), y + N(), 0f) * Torso;
                    _world[(int)j] = new Vector3(x * WorldTorso, (y + 1f) * WorldTorso, -(ahead + N()) * WorldTorso);
                }
                Set(Joint.LeftShoulder, -0.3f, 0f, -Turn);
                Set(Joint.RightShoulder, 0.3f, 0f, Turn);
                Set(Joint.LeftHip, -0.2f, -1f, 0f);
                Set(Joint.RightHip, 0.2f, -1f, 0f);
                _raw[(int)Joint.LeftHip] = new Vector3(Cx - 0.2f * Torso, ShoulderY - Torso, 0f);
                _raw[(int)Joint.RightHip] = new Vector3(Cx + 0.2f * Torso, ShoulderY - Torso, 0f);
                Set(Joint.LeftWrist, LeftToHip ? -0.3f : Left.x, LeftToHip ? -1f : Left.y, LeftToHip ? 0f : Left.z);
                Set(Joint.RightWrist, Right.x, Right.y, Right.z);
                Time += 1 / Fps;
                Reader.Read(Time, _raw, _raw, _world, _visibility, Time + 0.1);
                Seen.AddRange(Reader.Punches);
                return Reader.InputAt(Time + 0.1, 1 / Fps);
            }

            public FighterInput Hold(float seconds)
            {
                var input = default(FighterInput);
                for (int i = 0; i < Mathf.RoundToInt(seconds * Fps); i++) input = Sample();
                return input;
            }

            /// <summary>Both hands from where they are to these places, evenly eased.</summary>
            public void Move(Vector3 left, Vector3 right, float seconds, Action<FighterInput, float> each = null)
            {
                Vector3 l = Left, r = Right;
                int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
                for (int i = 1; i <= n; i++)
                {
                    float u = i / (float)n, e = u * u * (3f - 2f * u);
                    Left = Vector3.Lerp(l, left, e);
                    Right = Vector3.Lerp(r, right, e);
                    var input = Sample();
                    each?.Invoke(input, u);
                }
            }
        }

        static Person Standing()
        {
            var p = new Person();
            p.Hold(0.6f);
            p.Seen.Clear();
            return p;
        }

        [Test]
        public void ARealPunch_UpFromTheBellyAndAcross_IsRead_Once_OnTheWayOut()
        {
            foreach (int side in new[] { -1, 1 })
            {
                var p = Standing();
                var end = new Vector3(-0.35f * side, 0.3f, 0.9f);
                var left = side < 0 ? end : BellyL;
                var right = side < 0 ? BellyR : end;
                p.Move(left, right, 0.3f);
                Assert.AreEqual(1, p.Seen.Count, "seen before the hand is all the way out");
                Assert.AreEqual(side, p.Seen[0].Side);
                Assert.AreEqual(PunchKind.Straight, p.Seen[0].Kind);
                Assert.Greater(p.Reader.Force(side), 0.4f);
                p.Hold(0.15f);
                p.Move(BellyL, BellyR, 0.3f);
                p.Hold(0.3f);
                Assert.AreEqual(1, p.Seen.Count, "the way back is no punch");
                p.Move(left, right, 0.3f);
                Assert.AreEqual(2, p.Seen.Count, "the next one is");
            }
        }

        [Test]
        public void AJabStraightAtTheTV_FromTheChin_IsReadToo()
        {
            // it hardly moves in the picture: its way is in the depth (as the scripted boxer's)
            var p = Standing();
            p.Move(ChinL, ChinR, 0.5f);
            p.Hold(0.4f);
            p.Seen.Clear();
            p.Move(ChinL, new Vector3(0.2f, 0.12f, 1.2f), 0.15f);
            p.Hold(0.1f);
            p.Move(ChinL, ChinR, 0.3f);
            p.Hold(0.3f);
            Assert.AreEqual(1, p.Seen.Count);
            Assert.AreEqual(1, p.Seen[0].Side);
            Assert.AreEqual(PunchKind.Straight, p.Seen[0].Kind);
        }

        [Test]
        public void TheGlove_IsItsHand_AllTheTime_AlsoWhileItMovesFast()
        {
            var p = Standing();
            float worst = 0f, furthest = 0f;
            var last = RingReader.Place(BellyR);
            p.Move(BellyL, new Vector3(-0.35f, 0.3f, 0.9f), 0.3f, (input, u) =>
            {
                var hand = RingReader.Place(p.Right);
                if (u > 0.35f && u < 0.8f) worst = Mathf.Max(worst, 0.01f - Vector3.Distance(input.RightHeld, last));
                furthest = Mathf.Max(furthest, Vector3.Distance(input.RightHeld, hand));
                last = input.RightHeld;
            });
            Assert.LessOrEqual(worst, 0f, "it moves on in every frame of a fast move");
            Assert.Less(furthest, 0.17f, "a frame or two behind at most");
            var still = p.Hold(0.3f);
            Assert.Less(Vector3.Distance(still.RightHeld, RingReader.Place(p.Right)), 0.02f, "and there as soon as the hand is");
        }

        [Test]
        public void HandsAtTheChin_AreAFaceGuard_AtTheBelly_ABodyGuard()
        {
            var p = Standing();
            Assert.Less(p.Hold(0.2f).RightHeld.y, RingRules.FreeFaceFrom, "hands before the belly");
            p.Move(ChinL, ChinR, 0.5f);
            var up = p.Hold(0.3f);
            Assert.AreEqual(0.17f, up.LeftHeld.y, 0.04f, "a wrist at the shoulders' height is a fist at the chin");
            Assert.AreEqual(0.17f, up.RightHeld.y, 0.04f);
            Assert.Less(up.LeftHeld.x, -0.05f);
            Assert.Greater(up.RightHeld.x, 0.04f);
        }

        [Test]
        public void BothHandsUpIntoTheGuard_AndDodgingInIt_AreNoPunches()
        {
            var p = Standing();
            p.Move(ChinL, ChinR, 0.3f);
            p.Hold(0.3f);
            for (int i = 0; i < 120; i++)  // swaying 0.6 torso lengths to each side
            {
                p.Lean = 0.6f * Mathf.Sin(i / 30f * 5f);
                p.Sample();
            }
            Assert.AreEqual(0, p.Seen.Count);
        }

        [Test]
        public void TheIdleHand_SwungForwardByTheTurningBody_IsNoPunch()
        {
            var p = Standing();
            var end = new Vector3(0.35f, 0.3f, 0.9f);
            p.Move(end, BellyR, 0.3f);
            Assert.AreEqual(1, p.Seen.Count);
            // the left hand comes back, the body turns the right shoulder and its hanging hand ahead: the pose model puts that
            // hand 0.8 torso lengths further ahead within two samples, while it hardly moves in the picture
            for (int i = 1; i <= 8; i++)
            {
                p.Left = Vector3.Lerp(end, BellyL, i / 8f);
                p.Turn = 0.3f * i / 8f;
                p.Right = new Vector3(0.4f + 0.01f * i, -0.5f + 0.01f * i, i < 4 ? -0.3f : 0.5f);
                p.Sample();
            }
            Assert.AreEqual(1, p.Seen.Count);
        }

        [Test]
        public void DodgingQuickly_TheHandsSwingingAlong_AreNoPunch_AHardSwingOutOfItIs()
        {
            // as recorded at 135.5 s: leaning aside at 2 torso lengths a second, the right glove swings ahead at 2.7
            var p = Standing();
            p.Move(ChinL, ChinR, 0.3f);
            p.Hold(0.3f);
            p.Seen.Clear();
            for (int i = 1; i <= 8; i++)
            {
                p.Lean = -0.07f * i;
                p.Right = ChinR + new Vector3(-0.015f * i, 0.02f * i, 0.07f * i);
                p.Sample();
            }
            Assert.AreEqual(0, p.Seen.Count);

            // up out of a duck with a swing
            p = Standing();
            p.Drop = 0.7f;
            p.Hold(0.4f);
            p.Seen.Clear();
            for (int i = 1; i <= 7; i++)
            {
                p.Drop = 0.7f - 0.1f * i;
                p.Right = Vector3.Lerp(BellyR, new Vector3(-0.2f, 0.35f, 1f), i / 6f);
                p.Sample();
            }
            Assert.AreEqual(1, p.Seen.Count);
        }

        [Test]
        public void AHandLostToTheHip_IsWaitedOut_ComingBackIsNoPunch()
        {
            var p = Standing();
            p.Move(ChinL, ChinR, 0.4f);
            var guard = p.Hold(0.3f).LeftHeld;
            p.LeftToHip = true;
            float off = 0f;
            for (int i = 0; i < 6; i++) off = Mathf.Max(off, Vector3.Distance(p.Sample().LeftHeld, guard));
            p.LeftToHip = false;
            p.Hold(0.4f);
            Assert.Less(off, 0.05f, "the glove stays up while the pose model has the hand at the hip");
            Assert.AreEqual(0, p.Seen.Count);
            Assert.Greater(p.Reader.Jumps, 0);

            // but a hand that stays down really went there
            p.LeftToHip = true;
            p.Hold(0.8f);
            Assert.Less(p.Sample().LeftHeld.y, -0.28f);
        }

        [Test]
        public void Kinds_AnUppercutComesSteeplyUpFromTheHip_AHookRoundFromFarOut()
        {
            var p = Standing();
            p.Move(BellyL, new Vector3(0.5f, -0.85f, 0.2f), 0.5f);
            p.Hold(0.3f);
            p.Seen.Clear();
            p.Move(BellyL, new Vector3(0.2f, 0.5f, 0.5f), 0.25f);
            Assert.AreEqual(1, p.Seen.Count);
            Assert.AreEqual(PunchKind.Uppercut, p.Seen[0].Kind);

            p = Standing();
            p.Move(BellyL, new Vector3(1.1f, -0.2f, 0.3f), 0.6f);
            p.Hold(0.3f);
            p.Seen.Clear();
            p.Move(BellyL, new Vector3(-0.3f, 0.2f, 0.8f), 0.3f);
            Assert.AreEqual(1, p.Seen.Count);
            Assert.AreEqual(PunchKind.Hook, p.Seen[0].Kind);
        }

        [Test]
        public void ABodyPunch_GoesStraightInFromLow()
        {
            // as recorded: from before the belly inwards and ahead, seen while it's still low; one at the face swings out and up
            var p = Standing();
            p.Move(BellyL, new Vector3(-0.1f, -0.15f, 0.9f), 0.3f);
            Assert.AreEqual(1, p.Seen.Count);
            Assert.AreEqual(PunchKind.BodyJab, p.Seen[0].Kind);
            Assert.IsNull(p.Reader.KindNow(1, PunchKind.BodyJab));

            p = Standing();
            p.Move(BellyL, new Vector3(0.1f, 0.35f, 0.9f), 0.3f);
            Assert.AreEqual(PunchKind.Straight, p.Seen[0].Kind);
        }

        [Test]
        public void ComingBackFromTheFarSide_AndTheIdleHandSwingingLow_AreNoPunches()
        {
            // the left hand ends far across; on its quick way home it's no punch (10 of the recording's false ones)
            var p = Standing();
            p.Move(new Vector3(0.35f, 0.25f, 0.9f), BellyR, 0.3f);
            p.Hold(0.4f);
            p.Seen.Clear();
            p.Move(new Vector3(-0.3f, -0.1f, 0.9f), BellyR, 0.2f);
            Assert.AreEqual(0, p.Seen.Count, "the way home");

            // the hanging hand swung up a little by the turning body (14 of them)
            p = Standing();
            p.Move(BellyL, new Vector3(0.55f, -0.34f, 0.6f), 0.12f);
            p.Move(BellyL, BellyR, 0.2f);
            Assert.AreEqual(0, p.Seen.Count, "the idle hand");
        }

        [Test]
        public void SlowMoves_AndHandsDropping_AreNoPunches_AQuickerOneIsHarder()
        {
            var p = Standing();
            var end = new Vector3(-0.3f, 0.3f, 0.9f);
            p.Move(BellyL, end, 1.2f);
            Assert.AreEqual(0, p.Seen.Count, "reaching out slowly");
            p.Move(BellyL, BellyR, 0.25f);
            Assert.AreEqual(0, p.Seen.Count, "letting it drop");

            float Force(float seconds)
            {
                var q = Standing();
                q.Move(BellyL, end, seconds);
                Assert.AreEqual(1, q.Seen.Count, $"in {seconds} s");
                return q.Reader.Force(1);
            }
            Assert.Greater(Force(0.2f), Force(0.4f) + 0.15f);
        }

        [Test]
        public void AnUnsureHand_LeavesItsGloveWhereItWas()
        {
            var p = Standing();
            p.Move(ChinL, ChinR, 0.4f);
            var guard = p.Hold(0.3f).RightHeld;
            p.Visible = 0.1f;
            p.Right = new Vector3(0.9f, -0.6f, 0f);
            Assert.Less(Vector3.Distance(p.Hold(0.3f).RightHeld, guard), 0.03f);
        }

        [Test]
        public void TheShouldersPlace_IsTheLean_Dropping_TheDuck_TheirTurn_TheTurn()
        {
            var p = Standing();
            Assert.AreEqual(0f, p.Sample().Lean, 0.02f);
            p.Lean = 0.3f;
            Assert.Greater(p.Hold(0.1f).Lean, 0.18f);
            p.Lean = -0.3f;
            Assert.Less(p.Hold(0.1f).Lean, -0.18f);
            p.Lean = 0f;
            p.Drop = 0.6f;
            Assert.Greater(p.Hold(0.1f).Down, 0.25f, "a real duck: the recorded person's is 0.7");
            p.Drop = 0.05f;
            Assert.AreEqual(0f, p.Hold(0.3f).Down, 0.02f, "standing a little lower isn't one");
            p.Turn = 0.3f;
            Assert.Greater(p.Hold(0.4f).Turn, 30f);
        }
    }
}
