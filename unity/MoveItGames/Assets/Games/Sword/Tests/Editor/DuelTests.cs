using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Sword.Tests
{
    /// <summary>The duel's rules (<see cref="Duel"/>, Duel.Brain.cs) one by one, then the climb's balance with simulated
    /// players (<see cref="DuelSim"/>).</summary>
    public sealed class DuelTests
    {
        const float Dt = 1f / 30f;

        static Duel New(SwordDifficulty d = SwordDifficulty.Medium, int fight = 4, int seed = 3)
        {
            var duel = new Duel(SwordLevel.For(d, fight), seed);
            duel.Begin();
            return duel;
        }

        /// <summary>Steps the duel for <paramref name="seconds"/>, the hero holding <paramref name="pose"/> (the camera
        /// without lag).</summary>
        static void Hold(Duel d, DuelPose pose, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                d.Pose(0, d.Time, pose);
                d.SawUntil(0, d.Time);
                d.Step(Dt);
            }
        }

        /// <summary>The hero cuts now and the duel runs until it has landed.</summary>
        static DuelEvent CutNow(Duel d, Cut cut, int side = 1, float speed = 5f)
        {
            d.Events.Clear();
            d.Swing(0, d.Time, cut, side, speed);
            for (int i = 0; i < 30; i++)
            {
                Hold(d, default, Dt);
                foreach (var e in d.Events)
                    if (e.Kind == DuelEventKind.Landed && e.Attacker == 0) return e;
            }
            Assert.Fail("the cut never landed");
            return default;
        }

        // ------------------------------------------------------------------ the rules of the blade

        [Test]
        public void TheShield_StopsWhatCrossesIt_SweepsAndPowerGoThrough()
        {
            Assert.IsTrue(SwordCampaign.ShieldStops(Guard.High, Cut.Chop, true), "flat over the head: a chop");
            Assert.IsFalse(SwordCampaign.ShieldStops(Guard.High, Cut.Slash, true), "flat: not a slash");
            Assert.IsTrue(SwordCampaign.ShieldStops(Guard.Front, Cut.Slash, true), "upright: a slash");
            Assert.IsTrue(SwordCampaign.ShieldStops(Guard.Front, Cut.Thrust, true), "upright: a thrust");
            Assert.IsFalse(SwordCampaign.ShieldStops(Guard.Front, Cut.Chop, true), "upright: not a chop");
            Assert.IsTrue(SwordCampaign.ShieldStops(Guard.Front, Cut.Chop, false), "the gentlest: any raised shield stops a chop");
            Assert.IsTrue(SwordCampaign.ShieldStops(Guard.High, Cut.Slash, false), "the gentlest: and a slash");
            foreach (var c in new[] { Cut.Sweep, Cut.Smash, Cut.Spin, Cut.Lunge, Cut.Bolt, Cut.Fire, Cut.Cleave })
                foreach (var g in new[] { Guard.High, Guard.Front })
                    Assert.IsFalse(SwordCampaign.ShieldStops(g, c, false), $"{c} through a {g} shield");
            Assert.IsFalse(SwordCampaign.ShieldStops(Guard.Open, Cut.Chop, false));
        }

        [Test]
        public void EachCut_HasItsWayOut_AndHitsAStandingHero()
        {
            const float r = 0.105f;
            foreach (Cut c in Enum.GetValues(typeof(Cut)))
            {
                var a = new DuelAttack { Cut = c, Side = SwordCampaign.FromSide(c) ? -1 : 0 };
                Assert.IsTrue(Duel.Meets(a, Vector2.zero, r), $"{c} hits a head that stayed");
                for (int pick = 0; pick < 6; pick++)
                    Assert.IsFalse(Duel.Meets(a, Duel.Escape(a, 0.22f, pick).Head, r), $"{c}: way out {pick}");
            }
            var chop = new DuelAttack { Cut = Cut.Chop };
            Assert.IsTrue(Duel.Meets(chop, new Vector2(0f, -0.25f), r), "a chop comes down on a ducker");
            Assert.IsFalse(Duel.Meets(chop, new Vector2(0.2f, 0f), r), "a step aside escapes a chop");
            var slash = new DuelAttack { Cut = Cut.Slash, Side = -1 };
            Assert.IsTrue(Duel.Meets(slash, new Vector2(0.25f, 0f), r), "a slash catches a lean");
            Assert.IsFalse(Duel.Meets(slash, new Vector2(0f, -0.2f), r), "ducking under a slash");
            var sweep = new DuelAttack { Cut = Cut.Sweep, Side = 1 };
            Assert.IsTrue(Duel.Meets(sweep, new Vector2(0.3f, 0f), r), "a step doesn't escape a sweep");
            Assert.IsTrue(Duel.Meets(sweep, new Vector2(0f, -0.2f), r), "nor a duck");
            Assert.IsFalse(Duel.Meets(sweep, new Vector2(0f, 0.12f), r), "a jump does");
            var smash = new DuelAttack { Cut = Cut.Smash };
            Assert.IsTrue(Duel.Meets(smash, new Vector2(0.12f, 0f), r), "the Smash is wider than a chop: a small step isn't enough");
        }

        [Test]
        public void TheOpponentsShield_StopsWhatItCovers_TheTwoHandedChopKnocksItAside()
        {
            var d = New();
            d.Passive = true;
            d.HoldGuard(Guard.High);
            float line = d.Line;
            var e = CutNow(d, Cut.Chop);
            Assert.AreEqual(Outcome.Blocked, e.Outcome, "a chop into a flat shield");
            Assert.Less(d.Line - line, d.Level.PushOnFoe * 0.1f, "a block slides it back only a little");
            Assert.Greater(d.Line - line, 0f, "...but it does slide");
            Hold(d, default, 0.6f);
            line = d.Line;
            e = CutNow(d, Cut.Slash);
            Assert.AreEqual(Outcome.Hit, e.Outcome, "a slash under a flat shield");
            Assert.AreEqual(d.Level.PushOnFoe * SwordLevel.PushOf(Cut.Slash) * d.Level.SpeedBonus(5f), d.Line - line, 1e-4f, "pushed back");
            Hold(d, default, 1.5f);
            d.HoldGuard(Guard.Front);
            e = CutNow(d, Cut.Slash);
            Assert.AreEqual(Outcome.Blocked, e.Outcome, "a slash into an upright shield");
            Hold(d, default, 0.6f);
            e = CutNow(d, Cut.Chop);
            Assert.AreEqual(Outcome.Hit, e.Outcome, "a chop over an upright shield");
            Hold(d, default, 1.5f);
            d.HoldGuard(Guard.Front);
            e = CutNow(d, Cut.Cleave);
            Assert.AreEqual(Outcome.Broken, e.Outcome, "the two-handed chop knocks the shield aside");
            Assert.IsTrue(e.Counter);
            Assert.AreEqual(Act.Staggered, d.Foe.Act, "off balance after it");
        }

        [Test]
        public void ACutLanding_PushesItBack_PastTheEdgeItFallsIn_TheRoundIsTheHeros()
        {
            var d = New(SwordDifficulty.Easy, 0);
            d.Passive = true;
            d.HoldGuard(Guard.Open);
            int cuts = 0;
            while (d.Phase == DuelPhase.Fighting && cuts < 40)
            {
                CutNow(d, cuts % 2 == 0 ? Cut.Chop : Cut.Slash);
                cuts++;
                Hold(d, default, 0.45f);
            }
            Assert.AreEqual(DuelPhase.Falling, d.Phase, "pushed off the far end");
            Assert.AreEqual(1, d.Faller);
            Assert.AreEqual(Act.Falling, d.Foe.Act);
            Assert.That(cuts, Is.InRange(4, 12), "a handful of cuts from the middle to the edge (the gentlest)");
            Hold(d, default, SwordLevel.FallSeconds + 0.1f);
            Assert.AreEqual(1, d.Hero.Wins, "the round is the hero's");
            Assert.AreEqual(DuelPhase.Rest, d.Phase);
            Hold(d, default, SwordLevel.RestSeconds + SwordLevel.StartSeconds + 0.2f);
            Assert.AreEqual(DuelPhase.Fighting, d.Phase, "the next round");
            Assert.AreEqual(2, d.Round);
            Assert.AreEqual(0f, d.Line, 1e-5f, "back in the middle");
        }

        [Test]
        public void TwoRounds_WinTheDuel_AndAClean2Nil_IsThreeStars()
        {
            var d = New(SwordDifficulty.Easy, 0);
            d.Passive = true;
            d.HoldGuard(Guard.Open, 1000f);
            for (int guard = 0; guard < 200 && d.Phase != DuelPhase.Over; guard++)
            {
                if (d.Phase == DuelPhase.Fighting) CutNow(d, Cut.Chop);
                Hold(d, default, 0.45f);
            }
            Assert.AreEqual(DuelPhase.Over, d.Phase);
            Assert.IsTrue(d.HeroWon);
            Assert.AreEqual(2, d.Hero.Wins);
            Assert.AreEqual(2, d.Foe.Falls);
            Assert.AreEqual(3, d.Stars, "won, never fell in, a round without being cut");
            Assert.AreEqual(Act.Won, d.Hero.Act);
        }

        // ------------------------------------------------------------------ defending

        [Test]
        public void TheDefence_IsWhatTheCameraSawJustBeforeTheBladeArrives_TheImpactWaitsForTheNews()
        {
            // a step aside in time: dodged; the same step after the blade arrived: cut
            foreach (bool inTime in new[] { true, false })
            {
                var d = New();
                d.Passive = true;
                Hold(d, default, 0.3f);
                d.Throw(Cut.Chop, aim: Vector2.zero);
                float tell = d.Foe.ActLength;
                var e = Run(d, tell + d.Level.StrikeTime + (inTime ? -0.1f : 0.15f), Duel.Escape(new DuelAttack { Cut = Cut.Chop }, 0.25f, 1), 0f);
                Assert.AreEqual(inTime ? Outcome.Dodged : Outcome.Hit, e.Outcome, inTime ? "stepped aside just before" : "stepped aside too late");
            }
            // the camera 0.15 s late: the blade waits at the hero for its news (a hitstop), the step counts
            var late = New();
            late.Passive = true;
            Hold(late, default, 0.3f);
            late.Throw(Cut.Chop, aim: Vector2.zero);
            float lateTell = late.Foe.ActLength;
            var r = Run(late, lateTell + late.Level.StrikeTime - 0.1f, Duel.Escape(new DuelAttack { Cut = Cut.Chop }, 0.25f, 1), 0.15f);
            Assert.AreEqual(Outcome.Dodged, r.Outcome, "the step the camera told late still counts");
        }

        /// <summary>The hero stands still, then at <paramref name="at"/> (s from now) takes <paramref name="pose"/>; the camera
        /// tells everything <paramref name="lag"/> late. Returns the opponent's cut's result.</summary>
        static DuelEvent Run(Duel d, float at, DuelPose pose, float lag)
        {
            double start = d.Time;
            var news = new Queue<(double arrive, double time, DuelPose pose)>();
            d.Events.Clear();
            for (int i = 0; i < 200; i++)
            {
                var p = d.Time - start >= at ? pose : default;
                news.Enqueue((d.Time + lag, d.Time, p));
                while (news.Count > 0 && news.Peek().arrive <= d.Time)
                {
                    var n = news.Dequeue();
                    d.Pose(0, n.time, n.pose);
                    d.SawUntil(0, n.time);
                }
                d.Step(Dt);
                foreach (var e in d.Events)
                    if (e.Kind == DuelEventKind.Landed && e.Attacker == 1) return e;
            }
            Assert.Fail("the cut never arrived");
            return default;
        }

        [Test]
        public void TheAim_FollowsTheHeadThroughTheTrackedPartOfTheTell_ThenAMoveEscapes()
        {
            // stepped aside before the aim was fixed: it follows (cut); after: it misses
            foreach (bool early in new[] { true, false })
            {
                var d = New(SwordDifficulty.Medium, 6);
                d.Passive = true;
                Hold(d, default, 0.5f);
                d.Throw(Cut.Chop);
                float tell = d.Foe.ActLength;
                float when = early ? tell * d.Level.Track * 0.3f : tell * d.Level.Track + 0.12f;
                var e = Run(d, when, new DuelPose { Lean = 1, HeadX = 0.26f }, 0f);
                if (early) Assert.AreEqual(Outcome.Hit, e.Outcome, "it saw the step and aimed at it");
                else Assert.AreEqual(Outcome.Dodged, e.Outcome, "the aim was fixed: the step escaped");
            }
        }

        [Test]
        public void TheRightShield_Blocks_AndPushesTheHeroBackALittle_ThreeInARowKnockItAside()
        {
            var d = New(SwordDifficulty.Medium, 2);
            d.Passive = true;
            var shield = new DuelPose { Shield = Guard.High };
            Hold(d, shield, 0.3f);
            d.Throw(Cut.Chop, aim: Vector2.zero);
            float line = d.Line;
            var e = Run(d, 0f, shield, 0f);
            Assert.AreEqual(Outcome.Blocked, e.Outcome, "a flat shield stops a chop");
            Assert.Less(d.Line, line, "the blocker slides back");
            Assert.Greater(d.Line, line - d.Level.PushOnHero * 0.5f, "...a little");
            // the wrong shield (medium: it must cross the cut)
            Hold(d, shield, 1.5f);
            d.Throw(Cut.Slash, aim: Vector2.zero);
            e = Run(d, 0f, shield, 0f);
            Assert.AreEqual(Outcome.Hit, e.Outcome, "a flat shield doesn't stop a slash");
            // blocks in a row knock it aside
            var upright = new DuelPose { Shield = Guard.Front };
            int broken = 0;
            for (int i = 0; i < 3; i++)
            {
                Hold(d, upright, 0.6f);
                d.Throw(Cut.Thrust, aim: Vector2.zero);
                e = Run(d, 0f, upright, 0f);
                Assert.AreEqual(Outcome.Blocked, e.Outcome, $"block {i + 1}");
                broken += d.Events.Count(x => x.Kind == DuelEventKind.GuardBroken);
            }
            Assert.AreEqual(1, broken, "the third block knocked the shield aside");
            Assert.Greater(d.Hero.ShieldBrokenUntil, d.Time, "a knocked-aside shield stops nothing for a moment");
            Assert.AreEqual(Act.Staggered, d.Hero.Act);
        }

        [Test]
        public void ADodge_LeavesItStaggered_ACounterPushesMore()
        {
            var d = New(SwordDifficulty.Medium, 3);
            d.Passive = true;
            Hold(d, default, 0.3f);
            d.Throw(Cut.Slash, aim: Vector2.zero);
            var e = Run(d, 0f, Duel.Escape(new DuelAttack { Cut = Cut.Slash }, 0.25f, 0), 0f);
            Assert.AreEqual(Outcome.Dodged, e.Outcome, "ducked under the slash");
            Hold(d, default, 0.05f);
            Assert.AreEqual(Act.Staggered, d.Foe.Act, "off balance");
            float line = d.Line;
            var hit = CutNow(d, Cut.Chop);
            Assert.AreEqual(Outcome.Hit, hit.Outcome);
            Assert.IsTrue(hit.Counter);
            Assert.AreEqual(d.Level.PushOnFoe * d.Level.SpeedBonus(5f) * Duel.StaggerHit, d.Line - line, 1e-4f, "a counter pushes more");
        }

        [Test]
        public void ACutArrivingWithItsBlade_Clashes_NobodyIsPushed()
        {
            var d = New(SwordDifficulty.Easy, 1);
            d.Passive = true;
            Hold(d, default, 0.3f);
            d.Throw(Cut.Chop, aim: Vector2.zero);
            float tell = d.Foe.ActLength;
            // chop so the cut lands as its chop arrives (a slash would pass it: the blades must cross)
            Assert.IsTrue(Duel.Cross(Cut.Chop, Cut.Chop));
            Assert.IsFalse(Duel.Cross(Cut.Slash, Cut.Chop), "a slash passes a chop");
            Assert.IsTrue(Duel.Cross(Cut.Slash, Cut.Thrust));
            Hold(d, default, tell + d.Level.StrikeTime - Duel.Travel(Cut.Chop) - 0.02f);
            float line = d.Line;
            d.Events.Clear();
            d.Swing(0, d.Time, Cut.Chop, 0, 5f);
            Hold(d, default, 0.5f);
            Assert.AreEqual(1, d.Events.Count(x => x.Kind == DuelEventKind.Clash), "the blades met");
            Assert.AreEqual(0, d.Events.Count(x => x.Kind == DuelEventKind.Landed), "nothing landed");
            Assert.AreEqual(line, d.Line, 1e-5f, "nobody pushed");
            Assert.AreEqual(1, d.Hero.Clashes);
        }

        // ------------------------------------------------------------------ after Wii Sports Resort's Swordplay (docs/wii-sword.md)

        [Test]
        public void WiisRecoil_ABlockedCut_KnocksTheCutterBack_TheBlockersCutIntoItCounts()
        {
            // its chop into the hero's flat shield: its sword knocked back, staggered: the hero's cut is a counter
            var d = New(SwordDifficulty.Medium, 4);
            d.Passive = true;
            var shield = new DuelPose { Shield = Guard.High };
            Hold(d, shield, 0.3f);
            d.Throw(Cut.Chop, aim: Vector2.zero);
            var e = Run(d, 0f, shield, 0f);
            Assert.AreEqual(Outcome.Blocked, e.Outcome);
            Assert.IsTrue(d.Events.Any(x => x.Kind == DuelEventKind.Recoil && x.Fighter == 1), "its sword knocked back");
            Assert.AreEqual(Act.Staggered, d.Foe.Act);
            Assert.AreEqual(d.Level.Recoil, d.Foe.ActLength, 1e-5f, "as long as its level says");
            Assert.Less(d.Level.Recoil, d.Level.Staggered, "shorter than a dodge's stagger: dodging is the harder answer");
            float line = d.Line;
            var hit = CutNow(d, Cut.Slash);
            Assert.AreEqual(Outcome.Hit, hit.Outcome);
            Assert.IsTrue(hit.Counter);
            Assert.AreEqual(d.Level.PushOnFoe * SwordLevel.PushOf(Cut.Slash) * d.Level.SpeedBonus(5f) * Duel.StaggerHit, d.Line - line, 1e-4f);
            // a strong one presses a blocked combo on (Wii's "retry"), else it recoils
            foreach (bool retry in new[] { true, false })
            {
                var c = New(SwordDifficulty.Hard, 11);
                c.Passive = true;
                c.Level.RetryShare = retry ? 1f : 0f;
                Hold(c, shield, 0.3f);
                c.Throw(Cut.Chop, follow: 1, aim: Vector2.zero);
                Run(c, 0f, shield, 0f);
                Assert.AreEqual(!retry, c.Events.Any(x => x.Kind == DuelEventKind.Recoil), retry ? "pressed on" : "recoiled");
                Assert.AreEqual(retry ? Act.WindUp : Act.Staggered, c.Foe.Act);
            }
            // the hero's cut into its shield: the hero's sword knocked back; its cut landing in that moment is a counter
            var h = New(SwordDifficulty.Medium, 4);
            h.Passive = true;
            h.HoldGuard(Guard.High);
            var blocked = CutNow(h, Cut.Chop);
            Assert.AreEqual(Outcome.Blocked, blocked.Outcome);
            Assert.IsTrue(h.Events.Any(x => x.Kind == DuelEventKind.Recoil && x.Fighter == 0), "the hero's sword bounced off");
            Assert.Greater(h.Hero.RecoilUntil, h.Time);
            h.Throw(Cut.Thrust, aim: Vector2.zero);
            h.SetRecoil(0, 5f);   // the thrust arrives while the hero's sword is still knocked back
            line = h.Line;
            var into = Run(h, 0f, default, 0f);
            Assert.AreEqual(Outcome.Hit, into.Outcome);
            Assert.IsTrue(into.Counter, "into the recoil");
            Assert.AreEqual(h.Level.PushOnHero * SwordLevel.PushOf(Cut.Thrust) * Duel.RecoilHit, line - h.Line, 1e-4f);
            // two players: a blocked cut staggers its cutter
            var v = new Duel(SwordLevel.ForVersus(SwordDifficulty.Medium), 2);
            v.Begin();
            for (int i = 0; i < 10; i++) { v.Pose(0, v.Time, default); v.Pose(1, v.Time, shield); v.SawUntil(0, v.Time); v.SawUntil(1, v.Time); v.Step(Dt); }
            v.Events.Clear();
            v.Swing(0, v.Time, Cut.Chop, 0, 5f);
            for (int i = 0; i < 12; i++) { v.Pose(0, v.Time, default); v.Pose(1, v.Time, shield); v.SawUntil(0, v.Time); v.SawUntil(1, v.Time); v.Step(Dt); }
            Assert.AreEqual(Outcome.Blocked, v.Events.First(x => x.Kind == DuelEventKind.Landed).Outcome);
            Assert.AreEqual(Act.Staggered, v.Hero.Act, "the cutter recoils");
        }

        [Test]
        public void WiisHitClasses_TheSwingsSpeedSetsThePush_AndHowLongItFlinches()
        {
            Assert.AreEqual(HitClass.Small, SwordLevel.ClassOf(3.5f));
            Assert.AreEqual(HitClass.Big, SwordLevel.ClassOf(6.6f));
            Assert.AreEqual(HitClass.Medium, SwordLevel.ClassOf(5f));
            Assert.AreEqual(HitClass.Big, SwordLevel.ClassOf(8f));
            Assert.AreEqual(13f / 8f, SwordLevel.BigFrom / SwordLevel.SmallBelow, 0.08f, "about Wii's step between its classes");
            var hard = SwordLevel.For(SwordDifficulty.Hard, 6);
            var easy = SwordLevel.For(SwordDifficulty.Easy, 6);
            Assert.Less(hard.SpeedBonus(3f), hard.SpeedBonus(9f), "a hard swing pushes more");
            Assert.AreEqual(1.25f, hard.SpeedBonus(9f), 1e-5f);
            Assert.Greater(easy.SpeedBonus(3f), hard.SpeedBonus(3f), "the gentlest keeps a lazy swing nearly whole");
            foreach (var (speed, cls) in new[] { (3.4f, HitClass.Small), (5.2f, HitClass.Medium), (8.5f, HitClass.Big) })
            {
                var d = New(SwordDifficulty.Medium, 4);
                d.Passive = true;
                d.HoldGuard(Guard.Open, 1000f);
                float line = d.Line;
                var e = CutNow(d, Cut.Chop, 1, speed);
                Assert.AreEqual(cls, e.Class, $"{speed}");
                Assert.AreEqual(d.Level.PushOnFoe * d.Level.SpeedBonus(speed), d.Line - line, 1e-4f);
                Assert.AreEqual(Act.Hurt, d.Foe.Act);
                Assert.AreEqual(SwordLevel.HurtOf(cls), d.Foe.ActLength, 1e-5f, "flinches as long as the class");
            }
            Assert.Less(SwordLevel.HurtOf(HitClass.Small), SwordLevel.HurtOf(HitClass.Medium));
            Assert.AreEqual(SwordLevel.HurtOf(HitClass.Medium) + 0.25f, SwordLevel.HurtOf(HitClass.Big), 1e-5f, "Wii's 15 frames more");
            // its own cuts on the hero: a power attack hits hard, a counter light
            var p = New(SwordDifficulty.Medium, 2);
            p.Passive = true;
            Hold(p, default, 0.3f);
            p.Throw(Cut.Smash, aim: Vector2.zero);
            Assert.AreEqual(HitClass.Big, Run(p, 0f, default, 0f).Class);
        }

        [Test]
        public void AFeint_ShowsTheCutTheShieldStops_StrikesTheOther_WithTimeToSeeIt()
        {
            var d = New(SwordDifficulty.Hard, 10);
            d.Passive = true;
            d.Level.FeintShare = 1f;
            Hold(d, default, 0.3f);
            d.Events.Clear();
            d.Throw(Cut.Chop);
            Assert.IsTrue(d.Foe.Attack.Feint);
            Assert.AreEqual(Cut.Slash, d.Foe.Attack.Cut, "a chop shows a slash's drawn-back sword");
            Assert.AreEqual(Cut.Slash, d.Events.First(x => x.Kind == DuelEventKind.WindUp).Cut);
            double feintAt = -1, strikeAt = -1;
            var flat = new DuelPose { Shield = Guard.High };
            DuelEvent landed = default;
            for (int i = 0; i < 200 && landed.Kind != DuelEventKind.Landed; i++)
            {
                // the hero raises the shield for what it sees: upright for the slash, flat once the blade turned
                var pose = feintAt < 0 ? new DuelPose { Shield = Guard.Front } : d.Time - feintAt > 0.25 ? flat : new DuelPose { Shield = Guard.Front };
                d.Pose(0, d.Time, pose);
                d.SawUntil(0, d.Time);
                d.Step(Dt);
                foreach (var e in d.Events)
                {
                    if (e.Kind == DuelEventKind.Feint) feintAt = d.Time;
                    if (e.Kind == DuelEventKind.Strike) strikeAt = d.Time;
                    if (e.Kind == DuelEventKind.Landed && e.Attacker == 1) landed = e;
                }
                d.Events.Clear();
            }
            Assert.Greater(feintAt, 0, "the blade turned");
            Assert.AreEqual(Cut.Chop, landed.Cut, "and came down");
            Assert.GreaterOrEqual(strikeAt - feintAt, Duel.FeintLeft - Dt * 1.5f, "time to see it turn");
            Assert.AreEqual(Outcome.Blocked, landed.Outcome, "the shield moved over the head in time");
            Assert.AreEqual(1, d.Foe.Feints);
        }

        [Test]
        public void WiisCurves_ByRank_TheClimbsOpponentsDefendCounterAndFeintLikeWiis()
        {
            Assert.AreEqual(99f, WiiSwordplay.Rank(0f), 1e-4f);
            Assert.AreEqual(25f, WiiSwordplay.Rank(1f), 1e-4f);
            float last = 2f;
            for (float rank = 5f; rank <= 99f; rank += 4f)
            {
                Assert.LessOrEqual(WiiSwordplay.CounterAt(rank), last + 1e-5f, "weaker ranks strike back less");
                last = WiiSwordplay.CounterAt(rank);
            }
            Assert.AreEqual(1f, WiiSwordplay.CounterAt(20f), 1e-4f, "Wii's top third always strikes back out of a block");
            Assert.AreEqual(0.1f, WiiSwordplay.CounterAt(99f), 1e-4f);
            Assert.Greater(WiiSwordplay.DefenseAt(25f), WiiSwordplay.DefenseAt(99f) * 3f);
            // nobody feints on easy or medium; hard's last place does
            for (int n = 0; n < SwordCampaign.Fights; n++)
            {
                Assert.AreEqual(0f, SwordLevel.For(SwordDifficulty.Easy, n).FeintShare, 1e-4f, $"easy {n}");
                Assert.Less(SwordLevel.For(SwordDifficulty.Medium, n).FeintShare, 0.02f, $"medium {n}");
            }
            Assert.Greater(SwordLevel.For(SwordDifficulty.Hard, SwordCampaign.Fights - 1).FeintShare, 0.1f);
            Assert.Greater(SwordLevel.For(SwordDifficulty.Hard, SwordCampaign.Fights - 1).CounterRate,
                           SwordLevel.For(SwordDifficulty.Hard, 0).CounterRate, "the strongest strike back the most");
        }

        // ------------------------------------------------------------------ its reactions

        [Test]
        public void CutsInARow_MakeItHide_ATwoHandedChopBreaksTheCover_AFlurryMakesItDizzy()
        {
            var d = New(SwordDifficulty.Medium, 4);
            d.Passive = true;
            d.HoldGuard(Guard.Open, 1000f);
            int i = 0;
            for (; i < 6 && d.Foe.Act != Act.Covering; i++)
            {
                CutNow(d, Cut.Chop);
                Hold(d, default, 0.2f);
            }
            Assert.AreEqual(Act.Covering, d.Foe.Act, $"hiding after {i} cuts");
            Assert.LessOrEqual(i, d.Level.CoverAfter, "as many as its level says");
            var blocked = CutNow(d, Cut.Slash);
            Assert.AreEqual(Outcome.Blocked, blocked.Outcome, "the cover stops a slash");
            var broke = CutNow(d, Cut.Cleave);
            Assert.AreEqual(Outcome.Broken, broke.Outcome, "a two-handed chop breaks it");
            Assert.IsTrue(broke.CoverBroken);
            Assert.AreEqual(1, d.Hero.CoversBroken);
            // keep cutting: dizzy
            var dizzy = New(SwordDifficulty.Easy, 0);
            dizzy.Passive = true;
            dizzy.HoldGuard(Guard.Open, 1000f);
            bool wasDizzy = false;
            for (int k = 0; k < 8 && dizzy.Phase == DuelPhase.Fighting; k++)
            {
                CutNow(dizzy, k % 3 == 2 ? Cut.Cleave : Cut.Chop);
                wasDizzy |= dizzy.Foe.Act == Act.Dizzy;
                Hold(dizzy, default, 0.15f);
            }
            Assert.IsTrue(wasDizzy, "a flurry makes it dizzy");
        }

        [Test]
        public void ItPicksTheCutForTheOpening()
        {
            Assert.Greater(Duel.Opening(Cut.Slash, Guard.High, false, false, 0f, true), Duel.Opening(Cut.Chop, Guard.High, false, false, 0f, true),
                           "a flat shield: across under it");
            Assert.Greater(Duel.Opening(Cut.Chop, Guard.Front, false, false, 0f, true), Duel.Opening(Cut.Slash, Guard.Front, false, false, 0f, true),
                           "an upright shield: down over it");
            Assert.Greater(Duel.Opening(Cut.Sweep, Guard.Front, false, false, 0f, true), Duel.Opening(Cut.Sweep, Guard.Open, false, false, 0f, true),
                           "a raised shield: at the legs");
            Assert.Greater(Duel.Opening(Cut.Chop, Guard.Open, true, false, 0f, true), Duel.Opening(Cut.Slash, Guard.Open, true, false, 0f, true),
                           "a ducker: from above");
            Assert.Less(Duel.Opening(Cut.Sweep, Guard.Open, false, true, 0f, true), 0.5f, "not at the legs of a jumper");
            // and does: a smart opponent against an upright shield chops (or sweeps), counting the cuts it struck (a feint
            // shows a slash and comes down)
            var d = new Duel(SwordLevel.For(SwordDifficulty.Hard, SwordCampaign.Opponent(10), 1f), 5);
            d.Begin();
            var cuts = new List<Cut>();
            for (float t = 0f; t < 60f && d.Phase == DuelPhase.Fighting; t += Dt)
            {
                d.Pose(0, d.Time, new DuelPose { Shield = Guard.Front });
                d.SawUntil(0, d.Time);
                d.Step(Dt);
                foreach (var e in d.Events)
                    if (e.Kind == DuelEventKind.Strike && !d.Foe.Attack.Quick) cuts.Add(e.Cut);   // its choices, not a combo's next
                d.Events.Clear();
            }
            int over = cuts.Count(c => c is Cut.Chop or Cut.Sweep), under = cuts.Count(c => c is Cut.Slash or Cut.Thrust);
            Assert.Greater(over, under * 2, $"chops and sweeps {over}, slashes and thrusts {under} against an upright shield");
        }

        [Test]
        public void TheDrummer_KeepsItsBeat_TheSameCutsInTheSameOrder()
        {
            var o = SwordCampaign.Find("tamburi");
            var d = new Duel(SwordLevel.For(SwordDifficulty.Medium, o, 0.4f), 2);
            d.Begin();
            d.SetLine(1.2f);   // room behind the hero: it only blocks the chops
            var cuts = new List<(double t, Cut c)>();
            for (float t = 0f; t < 40f && d.Phase == DuelPhase.Fighting; t += Dt)
            {
                Hold(d, new DuelPose { Shield = Guard.High }, Dt);
                foreach (var e in d.Events)
                    if (e.Kind == DuelEventKind.WindUp) cuts.Add((d.Time, e.Cut));
                d.Events.Clear();
            }
            Assert.GreaterOrEqual(cuts.Count, 8);
            for (int i = 0; i < cuts.Count; i++)
                Assert.AreEqual(o.Moves[i % o.Moves.Length].cut, cuts[i].c, $"cut {i}");
        }

        [Test]
        public void TheShadow_LearnsTheHerosFavouriteCut_AndGuardsAgainstIt()
        {
            var o = SwordCampaign.Find("hija");
            var d = new Duel(SwordLevel.For(SwordDifficulty.Medium, o, 0.6f), 4);
            d.Begin();
            d.SetLine(-0.5f);
            Assert.AreEqual(-1, d.Favourite);
            for (int i = 0; i < 8 && d.Phase == DuelPhase.Fighting; i++)
            {
                d.Swing(0, d.Time, Cut.Chop, 0, 5f);
                Hold(d, new DuelPose { Shield = Guard.High }, 0.5f);
            }
            Assert.AreEqual(0, d.Favourite, "the chop is the hero's favourite");
            d.Passive = true;   // now only its guard (it still chooses it)
            int high = 0, n = 0;
            for (float t = 0f; t < 30f && d.Phase == DuelPhase.Fighting; t += 0.5f)
            {
                Hold(d, new DuelPose { Shield = Guard.High }, 0.5f);
                if (d.Foe.Act == Act.Ready)
                {
                    n++;
                    if (d.Foe.Guard == Guard.High) high++;
                }
            }
            Assert.Greater(high, n / 2, $"a flat shield against the chops ({high} of {n})");
        }

        // ------------------------------------------------------------------ the round, the super, magic

        [Test]
        public void TheClockOut_TheEndsFallAway_UntilSomeoneFalls()
        {
            var d = New();
            d.Passive = true;
            d.HoldGuard(Guard.Open, 1000f);
            d.SetClock(0.2f);
            Hold(d, default, 0.4f);
            Assert.IsTrue(d.Sudden, "sudden death");
            Assert.LessOrEqual(d.RoomBehind(0), d.Level.SuddenRoom + 1e-4f);
            Assert.LessOrEqual(d.RoomBehind(1), d.Level.SuddenRoom + 1e-4f);
            Assert.AreEqual(DuelPhase.Fighting, d.Phase, "the round goes on");
            for (int i = 0; i < 6 && d.Phase == DuelPhase.Fighting; i++) CutNow(d, Cut.Chop);
            Assert.AreEqual(DuelPhase.Falling, d.Phase, "a couple of cuts and it's in");
            // standing still: the platform crumbles under whoever is behind
            var still = New();
            still.Passive = true;
            still.SetClock(0.1f);
            Hold(still, default, Duel.SuddenMax + still.Level.SuddenRoom / Duel.SuddenCrumble + 2f);
            Assert.AreNotEqual(DuelPhase.Fighting, still.Phase, "nobody stands forever");
        }

        [Test]
        public void TheSuper_SendsItFlying_WhenThePowerIsFull()
        {
            var d = New(SwordDifficulty.Hard, 11);
            d.Passive = true;
            Hold(d, default, 0.2f);
            Hold(d, new DuelPose { ArmsUp = true }, 0.2f);
            Assert.AreNotEqual(Act.Super, d.Hero.Act, "no power, no super");
            d.SetPower(0, 1f);
            float line = d.Line;
            d.Events.Clear();
            Hold(d, new DuelPose { ArmsUp = true }, 0.1f);
            Assert.AreEqual(Act.Super, d.Hero.Act);
            Assert.AreEqual(Act.Frozen, d.Foe.Act);
            Hold(d, default, Duel.SuperRise + Duel.SuperDive + 0.1f);
            Assert.AreEqual(1, d.Events.Count(e => e.Kind == DuelEventKind.SuperHit));
            Assert.AreEqual(d.Level.SuperPush, d.Line - line, 1e-4f, "flying back");
            Assert.AreEqual(Act.Dizzy, d.Foe.Act);
            Assert.AreEqual(0f, d.Hero.Power);
        }

        [Test]
        public void AMagicBall_SwungBack_HitsTheThrower_ElseDodgeIt()
        {
            var o = SwordCampaign.Find("magjistari");
            foreach (int how in new[] { 0, 1, 2 })
            {
                var d = new Duel(SwordLevel.For(SwordDifficulty.Medium, o, 0.5f), 7);
                d.Begin();
                d.Passive = true;
                Hold(d, default, 0.3f);
                d.Throw(Cut.Bolt, aim: Vector2.zero);
                // its wind-up, then the ball's flight
                while (!d.BoltFlying) Hold(d, default, Dt);
                float flight = (float)(d.BoltArrives - d.Time);
                float line = d.Line;
                d.Events.Clear();
                if (how == 0)
                {
                    Hold(d, default, flight - 0.1f);
                    d.Swing(0, d.Time, Cut.Slash, 1, 5f);
                    Hold(d, default, 0.6f);
                    Assert.AreEqual(1, d.Events.Count(e => e.Kind == DuelEventKind.BoltBack), "swung back");
                    Assert.Greater(d.Line, line, "it hit the wizard");
                }
                else if (how == 1)
                {
                    Hold(d, default, flight - 0.25f);
                    Hold(d, new DuelPose { Lean = 1, HeadX = 0.3f }, 0.6f);
                    Assert.AreEqual(Outcome.Dodged, d.Events.First(e => e.Kind == DuelEventKind.BoltAt).Outcome);
                }
                else
                {
                    Hold(d, new DuelPose { Shield = Guard.Front }, flight + 0.4f);
                    Assert.AreEqual(Outcome.Hit, d.Events.First(e => e.Kind == DuelEventKind.BoltAt).Outcome, "magic goes through a shield");
                    Assert.Less(d.Line, line);
                }
            }
        }

        // ------------------------------------------------------------------ two players

        [Test]
        public void TwoPlayers_ACutLandsOnWhatTheOthersCameraSaw_ADodgeStaggersTheCutter_TwoCutsTogetherClash()
        {
            var d = new Duel(SwordLevel.ForVersus(SwordDifficulty.Medium), 1);
            d.Begin();
            Assert.IsTrue(d.Foe.Human);
            void Both(DuelPose p0, DuelPose p1, float seconds, float lag1 = 0f)
            {
                for (float t = 0f; t < seconds; t += Dt)
                {
                    d.Pose(0, d.Time, p0);
                    d.SawUntil(0, d.Time);
                    d.Pose(1, d.Time - lag1, p1);
                    d.SawUntil(1, d.Time - lag1);
                    d.Step(Dt);
                }
            }
            Both(default, default, 0.3f);
            // player 1 chops player 2 standing: lands, pushes player 2 toward their end
            float line = d.Line;
            d.Events.Clear();
            d.Swing(0, d.Time, Cut.Chop, 0, 5f);
            Both(default, default, 0.4f);
            Assert.AreEqual(Outcome.Hit, d.Events.First(e => e.Kind == DuelEventKind.Landed).Outcome);
            Assert.AreEqual(d.Level.PushOnFoe * d.Level.SpeedBonus(5f), d.Line - line, 1e-4f);
            // player 2 chops back at player 1 holding a flat shield: blocked
            line = d.Line;
            d.Events.Clear();
            d.Swing(1, d.Time, Cut.Chop, 0, 5f);
            Both(new DuelPose { Shield = Guard.High }, default, 0.4f);
            Assert.AreEqual(Outcome.Blocked, d.Events.First(e => e.Kind == DuelEventKind.Landed).Outcome);
            Assert.Less(d.Line, line);
            Both(default, default, 1f);
            // player 2 steps aside from player 1's chop (their camera a bit late: the cut waits for it): the cutter staggers
            d.Events.Clear();
            d.Swing(0, d.Time, Cut.Chop, 0, 5f);
            Both(default, new DuelPose { Lean = 1, HeadX = 0.3f }, 0.6f, lag1: 0.12f);
            Assert.AreEqual(Outcome.Dodged, d.Events.First(e => e.Kind == DuelEventKind.Landed).Outcome);
            Assert.AreEqual(Act.Staggered, d.Hero.Act, "player 1 off balance");
            Both(default, default, 1.2f);
            // both cut at once: the blades meet
            line = d.Line;
            d.Events.Clear();
            d.Swing(0, d.Time, Cut.Slash, 1, 5f);
            d.Swing(1, d.Time, Cut.Slash, -1, 5f);
            Both(default, default, 0.5f);
            Assert.AreEqual(1, d.Events.Count(e => e.Kind == DuelEventKind.Clash));
            Assert.AreEqual(line, d.Line, 1e-5f);
        }

        [Test]
        public void Together_EachOfTwoPlayersCutsPushesLess_TheOpponentAttacksMore()
        {
            var one = SwordLevel.For(SwordDifficulty.Medium, 5);
            var two = SwordLevel.For(SwordDifficulty.Medium, 5, together: true);
            Assert.AreEqual(one.PushOnFoe * 0.7f, two.PushOnFoe, 1e-5f);
            Assert.Less(two.AttackGap, one.AttackGap);
        }

        // ------------------------------------------------------------------ the climb and its balance

        [Test]
        public void TheClimb_GetsStrongerDuelByDuel_HardIsStrongFromTheStart()
        {
            for (int i = 1; i < SwordCampaign.Fights; i++)
                foreach (SwordDifficulty d in Enum.GetValues(typeof(SwordDifficulty)))
                    Assert.Greater(SwordLevel.StrengthOf(d, i), SwordLevel.StrengthOf(d, i - 1));
            Assert.Greater(SwordLevel.StrengthOf(SwordDifficulty.Hard, 0), SwordLevel.StrengthOf(SwordDifficulty.Easy, SwordCampaign.Fights / 2));
            Assert.AreEqual(12, SwordCampaign.Fights);
            foreach (var s in SwordCampaign.Stages)
            {
                Assert.AreEqual(3, s.Opponents.Length);
                Assert.Greater(s.Opponents[2].Specials.Length, 0, $"{s.Id}'s champion has a power attack");
            }
        }

        [Test]
        public void Balance_ByDifficulty()
        {
            var table = Table(6);
            Console.WriteLine(table.text);
            int W(string player, SwordDifficulty d, int column) => table.wins[(player, d, column)];
            // anyone who tries wins easy's first duel; the careful child gets through easy
            foreach (var p in new[] { "perfect", "good", "careful child", "child" }) Assert.GreaterOrEqual(W(p, SwordDifficulty.Easy, 0), 5, p);
            Assert.GreaterOrEqual(W("careful child", SwordDifficulty.Easy, 2), 4);
            // doing nothing, or only holding up a shield, never wins
            foreach (SwordDifficulty d in Enum.GetValues(typeof(SwordDifficulty)))
                for (int c = 0; c < 3; c++)
                {
                    Assert.AreEqual(0, W("still", d, c), $"still {d} {c}");
                    Assert.AreEqual(0, W("turtle", d, c), $"turtle {d} {c}");
                }
            // flailing without defending: easy's start, rarely the top of medium (Superboks!: 1 of 6; here 2 of 6, within
            // the noise of six runs), nothing on hard's end
            Assert.GreaterOrEqual(W("masher", SwordDifficulty.Easy, 0), 4);
            Assert.LessOrEqual(W("masher", SwordDifficulty.Medium, 2), 2);
            Assert.AreEqual(0, W("masher", SwordDifficulty.Hard, 2));
            // a good player gets through medium, a perfect one through hard
            Assert.GreaterOrEqual(W("good", SwordDifficulty.Medium, 2), 4);
            Assert.GreaterOrEqual(W("perfect", SwordDifficulty.Hard, 2), 5);
        }

        static readonly int[] Columns = { 0, SwordCampaign.Fights / 2, SwordCampaign.Fights - 1 };

        static (string text, Dictionary<(string, SwordDifficulty, int), int> wins) Table(int runs)
        {
            var sb = new StringBuilder();
            var wins = new Dictionary<(string, SwordDifficulty, int), int>();
            sb.AppendLine($"wins of {runs} (minutes, falls, cuts landed/thrown, hits taken), duels {string.Join(" / ", Columns)}");
            foreach (SwordDifficulty d in Enum.GetValues(typeof(SwordDifficulty)))
            {
                sb.AppendLine(d.ToString());
                foreach (var player in DuelSim.Players)
                {
                    sb.Append($"  {player.Name,-14}");
                    for (int c = 0; c < Columns.Length; c++)
                    {
                        int won = 0, falls = 0, landed = 0, thrown = 0, hits = 0;
                        float minutes = 0f;
                        for (int s = 0; s < runs; s++)
                        {
                            var r = DuelSim.Run(SwordLevel.For(d, Columns[c]), player, 100 + s * 31 + c);
                            if (r.Won) won++;
                            minutes += r.Seconds / 60f;
                            falls += r.Falls;
                            landed += r.Landed;
                            thrown += r.Thrown;
                            hits += r.HitsTaken;
                        }
                        wins[(player.Name, d, c)] = won;
                        sb.Append($"  {won}/{runs} ({minutes / runs:0.0}m {falls / (float)runs:0.0}f {landed / runs}/{thrown / runs} {hits / runs}h)");
                    }
                    sb.AppendLine();
                }
            }
            return (sb.ToString(), wins);
        }

        [Test]
        public void Versus_EvenPlayersAreEven_AGoodPlayerBeatsAChild()
        {
            var level = SwordLevel.ForVersus(SwordDifficulty.Medium);
            int even = 0, goodWins = 0;
            float minutes = 0f;
            const int runs = 16;
            for (int s = 0; s < runs; s++)
            {
                var r = DuelSim.RunVersus(level, DuelSim.Good, DuelSim.Good, 200 + s);
                if (r.Won) even++;
                minutes += r.Seconds / 60f;
                if (DuelSim.RunVersus(level, DuelSim.Good, DuelSim.Child, 300 + s).Won) goodWins++;
            }
            Console.WriteLine($"versus: good vs good {even}/{runs} for player 1, {minutes / runs:0.0} min a duel; good vs child {goodWins}/{runs}");
            Assert.That(even, Is.InRange(4, 12), "two good players: either may win");
            Assert.GreaterOrEqual(goodWins, 11, "a good player beats a child mostly");
            Assert.That(minutes / runs, Is.InRange(0.5f, 5f), "a duel takes minutes");
        }

        [Test, Explicit("Diagnostic: the balance table for every duel of the climb, two players")]
        public void Report_EveryDuel()
        {
            var sb = new StringBuilder();
            foreach (SwordDifficulty d in Enum.GetValues(typeof(SwordDifficulty)))
            foreach (var player in new[] { DuelSim.Good, DuelSim.Child })
            {
                sb.Append($"{d} {player.Name}:");
                for (int i = 0; i < SwordCampaign.Fights; i++)
                {
                    int won = 0;
                    for (int s = 0; s < 6; s++) if (DuelSim.Run(SwordLevel.For(d, i), player, 50 + s * 7).Won) won++;
                    sb.Append($" {won}");
                }
                sb.AppendLine();
            }
            Console.WriteLine(sb);
        }

        [Test, Explicit("Diagnostic: one duel's story, the good player against a middle opponent")]
        public void Report_OneDuel()
        {
            var r = DuelSim.Run(SwordLevel.For(SwordDifficulty.Medium, 6), DuelSim.Good, 11);
            Console.WriteLine(r);
        }
    }
}
