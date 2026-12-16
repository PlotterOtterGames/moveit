using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Sword.Tests
{
    /// <summary><see cref="SpeedSlice"/>'s rules one by one, then whole matches between simulated players
    /// (<see cref="SliceSim"/>).</summary>
    public sealed class SpeedSliceTests
    {
        const float Dt = 1f / 60f;

        /// <summary>A match stepped up to its first arrow (two players unless <paramref name="cpu"/>).</summary>
        static SpeedSlice ToArrow(SliceLevel level, int seed = 1)
        {
            var m = new SpeedSlice(level, seed);
            for (int i = 0; i < 60 * 10 && m.Phase != SlicePhase.Arrow; i++)
            {
                m.Step(Dt);
                for (int p = 0; p < 2; p++) m.SawUntil(p, m.Time);
            }
            Assert.AreEqual(SlicePhase.Arrow, m.Phase, "the arrow shows");
            return m;
        }

        static void Run(SpeedSlice m, float seconds, bool saw = true)
        {
            for (float t = 0; t < seconds; t += Dt)
            {
                m.Step(Dt);
                if (saw) for (int p = 0; p < 2; p++) m.SawUntil(p, m.Time);
            }
        }

        static Vector2 Dir(SliceWay w) => SliceLevel.DirectionOf(w);
        static Vector2 Opposite(SliceWay w) => -SliceLevel.DirectionOf(w);
        static List<SliceEvent> Of(SpeedSlice m, SliceEventKind k) => m.Events.Where(e => e.Kind == k).ToList();

        [Test]
        public void ARightCut_First_Scores_TheThingIsCut()
        {
            var m = ToArrow(SliceLevel.ForVersus(SwordDifficulty.Medium));
            m.Cut(1, m.Time + 0.3, Dir(m.Way), 5f);
            m.Cut(0, m.Time + 0.2, Dir(m.Way), 5f);
            Run(m, 0.5f);
            Assert.AreEqual(1, m.Sides[0].Points, "the earlier cut");
            Assert.AreEqual(0, m.Sides[1].Points);
            Assert.AreEqual(0, m.Cutter);
            var s = Of(m, SliceEventKind.Sliced).Single();
            Assert.AreEqual(0.2f, s.Reaction, 0.02f, "its reaction from the arrow");
            Assert.AreEqual(SlicePhase.Cut, m.Phase);
        }

        [Test]
        public void TheEarlierCut_Wins_EvenSeenLater_TheCameraIsWaitedFor()
        {
            var m = ToArrow(SliceLevel.ForVersus(SwordDifficulty.Medium));
            double arrow = m.ArrowAt;
            // player 1's cut at +0.5 is told at once; player 0's camera is behind: only up to +0.3 so far
            m.Cut(1, arrow + 0.5, Dir(m.Way), 5f);
            for (int i = 0; i < 40; i++)
            {
                m.Step(Dt);
                m.SawUntil(1, m.Time);
                m.SawUntil(0, Math.Min(m.Time - 0.2, arrow + 0.3));
            }
            Assert.AreEqual(SlicePhase.Arrow, m.Phase, "no point while player 0's camera hasn't told that moment");
            // then player 0's cut at +0.42 arrives
            m.Cut(0, arrow + 0.42, Dir(m.Way), 5f);
            Run(m, 0.1f);
            Assert.AreEqual(1, m.Sides[0].Points, "the cut the camera saw first");
            Assert.AreEqual(0, m.Sides[1].Points);
        }

        [Test]
        public void TheComputersPoint_WaitsForTheCamera_ThePlayerWhoCutFirstWins()
        {
            var level = SliceLevel.For(SwordDifficulty.Hard, SwordCampaign.Fights - 1);
            level.Mistake = 0f;
            var m = ToArrow(level);
            double cpu = m.CpuCutAt;
            Assert.Greater(cpu - m.ArrowAt, SliceLevel.ReactionFloor, "never quicker than a person");
            // the player cut 0.05 s before the computer, the camera tells it 0.17 s later
            double at = cpu - 0.05;
            while (m.Time < at + 0.17)
            {
                m.Step(Dt);
                m.SawUntil(0, m.Time - 0.17);
            }
            Assert.AreEqual(SlicePhase.Arrow, m.Phase, "the computer's cut waits for the player's camera");
            m.Cut(0, at, Dir(m.Way), 6f);
            m.Step(Dt);
            Assert.AreEqual(1, m.Sides[0].Points, "the player was first");
            // a player whose camera says nothing: the computer's point comes CameraWait after its cut
            var n = ToArrow(level, 5);
            double c2 = n.CpuCutAt;
            while (n.Phase == SlicePhase.Arrow && n.Time < c2 + 1) n.Step(Dt);
            Assert.AreEqual(1, n.Sides[1].Points);
            Assert.AreEqual(c2 + level.CameraWait, n.Time, 0.03, "given after the camera's wait");
        }

        [Test]
        public void AWrongCut_BouncesOff_TheCutterIsStunned_ThenCanCutAgain()
        {
            var level = SliceLevel.ForVersus(SwordDifficulty.Medium);
            var m = ToArrow(level);
            double a = m.ArrowAt;
            var wrong = level.Ways.First(w => !level.Matches(m.Way, Dir(w)));
            m.Cut(0, a + 0.3, Dir(wrong), 5f);
            m.Cut(0, a + 0.3 + level.Stun - 0.1, Dir(m.Way), 5f);   // still bouncing: nothing
            Run(m, level.Stun + 0.3f);
            Assert.AreEqual(1, Of(m, SliceEventKind.Wrong).Count, "the wrong cut");
            Assert.AreEqual(0, m.Sides[0].Points, "a cut while stunned is nothing");
            Assert.AreEqual(1, m.Sides[0].Ignored);
            m.Cut(0, m.Time, Dir(m.Way), 5f);
            Run(m, 0.1f);
            Assert.AreEqual(1, m.Sides[0].Points, "after the stun");
        }

        [Test]
        public void ACutBeforeTheArrow_IsAGuess_Stunned()
        {
            var level = SliceLevel.ForVersus(SwordDifficulty.Easy);
            var m = new SpeedSlice(level, 3);
            while (m.Phase != SlicePhase.Waiting) { m.Step(Dt); m.SawUntil(0, m.Time); m.SawUntil(1, m.Time); }
            m.Cut(0, m.Time, Dir(SliceWay.Down), 5f);
            Run(m, 0.05f);
            Assert.AreEqual(1, Of(m, SliceEventKind.Early).Count);
            Assert.IsTrue(m.Sides[0].Stunned(m.Time));
            // the arrow, then player 1 cuts while player 0 is still stunned
            while (m.Phase != SlicePhase.Arrow) { m.Step(Dt); m.SawUntil(0, m.Time); m.SawUntil(1, m.Time); }
            if (m.Sides[0].Stunned(m.Time)) m.Cut(0, m.Time, Dir(m.Way), 6f);
            m.Cut(1, m.Time + 0.4, Dir(m.Way), 4f);
            Run(m, 0.6f);
            Assert.AreEqual(1, m.Sides[1].Points);
        }

        [Test]
        public void TheSwordDrawnBack_ThenCutTheRightWay_IsNoMistake_AMashersEvenSwingsAre()
        {
            var level = SliceLevel.ForVersus(SwordDifficulty.Medium);
            for (int seed = 1; seed < 40; seed++)
            {
                var m = ToArrow(level, seed);
                if (m.Way is not (SliceWay.Left or SliceWay.Right)) continue;
                double a = m.ArrowAt;
                // drawn back the other way at 3 torso lengths a second, then the cut at 5
                m.Cut(0, a + 0.3, Opposite(m.Way), 3f);
                m.Cut(0, a + 0.55, Dir(m.Way), 5f);
                Run(m, 1f);
                Assert.AreEqual(1, m.Sides[0].Points, "a wind-up is no mistake");
                Assert.AreEqual(1, m.Sides[0].WindUps);
                // a masher: both ways equally fast
                var n = ToArrow(level, seed);
                n.Cut(0, a + 0.3, Opposite(n.Way), 5f);
                n.Cut(0, a + 0.55, Dir(n.Way), 5f);
                Run(n, 1f);
                Assert.AreEqual(0, n.Sides[0].Points, "the same speed both ways is a wrong cut, then stunned");
                Assert.AreEqual(1, n.Sides[0].Wrong);
                return;
            }
            Assert.Fail("no thing to cut across in 40 matches");
        }

        [Test]
        public void TheFirstToTen_Wins_AMatchPointBefore()
        {
            var m = ToArrow(SliceLevel.ForVersus(SwordDifficulty.Medium));
            var all = new List<SliceEvent>();
            for (int k = 0; k < 10; k++)
            {
                while (m.Phase != SlicePhase.Arrow) { m.Step(Dt); m.SawUntil(0, m.Time); m.SawUntil(1, m.Time); all.AddRange(m.Events); m.Events.Clear(); }
                m.Cut(0, m.Time, Dir(m.Way), 5f);
                Run(m, 0.05f);
                all.AddRange(m.Events);
                m.Events.Clear();
            }
            Run(m, 2f);
            Assert.AreEqual(10, m.Sides[0].Points);
            Assert.AreEqual(0, m.Winner);
            Assert.AreEqual(SlicePhase.Over, m.Phase);
            Assert.AreEqual(1, all.Count(e => e.Kind == SliceEventKind.MatchPoint && e.Player == 0), "match point once, at nine");
            Assert.AreEqual(1, all.Count(e => e.Kind == SliceEventKind.Over));
        }

        [Test]
        public void TheComputer_OnWiisCurves_SlowestOnEasy_QuickestOnHard_ARubberBand()
        {
            float easy0 = SliceLevel.For(SwordDifficulty.Easy, 0).CpuTime(0f);
            float easy11 = SliceLevel.For(SwordDifficulty.Easy, SwordCampaign.Fights - 1).CpuTime(0f);
            float medium11 = SliceLevel.For(SwordDifficulty.Medium, SwordCampaign.Fights - 1).CpuTime(0f);
            float hard11 = SliceLevel.For(SwordDifficulty.Hard, SwordCampaign.Fights - 1).CpuTime(0f);
            Debug.Log($"[Slice] computer's time from the arrow: Easy {easy0:0.00} .. {easy11:0.00} s, Medium .. {medium11:0.00}, Hard .. {hard11:0.00}");
            Assert.Greater(easy0, 2f, "the gentlest");
            Assert.Greater(easy0, easy11);
            Assert.Greater(easy11, medium11);
            Assert.Greater(medium11, hard11);
            Assert.That(hard11, Is.InRange(0.65f, 0.85f), "the strongest: a sharp adult's");
            var top = SliceLevel.For(SwordDifficulty.Hard, SwordCampaign.Fights - 1);
            Assert.Less(top.CpuTime(WiiSpeedSlice.Band(5)), top.CpuTime(0f), "behind: quicker");
            Assert.Greater(top.CpuTime(WiiSpeedSlice.Band(-5)), top.CpuTime(0f), "ahead: slower");
            Assert.GreaterOrEqual(top.Reaction(1f), SliceLevel.ReactionFloor, "never quicker than a person and the camera");
            Assert.AreEqual(3, SliceLevel.For(SwordDifficulty.Easy, 0).Ways.Length, "Easy: across and down");
            Assert.AreEqual(5, SliceLevel.For(SwordDifficulty.Hard, 0).Ways.Length, "the diagonals too");
        }

        [Test]
        public void TheComputer_SometimesCutsTheWrongWay_AndIsStunnedToo()
        {
            int wrong = 0, things = 0;
            for (int seed = 0; seed < 30; seed++)
            {
                var level = SliceLevel.For(SwordDifficulty.Easy, 0);
                var r = new SpeedSlice(level, seed);
                for (int i = 0; i < 60 * 180 && r.Phase != SlicePhase.Over; i++) { r.Step(Dt); r.SawUntil(0, r.Time); }
                wrong += r.Sides[1].Wrong;
                things += r.Things;
                Assert.AreEqual(1, r.Winner, "nobody playing: the computer wins");
            }
            Assert.That(wrong / (float)things, Is.InRange(0.05f, 0.2f), "Easy's gentlest mixes it up now and then");
        }

        /// <summary>Whole matches (wins of 6 against the first, middle and last rival of each difficulty).</summary>
        [Test]
        public void Balance_ByDifficulty()
        {
            var sb = new StringBuilder("Speed Slice: wins of 6 against rivals 1 / 6 / 12 (mean score, minutes)\n");
            var wins = new Dictionary<(string, SwordDifficulty, int), int>();
            int[] rivals = { 0, 5, SwordCampaign.Fights - 1 };
            foreach (var prof in SliceProfile.All)
            {
                sb.Append($"  {prof.Name,-14}");
                foreach (SwordDifficulty d in Enum.GetValues(typeof(SwordDifficulty)))
                {
                    foreach (int rival in rivals)
                    {
                        int w = 0;
                        float mine = 0, theirs = 0, minutes = 0;
                        for (int seed = 0; seed < 6; seed++)
                        {
                            var r = SliceSim.Play(SliceLevel.For(d, rival), prof, null, 100 + seed * 31 + rival);
                            if (r.Winner == 0) w++;
                            mine += r.Score0;
                            theirs += r.Score1;
                            minutes += r.Minutes;
                        }
                        wins[(prof.Name, d, rival)] = w;
                        sb.Append($" {w}");
                        if (rival == rivals[rivals.Length - 1]) sb.Append($" ({mine / 6f:0.0}-{theirs / 6f:0.0}, {minutes / 6f:0.0} min) |");
                    }
                }
                sb.Append('\n');
            }
            Debug.Log(sb.ToString());

            // everyone who reads the arrow beats Easy's first rival; nobody who doesn't
            foreach (var p in new[] { "perfect", "good", "careful child", "child" }) Assert.GreaterOrEqual(wins[(p, SwordDifficulty.Easy, 0)], 5, p);
            Assert.AreEqual(0, wins[("still", SwordDifficulty.Easy, 0)]);
            Assert.LessOrEqual(wins[("masher", SwordDifficulty.Medium, 0)], 1, "a masher doesn't get past Medium");
            Assert.LessOrEqual(wins[("masher", SwordDifficulty.Hard, 0)], 0);
            // the ladder climbs: a good player beats Medium; the last rival of Hard takes a sharp one
            Assert.GreaterOrEqual(wins[("good", SwordDifficulty.Medium, SwordCampaign.Fights - 1)], 5);
            Assert.GreaterOrEqual(wins[("perfect", SwordDifficulty.Hard, SwordCampaign.Fights - 1)], 5);
            Assert.LessOrEqual(wins[("child", SwordDifficulty.Hard, SwordCampaign.Fights - 1)], 1, "Hard's last isn't a child's");
        }

        [Test]
        public void Versus_TwoPlayers_TheQuickerReaderWinsMostly()
        {
            int goodVsChild = 0, goodVsGood = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                if (SliceSim.Play(SliceLevel.ForVersus(SwordDifficulty.Medium), SliceProfile.Good, SliceProfile.Child, 300 + seed).Winner == 0) goodVsChild++;
                if (SliceSim.Play(SliceLevel.ForVersus(SwordDifficulty.Medium), SliceProfile.Good, SliceProfile.Good, 400 + seed).Winner == 0) goodVsGood++;
            }
            Debug.Log($"[Slice] versus: a good player beat a child {goodVsChild}/8, another good player {goodVsGood}/8");
            Assert.GreaterOrEqual(goodVsChild, 7);
            Assert.That(goodVsGood, Is.InRange(2, 6), "even");
        }

        [Test]
        public void TheLadder_BeatingARivalOpensTheNext_SavedApartFromTheClimb()
        {
            var p = new SliceProgress();
            Assert.IsTrue(p.Unlocked(SwordDifficulty.Medium, 0));
            Assert.IsFalse(p.Unlocked(SwordDifficulty.Medium, 1), "the second rival waits");
            var lost = p.Record(SwordDifficulty.Medium, 0, false, 0.9f);
            Assert.IsFalse(lost.NewRecord, "the first time is no record to beat");
            Assert.IsFalse(p.Unlocked(SwordDifficulty.Medium, 1));
            var won = p.Record(SwordDifficulty.Medium, 0, true, 0.7f);
            Assert.AreEqual(1, won.NewRival);
            Assert.IsTrue(won.NewRecord, "quicker than before");
            Assert.AreEqual(1, p.Selected[(int)SwordDifficulty.Medium], "the map moves on to the new rival");
            Assert.IsFalse(p.Unlocked(SwordDifficulty.Hard, 1), "each difficulty its own ladder");
            Assert.AreEqual(-1, p.Record(SwordDifficulty.Medium, 0, true, 1f).NewRival, "beating an old rival again opens nothing");
            for (int i = 1; i < SliceProgress.Rivals; i++) p.Record(SwordDifficulty.Medium, i, true, 0.8f);
            Assert.IsTrue(p.LadderDone(SwordDifficulty.Medium));
            p.Players = 1;
            var back = SliceProgress.Load(p.Save());
            Assert.AreEqual(p.Save(), back.Save());
            Assert.AreEqual(SliceProgress.Rivals, back.Beaten[(int)SwordDifficulty.Medium]);
            Assert.AreEqual(0.7f, back.Fastest[(int)SwordDifficulty.Medium], 0.001f);
            Assert.IsTrue(float.IsPositiveInfinity(back.Fastest[0]));
            Assert.AreEqual(0, SliceProgress.Load("s1;000").Beaten[0], "anything else is no save of ours");
            Assert.AreEqual(0, SliceProgress.Load("c1;99,x").Beaten[0]);
        }
    }
}
