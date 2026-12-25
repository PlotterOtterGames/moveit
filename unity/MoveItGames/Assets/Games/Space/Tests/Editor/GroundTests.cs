using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

namespace MoveIt.Games.Space.Tests
{
    /// <summary>The planets' heights, and a few big worlds of every kind to try things on.</summary>
    static class Grounds
    {
        static byte[] _maps;
        internal static byte[] Maps => _maps ??= File.ReadAllBytes(Find("Assets/Games/Space/Art/planet_heights.bytes"));

        static string Find(string path)
        {
            foreach (var from in new[] { "", "unity/MoveItGames/" })
                if (File.Exists(from + path)) return from + path;
            throw new FileNotFoundException(path);
        }

        static readonly (PlanetKind kind, float radius, int seed)[] Worlds =
        {
            (PlanetKind.Home, 112f, 1), (PlanetKind.Candy, 98f, 5), (PlanetKind.Crater, 92f, 3), (PlanetKind.Ocean, 116f, 2), (PlanetKind.Ice, 104f, 4), (PlanetKind.Desert, 108f, 1),
            (PlanetKind.Jungle, 112f, 2), (PlanetKind.Gas, 124f, 3), (PlanetKind.Continents, 118f, 6), (PlanetKind.Ocean, 108f, 9), (PlanetKind.Toxic, 102f, 2), (PlanetKind.Rainbow, 120f, 1),
            (PlanetKind.Continents, 110f, 11), (PlanetKind.Lava, 104f, 3), (PlanetKind.Candy, 96f, 8), (PlanetKind.Ice, 112f, 7), (PlanetKind.Gas, 122f, 12), (PlanetKind.Ocean, 120f, 14),
            (PlanetKind.Desert, 116f, 6), (PlanetKind.Crystal, 102f, 2), (PlanetKind.Crater, 96f, 10), (PlanetKind.Jungle, 116f, 9), (PlanetKind.Crystal, 108f, 5), (PlanetKind.Lava, 114f, 8),
        };

        static readonly Dictionary<int, Ground> Made = new Dictionary<int, Ground>();
        internal static Ground Of(int world)
        {
            if (Made.TryGetValue(world, out var g)) return g;
            var (kind, radius, seed) = Worlds[world];
            return Made[world] = new Ground(new World { Id = world, Kind = kind, Radius = radius, Seed = seed, Look = PlanetLook.Of(kind, seed) }, Maps);
        }
    }

    public class GroundTests
    {
        [Test]
        public void TheGround_IsOneSurface_AcrossTheCubesEdges()
        {
            var rng = new Random(3);
            foreach (int w in new[] { 0, 2, 4, 5, 6, 19 })
            {
                var g = Grounds.Of(w);
                float worst = 0f;
                for (int i = 0; i < 4000; i++)
                {
                    // across an edge: two of the three components almost alike
                    float a = (float)rng.NextDouble() * 2f - 1f, s = rng.Next(2) * 2 - 1;
                    var d = rng.Next(3) switch { 0 => new Vector3(1f, s, a), 1 => new Vector3(a, 1f, s), _ => new Vector3(s, a, 1f) };
                    var side = Globe.Side(d.normalized) * 0.00004f;
                    worst = Mathf.Max(worst, Mathf.Abs(g.Height((d.normalized + side).normalized) - g.Height((d.normalized - side).normalized)));
                }
                Assert.Less(worst, 0.06f, $"{g.World.Kind}: a step at the edge of a face");
                Assert.AreEqual(0f, Enumerable.Range(0, 5).Max(k => (Ground.Direction(k % 6, 40.3f, 77.8f) - Back(k % 6, 40.3f, 77.8f)).magnitude), 1e-4f);
            }
        }

        /// <summary>The hills of every planet of the galaxy: no cliff, no edge a corner of the ball can't follow; a lake lies hardly over the sea.</summary>
        [Test]
        public void TheHills_AreSoft_AndTheWaterLiesLow()
        {
            float steepest = 0f, bend = 0f, lake = 0f, highest = 0f;
            var by = new SortedDictionary<PlanetKind, (float steep, float bend)>();
            foreach (var p in new Galaxy().Planets)
            {
                var g = new Ground(p.World, Grounds.Maps);
                float steep = 0f, sharp = 0f;
                float cell = p.Radius * 1.5708f / (Ground.Steps / Ground.Cell);
                for (int f = 0; f < 6; f++)
                    for (int r = Ground.Cell; r < Ground.Steps; r += Ground.Cell)
                        for (int c = Ground.Cell; c < Ground.Steps; c += Ground.Cell)
                        {
                            float h = g.Corner(f, r, c), a = g.Corner(f, r, c - Ground.Cell), b = g.Corner(f, r, c + Ground.Cell);
                            steep = Mathf.Max(steep, Mathf.Abs(b - h) / cell);
                            sharp = Mathf.Max(sharp, Mathf.Abs(a + b - 2f * h) / cell);
                            highest = Mathf.Max(highest, h / p.Radius);
                            if (g.Water(g.Mirrored(Ground.Direction(f, r, c)))) lake = Mathf.Max(lake, h);
                        }
                steepest = Mathf.Max(steepest, steep);
                bend = Mathf.Max(bend, sharp);
                by.TryGetValue(p.World.Kind, out var was);
                by[p.World.Kind] = (Mathf.Max(was.steep, steep), Mathf.Max(was.bend, sharp));
            }
            Console.WriteLine($"steepest {steepest:0.00}, sharpest bend {bend:0.00}, highest {highest:0.00} of the radius, highest water {lake:0.00} m");
            Console.WriteLine(string.Join("  ", by.Select(k => $"{k.Key} {k.Value.steep:0.00}/{k.Value.bend:0.00}")));
            Assert.Less(steepest, 1.1f);
            Assert.Less(bend, 0.9f);
            Assert.Less(lake, 1f);
        }

        static Vector3 Back(int face, float row, float column)
        {
            Ground.Place(Ground.Direction(face, row, column), out int f, out float r, out float c);
            Assert.AreEqual(face, f);
            return Ground.Direction(f, r, c);
        }
    }
}
