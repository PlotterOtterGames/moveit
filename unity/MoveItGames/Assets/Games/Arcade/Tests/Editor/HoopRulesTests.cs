using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Arcade.Tests
{
    /// <summary>Koshi! (arcade basketball, 2026-11-22): the shot from the camera, the hoop's stages, the streak on fire,
    /// and simulated shooters with the camera's lag (ArcadeSim).</summary>
    public class HoopRulesTests
    {
        /// <summary>A shooter: the hands down at the chest, then a quick set shot up over the head when the ball is
        /// there, aimed at where the hoop will be (perfect), where it is (good) or straight up with a child's wobble
        /// (child); a child waits longer between shots.</summary>
        static Action<float, int, SimBody> Shooter(HoopRules rules, Profile prof, int seed, int aimMode)
        {
            var rng = new System.Random(seed);
            bool rising = false;
            float aimX = 0f, readySince = -1f;
            const float Chest = 0.5f, Top = 1.75f;
            return (t, p, body) =>
            {
                var b = rules.Boards[p];
                float step = prof.HandSpeed * Sim.Dt;
                bool ready = rules.Time >= b.ReadyAt;
                if (!rising)
                {
                    body.LeftHand = SimBody.Toward(body.LeftHand, new Vector2(-0.18f + aimX, Chest), step);
                    body.RightHand = SimBody.Toward(body.RightHand, new Vector2(0.18f + aimX, Chest), step);
                    if (!ready)
                    {
                        readySince = -1f;
                        return;
                    }
                    if (readySince < 0f) readySince = t + (rng.NextDouble() < prof.Skip ? 0.6f : 0f);
                    if (t - readySince < prof.Reaction || Mathf.Abs(body.RightHand.y - Chest) > 0.05f) return;
                    // where to aim: the hoop when the ball gets there, now, or straight
                    float rise = (Top - Chest) / prof.HandSpeed * 0.6f + prof.Lag;
                    float aim = aimMode == 0 ? rules.HoopX(rules.Time + rise + HoopRules.Flight)
                        : aimMode == 1 ? rules.HoopX(rules.Time)
                        : (float)(rng.NextDouble() - 0.5) * 0.4f;
                    aimX = aim * ShotDetector.AimSpan;
                    rising = true;
                }
                body.LeftHand = SimBody.Toward(body.LeftHand, new Vector2(-0.18f + aimX, Top), step);
                body.RightHand = SimBody.Toward(body.RightHand, new Vector2(0.18f + aimX, Top), step);
                if (body.RightHand.y >= Top - 0.01f) rising = false;
            };
        }

        static HoopRules Play(Profile prof, int aimMode, int seed = 13)
        {
            var rules = new HoopRules(1, 60f, seed);
            Sim.Run(rules, new[] { prof }, Shooter(rules, prof, seed + 1, aimMode), seed);
            var b = rules.Boards[0];
            Console.WriteLine($"hoops {prof.Name} (aim {aimMode}): {rules.Score[0]} points, {b.Baskets} of {b.Shots} ({b.Swishes} swishes), " +
                              $"best streak {b.BestStreak}");
            return rules;
        }

        [Test]
        public void Balance_PerfectToIdle()
        {
            int perfect = Play(Profile.Perfect, 0).Score[0], good = Play(Profile.Good, 1).Score[0];
            int child = Play(Profile.Child, 2).Score[0], idle = Play(Profile.Idle, 2).Score[0];
            Assert.Greater(perfect, good, "aiming ahead of the hoop beats aiming at it");
            Assert.Greater(good, child, "a good player beats a child");
            Assert.Greater(child, idle, "a child beats standing still");
            Assert.AreEqual(0, idle, "standing still shoots nothing");
            Assert.AreEqual(3, ArcadeProgress.Stars(Machine.Hoops, perfect), "a perfect player gets three stars");
            Assert.GreaterOrEqual(ArcadeProgress.Stars(Machine.Hoops, child), 1, "a child gets a star or more");
        }

        /// <summary>A body whose hands go through <paramref name="ys"/> (both hands at x ± 0.18 + <paramref name="x"/>).</summary>
        static int Shots(ShotDetector d, IEnumerable<float> ys, float x = 0f, bool oneHand = false)
        {
            int shots = 0;
            var body = StageBody.Standing();
            foreach (float y in ys)
            {
                body[Part.RightHand] = new Vector2(0.18f + x + (oneHand ? 0.25f : 0f), y);
                if (!oneHand) body[Part.LeftHand] = new Vector2(-0.18f + x, y);
                if (d.Update(body, Sim.Dt)) shots++;
            }
            return shots;
        }

        static IEnumerable<float> Raise(float from, float to, float speed)
        {
            for (float y = from; y < to; y += speed * Sim.Dt) yield return y;
            for (int i = 0; i < 4; i++) yield return to;
        }

        [Test]
        public void AQuickRaise_IsAShot_ASlowOne_HandsUp_AndAGlitch_AreNot()
        {
            Assert.AreEqual(0, Shots(new ShotDetector(), Raise(0.4f, 1.6f, 0.9f)), "raising the arms slowly is no shot");
            var d = new ShotDetector();
            Assert.AreEqual(1, Shots(d, Raise(0.4f, 1.7f, 4f)), "a quick set shot is a shot");
            Assert.AreEqual(0, Shots(d, new[] { 1.7f, 1.65f, 1.75f, 1.7f, 1.72f }), "the hands staying up shoot nothing more");
            Assert.AreEqual(1, Shots(d, Raise(0.4f, 1.7f, 4f)), "down at the chest and up again: the next shot");
            var g = new ShotDetector();
            Assert.AreEqual(0, Shots(g, new[] { 0.5f, 0.5f, 0.5f, 1.8f, 0.5f, 0.5f, 0.5f, 1.9f, 0.5f, 0.5f }), "a one-frame glitch is no shot");
        }

        [Test]
        public void TheAim_IsWhereTheHandsWentUp()
        {
            var straight = new ShotDetector();
            Shots(straight, Raise(0.4f, 1.7f, 4f));
            Assert.AreEqual(0f, straight.Aim, 0.12f, "both hands straight up: straight at the hoop");
            var one = new ShotDetector();
            Shots(one, Raise(0.4f, 1.7f, 4f), oneHand: true);
            Assert.AreEqual(0f, one.Aim, 0.2f, "one hand straight up over its shoulder: straight too");
            var right = new ShotDetector();
            Shots(right, Raise(0.4f, 1.7f, 4f), x: 0.75f);
            Assert.Greater(right.Aim, 0.85f, "the hands up to the right: all the way right");
        }

        [Test]
        public void TheHoop_StandsStill_ThenSlides_WithoutAJump()
        {
            var rules = new HoopRules(1, 60f, 3);
            Assert.AreEqual(0f, rules.HoopX(5f));
            Assert.AreEqual(0f, rules.HoopX(HoopRules.MovingFrom * 60f - 0.1f));
            float most = 0f, previous = rules.HoopX(0f), jump = 0f;
            for (float t = 0f; t < 60f; t += Sim.Dt)
            {
                float x = rules.HoopX(t);
                most = Mathf.Max(most, Mathf.Abs(x));
                jump = Mathf.Max(jump, Mathf.Abs(x - previous));
                previous = x;
            }
            Assert.Greater(most, 0.5f, "later the hoop slides well to the sides");
            Assert.Less(jump, 0.07f, "and never jumps (its quickest slide is ~0.054 a frame)");
        }

        [Test]
        public void ThreeInARow_CatchFire_DoublePoints_AMissPutsItOut()
        {
            var rules = new HoopRules(1, 60f, 5);
            var body = StageBody.Standing();
            var events = new List<ArcadeEvent>();
            void Shoot(float aim)
            {
                while (rules.Time < rules.Boards[0].ReadyAt) Step();
                rules.Shoot(0, aim);
                float until = rules.Time + HoopRules.Flight + 0.05f;
                while (rules.Time < until) Step();
            }
            void Step()
            {
                rules.Events.Clear();
                rules.Step(Sim.Dt, new[] { body });
                events.AddRange(rules.Events);
            }
            for (int i = 0; i < 3; i++) Shoot(0f);
            Assert.IsTrue(events.Exists(e => e.Kind == EventKind.Fire), "three baskets in a row: on fire");
            events.Clear();
            Shoot(0f);
            var basket = events.Find(e => e.Kind == EventKind.Basket);
            Assert.AreEqual((HoopRules.BasketPoints + HoopRules.SwishBonus) * 2, basket.Points, "a swish on fire: double");
            events.Clear();
            Shoot(1f);
            Assert.IsTrue(events.Exists(e => e.Kind == EventKind.Miss), "far off the hoop: a miss");
            Assert.IsTrue(events.Exists(e => e.Kind == EventKind.FireOut), "and the fire goes out");
        }

        [Test]
        public void TheView_KnowsHowABallWillLand()
        {
            var rules = new HoopRules(1, 60f, 9);
            var body = StageBody.Standing();
            var predicted = new Dictionary<int, HoopRules.Outcome>();
            var rng = new System.Random(2);
            while (!rules.Finished)
            {
                if (rules.Time >= rules.Boards[0].ReadyAt) rules.Shoot(0, (float)(rng.NextDouble() * 2 - 1));
                foreach (var ball in rules.Boards[0].Balls)
                    if (!ball.Done && !predicted.ContainsKey(ball.Id)) predicted[ball.Id] = rules.Predict(ball);
                rules.Step(Sim.Dt, new[] { body });
                foreach (var ball in rules.Boards[0].Balls)
                    if (ball.Done && predicted.TryGetValue(ball.Id, out var o)) Assert.AreEqual(o, ball.Result, "it lands as predicted");
            }
            Assert.Greater(predicted.Count, 40);
        }
    }
}
