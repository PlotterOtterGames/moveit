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
            public string Refused = "";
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
                foreach (var m in Reader.NearMisses) Refused += $" {(m.Side < 0 ? "L" : "R")} {m.Why} {m.From} {m.At};";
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

        /// <summary>The right hand through these places, each with its seconds (torso lengths about the shoulders' middle; the
        /// depth ahead of the hips).</summary>
        static SeenPunch Throw(string what, bool fromChin, out PunchShape shape, params (float x, float y, float z, float seconds)[] way)
        {
            var p = Standing();
            if (fromChin) { p.Move(ChinL, ChinR, 0.5f); p.Hold(0.5f); }
            p.Seen.Clear();
            shape = default;
            int seen = 0;
            var now = new PunchShape();
            foreach (var w in way)
                p.Move(p.Left, new Vector3(w.x, w.y, w.z), w.seconds, (_, __) =>
                {
                    if (p.Seen.Count == 0) return;
                    if (seen == 0) now = new PunchShape { Kind = p.Seen[0].Kind, Body = p.Seen[0].Body, Round = p.Seen[0].Round };
                    if (++seen <= 4) now = p.Reader.Now(1, now.Kind, now.Body);
                });
            shape = now;
            Assert.AreEqual(1, p.Seen.Count, $"{what}, from the {(fromChin ? "chin" : "belly")}: read, once");
            return p.Seen[0];
        }

        [Test]
        public void TheSixPunches_FromTheChin_AndFromTheBelly_EachReadAsItself()
        {
            foreach (bool chin in new[] { true, false })
            {
                void Is(string what, PunchKind kind, bool body, params (float, float, float, float)[] way)
                {
                    Throw(what, chin, out var shape, way);
                    Assert.AreEqual(kind, shape.Kind, $"{what}, from the {(chin ? "chin" : "belly")}");
                    Assert.AreEqual(body, shape.Body, $"{what}: at the body");
                }
                Is("a straight at the head", PunchKind.Straight, false, (0.1f, 0.22f, 1.15f, 0.25f));
                Is("a straight at the body", PunchKind.BodyJab, true, (0.02f, -0.3f, 1.15f, 0.25f));
                Is("a swing at the head", PunchKind.Hook, false, (0.8f, -0.05f, 0.45f, 0.3f), (-0.3f, 0.12f, 0.9f, 0.25f));
                Is("a swing at the body", PunchKind.Hook, true, (0.8f, -0.42f, 0.4f, 0.3f), (-0.3f, -0.4f, 0.9f, 0.25f));
                Is("an uppercut at the chin", PunchKind.Uppercut, false, (0.35f, -0.72f, 0.4f, 0.25f), (0.05f, 0.45f, 0.8f, 0.25f));
                Is("an uppercut at the body", PunchKind.Uppercut, true, (0.4f, -0.8f, 0.35f, 0.25f), (0.08f, -0.2f, 0.75f, 0.2f));
            }
        }

        [Test]
        public void AFastSwing_CrossingATorsoLengthBetweenTwoPictures_IsRead_AndItsGloveGoesAlong()
        {
            // as recorded at 98.1 s: 1.0 out, then the middle in the next picture; such a step was taken for the pose model's mistake
            var p = Standing();
            p.Move(BellyL, new Vector3(1f, -0.15f, 0.4f), 0.35f);
            p.Hold(0.1f);
            p.Seen.Clear();
            foreach (var at in new[] { new Vector3(0.95f, -0.08f, 0.6f), new Vector3(0.1f, 0.15f, 0.85f), new Vector3(-0.45f, 0.25f, 0.9f) })
            {
                p.Right = at;
                p.Sample();
            }
            Assert.AreEqual(1, p.Seen.Count);
            Assert.AreEqual(PunchKind.Hook, p.Seen[0].Kind);
            Assert.Less(p.Reader.Right.Place.x, -0.3f, "where the hand is, not waiting out at the side");
        }

        [Test]
        public void ABlurredSwing_IsToldByItsTwoEnds_EitherHand()
        {
            // the hand surely out wide, a picture or two it's unsure of (it slides toward the elbow), then surely across
            foreach (int side in new[] { -1, 1 })
                foreach (int blurred in new[] { 1, 2, 3 })
                {
                    var p = Standing();
                    Vector3 Mine(float x, float y, float z) => new Vector3(x * side, y, z);
                    void Set(Vector3 at) { if (side < 0) p.Left = at; else p.Right = at; }
                    var wide = Mine(0.95f, -0.1f, 0.4f);
                    if (side < 0) p.Move(wide, BellyR, 0.35f); else p.Move(BellyL, wide, 0.35f);
                    p.Seen.Clear();
                    for (int i = 0; i < blurred; i++)
                    {
                        p.Visible = 0.4f;
                        Set(Mine(0.75f - 0.15f * i, -0.3f, 0.3f));
                        p.Sample();
                    }
                    p.Visible = 1f;
                    foreach (float x in new[] { 0.1f, -0.3f, -0.45f }) { Set(Mine(x, 0.15f, 0.85f)); p.Sample(); }
                    p.Hold(0.3f);
                    Assert.AreEqual(1, p.Seen.Count, $"side {side}, {blurred} blurred");
                    Assert.AreEqual(side, p.Seen[0].Side);
                    Assert.AreEqual(PunchKind.Hook, p.Seen[0].Kind);
                }
        }

        [Test]
        public void WhereAPunchEnds_TheDepthFlickering_IsNoSecondOne()
        {
            // as the user's bout of 2026-12-17 had it ten times: across the body after a swing, over the head after an uppercut
            foreach (var end in new[] { new Vector3(-0.38f, 0.35f, 0.8f), new Vector3(0.06f, 0.6f, 0.7f) })
            {
                var p = Standing();
                p.Move(BellyL, end.x < 0f ? new Vector3(0.95f, -0.1f, 0.4f) : new Vector3(0.45f, -0.85f, 0.2f), 0.35f);
                p.Seen.Clear();
                p.Move(BellyL, end, 0.22f);
                for (int i = 0; i < 14; i++)
                {
                    p.Right = end + new Vector3(0.015f * (i % 3), -0.02f * (i % 4), i % 6 < 3 ? -0.65f : 0.1f);
                    p.Sample();
                }
                Assert.AreEqual(1, p.Seen.Count, $"ending at {end}");
                // home, and the next one counts
                p.Move(BellyL, BellyR, 0.3f);
                p.Hold(0.15f);
                p.Move(BellyL, new Vector3(-0.3f, 0.3f, 0.9f), 0.3f);
                Assert.AreEqual(2, p.Seen.Count);
            }
        }

        // ---- fighting freely (the user's two bouts of 2026-12-17: "some movements not being translated that well into punches")

        static Vector3 Mine(int side, float x, float y, float z) => new Vector3(x * side, y, z);

        /// <summary>One hand to a place, the other where it is.</summary>
        static void Go(Person p, int side, Vector3 to, float seconds)
        {
            if (side < 0) p.Move(to, p.Right, seconds); else p.Move(p.Left, to, seconds);
        }

        [Test]
        public void AHandHeldAcrossTheMiddle_PunchesFromThere_EitherHand_AlsoWithoutAPunchBefore()
        {
            // theirs at 14:10:45: four left ones within two seconds from (0.18 .. 0.30, -0.35 .. -0.40), each refused: "from where a punch ends"
            foreach (int side in new[] { -1, 1 })
                foreach (float x in new[] { -0.18f, -0.3f })
                {
                    var p = Standing();
                    Go(p, side, Mine(side, x, -0.38f, 0.35f), 0.5f);
                    p.Hold(1.5f);
                    p.Seen.Clear();
                    Go(p, side, Mine(side, 0.02f, 0.2f, 0.95f), 0.27f);
                    Assert.AreEqual(1, p.Seen.Count, $"side {side} from {x}");
                    Assert.AreEqual(side, p.Seen[0].Side);
                }
        }

        [Test]
        public void ButSlidingHomeFromAcross_IsNone_RightAfterASwingOrLongAfterIt()
        {
            foreach (float wait in new[] { 0.15f, 0.5f, 1.5f })
            {
                var p = Standing();
                Go(p, 1, new Vector3(0.95f, -0.1f, 0.4f), 0.4f);
                Go(p, 1, new Vector3(-0.4f, 0f, 0.8f), 0.22f);
                p.Hold(wait);
                int before = p.Seen.Count;
                Assert.AreEqual(1, before);
                Go(p, 1, new Vector3(0.35f, -0.1f, 0.6f), 0.25f);
                p.Hold(0.3f);
                Assert.AreEqual(before, p.Seen.Count, $"{wait} s after");
            }
        }

        [Test]
        public void PunchingWhileSteppingAside_IsRead()
        {
            // 24 of theirs were refused as "dodging": people punch while they move
            foreach (int side in new[] { -1, 1 })
                foreach (float way in new[] { -1f, 1f })
                {
                    var p = Standing();
                    var from = side < 0 ? p.Left : p.Right;
                    var to = Mine(side, -0.1f, 0.25f, 0.95f);
                    for (int i = 1; i <= 10; i++)
                    {
                        float u = i / 10f;
                        p.Lean = way * 0.6f * u;
                        if (side < 0) p.Left = Vector3.Lerp(from, to, u * u * (3f - 2f * u)); else p.Right = Vector3.Lerp(from, to, u * u * (3f - 2f * u));
                        p.Sample();
                    }
                    Assert.AreEqual(1, p.Seen.Count, $"side {side}, stepping {way}");
                    Assert.AreEqual(side, p.Seen[0].Side);
                }
        }

        [Test]
        public void AfterASwing_TheMiddleFlickeringInTheDepth_IsNoSecondOne_AndAStraightIsNoSwing()
        {
            // theirs at 106.98 s: from (-0.05,-0.03,-0.29) to (0.05,0.05,0.71), 0.3 s after a swing, read as a swing
            var p = Standing();
            Go(p, 1, new Vector3(0.95f, -0.1f, 0.4f), 0.4f);
            p.Seen.Clear();
            Go(p, 1, new Vector3(-0.02f, 0f, 0.7f), 0.2f);
            Assert.AreEqual(1, p.Seen.Count);
            for (int i = 0; i < 12; i++)
            {
                p.Right = new Vector3(-0.04f + 0.008f * i, -0.03f, i % 6 < 3 ? -0.3f : 0.7f);
                p.Sample();
            }
            Assert.AreEqual(1, p.Seen.Count, "in the depth only");

            // it comes back a little and goes straight out: not the last one's drawing back again
            p = Standing();
            Go(p, 1, new Vector3(0.95f, -0.1f, 0.4f), 0.4f);
            p.Seen.Clear();
            Go(p, 1, new Vector3(0.2f, 0.05f, 0.9f), 0.14f);
            Go(p, 1, new Vector3(0.25f, -0.35f, 0.35f), 0.17f);
            Go(p, 1, new Vector3(0.0f, 0.2f, 1.0f), 0.2f);
            Assert.AreEqual(2, p.Seen.Count);
            Assert.AreEqual(PunchKind.Straight, p.Reader.Now(1, p.Seen[1].Kind, p.Seen[1].Body).Kind);
        }

        [Test]
        public void AHandSeenBeforeTheBody_FlippingBehindIt_IsNoPunch()
        {
            foreach (var at in new[] { new Vector3(0.1f, -0.3f, 0.5f), new Vector3(0.3f, -0.15f, 0.6f), new Vector3(-0.05f, 0.1f, 0.6f) })
            {
                var p = Standing();
                Go(p, 1, at, 0.8f);
                p.Hold(0.6f);
                p.Seen.Clear();
                for (int i = 0; i < 30; i++)
                {
                    p.Right = at + new Vector3(0.03f * (i % 2), 0.04f * (i % 3), i % 8 < 3 ? -0.9f : 0f);
                    p.Sample();
                }
                Assert.AreEqual(0, p.Seen.Count, $"at {at}");
            }
        }

        [Test]
        public void ButSomebodyWhoseHandsAllSitFurtherBack_JabsFromThere()
        {
            // the bouts of 14:37-14:56: hands held at the face, their depth -0.2 .. -0.6 all the time, jabs from there
            foreach (int side in new[] { -1, 1 })
            {
                var p = Standing();
                Vector3 l = new Vector3(-0.27f, 0.2f, -0.4f), r = new Vector3(0.2f, 0.15f, -0.4f);
                p.Move(l, r, 0.6f);
                p.Hold(0.6f);
                p.Seen.Clear();
                for (int i = 0; i < 3; i++)
                {
                    Go(p, side, (side < 0 ? l : r) + new Vector3(-0.03f * side, 0.1f, 0.75f), 0.15f);
                    Go(p, side, side < 0 ? l : r, 0.2f);
                    p.Hold(0.4f);
                }
                Assert.AreEqual(3, p.Seen.Count, $"side {side}, refused:{p.Refused}");
            }
        }

        [Test]
        public void BothHandsUpToTheChin_Quickly_OneALittleAfterTheOther_AreNoPunches()
        {
            foreach (float seconds in new[] { 0.2f, 0.3f, 0.45f })
                foreach (int late in new[] { -1, 0, 1 })
                {
                    var p = Standing();
                    int n = Mathf.RoundToInt(seconds * Fps);
                    float Along(int i) { float u = Mathf.Clamp01(i / (float)n); return u * u * (3f - 2f * u); }
                    for (int i = 1; i <= n + 2; i++)
                    {
                        p.Left = Vector3.Lerp(BellyL, ChinL, Along(i - Mathf.Max(0, late)));
                        p.Right = Vector3.Lerp(BellyR, ChinR, Along(i + Mathf.Min(0, late)));
                        p.Sample();
                    }
                    p.Hold(0.3f);
                    Assert.AreEqual(0, p.Seen.Count, $"in {seconds} s, {late}");
                }
        }

        [Test]
        public void FromTheHips_AStraightAtTheBody_IsNoUppercut_AndAnUppercutStaysOne()
        {
            // they let their hands hang between punches: 43 punches of two bouts were "uppercuts to the body", half of the left ones going ahead more than up
            var hip = new Vector3(0.42f, -0.82f, 0.2f);
            foreach (bool up in new[] { false, true })
            {
                var p = Standing();
                p.Move(BellyL, hip, 0.5f);
                p.Hold(0.3f);
                p.Seen.Clear();
                var now = new PunchShape();
                int seen = 0;
                p.Move(BellyL, up ? new Vector3(0.1f, 0.3f, 0.7f) : new Vector3(0.05f, -0.3f, 1.05f), 0.28f, (_, __) =>
                {
                    if (p.Seen.Count == 0) return;
                    if (seen == 0) now = new PunchShape { Kind = p.Seen[0].Kind, Body = p.Seen[0].Body };
                    if (++seen <= 4) now = p.Reader.Now(1, now.Kind, now.Body);
                });
                Assert.AreEqual(1, p.Seen.Count);
                Assert.AreEqual(up ? PunchKind.Uppercut : PunchKind.BodyJab, now.Kind);
                Assert.AreEqual(!up, now.Body);
            }
        }

        [Test]
        public void ADoubtfulPunch_IsLight_UntilTheHandHasShownIt()
        {
            // a slow hand that really goes there: a tap, where it was nothing
            var p = Standing();
            float most = 0f;
            p.Move(BellyL, new Vector3(0.1f, 0.0f, 0.75f), 0.5f, (_, __) => { if (p.Seen.Count > 0) most = Mathf.Max(most, p.Reader.Force(1)); });
            Assert.AreEqual(1, p.Seen.Count);
            Assert.Less(most, 0.3f);

            // out of a held cross, hard: light as it's first seen, hard once it has gone its way
            p = Standing();
            Go(p, 1, new Vector3(-0.25f, -0.45f, 0.35f), 0.5f);
            p.Hold(1.5f);
            p.Seen.Clear();
            Go(p, 1, new Vector3(0.0f, 0.4f, 1.0f), 0.22f);
            Assert.AreEqual(1, p.Seen.Count);
            Assert.Less(p.Seen[0].Strength, 0.25f);
            Assert.Greater(p.Reader.Force(1), 0.5f);
        }

        [Test]
        public void AOneTwo_BothAreRead_TheTwoHasItsOwnStrength()
        {
            var p = Standing();
            p.Move(new Vector3(0.25f, 0.25f, 0.95f), BellyR, 0.22f);
            p.Move(new Vector3(0.0f, 0.0f, 0.6f), new Vector3(0.2f, -0.15f, 0.6f), 0.13f);
            p.Move(BellyL, new Vector3(-0.2f, 0.3f, 1f), 0.2f);
            Assert.AreEqual(2, p.Seen.Count);
            Assert.AreEqual(-1, p.Seen[0].Side);
            Assert.AreEqual(1, p.Seen[1].Side);
        }

        [Test]
        public void QuickOnesFromAChinGuard_StraightAtTheTV_HandAfterHand_AreAllRead()
        {
            // (the scripted boxer's flurry: straight at the TV a hand hardly moves in the picture, and every second one was "with the other's")
            var p = Standing();
            p.Move(ChinL, ChinR, 0.5f);
            p.Hold(0.4f);
            p.Seen.Clear();
            for (int i = 0; i < 6; i++)
            {
                bool left = i % 2 == 0;
                var mine = left ? ChinL : ChinR;
                var outTo = mine + new Vector3(0f, 0.12f, 0.7f);
                p.Move(left ? outTo : ChinL, left ? ChinR : outTo, 0.14f);
                p.Move(ChinL, ChinR, 0.16f);
            }
            Assert.AreEqual(6, p.Seen.Count);
            for (int i = 0; i < 6; i++) Assert.AreEqual(i % 2 == 0 ? -1 : 1, p.Seen[i].Side);
        }

        [Test]
        public void ARushThatWasNoPunch_SaysWhyNot()
        {
            var p = Standing();
            p.Move(ChinL, ChinR, 0.3f);     // both hands up into the guard
            var why = new List<string>();
            for (int i = 0; i < 15; i++) { p.Sample(); foreach (var m in p.Reader.NearMisses) why.Add(m.Why); }
            Assert.AreEqual(0, p.Seen.Count);
            CollectionAssert.IsNotEmpty(why);
        }

        [Test]
        public void AnIdleHand_ThePoseModelIsUnsureOf_JumpingForward_IsNoPunch()
        {
            // as recorded at 98.3 s: the hand behind the turned body, seen at the hip, then for a moment before the chest
            foreach (float visible in new[] { 0.35f, 0.45f })
            {
                var p = Standing();
                for (int i = 0; i < 12; i++)
                {
                    p.Visible = visible;
                    p.Left = i % 5 == 3 ? new Vector3(-0.45f, -0.1f, 0.6f) : new Vector3(-0.32f, -0.6f, 0.3f);
                    p.Sample();
                }
                Assert.AreEqual(0, p.Seen.Count, $"visibility {visible}");
            }
            // and one it's sure of that springs out of rest for a picture
            var q = Standing();
            for (int i = 0; i < 12; i++)
            {
                q.Left = i % 5 == 3 ? new Vector3(-0.42f, -0.02f, 0.5f) : BellyL;
                q.Sample();
            }
            Assert.AreEqual(0, q.Seen.Count, "there and back within a picture");
        }

        [Test]
        public void ABodyPunch_GoesStraightInFromLow()
        {
            // as recorded: from before the belly inwards and ahead, seen while it's still low; one at the face swings out and up
            var p = Standing();
            p.Move(BellyL, new Vector3(-0.1f, -0.15f, 0.9f), 0.3f);
            Assert.AreEqual(1, p.Seen.Count);
            Assert.AreEqual(PunchKind.BodyJab, p.Seen[0].Kind);
            Assert.IsTrue(p.Seen[0].Body);
            Assert.IsTrue(p.Reader.Now(1, PunchKind.BodyJab, true).Body, "all the way");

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
        public void EachPunch_IsAsHardAsItself_NotAsTheHardestBeforeIt()
        {
            // the user's bouts of 2026-12-17: one hard punch, and every later one of that hand was full strength (172 of 228)
            float Force(Person p, float seconds)
            {
                int before = p.Seen.Count;
                float force = 0f;
                p.Move(BellyL, new Vector3(-0.3f, 0.3f, 0.9f), seconds, (_, __) => { if (p.Seen.Count > before) force = p.Reader.Force(1); });
                Assert.AreEqual(before + 1, p.Seen.Count);
                p.Hold(0.2f);
                p.Move(BellyL, BellyR, 0.35f);
                p.Hold(0.4f);
                return force;
            }
            var fresh = Force(Standing(), 0.45f);
            var boxer = Standing();
            float hard = Force(boxer, 0.2f), soft = Force(boxer, 0.45f), again = Force(boxer, 0.2f);
            Assert.AreEqual(fresh, soft, 0.1f, "a soft one after a hard one is soft");
            Assert.Greater(hard, soft + 0.3f);
            Assert.AreEqual(hard, again, 0.1f);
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
