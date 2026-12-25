using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>One thing standing on a planet.</summary>
    public struct Grown
    {
        public string What;
        public Vector3 Up, Ahead;
        public float Size, Altitude;
    }

    /// <summary>
    /// What stands where on a planet (2026-12-24; the user: "the only issue i have are the number of models/details in each planet"). There are eight models (art/space/yjet.blend), some of them in other
    /// planets' colours, and a planet has one or two of them and no more: eight to thirty things in a few loose groups, with open ground between them. What grows where is the table <see cref="Of"/>.
    /// </summary>
    public static class Growth
    {
        /// <summary>How tall the models are (m), how wide the shade under them; what somebody on foot walks into (0: nothing).</summary>
        static readonly Dictionary<string, (float tall, float wide, float solid)> Models = new Dictionary<string, (float, float, float)>
        {
            ["Tree"] = (3.9f, 1.4f, 0.36f), ["Pine"] = (3.9f, 1.2f, 0.34f), ["Palm"] = (3.8f, 1.5f, 0.32f), ["Cactus"] = (3f, 0.9f, 0.48f), ["Rock"] = (1.2f, 1.2f, 1f), ["Crystal"] = (2.7f, 1.2f, 0.9f),
            ["Mushroom"] = (2.6f, 1.25f, 0.42f), ["Lollipop"] = (3.6f, 0.8f, 0.2f),
        };

        /// <summary>The model of a thing, whatever its colour ("PineSnow": the Pine).</summary>
        static (float tall, float wide, float solid) Model(string what)
        {
            foreach (var m in Models) if (what.StartsWith(m.Key, StringComparison.Ordinal)) return m.Value;
            throw new ArgumentException(what);
        }

        public static float Tall(string what) => Model(what).tall;
        public static float Wide(string what) => Model(what).wide;
        public static float Solid(string what) => Model(what).solid;

        readonly struct Plant
        {
            public readonly string What;
            /// <summary>How many of ten groups are its; from how low to how high it grows (0 the shore .. 1 the highest); its size.</summary>
            public readonly float Often, Low, High, Small, Big;
            public Plant(string what, float often, float low, float high, float small, float big) { What = what; Often = often; Low = low; High = high; Small = small; Big = big; }
        }

        static readonly Plant[] Nothing = Array.Empty<Plant>();

        static Plant[] Of(PlanetKind k) => k switch
        {
            PlanetKind.Home or PlanetKind.Continents => new[] { new Plant("Tree", 6f, 0.05f, 0.62f, 0.8f, 1.25f), new Plant("Pine", 4f, 0.30f, 1f, 0.8f, 1.3f) },
            PlanetKind.Ocean => new[] { new Plant("Palm", 10f, 0.03f, 0.8f, 0.85f, 1.25f) },
            PlanetKind.Jungle => new[] { new Plant("Tree", 6f, 0.04f, 1f, 0.9f, 1.45f), new Plant("Palm", 4f, 0.02f, 0.6f, 0.9f, 1.3f) },
            PlanetKind.Desert => new[] { new Plant("Cactus", 7f, 0f, 0.9f, 0.75f, 1.25f), new Plant("RockSand", 3f, 0f, 1f, 0.8f, 1.6f) },
            PlanetKind.Ice => new[] { new Plant("PineSnow", 7f, 0.15f, 1f, 0.8f, 1.3f), new Plant("CrystalIce", 3f, 0f, 0.5f, 0.7f, 1.2f) },
            PlanetKind.Lava => new[] { new Plant("RockLava", 5f, 0.12f, 1f, 0.8f, 1.7f), new Plant("CrystalEmber", 5f, 0.12f, 1f, 0.7f, 1.3f) },
            PlanetKind.Crystal => new[] { new Plant("Crystal", 5f, 0f, 1f, 0.8f, 1.7f), new Plant("CrystalRose", 5f, 0f, 1f, 0.7f, 1.4f) },
            PlanetKind.Crater => new[] { new Plant("RockMoon", 10f, 0.2f, 1f, 0.7f, 1.7f) },
            PlanetKind.Toxic => new[] { new Plant("Mushroom", 6f, 0.03f, 1f, 0.8f, 1.7f), new Plant("MushroomTeal", 4f, 0.03f, 1f, 0.6f, 1.2f) },
            PlanetKind.Candy => new[] { new Plant("Lollipop", 5f, 0f, 1f, 0.8f, 1.4f), new Plant("LollipopMint", 5f, 0f, 1f, 0.7f, 1.2f) },
            _ => Nothing,
        };

        public static List<Grown> On(Ground g)
        {
            var w = g.World;
            var all = new List<Grown>();
            var plants = Of(w.Kind);
            if (plants.Length == 0) return all;
            var rng = new System.Random(w.Id * 911 + w.Seed * 77 + 3);
            float R() => (float)rng.NextDouble();
            float sea = Mathf.Max(0f, w.Look.Sea), often = 0f;
            foreach (var p in plants) often += p.Often;
            Vector3 Anywhere() { float y = R() * 2f - 1f, a = R() * 6.2832f, r = Mathf.Sqrt(1f - y * y); return new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a)); }

            bool Put(in Plant p, Vector3 up, float size)
            {
                float v = (g.Map(up) - sea) / (1f - sea);
                if (sea > 0f && v < 0.015f || v < p.Low || v > p.High || Vector3.Dot(g.Normal(up), up) < 0.88f) return false;
                float wide = Wide(p.What) * size, foot = Mathf.Max(0.35f, Solid(p.What)) * size, low = g.Height(up);
                foreach (var o in all) if (Globe.Between(o.Up, up) * w.Radius < Wide(o.What) * o.Size + wide + 0.5f) return false;
                // it stands on the lowest ground under its foot: no edge hangs in the air
                float high = low;
                for (int k = 0; k < 16; k++)
                {
                    float h = g.Height(Globe.Along(up, Globe.Turned(Globe.Side(up), up, k * 0.3927f), foot / w.Radius));
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
                low -= foot * foot / (2f * w.Radius);
                if (high - low > 0.38f * size) return false;
                all.Add(new Grown { What = p.What, Up = up, Ahead = Globe.Turned(Globe.Side(up), up, R() * 6.2832f), Size = size, Altitude = low - 0.02f });
                return true;
            }

            int most = Mathf.RoundToInt(Mathf.Clamp(4f * Mathf.PI * w.Radius * w.Radius / 260f, 8f, 30f));
            for (int tries = 0; tries < 500 && all.Count < most; tries++)
            {
                // a group: a big one, and one to four smaller ones beside it
                float pick = R() * often;
                var p = plants[0];
                foreach (var q in plants) { p = q; pick -= q.Often; if (pick <= 0f) break; }
                var middle = Anywhere();
                float big = Mathf.Lerp(p.Small, p.Big, 0.55f + 0.45f * R());
                if (!Put(p, middle, big)) continue;
                int beside = 1 + rng.Next(4);
                for (int k = 0; k < beside * 6 && beside > 0 && all.Count < most; k++)
                {
                    float size = Mathf.Lerp(p.Small, p.Big, 0.5f * R());
                    float off = Wide(p.What) * (big + size) + 0.6f + 2.6f * R();
                    if (Put(p, Globe.Along(middle, Globe.Turned(Globe.Side(middle), middle, R() * 6.2832f), off / w.Radius), size)) beside--;
                }
            }
            return all;
        }
    }
}
