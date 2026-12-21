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

        static (FightEvent met, float widest, float lowest, float across, float up) Fly(PunchShape shape, PunchShape? then = null, int thenAt = 2)
        {
            var fight = Fight(RingRules.HandsDown);
            var me = fight.Fighters[0];
            me.Input.RightHeld = new Vector3(0.2f, -0.1f, 0.3f);
            fight.Settle();
            Assert.IsTrue(fight.Punch(0, 1, shape, 0.7f));
            FightEvent met = default;
            float widest = 0f, lowest = 9f, across = 0f, up = 0f;
            var at = Vector3.zero;
            for (int i = 0; i < 30; i++)
            {
                if (then.HasValue && i >= thenAt) fight.Press(0, 1, 0.7f, then);
                var before = me.Right.Position;
                fight.Step(RingRules.Frame);
                var now = me.Right.Position;
                if (me.Right.State == PunchState.Out) Assert.Less((now - before).magnitude, 0.3f, "no jumps on the way, whatever it turns into");
                widest = Mathf.Max(widest, now.x);
                lowest = Mathf.Min(lowest, now.y);
                foreach (var e in fight.Events)
                    if (met.Kind == FightEventKind.Thrown && e.Fighter == 0 && e.Kind != FightEventKind.Thrown) { met = e; at = now; }
                if (met.Kind != FightEventKind.Thrown && me.Right.State == PunchState.OnTarget)
                {
                    across = Mathf.Min(across, now.x - at.x);
                    up = Mathf.Max(up, now.y - at.y);
                }
            }
            return (met, widest, lowest, across, up);
        }

        [Test]
        public void TheSixPunches_EachGoItsOwnWay_LandWhereItGoes_AndOnPast()
        {
            foreach (bool body in new[] { false, true })
            {
                var straight = Fly(new PunchShape { Kind = body ? PunchKind.BodyJab : PunchKind.Straight, Body = body });
                var swing = Fly(new PunchShape { Kind = PunchKind.Hook, Body = body, Round = 0.8f });
                var up = Fly(new PunchShape { Kind = PunchKind.Uppercut, Body = body });
                foreach (var (name, f) in new[] { ("straight", straight), ("swing", swing), ("uppercut", up) })
                {
                    Assert.AreEqual(FightEventKind.Landed, f.met.Kind, name);
                    Assert.AreEqual(body, f.met.Body, $"{name}: at the {(body ? "body" : "head")}");
                }
                Assert.AreEqual(PunchKind.Hook, swing.met.Punch);
                Assert.AreEqual(PunchKind.Uppercut, up.met.Punch);
                Assert.Greater(swing.widest, straight.widest + 0.12f, "round from its side");
                Assert.Less(up.lowest, RingRules.TorsoLow + 0.06f, "from below");
                Assert.Less(swing.across, body ? -0.1f : -0.2f, "and on across");
                Assert.Greater(up.up, body ? 0.1f : 0.2f, "and on up");
                Assert.Less(straight.up - straight.across, 0.06f, "a straight stops there");
            }
        }

        [Test]
        public void AnUppercutAtTheChin_MeetsTheChin_AlsoOfOneThrownBackAMomentAgo()
        {
            foreach (var first in new[] { PunchKind.Straight, PunchKind.Hook, PunchKind.BodyJab, PunchKind.Uppercut })
                foreach (int wait in new[] { 0, 4, 9, 18 })
                    foreach (float handY in new[] { -0.28f, 0.1f })
                    {
                        var fight = Fight(RingRules.HandsDown);
                        Punch(fight, first == PunchKind.BodyJab ? -0.25f : 0.2f, 0f, first, 1f);
                        for (int i = 0; i < wait; i++) fight.Step(RingRules.Frame);
                        fight.Fighters[0].Input.LeftHeld = new Vector3(-0.1f, handY, 0.3f);
                        Assert.IsTrue(fight.Punch(0, -1, new PunchShape { Kind = PunchKind.Uppercut }, 0.8f));
                        FightEvent met = default;
                        for (int i = 0; i < 40 && met.Kind == FightEventKind.Thrown; i++)
                        {
                            fight.Step(RingRules.Frame);
                            foreach (var e in fight.Events)
                                if (e.Fighter == 0 && e.Side == -1 && e.Kind != FightEventKind.Thrown) met = e;
                        }
                        string when = $"{wait} frames after a {first}, the hand at {handY}";
                        Assert.AreEqual(FightEventKind.Landed, met.Kind, when);
                        Assert.IsFalse(met.Body, when);
                    }
        }

        [Test]
        public void APunchOnItsWay_BendsToWhatTheCameraSeesNext()
        {
            var straight = new PunchShape { Kind = PunchKind.Straight, Round = 0.3f };
            var swing = Fly(straight, new PunchShape { Kind = PunchKind.Hook, Round = 0.7f });
            Assert.AreEqual(PunchKind.Hook, swing.met.Punch);
            Assert.Less(swing.across, -0.15f);
            var low = Fly(straight, new PunchShape { Kind = PunchKind.BodyJab, Body = true });
            Assert.IsTrue(low.met.Body);
            var up = Fly(new PunchShape { Kind = PunchKind.Uppercut, Body = true }, new PunchShape { Kind = PunchKind.Uppercut, Body = false });
            Assert.IsFalse(up.met.Body, "the hand went on up: under the chin");
            Assert.AreEqual(PunchKind.Uppercut, up.met.Punch);
            // too late: the glove is nearly there
            Assert.AreEqual(PunchKind.Straight, Fly(straight, new PunchShape { Kind = PunchKind.Hook, Round = 0.7f }, 7).met.Punch);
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
        public void ATap_ANormalPunch_AndAFullOne_ClearlyDiffer()
        {
            foreach (var kind in new[] { PunchKind.Straight, PunchKind.Hook, PunchKind.Uppercut })
            {
                (float damage, float lost, float thrown) Hit(float strength)
                {
                    var fight = Fight(RingRules.HandsDown);
                    var e = Punch(fight, 0.2f, 0f, kind, strength);
                    var them = fight.Fighters[1];
                    float lost = 1f - them.Health, most = 0f;
                    for (int i = 0; i < 60; i++) { fight.Step(RingRules.Frame); most = Mathf.Max(most, them.HeadOff.magnitude); }
                    return (e.Damage, lost, most);
                }
                var tap = Hit(0.15f);
                var normal = Hit(0.5f);
                var full = Hit(1f);
                System.Console.WriteLine($"{kind}: tap {tap}, normal {normal}, full {full}");
                Assert.Less(tap.lost, normal.lost * 0.4f, $"{kind}: the health it takes");
                Assert.Less(normal.lost, full.lost * 0.6f);
                Assert.Less(tap.thrown, normal.thrown * 0.85f, $"{kind}: how far the head is thrown");
                Assert.Less(normal.thrown, full.thrown * 0.8f);
            }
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

        /// <summary>The other lands one on the person just now (a hook on an open face); slowly, as after a big hit or a counter.</summary>
        static void BeHit(RingFight fight, float speed = 0.6f)
        {
            Assert.IsTrue(fight.Throw(1, 1, Jolt.Big, speed));
            for (int i = 0; i < 90; i++)
            {
                fight.Step(RingRules.Frame);
                if (fight.Events.Any(e => e.Fighter == 1 && e.Kind == FightEventKind.Landed)) return;
            }
            Assert.Fail("it didn't land");
        }

        [Test]
        public void APunchWhileBeingHit_IsThrownAMomentLater_NotLost()
        {
            foreach (int after in new[] { 0, 3, 6 })
            {
                var fight = Fight(RingRules.HighGuard);
                var me = fight.Fighters[0];
                me.Input = FighterInput.Guard(RingRules.HandsDown);
                fight.Settle();
                BeHit(fight);
                for (int i = 0; i < after; i++) fight.Step(RingRules.Frame);
                Assert.Greater(me.StunLeft, 0f);
                Assert.IsTrue(fight.Punch(0, 1, new PunchShape { Kind = PunchKind.Straight }, 0.3f), $"{after} frames after the hit");
                // meanwhile the hand shows what it is: a hard swing
                fight.Press(0, 1, 0.8f, new PunchShape { Kind = PunchKind.Hook, Round = 0.7f });
                int waited = 0;
                while (me.Right.State != PunchState.Out && waited < 60) { fight.Step(RingRules.Frame); waited++; }
                Assert.LessOrEqual(waited, 9, "soon, also while the hit slows the bout: the wait is the person's own time");
                Assert.AreEqual(PunchKind.Hook, me.Right.Kind);
                Assert.AreEqual(0.8f, me.Right.Strength, 1e-3f);
                FightEvent? did = null;
                for (int i = 0; i < 40 && did == null; i++) { fight.Step(RingRules.Frame); foreach (var e in fight.Events) if (e.Fighter == 0 && e.Kind != FightEventKind.Thrown) did = e; }
                Assert.IsTrue(did.HasValue, "and it arrives");
            }
        }

        [Test]
        public void InThePauses_TheGloveStillFlies_AndNothingCounts()
        {
            foreach (string pause in new[] { "the other is down", "you are down", "between rounds", "over" })
            {
                var fight = Fight(RingRules.HandsDown);
                var me = fight.Fighters[0];
                var them = fight.Fighters[1];
                if (pause == "the other is down")
                {
                    them.Health = 0.01f;
                    Punch(fight, 0.2f, 0f, PunchKind.Hook, 1f);
                }
                else if (pause == "you are down")
                {
                    me.Health = 0.01f;
                    me.Input = FighterInput.Guard(RingRules.HandsDown);
                    BeHit(fight, 1f);
                }
                else
                {
                    for (int i = 0; i < (pause == "over" ? RingRules.Rounds : 1); i++)
                    {
                        while (fight.Phase == FightPhase.BetweenRounds) fight.Step(RingRules.Frame);
                        fight.EndRoundNow();
                        fight.Step(RingRules.Frame * 2);
                    }
                }
                Assert.AreNotEqual(FightPhase.Boxing, fight.Phase, pause);
                for (int i = 0; i < 40; i++) if (fight.Phase != FightPhase.Boxing) fight.Step(RingRules.Frame);
                int thrown = me.Thrown, landed = me.Landed, missed = me.Missed;
                float health = them.Health;
                var events = new System.Collections.Generic.List<FightEvent>();
                fight.OnEvent += events.Add;
                foreach (int side in new[] { 1, -1 })
                {
                    var g = me.Glove(side);
                    float rest = g.Position.z, furthest = rest;
                    Assert.IsTrue(fight.Punch(0, side, PunchKind.Straight, 0.8f), pause);
                    for (int i = 0; i < 24; i++) { fight.Step(RingRules.Frame); furthest = Mathf.Max(furthest, g.Position.z); }
                    Assert.Greater(furthest, rest + 0.35f, $"{pause}: the glove goes out");
                    Assert.Less(Vector3.Distance(g.Position, me.RestOf(side)), 0.1f, $"{pause}: and comes back");
                }
                Assert.AreEqual(health, them.Health, pause);
                Assert.AreEqual((thrown, landed, missed), (me.Thrown, me.Landed, me.Missed), pause);
                Assert.AreEqual(2, events.Count(e => e.Fighter == 0 && e.Kind == FightEventKind.Thrown && e.Idle), "its swish is heard");
                Assert.AreEqual(0, events.Count(e => e.Fighter == 0 && (e.Kind == FightEventKind.Missed || e.Kind == FightEventKind.Landed || e.Kind == FightEventKind.Blocked)));
            }
        }

        [Test]
        public void TheKnockdownPunch_GoesOnThrough_AndTheOtherHandsGloveFinishesItsWay()
        {
            var fight = Fight(RingRules.HandsDown);
            var me = fight.Fighters[0];
            fight.Fighters[1].Health = 0.01f;
            Assert.IsTrue(fight.Punch(0, 1, PunchKind.Hook, 1f));
            while (fight.Phase == FightPhase.Boxing) fight.Step(RingRules.Frame);
            float x = me.Right.Position.x, across = x;
            Assert.IsTrue(fight.Punch(0, -1, PunchKind.Straight, 0.5f));
            for (int i = 0; i < 8; i++)
            {
                var was = me.Left.Position;
                fight.Step(RingRules.Frame);
                across = Mathf.Min(across, me.Right.Position.x);
                Assert.Less((me.Left.Position - was).magnitude, 0.4f, "no glove springs home");   // (a punch itself goes 0.33 in its quickest frame)
            }
            Assert.Less(across, x - 0.15f, "the swing that did it goes on across");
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
                for (int i = 0; i < 40; i++)
                {
                    if (punching && i == 3) Assert.IsTrue(fight.Punch(0, -1, PunchKind.Straight, 0.2f));  // (it mustn't get there first)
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
