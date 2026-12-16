using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Ring.Tests
{
    /// <summary>A person's free gloves in the fight (docs/wii-boxing.md "The free gloves"): where the hand is, the glove is;
    /// a punch goes where the hand goes, not where it set off; it always flies; gloves stop what meets them.</summary>
    public class RingFreeHandsTests
    {
        static RingFight Fight(Vector3 theirGuard)
        {
            var fight = new RingFight();
            fight.Fighters[0].Free = true;
            fight.Fighters[0].Input = FighterInput.Guard(RingRules.LowHold);
            fight.Fighters[1].Input = FighterInput.Guard(theirGuard);
            fight.Settle();
            return fight;
        }

        /// <summary>The right hand punches, going to this height within <paramref name="seconds"/>; the first thing it did.</summary>
        static FightEvent Punch(RingFight fight, float toY, float toX = 0f, PunchKind kind = PunchKind.Straight, float strength = 0.7f,
            float seconds = 0.08f)
        {
            var me = fight.Fighters[0];
            var from = me.Input.RightHeld;
            Assert.IsTrue(fight.Punch(0, 1, kind, strength));
            for (int i = 1; i < 60; i++)
            {
                me.Input.RightHeld = Vector3.Lerp(from, new Vector3(toX, toY, 0.4f), i / 60f / seconds);
                fight.Step(RingRules.Frame);
                foreach (var e in fight.Events)
                    if (e.Fighter == 0 && e.Kind != FightEventKind.Thrown) return e;
            }
            Assert.Fail("nothing came of it");
            return default;
        }

        [Test]
        public void APunch_FromTheBelly_LandsWhereTheHandGoes()
        {
            var up = Punch(Fight(RingRules.HandsDown), 0.2f);
            Assert.AreEqual(FightEventKind.Landed, up.Kind);
            Assert.IsFalse(up.Body, "up to the face, though it set off at the waist");
            var low = Punch(Fight(RingRules.HandsDown), -0.25f, kind: PunchKind.BodyJab);
            Assert.AreEqual(FightEventKind.Landed, low.Kind);
            Assert.IsTrue(low.Body, "a hand that stays low hits the body");
        }

        [Test]
        public void EndingWellAcrossTheBody_AsRealPunchesDo_ItStillLands()
        {
            foreach (float x in new[] { -0.28f, -0.15f, 0.2f })
                Assert.AreEqual(FightEventKind.Landed, Punch(Fight(RingRules.HandsDown), 0.2f, x).Kind, $"ending at {x}");
        }

        [Test]
        public void EveryGuard_HasItsHole()
        {
            // what stops what: gloves before the face, at the cheeks, low; a hook goes round the first, a straight between the second
            var table = new (GuardShape guard, PunchKind kind, bool lands)[]
            {
                (GuardShape.Front, PunchKind.Straight, false), (GuardShape.Front, PunchKind.Hook, true), (GuardShape.Front, PunchKind.BodyJab, true),
                (GuardShape.Cheeks, PunchKind.Straight, true), (GuardShape.Cheeks, PunchKind.Hook, false), (GuardShape.Cheeks, PunchKind.BodyJab, true),
                (GuardShape.Low, PunchKind.Straight, true), (GuardShape.Low, PunchKind.Hook, true), (GuardShape.Low, PunchKind.BodyJab, false),
                (GuardShape.Front, PunchKind.Uppercut, true), (GuardShape.Cheeks, PunchKind.Uppercut, true), (GuardShape.Low, PunchKind.Uppercut, true),
            };
            foreach (var (guard, kind, lands) in table)
                foreach (float strength in new[] { 0.3f, 1f })
                foreach (float endX in new[] { -0.2f, 0.15f })
                {
                    var e = Punch(Fight(RingRules.HandOf(guard)), kind == PunchKind.BodyJab ? -0.25f : 0.2f, endX, kind, strength);
                    Assert.AreEqual(lands ? FightEventKind.Landed : FightEventKind.Blocked, e.Kind, $"{kind} {strength} at {guard}, the hand ending at {endX}");
                    if (lands) Assert.AreEqual(kind == PunchKind.BodyJab, e.Body, $"{kind} at {guard}");
                }
        }

        [Test]
        public void AHook_GoesWideRound_AStraight_StraightAhead()
        {
            float Widest(PunchKind kind)
            {
                var fight = Fight(RingRules.HandsDown);
                var me = fight.Fighters[0];
                me.Input.RightHeld = new Vector3(0.2f, 0.1f, 0.3f);
                fight.Settle();
                fight.Punch(0, 1, kind, 0.4f);
                float widest = 0f;
                for (int i = 0; i < 30 && me.Right.State == PunchState.Out; i++)
                {
                    me.Input.RightHeld = new Vector3(0.2f - i * 0.03f, 0.15f, 0.35f);  // the hand sweeps across
                    fight.Step(RingRules.Frame);
                    if (me.Right.Position.z > 0.7f) widest = Mathf.Max(widest, me.Right.Position.x);
                }
                return widest;
            }
            Assert.Greater(Widest(PunchKind.Hook), 0.25f);
            Assert.Less(Widest(PunchKind.Straight), 0.1f);
        }

        [Test]
        public void AHit_ThrowsTheBody_TheWayThePunchWent_HarderTheFurther_AndItSwingsBack()
        {
            Vector3 Thrown(PunchKind kind, float strength, out Fighter them, out RingFight fight)
            {
                fight = Fight(RingRules.HandsDown);
                Punch(fight, 0.2f, 0f, kind, strength);
                them = fight.Fighters[1];
                var most = Vector3.zero;
                for (int i = 0; i < 90; i++)
                {
                    fight.Step(RingRules.Frame);
                    if (them.HeadOff.magnitude > most.magnitude) most = them.HeadOff;
                }
                return most;
            }
            var light = Thrown(PunchKind.Straight, 0.3f, out _, out _);
            var hard = Thrown(PunchKind.Straight, 1f, out _, out _);
            var hook = Thrown(PunchKind.Hook, 0.6f, out var them2, out var after);
            Assert.Less(light.z, -0.04f, "back");
            Assert.Less(hard.z, light.z - 0.02f, "further");
            Assert.Greater(hook.x, 0.12f, "the right hand's hook: across to its own right, the picture's left");
            Assert.Greater(hook.x, -hook.z);
            for (int i = 0; i < 120; i++) after.Step(RingRules.Frame);
            Assert.Less(them2.HeadOff.magnitude, 0.02f, "and it has swung back");
        }

        [Test]
        public void ItsGloves_FlyUp_WhenItsHit_AndCoverNothingForAMoment()
        {
            var fight = Fight(RingRules.HandOf(GuardShape.Front));
            Assert.AreEqual(FightEventKind.Landed, Punch(fight, 0.2f, 0f, PunchKind.Hook).Kind, "round them");
            fight.Fighters[0].Input.RightHeld = new Vector3(0.1f, 0.15f, 0.3f);
            fight.Punch(0, -1, PunchKind.Straight, 0.8f);
            FightEvent? did = null;
            for (int i = 0; i < 20 && did == null; i++)
            {
                fight.Step(RingRules.Frame);
                foreach (var e in fight.Events) if (e.Side == -1 && e.Kind != FightEventKind.Thrown) did = e;
            }
            Assert.AreEqual(FightEventKind.Landed, did?.Kind, "the other hand, at once: where a moment ago it would have been stopped");
            Assert.IsTrue(did.Value.InCombo);
        }

        [Test]
        public void ABigHit_SlowsTheBout_ACounterAllButStopsIt_YourHandsGoOn()
        {
            float Slowest(bool counter, out float handMoved)
            {
                var fight = Fight(counter ? RingRules.HighGuard : RingRules.HandsDown);
                if (counter)
                {
                    Assert.IsTrue(fight.Throw(1, 1, Jolt.Big, 0.5f));
                    while (fight.Fighters[1].Right.Progress < 0.6f) fight.Step(RingRules.Frame);
                }
                var hit = Punch(fight, 0.2f, 0f, PunchKind.Hook, 1f, 0.05f);
                Assert.AreEqual(counter ? HitClass.Counter : HitClass.Big, hit.Class);
                float slowest = 1f;
                handMoved = 0f;
                for (int i = 0; i < 40; i++)
                {
                    var me = fight.Fighters[0];
                    me.Input.LeftHeld = new Vector3(-0.2f, -0.2f + i * 0.01f, 0.3f);
                    float y = me.Left.Position.y;
                    fight.Step(RingRules.Frame);
                    slowest = Mathf.Min(slowest, fight.TimeScale);
                    if (fight.TimeScale < 0.6f) handMoved = Mathf.Max(handMoved, me.Left.Position.y - y);
                }
                for (int i = 0; i < 30; i++) fight.Step(RingRules.Frame);
                Assert.AreEqual(1f, fight.TimeScale);
                return slowest;
            }
            Assert.AreEqual(0.5f, Slowest(false, out float moved), 0.01f, "Wii's half speed");
            Assert.Greater(moved, 0.005f, "your gloves stay your hands");
            Assert.AreEqual(0.05f, Slowest(true, out moved), 0.01f, "Wii's 5 %");
            Assert.Greater(moved, 0.005f);
        }

        [Test]
        public void AfterItMissedYou_OrHitYourGloves_YourPunchIsACounter_UntilItsGloveIsHome()
        {
            var fight = Fight(RingRules.HighGuard);
            fight.Fighters[0].Input.Lean = 0.3f;
            fight.Settle();
            Assert.IsTrue(fight.Throw(1, 1, Jolt.Normal, 0.5f));
            while (fight.Fighters[1].Right.State != PunchState.Back) fight.Step(RingRules.Frame);
            var hit = Punch(fight, 0.2f);
            Assert.AreEqual(HitClass.Counter, hit.Class);
            Assert.Greater(hit.Damage, 4f);
        }

        [Test]
        public void Ducking_APunchAtTheFace_GoesOver_ALowOneStillHits()
        {
            FightEventKind Theirs(float down, float height)
            {
                var fight = Fight(new Vector3(0.09f, height, 0.28f));
                fight.Fighters[0].Input = FighterInput.Guard(RingRules.HandsDown);
                fight.Fighters[0].Input.Down = down;
                fight.Settle();
                for (int i = 0; i < 20; i++) fight.Step(RingRules.Frame);
                Assert.IsTrue(fight.Throw(1, 1, Jolt.Normal, 0.6f));
                for (int i = 0; i < 60; i++)
                {
                    fight.Step(RingRules.Frame);
                    foreach (var e in fight.Events)
                        if (e.Fighter == 1 && e.Kind != FightEventKind.Thrown) return e.Kind;
                }
                return FightEventKind.Thrown;
            }
            Assert.AreEqual(FightEventKind.Landed, Theirs(0f, 0.15f));
            Assert.AreEqual(FightEventKind.Landed, Theirs(0.08f, 0.15f), "a little isn't enough");
            Assert.AreEqual(FightEventKind.Missed, Theirs(0.3f, 0.15f));
            Assert.AreEqual(FightEventKind.Landed, Theirs(0.3f, -0.17f), "one at the body meets the head down there");
        }

        [Test]
        public void ItsPunchDrawnBack_ShrugsOffALightHit_NotABigOne()
        {
            bool Stopped(PunchKind kind, float strength)
            {
                var fight = Fight(RingRules.HandsDown);
                fight.Fighters[1].Committed = true;
                Punch(fight, 0.2f, 0f, kind, strength);
                return fight.Fighters[1].StunLeft > 0f;
            }
            Assert.IsFalse(Stopped(PunchKind.Straight, 0.8f));
            Assert.IsTrue(Stopped(PunchKind.Hook, 0.8f));
        }

        [Test]
        public void ADodge_AfterItWasThrown_IsAMiss()
        {
            var fight = Fight(RingRules.HandsDown);
            fight.Fighters[0].Input.RightHeld = new Vector3(0.05f, 0.2f, 0.3f);
            fight.Settle();
            Assert.IsTrue(fight.Punch(0, 1, PunchKind.Straight, 0.3f));
            fight.Fighters[1].Lean = fight.Fighters[1].Input.Lean = 0.3f;
            for (int i = 0; i < 30; i++)
            {
                fight.Step(RingRules.Frame);
                if (fight.Events.Any(e => e.Kind == FightEventKind.Landed)) Assert.Fail("it landed on a head that wasn't there");
                if (fight.Events.Any(e => e.Kind == FightEventKind.Missed)) return;
            }
            Assert.Fail("neither");
        }

        [Test]
        public void EveryPunchFlies_OneAfterTheOther_EitherHand()
        {
            var fight = Fight(RingRules.HandsDown);
            int flew = 0;
            for (int i = 0; i < 8; i++)
            {
                if (fight.Punch(0, i % 2 == 0 ? 1 : -1, PunchKind.Straight, 0.3f)) flew++;
                fight.Step(0.2f);
            }
            Assert.AreEqual(8, flew, "five a second");
            Assert.IsTrue(fight.Punch(0, 1, PunchKind.Straight, 0.3f));
            Assert.IsTrue(fight.Punch(0, -1, PunchKind.Straight, 0.3f), "both at once too: one doesn't stop the other");
            fight.Step(RingRules.Frame);
            Assert.AreEqual(PunchState.Out, fight.Fighters[0].Right.State);
            Assert.AreEqual(PunchState.Out, fight.Fighters[0].Left.State);
        }

        [Test]
        public void AFreeGlove_IsWhereItsHandIs_AlsoRightAfterAPunch()
        {
            var fight = Fight(RingRules.HandsDown);
            Punch(fight, 0.2f);
            var me = fight.Fighters[0];
            for (int i = 0; i < 24; i++)
            {
                me.Input.RightHeld = new Vector3(0.3f * Mathf.Sin(i * 0.4f), 0.1f, 0.3f);
                fight.Step(RingRules.Frame);
            }
            Assert.Less(Vector3.Distance(me.Right.Position, me.RestOf(1)), 0.005f);
        }

        [Test]
        public void APersonsGloves_StopWhatMeetsThem_TheOtherOneAlsoWhileOnePunches()
        {
            FightEvent Theirs(Vector3 left, Vector3 right, bool punching)
            {
                var fight = Fight(RingRules.HighGuard);
                var me = fight.Fighters[0];
                me.Input = FighterInput.Guard(left, right);
                fight.Settle();
                Assert.IsTrue(fight.Throw(1, 1, Jolt.Normal, 1f));
                if (punching) Assert.IsTrue(fight.Punch(0, -1, PunchKind.Straight, 0.2f));
                for (int i = 0; i < 40; i++)
                {
                    fight.Step(RingRules.Frame);
                    foreach (var e in fight.Events)
                        if (e.Fighter == 1 && e.Kind != FightEventKind.Thrown) return e;
                }
                return default;
            }
            var chinL = new Vector3(-0.09f, 0.16f, 0.32f);
            var chinR = new Vector3(0.07f, 0.16f, 0.32f);
            var downL = new Vector3(-0.24f, -0.3f, 0.2f);
            var downR = new Vector3(0.24f, -0.3f, 0.2f);
            Assert.AreEqual(FightEventKind.Blocked, Theirs(chinL, chinR, false).Kind, "hands at the chin");
            Assert.AreEqual(FightEventKind.Landed, Theirs(downL, downR, false).Kind, "hands hanging");
            Assert.AreEqual(FightEventKind.Blocked, Theirs(downL, new Vector3(0.02f, 0.16f, 0.32f), true).Kind, "one before the face, the other punching");
        }

        [Test]
        public void AHandGettingQuicker_OnItsWay_HitsHarder()
        {
            float Loss(bool press)
            {
                var fight = Fight(RingRules.HandsDown);
                fight.Punch(0, 1, PunchKind.Straight, 0.3f);
                fight.Fighters[0].Input.RightHeld = new Vector3(0f, 0.2f, 0.4f);
                if (press) fight.Press(0, 1, 0.9f);
                fight.Step(0.4f);
                return 1f - fight.Fighters[1].Health;
            }
            Assert.Greater(Loss(true), Loss(false) * 2f);
        }
    }
}
