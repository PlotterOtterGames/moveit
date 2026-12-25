using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Space
{
    public enum StarKind { Yellow, Orange, Red, White, Blue }

    /// <summary>A small round world somewhere in its system.</summary>
    public sealed class Planet
    {
        public int Id, System, Index;
        public World World;
        /// <summary>Its middle, from the system's star (m).</summary>
        public Vector3 At;
        public float Radius => World.Radius;
        /// <summary>So high over its ground its gravity begins (m): in here it is down, whatever side one comes from.</summary>
        public float Reach => 12f + 0.55f * Radius;
    }

    public sealed class StarSystem
    {
        public int Id;
        /// <summary>Where in the galaxy (a disc of radius 1, its heart in the middle).</summary>
        public Vector2 Map;
        public StarKind Star;
        public float StarRadius;
        /// <summary>Where its sky lies between blue, violet and teal (0..1).</summary>
        public float Hue;
        public readonly List<int> Links = new List<int>();
        public readonly List<Planet> Planets = new List<Planet>();
        /// <summary>So far out its planets lie, all but the lone one (m); so far that one too: beyond, there is only the way to other stars.</summary>
        public float Rim, Edge;
        /// <summary>The planet far out on its own (the last one).</summary>
        public int Lone => Planets.Count - 1;
    }

    /// <summary>
    /// Yjet!'s galaxy (the generator of 2026-11-14, opened up on 2026-12-25; the user: "it feels kind of linear and not exploring"): 52 star systems on a spiral's two arms, each in sight of its neighbours,
    /// some 330 planets, all from one seed: a planet's kind by its star and how far out it is (fire near the star, ice far from it: one can learn that), its colours by the kind's palette. The planets are small
    /// enough to run round (13-36 m) and lie all round their star, wide apart, in no order, a little over and under one another, so that whichever way one looks something is there; the last of each system lies far out on its own.
    /// </summary>
    public sealed class Galaxy
    {
        public const int DefaultSeed = 20261114, Systems = 52;
        public readonly List<StarSystem> All = new List<StarSystem>();
        public readonly List<Planet> Planets = new List<Planet>();
        /// <summary>Where the journey starts: the outer end of an arm.</summary>
        public int Home { get; private set; }

        readonly System.Random _rng;

        public Galaxy(int seed = DefaultSeed)
        {
            _rng = new System.Random(seed);
            Place();
            Link();
            foreach (var s in All) Fill(s, s.Id == Home);
        }

        float R() => (float)_rng.NextDouble();
        float R(float a, float b) => a + (b - a) * R();

        // ---- the systems

        void Place()
        {
            var spots = new List<Vector2>();
            for (int tries = 0; spots.Count < Systems && tries < 40000; tries++)
            {
                float t = R(), radius = 0.16f + 0.8f * t, angle = spots.Count % 2 * Mathf.PI + t * 4.2f + R(-0.28f, 0.28f);
                var p = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius + new Vector2(R(-1f, 1f), R(-1f, 1f)) * 0.035f;
                bool near = false;
                foreach (var q in spots) if ((p - q).magnitude < 0.085f) near = true;
                if (!near) spots.Add(p);
            }
            float far = -1f;
            for (int i = 0; i < spots.Count; i++)
            {
                var kind = (StarKind)Pick(0.34f, 0.24f, 0.16f, 0.14f, 0.12f);
                All.Add(new StarSystem
                {
                    Id = i, Map = spots[i], Star = kind, Hue = R(),
                    StarRadius = kind switch { StarKind.Red => 20f, StarKind.Orange => 23f, StarKind.Yellow => 26f, StarKind.White => 28f, _ => 32f },
                });
                if (spots[i].magnitude > far) { far = spots[i].magnitude; Home = i; }
            }
        }

        /// <summary>Every system to its two nearest neighbours, then the nearest pair between parts until all hang together.</summary>
        void Link()
        {
            foreach (var s in All)
            {
                var near = new List<StarSystem>(All);
                near.Remove(s);
                near.Sort((a, b) => (a.Map - s.Map).magnitude.CompareTo((b.Map - s.Map).magnitude));
                for (int k = 0; k < 2; k++) Join(s, near[k]);
            }
            while (true)
            {
                var part = From(0);
                if (part.Count == All.Count) return;
                StarSystem a = null, b = null;
                float best = float.MaxValue;
                foreach (var x in All)
                    foreach (var y in All)
                    {
                        float d = (x.Map - y.Map).magnitude;
                        if (!part.Contains(x.Id) || part.Contains(y.Id) || d >= best) continue;
                        best = d;
                        a = x;
                        b = y;
                    }
                Join(a, b);
            }
        }

        static void Join(StarSystem a, StarSystem b)
        {
            if (a == b || a.Links.Contains(b.Id)) return;
            a.Links.Add(b.Id);
            b.Links.Add(a.Id);
        }

        HashSet<int> From(int first)
        {
            var seen = new HashSet<int> { first };
            var next = new Queue<int>();
            next.Enqueue(first);
            while (next.Count > 0) foreach (int n in All[next.Dequeue()].Links) if (seen.Add(n)) next.Enqueue(n);
            return seen;
        }

        /// <summary>The nearest system along the links where <paramref name="wanted"/> holds (-1: none left).</summary>
        public int Nearest(int from, Func<StarSystem, bool> wanted)
        {
            var seen = new HashSet<int> { from };
            var next = new Queue<int>();
            next.Enqueue(from);
            while (next.Count > 0)
            {
                int i = next.Dequeue();
                if (i != from && wanted(All[i])) return i;
                // (nearer neighbours first)
                var links = new List<int>(All[i].Links);
                links.Sort((a, b) => (All[a].Map - All[i].Map).magnitude.CompareTo((All[b].Map - All[i].Map).magnitude));
                foreach (int n in links) if (seen.Add(n)) next.Enqueue(n);
            }
            return -1;
        }

        // ---- the planets

        void Fill(StarSystem s, bool home)
        {
            int count = home ? 6 : 5 + Pick(0.22f, 0.33f, 0.28f, 0.17f);
            for (int k = 0; k < count; k++)
            {
                bool lone = k == count - 1;
                float outward = lone ? 1f : k / (count - 2f);
                var kind = home && k == 0 ? PlanetKind.Home : KindFor(s, outward);
                float radius = kind switch
                {
                    PlanetKind.Gas => R(28f, 36f), PlanetKind.Rainbow => R(26f, 33f), PlanetKind.Crater => R(13f, 18f), PlanetKind.Home => 22f, _ => R(17f, 28f),
                };
                int seed = Planets.Count * 31 + 7;
                var look = PlanetLook.Of(kind, seed);
                // (the hills of a world a hundred metres wide, brought down to this one's size, a little steeper)
                look.Relief *= radius / 100f * 1.25f;
                var p = new Planet { Id = Planets.Count, System = s.Id, Index = k, World = new World { Id = Planets.Count, Kind = kind, Radius = radius, Seed = seed, Look = look } };
                p.At = Spot(s, radius, outward, lone);
                s.Planets.Add(p);
                Planets.Add(p);
                float far = p.At.magnitude + radius;
                if (!lone) s.Rim = Mathf.Max(s.Rim, far + 60f);
                s.Edge = Mathf.Max(s.Edge, far + 150f);
            }
        }

        /// <summary>Somewhere round the star, so far out, clear of all the others.</summary>
        Vector3 Spot(StarSystem s, float radius, float outward, bool lone)
        {
            for (int tries = 0; ; tries++)
            {
                float a = R(0f, 6.2832f), y = R(-0.26f, 0.26f), w = Mathf.Sqrt(1f - y * y), far = lone ? R(520f, 600f) : s.StarRadius + radius + 80f + 200f * outward + R(-10f, 50f);
                var at = new Vector3(Mathf.Cos(a) * w, y, Mathf.Sin(a) * w) * (far + tries * 0.4f);
                bool free = true;
                foreach (var o in s.Planets) if ((o.At - at).magnitude < o.Radius + radius + (lone ? 200f : 82f)) free = false;
                if (free) return at;
            }
        }

        /// <summary>Where in one system's sky another one shines (and, turned round, the first in the other's).</summary>
        public Vector3 Toward(int from, int to)
        {
            static float High(int i) => Mathf.Sin(i * 12.9898f) * 0.055f;
            var d = All[to].Map - All[from].Map;
            return new Vector3(d.x, High(to) - High(from), d.y).normalized;
        }

        PlanetKind KindFor(StarSystem s, float outward)
        {
            float fun = R();
            if (fun < 0.035f) return PlanetKind.Rainbow;
            if (fun < 0.12f) return PlanetKind.Candy;
            if (fun < 0.20f) return PlanetKind.Crystal;
            float warmth = s.Star switch { StarKind.Blue => 0.25f, StarKind.White => 0.12f, StarKind.Red => -0.2f, StarKind.Orange => -0.06f, _ => 0f };
            float zone = outward - warmth + R(-0.18f, 0.18f);
            if (zone < 0.18f) return new[] { PlanetKind.Lava, PlanetKind.Desert, PlanetKind.Crater }[Pick(0.5f, 0.38f, 0.12f)];
            if (zone < 0.42f) return new[] { PlanetKind.Desert, PlanetKind.Continents, PlanetKind.Toxic, PlanetKind.Crater }[Pick(0.22f, 0.33f, 0.32f, 0.13f)];
            if (zone < 0.66f) return new[] { PlanetKind.Continents, PlanetKind.Ocean, PlanetKind.Jungle, PlanetKind.Crater }[Pick(0.25f, 0.3f, 0.38f, 0.07f)];
            if (zone < 0.85f) return new[] { PlanetKind.Gas, PlanetKind.Ice, PlanetKind.Ocean }[Pick(0.45f, 0.3f, 0.25f)];
            return new[] { PlanetKind.Ice, PlanetKind.Gas, PlanetKind.Crater }[Pick(0.48f, 0.4f, 0.12f)];
        }

        int Pick(params float[] weights)
        {
            float total = 0f;
            foreach (float w in weights) total += w;
            float x = R() * total;
            for (int i = 0; i < weights.Length; i++) if ((x -= weights[i]) <= 0f) return i;
            return weights.Length - 1;
        }
    }
}
