using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Ring.Tests
{
    /// <summary>How a punch feels, in numbers: bigger hits look bigger in every way, and the head turns the way Wii's does.</summary>
    public class RingFeelTests
    {
        [Test]
        public void ABiggerHit_LooksBigger_InEveryWay()
        {
            var sizes = new[] { HitClass.Small, HitClass.Medium, HitClass.Big, HitClass.Counter };
            var damages = new[] { 5f, 6f, 10f, 15f };
            for (int i = 1; i < sizes.Length; i++)
            {
                HitLook a = RingFeel.Of(sizes[i - 1], false, damages[i - 1]), b = RingFeel.Of(sizes[i], false, damages[i]);
                Assert.Greater(b.Burst, a.Burst, $"{sizes[i]} over {sizes[i - 1]}");
                Assert.GreaterOrEqual(b.Streaks, a.Streaks);
                Assert.GreaterOrEqual(b.Sparks, a.Sparks);
                Assert.GreaterOrEqual(b.Drops, a.Drops);
                Assert.Greater(b.Shake, a.Shake);
                Assert.Greater(RingFeel.Squash(sizes[i]), RingFeel.Squash(sizes[i - 1]));
                Assert.Greater(RingFeel.LinesReach(sizes[i]), RingFeel.LinesReach(sizes[i - 1]));
                Assert.Greater(RingFeel.HurtSeconds(sizes[i]), RingFeel.HurtSeconds(sizes[i - 1]));
            }
            Assert.Greater(RingFeel.Of(HitClass.Small, false, 5f).Burst, RingFeel.Of(HitClass.Small, false, 1f).Burst, "a hard straight over a touch");
            Assert.Less(RingFeel.BlockRing, RingFeel.Of(HitClass.Small, false, 5f).Burst, "a block never outshines a hit");
        }

        [Test]
        public void ATap_HardlyShows_ANormalPunchDoes_AFullOneFillsIt()
        {
            // a lone straight, the full second straight of a one-two, a swing: their damage at strengths 0.15, 0.5 and 1
            foreach (float points in new[] { 5f, 10f, 15f })
            {
                HitLook Look(float strength)
                {
                    float damage = points * strength;
                    return RingFeel.Of(RingRules.ClassOf(damage, false, points < 6f), false, damage);
                }
                HitLook tap = Look(0.15f), normal = Look(0.5f), full = Look(1f);
                Assert.Less(tap.Burst, normal.Burst * 0.8f, $"{points}");
                Assert.Less(normal.Burst, full.Burst * 0.85f, $"{points}");
                Assert.Less(tap.Sparks, normal.Sparks);
                Assert.Less(normal.Sparks, full.Sparks);
                Assert.Less(tap.Shake, normal.Shake);
                Assert.Less(normal.Shake, full.Shake);
            }
        }

        [Test]
        public void ThePoseLog_IsOffWithoutItsFile_AndReadsLikeARecording()
        {
            string saves = System.IO.Path.Combine(Application.temporaryCachePath, "ring-poses-test");
            if (System.IO.Directory.Exists(saves)) System.IO.Directory.Delete(saves, true);
            System.IO.Directory.CreateDirectory(saves);
            RingPoses.Start("Arta", saves);
            Assert.IsFalse(RingPoses.On, "nobody said yes here");
            System.IO.File.WriteAllText(System.IO.Path.Combine(saves, RingPoses.Switch), "");
            string folder = System.IO.Path.Combine(saves, RingPoses.FolderName);
            System.IO.Directory.CreateDirectory(folder);
            for (int i = 0; i < 20; i++) System.IO.File.WriteAllText(System.IO.Path.Combine(folder, $"2026-01-01_00-00-{i:00}_old.jsonl"), "{}");
            RingPoses.Start("Arta", saves);
            Assert.IsTrue(RingPoses.On);
            var body = new MoveIt.Motion.Body();
            for (int n = 0; n < 200; n++)
            {
                body.Raw[(int)MoveIt.Motion.Joint.RightWrist] = new Vector3(0.5f + n * 0.001f, 0.6f, 0f);
                body.Visibility[(int)MoveIt.Motion.Joint.RightWrist] = 0.9f;
                RingPoses.Add(body, n / 30f);
            }
            RingPoses.Stop();
            RingPoses.WaitUntilWritten();
            var files = System.IO.Directory.GetFiles(folder);
            Assert.AreEqual(RingPoses.Bouts, files.Length, "only the newest bouts are kept");
            var lines = System.IO.File.ReadAllLines(System.Linq.Enumerable.Single(files, f => f.EndsWith("_Arta.jsonl")));
            Assert.AreEqual(200, lines.Length);
            StringAssert.Contains("\"f\":0.10,", lines[3], "in their order");
            StringAssert.Contains("\"f\":6.63,", lines[199]);
            var k = System.Text.RegularExpressions.Regex.Match(lines[100], "\"k\":\\[([^\\]]*)\\]").Groups[1].Value.Split(',');
            Assert.AreEqual(MoveIt.Motion.Skeleton.JointCount * 4, k.Length);
            float x = float.Parse(k[40], System.Globalization.CultureInfo.InvariantCulture);
            Assert.AreEqual(0.6f, (1f - x) * body.Aspect, 0.001f, "as the protocol has it: from the picture's left");
            System.IO.Directory.Delete(saves, true);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void TheHead_TurnsAwayFromThePunch(int side)
        {
            // in the hit boxer's own frame a right hook (side +1) comes from its left and pushes it to its right (+x)
            var way = RingFight.WayOf(PunchKind.Hook, side);
            Vector3 Looks(PunchKind kind, bool body = false) =>
                Quaternion.Euler(RingFeel.HeadTurn(kind, side, body, 10f)) * Vector3.forward;
            Assert.Greater(Looks(PunchKind.Hook).x * way.x, 0.8f, "a hook turns the face to its far side");
            Assert.Greater(Looks(PunchKind.Straight).x * way.x, 0.5f, "a straight too, less");
            Assert.Greater(Looks(PunchKind.Uppercut).y, 0.7f, "an uppercut throws it up");
            Assert.Less(Looks(PunchKind.Straight, body: true).y, -0.3f, "a body blow bows it");
            var top = Quaternion.Euler(RingFeel.HeadTurn(PunchKind.Hook, side, false, 10f)) * Vector3.up;
            Assert.Greater(Mathf.Sign(way.x) * top.x + Mathf.Abs(top.z), 0.3f, "and tips it over");
        }
    }
}
