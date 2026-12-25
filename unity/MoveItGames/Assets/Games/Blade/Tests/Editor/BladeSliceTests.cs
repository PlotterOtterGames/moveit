using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>Cutting by the arrow: Wii's rules, the computer's pace by rank, simulated people against the ladder.</summary>
    public class BladeSliceTests
    {
        static BladeSlice Fresh(CpuStyle cpu = null, int seed = 1) => new BladeSlice(cpu, 10, seed);

        static void Until(BladeSlice s, SlicePhase phase, float at = 0f)
        {
            for (int i = 0; i < 3000 && !(s.Phase == phase && s.Clock >= at); i++) s.Step(1f / 60f);
            Assert.AreEqual(phase, s.Phase);
        }

        [Test]
        public void TheFirstRightCut_HasThePoint()
        {
            var s = Fresh();
            Until(s, SlicePhase.Shown, 0.3f);
            Assert.IsTrue(s.Cut(1, s.Way));
            Assert.AreEqual(1, s.Points[1]);
            Assert.IsFalse(s.Cut(0, s.Way), "too late: it's cut");
            Assert.AreEqual(0, s.Points[0]);
            Until(s, SlicePhase.Coming);
            Assert.AreEqual(0f, s.Quickest, "only the first person's own quickest is kept");
        }

        [Test]
        public void NearlyThatWay_IsThatWay()
        {
            foreach (float off in new[] { -38f, 0f, 38f })
            {
                var s = Fresh();
                Until(s, SlicePhase.Shown, 0.2f);
                float c = Mathf.Cos(off * Mathf.Deg2Rad), n = Mathf.Sin(off * Mathf.Deg2Rad);
                Assert.IsTrue(s.Cut(0, new Vector2(s.Way.x * c - s.Way.y * n, s.Way.x * n + s.Way.y * c)), $"{off} degrees off");
            }
        }

        [Test]
        public void AWrongCut_OrOneBeforeTheArrow_WaitsAMoment()
        {
            var s = Fresh();
            Until(s, SlicePhase.Waiting, 0.3f);
            Assert.IsFalse(s.Cut(0, Vector2.right));
            Assert.AreEqual(BladeSlice.PersonCaution, s.Caution[0], 0.01f, "before the arrow");
            Assert.IsFalse(s.Cut(1, Vector2.right, firm: false));
            Assert.AreEqual(0f, s.Caution[1], "a light swing is somebody getting ready");
            Until(s, SlicePhase.Shown, 0.1f);
            Assert.IsFalse(s.Cut(0, s.Way), "it still waits");
            // (square to the arrow and downward or across: no draw-back)
            var wrong = Mathf.Abs(s.Way.x) > 0.8f ? Vector2.down : s.Way.x == 0f ? Vector2.right : new Vector2(-s.Way.x, s.Way.y);
            Assert.IsFalse(s.Cut(1, wrong));
            Assert.Greater(s.Caution[1], 1.4f, "another way than the arrow's");
            for (float t = 0f; t < 3.05f; t += 1f / 60f) s.Step(1f / 60f);
            Assert.AreEqual(0f, s.Caution[0]);
            Assert.IsTrue(s.Cut(0, s.Way), "and then it may again");
        }

        [Test]
        public void DrawingBackFirst_IsNoCut_UnlessNothingFollows()
        {
            var s = Fresh();
            Until(s, SlicePhase.Shown, 0.2f);
            Assert.IsFalse(s.Cut(0, -s.Way));
            for (float t = 0f; t < 0.3f; t += 1f / 60f) s.Step(1f / 60f);
            Assert.AreEqual(0f, s.Caution[0]);
            Assert.IsTrue(s.Cut(0, s.Way), "the draw-back, then the cut");

            s = Fresh(seed: 4);
            Until(s, SlicePhase.Shown, 0.2f);
            s.Cut(0, -s.Way);
            for (float t = 0f; t < 0.6f; t += 1f / 60f) s.Step(1f / 60f);
            Assert.Greater(s.Caution[0], 1.2f, "nothing came of it: that was the cut");
        }

        [Test]
        public void FirstToTen()
        {
            var s = Fresh();
            var said = new List<SliceEventKind>();
            s.OnEvent += e => said.Add(e.Kind);
            var things = new HashSet<int>();
            for (int i = 0; i < BladeSlice.To; i++) { Until(s, SlicePhase.Shown, 0.1f); things.Add(s.Thing); s.Cut(0, s.Way); }
            Assert.AreEqual(SlicePhase.Over, s.Phase);
            Assert.AreEqual(0, s.Winner);
            Assert.AreEqual(1, said.FindAll(k => k == SliceEventKind.MatchPoint).Count);
            Assert.AreEqual(10, things.Count, "ten points, ten different things");
        }

        [Test]
        public void TheComputer_IsQuickerUpTheLadder_AndWaitsForWhoeverIsBehind()
        {
            float last = 99f;
            var line = new StringBuilder("arrow to cut: ");
            foreach (var foe in BladeRoster.Opponents)
            {
                float t = BladeSlice.CpuSeconds(foe, 0, 0);
                line.Append($"{foe.Name} {t:0.00} s  ");
                Assert.Less(t, last + 0.001f, foe.Name);
                Assert.Less(BladeSlice.CpuSeconds(foe, 0, 5), t, "behind: quicker (Wii's band)");
                Assert.GreaterOrEqual(BladeSlice.CpuSeconds(foe, 5, 0), t, "ahead: slower");
                last = t;
            }
            Debug.Log(line.ToString());
            Assert.Greater(BladeSlice.CpuSeconds(BladeRoster.Opponents[6], 0, 0), 0.75f, "a camera and a person have time against the last one too");
        }

        /// <summary>From the arrow to the cut the camera saw (s), its spread, wrong ones, cuts before the arrow.</summary>
        static readonly (string name, float mean, float spread, float wrong, float early)[] People =
        {
            ("perfect", 0.66f, 0.05f, 0f, 0f), ("good", 0.88f, 0.12f, 0.02f, 0f), ("careful child", 1.15f, 0.2f, 0.03f, 0.01f), ("child", 1.4f, 0.32f, 0.1f, 0.05f), ("struggling", 2.1f, 0.6f, 0.2f, 0.08f),
        };

        static int Match(CpuStyle foe, (string name, float mean, float spread, float wrong, float early) p, int seed, out float seconds)
        {
            var rng = new System.Random(seed * 31 + 7);
            float Gauss() { double u = 1.0 - rng.NextDouble(), v = rng.NextDouble(); return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u)) * System.Math.Cos(2.0 * System.Math.PI * v)); }
            var s = Fresh(foe, seed);
            float at = -1f;
            bool early = false;
            seconds = 0f;
            s.OnEvent += e =>
            {
                if (e.Kind == SliceEventKind.Arrow) at = Mathf.Max(0.4f, p.mean + p.spread * Gauss());
                if (e.Kind == SliceEventKind.Lands) early = rng.NextDouble() < p.early;
            };
            while (s.Phase != SlicePhase.Over && seconds < 400f)
            {
                s.Step(1f / 30f);
                seconds += 1f / 30f;
                if (early && s.Phase == SlicePhase.Waiting && s.Clock > 0.4f) { early = false; s.Cut(0, Vector2.right); }
                if (s.Phase == SlicePhase.Shown && at >= 0f && s.Clock >= at && s.Caution[0] <= 0f)
                {
                    s.Cut(0, rng.NextDouble() < p.wrong ? new Vector2(s.Way.y, -s.Way.x) : s.Way);
                    at = s.Clock + 0.7f;
                }
            }
            return s.Winner;
        }

        [Test]
        public void ThePeople_AgainstTheLadder()
        {
            const int runs = 24;
            var text = new StringBuilder($"cutting, wins of {runs} (minutes):\n");
            foreach (var p in People)
            {
                text.Append($"{p.name,-14}");
                for (int k = 0; k < BladeRoster.Opponents.Length; k++)
                {
                    int wins = 0;
                    float all = 0f;
                    for (int i = 0; i < runs; i++) { if (Match(BladeRoster.Opponents[k], p, 1 + i, out float t) == 0) wins++; all += t; }
                    text.Append($"{wins,4} ({all / runs / 60f:0.0})");
                    if (p.name == "perfect") Assert.GreaterOrEqual(wins, runs * 0.8f, $"perfect against {k}");
                    if (p.name is "child" or "careful child" && k == 0) Assert.GreaterOrEqual(wins, runs * 0.9f, p.name);
                    if (p.name == "child" && k == 6) Assert.LessOrEqual(wins, runs * 0.35f, "the last one is for good ones");
                }
                text.Append('\n');
            }
            Debug.Log(text.ToString());
        }
    }
}
