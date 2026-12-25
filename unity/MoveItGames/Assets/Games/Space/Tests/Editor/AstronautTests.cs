using System;
using System.Collections.Generic;
using System.Linq;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;
using Random = System.Random;

namespace MoveIt.Games.Space.Tests
{
    /// <summary>The astronaut on the worlds: on foot, jumping, with his jetpack, down again.</summary>
    public class AstronautTests
    {
        const float Dt = 1f / 60f;

        static Astronaut On(int world, Vector3 up)
        {
            var a = new Astronaut(Grounds.Of(world));
            a.Stand(up, Globe.Side(up.normalized));
            return a;
        }

        /// <summary>Somewhere on fairly level ground, dry all round.</summary>
        static Vector3 Land(int world, int seed = 1)
        {
            var g = Grounds.Of(world);
            var rng = new Random(seed);
            for (int i = 0; i < 4000; i++)
            {
                var d = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).normalized;
                if (!g.Water(d) && Vector3.Dot(g.Normal(d), d) > 0.995f && g.Highest(d, 12f) - g.Height(d) < 1f && Enumerable.Range(0, 24).All(k => !g.Water(Globe.Along(d, Globe.Turned(Globe.Side(d), d, k * 0.785f), (4f + 4f * (k / 8)) / g.World.Radius)))) return d;
            }
            return Vector3.up;
        }

        [Test]
        public void AJump_IsHighAndSlow_AndEndsOnHisFeet()
        {
            var a = On(0, Land(0));
            float ground = a.Altitude, top = 0f, t = 0f;
            a.Step(Dt, new Moves { Jump = true });
            Assert.AreEqual(Going.Air, a.Going, "in the very first picture");
            while (a.Going == Going.Air && t < 5f) { a.Step(Dt, default); t += Dt; top = Mathf.Max(top, a.Altitude - ground); }
            Console.WriteLine($"jump: {top:0.0} m, {t:0.00} s");
            Assert.That(top, Is.InRange(3f, 5f));
            Assert.That(t, Is.InRange(1.4f, 2.3f));
            Assert.AreEqual(Going.Foot, a.Going);
        }

        [Test]
        public void HeRuns_AtOnce_Turns_AndStops()
        {
            var a = On(8, Land(8));
            float t = 0f;
            while (a.Pace < 0.9f * Astronaut.RunPace && t < 3f) { a.Step(Dt, new Moves { Run = 1f }); t += Dt; }
            Assert.Less(t, 0.5f, "running within half a second");
            for (int i = 0; i < 30; i++) a.Step(Dt, new Moves { Run = 1f, Turn = 1f });
            Assert.Greater(a.Turning, 1f, "to the right");
            t = 0f;
            while (a.Pace > 0.1f && t < 3f) { a.Step(Dt, default); t += Dt; }
            Assert.Less(t, 0.6f);
            for (int i = 0; i < 120; i++) a.Step(Dt, default);
            Assert.Greater(a.Stood, 1.8f);
        }

        /// <summary>The way to somewhere as a lean.</summary>
        static float Toward(Astronaut a, Vector3 to)
        {
            var way = Globe.Toward(a.Up, to);
            return Mathf.Clamp(Mathf.Atan2(Vector3.Dot(Vector3.Cross(a.Up, a.Ahead), way), Vector3.Dot(a.Ahead, way)) * 1.6f, -1f, 1f);
        }

        /// <summary>Somebody who leans toward a thing, a quarter of a second late, gets to it: beside him, behind him, near or far (2026-12-24: he circled the whale for ever).</summary>
        [Test]
        public void LeaningTowardSomething_HeGetsThere_AndDoesntCircleIt()
        {
            foreach (bool nimble in new[] { false, true })
            {
                int never = 0, all = 0;
                float sum = 0f, worst = 0f;
                for (int way = 0; way < 12; way++)
                    foreach (float metres in new[] { 7f, 11f, 16f, 24f, 40f })
                    {
                        var a = On(0, Land(0));
                        a.Jet.Nimble = nimble;
                        for (int i = 0; i < 90; i++) a.Step(Dt, new Moves { Wings = true });
                        var there = Globe.Along(a.Up, Globe.Turned(a.Ahead, a.Up, way * Mathf.PI / 6f), metres / a.Ground.World.Radius);
                        var late = new Queue<float>();
                        float t = 0f;
                        while (t < 20f && Globe.Between(a.Up, there) * a.Ground.World.Radius > 4f)
                        {
                            late.Enqueue(Toward(a, there));
                            a.Step(Dt, new Moves { Wings = true, Roll = late.Count > 15 ? late.Dequeue() : 0f });
                            t += Dt;
                        }
                        all++;
                        if (t >= 20f) never++; else { sum += t; worst = Mathf.Max(worst, t); }
                    }
                Console.WriteLine($"{(nimble ? "the jetpack" : "as the plane")}: {all - never} of {all} reached, {sum / Mathf.Max(1, all - never):0.0} s on average, at most {worst:0.0} s");
                if (nimble) { Assert.AreEqual(0, never, "circling"); Assert.Less(worst, 9f); }
            }
        }

