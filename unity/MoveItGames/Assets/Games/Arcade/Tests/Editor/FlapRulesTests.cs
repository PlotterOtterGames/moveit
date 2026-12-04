using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Arcade.Tests
{
    /// <summary>Zogu!: the flap detector on simulated arms (both, one, slow, glitches, 30 and 15 samples a second); birds
    /// flown by simulated pilots past the obstacles (poles, hot-air balloons, gates); bumps; two players' own stars and
    /// their birds bumping into each other.</summary>
    public class FlapRulesTests
    {
        /// <summary>Both arms flapping: from out to the side (~100 degrees) down to the hips (~20) in
        /// <paramref name="down"/> s and back up in <paramref name="up"/> s.</summary>
        static float FlapAngle(float t, float down, float up, float high = 100f, float low = 20f)
        {
            float period = down + up, u = t % period;
            if (u < down) return Mathf.Lerp(high, low, Mathf.SmoothStep(0f, 1f, u / down));
            return Mathf.Lerp(low, high, Mathf.SmoothStep(0f, 1f, (u - down) / up));
        }

        static int Count(System.Func<float, (float left, float right)> arms, float seconds, float rate = 30f, float glitchesPerSecond = 0f)
        {
            var d = new FlapDetector();
            var rng = new System.Random(4);
            var body = new SimBody { UseAngles = true };
            int glitchFrames = 0;
            int flaps = 0;
            float dt = 1f / rate;
            for (float t = 0f; t < seconds; t += dt)
            {
                var (l, r) = arms(t);
                body.LU = l;
                body.LF = l;
                body.RU = r;
                body.RF = r;
                var stage = body.ToStage(rng, 0.01f);
                if (glitchFrames == 0 && rng.NextDouble() < glitchesPerSecond * dt) glitchFrames = 1 + rng.Next(2);
                if (glitchFrames > 0)
                {
                    glitchFrames--;
                    var hand = rng.NextDouble() < 0.5 ? Part.LeftHand : Part.RightHand;
                    stage[hand] += new Vector2((float)(rng.NextDouble() - 0.5) * 1.6f, (float)(rng.NextDouble() - 0.5) * 1.6f);
                }
                if (d.Update(stage, dt)) flaps++;
            }
            return flaps;
        }

        [Test]
        public void BothArmsFlapping_AreFlaps_AtThirtyAndFifteenSamplesASecond()
        {
            // 1.5 flaps a second for 10 s
            int at30 = Count(t => (FlapAngle(t, 0.22f, 0.45f), FlapAngle(t, 0.22f, 0.45f)), 10f);
            int at15 = Count(t => (FlapAngle(t, 0.22f, 0.45f), FlapAngle(t, 0.22f, 0.45f)), 10f, 15f);
            System.Console.WriteLine($"flaps: {at30} at 30 Hz, {at15} at 15 Hz (15 expected)");
            Assert.That(at30, Is.InRange(13, 16));
            Assert.That(at15, Is.InRange(12, 16));
            // small quick flaps (a child's: 40 degrees in 0.18 s) count too
            int small = Count(t => (FlapAngle(t, 0.18f, 0.35f, 70f, 30f), FlapAngle(t, 0.18f, 0.35f, 70f, 30f)), 10f);
            System.Console.WriteLine($"small flaps: {small} (19 expected)");
            Assert.GreaterOrEqual(small, 15);
            // gentle ones: 50 degrees in 0.35 s, 1.25 a second, counted by the box's 15 poses a second
            int gentle = Count(t => (FlapAngle(t, 0.35f, 0.45f, 80f, 30f), FlapAngle(t, 0.35f, 0.45f, 80f, 30f)), 10f, 15f);
            System.Console.WriteLine($"gentle flaps: {gentle} (12-13 expected)");
            Assert.GreaterOrEqual(gentle, 10);
        }

        [Test]
        public void OneArm_SlowArms_StillArms_AndGlitches_AreNotFlaps()
        {
            Assert.AreEqual(0, Count(t => (FlapAngle(t, 0.22f, 0.45f), 15f), 10f), "one arm flapping isn't a flap");
            Assert.AreEqual(0, Count(t => (FlapAngle(t, 1.2f, 1.2f), FlapAngle(t, 1.2f, 1.2f)), 10f), "arms lowered slowly aren't flaps");
            Assert.AreEqual(0, Count(t => (15f, 15f), 20f, 30f, 2f), "still arms with the pose model's glitches (2 a second) aren't flaps");
            Assert.AreEqual(0, Count(t => (90f, 90f), 20f, 30f, 2f), "arms held out with glitches aren't flaps");
        }

        /// <summary>
        /// Simulated pilots: each frame a height to make for, the nearest obstacle ahead first (over a pole, under a
        /// hot-air balloon, a gate's gap), else the next star of theirs; a flap whenever the bird is below it. The camera's
        /// lag and the profile's reaction make them late; a child flaps late and low.
        /// </summary>
        static FlapRules Fly(Profile[] profs, int seed = 3, int players = 1, System.Action<FlapRules> report = null)
        {
            var rules = new FlapRules(players, 60f, seed);
            var flapStart = new[] { -9f, -9f };
            var skip = new bool[2];
            var rng = new System.Random(seed * 7 + 1);
            Sim.Run(rules, profs, (t, p, body) =>
            {
                body.UseAngles = true;
                var prof = profs[Mathf.Min(p, profs.Length - 1)];
                var bird = rules.Birds[p];
                float goal = Goal(rules, p, 0.5f, out float ceiling);
                float since = t - flapStart[p];
                // a big flap lifts the bird ~0.3: a careful pilot doesn't flap into what's above it, a child now and then does
                // where the bird will be by the time a flap begun now reaches it (the camera's lag, the flap's way down): a
                // child doesn't think ahead
                float ahead = prof == Profile.Child ? 0f : prof.Lag + 0.15f;
                float y = bird.Y + bird.Vy * ahead - 0.5f * FlapRules.Gravity * ahead * ahead * (bird.Vy > 0f ? 1f : 0.4f);
                bool room = y + (prof == Profile.Child ? 0.12f : 0.3f) < ceiling;
                if (prof != Profile.Idle && since > 0.3f + prof.Reaction * 0.5f && y < goal - 0.04f + (prof == Profile.Child ? -0.06f : 0f) && room)
                {
                    flapStart[p] = t;
                    // a child's flaps are smaller, and now and then the arms don't come down together (no flap)
                    skip[p] = rng.NextDouble() < prof.Skip;
                }
                bool child = prof == Profile.Child;
                float a = since < 0.55f && !skip[p] ? (child ? FlapAngle(since, 0.2f, 0.35f, 80f, 30f) : FlapAngle(since, 0.2f, 0.35f)) : child ? 80f : 100f;
                if (prof == Profile.Idle) a = 15f;
                body.LU = body.LF = body.RU = body.RF = a;
            }, seed);
            for (int p = 0; p < players; p++)
            {
                var b = rules.Birds[p];
                System.Console.WriteLine($"flap {profs[Mathf.Min(p, profs.Length - 1)].Name} (player {p + 1} of {players}): {rules.Score[p]} points, {b.Stars} stars " +
                                         $"(best chain {b.BestChain}), {b.Balloons} balloons, {b.Rings} rings, {b.Bumps} bumps, {b.Nudges} nudges, {b.Flaps} flaps");
            }
            report?.Invoke(rules);
            return rules;
        }

        static FlapRules Fly(Profile prof, int seed = 3) => Fly(new[] { prof }, seed);

        /// <summary>The height a pilot makes for: past the nearest obstacle (a gate's gap, over a pole, under a balloon),
        /// else the nearest star it may take.</summary>
        static float Goal(FlapRules rules, int p, float rest) => Goal(rules, p, rest, out _);

        static float Goal(FlapRules rules, int p, float rest, out float ceiling)
        {
            float at = rules.BirdAt(p);
            ceiling = FlapRules.Ceiling + 1f;
            // the lowest balloon over the bird's way soon (its basket's bottom, less the bird's size)
            foreach (var th in rules.Things)
            {
                float d = th.X - at;
                if (th.Kind == FlapRules.ThingKind.HotAir && d > -(FlapRules.EnvelopeRx + FlapRules.HitRadius) && d < 0.6f)
                    ceiling = Mathf.Min(ceiling, th.Bottom - FlapRules.HitRadius);
            }
            FlapRules.Thing pole = null, air = null, star = null;
            foreach (var th in rules.Things)
            {
                float ahead = th.X - at;
                // an obstacle counts until the bird is clear of it (a balloon's envelope is wide)
                float behind = th.Kind == FlapRules.ThingKind.HotAir ? FlapRules.EnvelopeRx + FlapRules.HitRadius + 0.03f
                    : th.Kind == FlapRules.ThingKind.Pole ? FlapRules.PoleHalf + FlapRules.HitRadius + 0.03f : 0f;
                if (th.Done || ahead < -behind || ahead > (th.Obstacle ? 1.0f : 0.7f)) continue;
                if (th.Kind == FlapRules.ThingKind.Pole && (pole == null || th.X < pole.X)) pole = th;
                else if (th.Kind == FlapRules.ThingKind.HotAir && (air == null || th.X < air.X)) air = th;
                else if (th.Kind == FlapRules.ThingKind.Star && ahead > 0.05f && (th.Owner < 0 || th.Owner == p) && (star == null || th.X < star.X)) star = th;
            }
            if (pole != null && air != null && Mathf.Abs(pole.X - air.X) < 0.05f) return (pole.Top + air.Bottom) / 2f;
            if (pole != null && (air == null || pole.X < air.X)) return pole.Top + 0.15f;
            if (air != null) return air.Bottom - 0.13f;
            return star != null ? star.Y : rest;
        }

        /// <summary>A profile's average over three minutes (different skies): points, bumps.</summary>
        static (float points, float bumps, float stars) Average(Profile prof)
        {
            float points = 0f, bumps = 0f, stars = 0f;
            foreach (int seed in new[] { 3, 11, 23 })
            {
                var r = Fly(prof, seed);
                points += r.Score[0] / 3f;
                bumps += r.Birds[0].Bumps / 3f;
                stars += ArcadeProgress.Stars(Machine.Flap, r.Score[0]) / 3f;
            }
            System.Console.WriteLine($"flap {prof.Name} on average: {points:0} points, {bumps:0.0} bumps, {stars:0.0} stars");
            return (points, bumps, stars);
        }

        [Test]
        public void Balance_FlappingKeepsTheBirdUp_StandingStillDoesnt()
        {
            var perfect = Average(Profile.Perfect);
            var good = Average(Profile.Good);
            var child = Average(Profile.Child);
            var idle = Fly(Profile.Idle);
            Assert.GreaterOrEqual(perfect.stars, 2.6f, "a perfect pilot gets three stars");
            Assert.Greater(perfect.points, child.points, "a perfect pilot beats a child");
            Assert.GreaterOrEqual(good.points, child.points * 0.95f);
            Assert.GreaterOrEqual(child.stars, 1f, "a child gets a star at least");
            Assert.LessOrEqual(child.stars, 2.4f, "and three only now and then");
            Assert.Less(perfect.bumps, child.bumps, "a child bumps into more");
            Assert.LessOrEqual(perfect.bumps, 4f, "a perfect pilot gets past most obstacles");
            Assert.AreEqual(0, idle.Birds[0].Flaps, "standing still never flaps");
            Assert.Greater(idle.Birds[0].Bumps, 3, "and a bird on the ground bumps into the poles");
            Assert.AreEqual(0, ArcadeProgress.Stars(Machine.Flap, idle.Score[0]));
        }

        [Test]
        public void ObstaclesCome_FromTheFourthSecond_EveryOneWithAWayPast()
        {
            int poles = 0, balloons = 0, gates = 0;
            var rules = new FlapRules(1, 60f, 9);
            var bodies = new StageBody[1];
            float firstObstacle = -1f;
            var seen = new System.Collections.Generic.HashSet<int>();
            while (!rules.Finished)
            {
                // a pilot with no lag: always exactly at the height it wants (the rules' own geometry: passable?)
                rules.Birds[0].Y = Mathf.Clamp(Goal(rules, 0, 0.5f), FlapRules.Ground, FlapRules.Ceiling);
                rules.Birds[0].Vy = 0f;
                rules.Step(Sim.Dt, bodies);
                foreach (var th in rules.Things)
                    if (th.Obstacle && seen.Add(th.Id))
                    {
                        if (firstObstacle < 0f) firstObstacle = rules.Time;
                        if (th.Kind == FlapRules.ThingKind.Pole) poles++;
                        else balloons++;
                        foreach (var other in rules.Things)
                            if (other != th && other.Obstacle && other.Kind != th.Kind && Mathf.Abs(other.X - th.X) < 0.01f && th.Kind == FlapRules.ThingKind.Pole) gates++;
                    }
            }
            System.Console.WriteLine($"obstacles: {poles} poles, {balloons} hot-air balloons, {gates} gates; the first at {firstObstacle:0.0} s; " +
                                     $"a pilot always at its goal bumped {rules.Birds[0].Bumps} times, {rules.Birds[0].Stars} stars");
            Assert.GreaterOrEqual(firstObstacle, FlapRules.ObstaclesFrom - 2f, "nothing in the way at the start");
            Assert.GreaterOrEqual(poles, 4);
            Assert.GreaterOrEqual(balloons, 4);
            Assert.GreaterOrEqual(gates, 1);
            Assert.AreEqual(0, rules.Birds[0].Bumps, "every obstacle has a way past at the height its stars show");
        }

        [Test]
        public void APole_KnocksABirdBack_ItCostsPointsAndTheChain()
        {
            var rules = new FlapRules(1, 60f, 1);
            var bodies = new StageBody[1];
            rules.Step(Sim.Dt, bodies);
            rules.Things.Clear();
            var pole = new FlapRules.Thing { Id = 999, Kind = FlapRules.ThingKind.Pole, X = rules.BirdAt(0) + 0.06f, Y = 0.45f, Top = 0.45f };
            rules.Things.Add(pole);
            rules.Birds[0].Y = 0.3f;
            rules.Birds[0].Chain = 7;
            rules.Score[0] = 50;
            for (int i = 0; i < 10; i++)
            {
                rules.Birds[0].Vy = 0f;
                rules.Events.Clear();
                rules.Step(Sim.Dt, bodies);
            }
            var bird = rules.Birds[0];
            Assert.AreEqual(1, bird.Bumps, "flying into the pole is a bump (once)");
            Assert.AreEqual(0, bird.Chain, "the chain is broken");
            Assert.AreEqual(50 + FlapRules.BumpPoints, rules.Score[0], "a few points lost");
            Assert.Less(bird.Push, 0f, "knocked back");
            Assert.Greater(bird.Stunned, 0f, "tumbling");
            // over it: no bump
            var over = new FlapRules(1, 60f, 1);
            over.Step(Sim.Dt, bodies);
            over.Things.Clear();
            over.Things.Add(new FlapRules.Thing { Id = 998, Kind = FlapRules.ThingKind.Pole, X = over.BirdAt(0) + 0.06f, Y = 0.45f, Top = 0.45f });
            for (int i = 0; i < 20; i++)
            {
                over.Birds[0].Y = 0.45f + 0.12f;
                over.Birds[0].Vy = 0f;
                over.Step(Sim.Dt, bodies);
            }
            Assert.AreEqual(0, over.Birds[0].Bumps, "a bird over its top flies past");
        }

        [Test]
        public void AHotAirBalloon_IsBumpedByItsEnvelopeAndBasket_NotUnderIt()
        {
            var air = new FlapRules.Thing { Kind = FlapRules.ThingKind.HotAir, X = 1f, Y = 0.7f, Top = 0.7f };
            Assert.IsTrue(FlapRules.Hits(air, 1f, 0.7f), "the envelope's middle");
            Assert.IsTrue(FlapRules.Hits(air, 1.12f, 0.72f), "its side");
            Assert.IsTrue(FlapRules.Hits(air, 1f, air.Bottom + 0.01f), "the basket");
            Assert.IsFalse(FlapRules.Hits(air, 1f, air.Bottom - 0.07f), "just under the basket");
            Assert.IsFalse(FlapRules.Hits(air, 1.1f, air.Bottom + 0.02f), "beside the basket, under the envelope");
            var pole = new FlapRules.Thing { Kind = FlapRules.ThingKind.Pole, X = 1f, Top = 0.4f };
            Assert.IsTrue(FlapRules.Hits(pole, 1f, 0.42f), "the pole's top");
            Assert.IsTrue(FlapRules.Hits(pole, 1.06f, 0.2f), "its side");
            Assert.IsFalse(FlapRules.Hits(pole, 1f, 0.5f), "over it");
            Assert.IsFalse(FlapRules.Hits(pole, 1.1f, 0.2f), "beside it");
        }

        [Test]
        public void TwoPlayers_EachTakesTheirOwnStars_GoldForWhoeverIsFirst()
        {
            var rules = new FlapRules(2, 60f, 2);
            var bodies = new StageBody[2];
            rules.Step(Sim.Dt, bodies);
            rules.Things.Clear();
            float x0 = rules.BirdAt(0);
            var hers = new FlapRules.Thing { Id = 1, Kind = FlapRules.ThingKind.Star, X = x0, Y = 0.5f, Owner = 1 };
            var gold = new FlapRules.Thing { Id = 2, Kind = FlapRules.ThingKind.Star, X = x0 + 0.3f, Y = 0.5f, Owner = -1 };
            rules.Things.Add(hers);
            rules.Things.Add(gold);
            rules.Birds[0].Y = 0.5f;
            rules.Birds[1].Y = 0.2f;
            rules.Birds[0].Vy = rules.Birds[1].Vy = 0f;
            rules.Step(Sim.Dt, bodies);
            Assert.IsFalse(hers.Done, "player 1 flies through player 2's star");
            for (int i = 0; i < 60 && !gold.Done; i++)
            {
                rules.Birds[0].Y = 0.5f;
                rules.Birds[1].Y = 0.2f;
                rules.Birds[0].Vy = rules.Birds[1].Vy = 0f;
                rules.Step(Sim.Dt, bodies);
            }
            Assert.IsTrue(gold.Done, "the gold star is taken");
            Assert.AreEqual(0, gold.TakenBy, "by whoever got there");
            Assert.AreEqual(FlapRules.GoldPoints, rules.Score[0], "worth a little more than one's own");
            // and the stars of a free pattern belong to one bird or the other, at heights far apart
            var two = Fly(new[] { Profile.Good, Profile.Good }, 4, 2, r =>
            {
                Assert.Greater(r.Birds[0].Stars, 10);
                Assert.Greater(r.Birds[1].Stars, 10);
            });
            Assert.Greater(two.Score[0] + two.Score[1], 0);
        }

        [Test]
        public void TwoBirds_BumpIntoEachOther_TheUpperUp_TheLowerDown()
        {
            var rules = new FlapRules(2, 60f, 2);
            var bodies = new StageBody[2];
            rules.Step(Sim.Dt, bodies);
            rules.Things.Clear();
            rules.Birds[0].Y = 0.52f;
            rules.Birds[1].Y = 0.48f;
            rules.Birds[0].Vy = rules.Birds[1].Vy = 0f;
            rules.Events.Clear();
            rules.Step(Sim.Dt, bodies);
            Assert.AreEqual(1, rules.Birds[0].Nudges);
            Assert.Greater(rules.Birds[0].Vy, 0f, "the upper bird goes up");
            Assert.Less(rules.Birds[1].Vy, 0f, "the lower one down");
            Assert.AreEqual(0, rules.Birds[0].Bumps + rules.Birds[1].Bumps, "no harm done");
            Assert.IsTrue(rules.Events.Exists(e => e.Kind == EventKind.Touch));
        }

        [Test]
        public void TwoPlayers_TheirBirds_ShareTheSky_ObstaclesMoreOften()
        {
            int Obstacles(int players)
            {
                var r = new FlapRules(players, 60f, 6);
                var seen = new System.Collections.Generic.HashSet<int>();
                var bodies = new StageBody[players];
                while (!r.Finished)
                {
                    for (int p = 0; p < players; p++)
                    {
                        r.Birds[p].Y = 0.5f;
                        r.Birds[p].Vy = 0f;
                    }
                    r.Step(Sim.Dt, bodies);
                    foreach (var th in r.Things)
                        if (th.Obstacle) seen.Add(th.Id);
                }
                return seen.Count;
            }
            int one = Obstacles(1), two = Obstacles(2);
            System.Console.WriteLine($"obstacles in a minute: {one} for one player, {two} for two");
            Assert.Greater(two, one, "two players meet more obstacles");
        }

        [Test]
        public void ABirdThatDoesntFlap_SitsOnTheGround_AFlapLiftsIt()
        {
            var rules = new FlapRules(1, 60f, 1);
            for (int i = 0; i < 90; i++) rules.Step(Sim.Dt, new StageBody[1]);
            Assert.AreEqual(FlapRules.Ground, rules.Birds[0].Y, 1e-4f, "it glides down to the ground");
            rules.Flap(0);
            for (int i = 0; i < 10; i++) rules.Step(Sim.Dt, new StageBody[1]);
            Assert.Greater(rules.Birds[0].Y, FlapRules.Ground + 0.1f, "a flap lifts it");
        }
    }
}
