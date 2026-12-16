using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Sword.Tests
{
    /// <summary>Shpata!'s Showdown (2026-12-08, after Wii Sports Resort's): the enemies one at a time in front of the hero,
    /// their cuts judged as the duel's with the camera's lag, the hero's cuts, guards, openings, combos, balloons, the super,
    /// the boss, the hearts, the progress, and the balance on simulated players.</summary>
    public class ShowdownTests
    {
        static ShowdownLevel Level(SwordDifficulty d = SwordDifficulty.Medium, int stage = 0) => ShowdownLevel.For(d, stage);

        /// <summary>Steps <paramref name="s"/> for <paramref name="seconds"/>, telling it the player stood still in
        /// <paramref name="pose"/> (seen at once).</summary>
        static void Run(Showdown s, float seconds, DuelPose pose = default)
        {
            for (float t = 0f; t < seconds; t += 1f / 30f)
            {
                s.Pose(s.Time, pose);
                s.SawUntil(s.Time);
                s.Step(1f / 30f);
            }
        }

        static List<ShowdownEvent> Take(Showdown s)
        {
            var list = s.Events.ToList();
            s.Events.Clear();
            return list;
        }

        [Test]
        public void ASoldier_FallsToOneCut_IntoTheWater_TheNextStepsUp()
        {
            var level = Level();
            level.SoldierGuard = 0f;
            var s = new Showdown(level, 3);
            s.Begin();
            var first = s.Engaged;
            Assert.AreEqual(EnemyKind.Soldier, first.Kind, "the lake's first wave: soldiers");
            Assert.AreEqual(Showdown.SlotZ(0), first.Z, 1e-3f, "the one in front stands a duel's gap from the hero");
            s.Events.Clear();
            s.Swing(s.Time, Cut.Slash, 1, 5f);
            Run(s, 0.3f);
            var ev = Take(s);
            Assert.IsTrue(ev.Any(e => e.Kind == ShowdownEventKind.KnockedOut && e.Enemy == first.Id), "one cut knocks a soldier off");
            Assert.AreEqual(EnemyPlace.Falling, first.Place);
            Run(s, ShowdownLevel.StepSeconds + 0.2f);
            Assert.IsNotNull(s.Engaged, "the next one steps up");
            Assert.AreNotEqual(first, s.Engaged);
            Assert.AreEqual(EnemyPlace.Engaged, s.Engaged.Place);
            Assert.AreEqual(1, s.KnockedOut);
            Assert.AreEqual(1, s.Combo);
        }

        [Test]
        public void ABrute_TakesTwoCuts_OrOneHardCut()
        {
            var level = Level(SwordDifficulty.Easy);
            level.Waves = new[] { new[] { EnemyKind.Brute, EnemyKind.Brute } };
            var s = new Showdown(level, 4);
            s.Begin();
            var brute = s.Engaged;
            s.HoldGuard(Guard.Open);
            s.Swing(s.Time, Cut.Chop, 0, 5f);
            Run(s, 0.3f);
            Assert.AreEqual(1, brute.Life, "a plain cut: one of its two");
            Assert.AreEqual(EnemyPlace.Engaged, brute.Place);
            Run(s, 0.6f);
            s.Swing(s.Time, Cut.Slash, 1, 5f);
            Run(s, 0.3f);
            Assert.AreEqual(EnemyPlace.Falling, brute.Place, "the second cut");
            Run(s, ShowdownLevel.StepSeconds + 0.2f);
            var next = s.Engaged;
            Assert.AreEqual(EnemyKind.Brute, next.Kind);
            s.HoldGuard(Guard.Open);
            s.Swing(s.Time, Cut.Chop, 0, SwordLevel.BigFrom + 1f);
            Run(s, 0.3f);
            Assert.AreEqual(EnemyPlace.Falling, next.Place, "one hard cut (Wii's biggest class) counts two");
        }

        [Test]
        public void AGuard_BlocksTheCutItsShieldCovers_TheHeroRecoils_TwoHandsBreakIt()
        {
            var level = Level(SwordDifficulty.Medium);
            level.Waves = new[] { new[] { EnemyKind.Guard, EnemyKind.Guard, EnemyKind.Guard } };
            level.CounterRate = 0f;
            var s = new Showdown(level, 5);
            s.Begin();
            var g = s.Engaged;
            s.HoldGuard(Guard.High);
            s.Events.Clear();
            s.Swing(s.Time, Cut.Chop, 0, 5f);
            Run(s, 0.3f);
            var ev = Take(s);
            Assert.IsTrue(ev.Any(e => e.Kind == ShowdownEventKind.Cut && e.Outcome == Outcome.Blocked), "a chop into a shield held flat over the head bounces");
            Assert.IsTrue(ev.Any(e => e.Kind == ShowdownEventKind.Recoil), "the hero's sword knocked back (Wii's recoil)");
            Assert.AreEqual(1, g.Life);
            Assert.AreEqual(Act.Staggered, s.HeroAct, "the hero's sword knocked back");
            s.Swing(s.Time, Cut.Slash, 1, 5f);
            Run(s, 0.2f);
            Assert.AreEqual(1, s.Recoiling, "no cut until the sword is back");
            Run(s, level.HeroRecoil);
            s.Swing(s.Time, Cut.Slash, 1, 5f);
            Run(s, 0.3f);
            Assert.AreEqual(EnemyPlace.Falling, g.Place, "a slash goes under it");
            Run(s, ShowdownLevel.StepSeconds + 0.2f);
            var g2 = s.Engaged;
            s.HoldGuard(Guard.Front);
            s.Swing(s.Time, Cut.Slash, 1, 5f);
            Run(s, 0.3f);
            Assert.AreEqual(1, g2.Life, "a slash into an upright shield bounces");
            Run(s, level.HeroRecoil);
            s.Swing(s.Time, Cut.Cleave, 0, 5f);
            Run(s, 0.35f);
            Assert.AreEqual(EnemyPlace.Falling, g2.Place, "two hands break any guard");
            Assert.AreEqual(2, s.Bounced);
        }

        [Test]
        public void AGuard_StrikesBackIntoTheRecoil()
        {
            var level = Level(SwordDifficulty.Hard);
            level.Waves = new[] { new[] { EnemyKind.Guard } };
            level.CounterRate = 1f;
            var s = new Showdown(level, 6);
            s.Begin();
            var g = s.Engaged;
            s.HoldGuard(Guard.Front);
            s.Events.Clear();
            s.Swing(s.Time, Cut.Slash, 1, 5f);
            Run(s, 0.3f);
            var ev = Take(s);
            Assert.IsTrue(ev.Any(e => e.Kind == ShowdownEventKind.WindUp && e.Enemy == g.Id), "it strikes back at once");
            Assert.IsTrue(g.Attack.Quick, "a counter: the quick wind-up");
            Assert.Greater(g.ActLength, 0.55f, "still long enough to see and answer");
        }

        [Test]
        public void ItsCut_IsBlockedByTheRightShield_DodgedByMoving_ElseAHeart()
        {
            foreach (var (cut, pose, want) in new[]
            {
                (Cut.Chop, new DuelPose { Shield = Guard.High }, Outcome.Blocked),
                (Cut.Slash, new DuelPose { Shield = Guard.Front }, Outcome.Blocked),
                (Cut.Thrust, new DuelPose { Shield = Guard.Front }, Outcome.Blocked),
                (Cut.Chop, new DuelPose { Shield = Guard.Front }, Outcome.Hit),
                (Cut.Chop, new DuelPose { Lean = 1, HeadX = 0.3f }, Outcome.Dodged),
                (Cut.Slash, new DuelPose { Duck = true, HeadDrop = 0.3f }, Outcome.Dodged),
                (Cut.Sweep, new DuelPose { Shield = Guard.Front }, Outcome.Hit),
                (Cut.Sweep, new DuelPose { Jump = true, Lift = 0.2f }, Outcome.Dodged),
                (Cut.Chop, default(DuelPose), Outcome.Hit),
            })
            {
                var s = new Showdown(Level(SwordDifficulty.Medium), 7);
                s.Begin();
                s.Throw(cut, Vector2.zero);
                int hearts = s.Hearts;
                // standing still until the cut is under way, then the defence
                Run(s, s.Engaged.ActLength * 0.6f);
                s.Events.Clear();
                Run(s, 1.2f, pose);
                var ev = Take(s).FirstOrDefault(e => e.Kind == ShowdownEventKind.Attacked);
                Assert.AreEqual(ShowdownEventKind.Attacked, ev.Kind, $"{cut} arrived");
                Assert.AreEqual(want, ev.Outcome, $"{cut} against {pose.Shield} lean {pose.Lean} duck {pose.Duck} jump {pose.Jump}");
                Assert.AreEqual(want == Outcome.Hit ? hearts - 1 : hearts, s.Hearts, $"{cut}: hearts");
            }
        }

        [Test]
        public void OnEasy_AnyRaisedShield_StopsAnOrdinaryCut()
        {
            var s = new Showdown(Level(SwordDifficulty.Easy), 8);
            s.Begin();
            s.Throw(Cut.Chop, Vector2.zero);
            Run(s, s.Engaged.ActLength * 0.6f);
            s.Events.Clear();
            Run(s, 1.2f, new DuelPose { Shield = Guard.Front });
            Assert.IsTrue(Take(s).Any(e => e.Kind == ShowdownEventKind.Attacked && e.Outcome == Outcome.Blocked));
        }

        [Test]
        public void ABlockOrADodge_LeavesItOpen_ACutCountsDouble()
        {
            var level = Level(SwordDifficulty.Medium);
            level.Waves = new[] { new[] { EnemyKind.Brute } };
            var s = new Showdown(level, 9);
            s.Begin();
            var brute = s.Engaged;
            s.Throw(Cut.Chop, Vector2.zero);
            Run(s, brute.ActLength * 0.6f);
            Run(s, 0.9f, new DuelPose { Shield = Guard.High });
            Assert.AreEqual(Act.Staggered, brute.Act, "its sword knocked back off the shield");
            s.Events.Clear();
            s.Swing(s.Time, Cut.Slash, 1, 4.5f);
            Run(s, 0.3f);
            var cut = Take(s).First(e => e.Kind == ShowdownEventKind.Cut);
            Assert.IsTrue(cut.Counter);
            Assert.AreEqual(2, cut.Damage, "into the opening: double");
            Assert.AreEqual(EnemyPlace.Falling, brute.Place, "a brute down with one counter");
        }

        [Test]
        public void TheImpact_WaitsForTheCamerasNews()
        {
            var s = new Showdown(Level(SwordDifficulty.Medium), 10);
            s.Begin();
            s.Throw(Cut.Chop, Vector2.zero);
            float until = s.Engaged.ActLength + s.Level.StrikeTime + 0.05f;
            // the camera's news is 0.2 s late: the shield raised in time is seen only later
            for (float t = 0f; t < until + 0.4f; t += 1f / 30f)
            {
                double seen = s.Time - 0.2;
                var pose = seen > until - 0.35 ? new DuelPose { Shield = Guard.High } : default;
                s.Pose(seen, pose);
                s.SawUntil(seen);
                s.Step(1f / 30f);
            }
            var ev = s.Events.First(e => e.Kind == ShowdownEventKind.Attacked);
            Assert.AreEqual(Outcome.Blocked, ev.Outcome, "the impact waited for the camera to show the shield");
        }

        [Test]
        public void ACutInItsWindUp_StopsTheAttack()
        {
            var level = Level(SwordDifficulty.Medium);
            level.Waves = new[] { new[] { EnemyKind.Tall } };
            var s = new Showdown(level, 11);
            s.Begin();
            var tall = s.Engaged;
            s.Throw(Cut.Thrust, Vector2.zero);
            Run(s, 0.2f);
            s.Events.Clear();
            s.Swing(s.Time, Cut.Chop, 0, 5f);
            Run(s, 0.3f);
            var ev = Take(s);
            Assert.IsTrue(ev.Any(e => e.Kind == ShowdownEventKind.Cut && e.Outcome == Outcome.Interrupted));
            Assert.AreEqual(Act.Hurt, tall.Act, "the attack stopped: a flinch");
            Run(s, 1.0f);
            Assert.IsFalse(Take(s).Any(e => e.Kind == ShowdownEventKind.Attacked), "its cut never came");
        }

        [Test]
        public void TheCombo_CountsCutsInARow_AHitResetsIt_CallsAt5()
        {
            var level = Level(SwordDifficulty.Easy);
            level.Waves = new[] { new[] { EnemyKind.Soldier, EnemyKind.Soldier, EnemyKind.Soldier, EnemyKind.Soldier, EnemyKind.Soldier, EnemyKind.Soldier } };
            level.SoldierGuard = 0f;
            var s = new Showdown(level, 12);
            s.Begin();
            var calls = new List<int>();
            for (int i = 0; i < 5; i++)
            {
                s.Swing(s.Time, Cut.Slash, 1, 5f);
                Run(s, 0.3f);
                foreach (var e in Take(s)) if (e.Kind == ShowdownEventKind.Combo) calls.Add(e.Combo);
                Run(s, ShowdownLevel.StepSeconds + 0.3f);
            }
            Assert.AreEqual(5, s.Combo);
            CollectionAssert.AreEqual(new[] { 5 }, calls, "the call at five");
            s.Throw(Cut.Chop, Vector2.zero);
            Run(s, 2.5f);
            Assert.AreEqual(0, s.Combo, "cut: the combo starts over");
            Assert.AreEqual(5, s.BestCombo);
        }

        [Test]
        public void Balloons_AfterAWave_ACutPopsOne_AHeartBack()
        {
            var level = Level(SwordDifficulty.Easy);
            level.Waves = new[] { new[] { EnemyKind.Soldier }, new[] { EnemyKind.Soldier } };
            level.SoldierGuard = 0f;
            var s = new Showdown(level, 13);
            s.Begin();
            s.Throw(Cut.Chop, Vector2.zero);
            Run(s, 2.5f);
            Assert.AreEqual(level.Hearts - 1, s.Hearts);
            s.Swing(s.Time, Cut.Slash, 1, 5f);
            Run(s, 0.6f);
            Assert.AreEqual(ShowdownPhase.Breather, s.Phase, "the wave down: the breather");
            Run(s, 1.0f);
            Assert.IsTrue(s.Balloons.Any(b => b.Height >= Showdown.BalloonReach), "a balloon rises into reach");
            s.Events.Clear();
            s.Swing(s.Time, Cut.Slash, 1, 5f);
            Run(s, 0.3f);
            var ev = Take(s);
            Assert.IsTrue(ev.Any(e => e.Kind == ShowdownEventKind.BalloonPopped));
            Assert.IsTrue(ev.Any(e => e.Kind == ShowdownEventKind.HeartGained));
            Assert.AreEqual(level.Hearts, s.Hearts);
            Run(s, level.BreatherSeconds + 4f);
            Assert.AreEqual(1, s.Wave, "then the next wave");
        }

        [Test]
        public void TheSuper_KnocksEveryoneOnTheWalkwayIn_ThreeCutsOnTheBoss()
        {
            var s = new Showdown(Level(SwordDifficulty.Medium, 1), 14);
            s.Begin();
            Run(s, 1.0f);
            int on = s.Enemies.Count(e => e.Place is EnemyPlace.Queued or EnemyPlace.Engaged);
            Assert.GreaterOrEqual(on, 3, "the wave on the walkway");
            s.SetPower(1f);
            Run(s, 0.2f, new DuelPose { ArmsUp = true });
            Assert.AreEqual(Act.Super, s.HeroAct);
            Run(s, Showdown.SuperRise + Showdown.SuperDive + 0.1f);
            Assert.GreaterOrEqual(s.KnockedOut, on, "all of them into the water");
            var b = new Showdown(Level(SwordDifficulty.Medium, 1), 15);
            b.SkipToBoss();
            int life = b.BossEnemy.Life;
            b.SetPower(1f);
            Assert.IsTrue(b.Super());
            Run(b, Showdown.SuperRise + Showdown.SuperDive + 0.1f);
            Assert.AreEqual(life - Showdown.SuperDamage, b.BossEnemy.Life);
        }

        [Test]
        public void TheBoss_AtTheEnd_ItsPowerAttackGoesThroughShields_DownItWins()
        {
            var s = new Showdown(Level(SwordDifficulty.Medium, 0), 16);
            s.SkipToBoss();
            var boss = s.Engaged;
            Assert.IsTrue(boss.Boss);
            Assert.AreEqual("gjergji", s.Level.Boss.Id, "the lake's champion at the lake's end");
            s.Throw(Cut.Smash, Vector2.zero);
            Run(s, boss.ActLength * 0.6f);
            int hearts = s.Hearts;
            Run(s, 1.4f, new DuelPose { Shield = Guard.High });
            Assert.AreEqual(hearts - 2, s.Hearts, "the Smash goes through the shield (two hearts on Medium)");
            s.HoldGuard(Guard.Open, 0f);
            int guard = 0;
            while (s.Phase != ShowdownPhase.Over && guard++ < 60)
            {
                s.HoldGuard(Guard.Open);
                s.Swing(s.Time, Cut.Chop, 0, 5f);
                Run(s, 0.6f);
            }
            Assert.IsTrue(s.Won, "the champion down: the stage won");
            Assert.AreEqual(EnemyPlace.Falling, boss.Place);
            Assert.GreaterOrEqual(s.Stars, 1);
        }

        [Test]
        public void NoHeartsLeft_TheStageIsLost()
        {
            var s = new Showdown(Level(SwordDifficulty.Hard), 17);
            s.Begin();
            int guard = 0;
            while (s.Phase != ShowdownPhase.Over && guard++ < 400) Run(s, 0.5f);
            Assert.AreEqual(ShowdownPhase.Over, s.Phase, "standing still, they cut until the hearts are gone");
            Assert.IsFalse(s.Won);
            Assert.AreEqual(0, s.Hearts);
            Assert.AreEqual(0, s.Stars);
        }

        [Test]
        public void TheWalkway_HoldsFourAtMost_AndEveryStageHasItsChampion()
        {
            for (int stage = 0; stage < ShowdownLevel.Paths.Length; stage++)
            {
                var level = Level(SwordDifficulty.Medium, stage);
                Assert.IsTrue(level.Boss.Champion, $"stage {stage}'s boss is its place's champion");
                Assert.Greater(level.Boss.Specials.Length, 0);
                var s = new Showdown(level, 20 + stage);
                int most = 0;
                for (int i = 0; i < 30 * 40 && s.Phase != ShowdownPhase.Over; i++)
                {
                    int on = s.Enemies.Count(e => e.Place is EnemyPlace.Arriving or EnemyPlace.Queued or EnemyPlace.Stepping or EnemyPlace.Engaged);
                    most = Mathf.Max(most, on);
                    // a cut every second: the waves move on
                    if (i % 30 == 0) s.Swing(s.Time, Cut.Slash, 1, 7f);
                    s.Pose(s.Time, new DuelPose { Shield = Guard.Front });
                    s.SawUntil(s.Time);
                    s.Step(1f / 30f);
                    foreach (var e in s.Enemies)
                        if (e.Place == EnemyPlace.Queued) Assert.LessOrEqual(e.Z, Showdown.FarZ + 1e-3f, "on the walkway");
                }
                Assert.LessOrEqual(most, ShowdownLevel.OnWalkway, $"stage {stage}");
            }
        }

        [Test]
        public void Progress_OpensTheNextStage_KeepsTheBest_SavesAndLoads()
        {
            var p = new ShowdownProgress();
            Assert.IsTrue(p.Unlocked(SwordDifficulty.Easy, 0));
            Assert.IsFalse(p.Unlocked(SwordDifficulty.Easy, 1));
            var r = p.Record(SwordDifficulty.Easy, 0, true, 2, 12);
            Assert.IsTrue(r.FirstWin);
            Assert.AreEqual(2, r.NewStars);
            Assert.IsTrue(p.Unlocked(SwordDifficulty.Easy, 1));
            Assert.IsFalse(p.Unlocked(SwordDifficulty.Medium, 1), "each difficulty its own path");
            Assert.AreEqual(1, p.Selected[0], "the map moves on");
            p.Record(SwordDifficulty.Easy, 0, true, 1, 4);
            Assert.AreEqual(2, p.StarsOf(SwordDifficulty.Easy, 0), "the best stars kept");
            Assert.AreEqual(12, p.BestCombo[0]);
            p.Record(SwordDifficulty.Easy, 1, false, 0, 20);
            Assert.AreEqual(20, p.BestCombo[0], "a lost stage's combo still counts");
            var q = ShowdownProgress.Load(p.Save());
            Assert.AreEqual(p.Save(), q.Save());
            Assert.AreEqual(2, q.StarsOf(SwordDifficulty.Easy, 0));
            Assert.AreEqual(0, ShowdownProgress.Load("s1;000").Runs, "anything else is no save of ours");
            for (int s = 0; s < ShowdownProgress.Stages; s++) p.SetStars(SwordDifficulty.Hard, s, 1);
            Assert.IsTrue(p.PathDone(SwordDifficulty.Hard));
        }

        // ------------------------------------------------------------------ the balance

        static readonly DuelSim.Player[] Balanced =
        {
            DuelSim.Perfect, DuelSim.Good, DuelSim.CarefulChild, DuelSim.Child, DuelSim.Struggling, DuelSim.Masher, DuelSim.Still,
        };

        const int Seeds = 6;

        static int Clears(SwordDifficulty d, int stage, DuelSim.Player player, out ShowdownSim.Result last, out float minutes)
        {
            int won = 0;
            last = default;
            minutes = 0f;
            for (int seed = 0; seed < Seeds; seed++)
            {
                last = ShowdownSim.Run(ShowdownLevel.For(d, stage), player, 100 + seed * 31 + stage);
                if (last.Won) won++;
                minutes += last.Seconds / 60f / Seeds;
            }
            return won;
        }

        [Test, Timeout(240000)]
        public void Balance_ByDifficulty()
        {
            var sb = new StringBuilder("stages cleared of 6 at the first / last stage (lake / clouds)\n");
            var table = new Dictionary<(SwordDifficulty, string, int), int>();
            foreach (SwordDifficulty d in new[] { SwordDifficulty.Easy, SwordDifficulty.Medium, SwordDifficulty.Hard })
            {
                foreach (var p in Balanced)
                {
                    sb.Append($"{d,-7} {p.Name,-14}");
                    foreach (int stage in new[] { 0, 3 })
                    {
                        int won = Clears(d, stage, p, out var last, out float minutes);
                        table[(d, p.Name, stage)] = won;
                        sb.Append($" {won} ({minutes:0.0} min)");
                        if (stage == 3) sb.Append($"   last: {last}");
                    }
                    sb.Append('\n');
                }
            }
            Debug.Log(sb.ToString());
            int T(SwordDifficulty d, DuelSim.Player p, int stage) => table[(d, p.Name, stage)];
            foreach (SwordDifficulty d in new[] { SwordDifficulty.Easy, SwordDifficulty.Medium, SwordDifficulty.Hard })
            {
                Assert.AreEqual(Seeds, T(d, DuelSim.Perfect, 0), $"{d}: a perfect player clears the lake");
                Assert.GreaterOrEqual(T(d, DuelSim.Perfect, 3), Seeds - 1, $"{d}: and the clouds");
                Assert.AreEqual(0, T(d, DuelSim.Still, 0), $"{d}: standing still never clears");
            }
            Assert.AreEqual(Seeds, T(SwordDifficulty.Easy, DuelSim.Good, 3), "Easy: a good player clears the whole path");
            Assert.GreaterOrEqual(T(SwordDifficulty.Easy, DuelSim.Child, 0), Seeds - 1, "Easy: a child clears the lake");
            Assert.GreaterOrEqual(T(SwordDifficulty.Easy, DuelSim.CarefulChild, 3), Seeds - 2, "Easy: a careful child gets to the clouds' end");
            Assert.GreaterOrEqual(T(SwordDifficulty.Medium, DuelSim.Good, 3), Seeds - 1, "Medium: a good player clears the clouds");
            Assert.LessOrEqual(T(SwordDifficulty.Hard, DuelSim.Masher, 3), 1, "Hard: flailing without defending doesn't get through the clouds");
            Assert.LessOrEqual(T(SwordDifficulty.Hard, DuelSim.Struggling, 3), 2, "Hard is hard");
        }
    }
}