        [Test]
        public void ArmsOut_HeLeavesTheGroundAtOnce_WithoutAJerk_ArmsDown_HeLandsSoftly()
        {
            foreach (int w in new[] { 0, 5, 21 })
            {
                var a = On(w, Land(w));
                float was = a.Altitude, jerk = 0f, start = a.Altitude, afterOne = 0f;
                for (int i = 0; i < 240; i++)
                {
                    a.Step(Dt, new Moves { Wings = true, Climb = i < 60 ? 0f : 0.8f });
                    jerk = Mathf.Max(jerk, Mathf.Abs(a.Altitude - was));
                    was = a.Altitude;
                    if (i == 59) afterOne = a.Altitude - start;
                }
                Console.WriteLine($"world {w}: {afterOne:0.0} m up after a second, {a.Clearance:0} m after four, biggest step {jerk:0.00} m");
                Assert.Greater(afterOne, 2.5f);
                Assert.Less(jerk, 0.45f, "no jump from one picture to the next");
                float t = 0f, touch = 0f;
                while (a.Going != Going.Foot && t < 20f) { float r = a.Rise; a.Step(Dt, default); t += Dt; if (a.Going == Going.Foot) touch = -r; }
                Console.WriteLine($"   down in {t:0.0} s, at {touch:0.0} m a second");
                Assert.Less(t, 8f);
                Assert.Less(touch, Astronaut.TouchMost + 0.4f, "his jets catch him");
            }
        }

        [Test]
        public void WhateverOneDoes_HeIsNeverInTheGround_NorLost()
        {
            foreach (int w in Enumerable.Range(0, 24))
            {
                var rng = new Random(w);
                var a = On(w, Land(w, w + 3));
                var m = new Moves();
                float deepest = 9f, highest = 0f, step = 0f;
                var seen = new HashSet<Going>();
                for (int i = 0; i < 60 * 90; i++)
                {
                    if (rng.NextDouble() < 0.02) m = new Moves { Wings = rng.NextDouble() < 0.5, Roll = R(rng), Climb = R(rng), Run = (float)rng.NextDouble(), Turn = R(rng) };
                    m.Jump = rng.NextDouble() < 0.01;
                    float was = a.Altitude;
                    a.Step(Dt, m);
                    seen.Add(a.Going);
                    deepest = Mathf.Min(deepest, a.Clearance);
                    highest = Mathf.Max(highest, a.Altitude);
                    step = Mathf.Max(step, Mathf.Abs(a.Altitude - was));
                    Assert.AreEqual(1f, a.Up.magnitude, 1e-3f);
                    Assert.AreEqual(0f, Vector3.Dot(a.Up, a.Ahead), 1e-3f);
                }
                Assert.AreEqual(3, seen.Count);
                Assert.Greater(deepest, -0.45f, $"world {w}: in the ground");
                Assert.Less(highest, Flyer.Ceiling + 6f, $"world {w}: too high");
                Assert.Less(step, 0.9f, $"world {w}: a jerk");
            }
        }

