using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>A colour without the engine (0..1 each, as the eye sees it).</summary>
    public struct Rgb
    {
        public float R, G, B;
        public Rgb(float r, float g, float b) { R = r; G = g; B = b; }

        /// <summary>A colour from hue (0..1, wrapping), saturation and value.</summary>
        public static Rgb Hsv(float h, float s, float v)
        {
            h = (h % 1f + 1f) % 1f;
            s = Mathf.Clamp01(s);
            v = Mathf.Clamp01(v);
            float c = v * s, x = c * (1f - Mathf.Abs(h * 6f % 2f - 1f)), m = v - c;
            float r, g, b;
            switch ((int)(h * 6f) % 6)
            {
                case 0: r = c; g = x; b = 0f; break;
                case 1: r = x; g = c; b = 0f; break;
                case 2: r = 0f; g = c; b = x; break;
                case 3: r = 0f; g = x; b = c; break;
                case 4: r = x; g = 0f; b = c; break;
                default: r = c; g = 0f; b = x; break;
            }
            return new Rgb(r + m, g + m, b + m);
        }

        public static Rgb Lerp(Rgb a, Rgb b, float k) => new Rgb(a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k);
    }

    public enum PlanetKind { Home, Ocean, Continents, Desert, Ice, Lava, Gas, Jungle, Crystal, Crater, Toxic, Candy, Rainbow }

    /// <summary>How a planet looks and how its ground is shaped: one of the shared height maps, maybe mirrored, a colour ramp over the heights (alpha =
    /// glow), its sea, air, clouds, ring.</summary>
    public sealed class PlanetLook
    {
        /// <summary>Which map (tools/space/heights.py: continents, islands, craters, cells, swirls, dunes, bands, facets).</summary>
        public int Map;
        public bool Flip;
        /// <summary>The ramp: keys (height 0..1, colour, glow 0..1), from the lowest to the highest.</summary>
        public readonly List<(float at, Rgb colour, float glow)> Ramp = new List<(float, Rgb, float)>();
        /// <summary>Heights below this are water (-1: none).</summary>
        public float Sea = -1f;
        /// <summary>Colours by latitude: a rainbow 1, a gas giant a little.</summary>
        public float Latitude;
        /// <summary>How high its highest ground is over the sea, or over the lowest (m), and how much of that is peaks rather than plains (a power).</summary>
        public float Relief = 9f, Peaks = 2.4f;
        public Rgb Air;
        public float Clouds;
        public Rgb CloudTint = new Rgb(1f, 1f, 1f);
        public bool Ring;
        public Rgb RingTint;

        /// <summary>The ramp's colour at height <paramref name="h"/>.</summary>
        public (Rgb colour, float glow) At(float h)
        {
            if (h <= Ramp[0].at) return (Ramp[0].colour, Ramp[0].glow);
            for (int i = 1; i < Ramp.Count; i++)
                if (h <= Ramp[i].at)
                {
                    float k = (h - Ramp[i - 1].at) / Mathf.Max(1e-4f, Ramp[i].at - Ramp[i - 1].at);
                    return (Rgb.Lerp(Ramp[i - 1].colour, Ramp[i].colour, k), Mathf.Lerp(Ramp[i - 1].glow, Ramp[i].glow, k));
                }
            return (Ramp[Ramp.Count - 1].colour, Ramp[Ramp.Count - 1].glow);
        }

        /// <summary>A kind's look. The palettes are those of the galaxy of 2026-11-14 (the user likes the planets): the hue, the sea's level and the extras
        /// come from the world's seed.</summary>
        public static PlanetLook Of(PlanetKind kind, int seed)
        {
            var rng = new System.Random(seed * 7919 + 17);
            float R() => (float)rng.NextDouble();
            float Between(float a, float b) => a + (b - a) * R();
            var l = new PlanetLook { Flip = R() < 0.5f };
            float hue = Between(-1f, 1f);
            void Key(float at, Rgb c, float glow = 0f) => l.Ramp.Add((at, c, glow));
            switch (kind)
            {
                case PlanetKind.Home:
                    l.Map = 0; l.Sea = 0.5f; l.Relief = 11.5f;
                    Key(0f, Rgb.Hsv(0.6f, 0.85f, 0.45f)); Key(0.42f, Rgb.Hsv(0.56f, 0.72f, 0.72f)); Key(0.495f, Rgb.Hsv(0.52f, 0.5f, 0.88f)); Key(0.5f, Rgb.Hsv(0.13f, 0.32f, 0.96f)); Key(0.535f, Rgb.Hsv(0.13f, 0.38f, 0.9f));
                    Key(0.56f, Rgb.Hsv(0.27f, 0.6f, 0.76f)); Key(0.76f, Rgb.Hsv(0.29f, 0.6f, 0.6f)); Key(0.9f, Rgb.Hsv(0.09f, 0.3f, 0.7f)); Key(0.965f, new Rgb(0.97f, 0.97f, 1f));
                    l.Air = Rgb.Hsv(0.55f, 0.42f, 1f);
                    l.Clouds = 0.85f;
                    break;
                case PlanetKind.Ocean:
                {
                    l.Map = R() < 0.6f ? 1 : 0; l.Relief = 10f; l.Peaks = 1.8f;
                    l.Sea = Between(0.70f, 0.78f);
                    float h = 0.55f + hue * 0.06f;
                    Key(0f, Rgb.Hsv(h + 0.03f, 0.88f, 0.42f)); Key(l.Sea - 0.2f, Rgb.Hsv(h, 0.78f, 0.66f)); Key(l.Sea - 0.006f, Rgb.Hsv(h - 0.06f, 0.5f, 0.92f));
                    Key(l.Sea, Rgb.Hsv(0.12f, 0.3f, 0.97f)); Key(l.Sea + 0.04f, Rgb.Hsv(0.12f, 0.36f, 0.92f)); Key(l.Sea + 0.07f, Rgb.Hsv(0.3f + hue * 0.05f, 0.58f, 0.74f)); Key(1f, Rgb.Hsv(0.25f, 0.5f, 0.84f));
                    l.Air = Rgb.Hsv(h - 0.02f, 0.4f, 1f);
                    l.Clouds = Between(0.5f, 0.9f);
                    break;
                }
                case PlanetKind.Continents:
                {
                    l.Map = 0; l.Relief = 11.5f;
                    l.Sea = Between(0.42f, 0.52f);
                    float land = 0.26f + hue * 0.08f;
                    Key(0f, Rgb.Hsv(0.6f + hue * 0.05f, 0.85f, 0.42f)); Key(l.Sea - 0.05f, Rgb.Hsv(0.55f, 0.7f, 0.74f)); Key(l.Sea - 0.004f, Rgb.Hsv(0.51f, 0.48f, 0.88f)); Key(l.Sea, Rgb.Hsv(0.12f, 0.32f, 0.95f)); Key(l.Sea + 0.035f, Rgb.Hsv(0.12f, 0.38f, 0.9f));
                    Key(l.Sea + 0.06f, Rgb.Hsv(land, 0.6f, 0.74f)); Key(l.Sea + 0.27f, Rgb.Hsv(land - 0.07f, 0.52f, 0.66f)); Key(0.88f, Rgb.Hsv(0.07f, 0.34f, 0.68f)); Key(0.945f, new Rgb(0.96f, 0.96f, 1f));
                    l.Air = Rgb.Hsv(0.55f + hue * 0.05f, 0.4f, 1f);
                    l.Clouds = Between(0.5f, 0.85f);
                    break;
                }
                case PlanetKind.Desert:
                {
                    l.Map = 5; l.Relief = 12f; l.Peaks = 1.9f;
                    float h = 0.07f + hue * 0.035f;
                    Key(0f, Rgb.Hsv(h - 0.02f, 0.66f, 0.58f)); Key(0.35f, Rgb.Hsv(h, 0.6f, 0.8f)); Key(0.7f, Rgb.Hsv(h + 0.03f, 0.48f, 0.93f)); Key(1f, Rgb.Hsv(h + 0.05f, 0.28f, 1f));
                    l.Air = Rgb.Hsv(h + 0.03f, 0.35f, 1f);
                    break;
                }
                case PlanetKind.Ice:
                {
                    l.Map = 3; l.Relief = 7f; l.Peaks = 1f;
                    float h = 0.55f + hue * 0.04f;
                    Key(0f, Rgb.Hsv(h + 0.03f, 0.72f, 0.62f)); Key(0.12f, Rgb.Hsv(h, 0.5f, 0.86f)); Key(0.3f, Rgb.Hsv(h, 0.26f, 0.96f)); Key(0.7f, Rgb.Hsv(h - 0.02f, 0.1f, 1f)); Key(1f, new Rgb(1f, 1f, 1f));
                    l.Air = Rgb.Hsv(h, 0.28f, 1f);
                    l.Clouds = 0.4f;
                    break;
                }
                case PlanetKind.Lava:
                {
                    l.Map = 3; l.Relief = 8f; l.Peaks = 1.2f;
                    float h = 0.03f + hue * 0.02f;
                    Key(0f, Rgb.Hsv(h + 0.09f, 0.85f, 1f), 1f); Key(0.1f, Rgb.Hsv(h + 0.02f, 0.92f, 1f), 0.9f); Key(0.17f, Rgb.Hsv(h, 0.75f, 0.45f), 0.15f);
                    Key(0.5f, Rgb.Hsv(0.98f, 0.3f, 0.34f)); Key(1f, Rgb.Hsv(0.03f, 0.25f, 0.52f));
                    l.Air = Rgb.Hsv(h + 0.03f, 0.55f, 1f);
                    break;
                }
                case PlanetKind.Gas:
                {
                    l.Map = 6; l.Relief = 1.6f; l.Peaks = 1f; l.Latitude = 0.22f;
                    float h = R(), s = Between(0.35f, 0.6f);
                    Key(0f, Rgb.Hsv(h, s, 0.72f)); Key(0.25f, Rgb.Hsv(h + 0.04f, s * 0.6f, 0.95f)); Key(0.5f, Rgb.Hsv(h - 0.05f, s, 0.85f)); Key(0.75f, Rgb.Hsv(h + 0.08f, s * 0.5f, 1f)); Key(1f, Rgb.Hsv(h, s * 0.8f, 0.8f));
                    l.Air = Rgb.Hsv(h + 0.02f, 0.35f, 1f);
                    l.Ring = true;
                    l.RingTint = Rgb.Hsv(h + 0.05f, 0.3f, 1f);
                    break;
                }
                case PlanetKind.Jungle:
                {
                    l.Map = 4; l.Relief = 13f; l.Peaks = 1.7f;
                    l.Sea = Between(0.24f, 0.32f);
                    float g = 0.31f + hue * 0.04f;
                    Key(0f, Rgb.Hsv(0.52f, 0.68f, 0.56f)); Key(l.Sea - 0.004f, Rgb.Hsv(0.46f, 0.52f, 0.76f)); Key(l.Sea, Rgb.Hsv(0.12f, 0.4f, 0.8f)); Key(l.Sea + 0.03f, Rgb.Hsv(g + 0.03f, 0.7f, 0.5f));
                    Key(0.6f, Rgb.Hsv(g, 0.68f, 0.66f)); Key(1f, Rgb.Hsv(g - 0.07f, 0.58f, 0.86f));
                    l.Air = Rgb.Hsv(0.42f, 0.32f, 1f);
                    l.Clouds = Between(0.6f, 0.9f);
                    break;
                }
                case PlanetKind.Crystal:
                {
                    l.Map = 7; l.Relief = 11f; l.Peaks = 1.1f;
                    float h = Between(0.74f, 0.86f);
                    Key(0f, Rgb.Hsv(h, 0.5f, 0.5f)); Key(0.55f, Rgb.Hsv(h + 0.05f, 0.42f, 0.8f)); Key(0.78f, Rgb.Hsv(h - 0.2f, 0.5f, 1f), 0.45f); Key(1f, Rgb.Hsv(h - 0.3f, 0.32f, 1f), 0.9f);
                    l.Air = Rgb.Hsv(h, 0.28f, 1f);
                    break;
                }
                case PlanetKind.Crater:
                {
                    l.Map = 2; l.Relief = 13f; l.Peaks = 1f;
                    float h = Between(0.05f, 0.11f), s = Between(0.1f, 0.26f);
                    Key(0f, Rgb.Hsv(h, s, 0.5f)); Key(0.5f, Rgb.Hsv(h, s * 0.8f, 0.76f)); Key(1f, Rgb.Hsv(h, s * 0.5f, 0.95f));
                    l.Air = Rgb.Hsv(0.62f, 0.3f, 0.85f);
                    break;
                }
                case PlanetKind.Toxic:
                {
                    l.Map = 4; l.Relief = 10f; l.Peaks = 1.8f;
                    l.Sea = Between(0.42f, 0.52f);
                    float h = 0.2f + hue * 0.04f;
                    Key(0f, Rgb.Hsv(h + 0.03f, 0.85f, 0.6f), 0.15f); Key(l.Sea - 0.01f, Rgb.Hsv(h, 0.75f, 0.93f), 0.15f); Key(l.Sea, Rgb.Hsv(0.8f, 0.3f, 0.52f)); Key(1f, Rgb.Hsv(0.84f, 0.26f, 0.82f));
                    l.Air = Rgb.Hsv(h, 0.4f, 1f);
                    l.Clouds = 0.5f;
                    l.CloudTint = Rgb.Hsv(h, 0.25f, 1f);
                    break;
                }
                case PlanetKind.Candy:
                {
                    l.Map = 4; l.Relief = 10f; l.Peaks = 1.3f;
                    float h = R();
                    Key(0f, Rgb.Hsv(h, 0.32f, 1f)); Key(0.33f, Rgb.Hsv(h + 0.33f, 0.28f, 1f)); Key(0.66f, Rgb.Hsv(h + 0.66f, 0.32f, 1f)); Key(1f, new Rgb(1f, 1f, 1f));
                    l.Air = Rgb.Hsv(h + 0.05f, 0.25f, 1f);
                    l.Clouds = 0.5f;
                    l.CloudTint = Rgb.Hsv(h + 0.5f, 0.12f, 1f);
                    break;
                }
                case PlanetKind.Rainbow:
                    l.Map = 6; l.Relief = 1.6f; l.Peaks = 1f; l.Latitude = 1f;
                    for (int i = 0; i <= 6; i++) Key(i / 6f, Rgb.Hsv(i / 6f * 0.85f, 0.52f, 1f), 0.08f);
                    l.Air = new Rgb(0.86f, 0.93f, 1f);
                    l.Ring = true;
                    l.RingTint = new Rgb(1f, 0.94f, 1f);
                    break;
            }
            return l;
        }
    }

    /// <summary>What a planet is made from.</summary>
    public sealed class World
    {
        public int Id;
        public PlanetKind Kind;
        public int Seed;
        public float Radius;
        public PlanetLook Look;
    }
}
