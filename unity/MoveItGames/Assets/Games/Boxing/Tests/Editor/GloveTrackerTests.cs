using System;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace MoveIt.Games.Boxing.Tests
{
    /// <summary>
    /// <see cref="GloveTracker"/> on a hand's samples (m against the shoulders' middle, 30 a second) with the camera's
    /// tremble and the box's pose-model glitches where a guard puts the hands (a wrist pulled down onto its elbow for a few
    /// frames): the guard holds through them, a real lowering is seen within a tenth of a second, a raise at once, a
    /// punch's way out and back moves nothing.
    /// </summary>
    public sealed class GloveTrackerTests
    {
        static Vector2 Noise(Random rng, float size) => new Vector2((float)(rng.NextDouble() - 0.5), (float)(rng.NextDouble() - 0.5)) * (2f * size);

        [Test]
        public void AGuard_HoldsThroughTheModelsCollapses_AndTheGloveDoesntJump()
        {
            var rng = new Random(3);
            var g = new GloveTracker(1);
            var guard = new Vector2(0.1f, 0.12f);
            int faceSamples = 0, n = 0, collapses = 0;
            float biggestStep = 0f;
            var last = g.Target;
            for (int i = 0; i < 600; i++)
            {
                var p = guard + Noise(rng, 0.008f);
                // a collapse onto the elbow for 1-3 samples, about twice a second
                if (i % 15 == 7)
                {
                    collapses++;
                    int len = 1 + rng.Next(3);
                    for (int k = 0; k < len; k++, i++)
                    {
                        g.Sample(new Vector2(0.14f, -0.32f) + Noise(rng, 0.02f), 0.8f, false);
                        n++;
                        if (g.Hold == GloveHold.Face) faceSamples++;
                        biggestStep = Mathf.Max(biggestStep, (g.Target - last).magnitude);
                        last = g.Target;
                    }
                }
                g.Sample(p, 0.95f, false);
                n++;
                if (g.Hold == GloveHold.Face) faceSamples++;
                if (i > 3) biggestStep = Mathf.Max(biggestStep, (g.Target - last).magnitude);
                last = g.Target;
            }
            Console.WriteLine($"{collapses} collapses: face {faceSamples}/{n}, biggest step of the drawn glove {biggestStep:0.000} m, jumps ignored {g.JumpsIgnored}");
            Assert.AreEqual(n, faceSamples, "the guard held all through");
            Assert.Less(biggestStep, 0.03f, "the drawn glove never followed a collapse");
        }

        [Test]
        public void ALongCollapse_MayPass_ButTheWayBackIsNeverHeldUp()
        {
            var g = new GloveTracker(1);
            var guard = new Vector2(0.1f, 0.12f);
            for (int i = 0; i < 10; i++) g.Sample(guard, 0.95f, false);
            for (int k = 0; k < 6; k++) g.Sample(new Vector2(0.14f, -0.32f), 0.8f, false);
            g.Sample(guard, 0.95f, false);
            Assert.AreEqual(GloveHold.Face, g.Hold, "back in the guard at the first sample after it");
            Assert.Less((g.Hand - guard).magnitude, 0.01f);
        }

        [Test]
        public void ARaise_CountsAtOnce_ALowering_WithinATenthOfASecond()
        {
            var g = new GloveTracker(-1);
            for (int i = 0; i < 10; i++) g.Sample(new Vector2(-0.12f, -0.55f), 0.9f, false);
            Assert.AreEqual(GloveHold.Down, g.Hold, "hanging");
            // raised to the face over a fifth of a second
            int raisedAt = -1;
            for (int i = 0; i < 12; i++)
            {
                float u = Mathf.Clamp01(i / 6f);
                var p = Vector2.Lerp(new Vector2(-0.12f, -0.55f), new Vector2(-0.09f, 0.12f), u);
                g.Sample(p, 0.9f, false);
                if (raisedAt < 0 && g.Hold == GloveHold.Face) raisedAt = i;
                if (raisedAt < 0 && p.y >= HeroPose.FaceLow) Assert.Fail($"the hand was in the face's zone at sample {i}, the glove {g.Hold}");
            }
            Assert.GreaterOrEqual(raisedAt, 0, "raised");
            // lowered to the belly
            int loweredAt = -1, zoneAt = -1;
            for (int i = 0; i < 12; i++)
            {
                float u = Mathf.Clamp01(i / 4f);
                var p = Vector2.Lerp(new Vector2(-0.09f, 0.12f), new Vector2(-0.1f, -0.26f), u);
                g.Sample(p, 0.9f, false);
                if (zoneAt < 0 && p.y < HeroPose.FaceLow - g.Margin) zoneAt = i;
                if (loweredAt < 0 && g.Hold == GloveHold.Body) loweredAt = i;
            }
            Console.WriteLine($"raised at sample {raisedAt}; lowered: in the body's zone at {zoneAt}, the hold at {loweredAt}");
            Assert.LessOrEqual(loweredAt - zoneAt, g.LeaveSamples, "the body's hold a few samples after the hand got there");
        }

        [Test]
        public void APunchsWayOutAndBack_MovesNothing_TheHandIsTakenBackAfter()
        {
            var g = new GloveTracker(1);
            for (int i = 0; i < 10; i++) g.Sample(new Vector2(0.09f, 0.14f), 0.9f, false);
            var before = g.Target;
            // out punching: the hand flies all over the picture
            for (int i = 0; i < 12; i++) g.Sample(new Vector2(0.4f * Mathf.Sin(i), -0.5f + 0.1f * i), 0.9f, true);
            Assert.AreEqual(GloveHold.Face, g.Hold, "the hold stays while out");
            Assert.Less((g.Target - before).magnitude, 1e-4f, "the drawn glove too");
            // back from it at the belly: taken as it is, no waiting
            for (int i = 0; i < 4; i++) g.Sample(new Vector2(0.11f, -0.25f), 0.9f, false);
            Assert.AreEqual(GloveHold.Body, g.Hold, "the hand back from its punch at the belly");
        }

        [Test]
        public void AFarJump_IsTheModels_UnlessItStays()
        {
            var g = new GloveTracker(1);
            for (int i = 0; i < 10; i++) g.Sample(new Vector2(0.1f, 0.12f), 0.9f, false);
            // two samples far away (the model's), then back
            g.Sample(new Vector2(0.4f, -0.6f), 0.9f, false);
            g.Sample(new Vector2(0.41f, -0.6f), 0.9f, false);
            g.Sample(new Vector2(0.1f, 0.12f), 0.9f, false);
            Assert.Less((g.Hand - new Vector2(0.1f, 0.12f)).magnitude, 0.01f, "a short jump ignored");
            // the hand really there: taken once it stays
            for (int i = 0; i < 4; i++) g.Sample(new Vector2(0.3f, -0.55f), 0.9f, false);
            Assert.Less((g.Hand - new Vector2(0.3f, -0.55f)).magnitude, 0.01f, "a real move taken");
        }

        [Test]
        public void AnUnsureWrist_KeepsTheGlove()
        {
            var g = new GloveTracker(-1);
            for (int i = 0; i < 6; i++) g.Sample(new Vector2(-0.1f, 0.1f), 0.9f, false);
            for (int i = 0; i < 10; i++) g.Sample(new Vector2(-0.15f, -0.4f), 0.2f, false);
            Assert.AreEqual(GloveHold.Face, g.Hold);
            Assert.Less((g.Hand - new Vector2(-0.1f, 0.1f)).magnitude, 1e-4f);
        }
    }
}
