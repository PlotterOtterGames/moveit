using System;
using System.Collections.Generic;
using System.Linq;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Iks.Tests
{
    public class IksTests
    {
        const float Aspect = 4f / 3f;

        /// <summary>Somebody standing in the middle of the box camera's picture. table: what is under this height is hidden (the user's own room).</summary>
        static Stander Someone(Build build, float unit = 0.18f, float x = Aspect * 0.5f, float low = 0f, bool legs = true)
        {
            var s = new Stander { Build = build, Unit = unit, Floor = new Vector2(x, 0.10f) };
            s.Field = new Field { Room = new Rect(0.02f, 0.02f, Aspect - 0.04f, 0.96f), Low = low, Knees = legs, Ankles = legs };
            Stand(s, Stance.Rest);
            return s;
        }

        static void Stand(Stander s, Stance w)
        {
            w.Place(s.Build, s.Floor, s.Unit, s.Now);
            if (!s.Field.Knees) foreach (var j in new[] { Joint.LeftKnee, Joint.RightKnee, Joint.LeftAnkle, Joint.RightAnkle }) s.Now.Sure[(int)j] = false;
        }

        static IEnumerable<(string, Build, bool)> People()
        {
            yield return ("grown-up", new Build(), true);
            yield return ("child", Build.Child, true);
            yield return ("behind a table", new Build(), false);
        }

        [Test]
        public void EveryPage_CanBeDone_AndLandsOnWhereOneStands()
        {
            var body = new Figure();
            var caps = new List<Capsule>();
            foreach (var (name, build, legs) in People())
                for (int seed = 0; seed < 12; seed++)
                {
                    var maker = new PageMaker(seed);
                    var who = Someone(build, legs ? 0.18f : 0.20f, low: legs ? 0f : 0.30f, legs: legs);
                    for (int n = 0; n < 24; n++)
                    {
                        float s = n / 23f;
                        var page = maker.Make(new PageMaker.Wish { Strength = s, First = n == 0, O = n % 3 == 0, Bar = n % 5 == 4 }, who);
                        string what = $"{name}, seed {seed}, page {n} ({page.Move[0]}, {page.Marks.Count} marks)";
                        page.Way[0].Place(build, who.Floor, who.Unit, body);
                        for (int i = 0; i < body.Sure.Length; i++) if (!who.Now.Sure[i]) body.Sure[i] = false;
                        var v = IksRun.See(page, 0, body, 1f, caps);
                        Assert.IsTrue(v.Clean, "the way that works does: " + what);
                        Assert.AreEqual(v.Os, v.Got, "and it touches the Os: " + what);
                        Assert.IsFalse(IksRun.See(page, 0, who.Now, 0f, caps).Clean, "standing there doesn't: " + what);
                        foreach (var m in page.Marks)
                        {
                            Assert.Greater(m.At.y, who.Field.Low, "nothing where the camera sees nobody: " + what);
                            Assert.IsTrue(who.Field.Room.Contains(m.At), "in the picture: " + what);
                        }
                        Assert.Greater(page.Free[0], 0f, what);
                        Assert.Greater(page.Flash - page.Painted, 1.2f, what);
                    }
                }
        }

        /// <summary>Right before the camera, at the picture's edge, in a corner: a page still has a way out, and says so when there is hardly room.</summary>
        [Test]
        public void EveryPage_InTheSmallestRoom_HasAWayOut()
        {
            var body = new Figure();
            var caps = new List<Capsule>();
            int close = 0, pages = 0, normal = 0;
            foreach (float unit in new[] { 0.2f, 0.28f, 0.36f, 0.5f, 0.7f })
                foreach (float x in new[] { 0.12f, 0.35f, 0.5f })
                    foreach (float up in new[] { 0.1f, -0.4f })
                        for (int seed = 0; seed < 6; seed++)
                        {
                            var who = Someone(new Build(), unit, Aspect * x);
                            who.Floor.y = up;
                            Stand(who, Stance.Rest);
                            var page = new PageMaker(seed).Make(new PageMaker.Wish { Strength = seed / 5f, O = seed % 3 == 0, Bar = seed % 3 == 1 }, who);
                            string what = $"torso {unit}, at {x}, floor {up}, seed {seed}, {page.Marks.Count} marks";
                            page.Way[0].Place(who.Build, who.Floor, who.Unit, body);
                            Assert.IsTrue(IksRun.See(page, 0, body, 1f, caps).Clean, "the way that works does: " + what);
                            Assert.Greater(page.Free[0], 0.01f, "there are ways out: " + what);
                            pages++;
                            if (page.Cramped[0]) close++;
                            if (unit <= 0.2f && up > 0f && x > 0.3f && !page.Cramped[0]) normal++;
                        }
            Console.WriteLine($"small rooms: {close} of {pages} pages cramped");
            Assert.AreEqual(12, normal, "with room there is nothing cramped");
        }

        [Test]
        public void Pages_GetHarder_ByHowManyWaysWork()
        {
            float Mean(float s)
            {
                float sum = 0f;
                for (int seed = 0; seed < 30; seed++)
                {
                    var page = new PageMaker(seed).Make(new PageMaker.Wish { Strength = s }, Someone(new Build()));
                    sum += page.Free[0];
                }
                return sum / 30f;
            }
            float a = Mean(0.03f), b = Mean(0.35f), c = Mean(1f);
            Console.WriteLine($"ways that work: {a:0.00} at the start, {b:0.00} a third in, {c:0.00} at the hardest");
            Assert.Greater(a, b + 0.08f);
            Assert.Greater(b, c + 0.03f);
            Assert.Greater(c, 0.01f);
        }

        [Test]
        public void TheNextPage_AsksForSomethingElse()
        {
            int same = 0, all = 0;
            for (int seed = 0; seed < 10; seed++)
            {
                var maker = new PageMaker(seed);
                var who = Someone(new Build());
                Move last = Move.None;
                for (int n = 0; n < 20; n++)
                {
                    var m = maker.Make(new PageMaker.Wish { Strength = 0.4f }, who).Move[0];
                    if (m == last) same++;
                    all++;
                    last = m;
                }
            }
            Assert.Less(same, all / 20, $"{same} of {all} the same again");
        }

        [Test]
        public void TwoPlayers_EachInTheirHalf()
        {
            var caps = new List<Capsule>();
            var body = new Figure();
            for (int seed = 0; seed < 25; seed++)
            {
                var a = Someone(new Build(), 0.16f, 0.36f);
                var b = Someone(Build.Child, 0.12f, 0.98f);
                a.Field.Room = new Rect(0.02f, 0.02f, 0.64f, 0.96f);
                b.Field.Room = new Rect(0.67f, 0.02f, 0.64f, 0.96f);
                var page = new PageMaker(seed).Make(new PageMaker.Wish { Strength = seed / 25f, O = true }, a, b);
                foreach (var (who, k) in new[] { (a, 0), (b, 1) })
                {
                    Assert.IsTrue(page.Marks.Any(m => m.Player == k && m.Kind != Kind.O));
                    page.Way[k].Place(who.Build, who.Floor, who.Unit, body);
                    Assert.IsTrue(IksRun.See(page, k, body, 1f, caps).Clean, $"seed {seed}, player {k + 1}");
                }
            }
        }

        [Test]
        public void PaintLands_WhereItTouched_AndStaysOnThatArm()
        {
            var who = Someone(new Build());
            var page = new Page();
            var hand = who.Now.Hand(Joint.RightElbow, Joint.RightWrist);
            page.Marks.Add(new Mark { Kind = Kind.X, At = hand + new Vector2(0.10f, 0f) * who.Unit, Size = 0.31f * who.Unit, R = 0.09f * who.Unit });
            var v = IksRun.See(page, 0, who.Now, 0f, new List<Capsule>());
            Assert.AreEqual(Part.ForearmR, v.Part);
            var splat = new Splat { Part = v.Part, On = v.On };
            Assert.Less(Vector2.Distance(v.At, IksRun.Place(who.Now, splat)), 1e-4f, "there and back");
            // the arm goes up: the paint goes with it
            var up = Stance.Rest;
            up.ArmR = 175f;
            Stand(who, up);
            Assert.Less(Vector2.Distance(who.Now.Hand(Joint.RightElbow, Joint.RightWrist), IksRun.Place(who.Now, splat)), 0.35f * who.Unit);
        }

        [Test]
        public void AJointTheCameraIsntSureOf_TouchesNothing()
        {
            var who = Someone(new Build());
            var page = new Page();
            page.Marks.Add(new Mark { Kind = Kind.X, At = who.Now[Joint.LeftWrist] - new Vector2(0.12f, 0.1f) * who.Unit, Size = 0.31f * who.Unit, R = 0.09f * who.Unit });
            var caps = new List<Capsule>();
            Assert.IsFalse(IksRun.See(page, 0, who.Now, 0f, caps).Clean);
            who.Now.Sure[(int)Joint.LeftWrist] = false;
            Assert.IsTrue(IksRun.See(page, 0, who.Now, 0f, caps).Clean);
        }

        // ---------------------------------------------------------------- the photo's moment

        [Test]
        public void ThePhoto_IsJudgedOnItsOwnMoment_JumpsOfThePoseModelLeftOut() => Moments(30);

        [Test]
        public void ThePhoto_OfTwoPlayers_HalfAsManyPoses() => Moments(15);

        static void Moments(int hz)
        {
            var rng = new System.Random(3);
            var build = new Build();
            float worst = 0f, sum = 0f;
            int n = 0;
            for (int run = 0; run < 60; run++)
            {
                var track = new PoseTrack();
                var a = Stance.Rest;
                var b = new Stance { ArmL = 90f, ArmR = 160f, X = 1.2f, Crouch = 0.4f, LegL = 5f, LegR = 5f };
                Stance S(double t) { float k = Mathf.Clamp01((float)(t - 0.5) / 0.5f); return Stance.Lerp(a, b, k * k * (3 - 2 * k)); }
                var f = new Figure();
                var joints = new Vector3[17];
                var vis = Enumerable.Repeat(0.95f, 17).ToArray();
                double phase = rng.NextDouble() / hz;
                double at = 0.55 + rng.NextDouble() * 0.6;
                for (double t = phase; t < at + 0.12; t += 1.0 / hz)          // (a photo is judged a moment after it was taken)
                {
                    S(t).Place(build, new Vector2(0.6f, 0.1f), 0.18f, f);
                    for (int j = 0; j < 17; j++) joints[j] = f.J[j] + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.006f;
                    if (rng.Next(25) == 0) joints[10] += new Vector3(0.1f, -0.08f);   // a wrist somewhere else for one picture
                    track.Add(1000.0 + t, joints, vis);
                }
                var seen = new Figure();
                Assert.IsTrue(track.At(1000.0 + at, seen));
                S(at).Place(build, new Vector2(0.6f, 0.1f), 0.18f, f);
                for (int j = 0; j < 17; j++)
                {
                    float e = Vector2.Distance(seen.J[j], f.J[j]) / 0.18f;
                    worst = Mathf.Max(worst, e);
                    sum += e;
                    n++;
                }
            }
            Console.WriteLine($"{hz} poses a second: {sum / n:0.000} torso lengths off, {worst:0.000} at worst");
            Assert.Less(sum / n, hz == 30 ? 0.03f : 0.05f);
            Assert.Less(worst, hz == 30 ? 0.35f : 0.60f);
        }

        [Test]
        public void NobodyInThePhoto_IsNoJudgement()
        {
            var track = new PoseTrack();
            Assert.IsFalse(track.At(10, new Figure()));
            var f = new Figure();
            Stance.Rest.Place(new Build(), new Vector2(0.6f, 0.1f), 0.18f, f);
            track.Add(5, f.J.Select(p => (Vector3)p).ToArray(), Enumerable.Repeat(0.9f, 17).ToArray());
            Assert.IsFalse(track.At(5.5, new Figure()));
            Assert.IsTrue(track.At(5.02, new Figure()));
        }

        // ---------------------------------------------------------------- whole matches

        static (IksRun run, float seconds) Play(IksPilot one, IksPilot other, int seed)
        {
            var pilots = new[] { one, other };
            var run = new IksRun(seed);
            var maker = new PageMaker(seed * 31 + 7);
            var who = new Stander[2];
            for (int k = 0; k < 2; k++)
            {
                who[k] = Someone(pilots[k].Build, pilots[k].Build.Nose > 0.5f ? 0.13f : 0.17f, k == 0 ? 0.36f : 0.97f);
                who[k].Field.Room = new Rect(k == 0 ? 0.02f : 0.68f, 0.02f, 0.63f, 0.96f);
            }
            var body = new Figure();
            var caps = new List<Capsule>();
            float time = 0f, dt = 1f / 30f;
            while (run.Now != IksRun.Stage.Over)
            {
                if (run.Now == IksRun.Stage.Ready)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        who[k].Floor.x += pilots[k].Settle() * who[k].Unit;
                        run.Fit(k, who[k]);
                        Stand(who[k], pilots[k].Now);
                    }
                    run.Begin(maker.Make(run.Wish(), who));
                }
                run.Step(dt);
                time += dt;
                for (int k = 0; k < 2; k++) pilots[k].Step(run.Page, k, run.At, run.Now == IksRun.Stage.Shown, dt);
                if (run.Now != IksRun.Stage.Flash) continue;
                var seen = new Verdict[2];
                for (int k = 0; k < 2; k++)
                {
                    pilots[k].Now.Place(pilots[k].Build, who[k].Floor, who[k].Unit, body);
                    seen[k] = IksRun.See(run.Page, k, body, run.Who[k].Strength, caps);
                }
                run.Judge(seen);
                Assert.Less(time, 400f, "a match ends");
            }
            return (run, time);
        }

        /// <summary>Forty matches: how often each wins, their points, the photos, the seconds.</summary>
        static (float first, float second, float even, float seconds, float clean, float apart) Mean(string name, Func<int, IksPilot> one, Func<int, IksPilot> other)
        {
            const int n = 40;
            int a = 0, b = 0, even = 0, photos = 0, extra = 0;
            float pa = 0f, pb = 0f, s = 0f, clean = 0f;
            for (int seed = 1; seed <= n; seed++)
            {
                var (run, seconds) = Play(one(seed), other(seed + 1000), seed);
                if (run.Winner == 0) a++; else if (run.Winner == 1) b++; else even++;
                if (run.Number > IksRun.Photos) extra++;
                photos += run.Number;
                pa += run.Who[0].Points;
                pb += run.Who[1].Points;
                clean += (run.Who[0].Clean + run.Who[1].Clean) / (2f * run.Number);
                s += seconds;
            }
            Console.WriteLine($"{name,-24} wins {a} : {b}, {even} even, {extra} went to a decider; points {pa / n:0.0} : {pb / n:0.0}, {100f * clean / n:0} % of the photos clean, {s / n:0} s");
            return (a / (float)n, b / (float)n, even / (float)n, s / n, clean / n, Mathf.Abs(pa - pb) / n);
        }

        [Test]
        public void Match_TwoGoodPlayers_IsOpen()
        {
            var m = Mean("good : good", IksPilot.Good, IksPilot.Good);
            Assert.That(m.first, Is.InRange(0.25f, 0.75f));
            Assert.Less(m.even, 0.15f, "it is decided");
            Assert.That(m.seconds, Is.InRange(50f, 110f));
        }

        [Test]
        public void Match_TwoChildren_IsOpen()
        {
            var m = Mean("child : child", IksPilot.Child, IksPilot.Child);
            Assert.That(m.first, Is.InRange(0.25f, 0.75f));
            Assert.Greater(m.clean, 0.5f, "more often clean than not");
        }

        [Test]
        public void Match_AChildAgainstAGrownUp_StaysClose()
        {
            var m = Mean("good : child", IksPilot.Good, IksPilot.Child);
            Assert.Greater(m.first, m.second, "who is better wins");
            Assert.Less(m.apart, 2.5f, "but it stays close to the end (this grown-up is wrong in 3 photos of a hundred)");
        }

        [Test]
        public void Match_StandingStill_NeverWins()
        {
            var m = Mean("small child : still", IksPilot.SmallChild, IksPilot.Still);
            Assert.AreEqual(0f, m.second);
        }

        static readonly Verdict Hit = new Verdict { There = true, Touched = 0, Part = Part.Torso }, Clean = new Verdict { There = true, Touched = -1 }, Gold = new Verdict { There = true, Touched = -1, Os = 1, Got = 1 };

        static void Photo(IksRun run, Page page, Verdict a, Verdict b)
        {
            Assert.AreEqual(IksRun.Stage.Ready, run.Now);
            run.Begin(page);
            int guard = 0, lamps = 0;
            while (run.Now != IksRun.Stage.Flash) { run.Step(0.05f); Assert.GreaterOrEqual(run.Lamps, lamps); lamps = run.Lamps; Assert.Less(guard++, 1000); }
            Assert.AreEqual(3, run.Lamps);
            run.Judge(a, b);
            while (run.Now == IksRun.Stage.Shown) run.Step(0.05f);
        }

        static Page APage() => new PageMaker(1).Make(new PageMaker.Wish { First = true }, Someone(new Build(), 0.16f, 0.36f), Someone(new Build(), 0.16f, 0.98f));

        [Test]
        public void TenPhotos_TheCleanerOneWins_AGoldenPhotoCountsTwiceAndWashesOneOff()
        {
            var run = new IksRun(1);
            var page = APage();
            Photo(run, page, Hit, Hit);
            Photo(run, page, Gold, Clean);
            Assert.AreEqual(0, run.Who[0].Splats.Count);
            Assert.AreEqual(1, run.Who[1].Splats.Count);
            Assert.AreEqual(2, run.Who[0].Points);
            Assert.AreEqual(1, run.Who[1].Points);
            for (int i = 2; i < 10; i++) Photo(run, page, i < 6 ? Hit : Clean, i < 5 ? Hit : Clean);
            Assert.AreEqual(6, run.Who[1].Points);
            Assert.AreEqual(6, run.Who[0].Points);
            Assert.IsTrue(run.Deciding, "the same: one more");
            Photo(run, page, Clean, Hit);
            Assert.AreEqual(IksRun.Stage.Over, run.Now);
            Assert.AreEqual(0, run.Winner);
        }

        [Test]
        public void ATie_IsDecidedByAtMostThreeMorePhotos()
        {
            var run = new IksRun(1);
            var page = APage();
            for (int i = 0; i < 13; i++) { Assert.AreEqual(i >= 10, run.Deciding); Photo(run, page, Clean, Clean); }
            Assert.AreEqual(IksRun.Stage.Over, run.Now);
            Assert.AreEqual(-1, run.Winner);
            Assert.IsFalse(run.Deciding);
        }

        [Test]
        public void EachHalf_IsAsHardAsItsPlayer()
        {
            var run = new IksRun(1);
            var page = APage();
            for (int i = 0; i < 6; i++) Photo(run, page, Clean, Hit);
            Assert.Greater(run.Who[0].Strength, 0.6f);
            Assert.AreEqual(0f, run.Who[1].Strength);
            Assert.AreEqual(0f, run.Strength, "the time is the slower one's");
            int first = 0, second = 0, os = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                var a = Someone(new Build(), 0.16f, 0.36f);
                var b = Someone(Build.Child, 0.12f, 0.98f);
                a.Field.Room = new Rect(0.02f, 0.02f, 0.64f, 0.96f);
                b.Field.Room = new Rect(0.67f, 0.02f, 0.64f, 0.96f);
                run.Fit(0, a);
                run.Fit(1, b);
                foreach (var m in new PageMaker(seed).Make(run.Wish(), a, b).Marks)
                    if (m.Kind == Kind.X) { if (m.Player == 0) first++; else second++; }
                    else if (m.Kind == Kind.O && m.Player == 1) os++;
            }
            Assert.Greater(first, second * 2);
            Assert.Greater(os, 10, "whoever is far behind can catch up");
        }
    }
}
