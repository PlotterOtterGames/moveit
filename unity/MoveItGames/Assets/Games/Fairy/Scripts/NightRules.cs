using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    public enum Hour { Dusk, Night, Dawn }

    /// <summary>The wood's mischief ("shadows" here): one that walks (an imp or a snapping flower), one that flies (the flower), a big one (a young troll), and the great troll at the end of each hour.</summary>
    public enum Being { Drop, Moth, Lump, Great }

    /// <summary>Who had been turned into it: they stay in the garden.</summary>
    public enum Animal { Bunny, Hedgehog, Frog, Ladybird, Bee, Robin, Bear, Owl, Goat }

    /// <summary>One shadow of a plan.</summary>
    public struct Coming
    {
        public float After;             // seconds after the wave's start
        public Being Kind;
        public int Side;                // -1 from the left, 1 from the right
        public float Z;                 // how far behind the kids it walks
        public float Pace;              // times the night's pace
        public Animal Inside;
        public Sign[] Signs;
        public bool Teach;              // the first of its sign: it waits to be freed, its sign is shown being drawn
    }

    /// <summary>
    /// Every number of the garden's nights, and what comes in each. A night is dusk, night and dawn, each <see cref="Waves"/> waves and a great
    /// shadow; the next night is a little quicker and has more of everything, there is no menu of difficulties. Lengths are the stage's metres
    /// (art/zana/garden.py: the kids stand at 0, the picture ends at 3.4 either side).
    /// </summary>
    public static class NightRules
    {
        public const int Waves = 4, Kids = 3;
        /// <summary>Where shadows come in, where the picture ends for them, how near they come to take a kid.</summary>
        public const float From = 4.0f, Seen = 3.15f, Reach = 0.30f;
        /// <summary>A hit: how far it's thrown back, how long it stands.</summary>
        public const float Knock = 0.34f, Stun = 0.42f;
        /// <summary>Taking a kid: how long, and how much slower it walks with one.</summary>
        public const float GrabSeconds = 0.55f, Burden = 0.62f;
        public const float KidPace = 1.5f;
        /// <summary>The star on the wand: it fills by one for every sign, by two for a firefly.</summary>
        public const int ClockFull = 16, FireflySeeds = 2;
        public const float Breather = 2.4f, HourSeconds = 5.0f, FireflySeconds = 7f;
        /// <summary>The great shadow: where it stands, how long until it calls others.</summary>
        public const float GreatAt = 1.75f;

        public static readonly Vector3[] Home = { new Vector3(-0.46f, 0f, 0.10f), new Vector3(0.02f, 0f, -0.12f), new Vector3(0.50f, 0f, 0.14f) };

        /// <summary>0 the first night, 0.5 about the sixth, 1 the twelfth, and on: the late ones are for grown-ups who think they can do it.</summary>
        public static float Strength(int night)
        {
            float q = (night - 1) / 14f;
            return night <= 15 ? Mathf.Pow(q, 0.72f) + 0.45f * q * q * q : 1.45f + 0.10f * (night - 15);
        }

        /// <summary>A night that was lost comes back gentler each time, nobody is told: 1 the first try, then this much of its strength. A small child gets through too, with one bell.</summary>
        public static float Help(int lost) => Mathf.Pow(0.55f, lost);

        /// <summary>Metres a second.</summary>
        public static float Pace(int night, Hour hour, float help = 1f) => (0.36f + 0.56f * Strength(night) * help) * (1f + 0.07f * (int)hour) * (0.72f + 0.28f * help);

        public static float GreatCalls(int night, float help = 1f) => Mathf.Max(1.6f, 7.5f - 5.2f * Strength(night) * help) * (1.5f - 0.5f * help);

        /// <summary>The signs worn in this hour of this night: one more at a time.</summary>
        public static Sign[] Signs(int night, Hour hour)
        {
            int n = night == 1 ? 2 + (int)hour : night == 2 ? 4 + (hour > Hour.Dusk ? 1 : 0) : night < 5 ? 5 : 6;
            var all = new[] { Sign.Dash, Sign.Bar, Sign.Vee, Sign.Roof, Sign.Ring, Sign.Bolt };
            Array.Resize(ref all, n);
            return all;
        }

        /// <summary>The three waves of an hour. known: the signs this player has drawn before (bits); a new one comes alone first.</summary>
        public static List<Coming>[] Plan(int night, Hour hour, int players, int seed, int known, float help = 1f)
        {
            var r = new System.Random(seed * 7919 + night * 101 + (int)hour * 13);
            float U() => (float)r.NextDouble();
            float s = Strength(night) * help;
            var signs = Signs(night, hour);
            float much = players > 1 ? 1.5f : 1f;
            var waves = new List<Coming>[Waves];
            int kinds = 2 + Mathf.RoundToInt(2.4f * s) + (players > 1 ? 1 : 0);          // different signs in a wave: what an eye can hold
            int side = U() < 0.5f ? -1 : 1;
            for (int w = 0; w < Waves; w++)
            {
                var wave = waves[w] = new List<Coming>();
                float t = 0f;
                // ---- a sign never drawn before: one shadow wearing it, by itself, waiting
                foreach (var q in signs)
                {
                    if ((known & SignReader.Bit(q)) != 0) continue;
                    known |= SignReader.Bit(q);
                    wave.Add(new Coming { After = t, Kind = Being.Drop, Side = side, Z = 0.1f, Pace = 1.5f, Inside = Pick(Being.Drop, r), Signs = new[] { q }, Teach = true });
                    side = -side;
                    t += 1f;                                                               // (the next one of a wave waits for it: see Night)
                    if (night == 1 && hour == Hour.Dusk && w < 2) break;
                }
                // ---- the wave's own signs: the newest, and some of the others
                var few = new List<Sign>(signs);
                while (few.Count > kinds) few.RemoveAt(r.Next(few.Count - 1));
                few.RemoveAll(q => (known & SignReader.Bit(q)) == 0);
                float many = (2.6f + 0.6f * w + 0.5f * (int)hour + 9.5f * s) * much;
                float gap = Mathf.Max(0.55f, 2.7f - 1.85f * s) / Mathf.Sqrt(much);
                int left = Mathf.RoundToInt(many);
                Sign last = few[r.Next(few.Count)];
                while (left > 0)
                {
                    var sign = few[r.Next(few.Count)];
                    if (sign == last && few.Count > 1 && U() < 0.6f) sign = few[(few.IndexOf(sign) + 1) % few.Count];
                    last = sign;
                    // some come as a flock with one sign: one swish frees them all
                    int flock = left >= 2 && U() < 0.30f + 0.15f * s ? Mathf.Min(left, 2 + r.Next(1 + Mathf.RoundToInt(1.4f * s + 0.4f))) : 1;
                    float kind = U();
                    bool flies = kind < 0.30f && (night > 1 || hour > Hour.Dusk);
                    bool big = !flies && flock == 1 && left >= 2 && kind > 0.86f - 0.16f * s && (night > 1 || hour == Hour.Dawn);
                    bool quick = !flies && !big && night > 2 && U() < 0.22f;
                    for (int i = 0; i < flock; i++)
                    {
                        var being = big ? Being.Lump : flies ? Being.Moth : Being.Drop;
                        var wears = new List<Sign> { sign };
                        if (big) for (int k = 1 + (U() < 1.3f * s ? 1 : 0) + (U() < s - 0.4f ? 1 : 0); k > 0; k--) wears.Add(Other(few, wears[wears.Count - 1], r));
                        else if (flock == 1 && !quick && U() < 0.8f * s) wears.Add(Other(few, sign, r));
                        wave.Add(new Coming
                        {
                            After = t + i * 0.42f, Kind = being, Side = side, Z = Mathf.Lerp(-0.25f, 0.75f, U()), Inside = Pick(being, r), Signs = wears.ToArray(),
                            Pace = being == Being.Lump ? 0.62f : quick ? 1.65f : being == Being.Moth ? 0.92f : 0.9f + 0.2f * U(),
                        });
                    }
                    left -= flock * (big ? 2 : 1);
                    t += gap * (0.8f + 0.4f * U()) * (big ? 1.5f : 1f) * (0.75f + 0.25f * flock);
                    if (U() < 0.62f) side = -side;
                }
            }
            return waves;
        }

        /// <summary>The great shadow of an hour: a bear at dusk, an owl at night, the kids' mother at dawn.</summary>
        public static Coming Great(int night, Hour hour, int players, int seed, float help = 1f)
        {
            var r = new System.Random(seed * 31 + night * 7 + (int)hour);
            var signs = Signs(night, hour);
            int n = Mathf.RoundToInt((4f + 1f * (int)hour + 9f * Strength(night) * help) * (players > 1 ? 1.4f : 1f));
            var wears = new Sign[n];
            for (int i = 0; i < n; i++) wears[i] = i == 0 ? signs[r.Next(signs.Length)] : Other(signs, wears[i - 1], r);
            return new Coming { Kind = Being.Great, Side = r.Next(2) * 2 - 1, Z = 0.35f, Pace = 1.1f, Inside = Animal.Bear + (int)hour, Signs = wears };
        }

        static Sign Other(IReadOnlyList<Sign> of, Sign not, System.Random r)
        {
            if (of.Count < 2) return of[0];
            Sign s;
            do s = of[r.Next(of.Count)]; while (s == not);
            return s;
        }

        static Animal Pick(Being b, System.Random r) =>
            b == Being.Moth ? Animal.Ladybird + r.Next(3) : b == Being.Lump ? Animal.Hedgehog : Animal.Bunny + r.Next(3);

        /// <summary>One of the small shadows a great one calls.</summary>
        public static Coming Called(int night, Hour hour, int side, System.Random r)
        {
            var signs = Signs(night, hour);
            var being = r.NextDouble() < 0.4 ? Being.Moth : Being.Drop;
            return new Coming { Kind = being, Side = side, Z = Mathf.Lerp(-0.2f, 0.7f, (float)r.NextDouble()), Pace = 1f, Inside = Pick(being, r), Signs = new[] { signs[r.Next(signs.Length)] } };
        }
    }
}
