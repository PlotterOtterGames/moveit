using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Fairy.Tests
{
    /// <summary>The garden's nights: their rules one by one, then whole nights played by grown-ups and children.</summary>
    public class NightTests
    {
        const float Dt = 1f / 60f;
        const int All = 63;

        static void Run(Night n, float seconds) { for (float t = 0; t < seconds; t += Dt) n.Step(Dt); }

        static Shadow Until(Night n, Func<Shadow, bool> what, float most = 60f)
        {
            for (float t = 0; t < most; t += Dt)
            {
                n.Step(Dt);
                foreach (var s in n.Shadows) if (what(s)) return s;
            }
            return null;
        }

        [Test] public void ASign_HitsEveryoneWhoWearsIt_NobodyElse()
        {
            var n = new Night(3, 1, 5, All);
            Until(n, s => n.Shadows.Count(q => q.Seen) >= 2);
            var seen = n.Shadows.Where(s => s.Seen).ToList();
            var sign = seen[0].Wears;
            var before = seen.ToDictionary(s => s.Id, s => s.Done);
            int hit = n.Cast(sign);
            Assert.AreEqual(seen.Count(s => before[s.Id] != s.Done), hit);
            foreach (var s in seen) Assert.AreEqual(before[s.Id] + (s.Signs[before[s.Id]] == sign ? 1 : 0), s.Done);
            Assert.AreEqual(0, new Night(1).Cast(Sign.Dash), "nobody there: nothing");
        }

        [Test] public void OutOfSigns_ItsFree_AndTheAnimalStays()
        {
            var n = new Night(1, 1, 1, All);
            var s = Until(n, q => q.Seen);
            while (s.Alive) Assert.Greater(n.Cast(s.Wears), 0);
            Assert.AreEqual(1, n.Freed.Count);
            Assert.AreEqual(s.Inside, n.Freed[0]);
            Assert.IsTrue(n.News.Any(q => q.What == Told.Freed && q.Shadow == s.Id));
        }

        [Test] public void OneLeftAlone_TakesAKid_ASignFreesIt_TheKidRunsHome()
        {
            var n = new Night(1, 1, 1, All);
            var s = Until(n, q => q.Doing == Doing.Carries);
            Assert.IsNotNull(s);
            Assert.AreEqual(KidIs.Taken, n.Kids[s.Kid].Is);
            Assert.AreEqual(1, s.Left, "one sign and it lets go");
            int kid = s.Kid;
            n.Cast(s.Wears);
            Assert.AreEqual(KidIs.Runs, n.Kids[kid].Is);
            Run(n, 0.1f);
            Until(n, q => n.Kids[kid].Is == KidIs.Home, 6f);
            Assert.AreEqual(KidIs.Home, n.Kids[kid].Is);
        }

        [Test] public void NobodyPlays_AllKidsAreCarriedOff_TheNightGoesOnFromTheSameHour()
        {
            var n = new Night(2, 1, 3, All);
            float t = 0f;
            for (; n.Now != Night.Stage.Lost && t < 200f; t += Dt) n.Step(Dt);
            Assert.AreEqual(Night.Stage.Lost, n.Now);
            Assert.AreEqual(0, n.KidsHere);
            Assert.Greater(t, 18f, "even who does nothing sees something first");
            var hour = n.Hour;
            n.Again();
            Assert.AreEqual(hour, n.Hour);
            Assert.AreEqual(3, n.KidsHere);
            Assert.AreEqual(Night.Stage.Waves, n.Now);
            Assert.AreEqual(2, n.Bells);
        }

        [Test] public void ANewSign_ComesAlone_AndWaits()
        {
            var n = new Night(1, 1, 1, 0);
            var s = Until(n, q => q.Teach && q.Doing == Doing.Waits);
            Assert.IsNotNull(s);
            Run(n, 25f);
            Assert.AreEqual(1, n.Shadows.Count(q => q.Alive), "nobody else comes until it's drawn");
            Assert.AreEqual(3, n.Kids.Count(k => k.Is == KidIs.Home), "and it takes nobody");
            Assert.AreEqual(1, n.Cast(s.Wears));
            Assert.AreEqual(SignReader.Bit(s.Wears), n.Known);
        }

        [Test] public void TheClock_FillsWithSigns_AndBlownItHitsAll()
        {
            var n = new Night(4, 1, 2, All);
            Assert.IsFalse(n.Blow());
            var p = NightPilot.Good.With(3);
            p.Remembers = 999f;
            for (float t = 0; t < 120f && !n.ClockIsFull; t += Dt) { n.Step(Dt); p.Step(n, Dt); }
            Assert.IsTrue(n.ClockIsFull);
            Until(n, s => n.Shadows.Count(q => q.Seen) >= 2);
            var seen = n.Shadows.Where(q => q.Seen).Select(q => (q, q.Left)).ToList();
            Assert.IsTrue(n.Blow());
            foreach (var (q, left) in seen) Assert.AreEqual(Mathf.Max(0, left - 2), q.Left);
            Assert.AreEqual(0, n.Seeds);
        }

        [Test] public void TheGreatOne_ComesLast_FreeItTurnsTheHour_AndBringsALostKidBack()
        {
            var n = new Night(2, 1, 4, All);
            var p = NightPilot.Perfect.With(1);
            for (float t = 0; t < 200f && n.Now != Night.Stage.Great; t += Dt) { n.Step(Dt); p.Step(n, Dt); }
            Assert.AreEqual(Night.Stage.Great, n.Now);
            n.Kids[1].Is = KidIs.Gone;
            for (float t = 0; t < 90f && n.Now == Night.Stage.Great; t += Dt) { n.Step(Dt); p.Step(n, Dt); }
            Assert.AreEqual(Night.Stage.Turning, n.Now);
            Assert.Contains(Animal.Bear, n.Freed);
            Assert.AreEqual(3, n.KidsHere);
            Run(n, NightRules.HourSeconds + 0.1f);
            Assert.AreEqual(Hour.Night, n.Hour);
        }

        [Test] public void Plans_HaveOnlyWhatTheNightKnows()
        {
            for (int night = 1; night <= 14; night++)
                foreach (Hour h in Enum.GetValues(typeof(Hour)))
                    for (int seed = 0; seed < 12; seed++)
                        foreach (var wave in NightRules.Plan(night, h, 1 + seed % 2, seed, seed % 3 == 0 ? 0 : All))
                        {
                            Assert.Greater(wave.Count, 1);
                            foreach (var c in wave)
                            {
                                Assert.IsTrue(c.Signs.Length > 0 && c.Signs.All(NightRules.Signs(night, h).Contains));
                                for (int i = 1; i < c.Signs.Length; i++) Assert.AreNotEqual(c.Signs[i - 1], c.Signs[i], "two of the same in a row read as one");
                            }
                        }
        }

        /// <summary>Whole nights: how many are won at once (without going on from an hour), the kids kept, the minutes, signs a minute.</summary>
        static (int won, float bells, float minutes, float lost) Nights(NightPilot who, int night, int players, int runs = 10)
        {
            int won = 0;
            float bells = 0, time = 0, lost = 0;
            for (int i = 0; i < runs; i++)
            {
                var n = new Night(night, players, i + 1, All);
                var p = Enumerable.Range(0, players).Select(k => { var q = who.With(i * 13 + k); q.Player = k; return q; }).ToArray();
                while (n.Now != Night.Stage.Won && n.Lost < 6 && n.Time < 1500f)
                {
                    n.Step(Dt);
                    foreach (var q in p) q.Step(n, Dt);
                    if (n.Now == Night.Stage.Lost) n.Again();
                    n.News.Clear();
                }
                if (n.Now == Night.Stage.Won && n.Lost == 0) won++;
                bells += n.Now == Night.Stage.Won ? n.Bells : 0;
                lost += n.Lost;
                time += n.Time / 60f;
            }
            return (won, bells / runs, time / runs, lost / runs);
        }

        [Test] public void Balance_ByNight()
        {
            var nights = new[] { 1, 2, 3, 5, 8, 12, 18 };
            var got = new Dictionary<string, (int won, float bells, float minutes, float lost)>();
            foreach (var who in new[] { NightPilot.Perfect, NightPilot.Good, NightPilot.Child, NightPilot.Small })
            {
                var line = "";
                foreach (int n in nights)
                {
                    var r = got[who.Name + n] = Nights(who, n, 1);
                    line += FormattableString.Invariant($"  {n}: {r.won,2}/10 {r.bells:0.0} bells {r.minutes:0.0} min {r.lost:0.0} lost |");
                }
                Console.WriteLine($"  {who.Name,-12}{line}");
            }
            foreach (var who in new[] { NightPilot.Good, NightPilot.Child })
                Console.WriteLine($"  two: {who.Name,-7}" + string.Join(" |", new[] { 1, 5, 12, 18 }.Select(n => { var r = Nights(who, n, 2); return FormattableString.Invariant($"  {n}: {r.won,2}/10 {r.bells:0.0} bells {r.minutes:0.0} min {r.lost:0.0} lost"); })));
            Assert.GreaterOrEqual(got["child1"].won, 9, "a child's first night");
            Assert.GreaterOrEqual(got["small child1"].won, 6, "a small child's first night");
            Assert.GreaterOrEqual(got["child2"].won, 7);
            Assert.GreaterOrEqual(got["good5"].won, 8);
            Assert.GreaterOrEqual(got["perfect12"].won, 8);
            Assert.Greater(got["child12"].lost, 0.5f, "the nights get harder");
            foreach (int n in nights) Assert.GreaterOrEqual(got["small child" + n].bells, 1f, "a lost night comes back gentler: everybody gets through");
            Assert.Less(got["small child5"].lost, 3f);
            Assert.Less(got["good18"].bells, 2.95f, "the late nights ask something of a good player");
            Assert.Less(got["child1"].minutes, 7.5f);
        }
    }
}
