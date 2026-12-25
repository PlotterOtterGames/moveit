using System;
using NUnit.Framework;

namespace MoveIt.Games.Tests
{
    /// <summary>The frames' beat (PaceClock) on a simulated box: a game's two threads and its GPU, three buffers, a screen
    /// that collects one finished frame a refresh. What counts: how long a frame takes from its start to the screen, how many
    /// frames a second are shown, and how evenly.</summary>
    public class PaceClockTests
    {
        const double Ms = 1e6, Refresh = 1e9 / 60;

        struct Result
        {
            public double ToScreen, Fps, Uneven;   // ms; frames a second; the share of frames shown not as long as meant
            public int Moves;
        }

        /// <summary>main, render, gpu: ms of work a frame (each with noise, and now and then a slow frame).</summary>
        static Result Play(double main, double render, double gpu, bool paced, int refreshes = 1, double noise = 0.8, double slow = 0.02,
                           double collectAfter = 9.5, int seed = 1)
        {
            var g = new Random(seed);
            double Some(double ms) => Math.Max(0.5, ms + noise * (g.NextDouble() + g.NextDouble() + g.NextDouble() - 1.5) + (g.NextDouble() < slow ? 6 * g.NextDouble() : 0)) * Ms;
            var clock = new PaceClock();
            const int N = 1500;
            var begun = new double[N]; var ready = new double[N]; var taken = new double[N];
            double mainFree = 0, renderFree = 0, gpuFree = 0, lastTaken = -Refresh;
            int told = 0;
            for (int i = 0; i < N; i++)
            {
                double now = mainFree;
                if (i >= 1) now = Math.Max(now, begun[i - 1] + (paced ? 0 : refreshes > 1 ? refreshes * Refresh : 0));   // (Unity's own limit for 30 fps)
                // three buffers: this frame's is free when the one three before it left the screen (one refresh after the next was taken)
                double buffer = i >= 3 ? taken[i - 2] + Refresh * 0.4 : 0;
                if (paced)
                {
                    while (told < i && taken[told] + 2 * Refresh < now)   // Android tells a few frames later
                    {
                        clock.Shown((long)begun[told], (long)ready[told], (long)taken[told]);
                        told++;
                    }
                    now = Math.Max(now, clock.Next((long)now, refreshes));
                }
                begun[i] = now;
                double mainDone = now + Some(main);
                double r = Math.Max(Math.Max(mainDone - 2 * Ms, renderFree), buffer) + Some(render);
                renderFree = r;
                mainFree = Math.Max(mainDone, r - render * Ms);   // at most a frame ahead of the render thread
                gpuFree = Math.Max(gpuFree, r) + Some(gpu);
                ready[i] = gpuFree;
                double at = collectAfter * Ms, k = Math.Ceiling((Math.Max(ready[i], lastTaken + 1) - at) / Refresh);
                double t = k * Refresh + at;
                if (t <= lastTaken) t = lastTaken + Refresh;
                taken[i] = lastTaken = t;
            }
            double sum = 0; int n = 0, odd = 0;
            for (int i = 300; i < N; i++)
            {
                sum += taken[i] - collectAfter * Ms + Refresh - begun[i];
                n++;
                if (Math.Abs((taken[i] - taken[i - 1]) / Refresh - refreshes) > 0.5) odd++;
            }
            return new Result { ToScreen = sum / n / Ms, Fps = (N - 301) / ((taken[N - 1] - taken[300]) / 1e9), Uneven = (double)odd / n, Moves = clock.Moves };
        }

        [Test]
        public void AQuickGame_NoFrameLiesInFrontOfTheScreen_StillSixtyAndEven()
        {
            for (int seed = 1; seed <= 4; seed++)
            {
                var before = Play(8, 5, 6, paced: false, seed: seed);
                var after = Play(8, 5, 6, paced: true, seed: seed);
                Assert.Greater(before.ToScreen - after.ToScreen, 12, $"before {before.ToScreen:0.0} ms, after {after.ToScreen:0.0}");
                Assert.Greater(after.Fps, 58, "still sixty");
                Assert.Less(after.Uneven, 0.06, "and even");
            }
        }

        [Test]
        public void AGameThatCantKeepUp_IsLeftAlone()
        {
            var before = Play(13, 9.5, 12, paced: false, noise: 2);
            var after = Play(13, 9.5, 12, paced: true, noise: 2);
            Assert.Greater(after.Fps, before.Fps * 0.95, $"{before.Fps:0.0} -> {after.Fps:0.0} fps");
            Assert.Less(after.ToScreen, before.ToScreen + 1.5);
            var heavy = Play(20, 14, 16, paced: true, noise: 2);
            Assert.Greater(heavy.Fps, Play(20, 14, 16, paced: false, noise: 2).Fps * 0.95);
        }

        [Test]
        public void AThirtyGame_EachFrameTwoRefreshes_AndFresh()
        {
            var before = Play(12, 7, 10, paced: false, refreshes: 2);
            var after = Play(12, 7, 10, paced: true, refreshes: 2);
            Assert.Less(after.Uneven, 0.05);
            Assert.AreEqual(30, after.Fps, 0.7);
            Assert.Less(after.ToScreen, before.ToScreen + 0.5, $"{before.ToScreen:0.0} -> {after.ToScreen:0.0} ms");
        }

        [Test]
        public void ItSettles_AndOneSlowFrameDoesntThrowItOff()
        {
            var calm = Play(8, 5, 6, paced: true, slow: 0);
            Assert.LessOrEqual(calm.Moves, 6, "a calm game's beat is moved a few times at the start, then stays");
            Assert.Less(calm.Uneven, 0.01);
            var clock = new PaceClock();
            long t = clock.Next(1_000_000_000, 1);
            for (int i = 0; i < 20; i++) t = clock.Next(t + 5_000_000, 1);
            long late = clock.Next(t + 40_000_000, 1);
            Assert.AreEqual(t + 40_000_000, late, "a slow frame: the next starts at once");
            Assert.AreEqual(Refresh, clock.Next(late + 1_000_000, 1) - late, 2, "and the beat goes on from there");
        }

        [Test]
        public void AJumpOfTheClock_DoesntMakeItSleep()
        {
            var clock = new PaceClock();
            long t = clock.Next(5_000_000_000, 1);
            Assert.AreEqual(1_000_000_000, clock.Next(1_000_000_000, 1), "the clock went back");
            Assert.AreEqual(90_000_000_000, clock.Next(90_000_000_000, 1), "the app was away");
            Assert.Greater(t, 0);
        }
    }
}
