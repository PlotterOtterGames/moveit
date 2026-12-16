using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Tennis.Tests
{
    public class TennisBallTests
    {
        static (PathPoint bounce, bool net) FirstBounce(BallState b)
        {
            var path = new List<PathPoint>();
            BallPhysics.Predict(b, 0, 6f, path, 1);
            foreach (var p in path)
            {
                if (p.Event == BallEvent.Net) return (p, true);
                if (p.Event == BallEvent.Bounce) return (p, false);
            }
            return (path[path.Count - 1], false);
        }

        [Test]
        public void Aim_LandsOnTheTarget_AndClearsTheNet_ForEveryKindOfShot()
        {
            var froms = new[] { new Vector3(0f, 1f, -12f), new Vector3(3f, 0.6f, -10f), new Vector3(-1.5f, 2.6f, -3.6f), new Vector3(1f, 3f, 12.4f) };
            var shots = new[] { (13f, 0.15f, 0.45f), (20f, 0.75f, 0.9f), (11f, -0.7f, 0.25f), (9.5f, 0.3f, 3f), (24f, 0.1f, 0.1f) };
            int checks = 0;
            foreach (var from in froms)
            foreach (var (speed, spin, clearance) in shots)
            foreach (float tx in new[] { -4.5f, 0f, 4.5f })
            {
                float side = from.z < 0f ? 1f : -1f;
                var target = new Vector3(tx, 0f, side * 8.5f);
                var v = BallPhysics.Aim(from, target, speed, spin, clearance, out float t);
                var (bounce, net) = FirstBounce(new BallState(from, v, spin));
                Assert.IsFalse(net, $"from {from} at {speed} m/s, spin {spin}: into the net");
                float miss = Vector2.Distance(new Vector2(bounce.Ball.Position.x, bounce.Ball.Position.z), new Vector2(target.x, target.z));
                Assert.Less(miss, 0.12f, $"from {from} at {speed} m/s, spin {spin}: lands {miss:0.00} m off");
                Assert.AreEqual(t, (float)bounce.Time, 0.03f, "the flight time it reports");
                checks++;
            }
            Assert.AreEqual(60, checks);
        }

        /// <summary>The rally's pace (<see cref="BallState.Pace"/>): below 1 a ball flies the arc it would at pace 1 (as
        /// high, both bounces in the same spots, as high after the bounce), only slower: its times divided by the pace. Above
        /// 1 it is hit that much harder: aimed at the same spot it gets there sooner and lower.</summary>
        [Test]
        public void APacedBall_BelowOne_FliesTheSameArcSlower_AboveOne_IsHitHarder()
        {
            var from = new Vector3(1f, 1f, -12f);
            var target = new Vector3(-2f, 0f, 9f);
            foreach (float spin in new[] { 0.15f, 0.75f, -0.7f })
            {
                List<PathPoint> Fly(Vector3 v, float pace)
                {
                    var path = new List<PathPoint>();
                    BallPhysics.Predict(new BallState(from, v * Mathf.Min(1f, pace), spin, pace), 0, 12f, path, 2);
                    return path;
                }
                float Apex(List<PathPoint> path, int after) => path.FindAll(p => p.Time > (after == 0 ? -1 : path.Find(q => q.Event == BallEvent.Bounce).Time))
                                                                   .ConvertAll(p => p.Ball.Position.y).Max();
                var v = BallPhysics.Aim(from, target, 18f, spin, 0.45f, out _);
                var normal = Fly(v, 1f);
                var b1 = normal.FindAll(p => p.Event == BallEvent.Bounce);
                Assert.AreEqual(2, b1.Count);
                foreach (float pace in new[] { 0.6f, 0.85f })
                {
                    var paced = Fly(v, pace);
                    var b2 = paced.FindAll(p => p.Event == BallEvent.Bounce);
                    Assert.AreEqual(2, b2.Count, $"pace {pace}, spin {spin}: two bounces");
                    for (int i = 0; i < 2; i++)
                    {
                        Assert.Less(Vector3.Distance(b1[i].Ball.Position, b2[i].Ball.Position), 0.08f, $"pace {pace}, spin {spin}: bounce {i + 1} in the same spot");
                        Assert.AreEqual(b1[i].Time / pace, b2[i].Time, 0.03, $"pace {pace}: as much later as the pace says");
                    }
                    Assert.AreEqual(Apex(normal, 0), Apex(paced, 0), 0.03f, $"pace {pace}, spin {spin}: as high");
                    Assert.AreEqual(Apex(normal, 1), Apex(paced, 1), 0.03f, $"pace {pace}, spin {spin}: as high after the bounce");
                }
                // above 1: hit harder at the same spot
                var harder = BallPhysics.Aim(from, target, 18f * 1.3f, spin, 0.45f, out float t13);
                BallPhysics.Aim(from, target, 18f, spin, 0.45f, out float t1);
                var quick = Fly(harder, 1.3f);
                var landed = quick.Find(p => p.Event == BallEvent.Bounce).Ball.Position;
                Assert.Less(Vector2.Distance(new Vector2(landed.x, landed.z), new Vector2(target.x, target.z)), 0.12f, $"spin {spin}: hit harder, still on the spot");
                Assert.Less(t13, t1 * 0.85f, $"spin {spin}: sooner ({t13:0.00} s against {t1:0.00})");
                Assert.Less(Apex(quick, 0), Apex(normal, 0) - 0.3f, $"spin {spin}: lower");
            }
        }

        /// <summary>Wii Sports' flight (<see cref="BallPhysics"/>): the drag slows a ball on its way; topspin's push builds
        /// up only as the ball nears the net (beside the hitter a topspin ball flies like a flat one) and dips it after
        /// the net (aimed at the same spot it crosses the net higher); a slice skids on lower.</summary>
        [Test]
        public void WiisFlight_DragSlows_TopspinDipsPastTheNet_SliceSkids()
        {
            var from = new Vector3(0f, 1f, -12f);
            var target = new Vector3(0f, 0f, 9.5f);
            (List<PathPoint> path, float netY) Shot(float spin)
            {
                var v = BallPhysics.Aim(from, target, 22f, spin, -11f, out _);
                var path = new List<PathPoint>();
                BallPhysics.Predict(new BallState(from, v, spin), 0, 6f, path, 1);
                float netY = path.Find(p => p.Ball.Position.z >= 0f).Ball.Position.y;
                return (path, netY);
            }
            var (flat, flatNet) = Shot(0f);
            var (top, topNet) = Shot(0.8f);
            var (slice, sliceNet) = Shot(-0.8f);
            var launch = flat[0].Ball.Velocity;
            var landing = flat.Find(p => p.Event == BallEvent.Bounce);
            var before = flat[flat.IndexOf(landing) - 1].Ball.Velocity;
            Assert.Less(new Vector2(before.x, before.z).magnitude, 0.8f * new Vector2(launch.x, launch.z).magnitude, "the drag slows it on its way");
            Assert.Greater(topNet, flatNet + 0.2f, $"topspin crosses the net higher and dips after it ({topNet:0.00} m against {flatNet:0.00})");
            Assert.Less(sliceNet, flatNet, $"a slice stays lower ({sliceNet:0.00} m)");
            // beside the hitter topspin's push has hardly begun: the two balls' first 0.15 s are alike
            var tv = BallPhysics.Aim(from, target, 22f, 0f, -11f, out _);
            var a = new BallState(from, tv, 0f);
            var b = new BallState(from, tv, 0.8f);
            for (int i = 0; i < 18; i++)
            {
                BallPhysics.Advance(ref a, BallPhysics.Step);
                BallPhysics.Advance(ref b, BallPhysics.Step);
            }
            Assert.Less(Vector3.Distance(a.Position, b.Position), 0.03f, "no curve beside the hitter");
        }

        /// <summary>A bounce keeps <see cref="BallPhysics.Restitution"/> of the fall and loses at most
        /// <see cref="BallPhysics.Friction"/> of it off its speed along the court (Wii's model): the ball comes on.</summary>
        [Test]
        public void TheBounce_KeepsMostOfTheFall_AndComesOn()
        {
            var b = new BallState(new Vector3(0f, 0.05f, 5f), new Vector3(0f, -6f, 12f), 0f);
            BallEvent e = BallEvent.None;
            for (int i = 0; i < 10 && e != BallEvent.Bounce; i++) e = BallPhysics.Advance(ref b, BallPhysics.Step);
            Assert.AreEqual(BallEvent.Bounce, e);
            Assert.AreEqual(6f * BallPhysics.Restitution, b.Velocity.y, 0.15f, "up again at the restitution's share of the fall");
            Assert.Greater(b.Velocity.z, 12f - BallPhysics.Friction * 6.2f - 0.1f, "friction takes at most a fifth of the fall's speed");
            Assert.Less(b.Velocity.z, 12f, "but some");
        }

        [Test]
        public void IntoTheNet_HitsTheNet()
        {
            var from = new Vector3(0f, 1f, 11f);
            var (_, net) = FirstBounce(new BallState(from, BallPhysics.IntoTheNet(from, new Vector3(1f, 0f, -9f), 15f)));
            Assert.IsTrue(net);
        }

        [Test]
        public void Slice_StaysLow_Topspin_KicksUpAndOn()
        {
            float ApexAfterBounce(float spin)
            {
                var from = new Vector3(0f, 1f, -11f);
                var v = BallPhysics.Aim(from, new Vector3(0f, 0f, 8f), 14f, spin, 0.4f, out _);
                var path = new List<PathPoint>();
                BallPhysics.Predict(new BallState(from, v, spin), 0, 6f, path, 2);
                float apex = 0f;
                bool bounced = false;
                foreach (var p in path)
                {
                    if (p.Event == BallEvent.Bounce) bounced = true;
                    else if (bounced) apex = Mathf.Max(apex, p.Ball.Position.y);
                }
                return apex;
            }
            float slice = ApexAfterBounce(-0.7f), flat = ApexAfterBounce(0.15f);
            Assert.Less(slice, flat, $"slice bounces lower ({slice:0.00} m vs {flat:0.00} m)");
        }

        [Test]
        public void Lines_CountAsIn_ServiceBoxes_AreDiagonal()
        {
            Assert.IsTrue(Court.InCourt(new Vector3(Court.HalfWidth, 0f, -Court.HalfLength), 0), "on the corner lines");
            Assert.IsTrue(Court.InCourt(new Vector3(Court.SinglesHalfWidth + 0.5f, 0f, -5f), 0), "doubles: the alley is in");
            Assert.IsFalse(Court.InCourt(new Vector3(Court.HalfWidth + 0.2f, 0f, -5f), 0), "wide");
            Assert.IsTrue(Court.InCourt(new Vector3(Court.SinglesHalfWidth, 0f, -Court.HalfLength), 0, doubles: false), "singles: on the lines");
            Assert.IsFalse(Court.InCourt(new Vector3(Court.SinglesHalfWidth + 0.5f, 0f, -5f), 0, doubles: false), "singles: the alley is out");
            Assert.IsFalse(Court.InCourt(new Vector3(0f, 0f, -Court.HalfLength - 0.2f), 0), "long");
            Assert.IsFalse(Court.InCourt(new Vector3(0f, 0f, 3f), 0), "the other half");
            // team 0's deuce box is on its right (+x), the advantage box on its left
            Assert.IsTrue(Court.InServiceBox(new Vector3(2f, 0f, -5f), 0, deuceCourt: true));
            Assert.IsFalse(Court.InServiceBox(new Vector3(-2f, 0f, -5f), 0, deuceCourt: true));
            Assert.IsTrue(Court.InServiceBox(new Vector3(-2f, 0f, -5f), 0, deuceCourt: false));
            Assert.IsFalse(Court.InServiceBox(new Vector3(2f, 0f, -7f), 0, deuceCourt: true), "past the service line");
            // team 1 faces the other way: its right is -x
            Assert.IsTrue(Court.InServiceBox(new Vector3(-2f, 0f, 5f), 1, deuceCourt: true));
        }
    }
}
