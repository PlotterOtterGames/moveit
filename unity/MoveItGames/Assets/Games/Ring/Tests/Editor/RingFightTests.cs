using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Ring.Tests
{
    /// <summary>The bout's physics and rules (RingFight) as Wii Sports Boxing runs them (docs/wii-boxing.md "Review and
    /// re-study (2026-12-15)": each rule here was read in its code and, where it says measured, seen in Dolphin).</summary>
    public class RingFightTests
    {
        public static readonly Vector3 Face = RingRules.HighGuard;
        public static readonly Vector3 Chest = RingRules.ChestGuard;
        public static readonly Vector3 Belly = RingRules.BodyGuard;
        public static readonly Vector3 Low = RingRules.LowHold;
        public static readonly Vector3 Down = RingRules.HandsDown;

        public static RingFight Setup(Vector3 defender, float lean = 0f, float back = 0f, Vector3? attacker = null)
        {
            var fight = new RingFight();
            var d = FighterInput.Guard(defender);
            d.Lean = lean;
            d.Back = back;
            fight.Fighters[1].Input = d;
            fight.Fighters[0].Input = FighterInput.Guard(attacker ?? Face);
            fight.Settle();
            return fight;
        }

        static bool Ends(FightEvent e, int fighter) => e.Fighter == fighter &&
            (e.Kind == FightEventKind.Landed || e.Kind == FightEventKind.Blocked || e.Kind == FightEventKind.Missed);

        /// <summary>Fighter 0 throws; returns what its punch did (landed, blocked, missed).</summary>
        public static FightEvent Punch(RingFight fight, int side, Jolt jolt, float strength = 1f, int fighter = 0)
        {
            Assert.IsTrue(fight.Throw(fighter, side, jolt, strength), "thrown");
            for (int i = 0; i < 90; i++)
            {
                fight.Step(RingRules.Frame);
                foreach (var e in fight.Events) if (Ends(e, fighter) && e.Side == side) return e;
            }
            Assert.Fail("the punch never ended");
            return default;
        }

        static void Run(RingFight fight, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += RingRules.Frame) fight.Step(RingRules.Frame);
        }

        static int FramesUntilReady(RingFight fight, int side, int fighter = 0)
        {
            int n = 0;
            while (fight.Fighters[fighter].Glove(side).State != PunchState.Ready && n < 300) { fight.Step(RingRules.Frame); n++; }
            return n;
        }

        // ---- what a jolt becomes

        [Test]
        public void AJoltsKind_ComesFromTheGlovesHeight_AndTheJoltsSize()
        {
            var f = new Fighter(0) { Input = FighterInput.Guard(Face) };
            Assert.AreEqual(PunchKind.Straight, RingFight.KindOf(f, 1, Jolt.Normal));
            Assert.AreEqual(PunchKind.Hook, RingFight.KindOf(f, 1, Jolt.Big));
            f.Input = FighterInput.Guard(Chest);
            Assert.AreEqual(PunchKind.Straight, RingFight.KindOf(f, 1, Jolt.Normal), "at the chest still a straight");
            f.Input = FighterInput.Guard(Low);
            Assert.AreEqual(PunchKind.BodyJab, RingFight.KindOf(f, 1, Jolt.Normal));
            Assert.AreEqual(PunchKind.Uppercut, RingFight.KindOf(f, -1, Jolt.Big));
        }

        [Test]
        public void AStraight_GoesAtTheHeightItsGloveWasHeld()
        {
            Assert.IsFalse(Punch(Setup(Down, attacker: Face), 1, Jolt.Normal).Body, "from the chin: the face");
            Assert.IsTrue(Punch(Setup(Down, attacker: Chest), 1, Jolt.Normal).Body, "from the chest: the body");
        }

        // ---- combos: Wii's counter of landed punches

        [Test]
        public void ALoneStraight_CountsHalf_TheWeakerHandsIsAJab()
        {
            var right = Punch(Setup(Down), 1, Jolt.Normal);
            Assert.AreEqual(PunchKind.Straight, right.Punch);
            Assert.AreEqual(5f, right.Damage, 0.4f);
            Assert.AreEqual(HitClass.Small, right.Class);
            var left = Punch(Setup(Down), -1, Jolt.Normal);
            Assert.AreEqual(PunchKind.Jab, left.Punch);
            Assert.AreEqual(5f, left.Damage, 0.4f);
        }

        [Test]
        public void TheOtherHandsPunch_AfterOneThatLanded_IsAFullStraight_WhicheverHand()
        {
            foreach (int first in new[] { -1, 1 })
            {
                var fight = Setup(Down);
                Punch(fight, first, Jolt.Normal);
                Run(fight, 0.2f);
                var second = Punch(fight, -first, Jolt.Normal);
                Assert.AreEqual(PunchKind.Straight, second.Punch, $"first {first}");
                Assert.IsTrue(second.InCombo);
                Assert.AreEqual(10f, second.Damage, 0.8f);
            }
        }

        [Test]
        public void NoCombo_AfterABlock_OrTheSameHandAgain_OrTooLate()
        {
            var blocked = Setup(Face);
            Assert.AreEqual(FightEventKind.Blocked, Punch(blocked, -1, Jolt.Normal).Kind);
            Assert.AreEqual(0f, blocked.Fighters[0].ComboShare(1), "a blocked punch starts none");

            var same = Setup(Down);
            Punch(same, 1, Jolt.Normal);
            FramesUntilReady(same, 1);
            Assert.AreEqual(0f, same.Fighters[0].ComboShare(1), "the same hand");
            Assert.Greater(same.Fighters[0].ComboShare(-1), 0f, "the other hand still in time");

            var late = Setup(Down);
            Punch(late, 1, Jolt.Normal);
            Run(late, 41f / 60f);
            Assert.AreEqual(0f, late.Fighters[0].ComboShare(-1), "Wii: 40 frames after the first");
        }

        [Test]
        public void TheLongerTheCombo_TheLessTimeForTheNext()
        {
            var f = new Fighter(0);
            var frames = new List<float>();
            for (int k = 0; k < 7; k++)
            {
                f.LandedWith(k % 2 == 0 ? 1 : -1);
                frames.Add(f.ComboLeft * 60f);
            }
            CollectionAssert.AreEqual(new[] { 40f, 20f, 8f, 8f, 4f, 2f, 2f }, frames.ConvertAll(x => Mathf.Round(x)));
        }

        [Test]
        public void InACombo_ThePunchHomesIn_WhereALoneOneMisses()
        {
            // measured: a lone right misses a boxer leaning aside, the same right after a landed left reaches him
            bool Reaches(bool combo)
            {
                var fight = Setup(Down);
                if (combo)
                {
                    Assert.AreEqual(FightEventKind.Landed, Punch(fight, -1, Jolt.Normal).Kind);
                    fight.Fighters[1].Input.Lean = 0.25f;
                    Run(fight, 0.12f);
                }
                else
                {
                    fight.Fighters[1].Input.Lean = 0.25f;
                    Run(fight, 0.3f);
                }
                return Punch(fight, 1, Jolt.Normal).Kind == FightEventKind.Landed;
            }
            Assert.IsFalse(Reaches(false));
            Assert.IsTrue(Reaches(true));
        }

        // ---- a punch's time

        [Test]
        public void APunch_TakesWiisTime_TheWeakerTheSlower()
        {
            int Frames(Vector3 from, int side, Jolt jolt, float strength)
            {
                var fight = Setup(Down, attacker: from);
                fight.Throw(0, side, jolt, strength);
                Assert.AreEqual(PunchState.Out, fight.Fighters[0].Glove(side).State, "no wind-up: on its way at once");
                for (int i = 1; i < 90; i++)
                {
                    fight.Step(RingRules.Frame);
                    foreach (var e in fight.Events) if (Ends(e, 0)) return e.Kind == FightEventKind.Landed ? i : -1;
                }
                return -1;
            }
            Assert.AreEqual(8, Frames(Face, 1, Jolt.Normal, 0.9f), 2, "measured: 8 frames");
            Assert.AreEqual(16, Frames(Face, 1, Jolt.Normal, 0.1f), 3, "16");
            Assert.AreEqual(17, Frames(Face, 1, Jolt.Big, 0.9f), 3, "a hook 17");
            Assert.AreEqual(20, Frames(Low, 1, Jolt.Big, 0.6f), 3, "an uppercut 20");
        }

        [Test]
        public void ABlockedPunch_ComesBackSlowest_ALandedOneQuickest()
        {
            int Busy(Vector3 guard, float lean, Jolt jolt)
            {
                var fight = Setup(guard, lean);
                Punch(fight, 1, jolt, 0.9f);
                return FramesUntilReady(fight, 1);
            }
            int landed = Busy(Down, 0f, Jolt.Normal), missed = Busy(Down, 0.34f, Jolt.Normal), blocked = Busy(Face, 0f, Jolt.Normal);
            Assert.AreEqual(19, landed, 5, "measured: 6 frames on the target, 13 back");
            Assert.AreEqual(26, missed, 3, "4 and 22");
            Assert.AreEqual(29, blocked, 3, "2 and 27");
            Assert.Greater(blocked, landed + 3, "a block costs its puncher more than a hit");
            Assert.AreEqual(69, Busy(Face, 0f, Jolt.Big), 8, "a blocked hook: more than a second with no guard (24 and 45)");
        }

        [Test]
        public void WhileAGloveIsBusy_AskingDoesNothing_NothingIsKeptForLater()
        {
            var fight = Setup(Down);
            Punch(fight, 1, Jolt.Normal);
            int thrown = fight.Fighters[0].Thrown;
            while (fight.Fighters[0].Right.State != PunchState.Ready)
            {
                Assert.IsFalse(fight.Throw(0, 1, Jolt.Normal, 1f));
                fight.Step(RingRules.Frame);
            }
            Run(fight, 0.5f);
            Assert.AreEqual(thrown, fight.Fighters[0].Thrown, "measured: requests while out, stuck or coming back are gone");
            Assert.IsTrue(fight.Throw(0, 1, Jolt.Normal, 1f), "home again: it punches");
        }

        [Test]
        public void ThrowingTheOtherHand_StopsAPunchOnItsWay()
        {
            var fight = Setup(Down);
            fight.Throw(0, 1, Jolt.Normal, 1f);
            Run(fight, 3f / 60f);
            Assert.IsTrue(fight.Throw(0, -1, Jolt.Normal, 1f));
            Assert.AreNotEqual(PunchState.Out, fight.Fighters[0].Right.State);
            int landed = 0;
            for (int i = 0; i < 30; i++)
            {
                fight.Step(RingRules.Frame);
                foreach (var e in fight.Events) if (e.Kind == FightEventKind.Landed) { landed++; Assert.AreEqual(-1, e.Side); }
            }
            Assert.AreEqual(1, landed);
        }

        // ---- strength

        [Test]
        public void GlovesApart_PunchWeakly()
        {
            float Strength(Vector3 left, Vector3 right)
            {
                var fight = Setup(Down);
                fight.Fighters[0].Input = FighterInput.Guard(left, right);
                fight.Settle();
                return Punch(fight, 1, Jolt.Normal).Strength;
            }
            Assert.AreEqual(1f, Strength(FighterInput.Mirror(Face), Face), 0.01f);
            Assert.AreEqual(0.57f, Strength(FighterInput.Mirror(Low), Face), 0.12f, "measured: one up, one at the waist: 0.57");
            Assert.AreEqual(0.1f, Strength(new Vector3(-0.42f, -0.4f, 0.2f), new Vector3(0.42f, 0.1f, 0.2f)), 0.1f, "wide apart: next to nothing");
        }

        [Test]
        public void TheWeakerHand_HurtsFourFifths()
        {
            var r = Punch(Setup(Down), 1, Jolt.Big);
            var l = Punch(Setup(Down), -1, Jolt.Big);
            Assert.AreEqual(r.Damage, l.Damage, 0.5f);
            Assert.AreEqual(0.8f, l.HealthLoss / r.HealthLoss, 0.03f);
            var computers = Setup(Down);
            computers.Fighters[0].Input = FighterInput.Guard(Down);
            computers.Fighters[1].Input = FighterInput.Guard(Face);
            computers.Settle();
            Assert.AreEqual(r.HealthLoss, Punch(computers, 1, Jolt.Big, 1f, 1).HealthLoss, 0.01f, "the same both ways: no handicap");
        }

        // ---- blocks

        [Test]
        public void Gloves_StopStraights_AtTheirOwnHeight()
        {
            Assert.AreEqual(FightEventKind.Blocked, Punch(Setup(Face, attacker: Face), 1, Jolt.Normal).Kind);
            Assert.AreEqual(FightEventKind.Blocked, Punch(Setup(Chest, attacker: Chest), -1, Jolt.Normal).Kind);
            var under = Punch(Setup(Face, attacker: FighterInput.Hold(0.09f, -0.1f)), 1, Jolt.Normal);
            Assert.AreEqual(FightEventKind.Landed, under.Kind, "from the chest under gloves before the face");
            Assert.IsTrue(under.Body);
            var over = Punch(Setup(Chest, attacker: Face), 1, Jolt.Normal);
            Assert.AreEqual(FightEventKind.Landed, over.Kind, "from the chin over gloves at the chest");
            Assert.IsFalse(over.Body);
        }

        [Test]
        public void AHook_IsStoppedOnTheSideItComesRound()
        {
            Assert.AreEqual(FightEventKind.Blocked, Punch(Setup(Face), 1, Jolt.Big).Kind, "measured: no way round a whole guard");
            Assert.AreEqual(FightEventKind.Blocked, Punch(Setup(Face), -1, Jolt.Big).Kind);
            RingFight OneUp(int up)
            {
                var fight = Setup(Face);
                fight.Fighters[1].Input = up < 0 ? FighterInput.Guard(FighterInput.Mirror(Face), Low) : FighterInput.Guard(FighterInput.Mirror(Low), Face);
                fight.Settle();
                return fight;
            }
            // a right hook comes round from the puncher's right: the other's left
            Assert.AreEqual(FightEventKind.Blocked, Punch(OneUp(-1), 1, Jolt.Big).Kind, "its left glove is up");
            var open = Punch(OneUp(1), 1, Jolt.Big);
            Assert.AreEqual(FightEventKind.Landed, open.Kind, "its left glove is down");
            Assert.IsFalse(open.Body);
            Assert.Greater(open.Damage, 11f);
        }

        [Test]
        public void AnUppercut_GoesThroughEveryGuard_ToTheBody()
        {
            foreach (var guard in new[] { Face, Chest, Belly, Low })
            {
                var e = Punch(Setup(guard, attacker: Low), 1, Jolt.Big);
                Assert.AreEqual(FightEventKind.Landed, e.Kind, $"{guard}");
                Assert.IsTrue(e.Body);
                Assert.AreEqual(0.08f, e.HealthLoss, 0.02f, "measured: ~0.08 of the health");
            }
        }

        [Test]
        public void ABodyJab_GoesInUnderTheGuard_AndHurtsLittle()
        {
            foreach (var guard in new[] { Face, Chest })
            {
                var e = Punch(Setup(guard, attacker: Low), 1, Jolt.Normal);
                Assert.AreEqual(FightEventKind.Landed, e.Kind, $"{guard}");
                Assert.IsTrue(e.Body);
                Assert.AreEqual(0.05f, e.HealthLoss, 0.015f);
            }
        }

        [Test]
        public void ThrowingAPunch_OpensTheWholeGuard_UntilItsGloveIsHome()
        {
            var fight = Setup(Face, 0.34f);           // it leans away, so the first one's punch misses it
            Assert.IsTrue(fight.Fighters[0].Guarding);
            fight.Throw(0, 1, Jolt.Normal, 1f);       // the first one's right is out, its left still up
            fight.Step(RingRules.Frame);
            Assert.IsFalse(fight.Fighters[0].Guarding);
            fight.Fighters[1].Input.Lean = 0f;
            Run(fight, 0.28f);
            Assert.AreEqual(PunchState.Back, fight.Fighters[0].Right.State);
            var e = Punch(fight, 1, Jolt.Normal, 1f, 1);
            Assert.AreEqual(FightEventKind.Landed, e.Kind, "measured: the other glove stops nothing meanwhile");
        }

        [Test]
        public void TheBlocker_CanStrikeBackAtOnce_WithItsOtherHand()
        {
            var fight = Setup(Face);
            Assert.AreEqual(FightEventKind.Blocked, Punch(fight, 1, Jolt.Big).Kind);
            fight.Step(RingRules.Frame);
            var b = fight.Fighters[1];
            int knocked = b.Left.KnockLeft > 0f ? -1 : 1;
            Assert.Greater(b.Glove(knocked).KnockLeft, 0f);
            Assert.IsFalse(fight.Throw(1, knocked, Jolt.Normal, 1f), "the glove that took it is knocked aside (10 frames)");
            var e = Punch(fight, -knocked, Jolt.Normal, 1f, 1);
            Assert.AreEqual(FightEventKind.Landed, e.Kind, "the blocked one has no guard: its glove is still stuck");
            Assert.IsTrue(e.Counter, "and it's a counter while that glove is stuck");
        }

        // ---- counters and being hit

        [Test]
        public void ACounter_AddsTheOthersPunch_OnlyPastHalfItsWay()
        {
            FightEvent Meet(float wait)
            {
                var fight = Setup(Down);
                fight.Throw(1, 1, Jolt.Big, 0.8f);    // a slow hook on its way
                Run(fight, wait);
                return Punch(fight, 1, Jolt.Normal);
            }
            var early = Meet(0f);
            Assert.AreEqual(FightEventKind.Landed, early.Kind);
            Assert.IsFalse(early.Counter, "it had hardly started");
            var late = Meet(6f / 60f);
            Assert.IsTrue(late.Counter);
            Assert.AreEqual(HitClass.Counter, late.Class);
            Assert.AreEqual(early.Damage + 8.6f, late.Damage, 1f, "plus its own punch's damage (a hook, its hands apart)");
        }

        [Test]
        public void AfterAMiss_TheBonusIsGone_OnceTheGloveComesBack()
        {
            var fight = Setup(Down, 0.34f);
            Assert.AreEqual(FightEventKind.Missed, Punch(fight, 1, Jolt.Normal).Kind);
            fight.Fighters[1].Input.Lean = 0f;
            Run(fight, 0.12f);
            Assert.AreEqual(PunchState.Back, fight.Fighters[0].Right.State);
            var e = Punch(fight, 1, Jolt.Normal, 1f, 1);
            Assert.AreEqual(FightEventKind.Landed, e.Kind, "it's open");
            Assert.IsFalse(e.Counter, "but no counter: Wii counts only until the glove starts back");
        }

        [Test]
        public void Hit_ItsPunchIsStopped_AndItCantPunchForHalfASecond()
        {
            var fight = Setup(Down);
            fight.Throw(1, 1, Jolt.Big, 1f);
            Run(fight, 2f / 60f);
            Assert.AreEqual(FightEventKind.Landed, Punch(fight, 1, Jolt.Normal).Kind);
            Assert.AreNotEqual(PunchState.Out, fight.Fighters[1].Right.State, "its hook never arrives");
            Assert.IsFalse(fight.Throw(1, -1, Jolt.Normal, 1f));
            Run(fight, 0.3f);
            Punch(fight, -1, Jolt.Normal);             // hit again meanwhile
            Assert.Less(fight.Fighters[1].StunLeft, 0.12f, "more hits don't make it longer (Wii)");
            Run(fight, 0.15f);
            Assert.IsTrue(fight.Throw(1, -1, Jolt.Normal, 1f));
        }

        // ---- dodging

        [Test]
        public void LeaningAside_OrBack_DodgesAStraight_ASmallLeanDoesnt()
        {
            foreach (float lean in new[] { 0.15f, -0.15f, 0.34f })
                Assert.AreEqual(FightEventKind.Missed, Punch(Setup(Down, lean), 1, Jolt.Normal).Kind, $"lean {lean}");
            Assert.AreEqual(FightEventKind.Missed, Punch(Setup(Down, 0f, 0.15f), 1, Jolt.Normal).Kind, "back: out of reach");
            Assert.AreEqual(FightEventKind.Landed, Punch(Setup(Down, 0.04f), 1, Jolt.Normal).Kind);
            Assert.AreEqual(FightEventKind.Landed, Punch(Setup(Down, 0f, 0.04f), 1, Jolt.Normal).Kind);
            Assert.AreEqual(FightEventKind.Missed, Punch(Setup(Down, 0.3f, attacker: Chest), 1, Jolt.Normal).Kind, "the body's too");
        }

        [Test]
        public void ALeaningBoxer_CanPunch_StraightAheadOfWhereItLeans()
        {
            var fight = Setup(Down);
            fight.Fighters[0].Input.Lean = 0.3f;
            fight.Settle();
            Assert.AreEqual(FightEventKind.Missed, Punch(fight, 1, Jolt.Normal).Kind, "past the other");
            fight = Setup(Down, -0.3f);               // the mirror of its lean: in front of it
            fight.Fighters[0].Input.Lean = 0.3f;
            fight.Settle();
            Assert.AreEqual(FightEventKind.Landed, Punch(fight, 1, Jolt.Normal).Kind);
        }

        [Test]
        public void AGrazingPunch_HurtsLess()
        {
            float square = Punch(Setup(Down), 1, Jolt.Normal).Damage;
            float graze = Punch(Setup(Down, 0.09f), 1, Jolt.Normal).Damage;
            Assert.Less(graze, square * 0.85f);
            Assert.Greater(graze, 0.4f);
        }

        // ---- the gauge

        [Test]
        public void ABodyBlow_TakesHalfTheHealth_ButStaggersInFull()
        {
            var head = Setup(Down);
            var h = Punch(head, 1, Jolt.Normal);
            var body = Setup(Down, attacker: Chest);
            var b = Punch(body, 1, Jolt.Normal);
            Assert.AreEqual(h.HealthLoss * 0.5f, b.HealthLoss, 0.012f);
            Assert.AreEqual(head.Fighters[1].Stagger, body.Fighters[1].Stagger, 0.05f);
            Assert.AreEqual(Mathf.Min(0.3f, 3f * h.HealthLoss), head.Fighters[1].Stagger, 0.02f);
        }

        [Test]
        public void APunchTooSmallToKnockDown_LeavesALittle()
        {
            var fight = Setup(Down);
            fight.Fighters[1].Health = 0.02f;
            var e = Punch(fight, 1, Jolt.Normal, 0.3f);
            Assert.AreEqual(FightEventKind.Landed, e.Kind);
            Assert.AreEqual(0.019f, fight.Fighters[1].Health, 1e-4f, "under 0.06 it takes a thousandth");
            Assert.AreEqual(FighterState.Boxing, fight.Fighters[1].State);
            Run(fight, 1f);
            Punch(fight, 1, Jolt.Normal, 1f);
            Assert.AreEqual(FighterState.Down, fight.Fighters[1].State);
        }

        [Test]
        public void TheStagger_DrainsOnlyOnceLeftAlone()
        {
            var fight = Setup(Down);
            Punch(fight, 1, Jolt.Big);
            float s = fight.Fighters[1].Stagger;
            Assert.AreEqual(0.3f, s, 0.02f, "at most 0.3 a hit");
            Run(fight, 0.5f);
            Assert.Greater(fight.Fighters[1].Stagger, s * 0.7f, "slowly at first");
            Run(fight, 2.5f);
            Assert.AreEqual(0f, fight.Fighters[1].Stagger, 0.01f);
        }

        // ---- knockdowns and the count

        static RingFight KnockedDown(float stagger, int before = 0)
        {
            var fight = Setup(Down);
            var o = fight.Fighters[1];
            o.Health = 0.05f;
            o.Stagger = stagger;
            o.FramesSinceHit = 0;
            o.Knockdowns = before;
            Punch(fight, 1, Jolt.Big);
            Assert.AreEqual(FightPhase.Count, fight.Phase);
            return fight;
        }

        static float CountWhenUp(RingFight fight)
        {
            float at = 0f;
            for (int i = 0; i < 60 * 12 && fight.Phase == FightPhase.Count; i++)
            {
                fight.Step(RingRules.Frame);
                foreach (var e in fight.Events)
                {
                    if (e.Kind == FightEventKind.Count && e.Count == 1) at = e.Time;
                    if (e.Kind == FightEventKind.GotUp) return 1f + (e.Time - at) / RingRules.CountSeconds;
                }
            }
            return 99f;
        }

        [Test]
        public void AScatteredKnockdown_IsGotUpFromJustAfterTwo_With90Percent_TheNextOnesLater()
        {
            var first = KnockedDown(0f);
            first.Fighters[1].GetUpAt = 2f;           // nothing staggered: 2 × (0 + 1)
            Assert.AreEqual(2f, CountWhenUp(first), 0.08f, "Wii: as soon as the running count passes its number");
            Assert.AreEqual(0.9f, first.Fighters[1].Health, 1e-4f);
            var third = KnockedDown(0f, 2);
            Assert.AreEqual(2f * (4f * 0.3f + 3f), third.Fighters[1].GetUpAt, 0.05f);
            Assert.AreEqual(third.Fighters[1].GetUpAt, CountWhenUp(third), 0.08f);
            Assert.AreEqual(0.7f, third.Fighters[1].Health, 1e-4f);
        }

        [Test]
        public void AKnockdown_AtFullStagger_IsAKnockout_AlmostFullIsUpAtNine()
        {
            var out1 = KnockedDown(0.8f);
            Assert.AreEqual(10f, out1.Fighters[1].GetUpAt, 1e-3f);
            CountWhenUp(out1);
            Assert.AreEqual(FightEnd.KnockOut, out1.End);
            Assert.AreEqual(0, out1.Winner);
            var close = KnockedDown(0.65f);
            Assert.Less(close.Fighters[1].GetUpAt, 10f);
            Assert.Greater(close.Fighters[1].GetUpAt, 9f);
            Assert.Less(CountWhenUp(close), 10f, "Wii's limit is ten, not nine");
        }

        // ---- rounds and judges

        [Test]
        public void RoundsEnd_HealthBackATenth_TheStaggerGone()
        {
            var fight = Setup(Down);
            fight.Fighters[1].Health = 0.5f;
            fight.Fighters[1].Stagger = 0.6f;
            fight.EndRoundNow();
            fight.Step(RingRules.Frame);
            Assert.AreEqual(FightPhase.BetweenRounds, fight.Phase);
            Run(fight, RingRules.BetweenRoundsSeconds + 0.1f);
            Assert.AreEqual(2, fight.Round);
            Assert.AreEqual(0.6f, fight.Fighters[1].Health, 1e-4f);
            Assert.AreEqual(0f, fight.Fighters[1].Stagger);
        }

        [Test]
        public void TheJudges_GiveEachRound_ToWhoeverLostLess_ByMoreThanATenth()
        {
            RingFight Judged(params (float a, float b)[] rounds)
            {
                var fight = Setup(Down);
                for (int r = 0; r < 3; r++)
                {
                    fight.Fighters[0].LostInRound[r] = rounds[r].a;
                    fight.Fighters[1].LostInRound[r] = rounds[r].b;
                    fight.EndRoundNow();
                    fight.Step(RingRules.Frame);
                    Run(fight, RingRules.BetweenRoundsSeconds + 0.1f);
                }
                return fight;
            }
            var even = Judged((0.2f, 0.25f), (0f, 0.1f), (0.5f, 0.45f));
            Assert.AreEqual(FightEnd.Draw, even.End, "within a tenth every round");
            var rounds = Judged((0.9f, 0f), (0f, 0.2f), (0.1f, 0.3f));
            Assert.AreEqual(0, rounds.Winner, "two rounds to one, though it lost more health in all");
            var split = Judged((0.9f, 0f), (0f, 0.2f), (0.1f, 0.1f));
            Assert.AreEqual(FightEnd.Draw, split.End);
        }
    }
}
