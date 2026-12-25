using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Arcade.Tests
{
    /// <summary>The ride's rules on simulated riders who are seen by a camera with its delay.</summary>
    public class RideTests
    {
        static RideTrack _track;
        static RideTrack Track
        {
            get
            {
                if (_track != null) return _track;
                // (from Unity the project's folder, from the quick runner the repository's)
                const string file = "Assets/Games/Arcade/Art/ride_world.bytes";
                return _track = new RideTrack(File.ReadAllBytes(File.Exists(file) ? file : "unity/MoveItGames/" + file));
            }
        }

        static RideRun Ride(int ride, int players = 1, int help = 0) => new RideRun(new RideCourse(Track, new RideRules(ride, players, help)));

        /// <summary>A whole ride by simulated riders: their pose is seen <paramref name="lag"/> seconds later, that many times a second.</summary>
        static RideRun Go(RideRun run, RidePilot[] pilots, float lag = 0.11f, float rate = 30f, List<RideNews> all = null)
        {
            const float dt = 1f / 60f;
            var late = new Queue<(double, int, RidePose)>();
            double next = 0;
            int turn = 0;
            while (!run.Over)
            {
                run.Step(dt);
                for (int k = 0; k < run.Players; k++)
                {
                    if (pilots[k] == null) continue;
                    var p = pilots[k].Step(run, k, dt);
                    if (run.Clock >= next && (run.Players == 1 || turn % 2 == k)) late.Enqueue((run.Clock + lag, k, p));
                }
                if (run.Clock >= next) { next += 1.0 / rate; turn++; }
                while (late.Count > 0 && late.Peek().Item1 <= run.Clock) { var (_, k, p) = late.Dequeue(); run.See(k, p); }
                all?.AddRange(run.News);
                run.News.Clear();
            }
            return run;
        }

        [Test]
        public void TheWay_IsARound_TheCarNeverStandsStill()
        {
            Assert.That(Track.Length, Is.InRange(600f, 1100f));
            Assert.That(Vector3.Distance(Track.Place(0f), Track.Place(Track.Length - 0.01f)), Is.LessThan(0.5f));
            for (int ride = 1; ride <= RideRules.Rides; ride++)
            {
                var c = new RideCourse(Track, new RideRules(ride));
                Assert.That(c.Whole, Is.InRange(60, 125), $"ride {ride}");
                Assert.That(c.GoneAt(c.Whole), Is.EqualTo(Track.Length).Within(0.5f));
                foreach (float s in new[] { 30f, 90f, 104f, 350f, 700f }) Assert.That(Track.Wrap(c.GoneAt(c.ClockAt(s)) + Track.Stand), Is.EqualTo(s).Within(0.6f));
                for (double t = 1; t < c.Whole - 1.5; t += 0.5) Assert.That(c.GoneAt(t + 0.5) - c.GoneAt(t), Is.GreaterThan(0.2f), $"at {t}");
            }
        }

        [Test]
        public void EveryRide_HasEverything_AndTimeForIt()
        {
            for (int ride = 1; ride <= RideRules.Rides; ride++)
                for (int players = 1; players <= 2; players++)
                {
                    var c = new RideCourse(Track, new RideRules(ride, players));
                    int Of(RideKind k) => c.Things.Count(q => q.Kind == k);
                    Assert.That(Of(RideKind.Balloon), Is.GreaterThan(30 * players), $"ride {ride}");
                    Assert.That(Of(RideKind.Bar), Is.GreaterThanOrEqualTo(2), $"ride {ride}");
                    Assert.That(Of(RideKind.Board), Is.GreaterThanOrEqualTo(3), $"ride {ride}");
                    Assert.That(Of(RideKind.Big), Is.GreaterThanOrEqualTo(1), $"ride {ride}");
                    // a new thing never comes on top of the one before
                    var groups = c.Things.GroupBy(q => q.Group).Select(g => (from: g.Min(q => q.At), to: g.Max(q => q.At), kind: g.First().Kind)).OrderBy(g => g.from).ToList();
                    for (int i = 1; i < groups.Count; i++) Assert.That(groups[i].from - groups[i - 1].to, Is.GreaterThan(0.6), $"ride {ride}, {groups[i - 1].kind} then {groups[i].kind} at {groups[i].from:0.0}");
                    // nothing where the car stands or in the loop but the rows made for it
                    foreach (var q in c.Things.Where(q => q.Kind != RideKind.Balloon)) Assert.That(q.S < RideCourse.LoopFrom || q.S > RideCourse.LoopTo, $"{q.Kind} in the loop");
                    Assert.That(c.Things.Min(q => q.At), Is.GreaterThan(3.0));
                    Assert.That(c.Things.Max(q => q.At), Is.LessThan(c.Whole - 1.5));
                }
        }

        [Test]
        public void TheFirstRide_ShowsOneThingAfterTheOther()
        {
            var c = new RideCourse(Track, new RideRules(1));
            var kinds = new List<RideKind>();
            foreach (var q in c.Things) if (!kinds.Contains(q.Kind)) kinds.Add(q.Kind);
            Assert.That(kinds, Is.EqualTo(new[] { RideKind.Balloon, RideKind.Board, RideKind.Bar, RideKind.Big }));
            Assert.That(c.Things.First(q => q.Kind == RideKind.Board).Shape[0], Is.EqualTo(0));
        }

        [Test]
        public void APerfectRider_GetsNearlyEverything_StandingStillNothing()
        {
            foreach (int ride in new[] { 1, 5, 12 })
            {
                var run = Go(Ride(ride), new[] { new RidePilot(1, RidePilot.Skill.Perfect) });
                Assert.That(run.Share(0), Is.GreaterThan(0.93f), $"ride {ride}: {run.Balloons[0]} of {run.Course.Of[0]}");
                var still = new RidePilot(1, new RidePilot.Skill { Speed = 0f, Lead = 0f, Lets = 1f });
                Assert.That(Go(Ride(ride), new[] { still }).Share(0), Is.LessThan(0.02f), $"ride {ride}, standing still");
            }
        }

        [Test]
        public void TwoRiders_EachTheirOwn_TheBigOneTakesBoth()
        {
            var all = new List<RideNews>();
            var run = Go(Ride(4, 2), new[] { new RidePilot(1, RidePilot.Skill.Perfect), new RidePilot(2, RidePilot.Skill.Perfect) }, 0.15f, 30f, all);
            Assert.That(run.Share(0), Is.GreaterThan(0.88f));
            Assert.That(run.Share(1), Is.GreaterThan(0.88f));
            Assert.That(all.Count(q => q.Kind == RideNewsKind.Big), Is.GreaterThan(1));
            // one of them away: the other one's balloons are theirs, the big ones stay
            all.Clear();
            run = Go(Ride(4, 2), new[] { new RidePilot(1, RidePilot.Skill.Perfect), null }, 0.15f, 30f, all);
            Assert.That(run.Balloons[1], Is.EqualTo(0));
            Assert.That(run.Share(0), Is.GreaterThan(0.70f));
            Assert.That(all.Count(q => q.Kind == RideNewsKind.Big), Is.EqualTo(0));
        }

        [Test]
        public void Shapes_AreToldApart()
        {
            var run = Ride(1);
            for (int a = 0; a < RideShape.All.Length; a++)
            {
                var p = new RidePose { SureL = true, SureR = true };
                RideRun.Places(RideShape.All[a], -1, out p.ElbowL, out p.HandL);
                RideRun.Places(RideShape.All[a], 1, out p.ElbowR, out p.HandR);
                for (int b = 0; b < RideShape.All.Length; b++)
                {
                    float off = run.OffShape(p, b);
                    if (a == b) Assert.That(off, Is.LessThan(0.01f), RideShape.All[a].Name);
                    else Assert.That(off, Is.GreaterThan(1.05f), $"{RideShape.All[a].Name} is taken for {RideShape.All[b].Name}");
                }
            }
        }

        [Test]
        public void ABar_AskedForLowEnough_AMomentBefore()
        {
            foreach (var (down, from, to, under) in new[] { (0.35f, -0.9, 0.2, true), (0.35f, -0.30, 0.2, true), (0.10f, -0.9, 0.2, false), (0.35f, -0.9, -0.5, false), (0.35f, 0.05, 0.5, false) })
            {
                var run = Ride(3);
                var bar = run.Course.Things.First(q => q.Kind == RideKind.Bar);
                RideNewsKind? told = null;
                while (run.Clock < bar.At + 0.3)
                {
                    run.Step(1 / 60.0);
                    double t = run.Clock - 0.1;
                    run.See(0, new RidePose { T = t, SureL = true, SureR = true, Down = t > bar.At + from && t < bar.At + to ? down : 0f });
                    foreach (var n in run.News) if (n.Thing == bar) told = n.Kind;
                    run.News.Clear();
                }
                Assert.That(told, Is.EqualTo(under ? RideNewsKind.Under : RideNewsKind.Bonk), $"{down} from {from} to {to}");
            }
        }

        [Test]
        public void Reader_StandingHeight_ADuckAndSittingDown()
        {
            var r = new RideReader();
            RidePose At(double t, float shoulder, float hip) => r.Read(t, new Vector2(0f, shoulder), new Vector2(0f, hip), new Vector2(-0.1f, hip), 1f, new Vector2(0.1f, hip), 1f, new Vector2(-0.1f, 0.5f * (shoulder + hip)), new Vector2(0.1f, 0.5f * (shoulder + hip)));
            double t = 0;
            for (int i = 0; i < 60; i++) Assert.That(At(t += 0.033, 0.70f, 0.50f).Down, Is.EqualTo(0f).Within(0.02f));
            for (int i = 0; i < 25; i++) Assert.That(At(t += 0.033, 0.62f, 0.42f).Down, Is.GreaterThan(0.33f));         // knees bent
            for (int i = 0; i < 15; i++) At(t += 0.033, 0.70f, 0.50f);
            Assert.That(At(t += 0.033, 0.70f, 0.50f).Down, Is.EqualTo(0f).Within(0.05f));
            for (int i = 0; i < 12; i++) Assert.That(At(t += 0.033, 0.64f, 0.50f).Down, Is.GreaterThan(0.24f));         // bent forward
            // they sit down on the couch and stay there: after a while that's their height
            for (int i = 0; i < 30 * 12; i++) At(t += 0.033, 0.45f, 0.25f);
            Assert.That(At(t += 0.033, 0.45f, 0.25f).Down, Is.LessThan(0.15f));
        }

        [Test]
        public void Reader_AHandThrownAwayForOnePicture_StaysWhereItWas()
        {
            var r = new RideReader();
            RidePose At(double t, Vector2 hand) => r.Read(t, new Vector2(0f, 0.7f), new Vector2(0f, 0.5f), new Vector2(-0.1f, 0.5f), 1f, hand, 0.9f, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 5; i++) At(i * 0.033, new Vector2(0.2f, 0.7f));
            var odd = At(0.2, new Vector2(-0.1f, 0.6f));
            Assert.That(odd.HandR.x, Is.EqualTo(1f).Within(0.05f));
            Assert.That(At(0.233, new Vector2(0.2f, 0.7f)).HandR.x, Is.EqualTo(1f).Within(0.05f));
            At(0.27, new Vector2(-0.1f, 0.6f));
            Assert.That(At(0.30, new Vector2(-0.1f, 0.6f)).HandR.x, Is.LessThan(0f));       // (twice: it is there)
        }

        [Test]
        public void Progress_GoesOnWithAStar_StaysAndGetsGentlerWithout()
        {
            var p = new RideProgress("");
            Assert.That(p.Record(1, 0.30f), Is.True);
            Assert.That((p.Ride, p.Help, p.Best[1]), Is.EqualTo((1, 1, 30)));
            Assert.That(p.Record(1, 0.20f), Is.False);
            Assert.That(p.Record(1, 0.80f), Is.True);
            Assert.That((p.Ride, p.Help), Is.EqualTo((2, 1)));
            var q = new RideProgress(p.ToString());
            Assert.That((q.Ride, q.Help, q.Best[1]), Is.EqualTo((2, 1, 80)));
            Assert.That(new RideProgress("v2;12;3").Ride, Is.EqualTo(1));      // (the old booths' save)
            q.Record(RideRules.Rides, 1f);
            Assert.That(q.Ride, Is.EqualTo(1));
        }

        static float Mean(int ride, RidePilot.Skill how, int players = 1, float lag = 0.11f)
        {
            float sum = 0f;
            const int n = 4;
            for (int i = 0; i < n; i++) sum += Go(Ride(ride, players), new[] { new RidePilot(10 + i, how), new RidePilot(50 + i, how) }, lag).Share(0);
            return sum / n;
        }

        [Test]
        public void Balance_ByRide()
        {
            var text = new StringBuilder("share of the balloons (stars): perfect, good, child, small child, small child helped\n");
            foreach (int ride in new[] { 1, 3, 6, 9, 12 })
            {
                float a = Mean(ride, RidePilot.Skill.Perfect), b = Mean(ride, RidePilot.Skill.Good), c = Mean(ride, RidePilot.Skill.Child), d = Mean(ride, RidePilot.Skill.Small);
                float e = 0f;
                for (int i = 0; i < 4; i++) e += Go(Ride(ride, 1, 3), new[] { new RidePilot(10 + i, RidePilot.Skill.Small) }).Share(0) / 4f;
                text.AppendLine($"ride {ride}: {string.Join("  ", new[] { a, b, c, d, e }.Select(q => $"{q:0.00} ({RideRules.StarsFor(q)})"))}   {Ride(ride).Course.Of[0]} balloons in {Ride(ride).Course.Whole:0} s");
                Assert.That(a, Is.GreaterThan(b - 0.03f));
                Assert.That(b, Is.GreaterThan(c));
                Assert.That(c, Is.GreaterThan(d));
                Assert.That(RideRules.StarsFor(b), Is.GreaterThanOrEqualTo(ride < 9 ? 2 : 1), $"a good rider on ride {ride}");
                Assert.That(RideRules.StarsFor(c), Is.GreaterThanOrEqualTo(1), $"a child on ride {ride}");
            }
                        Console.WriteLine(text.ToString());
        }
    }
}
