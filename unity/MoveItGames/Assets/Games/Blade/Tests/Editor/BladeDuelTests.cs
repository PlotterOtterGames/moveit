using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>Wii's duel (docs/wii-sword.md "Running the duel in Dolphin"): the guard across a cut stops it, along it lets it
    /// through; a cut carries its duellist in and pushes the other along it by its speed; a blocked cutter recoils and a cut
    /// into that lands; two cuts at once clash. Ours: driven back to its tree a duellist is cornered, the next hit takes its sword and
    /// the round; after 45 seconds whoever gained ground has it, with nobody ahead the next hit decides; first to two.</summary>
    public class BladeDuelTests
    {
        static readonly Vector2 Across = new Vector2(1f, 0f), Down = new Vector2(0f, -1f);

        static BladeDuel Fighting()
        {
            var duel = new BladeDuel();
            Run(duel, BladeRules.ReadySeconds + 1.6f);  // in, and walked to the hover gap
            Assert.AreEqual(DuelPhase.Fighting, duel.Phase);
            return duel;
        }

        static List<DuelEvent> Run(BladeDuel duel, float seconds)
        {
            var seen = new List<DuelEvent>();
            for (float t = 0f; t < seconds; t += BladeRules.Frame)
            {
                duel.Step(BladeRules.Frame);
                seen.AddRange(duel.Events);
            }
            return seen;
        }

        static DuelEvent? First(List<DuelEvent> events, DuelEventKind kind)
        {
            foreach (var e in events) if (e.Kind == kind) return e;
            return null;
        }

        [Test]
        public void AGuardAcrossACut_StopsIt_AlongIt_LetsItThrough()
        {
            Assert.IsTrue(BladeRules.Stops(90f, Across), "upright guard, a slash across");
            Assert.IsFalse(BladeRules.Stops(0f, Across), "level guard, a slash along it");
            Assert.IsTrue(BladeRules.Stops(0f, Down), "level guard (overhead), a chop");
            Assert.IsFalse(BladeRules.Stops(90f, Down), "upright guard, a chop along it");
            Assert.IsFalse(BladeRules.Stops(45f, new Vector2(1f, 1f)), "diagonal along");
            Assert.IsTrue(BladeRules.Stops(45f, new Vector2(1f, -1f)), "diagonal across");
            // Wii's 50 degrees about the cut's turning axis = crossing its way by more than 40
            Assert.IsTrue(BladeRules.Stops(41f, Across));
            Assert.IsFalse(BladeRules.Stops(39f, Across));
            Assert.IsTrue(BladeRules.Stops(139f, Across));
            Assert.IsFalse(BladeRules.Stops(141f, Across));
        }

        [Test]
        public void TheOtherSeesItMirrored()
        {
            Assert.AreEqual(new Vector2(-1f, 0f), BladeRules.AsOtherSees(Across));
            Assert.AreEqual(Down, BladeRules.AsOtherSees(Down));
            Assert.AreEqual(135f, BladeRules.AsOtherSees(45f), 1e-4f);
            Assert.AreEqual(90f, BladeRules.AsOtherSees(90f), 1e-4f);
        }

        [Test]
        public void HitClasses_AreWiis()
        {
            Assert.AreEqual(1, BladeRules.ClassOf(7.9f));
            Assert.AreEqual(2, BladeRules.ClassOf(8f));
            Assert.AreEqual(2, BladeRules.ClassOf(12.9f));
            Assert.AreEqual(3, BladeRules.ClassOf(13f));
        }

        [Test]
        public void TheyWalkIn_AndHover_OutOfReach()
        {
            var duel = Fighting();
            Assert.AreEqual(BladeRules.HoverGap, duel.Gap, 0.05f);
            Assert.Greater(duel.Gap, BladeRules.Reach, "hovering, neither can reach the other without a lunge");
        }

        [Test]
        public void ACut_CarriesItsDuellistIn_LandsAndPushesTheOtherAlongIt()
        {
            var duel = Fighting();
            var a = duel.Duellists[0];
            var b = duel.Duellists[1];
            var bFrom = b.Position;
            Assert.IsTrue(duel.StartCut(0, Cut.Of(Across, 12f)));
            var events = Run(duel, BladeRules.LungeSeconds + 0.05f);
            var hit = First(events, DuelEventKind.Hit);
            Assert.IsTrue(hit.HasValue, "it landed");
            Assert.AreEqual(2, hit.Value.Class, "12 a frame is Wii's medium");
            Assert.Less(duel.Gap, BladeRules.Reach + 0.4f, "the lunge carried it in");
            float pushed = 0f, side = 0f;
            for (int i = 0; i < 48; i++)
            {
                Run(duel, BladeRules.Frame);
                pushed = Mathf.Max(pushed, Vector2.Distance(b.Position, bFrom));
                side = Mathf.Max(side, Vector2.Dot(b.Position - bFrom, a.Right));
            }
            Assert.AreEqual(BladeRules.PushPerSpeed * 12f, pushed, 0.25f, "pushed by its speed (Wii's ~0.7 m for a medium hit)");
            // along the cut: a slash to the cutter's right pushes the other to the cutter's right too
            Assert.Greater(side, 0.05f, "pushed along the way the blade went");
            Assert.AreEqual(Stance.Ready, b.Stance, "the hurt wore off");
        }

        [Test]
        public void HarderCuts_PushFurther()
        {
            float Push(float speed)
            {
                var duel = Fighting();
                var from = duel.Duellists[1].Position;
                duel.StartCut(0, Cut.Of(Down, speed));
                Run(duel, 1f);
                return Vector2.Distance(duel.Duellists[1].Position, from);
            }
            float light = Push(6f), medium = Push(11f), heavy = Push(18f);
            Assert.Less(light, medium);
            Assert.Less(medium, heavy);
        }

        [Test]
        public void AGuardAcross_StopsTheCut_TheCutterRecoils_AndACutIntoTheRecoilLands()
        {
            var duel = Fighting();
            duel.Duellists[1].Input = DuelInput.Guarding(90f);
            Run(duel, 0.1f);
            Assert.AreEqual(Stance.Guard, duel.Duellists[1].Stance);
            duel.StartCut(0, Cut.Of(Across, 14f));
            var events = Run(duel, BladeRules.LungeSeconds + 0.05f);
            Assert.IsTrue(First(events, DuelEventKind.Blocked).HasValue);
            Assert.IsFalse(First(events, DuelEventKind.Hit).HasValue);
            Assert.AreEqual(Stance.Recoil, duel.Duellists[0].Stance, "its sword knocked back: open");
            // the blocker strikes back at once (Wii's counter)
            duel.Duellists[1].Input = default;
            Run(duel, BladeRules.Frame * 2);
            Assert.IsTrue(duel.StartCut(1, Cut.Of(Down, 12f)));
            events = Run(duel, BladeRules.LungeSeconds + 0.05f);
            var hit = First(events, DuelEventKind.Hit);
            Assert.IsTrue(hit.HasValue && hit.Value.Duellist == 1, "it lands: the recoiling one can't guard");
            Assert.IsTrue(hit.Value.Counter);
        }

        [Test]
        public void ARecoilingDuellist_GetsItsGuardUpOnlyLateInTheRecoil_AndStillWalksBack()
        {
            // Wii's stagger defence: the strong ones guard again out of a recoil (ours: from StaggerGuardAfter on)
            var duel = Fighting();
            float gapBefore = duel.Gap;
            var cutter = duel.Duellists[0];
            duel.Duellists[1].Input = DuelInput.Guarding(90f);
            Run(duel, 0.1f);
            duel.StartCut(0, Cut.Of(Across, 14f));
            Run(duel, BladeRules.LungeSeconds + 0.05f);
            Assert.AreEqual(Stance.Recoil, cutter.Stance);
            cutter.Input = DuelInput.Guarding(0f);  // it tries to guard at once
            Run(duel, BladeRules.StaggerGuardAfter - 0.25f);
            Assert.AreEqual(Stance.Recoil, cutter.Stance, "not yet: still knocked back and open");
            Run(duel, 0.3f);
            Assert.AreEqual(Stance.Guard, cutter.Stance, "late in the recoil the guard comes up");
            Run(duel, 1.5f);
            Assert.AreEqual(gapBefore, duel.Gap, 0.25f, "a blocked lunge gains no ground: it walks back behind its guard");
        }

        [Test]
        public void AHeldSword_WithoutTheGuard_StopsNothing()
        {
            // measured in Dolphin: a sword held upright without B was hit by the slash an upright guard stops
            var duel = Fighting();
            duel.Duellists[1].Input = DuelInput.Holding(new Vector2(0.3f, -0.2f), 90f, 1f);
            Run(duel, 0.1f);
            duel.StartCut(0, Cut.Of(Across, 14f));
            var events = Run(duel, BladeRules.LungeSeconds + 0.05f);
            Assert.IsTrue(First(events, DuelEventKind.Hit).HasValue);
            Assert.IsFalse(BladeRules.HeldSwordBlocks);
        }

        [Test]
        public void AGuardAlongTheCut_LetsItThrough()
        {
            var duel = Fighting();
            duel.Duellists[1].Input = DuelInput.Guarding(0f);  // level: a slash across goes along it
            Run(duel, 0.1f);
            duel.StartCut(0, Cut.Of(Across, 12f));
            var events = Run(duel, BladeRules.LungeSeconds + 0.05f);
            Assert.IsTrue(First(events, DuelEventKind.Hit).HasValue);
        }

        [Test]
        public void TheGuardIsMirroredBetweenThem()
        {
            // a diagonal cut down to the cutter's right (its view) comes down to the defender's left: its line rises to the
            // defender's right (45 in its view), so a guard there lies along it and one rising to its left (135) across it
            var way = new Vector2(1f, -1f);
            foreach (var (guard, stops) in new[] { (45f, false), (135f, true) })
            {
                var duel = Fighting();
                duel.Duellists[1].Input = DuelInput.Guarding(guard);
                Run(duel, 0.1f);
                duel.StartCut(0, Cut.Of(way, 12f));
                var events = Run(duel, BladeRules.LungeSeconds + 0.05f);
                Assert.AreEqual(stops, First(events, DuelEventKind.Blocked).HasValue, $"guard {guard}");
            }
        }

        [Test]
        public void TwoCutsAtOnce_Clash()
        {
            var duel = Fighting();
            duel.StartCut(0, Cut.Of(Across, 12f));
            duel.StartCut(1, Cut.Of(Down, 12f));
            var events = Run(duel, BladeRules.LungeSeconds + 0.05f);
            Assert.IsTrue(First(events, DuelEventKind.Clash).HasValue);
            Assert.IsFalse(First(events, DuelEventKind.Hit).HasValue);
            Assert.AreEqual(Stance.Clash, duel.Duellists[0].Stance);
            Assert.AreEqual(Stance.Clash, duel.Duellists[1].Stance);
        }

        [Test]
        public void ACutThatGoesPast_Misses()
        {
            var duel = Fighting();
            var cut = Cut.Of(Across, 12f);
            cut.Reaches = false;
            duel.StartCut(0, cut);
            var events = Run(duel, BladeRules.LungeSeconds + 0.05f);
            Assert.IsTrue(First(events, DuelEventKind.Missed).HasValue);
            Assert.IsFalse(First(events, DuelEventKind.Hit).HasValue);
        }

        [Test]
        public void AWindup_IsOpen_AHitStopsTheCut()
        {
            var duel = Fighting();
            Assert.IsTrue(duel.StartCut(1, Cut.Of(Across, 15f), 0.8f));
            Assert.AreEqual(Stance.Windup, duel.Duellists[1].Stance);
            Run(duel, 0.1f);
            duel.StartCut(0, Cut.Of(Down, 12f));
            var events = Run(duel, 1f);
            var hit = First(events, DuelEventKind.Hit);
            Assert.IsTrue(hit.HasValue && hit.Value.Duellist == 0 && hit.Value.Counter);
            foreach (var e in events) Assert.IsFalse(e.Kind == DuelEventKind.Cut && e.Duellist == 1, "its cut was lost");
        }

        [Test]
        public void AFeint_ShowsAnotherCutFirst()
        {
            var duel = Fighting();
            var cut = Cut.Of(Down, 15f);
            cut.Feint = true;
            cut.ShownWay = Across;
            duel.StartCut(1, cut, 1f);
            Run(duel, 0.3f);
            Assert.AreEqual(Across, duel.Duellists[1].Cut.ShownWay);
            Run(duel, 0.4f);
            Assert.AreEqual(Down, duel.Duellists[1].Cut.ShownWay, "turned into its own before the lunge");
        }

        /// <summary>The second one this far back, the first at the hover gap before it.</summary>
        static void DriveBack(BladeDuel duel, float back)
        {
            duel.Duellists[1].Position = new Vector2(0f, back);
            duel.Duellists[0].Position = new Vector2(0f, back - BladeRules.HoverGap);
            duel.Duellists[0].WalkBack = duel.Duellists[1].WalkBack = 0f;
            Run(duel, BladeRules.Frame * 2);
        }

        [Test]
        public void DrivenBackToTheTree_ItsCornered_TheNextHitTakesItsSword_AndTheRound()
        {
            var duel = Fighting();
            DriveBack(duel, BladeRules.BackAt - BladeRules.Corner - 0.4f);
            var them = duel.Duellists[1];
            Assert.IsFalse(them.Cornered);
            duel.StartCut(0, Cut.Of(Down, 20f));
            var events = Run(duel, BladeRules.LungeSeconds + 0.6f);
            Assert.IsTrue(First(events, DuelEventKind.Hit).HasValue);
            Assert.IsTrue(First(events, DuelEventKind.Cornered).HasValue);
            Assert.IsFalse(First(events, DuelEventKind.Disarmed).HasValue, "the hit that corners it doesn't take the sword yet");
            Assert.LessOrEqual(them.Back, BladeRules.BackAt + 0.01f, "never past the tree");
            Run(duel, 0.3f);
            them.Position = new Vector2(0f, BladeRules.BackAt);
            them.WalkBack = 0f;
            duel.Duellists[0].Position = new Vector2(0f, BladeRules.BackAt - BladeRules.HoverGap);
            Assert.IsTrue(duel.StartCut(0, Cut.Of(Across, 6f)), "a light one is enough");
            events = Run(duel, BladeRules.LungeSeconds + 0.05f);
            var lost = First(events, DuelEventKind.Disarmed);
            Assert.IsTrue(lost.HasValue && lost.Value.Duellist == 1);
            Assert.AreEqual(Stance.Disarmed, them.Stance);
            events = Run(duel, BladeRules.DisarmSeconds + 0.05f);
            var won = First(events, DuelEventKind.RoundWon);
            Assert.IsTrue(won.HasValue && won.Value.Duellist == 0);
            Assert.AreEqual(1, duel.Duellists[0].Wins);
            Run(duel, BladeRules.AfterSeconds + 0.1f);
            Assert.AreEqual(2, duel.Round);
            Assert.AreEqual(-BladeRules.StartOffset, duel.Duellists[0].Position.y, 0.01f, "back where they start");
        }

        [Test]
        public void Cornered_AGuardStillStopsACut_AndAHitOfItsOwnGetsItOut()
        {
            var duel = Fighting();
            DriveBack(duel, BladeRules.BackAt - 0.2f);
            var them = duel.Duellists[1];
            Assert.IsTrue(them.Cornered);
            them.Input = DuelInput.Guarding(90f);
            Run(duel, 0.1f);
            duel.StartCut(0, Cut.Of(Across, 16f));
            var events = Run(duel, BladeRules.LungeSeconds + 0.05f);
            Assert.IsTrue(First(events, DuelEventKind.Blocked).HasValue);
            Assert.AreEqual(Stance.Guard, them.Stance);
            them.Input = default;
            for (int i = 0; i < 4 && them.Cornered; i++) { duel.StartCut(1, Cut.Of(Down, 16f)); Run(duel, 1.6f); }
            Assert.IsFalse(them.Cornered, $"it won ground back ({them.Back:0.00})");
        }

        [Test]
        public void ThrownAgainstTheTree_ItSaysSo()
        {
            var duel = Fighting();
            DriveBack(duel, BladeRules.BackAt - BladeRules.Corner - 0.1f);
            duel.StartCut(0, Cut.Of(Down, 22f));
            var events = Run(duel, 0.8f);
            Assert.IsTrue(First(events, DuelEventKind.Against).HasValue);
            Assert.IsFalse(First(events, DuelEventKind.Disarmed).HasValue);
        }

        [Test]
        public void NobodyLeavesTheWay()
        {
            var duel = Fighting();
            float widest = 0f;
            for (int i = 0; i < 12; i++)
            {
                duel.StartCut(i % 2, Cut.Of(Across, 18f));
                for (int k = 0; k < 60; k++)
                {
                    duel.Step(BladeRules.Frame);
                    foreach (var d in duel.Duellists) { widest = Mathf.Max(widest, Mathf.Abs(d.Position.x)); Assert.LessOrEqual(d.Back, BladeRules.BackAt + 0.001f); }
                }
            }
            Assert.Less(widest, BladeRules.Side + 0.25f);
        }

        [Test]
        public void FirstToTwoRounds_WinsTheMatch()
        {
            var duel = Fighting();
            for (int round = 0; round < 2; round++)
            {
                DriveBack(duel, BladeRules.BackAt - 0.1f);
                duel.StartCut(0, Cut.Of(Down, 22f));
                Run(duel, BladeRules.LungeSeconds + BladeRules.DisarmSeconds + BladeRules.AfterSeconds + BladeRules.ReadySeconds + 1.6f);
            }
            Assert.AreEqual(DuelPhase.Over, duel.Phase);
            Assert.AreEqual(0, duel.Winner);
        }

        [Test]
        public void AtTimeUp_WhoeverGainedGround_HasTheRound()
        {
            foreach (int ahead in new[] { 0, 1 })
            {
                var duel = Fighting();
                float by = ahead == 0 ? BladeRules.Ground + 0.2f : -BladeRules.Ground - 0.2f;
                foreach (var d in duel.Duellists) d.Position += new Vector2(0f, by);
                duel.SkipTo(0.05f);
                var events = Run(duel, 0.2f);
                Assert.IsTrue(First(events, DuelEventKind.TimeUp).HasValue);
                Assert.AreEqual(ahead, First(events, DuelEventKind.RoundWon).Value.Duellist);
            }
        }

        [Test]
        public void AtTimeUp_WithNobodyAhead_TheNextHitDecides()
        {
            var duel = Fighting();
            duel.SkipTo(0.05f);
            var events = Run(duel, 5f);
            Assert.IsTrue(First(events, DuelEventKind.LastHit).HasValue);
            Assert.IsTrue(duel.LastHit);
            Assert.AreEqual(DuelPhase.Fighting, duel.Phase);
            duel.StartCut(1, Cut.Of(Down, 6f));
            events = Run(duel, BladeRules.LungeSeconds + BladeRules.DisarmSeconds + 0.1f);
            Assert.AreEqual(0, First(events, DuelEventKind.Disarmed).Value.Duellist);
            Assert.AreEqual(1, First(events, DuelEventKind.RoundWon).Value.Duellist);
            Run(duel, BladeRules.AfterSeconds + 0.1f);
            Assert.IsFalse(duel.LastHit, "the next round starts afresh");
            Assert.AreEqual(BladeRules.RoundSeconds, duel.Clock, 0.05f);
        }

        [Test]
        public void OneRoundEach_TheThirdDecides()
        {
            var duel = Fighting();
            for (int round = 0; round < 2; round++)
            {
                Assert.IsFalse(duel.Deciding);
                foreach (var d in duel.Duellists) d.Position += new Vector2(0f, round == 0 ? 0.8f : -0.8f);
                duel.SkipTo(0.02f);
                Run(duel, 0.1f + BladeRules.AfterSeconds + BladeRules.ReadySeconds + 0.1f);
            }
            Assert.AreEqual(3, duel.Round);
            Assert.IsTrue(duel.Deciding);
        }

        [Test]
        public void AHeldDuel_WaitsForTheNextRound()
        {
            var duel = new BladeDuel { Holds = true };
            Run(duel, BladeRules.ReadySeconds + 0.2f);
            foreach (var d in duel.Duellists) d.Position += new Vector2(0f, 0.8f);
            duel.SkipTo(0.05f);
            Run(duel, 0.2f);
            Run(duel, BladeRules.AfterSeconds + 5f);
            Assert.AreEqual(DuelPhase.RoundOver, duel.Phase);
            duel.GoOn();
            Assert.AreEqual(DuelPhase.Ready, duel.Phase);
            Assert.AreEqual(2, duel.Round);
        }

        [Test]
        public void ASecondQuickCut_WaitsItsTurn_AndComes()
        {
            var duel = Fighting();
            Assert.IsTrue(duel.Want(0, Cut.Of(Across, 12f)));
            Run(duel, 0.2f);
            Assert.IsFalse(duel.Want(0, Cut.Of(Down, 14f)), "still busy with the first");
            var events = Run(duel, BladeRules.CutWaits);
            Assert.AreEqual(1, events.FindAll(e => e.Kind == DuelEventKind.Cut && e.Duellist == 0).Count, "it comes as soon as it can");
            Assert.Less(duel.Duellists[0].Cut.Way.y, -0.9f);
            events = Run(duel, 1.5f);
            Assert.AreEqual(0, events.FindAll(e => e.Kind == DuelEventKind.Cut && e.Duellist == 0).Count, "once");
        }

        [Test]
        public void APersonsBlade_IsThereSooner()
        {
            float Lands(float lunge)
            {
                var duel = Fighting();
                duel.Duellists[0].LungeSeconds = lunge;
                duel.StartCut(0, Cut.Of(Across, 12f));
                float at = duel.Time;
                for (int i = 0; i < 60; i++) foreach (var e in Run(duel, BladeRules.Frame)) if (e.Kind == DuelEventKind.Hit) return e.Time - at;
                return 9f;
            }
            Assert.Less(Lands(BladeRules.PersonLungeSeconds), Lands(BladeRules.LungeSeconds) - 0.03f);
        }
    }
}
