using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Ring.Tests
{
    /// <summary>The ladder (RingProgress) and two people against each other.</summary>
    public class RingLadderTests
    {
        [Test]
        public void TheNextOne_ComesOnceTheOneBeforeIsBeaten_AndTheFourthGivesABelt()
        {
            var p = new RingProgress();
            Assert.AreEqual(RingProgress.Places * RingProgress.InPlace, RingRoster.Opponents.Length);
            Assert.IsTrue(p.Open(0));
            Assert.IsFalse(p.Open(1));
            Assert.AreEqual(0, p.Next);
            for (int i = 0; i < 4; i++)
            {
                Assert.IsFalse(p.Belt(0));
                Assert.AreEqual(RingProgress.Won, p.Took(i, RingProgress.Won));
                Assert.AreEqual(i + 1, p.Next);
                Assert.IsTrue(p.Open(i + 1));
                Assert.IsFalse(p.Open(i + 2));
            }
            Assert.IsTrue(p.Belt(0));
            Assert.IsFalse(p.Belt(1) || p.Done);
            Assert.AreEqual(RingProgress.KnockedOut | RingProgress.NeverDown, p.Took(2, 7), "only the new ones");
            Assert.AreEqual(3, p.StarsOf(2));
            Assert.AreEqual(6, p.Stars);
            for (int i = 4; i < 12; i++) p.Took(i, 7);
            Assert.IsTrue(p.Done && p.Belt(1) && p.Belt(2));
            Assert.AreEqual(11, p.Next);
        }

        [Test]
        public void WhoeverIsBehind_IsHelpedALittleMoreEachBout_AndNoLongerOnceEven()
        {
            var s = new RingSeries();
            Assert.AreEqual(1f, s.Help(0), 1e-5f);
            s.Took(-1);  // a draw
            Assert.AreEqual(0, s.Won[0] + s.Won[1]);
            float before = 1f;
            for (int i = 0; i < 10; i++)
            {
                s.Took(0);
                Assert.AreEqual(1f, s.Help(0), 1e-5f, "whoever is ahead boxes as always");
                Assert.GreaterOrEqual(s.Help(1), before);
                before = s.Help(1);
            }
            Assert.AreEqual(Mathf.Pow(RingSeries.Step, RingSeries.Most), before, 1e-4f, "it has an end");
            var f = new RingFight();
            s.Ready(f);
            Assert.AreEqual(before, f.Fighters[1].Tough, 1e-5f);
            Assert.AreEqual(before, f.Fighters[1].Hurts, 1e-5f);
            Assert.AreEqual(1f, f.Fighters[0].Tough, 1e-5f);
            for (int i = 0; i < 10; i++) s.Took(1);
            Assert.AreEqual(1f, s.Help(1), 1e-5f);
        }

        [Test]
        public void TheSmallPerson_ShowsOneMoveUntilItIsDone_LaterOnlyWhatGetsPastTheGuard()
        {
            var l = new RingLessons(0);
            FightEvent E(FightEventKind kind, int by) => new FightEvent { Kind = kind, Fighter = by, Side = 1 };
            void Many(FightEventKind kind, int by, int n) { for (int i = 0; i < n; i++) l.On(E(kind, by), 0, GuardShape.Front, false); }
            Assert.AreEqual(RingLessons.Move.Jab, l.Now);
            Many(FightEventKind.Thrown, 1, 9);
            Assert.AreEqual(RingLessons.Move.Jab, l.Now, "the other's punches teach nothing");
            Many(FightEventKind.Thrown, 0, 4);
            Assert.AreEqual(RingLessons.Move.Guard, l.Now);
            Many(FightEventKind.Blocked, 1, 2);
            Assert.AreEqual(RingLessons.Move.Lean, l.Now);
            Many(FightEventKind.Missed, 1, 2);
            Assert.AreEqual(RingLessons.Move.None, l.Now);
            Assert.AreEqual(RingLessons.Move.None, new RingLessons(l.Known).Now, "kept");
            Many(FightEventKind.Blocked, 0, 4);
            Assert.AreEqual(RingLessons.Move.Hook, l.Now, "gloves before the face: round them");
            l.Step(4f);
            Assert.AreEqual(RingLessons.Move.None, l.Now);
            Many(FightEventKind.Blocked, 0, 3);
            Many(FightEventKind.Landed, 0, 1);
            Many(FightEventKind.Blocked, 0, 3);
            Assert.AreEqual(RingLessons.Move.None, l.Now, "one that got through starts the count over");
            l.On(E(FightEventKind.Blocked, 0), 0, GuardShape.Front, closed: true);
            Assert.AreEqual(RingLessons.Move.Upper, l.Now, "closed up: only from below");
        }

        [Test]
        public void ItIsKept_AndABrokenLineStartsOver()
        {
            var p = new RingProgress();
            p.Took(0, 5);
            p.Took(1, 0);
            p.Took(1, 0);
            var q = RingProgress.Load(p.Save());
            Assert.AreEqual(p.Save(), q.Save());
            Assert.AreEqual(2, q.Losses(1));
            Assert.IsTrue(q.Has(0, RingProgress.NeverDown) && !q.Has(0, RingProgress.KnockedOut));
            foreach (var broken in new[] { null, "", "x", "r1", "r1|", "r0|1,1|0", "r1|a,b|c" }) Assert.AreEqual(0, RingProgress.Load(broken).Stars, broken);
            Assert.AreEqual(1, RingProgress.Load("r1|1,0,7|0").Stars, "nobody is beaten before the one below them");
            Assert.AreEqual(3, RingProgress.Load("r1|99|0").Stars);
        }

        [Test]
        public void LosingAgain_MakesThatOneEasier_WinningEndsIt()
        {
            var p = new RingProgress();
            var whole = p.Style(0);
            p.Took(0, 0);
            var once = p.Style(0);
            p.Took(0, 0);
            var twice = p.Style(0);
            Assert.Less(once.Tough, whole.Tough);
            Assert.Less(twice.Tough, once.Tough);
            Assert.Less(twice.Hurts, once.Hurts);
            Assert.AreEqual(p.Style(1).Tough, RingRoster.Opponents[1].Tough, 1e-5f, "only that one");
            p.Took(0, 1);
            Assert.AreEqual(whole.Tough, p.Style(0).Tough, 1e-5f);
        }

        /// <summary>How many bouts it takes a simulated person to get past each opponent.</summary>
        static int[] Climb(string who, int seed, int most, out int down)
        {
            var p = new RingProgress();
            var tries = new int[RingRoster.Opponents.Length];
            down = 0;
            for (int bouts = 0; bouts < most && !p.Done; bouts++)
            {
                int k = p.Next;
                tries[k]++;
                var r = RingSim.Bout(RingRoster.Player(who), p.Style(k), seed * 1000 + bouts);
                p.Took(k, r.Winner == 0 ? RingProgress.Won : 0);
            }
            return tries;
        }

        [Test] public void APerfectOne_GetsToTheEnd() => GetsToTheEnd("perfect", 1.7f, 4f);
        [Test] public void AGoodOne_GetsToTheEnd() => GetsToTheEnd("good", 2.2f, 7f);
        [Test] public void ACarefulChild_GetsToTheEnd() => GetsToTheEnd("careful child", 5f, 12f);
        [Test] public void AChild_GetsToTheEnd() => GetsToTheEnd("child", 7f, 14f);

        static void GetsToTheEnd(string who, float eachAtMost, float hardestAtMost)
        {
            const int runs = 4;
            var sum = new float[RingRoster.Opponents.Length];
            for (int s = 1; s <= runs; s++)
            {
                var t = Climb(who, s, 200, out _);
                for (int i = 0; i < t.Length; i++) sum[i] += t[i] / (float)runs;
            }
            System.Console.WriteLine($"{who,-14} bouts each: {string.Join(" ", sum.Select((v, i) => $"{RingRoster.Opponents[i].Name} {v:0.0}"))}   all {sum.Sum():0}");
            Assert.Less(sum.Average(), eachAtMost);
            Assert.Less(sum.Max(), hardestAtMost);
            Assert.GreaterOrEqual(sum.Min(), 1f, "to the end");
        }

        // ---- two people

        struct Meeting { public int Winner; public FightEnd End; public float Minutes; public int Downs, Landed, Blocked, Thrown; }

        static Meeting Meet(string a, string b, int seed, float toughB = 1f)
        {
            var fight = new RingFight();
            foreach (var f in fight.Fighters) f.IsPlayer = f.Free = true;
            fight.Fighters[1].Tough = toughB;
            var one = new RingPerson(RingRoster.Player(a), 0, seed * 7919 + 13);
            var two = new RingPerson(RingRoster.Player(b), 1, seed * 104729 + 5);
            for (int i = 0; i < 60 * 60 * 6 && fight.Phase != FightPhase.Over; i++)
            {
                one.Think(fight, RingRules.Frame);
                two.Think(fight, RingRules.Frame);
                fight.Step(RingRules.Frame);
            }
            Fighter p = fight.Fighters[0], q = fight.Fighters[1];
            return new Meeting
            {
                Winner = fight.Winner, End = fight.End, Minutes = fight.Time / 60f, Downs = p.Knockdowns + q.Knockdowns,
                Landed = p.Landed + q.Landed, Blocked = p.Blocks + q.Blocks, Thrown = p.Thrown + q.Thrown,
            };
        }

        static (int first, int second, int draws, float minutes, float downs, int kos) Many(string a, string b, int runs, float toughB = 1f)
        {
            var m = Enumerable.Range(1, runs).Select(s => Meet(a, b, s, toughB)).ToArray();
            var r = (m.Count(x => x.Winner == 0), m.Count(x => x.Winner == 1), m.Count(x => x.Winner < 0), m.Average(x => x.Minutes), (float)m.Average(x => x.Downs), m.Count(x => x.End == FightEnd.KnockOut));
            System.Console.WriteLine($"{a,-13} : {b,-13} {r.Item1,2} : {r.Item2,2}, even {r.Item3,2}   {r.Item4:0.0} min, {r.Item5:0.0} times down, {r.Item6,2} of {runs} by knockout; landed {m.Average(x => x.Landed):0} of {m.Average(x => x.Thrown):0}, blocked {m.Average(x => x.Blocked):0}");
            return r;
        }

        [Test]
        public void TwoPeople_AlikeWinAlike_AndABoutIsNeitherOverAtOnceNorEmpty()
        {
            const int runs = 32;
            foreach (var who in new[] { "good", "careful child", "child", "masher" })
            {
                var r = Many(who, who, runs);
                Assert.Less(Mathf.Abs(r.first - r.second), 13, "neither corner is better");
                Assert.Less(r.draws, runs / 2, "somebody mostly wins");
                Assert.That(r.minutes, Is.InRange(1.2f, 4.2f));
                Assert.Greater(r.downs, 0.9f, "somebody goes down");
            }
        }

        [Test]
        public void TwoPeople_WhoeverBoxesBetterWins()
        {
            const int runs = 24;
            Assert.Greater(Many("good", "child", runs).first, 18);
            Assert.Greater(Many("good", "masher", runs).first, 13, "looking and guarding beats flailing");
            Assert.AreEqual(0, Many("child", "still", 8).second);
            Assert.AreEqual(0, Many("turtle", "good", 8).first, "guarding alone doesn't win");
        }
    }
}
