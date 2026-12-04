using System;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Arcade.Tests
{
    /// <summary>Muri!: the pose check on exact and noisy bodies, simulated players making the shapes (late, sloppy,
    /// still), and the walls' pace.</summary>
    public class WallRulesTests
    {
        static StageBody Posed(WallPose pose, float error = 0f, System.Random rng = null)
        {
            var b = new SimBody { UseAngles = true };
            float E() => rng == null ? 0f : (float)(rng.NextDouble() * 2 - 1) * error;
            b.LU = pose.LeftUpper + E();
            b.LF = pose.LeftFore + E();
            b.RU = pose.RightUpper + E();
            b.RF = pose.RightFore + E();
            if (pose.Legs)
            {
                b.LeftThigh = pose.LeftThigh + E();
                b.RightThigh = pose.RightThigh + E();
            }
            b.Squat = pose.Squat ? 1f : 0f;
            b.Hips = new Vector2(pose.Step, 0f);
            return b.ToStage(new System.Random(1), 0f);
        }

        [Test]
        public void EveryPose_MatchesItself_AndNotStandingStill()
        {
            var standing = StageBody.Standing();
            foreach (var pose in WallRules.Poses)
            {
                Assert.AreEqual(1f, WallRules.Match(Posed(pose), pose, 30f), 1e-4f, $"{pose.Id} matches itself");
                Assert.Less(WallRules.Match(standing, pose, 40f), WallRules.PassAt, $"standing still doesn't pass {pose.Id}");
                Assert.AreEqual(1f, WallRules.Match(Posed(pose, 20f, new System.Random(pose.Id.Length)), pose, 30f), 1e-4f,
                                $"{pose.Id} with every bone 20 degrees off still matches");
            }
        }

        [Test]
        public void ShapesThatLookAlike_DontPassForEachOther()
        {
            var y = Array.Find(WallRules.Poses, p => p.Id == "y");
            var t = Array.Find(WallRules.Poses, p => p.Id == "t");
            var muscle = Array.Find(WallRules.Poses, p => p.Id == "muscle");
            var hips = Array.Find(WallRules.Poses, p => p.Id == "hips");
            var teapot = Array.Find(WallRules.Poses, p => p.Id == "teapot");
            Assert.Less(WallRules.Match(Posed(t), y, 40f), WallRules.PassAt, "arms out isn't arms up");
            Assert.Less(WallRules.Match(Posed(t), muscle, 40f), WallRules.PassAt, "arms out isn't the muscle");
            Assert.Less(WallRules.Match(Posed(hips), teapot, 40f), WallRules.PassAt, "both hands on the hips isn't the teapot");
            Assert.Less(WallRules.Match(Posed(muscle), teapot, 40f), WallRules.PassAt, "the muscle isn't the teapot");
            var stepLeft = Array.Find(WallRules.Poses, p => p.Id == "step_left");
            Assert.Less(WallRules.Match(Posed(y), stepLeft, 40f), 1f, "the right shape in the wrong place isn't perfect");
            var squat = Array.Find(WallRules.Poses, p => p.Id == "squat_t");
            Assert.Less(WallRules.Match(Posed(t), squat, 40f), 1f, "arms out standing up isn't the squat");
        }

        [Test]
        public void ABoneTheCameraDoesntSee_DoesntCount()
        {
            var y = Array.Find(WallRules.Poses, p => p.Id == "y");
            var body = Posed(y);
            body.Seen[(int)Part.LeftHand] = 0f;
            body.Seen[(int)Part.RightHand] = 0f;
            Assert.AreEqual(0.5f, WallRules.Match(body, y, 30f), 1e-4f, "only the upper arms count");
        }

        /// <summary>A player who makes each wall's shape <paramref name="reaction"/> s after it appears, its bones
        /// <paramref name="error"/> degrees off, moving them at <paramref name="degreesPerSecond"/>.</summary>
        static WallRules Play(Profile prof, float error, float degreesPerSecond, int seed = 5, Func<float, float> lateBy = null, int players = 1)
        {
            var rules = new WallRules(players, 60f, seed, steps: players == 1);
            var rng = new System.Random(seed);
            var shaping = new WallRules.Wall[2];
            var arms = new float[2, 6];
            for (int p = 0; p < 2; p++)
            {
                arms[p, 0] = arms[p, 2] = 10f;
                arms[p, 1] = arms[p, 3] = 5f;
                arms[p, 4] = arms[p, 5] = 12f;
            }
            var targetErr = new float[2];
            Sim.Run(rules, new[] { prof }, (t, p, body) =>
            {
                body.UseAngles = true;
                var coming = rules.Coming;
                if (coming != shaping[p] && coming != null)
                {
                    shaping[p] = coming;
                    targetErr[p] = (float)(rng.NextDouble() * 2 - 1) * error;
                }
                bool act = prof != Profile.Idle && coming != null && t - coming.Spawn >= prof.Reaction + (lateBy?.Invoke(coming.Arrive - coming.Spawn) ?? 0f);
                var pose = act ? coming.Poses[p] : null;
                float step = degreesPerSecond * Sim.Dt, e = targetErr[p];
                arms[p, 0] = Mathf.MoveTowards(arms[p, 0], pose != null ? pose.LeftUpper + e : 10f, step);
                arms[p, 1] = Mathf.MoveTowards(arms[p, 1], pose != null ? pose.LeftFore - e : 5f, step);
                arms[p, 2] = Mathf.MoveTowards(arms[p, 2], pose != null ? pose.RightUpper + e : 10f, step);
                arms[p, 3] = Mathf.MoveTowards(arms[p, 3], pose != null ? pose.RightFore - e : 5f, step);
                arms[p, 4] = Mathf.MoveTowards(arms[p, 4], pose != null && pose.Legs ? pose.LeftThigh : 12f, step * 0.5f);
                arms[p, 5] = Mathf.MoveTowards(arms[p, 5], pose != null && pose.Legs ? pose.RightThigh : 12f, step * 0.5f);
                body.LU = arms[p, 0];
                body.LF = arms[p, 1];
                body.RU = arms[p, 2];
                body.RF = arms[p, 3];
                body.LeftThigh = arms[p, 4];
                body.RightThigh = arms[p, 5];
                body.Squat = Mathf.MoveTowards(body.Squat, pose != null && pose.Squat ? 1f : 0f, 2.5f * Sim.Dt);
                body.Hips.x = Mathf.MoveTowards(body.Hips.x, pose != null ? pose.Step : 0f, prof.StepSpeed * Sim.Dt);
            }, seed);
            for (int p = 0; p < players; p++)
            {
                var b = rules.Boards[p];
                System.Console.WriteLine($"wall {prof.Name} (player {p + 1} of {players}, error {error}, {degreesPerSecond} deg/s): {rules.Score[p]} points, " +
                                         $"passed {b.Passed} ({b.Perfects} perfect), failed {b.Failed}, best streak {b.BestStreak}");
            }
            return rules;
        }

        [Test]
        public void Balance_PerfectToIdle()
        {
            var perfect = Play(Profile.Perfect, 6f, 360f);
            var good = Play(Profile.Good, 12f, 300f);
            var child = Play(Profile.Child, 33f, 160f);
            var idle = Play(Profile.Idle, 0f, 0f);
            Assert.AreEqual(0, perfect.Boards[0].Failed, "a perfect player passes every wall");
            Assert.AreEqual(3, ArcadeProgress.Stars(Machine.Wall, perfect.Score[0]));
            Assert.GreaterOrEqual(good.Score[0], child.Score[0]);
            Assert.GreaterOrEqual(child.Boards[0].Passed, child.Boards[0].Failed, "a sloppy child still passes most walls");
            Assert.GreaterOrEqual(ArcadeProgress.Stars(Machine.Wall, child.Score[0]), 1);
            Assert.AreEqual(0, idle.Score[0], "standing still passes nothing");
            Assert.GreaterOrEqual(perfect.Boards[0].Passed, 12, "a dozen walls or more in a minute");
        }

        [Test]
        public void TwoPlayers_EachGetTheirOwnShape_SometimesTheOthersMirror_NeverASideStep()
        {
            var rules = new WallRules(2, 60f, 3, steps: false);
            var bodies = new StageBody[2];
            int walls = 0, mirrored = 0, same = 0;
            var seen = new System.Collections.Generic.HashSet<int>();
            while (!rules.Finished)
            {
                rules.Step(Sim.Dt, bodies);
                foreach (var w in rules.Walls)
                {
                    if (!seen.Add(w.Id)) continue;
                    walls++;
                    Assert.AreEqual(2, w.Poses.Length);
                    if (w.Poses[0] == w.Poses[1]) same++;
                    if (WallRules.MirrorOf(w.Poses[0]) == w.Poses[1]) mirrored++;
                    foreach (var pose in w.Poses) Assert.Less(Mathf.Abs(pose.Step), 0.01f, "two players side by side never step aside");
                }
            }
            System.Console.WriteLine($"two players: {walls} walls, {mirrored} mirrored pairs, {same} the same");
            Assert.AreEqual(0, same, "each their own shape");
            int one = Play(Profile.Perfect, 6f, 360f).Boards[0].Passed;
            var two = Play(Profile.Perfect, 6f, 360f, players: 2);
            Assert.Greater(two.Boards[0].Passed + two.Boards[0].Failed, one, "the walls come quicker for two");
            Assert.AreEqual(0, two.Boards[0].Failed + two.Boards[1].Failed, "and two perfect players still pass them all");
            var children = Play(Profile.Child, 33f, 160f, players: 2);
            Assert.GreaterOrEqual(children.Boards[0].Passed + children.Boards[1].Passed, children.Boards[0].Failed + children.Boards[1].Failed,
                                  "two children pass more than they fail");
            int mirrors = 0;
            foreach (int seed in new[] { 3, 4, 5, 6 })
            {
                var r = new WallRules(2, 60f, seed, steps: false);
                var ids = new System.Collections.Generic.HashSet<int>();
                while (!r.Finished)
                {
                    r.Step(Sim.Dt, bodies);
                    foreach (var w in r.Walls)
                        if (ids.Add(w.Id) && WallRules.MirrorOf(w.Poses[0]) == w.Poses[1]) mirrors++;
                }
            }
            Assert.GreaterOrEqual(mirrors, 2, "now and then each other's mirror image");
        }

        [Test]
        public void EveryShape_HasItsMirror_OrIsItsOwn()
        {
            foreach (var pose in WallRules.Poses)
            {
                var m = WallRules.MirrorOf(pose);
                if (m == null)
                {
                    Assert.AreEqual(pose.LeftUpper, pose.RightUpper, 1e-3f, $"{pose.Id} is its own mirror");
                    Assert.AreEqual(pose.LeftFore, pose.RightFore, 1e-3f, pose.Id);
                    continue;
                }
                Assert.AreEqual(pose, WallRules.MirrorOf(m), $"{pose.Id}'s mirror's mirror is itself");
                if (Mathf.Abs(pose.Step) > 0.01f) continue;
                Assert.AreEqual(pose.LeftUpper, m.RightUpper, 1e-3f, $"{pose.Id}: the left arm is its mirror's right");
                Assert.AreEqual(pose.LeftFore, m.RightFore, 1e-3f, pose.Id);
                Assert.AreEqual(pose.Squat, m.Squat, pose.Id);
            }
        }

        [Test]
        public void AShapeMadeJustAfterTheWallArrives_StillPasses_MuchLaterDoesnt()
        {
            // the shape is made right as the wall arrives: the camera shows it ~0.1 s later, within Late
            var justLate = Play(Profile.Perfect, 4f, 2000f, 7, approach => approach - Profile.Perfect.Reaction - 0.1f);
            Assert.AreEqual(0, justLate.Boards[0].Failed, "a shape made just as the wall arrives passes");
            var tooLate = Play(Profile.Perfect, 4f, 2000f, 7, approach => approach - Profile.Perfect.Reaction + 0.25f);
            Assert.AreEqual(0, tooLate.Boards[0].Passed, "a shape made a quarter second after the wall passed fails");
        }
    }
}
