using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MoveIt.Games.Space.Tests
{
    public sealed class GrowthTests
    {
        /// <summary>Every planet of the galaxy: one or two kinds of things and never more than thirty, none in the water, none in another, each with its whole foot in the ground.</summary>
        [Test]
        public void EveryPlanet_HasAFewThings_StandingAsTheyShould()
        {
            var galaxy = new Galaxy();
            var by = new Dictionary<PlanetKind, List<int>>();
            var models = new HashSet<string>();
            foreach (var p in galaxy.Planets)
            {
                var w = p.World;
                var g = new Ground(w, Grounds.Maps);
                var all = Growth.On(g);
                bool bare = w.Kind is PlanetKind.Gas or PlanetKind.Rainbow;
                if (!by.TryGetValue(w.Kind, out var l)) by[w.Kind] = l = new List<int>();
                l.Add(all.Count);
                Assert.LessOrEqual(all.Count, 30);
                if (bare) { Assert.AreEqual(0, all.Count); continue; }
                Assert.GreaterOrEqual(all.Count, 4, $"{p.Id} {w.Kind} {w.Radius:0} m");
                Assert.LessOrEqual(all.Select(o => o.What).Distinct().Count(), 2);
                for (int i = 0; i < all.Count; i++)
                {
                    var o = all[i];
                    models.Add(o.What);
                    Assert.IsFalse(g.Water(o.Up), $"{p.Id} {o.What} in the water");
                    float foot = Growth.Solid(o.What) * o.Size;
                    for (int k = 0; k < 8; k++)
                    {
                        // the model's foot goes 0.4 of its size down: the ground must be higher than that all round it
                        var edge = Globe.Along(o.Up, Globe.Turned(Globe.Side(o.Up), o.Up, k * 0.785f), foot / w.Radius);
                        float ground = (w.Radius + g.Height(edge)) * Mathf.Cos(foot / w.Radius) - w.Radius, over = o.Altitude - ground;
                        Assert.Less(over, 0.25f * o.Size, $"{p.Id} {o.What}: its foot shows");
                        Assert.Less(-over, 0.75f * o.Size, $"{p.Id} {o.What}: buried");
                    }
                    for (int j = i + 1; j < all.Count; j++)
                        Assert.Greater(Globe.Between(o.Up, all[j].Up) * w.Radius, Growth.Wide(o.What) * o.Size + Growth.Wide(all[j].What) * all[j].Size, $"{p.Id}: {o.What} in {all[j].What}");
                }
            }
            Console.WriteLine($"{models.Count} coloured models: " + string.Join(" ", models.OrderBy(m => m)));
            foreach (var k in by.OrderBy(q => q.Key)) Console.WriteLine($"{k.Key,-11} {k.Value.Count,3} planets, {k.Value.Min()}-{k.Value.Max()} things, {k.Value.Average():0} on average");
        }
    }
}
