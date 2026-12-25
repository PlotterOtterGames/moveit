using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Fairy.Tests
{
    /// <summary>Signs swished by simulated hands: careful, quick, a child's, a small child's.</summary>
    public class SignReaderTests
    {
        static readonly Sign[] Signs = (Sign[])Enum.GetValues(typeof(Sign));

        static List<SignRead> Run(SignReader r, List<(double t, Vector2 p)> seen)
        {
            var o = new List<SignRead>();
            foreach (var (t, p) in seen) if (r.Sample(t, p, out var read)) o.Add(read);
            return o;
        }

        /// <summary>One sign from a rest, only it worn (alone) or all of them: how often it's read, how often another one, and how long after the hand's end.</summary>
        static (float right, float wrong, float late, string table) From(Drawer d, bool alone, int many = 150, float rate = 30f)
        {
            int right = 0, wrong = 0, all = 0;
            var late = new List<double>();
            string table = "";
            foreach (var s in Signs)
            {
                int r1 = 0;
                var got = new Dictionary<Sign, int>();
                for (int i = 0; i < many; i++)
                {
                    d.Rate = rate;
                    var h = new SignDrawer(d, i * 31 + (int)s * 1000);
                    h.Rest(0.4f);
                    var (_, to) = h.Draw(s);
                    h.Rest(0.8f);
                    var reads = Run(new SignReader { Wanted = alone ? SignReader.Bit(s) : 63 }, h.Camera());
                    all++;
                    if (reads.Count > 0 && reads[0].Sign == s) { right++; r1++; late.Add(reads[0].Time - to); }
                    else if (reads.Count > 0) { wrong++; got[reads[0].Sign] = got.TryGetValue(reads[0].Sign, out int n) ? n + 1 : 1; }
                }
                table += $"  {s} {100 * r1 / many}%" + (got.Count > 0 ? "(" + string.Join(" ", got.OrderByDescending(q => q.Value).Select(q => $"{q.Key} {100 * q.Value / many}")) + ")" : "");
            }
            late.Sort();
            d.Rate = 30f;
            return ((float)right / all, (float)wrong / all, late.Count > 0 ? (float)late[late.Count / 2] : 9f, table);
        }

        [Test] public void OneSign_FromARest_IsRead()
        {
            foreach (var d in Drawer.All)
            {
                var (right, wrong, late, table) = From(d, true);
                var b = From(d, false);
                Console.WriteLine($"  {d.Name,-12} only it worn: {right:P0} read, {late * 1000:0} ms after its end {table}");
                Console.WriteLine($"  {"",-12} all worn:     {b.right:P0} read, {b.wrong:P0} as another, {b.late * 1000:0} ms {b.table}");
                bool small = d == Drawer.Small5;
                Assert.Greater(right, small ? 0.86f : 0.93f, d.Name);
                Assert.Greater(b.right, small ? 0.74f : 0.86f, d.Name + ", all worn");
                Assert.Less(b.wrong, small ? 0.20f : 0.10f, d.Name + ", as another");
                Assert.Less(late, 0.12f, d.Name + ": late");
            }
        }

        [Test] public void AtHalfTheSamples_TwoPlayers()
        {
            foreach (var d in new[] { Drawer.Adult, Drawer.Child })
            {
                var (right, _, late, table) = From(d, true, 100, 16f);
                Console.WriteLine($"  {d.Name,-12} 16 a second: {right:P0} read, {late * 1000:0} ms {table}");
                Assert.Greater(right, 0.85f, d.Name);
            }
        }

        /// <summary>Signs one after another with only the way between them, three kinds worn at a time, as in a wave.</summary>
        [Test] public void OneAfterAnother_AsInAWave()
        {
            foreach (var d in Drawer.All)
            {
                int right = 0, other = 0, missed = 0;
                double seconds = 0;
                for (int run = 0; run < 40; run++)
                {
                    var q = new System.Random(run);
                    var h = new SignDrawer(d, run * 77 + 5);
                    h.Rest(0.3f);
                    var plan = new List<(double from, double to, Sign s, int worn)>();
                    for (int i = 0; i < 10; i++)
                    {
                        var s = Signs[q.Next(Signs.Length)];
                        int worn = SignReader.Bit(s) | SignReader.Bit(Signs[q.Next(6)]) | SignReader.Bit(Signs[q.Next(6)]);
                        var (from, to) = h.Draw(s, 0.28f + 0.2f * (float)q.NextDouble());
                        plan.Add((from, to, s, worn));
                        h.Rest(0.05f + 0.25f * (float)q.NextDouble());
                    }
                    h.Rest(0.6f);
                    seconds += h.Now;
                    var r = new SignReader();
                    int at = 0;
                    var got = new bool[10];
                    foreach (var (t, p) in h.Camera())
                    {
                        while (at < 9 && t > plan[at + 1].from) at++;
                        r.Wanted = plan[at].worn;
                        if (!r.Sample(t, p, out var read)) continue;
                        if (read.Sign == plan[at].s) got[at] = true;
                        else other++;
                    }
                    foreach (bool g in got) if (g) right++; else missed++;
                }
                Console.WriteLine($"  {d.Name,-12} {right / 4f:0}% read, {other / 4f:0}% others hit on the way, {60 * right / seconds:0} signs a minute");
                Assert.Greater(right, d == Drawer.Small5 ? 270 : 330, d.Name);
            }
        }

        [Test] public void ARestingHand_AndSmallMoves_AreNoSign()
        {
            int reads = 0;
            for (int i = 0; i < 40; i++)
            {
                var h = new SignDrawer(Drawer.Small5, i);
                var q = new System.Random(i);
                for (int k = 0; k < 10; k++)
                {
                    h.Rest(0.6f);
                    h.MoveTo(h.At + new Vector2((float)q.NextDouble() - 0.5f, (float)q.NextDouble() - 0.5f) * 0.3f, 0.3f);
                }
                reads += Run(new SignReader(), h.Camera()).Count;
            }
            Console.WriteLine($"  {reads} signs in {40 * 9 / 60f:0} minutes of a hand that only fidgets");
            Assert.Less(reads, 25);
        }

        [Test] public void Scrubbing_EachWayCounts()
        {
            foreach (var s in new[] { Sign.Dash, Sign.Bar })
            {
                var h = new SignDrawer(Drawer.Child, 3);
                h.Rest(0.3f);
                var d = s == Sign.Dash ? Vector2.right : Vector2.up;
                for (int i = 0; i < 6; i++) h.MoveTo(h.At + d * (i % 2 == 0 ? 0.8f : -0.8f), 0.25f);
                h.Rest(0.3f);
                int n = Run(new SignReader { Wanted = SignReader.Bit(s) }, h.Camera()).Count;
                Assert.GreaterOrEqual(n, 5, s.ToString());
                Assert.LessOrEqual(n, 7, s.ToString());
            }
        }
    }
}
