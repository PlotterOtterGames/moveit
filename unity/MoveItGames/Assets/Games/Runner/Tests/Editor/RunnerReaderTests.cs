using System;
using NUnit.Framework;

namespace MoveIt.Games.Runner.Tests
{
    /// <summary>
    /// The body read as jumps, ducks and lanes (2026-12-23), on simulated bodies at the box camera's rate with the noise of its recordings.
    /// The recordings themselves are private and stay out of the tests: tools/motion/runner_bench plays them.
    /// </summary>
    public class RunnerReaderTests
    {
        const float Torso = 0.2f;

        /// <summary>A body whose middle does what <paramref name="move"/> says (seconds -> aside, up in torso lengths) for <paramref name="seconds"/>.</summary>
        static RunnerReader Play(Func<float, (float x, float y)> move, float seconds, float rate, int seed, Action<RunnerReader, float> each = null)
        {
            var rng = new Random(seed);
            var r = new RunnerReader();
            r.Start(0.5f, 0.5f, Torso);
            float phase = (float)rng.NextDouble() / rate;
            for (float t = phase; t < seconds; t += 1f / rate)
            {
                var (x, y) = move(t);
                float n() => (float)(rng.NextDouble() + rng.NextDouble() - 1.0) * 0.012f;
                r.Read(10.0 + t, 0.5f + (x + n()) * Torso, 0.5f + (y + n()) * Torso);
                each?.Invoke(r, t);
            }
            return r;
        }

        static float Smooth(float a, float b, float t) { t = Math.Max(0f, Math.Min(1f, (t - a) / (b - a))); return t * t * (3f - 2f * t); }

        /// <summary>A real jump's shape: the dip, the push-off speeding up until the feet leave, the flight (a torso is half a metre), the landing's give.</summary>
        static float Jump(float t, float dip, float rise)
        {
            const float down = 0.22f;
            if (t < 0f) return 0f;
            if (t < down) return -dip * Smooth(0f, down, t);
            t -= down;
            float v = (float)Math.Sqrt(2.0 * 19.6 * rise), push = 2f * (dip + 0.02f) / v;
            if (t < push) return -dip + (dip + 0.02f) * t * t / (push * push);
            t -= push;
            if (t < 2f * v / 19.6f) return 0.02f + v * t - 9.8f * t * t;
            float since = t - 2f * v / 19.6f;
            return since < 0.3f ? -0.08f * (float)Math.Sin(since / 0.3f * Math.PI) : 0f;
        }

        static float LeavesAfter(float dip, float rise) => 0.22f + 2f * (dip + 0.02f) / (float)Math.Sqrt(2.0 * 19.6 * rise);

        [Test]
        public void AJump_IsReadAsItLeavesTheGround_Once()
        {
            foreach (var (dip, rise) in new[] { (0.10f, 0.18f), (0.15f, 0.30f), (0.24f, 0.45f) }) OneJump(dip, rise);
        }

        static void OneJump(float dip, float rise)
        {
            int found = 0, twice = 0, n = 60;
            float late = 0f;
            for (int seed = 0; seed < n; seed++)
            {
                float at = -1f;
                var r = Play(t => (0f, Jump(t - 1f, dip, rise)), 3f, 34f, seed, (q, t) => { if (q.Jumps == 1 && at < 0f) at = t; });
                if (r.Jumps >= 1) { found++; late += at - 1f - LeavesAfter(dip, rise); }
                if (r.Jumps > 1) twice++;
            }
            Console.WriteLine($"dip {dip} rise {rise}: {found}/{n} found, {late / Math.Max(1, found) * 1000f:0} ms after the feet leave, {twice} twice");
            Assert.GreaterOrEqual(found, n - 1);
            Assert.AreEqual(0, twice);
            Assert.Less(late / found, 0.05f, "no later than a picture and a half after the feet leave");
        }

        [Test]
        public void ADuck_IsADuck_AndComingUpIsNoJump()
        {
            int ducks = 0, jumps = 0, n = 60;
            for (int seed = 0; seed < n; seed++)
            {
                bool seen = false;
                var r = Play(t => (0f, -0.55f * Smooth(1f, 1.35f, t) * (1f - Smooth(2.2f, 2.6f, t))), 4f, 34f, seed, (q, t) => { if (q.Ducking && t < 1.35f) seen = true; });
                if (seen) ducks++;
                jumps += r.Jumps;
                Assert.IsFalse(r.Ducking, "up again");
            }
            Assert.GreaterOrEqual(ducks, n - 2, "read on the way down");
            Assert.LessOrEqual(jumps, 1);
        }

        [Test]
        public void AStep_ChangesTheLane_NothingElse()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                float at = -1f;
                // half a metre aside in a third of a second, the body bobbing with the step; later back
                var r = Play(t => (1.0f * Smooth(1f, 1.4f, t) - 1.0f * Smooth(2.4f, 2.8f, t), 0.05f * (float)Math.Sin(Math.Max(0f, Math.Min(1f, (t - 1f) / 0.4f)) * Math.PI)), 4f, 34f, seed, (q, t) => { if (q.Lane == 1 && at < 0f) at = t; });
                Assert.Greater(at, 0f, "the lane changed");
                Assert.Less(at, 1.27f, "before the step is done");
                Assert.AreEqual(0, r.Lane, "and back");
                Assert.AreEqual(0, r.Jumps);
            }
        }

        [Test]
        public void StandingRunningAndArmsUp_AreNoMoves()
        {
            int jumps = 0;
            for (int seed = 0; seed < 40; seed++)
            {
                jumps += Play(t => (0.02f * (float)Math.Sin(t * 1.7f), 0f), 6f, 34f, seed).Jumps;
                // running on the spot: five bobs in two seconds
                var r = Play(t => (0.05f * (float)Math.Sin(t * 8f), 0.045f * (float)Math.Sin(t * 16f)), 6f, 34f, seed);
                jumps += r.Jumps;
                Assert.AreEqual(0, r.Lane);
                Assert.IsFalse(r.Ducking);
                // both arms up lift the shoulders
                jumps += Play(t => (0f, 0.09f * Smooth(1f, 1.3f, t) - 0.09f * Smooth(2f, 2.3f, t)), 4f, 34f, seed).Jumps;
            }
            Assert.LessOrEqual(jumps, 1);
        }

        [Test]
        public void APictureOff_IsNoJump()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var rng = new Random(seed);
                float when = 1f + (float)rng.NextDouble();
                var r = Play(t => (0f, Math.Abs(t - when) < 0.5f / 34f ? 0.3f : 0f), 3f, 34f, seed);
                Assert.AreEqual(0, r.Jumps);
            }
        }
    }
}
