using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Fairy.Tests
{
    /// <summary>The wand in simulated hands, as the camera sends them (30 a second, 50 ms old, trembling).</summary>
    public class WandTests
    {
        sealed class Player
        {
            public readonly Wand Wand = new Wand();
            public readonly List<(int hand, SignRead read)> Reads = new List<(int, SignRead)>();
            public double Now;
            double _next;
            readonly System.Random _r = new System.Random(4);
            float N() => (float)(_r.NextDouble() + _r.NextDouble() + _r.NextDouble() - 1.5) * 0.012f;

            /// <summary>Hands along these ways for so long; what's drawn against where the hand is (pixels, the mean of the last part).</summary>
            public float Go(System.Func<float, Vector2> left, System.Func<float, Vector2> right, float seconds, float sure = 0.95f)
            {
                double from = Now;
                float off = 0f;
                int n = 0;
                for (; Now < from + seconds; Now += 1.0 / 60)
                {
                    while (_next + 0.05 <= Now)
                    {
                        float t = (float)(_next - from);
                        Wand.Sample(_next, Now, left(t) + new Vector2(N(), N()), sure, right(t) + new Vector2(N(), N()), sure, 0.5f, Reads);
                        _next += 1.0 / 30;
                    }
                    Wand.Update(Now, 1f / 60f);
                    if (Now < from + seconds * 0.4 || !Wand.Held) continue;
                    off += Vector2.Distance(Wand.At, Wand.ToScreen(Wand.Hand, (Wand.Hand == 1 ? right : left)((float)(Now - from))));
                    n++;
                }
                return n > 0 ? off / n : 999f;
            }
        }

        static readonly System.Func<float, Vector2> Down = _ => new Vector2(-0.35f, -1.05f), DownRight = _ => new Vector2(0.35f, -1.05f);

        [Test] public void HandsDown_NobodyHoldsIt_ARaisedOneDoes()
        {
            var p = new Player();
            p.Go(Down, DownRight, 0.6f);
            Assert.IsFalse(p.Wand.Held);
            float off = p.Go(Down, _ => new Vector2(0.6f, 0.2f), 0.6f);
            Assert.IsTrue(p.Wand.Held);
            Assert.AreEqual(1, p.Wand.Hand);
            Assert.Less(off, 12f);
            p.Go(_ => new Vector2(-0.5f, 0.1f), DownRight, 0.4f);
            Assert.IsTrue(p.Wand.Held);
            Assert.AreEqual(0, p.Wand.Hand, "the other hand takes it");
        }

        [Test] public void ItKeepsUpWithAQuickHand()
        {
            var p = new Player();
            p.Go(Down, _ => new Vector2(0.3f, 0f), 0.4f);
            // three torso lengths a second: what a hand's delay of 80 ms would be is 134 pixels
            float off = p.Go(Down, t => new Vector2(0.3f + 0.5f * Mathf.Sin(t * 6f), 0.1f * Mathf.Cos(t * 6f)), 1.5f);
            Assert.Less(off, 105f);
        }

        [Test] public void AStillHand_KeepsItStill()
        {
            var p = new Player();
            p.Go(Down, _ => new Vector2(0.5f, 0.1f), 0.8f);
            Vector2 lo = p.Wand.At, hi = lo;
            for (int i = 0; i < 60; i++)
            {
                p.Go(Down, _ => new Vector2(0.5f, 0.1f), 1f / 60f);
                lo = Vector2.Min(lo, p.Wand.At);
                hi = Vector2.Max(hi, p.Wand.At);
            }
            Assert.Less((hi - lo).magnitude, 16f);
        }

        [Test] public void EitherHand_DrawsSigns()
        {
            foreach (int hand in new[] { 0, 1 })
            {
                var p = new Player();
                System.Func<float, Vector2> way = t => new Vector2(-0.4f + 0.8f * Mathf.SmoothStep(0, 1, (t - 0.4f) / 0.3f), 0.1f);
                p.Go(hand == 0 ? way : Down, hand == 1 ? way : DownRight, 1.2f);
                Assert.AreEqual(1, p.Reads.Count);
                Assert.AreEqual(Sign.Dash, p.Reads[0].read.Sign);
                Assert.AreEqual(hand, p.Reads[0].hand);
                Assert.AreEqual(hand, p.Wand.Hand);
            }
        }

        [Test] public void BothArmsUp_AndDownAgain()
        {
            var p = new Player();
            p.Go(_ => new Vector2(-0.3f, 0.1f), _ => new Vector2(0.3f, 0.1f), 0.4f);
            Assert.IsFalse(p.Wand.BothUp);
            p.Go(_ => new Vector2(-0.4f, 0.95f), _ => new Vector2(0.4f, 0.95f), 0.4f);
            Assert.IsTrue(p.Wand.BothUp);
            p.Go(_ => new Vector2(-0.4f, 0.95f), _ => new Vector2(0.4f, 0f), 0.4f);
            Assert.IsFalse(p.Wand.BothUp);
        }

        [Test] public void Progress_KeepsBells_AndOpensTheNextNight()
        {
            var p = ZanaProgress.Load("");
            Assert.AreEqual(1, p.Open);
            p.Win(1, 2);
            p.Win(1, 1);
            p.Win(3, 3);
            p.Known = 5;
            p.Two = true;
            p.Freed = 41;
            Assert.AreEqual(2, p.Open, "a night not open yet can't be won");
            Assert.AreEqual(2, p.Bells(1), "the best stays");
            var q = ZanaProgress.Load(p.Save());
            Assert.AreEqual((2, 2, 5, true, 41), (q.Open, q.Bells(1), q.Known, q.Two, q.Freed));
            Assert.AreEqual(1, ZanaProgress.Load("s1;55;;").Open);
        }
    }
}
