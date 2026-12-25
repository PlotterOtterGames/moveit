using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace MoveIt.Games.Runner.Tests
{
    /// <summary>Vrapo!'s course and rules (2026-12-23): every course can be run, the models are as high and wide as the rules need, the jump is quick
    /// and forgiving in time.</summary>
    public class RunnerTrackTests
    {
        static bool Solid(Spawn s) => s.Rule != Rule.Egg;

        /// <summary>The game's own steps (RunnerGame, RunnerPlayer.Move) without the engine, played by the pilot. Returns the touches.</summary>
        static (int touches, int eggs, int laidOut, string first) Run(int seed, float from, float seconds, float step = 1f / 60f, Func<float, (float, int)> room = null)
        {
            var track = new RunnerTrack(seed) { RoomForNeck = room };
            var things = new List<Spawn>();
            var fresh = new List<Spawn>();
            float distance = 0f, time = from, x = 0f, jump = -1f, slideUntil = -1f;
            int lane = 0, touches = 0, eggs = 0, laid = 0;
            string first = null;
            for (float t = 0f; t < seconds; t += step)
            {
                time += step;
                float speed = RunnerRules.SpeedAt(time);
                distance += speed * step;
                fresh.Clear();
                track.Fill(distance + RunnerTrack.Ahead, time, speed, fresh);
                laid += fresh.Count(s => s.Rule == Rule.Egg);
                things.AddRange(fresh);
                things.RemoveAll(s => s.At < distance - 9f);
                var (l, j, d) = RunnerPilot.Decide(things, distance, speed, lane);
                lane = l;
                float target = lane * RunnerRules.LaneWidth;
                float move = Math.Max(9f, Math.Abs(target - x) * 19f) * step;
                x = Math.Abs(target - x) <= move ? target : x + Math.Sign(target - x) * move;
                if (j && jump < 0f) { jump = 0f; slideUntil = -1f; }
                float feet = 0f;
                if (jump >= 0f) { jump += step; feet = RunnerRules.JumpAt(jump); if (jump >= RunnerRules.JumpTime) jump = -1f; }
                if (d && jump < 0f) slideUntil = t + RunnerRules.SlideLeast;
                bool sliding = jump < 0f && t < slideUntil;
                float top = feet + (sliding ? RunnerRules.SlideHeight : RunnerRules.StandHeight);
                for (int i = things.Count - 1; i >= 0; i--)
                {
                    if (RunnerRules.Picks(things[i], distance, x, feet, top)) { eggs++; things.RemoveAt(i); }
                    else if (RunnerRules.Touches(things[i], distance, x, feet, top))
                    {
                        touches++;
                        first ??= $"seed {seed}: {things[i].Piece} lane {things[i].Lane} at {things[i].At:0}, he at {distance:0.0} x {x:0.0} feet {feet:0.00} speed {speed:0.0}";
                        things.RemoveAt(i);
                    }
                }
            }
            return (touches, eggs, laid, first);
        }

        [Test]
        public void EveryCourse_CanBeRun_AtEverySpeed()
        {
            int eggs = 0, laid = 0;
            for (int seed = 1; seed <= 40; seed++)
                foreach (float from in new[] { 0f, 30f, 95f })
                {
                    var r = Run(seed, from, 45f);
                    Assert.AreEqual(0, r.touches, r.first);
                    eggs += r.eggs;
                    laid += r.laidOut;
                }
            Console.WriteLine($"eggs picked up on the way {eggs} of {laid}");
            Assert.Greater(eggs, laid / 3, "the eggs lie where one runs");
        }

        [Test]
        public void AlsoWhenTheLongNeck_WaitsForRoom_AndAtHalfThePictures()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                var r = Run(seed, 20f, 45f, 1f / 30f, z => (z + (seed * 7) % 11, seed % 2 == 0 ? 1 : -1));
                Assert.AreEqual(0, r.touches, r.first);
            }
        }

        [Test]
        public void TheFirstThreeRows_AreTheThreeMoves_EggsBefore()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var all = new List<Spawn>();
                new RunnerTrack(seed).Fill(130f, 0f, 9f, all);
                Assert.Less(all[0].At, RunnerTrack.FirstRow - 15f, "eggs first");
                Assert.AreEqual(Rule.Egg, all[0].Rule);
                var rules = all.Where(Solid).OrderBy(s => s.At).Select(s => s.Rule).Take(3).ToArray();
                CollectionAssert.AreEqual(new[] { Rule.Jump, Rule.Duck, Rule.Dodge }, rules);
                Assert.AreEqual(0, all.Where(Solid).OrderBy(s => s.At).ElementAt(2).Lane, "the first to go round stands in his way");
            }
        }

        [Test]
        public void TheRows_LeaveRoomToAct()
        {
            for (int seed = 1; seed <= 30; seed++)
                foreach (float speed in new[] { 9f, 14f, 20f })
                {
                    var all = new List<Spawn>();
                    new RunnerTrack(seed).Fill(1500f, 60f, speed, all);
                    var rows = all.Where(Solid).Select(s => s.At).Distinct().OrderBy(z => z).ToArray();
                    for (int i = 1; i < rows.Length; i++)
                        Assert.Greater((rows[i] - rows[i - 1]) / speed, 0.6f, $"seed {seed} speed {speed} at {rows[i]:0}");
                    // every row leaves a way: not three to go round
                    foreach (var row in all.Where(s => s.Rule == Rule.Dodge).GroupBy(s => s.At)) Assert.LessOrEqual(row.Count(), 2);
                }
        }

        [Test]
        public void TheModels_FitTheRules()
        {
            foreach (var p in new[] { Piece.Log, Piece.Trunk }) Assert.Less(RunnerRules.SizeOf(p).Top, 0.75f, $"{p} can be jumped over");
            foreach (var p in new[] { Piece.Dolmen, Piece.LongNeck })
            {
                Assert.Greater(RunnerRules.SizeOf(p).Under, RunnerRules.SlideHeight, $"{p} can be ducked under");
                Assert.Greater(RunnerRules.SizeOf(p).Top, RunnerRules.JumpHeight, $"{p} can't be jumped over");
                Assert.Less(RunnerRules.SizeOf(p).Under + RunnerRules.ForgiveUnder, RunnerRules.StandHeight - 0.3f, $"{p} hits him who stands");
            }
            foreach (var p in new[] { Piece.Boulder, Piece.Horned })
            {
                Assert.Greater(RunnerRules.SizeOf(p).Top - RunnerRules.ForgiveTop, RunnerRules.JumpHeight, $"{p} can't be jumped over");
                Assert.Less(RunnerRules.SizeOf(p).Half + RunnerRules.HalfWidth - RunnerRules.ForgiveSide, RunnerRules.LaneWidth, $"{p} leaves the next lane free");
            }
        }

        [Test]
        public void TheJump_IsUpAtOnce_AndDownSoon()
        {
            Assert.Greater(RunnerRules.JumpAt(1f / 60f), 0.15f, "the first picture is off the ground");
            Assert.Greater(RunnerRules.JumpAt(0.05f), RunnerSizes.Trunk.Top - RunnerRules.ForgiveTop, "over a tree in three pictures");
            Assert.Less(RunnerRules.JumpTime, 0.65f);
            float over = 0f;
            for (float t = 0f; t < RunnerRules.JumpTime; t += 0.001f)
                if (RunnerRules.JumpAt(t) > RunnerSizes.Trunk.Top - RunnerRules.ForgiveTop) over += 0.001f;
            Assert.Greater(over, 0.5f, "long enough over things that the moment needn't be exact");
            Assert.AreEqual(0f, RunnerRules.JumpAt(RunnerRules.JumpTime));
        }

        [Test]
        public void HowEarlyOrLate_AJumpMayCome()
        {
            // jumps of a player who isn't exact, over the fallen tree: from how long before to how long before it still clears it
            foreach (float speed in new[] { 9f, 14f, 20f })
            {
                var tree = new Spawn { Piece = Piece.Trunk, At = 50f };
                float first = -1f, last = -1f;
                for (float lead = 0f; lead < 0.8f; lead += 0.005f)
                {
                    bool hit = false;
                    for (float d = 50f - lead * speed, t = 0f; d < 55f; d += speed * 0.004f, t += 0.004f)
                    {
                        float feet = RunnerRules.JumpAt(t);
                        hit |= RunnerRules.Touches(tree, d, 0f, feet, feet + RunnerRules.StandHeight);
                    }
                    if (hit) continue;
                    if (first < 0f) first = lead;
                    last = lead;
                }
                Console.WriteLine($"{speed} m/s: a jump clears the tree from {last * 1000f:0} to {first * 1000f:0} ms before it: {(last - first) * 1000f:0} ms");
                Assert.Greater(last - first, 0.35f);
            }
        }
    }
}
