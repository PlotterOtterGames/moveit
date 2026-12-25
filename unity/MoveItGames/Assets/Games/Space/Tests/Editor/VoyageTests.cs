using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Space.Tests
{
    /// <summary>The galaxy and the ways through it: no two journeys are the same, every planet can be found, whoever plays; nobody is ever lost, stuck or thrown about.</summary>
    public class VoyageTests
    {
        const float Dt = 1f / 60f;
        static readonly Galaxy G = new Galaxy();
        static readonly byte[] Maps = Grounds.Maps;
        static readonly Dictionary<int, Ground> Made = new Dictionary<int, Ground>();

        static Ground Of(Planet p) => Made.TryGetValue(p.Id, out var g) ? g : Made[p.Id] = new Ground(p.World, Maps);

        static Voyage In(int system, Func<int, bool> found = null, Func<int, bool> whole = null)
        {
            var v = new Voyage(G.All[system], Of, found ?? (_ => false), G, whole);
            foreach (var s in v.Stops)
                foreach (var o in Growth.On(s.Ground))
                {
                    float wide = Growth.Solid(o.What) * o.Size;
                    if (wide > 0f) s.Him.Solids.Add((o.Up, wide, o.Altitude + Growth.Tall(o.What) * o.Size));
                }
            return v;
        }

        [Test]
        public void TheGalaxy_IsTheSameEveryTime_HangsTogether_AndItsPlanetsLieWideApart()
        {
            var again = new Galaxy();
            Assert.AreEqual(Galaxy.Systems, G.All.Count);
            Console.WriteLine($"{G.Planets.Count} planets: " + string.Join(", ", G.Planets.GroupBy(p => p.World.Kind).OrderByDescending(k => k.Count()).Select(k => $"{k.Key} {k.Count()}")));
            Assert.That(G.Planets.Count, Is.InRange(300, 380));
            for (int i = 0; i < G.Planets.Count; i++) Assert.Less((G.Planets[i].At - again.Planets[i].At).magnitude, 1e-4f);
            Assert.AreEqual(PlanetKind.Home, G.All[G.Home].Planets[0].World.Kind);
            int at = G.Home, seen = 1;
            var done = new HashSet<int> { at };
            while ((at = G.Nearest(at, s => !done.Contains(s.Id))) >= 0) { done.Add(at); seen++; }
            Assert.AreEqual(Galaxy.Systems, seen, "every system is reached");
            float least = float.MaxValue, most = 0f, lone = float.MaxValue, close = 9f;
            foreach (var s in G.All)
            {
                foreach (var p in s.Planets)
                {
                    float near = s.Planets.Where(o => o != p).Min(o => (o.At - p.At).magnitude - o.Radius - p.Radius);
                    if (p.Index == s.Lone) { lone = Mathf.Min(lone, near); continue; }
                    least = Mathf.Min(least, near);
                    most = Mathf.Max(most, near);
                    Assert.Greater(p.At.magnitude - p.Radius - s.StarRadius, 50f, "in the star");
                }
                foreach (int a in s.Links)
                {
                    Assert.Less((G.Toward(s.Id, a) + G.Toward(a, s.Id)).magnitude, 1e-4f, "the way there is the way back");
                    foreach (int b in s.Links) if (a != b) close = Mathf.Min(close, Voyage.Angle(G.Toward(s.Id, a), G.Toward(s.Id, b)));
                }
            }
            Console.WriteLine($"to the next planet: {least:0} .. {most:0} m of space, the lone ones {lone:0} at least; {G.All.Average(s => s.Links.Count):0.0} stars to fly to from each, {close * 57.3f:0} degrees apart at least");
            Assert.Greater(least, 70f);
            Assert.Greater(lone, 190f);
        }

        [Test]
        public void ArmsHanging_AnywhereInSpace_HeEndsOnHisFeet_OnAPlanet()
        {
            var rng = new System.Random(4);
            float R() => (float)rng.NextDouble() * 2f - 1f;
            float worst = 0f, sum = 0f;
            const int all = 160;
            for (int k = 0; k < all; k++)
            {
                var v = In(new[] { G.Home, 3, 17, 40 }[k % 4]);
                if (k % 8 == 7) { v.Arrive(Vector3.right, Vector3.up); }
                else
                v.Stand(0, new Vector3(R(), R(), R()).normalized, Vector3.right);
                // up and out, some wild flying, then nothing any more
                float t = 0f;
                float roll = R(), climb = R();
                for (; t < 5f + 6f * Mathf.Abs(R()); t += Dt) v.Step(Dt, new Moves { Wings = true, Climb = t < 4f ? 1f : climb, Roll = t < 4f ? 0f : roll });
                if (v.Place == Place.Warp) continue;      // (off to another star)
                float falls = 0f;
                while (falls < 30f && !(v.Place == Place.Planet && v.Him.Going == Going.Foot)) { v.Step(Dt, default); falls += Dt; }
                Assert.Less(falls, 30f, $"still falling ({k})");
                Assert.AreEqual(1f, Vector3.Dot(v.Up, (v.At - v.Stop.At).normalized), 1e-3f, "his head away from the planet");
                worst = Mathf.Max(worst, falls);
                sum += falls;
            }
            Console.WriteLine($"on his feet after {sum / all:0.0} s, at most {worst:0.0} s");
            Assert.Less(worst, 16f);
        }

        [Test]
        public void ArmsSimplyHeldOut_ComeRoundToEverythingNew_WithoutBeingLed()
        {
            float worst = 0f, sum = 0f;
            int all = 0, found = 0, planets = 0, journeys = 0;
            for (int system = 0; system < Galaxy.Systems; system += 5)
                for (int k = 0; k < 2; k++)
                {
                    var v = In(system);
                    var rng = new System.Random(system * 7 + k);
                    v.Stand(k % v.Stops.Count, new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).normalized, Vector3.right);
                    float t = 0f, since = 0f;
                    for (; t < 150f && !v.Gone && v.Place != Place.Warp; t += Dt)
                    {
                        v.Step(Dt, new Moves { Wings = true });
                        since += Dt;
                        foreach (var e in v.Events) if (e.what == Happens.Found) { worst = Mathf.Max(worst, since); sum += since; since = 0f; all++; }
                    }
                    journeys++;
                    found += v.Stops.Count - v.Left;
                    planets += v.Stops.Count;
                    Assert.Greater(v.Stops.Count - v.Left, 1, $"system {system}: nowhere in {t:0} s");
                }
            Console.WriteLine($"arms only held out: something new every {sum / all:0} s, at most {worst:0}; {found} of {planets} planets before he drifted off to another star, or in two minutes and a half");
        }

        [Test]
        public void WhateverTheArmsDo_HeNeverJumpsAbout_AndNeverSinksIn()
        {
            var rng = new System.Random(9);
            float R() => (float)rng.NextDouble() * 2f - 1f;
            float jerk = 0f, turned = 0f;
            int caught = 0, left = 0, launched = 0, away = 0;
            foreach (int system in new[] { G.Home, 8, 25, 41, 1, 5 })
            {
                var v = In(system);
                v.Stand(0, Vector3.up, Vector3.right);
                var was = v.At;
                var up = v.Up;
                var m = default(Moves);
                for (int i = 0; i < 60 * 240; i++)
                {
                    if (i % 50 == 0) m = new Moves { Wings = R() > -0.1f, Roll = R(), Climb = 0.3f + R(), Run = Mathf.Abs(R()), Turn = R() };
                    m.Jump = rng.Next(90) == 0;
                    if (v.Gone)
                    {
                        away++;
                        var n = In(v.Toward);
                        n.Arrive(v.Heading, v.Up);
                        v = n;
                        was = v.At;
                        up = v.Up;
                    }
                    v.Step(Dt, m);
                    foreach (var e in v.Events) { if (e.what == Happens.Caught) caught++; if (e.what == Happens.Left) left++; if (e.what == Happens.Launched) launched++; }
                    float moved = (v.At - was).magnitude, may = v.Place == Place.Launch ? 420f : v.Place == Place.Warp ? 960f : 162f;
                    Assert.IsFalse(float.IsNaN(moved), "nowhere");
                    jerk = Mathf.Max(jerk, moved / Dt / may);
                    turned = Mathf.Max(turned, Globe.Between(up, v.Up) / Dt);
                    Assert.Less(moved, may * Dt + 0.35f, $"{v.Place} {string.Join(" ", v.Events)}");
                    foreach (var s in v.Stops)
                        Assert.Greater((v.At - s.At).magnitude - s.Radius, -1.2f, "in the ground");
                    Assert.AreEqual(0f, Vector3.Dot(v.Up, v.Ahead), 0.02f);
                    was = v.At;
                    up = v.Up;
                }
            }
            Console.WriteLine($"caught {caught}, left {left}, launched {launched} times, {away} times to another star; at most {jerk:0.00} of the pace allowed; his up turns at most {turned:0.0} rad/s");
            Assert.Greater(caught, 3);
            Assert.Greater(left, 3);
        }

        static float Whole(Voyage v, Pilot p, float most, List<int> order = null)
        {
            float t = 0f;
            for (; t < most && v.Left > 0 && v.Place != Place.Warp && !v.Gone; t += Dt)
            {
                v.Step(Dt, p.Step(Dt, v));
                if (order != null) foreach (var e in v.Events) if (e.what == Happens.Found) order.Add(e.stop);
            }
            return t;
        }

        [Test]
        public void NoTwoJourneysAreTheSame()
        {
            foreach (int system in new[] { G.Home, 12, 33 })
            {
                var orders = new Dictionary<string, int>();
                var first = new Dictionary<int, int>();
                const int all = 24;
                for (int k = 0; k < all; k++)
                {
                    var v = In(system);
                    v.Stand(0, Vector3.up, Vector3.right);
                    var order = new List<int>();
                    Whole(v, new Pilot(Pilot.Kind.Curious, 0.3f, 0.2f, k + 1) { Stays = 4f }, 400f, order);
                    string way = string.Join("", order);
                    orders[way] = orders.TryGetValue(way, out int n) ? n + 1 : 1;
                    if (order.Count > 0) first[order[0]] = first.TryGetValue(order[0], out int f) ? f + 1 : 1;
                }
                Console.WriteLine($"system {system}, {G.All[system].Planets.Count} planets: {orders.Count} different ways round it in {all} journeys; first to " + string.Join(", ", first.Select(f => $"{f.Key}: {f.Value}")));
                int could = 1;
                for (int i = 2; i < G.All[system].Planets.Count; i++) could *= i;
                Assert.Greater(orders.Count, Mathf.Min(all, could) * 0.45f);
                Assert.Greater(first.Count, 1);
            }
        }

        [Test]
        public void WhoeverPlays_FindsWhatIsThere()
        {
            foreach (var (who, late, sloppy) in new[] { ("a grown-up", 0.25f, 0.2f), ("a child", 0.5f, 0.45f) })
            {
                float time = 0f, slowest = 0f;
                int planets = 0, missing = 0;
                for (int system = 0; system < Galaxy.Systems; system += 6)
                {
                    var v = In(system);
                    v.Arrive(Vector3.forward, Vector3.up);
                    var p = new Pilot(Pilot.Kind.Curious, late, sloppy, system);
                    while (v.Place == Place.Warp) { v.Step(Dt, default); time += Dt; }
                    float t = Whole(v, p, 600f);
                    missing += v.Left;
                    planets += v.Stops.Count - v.Left;
                    time += t;
                    slowest = Mathf.Max(slowest, t / v.Stops.Count);
                }
                Console.WriteLine($"{who}: {time / planets:0.0} s a planet, at most {slowest:0.0} in a system, {missing} not found; the whole galaxy {(time / planets * G.Planets.Count + Galaxy.Systems * 8f) / 3600f:0.0} h");
                Assert.LessOrEqual(missing, late > 0.4f ? 2 : 0, who);
                Assert.Less(slowest, 60f, who);
            }
            // a small child who does now this, now that, wherever that takes him
            int most = 0, least = 99, sum = 0, went = 0;
            for (int k = 0; k < 8; k++)
            {
                int found = 0;
                var v = In(G.Home);
                v.Stand(0, Vector3.up, Vector3.right);
                var p = new Pilot(Pilot.Kind.Aimless, 0.5f, 0.5f, k + 3);
                for (float t = 0f; t < 300f; t += Dt)
                {
                    if (v.Gone) { var n = In(v.Toward); n.Arrive(v.Heading, v.Up); v = n; went++; }
                    v.Step(Dt, p.Step(Dt, v));
                    foreach (var e in v.Events) if (e.what == Happens.Found) found++;
                }
                most = Mathf.Max(most, found);
                least = Mathf.Min(least, found);
                sum += found;
            }
            Console.WriteLine($"a small child, now this, now that, five minutes: {sum / 8f:0.0} planets ({least} .. {most}), {went} times to another star in 8 journeys");
            Assert.GreaterOrEqual(least, 1);
            Assert.Greater(sum, 16);
        }

        [Test]
        public void EveryStarInTheSky_CanBeFlownTo_AndBack()
        {
            int all = 0;
            float slowest = 0f;
            for (int system = 0; system < Galaxy.Systems; system += 9)
                foreach (int to in G.All[system].Links)
                {
                    var v = In(system);
                    v.Stand(0, Vector3.up, Vector3.right);
                    var way = G.Toward(system, to);
                    float t = 0f;
                    for (; t < 60f && !v.Gone; t += Dt)
                    {
                        float side = Pilot.Side(v.Up, v.Ahead, way);
                        v.Step(Dt, new Moves { Wings = true, Roll = Mathf.Clamp(side * 1.5f, -1f, 1f), Climb = v.Place == Place.Planet ? 1f : Mathf.Clamp(way.y, -1f, 1f) });
                    }
                    Assert.IsTrue(v.Gone, $"from {system} to {to}: still here");
                    Assert.AreEqual(to, v.Toward);
                    slowest = Mathf.Max(slowest, t);
                    all++;
                    // there: slowing down among its planets, clear of them, the star before him
                    var n = In(to);
                    n.Arrive(v.Heading, v.Up);
                    Assert.Less(Voyage.Angle(n.Way, -n.At), 0.2f);
                    for (t = 0f; n.Place == Place.Warp; t += Dt)
                    {
                        n.Step(Dt, default);
                        foreach (var s in n.Stops) Assert.Greater((n.At - s.At).magnitude - s.Radius, 30f, "through a planet");
                    }
                    Assert.AreEqual(Place.Space, n.Place);
                    Assert.IsTrue(n.Doors.Any(d => d.system == system), "one can go back");
                }
            Console.WriteLine($"{all} ways from star to star flown, at most {slowest:0} s from the ground to the next star's light");
        }

        /// <summary>One journey told second by second: TRACE=held|child|curious, TRACE_IN=<system>.</summary>
        [Test, Explicit]
        public void Trace()
        {
            string who = Environment.GetEnvironmentVariable("TRACE") ?? "held";
            int system = int.TryParse(Environment.GetEnvironmentVariable("TRACE_IN"), out int q) ? q : G.Home;
            var v = In(system);
            v.Stand(0, new Vector3(0.3f, 0.2f, 0.5f).normalized, Vector3.right);
            Console.WriteLine($"rim {v.System.Rim:0}, edge {v.System.Edge:0}; " + string.Join("  ", v.Stops.Select((s, i) => $"{i} {s.Planet.World.Kind} {s.At.x:0},{s.At.y:0},{s.At.z:0}")));
            var p = new Pilot(who == "held" ? Pilot.Kind.Held : who == "child" ? Pilot.Kind.Aimless : Pilot.Kind.Curious, 0.4f, who == "held" ? 0f : 0.3f, 3);
            string was = "";
            for (int k = 0; k < 60 * 90; k++)
            {
                v.Step(Dt, p.Step(Dt, v));
                string now = $"{v.Place} {(v.Place == Place.Planet ? v.Here + " " + v.Him.Going : "")}";
                string news = string.Join(" ", v.Events.Where(e => e.what != Happens.Bit).Select(e => $"{e.what} {e.stop}"));
                if (k % 180 == 0 || now != was || news != "") Console.WriteLine($"{k * Dt,5:0.0} {now,-14} at {v.At.magnitude,4:0} high {(v.Place == Place.Planet ? v.Him.Altitude : 0f),3:0} pace {v.Speed,3:0} {news}");
                was = now;
                if (v.Gone) break;
            }
        }

        [Test]
        public void ItsColours_ComeAsFarAsHeHasSeen_AndAllTheWay_WhenHeGoesOn()
        {
            var v = In(G.Home);
            v.Stand(0, Vector3.up, Vector3.right);
            for (float t = 0f; t < 5f; t += Dt) v.Step(Dt, default);
            var s = v.Stop;
            Console.WriteLine($"standing: {s.Seen:0} of {s.Round:0} m");
            Assert.That(s.Seen, Is.InRange(6f, 0.45f * s.Round));
            float was = s.Seen, ran = 0f;
            for (; ran < 30f && !s.Whole; ran += Dt) { v.Step(Dt, new Moves { Run = 1f }); Assert.GreaterOrEqual(s.Seen, was); was = s.Seen; }
            Console.WriteLine($"all of it seen after {ran:0.0} s of running");
            Assert.That(ran, Is.InRange(3f, 14f));
            v = In(G.Home);
            v.Stand(0, Vector3.up, Vector3.right);
            for (float t = 0f; t < 20f && v.Place != Place.Space; t += Dt) v.Step(Dt, new Moves { Wings = true, Climb = 1f });
            for (float t = 0f; t < 4f; t += Dt) v.Step(Dt, new Moves { Wings = true });
            Assert.IsTrue(v.Stops[0].Whole);
        }

        [Test]
        public void WhatIsFound_IsKept_AndTheJourneyGoesOn_TillAllAreFound()
        {
            var p = new GalaxyProgress(G);
            Assert.AreEqual(1, p.Found);
            int at = G.Home, hops = 0, far = 0;
            while (true)
            {
                foreach (var q in G.All[at].Planets) p.Find(q.Id);
                p.System = at;
                var again = new GalaxyProgress(G, p.Save());
                Assert.AreEqual(p.Found, again.Found);
                Assert.AreEqual(at, again.System);
                int next = p.Next(at);
                if (next < 0) break;
                if (!G.All[at].Links.Contains(next)) far++;
                at = next;
                hops++;
            }
            Console.WriteLine($"{hops} journeys through the galaxy, {far} of them farther than to a neighbour; saved in {p.Save().Length} letters");
            Assert.IsTrue(p.All);
            Assert.AreEqual(Galaxy.Systems - 1, hops);
            foreach (string broken in new[] { "", "x", "g2;", "g2;999;zz", "g2;-4;ff", "g1;3;00" }) Assert.GreaterOrEqual(new GalaxyProgress(G, broken).Found, 1);
        }

        [Test]
        public void EveryLaunchStar_StandsDry_InTheOpen_AndFlingsHimClearOfEverything()
        {
            int wet = 0, all = 0, outs = 0;
            float nearest = float.MaxValue, longest = 0f;
            for (int system = 0; system < Galaxy.Systems; system += 3)
                for (int i = 0; i < G.All[system].Planets.Count; i++)
                {
                    var v = In(system);
                    v.Stand(i, Vector3.up, Vector3.right);
                    var s = v.Stop;
                    if (!s.HasStar) continue;
                    all++;
                    if (s.Out >= 0) outs++;
                    if (s.Ground.Water(s.StarUp)) wet++;
                    foreach (var o in s.Him.Solids) Assert.Greater(Globe.Between(o.up, s.StarUp) * s.Radius, o.wide + 0.4f, $"in a tree on {s.Planet.World.Kind}");
                    // he runs to it as soon as the colours reach it
                    v.Stand(i, Globe.Along(s.StarUp, Globe.Side(s.StarUp), 9f / s.Radius), Vector3.right);
                    float t = 0f;
                    for (; t < 40f && v.Place == Place.Planet; t += Dt) v.Step(Dt, s.StarFor < 0f ? default : Pilot.To(v, s.StarUp, 0f));
                    Assert.AreEqual(Place.Launch, v.Place, $"system {system}, planet {i} {s.Planet.World.Kind}: not flung; star for {s.StarFor:0.0}, seen {s.Seen:0} of {s.Round:0}, {(s.StarAt - v.At).magnitude:0.0} m from it, {v.Him.Going} swims {v.Him.Swims}, pace {v.Him.Pace:0.0}");
                    for (t = 0f; v.Place == Place.Launch; t += Dt)
                    {
                        v.Step(Dt, default);
                        if (t < 1f || v.Place != Place.Launch || v.To < 0) continue;
                        nearest = Mathf.Min(nearest, v.At.magnitude - v.System.StarRadius);
                        for (int k = 0; k < v.Stops.Count; k++) if (k != i && k != v.To) nearest = Mathf.Min(nearest, (v.At - v.Stops[k].At).magnitude - v.Stops[k].Radius);
                    }
                    longest = Mathf.Max(longest, t);
                    if (s.Out >= 0) { Assert.IsTrue(v.Gone); Assert.AreEqual(s.Out, v.Toward); continue; }
                    Assert.AreEqual(s.Leads, v.Here);
                    Assert.AreEqual(i, v.Stop.Leads, "and back again");
                }
            Console.WriteLine($"{all} launch stars ({outs} far across the galaxy), {wet} over water; {nearest:0} m past anything on the way, {longest:0.0} s at most");
            Assert.Less(wet, all / 5);
            Assert.Greater(nearest, 8f);
        }
    }
}
