using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Tennis.Tests
{
    /// <summary>
    /// What the user asked for on 2026-12-25: "the left to right swing isnt working" (every sideways stroke hits, and the toy swings it the
    /// way the hand went), "it looks inside bounds but it says outside" (a ball called out lands clearly past the line), "multiplayer is
    /// a bit slow" (two players' balls fly quicker, their window is longer).
    /// </summary>
    public class TennisStrokeTests
    {
        const float Dt = 1f / 60f;

        static void StepUntil(TennisMatch m, Func<bool> done, float seconds = 20f)
        {
            double end = m.Time + seconds;
            while (!done())
            {
                Assert.Less(m.Time, end, "timed out waiting");
                m.Step(Dt);
                m.SawUntil(0, m.Time - 0.06);
                m.SawUntil(1, m.Time - 0.06);
            }
        }

        /// <summary>Practice: the player has served, the computer's ball is on its way back.</summary>
        static TennisMatch BallComing(int seed, List<MatchEvent> events = null)
        {
            var m = new TennisMatch(TennisLevel.For(1), seed: seed) { Practice = true };
            if (events != null) m.Events += events.Add;
            m.Begin();
            StepUntil(m, () => m.Phase == MatchPhase.Toss && m.Time >= m.TossTop);
            Assert.AreEqual(SwingResult.Serve, m.Swing(m.TossTop, 6f, Vector2.down));
            StepUntil(m, () => m.Next.Active && m.Next.Team == 0);
            return m;
        }

        /// <summary>Strong strokes either way, the ball on either side of the toy, from a little early to a little late: every one hits at once,
        /// the toy swings it the way the hand went (left to right = a right-hander's backhand), and an early ball goes that way.</summary>
        [Test]
        public void LeftToRight_AndRightToLeft_HitAlike_AndTheToySwingsTheHandsWay()
        {
            var seen = new Dictionary<(float way, bool toward), int>();
            for (int seed = 1; seed <= 16; seed++)
            foreach (float way in new[] { 1f, -1f })
            foreach (float off in new[] { -0.12f, 0f, 0.1f })
            {
                var events = new List<MatchEvent>();
                var m = BallComing(seed, events);
                var c = m.Next;
                double at = c.Time + off;
                bool toward = way * c.Side > 0f;
                var key = (way, toward);
                seen[key] = (seen.TryGetValue(key, out int n) ? n : 0) + 1;
                string what = $"seed {seed}, {(way > 0f ? "left to right" : "right to left")} at {off:+0.00;-0.00} s, the ball on the toy's {(c.Side > 0f ? "right" : "left")}";
                StepUntil(m, () => m.Time >= at + 0.07);   // the camera tells it a little later
                Assert.AreEqual(SwingResult.Hit, m.Swing(at, 6f, new Vector2(way, 0.1f).normalized), what);
                StepUntil(m, () => m.LastHitter == 0, 1f);
                Assert.Less(m.Time - at, 0.25, $"{what}: at once");
                Assert.AreEqual(way > 0f ? Stroke.Backhand : Stroke.Forehand, m.Human.SwingStroke, $"{what}: the toy swings the hand's way");
                Assert.IsFalse(events.Exists(e => e.Kind is MatchEventKind.Whiff or MatchEventKind.Missed), what);
            }
            Assert.AreEqual(4, seen.Count, "both ways at balls on both sides");
        }

        /// <summary>A strong stroke toward the ball's side earlier than a stroke comes (it might be the racket going back) still hits as the ball
        /// arrives when nothing follows, and is drawn the hand's way too.</summary>
        [Test]
        public void AnEarlyStroke_TowardTheBall_StillHits_TheHandsWay()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var m = BallComing(seed);
                float way = Mathf.Sign(m.Next.Side);
                StepUntil(m, () => m.Next.Time - m.Time < 0.24);
                double arrives = m.Next.Time;
                Assert.AreEqual(SwingResult.Held, m.Swing(m.Time, 7f, new Vector2(way, 0f)), $"seed {seed}");
                StepUntil(m, () => m.LastHitter == 0, 1f);
                Assert.Less(m.Time - arrives, 0.2, $"seed {seed}: soon after the ball arrived");
                Assert.AreEqual(way > 0f ? Stroke.Backhand : Stroke.Forehand, m.Human.SwingStroke, $"seed {seed}");
            }
        }

        /// <summary>The player's hand held out on one side while the ball is still far: the toy goes round the ball for the stroke from there
        /// (racket back on that side), if it gets there in time; asked too late it stays where it is.</summary>
        [Test]
        public void TheToy_GetsReadyOnTheSideTheHandIsOn_IfThereIsTime()
        {
            int turned = 0, asked = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var m = BallComing(seed);
                int other = -(int)Mathf.Sign(m.Next.Side);
                asked++;
                m.HandSide(0, other);
                bool now = m.Next.Side * other > 0f;
                if (now)
                {
                    turned++;
                    Assert.AreEqual(other > 0 ? Stroke.Forehand : Stroke.Backhand, m.Next.Stroke, $"seed {seed}: a right-hander");
                    double at = m.Next.Time;
                    StepUntil(m, () => m.Time >= at - Dt);
                    Assert.Less(Vector2.Distance(m.Human.Position, m.Next.Spot), m.ReachTolerance, $"seed {seed}: it is there in time");
                    Assert.Greater((m.Next.Point.x - m.Human.Position.x) * other, 0f, $"seed {seed}: the ball passes on that side");
                }
                var late = BallComing(seed);
                StepUntil(late, () => late.Next.Time - late.Time < 0.15);
                float side = late.Next.Side;
                late.HandSide(0, -(int)Mathf.Sign(side));
                Assert.AreEqual(side, late.Next.Side, $"seed {seed}: too late to go round it");
                late.HandSide(0, 0);
                Assert.AreEqual(side, late.Next.Side, $"seed {seed}: no wish");
            }
            Assert.GreaterOrEqual(turned, asked * 3 / 4, "mostly there is time");
        }

        [Test]
        public void HandSide_ReadsWhereTheHandIsHeld_NotAStrokeGoingThrough()
        {
            int Side(bool rightHanded, params (float x, float seconds)[] moves)
            {
                var h = new HandSide();
                double t = 0;
                float at = moves[0].x;
                foreach (var (x, seconds) in moves)
                {
                    float from = at;
                    for (double s = 0; s < seconds; s += 1.0 / 30)
                    {
                        float k = Mathf.Clamp01((float)(s / Mathf.Max(0.01f, seconds)));
                        at = Mathf.Lerp(from, x, k * k * (3f - 2f * k));
                        h.Update(t += 1.0 / 30, new Vector2(at, -0.3f), 0.9f, rightHanded);
                    }
                    at = x;
                }
                return h.Side;
            }
            Assert.AreEqual(0, Side(true, (0.3f, 0.5f)), "in front: no wish");
            Assert.AreEqual(1, Side(true, (0.3f, 0.3f), (1f, 0.4f)), "drawn back to the right");
            Assert.AreEqual(-1, Side(true, (0.3f, 0.3f), (-0.5f, 0.4f)), "across the body");
            Assert.AreEqual(-1, Side(false, (-0.3f, 0.3f), (-1f, 0.4f)), "a left-hander's forehand side");
            Assert.AreEqual(1, Side(false, (-0.3f, 0.3f), (0.5f, 0.4f)), "a left-hander's backhand side");
            Assert.AreEqual(1, Side(true, (1f, 0.4f), (-0.8f, 0.2f)), "a stroke sweeping through says nothing");
            Assert.AreEqual(0, Side(true, (1f, 0.4f), (0.2f, 0.6f)), "back in front");
        }

        /// <summary>
        /// "It looks inside bounds but it says outside": in singles, wide balls came down half a metre past the singles line, inside the doubles
        /// alleys the court still showed. Now every ball called out (the server's never are) lands well past the line, and the alleys aren't drawn.
        /// </summary>
        [Test]
        public void ABallCalledOut_LandsClearlyPastTheLine_OneCalledIn_IsIn()
        {
            foreach (var mode in new[] { TennisMode.Solo, TennisMode.Versus, TennisMode.Together }) Calls(mode);
        }

        static void Calls(TennisMode mode)
        {
            int outs = 0, ins = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var m = new TennisMatch(TennisLevel.For(TennisDifficulty.Hard, 1, seed, mode != TennisMode.Together), mode: mode, seed: seed, firstServer: seed % 2);
                bool first = false;   // only a shot's first bounce decides
                m.Events += e =>
                {
                    if (e.Kind == MatchEventKind.Hit) first = true;
                    if (e.Kind != MatchEventKind.Bounce || !first) return;
                    first = false;
                    float past = Mathf.Max(Mathf.Abs(e.Position.x) - m.HalfWidth, Mathf.Abs(e.Position.z) - Court.HalfLength);
                    if (e.In) { ins++; Assert.Less(past, 0.12f, $"{mode}, seed {seed}: called in at {e.Position}"); }
                    else { outs++; Assert.Greater(past, 0.65f, $"{mode}, seed {seed}: called out at {e.Position}"); }
                };
                var rng = new System.Random(seed);
                double planned = -1, at = 0, toss = -1;
                bool waiting = false;
                m.Begin();
                while (m.Phase != MatchPhase.Over && m.Time < 240f)
                {
                    m.Step(Dt);
                    m.SawUntil(0, m.Time);
                    m.SawUntil(1, m.Time);
                    var n = m.Next;
                    if (m.Phase == MatchPhase.Toss && m.Server.Controller >= 0 && m.Time >= m.TossTop && m.TossTop != toss)
                    {
                        toss = m.TossTop;
                        m.Swing(m.Server.Controller, m.TossTop, 6f, Vector2.down);
                    }
                    if (m.Phase == MatchPhase.Rally && n.Active && n.Hitter.Controller >= 0 && !n.Taken && Math.Abs(n.Time - planned) > 1e-6)
                    {
                        planned = n.Time;
                        at = planned + (rng.NextDouble() - 0.5) * 0.5;
                        waiting = true;
                    }
                    if (!waiting || m.Time < at) continue;
                    waiting = false;
                    if (n.Active && n.Hitter.Controller >= 0) m.Swing(n.Hitter.Controller, at, 5f + 3f * (float)rng.NextDouble(), new Vector2(rng.Next(2) * 2 - 1, 0.1f).normalized);
                }
            }
            Assert.Greater(ins, 100);
            Assert.Greater(outs, 5, $"{mode}: some go out");
        }

        /// <summary>Two players' balls cross quicker than one player's at every hit of a rally, and each may swing a little earlier or later
        /// (the camera sees each two thirds as often).</summary>
        [Test]
        public void TwoPlayers_PlayQuicker_WithALongerWindow()
        {
            var level = TennisLevel.For(TennisDifficulty.Medium, 1, 0);
            var solo = new TennisMatch(level, mode: TennisMode.Solo, seed: 1);
            var two = new TennisMatch(level, mode: TennisMode.Versus, seed: 1);
            for (int hit = 0; hit < 14; hit++)
            {
                Assert.Greater(two.PaceFor(hit), solo.PaceFor(hit) * 1.1f, $"hit {hit}");
                if (hit > 0) Assert.GreaterOrEqual(two.PaceFor(hit), two.PaceFor(hit - 1));
            }
            Assert.Less(two.PaceFor(30), 1.9f, "a long rally stays playable");

            two.Begin();
            StepUntil(two, () => two.Phase == MatchPhase.Toss && two.Time >= two.TossTop);
            Assert.AreEqual(SwingResult.Serve, two.Swing(0, two.TossTop, 6f, Vector2.down));
            StepUntil(two, () => two.Next.Active && two.Next.Team == 1);
            two.Window(two.Next, out double early, out double late);
            Assert.GreaterOrEqual(early, two.MinEarly * two.TwoPlayerWindow - 1e-6);
            Assert.GreaterOrEqual(late, two.MinLate * two.TwoPlayerWindow - 1e-6);
        }
    }
}
