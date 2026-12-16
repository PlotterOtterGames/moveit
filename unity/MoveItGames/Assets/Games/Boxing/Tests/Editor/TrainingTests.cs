using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Boxing.Tests
{
    /// <summary>Superboks!'s trainings (<see cref="Drill"/>): each drill's rules on hand-made moments, then simulated players
    /// through the camera's lag (<see cref="TrainingSim"/>): who scores what, and the medals.</summary>
    public sealed class TrainingTests
    {
        const float Dt = 1f / 30f;

        /// <summary>Steps <paramref name="d"/> until <paramref name="until"/> holds (or <paramref name="max"/> seconds),
        /// telling it the pose <paramref name="pose"/> gives for each moment, seen <paramref name="lag"/> late.</summary>
        static void Steps(Drill d, System.Func<bool> until, float max, System.Func<double, HeroPose> pose = null, float lag = 0.13f)
        {
            var queue = new Queue<(double arrive, double time, HeroPose pose)>();
            double end = d.Time + max;
            while (!until() && d.Time < end && d.Phase != DrillPhase.Over)
            {
                queue.Enqueue((d.Time + lag, d.Time, pose != null ? pose(d.Time) : default));
                while (queue.Count > 0 && queue.Peek().arrive <= d.Time)
                {
                    var p = queue.Dequeue();
                    d.Pose(p.time, p.pose);
                    d.SawUntil(p.time);
                }
                d.Step(Dt);
            }
        }

        static HeroPose Head(float x, float drop = 0f) => new HeroPose { HeadX = x, HeadDrop = drop, Lean = Mathf.Abs(x) > 0.1f ? (x > 0 ? 1 : -1) : 0, Duck = drop > 0.12f };

        // ------------------------------------------------------------------ dodging

        [Test]
        public void Dodge_ABallGoesWhereTheHeadWas_ALeanOrADuckOutOfItsWayIsADodge()
        {
            var d = new DodgeDrill(3);
            d.SkipReady();
            // standing still: hit
            Steps(d, () => d.Hits + d.Dodges >= 2, 12f);
            Assert.AreEqual(0, d.Dodges, "standing still dodges nothing");
            Assert.Greater(d.Hits, 0);
            Assert.AreEqual(0, d.Score, "dodged minus hit, never below zero");
            // a lean once each ball has left the coach's hand (he aims as he lets go): dodged
            int hits = d.Hits;
            Steps(d, () => d.Dodges >= 3, 20f, t =>
            {
                var b = d.Balls[d.ThrowStart];
                return t > b.ReleaseAt + 0.25 && t < b.ArrivesAt + 0.3 ? Head(b.Aim.x - 0.22f) : default;
            });
            Assert.GreaterOrEqual(d.Dodges, 3, "leaning out of the way dodges");
            // a duck too
            int dodges = d.Dodges;
            Steps(d, () => d.Dodges >= dodges + 2, 20f, t =>
            {
                var b = d.Balls[d.ThrowStart];
                return t > b.ReleaseAt + 0.25 && t < b.ArrivesAt + 0.3 ? Head(b.Aim.x, 0.22f) : default;
            });
            Assert.GreaterOrEqual(d.Dodges, dodges + 2, "ducking under it dodges");
            Assert.AreEqual(d.Dodges - d.Hits, d.Score);
            Assert.AreEqual(hits, d.Hits, "no ball hit a head out of its way");
        }

        [Test]
        public void Dodge_TheCoachAimsWhereTheHeadIsAsHeLetsGo_MovingEarlyAndStayingThereIsAHit()
        {
            var d = new DodgeDrill(5);
            d.SkipReady();
            // leaned to the left all along: he throws at the leaned head
            Steps(d, () => d.Hits + d.Dodges >= 4, 20f, t => Head(-0.22f));
            Assert.AreEqual(0, d.Dodges, "a lean held from before the throw is where he aims");
            foreach (var b in d.Balls.Where(b => b.State == BallState.Hit && b.Offset == Vector2.zero))
                Assert.AreEqual(-0.22f, b.Aim.x, 0.08f, "aimed at the leaned head");
        }

        [Test]
        public void Dodge_TheArrivalWaitsForTheCamera_ADodgeSeenLateStillCounts()
        {
            // the camera 0.22 s late (more than the window): the lean it shows late still saves the hero
            var d = new DodgeDrill(7);
            d.SkipReady();
            Steps(d, () => d.Hits + d.Dodges >= 4, 20f, t =>
            {
                if (d.Balls.Count == 0) return default;
                var b = d.Balls[d.ThrowStart];
                return t > b.ReleaseAt + 0.25 && t < b.ArrivesAt + 0.3 ? Head(b.Aim.x + 0.24f) : default;
            }, lag: 0.22f);
            Assert.AreEqual(0, d.Hits, "the arrival waited for the camera's news");
            Assert.GreaterOrEqual(d.Dodges, 4);
        }

        [Test]
        public void Dodge_ABallBesideTheHead_SaysWhichWay_IntoItIsAHit_AwayOrUnderEscapesBoth()
        {
            var a = new PlannedAttack { Attack = Attack.Jab, Aim = Vector2.zero };
            var side = new PlannedAttack { Attack = Attack.Jab, Aim = new Vector2(DodgeDrill.SideOffset, 0f) };
            float r = DodgeDrill.RadiusOf(BallKind.Tennis);
            var into = new Vector2(0.22f, 0f);
            var away = new Vector2(-0.22f, 0f);
            var under = new Vector2(0f, -0.2f);
            Assert.IsFalse(Bout.Meets(a, into, 0f, r));
            Assert.IsTrue(Bout.Meets(side, into, 0f, r), "leaning into the ball beside the head: hit");
            Assert.IsFalse(Bout.Meets(a, away, 0f, r) || Bout.Meets(side, away, 0f, r), "away from it: both by");
            Assert.IsFalse(Bout.Meets(a, under, 0f, r) || Bout.Meets(side, under, 0f, r), "under them: both by");
            // the bowling ball is bigger: a small lean that passes a tennis ball isn't enough
            var small = new Vector2(0.14f, 0f);
            Assert.IsFalse(Bout.Meets(a, small, 0f, DodgeDrill.RadiusOf(BallKind.Tennis)));
            Assert.IsTrue(Bout.Meets(a, small, 0f, DodgeDrill.RadiusOf(BallKind.Bowling)));
            Assert.IsFalse(Bout.Meets(a, new Vector2(0.2f, 0f), 0f, DodgeDrill.RadiusOf(BallKind.Bowling)), "a full lean passes it");
        }

        [Test]
        public void Dodge_TheThrowsGetHarder_AsTheScorePassesWiisMarks_TheirPatternsAsWiis()
        {
            int levelUps = 0;
            var kinds = new HashSet<BallKind>();
            var d = (DodgeDrill)TrainingSim.Run(DrillKind.Dodge, TrainingSim.Perfect, 11, drill =>
            {
                foreach (var e in drill.Events)
                    if (e.Kind == DrillEventKind.LevelUp)
                    {
                        levelUps++;
                        Assert.Greater(e.Score, DodgeDrill.Levels[e.Level - 1].Next, "a level starts only once the score is past its mark");
                    }
            });
            foreach (var b in d.Balls) kinds.Add(b.Kind);
            System.Console.WriteLine($"perfect: score {d.Score}, level {d.Level}, throws {d.Throws}, balls {d.Balls.Count}, kinds {string.Join(", ", kinds)}");
            Assert.GreaterOrEqual(d.Level, 4, "a perfect player climbs");
            Assert.That(kinds.Contains(BallKind.Tennis));
            Assert.That(d.Balls.Any(b => b.Offset != Vector2.zero), "balls beside the head from level 2");
            // the levels' first throws are single tennis balls, the slow ones first
            Assert.AreEqual(BallKind.Tennis, d.Balls[0].Kind);
            Assert.AreEqual(DodgeDrill.FlightOf(BallKind.Tennis, 0.8f), d.Balls[0].ArrivesAt - d.Balls[0].ReleaseAt, 1e-4);
            // a ping-pong ball's level and the special balls show up when set there
            var e2 = new DodgeDrill(13);
            e2.SetLevel(6);
            TrainingSim.Play(e2, TrainingSim.Perfect, 13);
            Assert.That(e2.Balls.Any(b => b.Kind == BallKind.PingPong), "level 6: slow curving ping-pong balls");
            var e3 = new DodgeDrill(17);
            e3.SetLevel(4);
            TrainingSim.Play(e3, TrainingSim.Perfect, 17);
            Assert.That(e3.Balls.Any(b => b.Kind is BallKind.Bowling or BallKind.Golf), "level 4: bowling and golf balls");
            Assert.That(e3.Balls.Any(b => b.Kind == BallKind.Baseball), "and a baseball beside the head");
        }

        // ------------------------------------------------------------------ the mitts

        /// <summary>Punches <paramref name="d"/>'s current call (seen <paramref name="lag"/> later) and steps until it is
        /// resolved.</summary>
        static MittCall PunchCall(MittsDrill d, bool right, Blow blow, float after = 0.35f, float lag = 0.13f)
        {
            Steps(d, () => d.Current != null && !d.Current.Resolved, 5f);
            var c = d.Current;
            Steps(d, () => d.Time >= c.ShownAt + after, 5f);
            double at = d.Time;
            Steps(d, () => d.Time >= at + lag, 1f);
            d.Punch(at, right, blow, false, 4.5f);
            Steps(d, () => c.Resolved, 5f);
            Steps(d, () => false, 0.3f);
            return c;
        }

        [Test]
        public void Mitts_TheOpenOnesHandAndPunch_PerfectOrGood_TheClosedOneIsNo_TooSlowIsAMiss()
        {
            var d = new MittsDrill(3);
            d.SkipReady();
            var c = PunchCall(d, true, Blow.Straight);
            var open = c.Mitts[0];
            Assert.AreEqual(1, c.Mitts.Count, "the first calls: one open mitt");
            Assert.AreEqual(Blow.Straight, open.Blow, "straights first");
            if (open.Right)
            {
                Assert.AreEqual(DrillEventKind.CallDone, c.Outcome);
                Assert.IsTrue(open.Perfect);
                Assert.AreEqual(MittsDrill.PerfectPoints, d.Score);
            }
            // the right hand and the right punch, whatever comes: perfect; the right hand another punch: good
            d = new MittsDrill(4);
            d.SkipReady();
            Steps(d, () => d.Current != null, 3f);
            c = d.Current;
            Steps(d, () => d.Time >= c.ShownAt + 0.4, 3f);
            d.Punch(d.Time, !c.Mitts[0].Right, Blow.Straight, false, 4f);   // the other hand, no closed mitt up: ignored
            d.Punch(d.Time, c.Mitts[0].Right, Blow.Hook, false, 4f);        // its hand, another punch: good
            Steps(d, () => c.Resolved, 3f);
            Steps(d, () => false, 0.3f);
            Assert.AreEqual(DrillEventKind.CallDone, c.Outcome);
            Assert.IsFalse(c.Mitts[0].Perfect);
            Assert.AreEqual(MittsDrill.GoodPoints, d.Score);
            Assert.AreEqual(1, d.Goods);
            // the closed mitt: the coach's "no"
            d = new MittsDrill(5);
            d.SkipReady();
            d.SetCallsDone(10);
            for (int k = 0; k < 40 && d.Nos == 0; k++)
            {
                Steps(d, () => d.Current != null && !d.Current.Resolved && d.Current.Mitts.Count == 2 && !d.Current.OneTwo, 30f);
                c = d.Current;
                var closed = c.Mitts.First(m => !m.Open);
                Steps(d, () => d.Time >= c.ShownAt + 0.4, 3f);
                d.Punch(d.Time, closed.Right, closed.Blow, false, 4f);
                Steps(d, () => c.Resolved, 3f);
            }
            Assert.AreEqual(1, d.Nos, "punching the closed mitt");
            Assert.AreEqual(DrillEventKind.MittNo, c.Outcome);
            Assert.AreEqual(0, d.Score, "a point off, never below zero");
            // nothing: too slow
            int misses = d.Misses;
            Steps(d, () => d.Current != null && !d.Current.Resolved && d.Current != c, 5f);
            c = d.Current;
            Steps(d, () => c.Resolved, 5f);
            Assert.AreEqual(DrillEventKind.MittMissed, c.Outcome);
            Assert.AreEqual(misses + 1, d.Misses);
        }

        [Test]
        public void Mitts_APunchBeforeTheMittsWereUp_IsForTheOnesBefore_ALatePunchSeenInTimeCounts()
        {
            var d = new MittsDrill(8);
            d.SkipReady();
            Steps(d, () => d.Current != null, 3f);
            var c = d.Current;
            // seen 0.05 s after they went up: nobody reacts that fast (a punch meant for the mitts before)
            d.Punch(c.ShownAt + 0.05, c.Mitts[0].Right, c.Mitts[0].Blow, false, 4f);
            Steps(d, () => false, 0.2f);
            Assert.IsFalse(c.Resolved, "too soon to be for these mitts");
            // its time runs out, but the camera's news of a punch in time comes 0.2 s late: it counts
            Steps(d, () => d.Time >= c.Until + 0.05, 5f, lag: 0.3f);
            Assert.IsFalse(c.Resolved, "the call's end waits for the camera's news");
            d.Punch(c.Until - 0.1, c.Mitts[0].Right, c.Mitts[0].Blow, false, 4f);
            Steps(d, () => c.Resolved, 1f);
            Assert.AreEqual(DrillEventKind.CallDone, c.Outcome);
        }

        [Test]
        public void Mitts_TeachOneThingAtATime_AndTheTimeShrinks()
        {
            var d = new MittsDrill(21);
            d.SkipReady();
            var seen = new List<(int done, MittCall call)>();
            for (int k = 0; k < 60 && d.Phase != DrillPhase.Over; k++)
            {
                Steps(d, () => d.Current != null && !d.Current.Resolved, 5f);
                var c = d.Current;
                if (c == null) break;
                seen.Add((d.CallsDone, c));
                foreach (var m in c.Mitts.Where(m => m.Open)) d.Punch(c.ShownAt + 0.3, m.Right, m.Blow, false, 4f);
                Steps(d, () => c.Resolved, 5f, lag: 0.05f);
            }
            foreach (var (done, c) in seen)
            {
                foreach (var m in c.Mitts)
                {
                    if (done < MittsDrill.HooksFrom) Assert.AreEqual(Blow.Straight, m.Blow, $"call {c.Index}: straights first");
                    if (done < MittsDrill.UppercutsFrom) Assert.AreNotEqual(Blow.Uppercut, m.Blow, $"call {c.Index}: no uppercuts yet");
                }
                if (done < MittsDrill.OneTwoFrom) Assert.IsFalse(c.OneTwo);
                if (c.Index < MittsDrill.ClosedFrom) Assert.AreEqual(1, c.Mitts.Count, "no closed mitt in the first calls");
            }
            Assert.That(seen.Any(s => s.call.Mitts.Any(m => m.Blow == Blow.Uppercut)), "uppercuts come");
            Assert.That(seen.Any(s => s.call.OneTwo), "a one-two comes");
            Assert.That(seen.Any(s => s.call.Mitts.Any(m => !m.Open)), "closed mitts come");
            Assert.Less(seen[seen.Count - 1].call.Until - seen[seen.Count - 1].call.ShownAt, seen[0].call.Until - seen[0].call.ShownAt - 0.5,
                        "less time to punch as the hits add up");
            Assert.That(seen.All(s => s.call.Outcome == DrillEventKind.CallDone), "every call punched right was done");
        }

        // ------------------------------------------------------------------ the sandbag

        [Test]
        public void Bag_HarderPunchesScoreMore_AHookOrUppercutHalfAgain_PunchesInARowUpToDouble()
        {
            Assert.AreEqual(6, BagDrill.PointsOf(Blow.Straight, 2.2f));
            Assert.AreEqual(14, BagDrill.PointsOf(Blow.Straight, 6f));
            Assert.AreEqual(21, BagDrill.PointsOf(Blow.Hook, 6f));
            Assert.AreEqual(BagDrill.PointsOf(Blow.Hook, 4f), BagDrill.PointsOf(Blow.Uppercut, 4f));
            var d = new BagDrill(1);
            d.SkipReady();
            // a lone punch, then a combo of alternating punches 0.3 s apart
            d.Punch(d.Time, true, Blow.Straight, false, 6f);
            Steps(d, () => false, 2f);
            Assert.AreEqual(14, d.Score);
            int before = d.Score;
            for (int i = 0; i < 14; i++)
            {
                d.Punch(d.Time, i % 2 == 0, Blow.Straight, false, 6f);
                Steps(d, () => false, 0.3f);
            }
            Assert.AreEqual(14, d.Combo);
            int expected = 0;
            for (int k = 1; k <= 14; k++) expected += Mathf.RoundToInt(14 * (1f + BagDrill.ComboStep * Mathf.Min(k - 1, BagDrill.ComboMax)));
            Assert.AreEqual(expected, d.Score - before, "each punch in a row a tenth more");
            Assert.AreEqual(28, Mathf.RoundToInt(14 * (1f + BagDrill.ComboStep * BagDrill.ComboMax)), "up to double");
            Assert.AreEqual(14, d.Hardest, "the hardest punch before the combo");
        }

        [Test]
        public void Bag_TheSameHandHeldDown_IsOnePunch_TheWhistleEndsIt()
        {
            var d = new BagDrill(2);
            d.SkipReady();
            d.Punch(d.Time, true, Blow.Straight, false, 5f);
            d.Punch(d.Time + 0.05, true, Blow.Straight, false, 5f);
            Steps(d, () => false, 0.5f);
            Assert.AreEqual(1, d.Punches, "a hand can't punch twice in 0.12 s");
            d.EndIn(0.5f);
            Steps(d, () => false, 1f);
            Assert.IsTrue(d.TimeIsUp);
            Assert.AreEqual(DrillPhase.Over, d.Phase);
            int score = d.Score;
            d.Punch(d.Time, false, Blow.Hook, false, 6f);
            Assert.AreEqual(score, d.Score, "after the whistle, nothing counts");
        }

        // ------------------------------------------------------------------ simulated players, medals

        static readonly int[] Seeds = { 1, 2, 3, 4, 5, 6 };

        static float Mean(DrillKind kind, TrainingSim.Player p) => (float)Seeds.Average(s => TrainingSim.Run(kind, p, s).Score);

        [Test, Timeout(300000)]
        public void Drills_ByPlayer_TheBetterTheMore_StandingStillNothing_MashingTheMittsDoesntPay()
        {
            var table = new Dictionary<(DrillKind, string), float>();
            foreach (DrillKind kind in System.Enum.GetValues(typeof(DrillKind)))
            {
                var line = new List<string>();
                foreach (var p in TrainingSim.Players)
                {
                    float m = Mean(kind, p);
                    table[(kind, p.Name)] = m;
                    line.Add($"{p.Name} {m:0} ({Drill.MedalOf(kind, Mathf.RoundToInt(m))})");
                }
                System.Console.WriteLine($"{kind}: {string.Join(", ", line)}");
            }
            foreach (DrillKind kind in System.Enum.GetValues(typeof(DrillKind)))
            {
                float Of(TrainingSim.Player p) => table[(kind, p.Name)];
                Assert.GreaterOrEqual(Of(TrainingSim.Perfect), Of(TrainingSim.Good), $"{kind}: perfect over good");
                Assert.Greater(Of(TrainingSim.Good), Of(TrainingSim.Child), $"{kind}: good over a child");
                Assert.Greater(Of(TrainingSim.Child), Of(TrainingSim.Struggling) * 0.95f, $"{kind}: a child over struggling");
                Assert.AreEqual(0f, Of(TrainingSim.Still), $"{kind}: standing still scores nothing");
                Assert.GreaterOrEqual(Drill.MedalOf(kind, Mathf.RoundToInt(Of(TrainingSim.Perfect))), 3, $"{kind}: the best earn gold or platinum");
                Assert.GreaterOrEqual(Drill.MedalOf(kind, Mathf.RoundToInt(Of(TrainingSim.Child))), 1, $"{kind}: a child earns a medal");
                Assert.Less(Drill.MedalOf(kind, Mathf.RoundToInt(Of(TrainingSim.Child))), 4, $"{kind}: a child no platinum");
            }
            Assert.Less(table[(DrillKind.Mitts, "masher")], table[(DrillKind.Mitts, "careful child")], "mashing the mitts scores less than aiming");
            Assert.Less(table[(DrillKind.Dodge, "masher")], 1f, "punching doesn't dodge");
        }

        [Test]
        public void Medals_BronzeToPlatinum()
        {
            foreach (DrillKind kind in System.Enum.GetValues(typeof(DrillKind)))
            {
                var s = Drill.MedalScores[(int)kind];
                Assert.AreEqual(0, Drill.MedalOf(kind, 0));
                Assert.AreEqual(0, Drill.MedalOf(kind, s[0] - 1));
                for (int m = 0; m < 4; m++) Assert.AreEqual(m + 1, Drill.MedalOf(kind, s[m]), $"{kind} medal {m + 1}");
            }
        }
    }
}