        static float R(Random rng) => (float)rng.NextDouble() * 2f - 1f;
    }

    /// <summary>The body read as the astronaut's moves: simulated people with the box camera's noise and glitches.</summary>
    public class BodyReaderTests
    {
        const float Torso = 0.2f;

        sealed class Person
        {
            public readonly Vector3[] J = new Vector3[Skeleton.JointCount];
            public readonly float[] V = new float[Skeleton.JointCount];
            readonly Random _rng;
            public Person(int seed) => _rng = new Random(seed);
            float N(float s) => ((float)_rng.NextDouble() + (float)_rng.NextDouble() + (float)_rng.NextDouble() - 1.5f) * s * Torso;

            /// <summary>Everything in torso lengths: the middle's place, the lean (degrees), each arm's angle from straight out (+ up) and reach, each knee's lift.</summary>
            public void Pose(float x = 0f, float y = 0f, float lean = 0f, float la = -84f, float ra = -84f, float reach = 1.15f, float lk = 0f, float rk = 0f, float glitch = 0f, bool legs = true)
            {
                for (int i = 0; i < V.Length; i++) V[i] = 0.95f;
                var h = new Vector3(0.9f + x * Torso, 0.5f + y * Torso, 0f);
                var up = new Vector3(Mathf.Sin(lean * Mathf.Deg2Rad), Mathf.Cos(lean * Mathf.Deg2Rad), 0f);
                var right = new Vector3(up.y, -up.x, 0f);
                void Set(Joint j, Vector3 at, float noise) => J[(int)j] = at + new Vector3(N(noise), N(noise), 0f);
                var s = h + up * Torso;
                Vector3 ls = s - right * 0.4f * Torso, rs = s + right * 0.4f * Torso;
                Set(Joint.LeftShoulder, ls, 0.012f); Set(Joint.RightShoulder, rs, 0.012f);
                Set(Joint.LeftHip, h - right * 0.24f * Torso, 0.012f); Set(Joint.RightHip, h + right * 0.24f * Torso, 0.012f);
                float l = la * Mathf.Deg2Rad, r = ra * Mathf.Deg2Rad;
                Set(Joint.LeftWrist, ls + (-right * Mathf.Cos(l) + up * Mathf.Sin(l)) * reach * Torso, 0.03f);
                Set(Joint.RightWrist, rs + (right * Mathf.Cos(r) + up * Mathf.Sin(r)) * reach * Torso, 0.03f);
                Set(Joint.LeftKnee, h + new Vector3(-0.24f, -0.75f + lk, 0f) * Torso, 0.025f); Set(Joint.RightKnee, h + new Vector3(0.24f, -0.75f + rk, 0f) * Torso, 0.025f);
                Set(Joint.LeftAnkle, h + new Vector3(-0.24f, -1.5f + lk * 1.2f, 0f) * Torso, 0.03f); Set(Joint.RightAnkle, h + new Vector3(0.24f, -1.5f + rk * 1.2f, 0f) * Torso, 0.03f);
                if (!legs) foreach (var j in new[] { Joint.LeftKnee, Joint.RightKnee, Joint.LeftAnkle, Joint.RightAnkle }) V[(int)j] = 0.1f;
                if (_rng.NextDouble() < glitch) J[(int)(_rng.Next(2) == 0 ? Joint.LeftWrist : Joint.RightWrist)] += new Vector3(N(5f), N(5f), 0f);
            }

            /// <summary>Running on the spot: knees up by turns, the body bobbing, bent arms swinging.</summary>
            public void Runs(float t, float cadence, float glitch = 0f, bool legs = true, float knee = 0.3f, float x = 0f, float lean = 0f)
            {
                float w = t * cadence * Mathf.PI;
                float l = Mathf.Max(0f, Mathf.Sin(w)), r = Mathf.Max(0f, -Mathf.Sin(w));
                Pose(x, 0.045f * Mathf.Abs(Mathf.Sin(w)), lean, -62f + 25f * Mathf.Sin(w), -62f - 25f * Mathf.Sin(w), 0.62f, l * knee, r * knee, glitch, legs);
            }
        }

        static BodyReader Play(Action<Person, float> pose, float seconds, int seed = 1, Action<BodyReader, float> each = null, float stand = 1f)
        {
            var b = new BodyReader();
            var p = new Person(seed);
            for (int i = 0; i < (stand + seconds) * 31f; i++)
            {
                float t = i / 31f - stand;
                if (t < 0f) p.Pose(); else pose(p, t);
                b.Read(50.0 + i / 31.0, p.J, p.V);
                if (t >= 0f) each?.Invoke(b, t); else b.TakeJump();
            }
            return b;
        }

        [Test]
        public void RunningOnTheSpot_Runs_AndIsNeitherAJumpNorAFlight()
        {
            foreach (var (cadence, legs) in new[] { (2.2f, true), (3.2f, true), (4.4f, true), (3f, false) })
            {
                int jumps = 0, flights = 0, still = 0, n = 0;
                float from = -1f, sum = 0f;
                for (int seed = 0; seed < 20; seed++)
                    Play((p, t) => p.Runs(t, cadence, 0.02f, legs), 12f, seed, (b, t) =>
                    {
                        if (b.TakeJump()) jumps++;
                        if (b.Flying) flights++;
                        if (t > 1.2f) { n++; sum += b.Run; if (b.Run <= 0f) still++; }
                        if (seed == 0 && from < 0f && b.Run > 0f) from = t;
                    });
                Console.WriteLine($"cadence {cadence} legs {legs}: runs after {from:0.00} s, {sum / n:0.00} of full, stops {100f * still / n:0.0} % of the time, {jumps} jumps and {flights} pictures of flight in 4 minutes");
                Assert.Less(from, 1.0f);
                Assert.Greater(sum / n, 0.55f);
                Assert.Less(still, n * 0.03f);
                Assert.LessOrEqual(jumps, 2);
                Assert.AreEqual(0, flights);
            }
        }

        [Test]
        public void Standing_IsNothing()
        {
            int jumps = 0, flights = 0, runs = 0;
            float turn = 0f;
            for (int seed = 0; seed < 20; seed++)
                Play((p, t) => p.Pose(x: 0.05f * Mathf.Sin(t), lean: 2f * Mathf.Sin(t * 0.7f), glitch: 0.03f), 15f, seed, (b, t) => { if (b.TakeJump()) jumps++; if (b.Flying) flights++; if (b.Run > 0f) runs++; turn = Mathf.Max(turn, Mathf.Abs(b.Turn)); });
            Console.WriteLine($"standing 5 minutes: {jumps} jumps, {flights} flights, {runs} pictures of running, turns {turn:0.00}");
            Assert.AreEqual(0, jumps);
            Assert.AreEqual(0, flights);
            Assert.LessOrEqual(runs, 20);
            Assert.Less(turn, 0.2f);
        }

        [Test]
        public void ArmsOut_IsTheJetpack_AtOnce_AndArmsDownAgain_IsNot()
        {
            float on = 0f, off = 0f;
            int broke = 0;
            for (int seed = 0; seed < 30; seed++)
            {
                float a = -1f, z = -1f;
                // up from hanging in 0.3 s, held with leans to both sides, down in 0.3 s
                Play((p, t) =>
                {
                    float up = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((6.3f - t) / 0.3f), roll = t > 1f && t < 5f ? 38f * Mathf.Sin((t - 1f) * 1.6f) : 0f;
                    p.Pose(la: Mathf.Lerp(-84f, roll, up), ra: Mathf.Lerp(-84f, -roll, up), glitch: 0.03f);
                }, 8f, seed, (b, t) =>
                {
                    if (b.Flying && a < 0f) a = t;
                    if (t > 1f && t < 5.9f && !b.Flying) broke++;
                    if (t > 6f && !b.Flying && z < 0f) z = t;
                });
                on += (a - 0.3f) / 30f;
                off += (z - 6.3f) / 30f;
                Assert.Greater(a, 0f);
                Assert.Greater(z, 0f);
            }
            Console.WriteLine($"on {on:0.00} s after the arms are out, off {off:0.00} s after they hang, broken off in {broke} pictures");
            Assert.Less(on, 0.15f);
            Assert.Less(off, 0.35f);
            Assert.AreEqual(0, broke);
        }

        [Test]
        public void ArmsStraightUp_IsTheJetpackToo_AndClimbs()
        {
            var b = Play((p, t) => p.Pose(la: 80f, ra: 80f), 1.5f);
            Assert.IsTrue(b.Flying);
            Assert.Greater(b.Wings.Climb, 0.9f);
        }

        [Test]
        public void ALeanOrAStep_Turns_ThatWay_StandingAndRunning()
        {
            Assert.Greater(Play((p, t) => p.Pose(lean: 18f), 1f).Turn, 0.7f);
            Assert.Less(Play((p, t) => p.Pose(lean: -18f), 1f).Turn, -0.7f);
            Assert.Greater(Play((p, t) => p.Pose(x: 0.8f), 1f).Turn, 0.7f);
            Assert.Less(Play((p, t) => p.Runs(t, 3f, x: -0.75f), 2f).Turn, -0.6f);
            Assert.Greater(Play((p, t) => p.Runs(t, 3f, lean: 17f), 2f).Turn, 0.5f);
        }

        [Test]
        public void AJump_IsOneJump_StandingAndOutOfARun()
        {
            foreach (bool running in new[] { false, true })
            {
                int found = 0, more = 0;
                for (int seed = 0; seed < 40; seed++)
                {
                    int jumps = 0;
                    Play((p, t) =>
                    {
                        float y = Jump(t - 2f);
                        if (running && t < 2f) p.Runs(t, 3f); else p.Pose(y: y, la: -60f, ra: -60f, reach: 0.8f);
                    }, 4f, seed, (b, t) => { if (b.TakeJump() && t > 1.9f) jumps++; });
                    if (jumps >= 1) found++;
                    if (jumps > 1) more++;
                }
                Console.WriteLine($"running {running}: {found} of 40 jumps, {more} twice");
                Assert.GreaterOrEqual(found, 38);
                Assert.LessOrEqual(more, 1);
            }
        }

        static float Jump(float t)
        {
            const float dip = 0.16f, rise = 0.32f, down = 0.22f;
            if (t < 0f) return 0f;
            if (t < down) return -dip * Mathf.SmoothStep(0f, 1f, t / down);
            t -= down;
            float v = Mathf.Sqrt(2f * 19.6f * rise), push = 2f * (dip + 0.02f) / v;
            if (t < push) return -dip + (dip + 0.02f) * t * t / (push * push);
            t -= push;
            return t < 2f * v / 19.6f ? 0.02f + v * t - 9.8f * t * t : 0f;
        }
    }
}
