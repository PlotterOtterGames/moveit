using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword.Tests
{
    /// <summary>How a simulated Speed Slice player plays (times in seconds from the arrow showing on the TV).</summary>
    public sealed class SliceProfile
    {
        public string Name;
        /// <summary>From the arrow showing to the cut's start (seeing it, choosing, moving), and its spread.</summary>
        public float Reaction, ReactionSd;
        /// <summary>Chance the first cut goes the wrong way (a mix-up: another arrow's way).</summary>
        public float Wrong;
        /// <summary>Chance per thing of a guess before the arrow.</summary>
        public float Early;
        /// <summary>Chance the sword is drawn back first quickly enough to read as a cut (the way back of the arrow's).</summary>
        public float WindUp;
        /// <summary>How far a right cut strays from the arrow's way (degrees).</summary>
        public float AngleSd;
        public float SpeedMin = 4f, SpeedMax = 7f;
        /// <summary>Cuts all the time in any way (a masher), or never (standing still).</summary>
        public bool Masher, Still;

        public static readonly SliceProfile Perfect = new SliceProfile { Name = "perfect", Reaction = 0.36f, ReactionSd = 0.04f, WindUp = 0.05f, AngleSd = 8f, SpeedMin = 5f, SpeedMax = 8f };
        public static readonly SliceProfile Good = new SliceProfile { Name = "good", Reaction = 0.48f, ReactionSd = 0.08f, Wrong = 0.03f, Early = 0.02f, WindUp = 0.12f, AngleSd = 12f };
        public static readonly SliceProfile CarefulChild = new SliceProfile { Name = "careful child", Reaction = 0.78f, ReactionSd = 0.15f, Wrong = 0.04f, Early = 0.03f, WindUp = 0.2f, AngleSd = 16f, SpeedMin = 3f, SpeedMax = 5.5f };
        public static readonly SliceProfile Child = new SliceProfile { Name = "child", Reaction = 0.92f, ReactionSd = 0.25f, Wrong = 0.12f, Early = 0.08f, WindUp = 0.25f, AngleSd = 20f, SpeedMin = 3f, SpeedMax = 5.5f };
        public static readonly SliceProfile Struggling = new SliceProfile { Name = "struggling", Reaction = 1.25f, ReactionSd = 0.35f, Wrong = 0.22f, Early = 0.12f, WindUp = 0.3f, AngleSd = 24f, SpeedMin = 2.8f, SpeedMax = 4.5f };
        public static readonly SliceProfile Mashing = new SliceProfile { Name = "masher", Masher = true };
        public static readonly SliceProfile StandingStill = new SliceProfile { Name = "still", Still = true };

        public static readonly SliceProfile[] All = { Perfect, Good, CarefulChild, Child, Struggling, Mashing, StandingStill };
    }

    /// <summary>
    /// Plays Speed Slice matches with simulated players: each sees the arrow a TV's lag after it shows, reacts, maybe draws
    /// the sword back first, maybe mixes the way up (then waits out the stun and cuts again), maybe guesses before the arrow;
    /// the camera reports every cut 0.12-0.18 s late (its capture time stays the cut's), like the box's.
    /// </summary>
    public static class SliceSim
    {
        public const float DisplayLag = 0.07f;
        const float Dt = 1f / 30f;

        public sealed class Result
        {
            public int Winner;
            public int Score0, Score1;
            public float Minutes;
            public int Things, Wrong, Early, WindUps;
            public float MeanReaction;
        }

        sealed class Player
        {
            public SliceProfile Profile;
            public System.Random Rng;
            public readonly List<(double t, Vector2 d, float speed)> Planned = new List<(double, Vector2, float)>();
            public readonly List<(double t, Vector2 d, float speed, double arrives)> Sent = new List<(double, Vector2, float, double)>();
            public double NextMash;
            public float Delay;
        }

        public static Result Play(SliceLevel level, SliceProfile a, SliceProfile b, int seed)
        {
            var rng = new System.Random(seed);
            var match = new SpeedSlice(level, seed * 7 + 1);
            var players = new[] { new Player { Profile = a, Rng = new System.Random(seed * 13 + 3) },
                                  b != null ? new Player { Profile = b, Rng = new System.Random(seed * 17 + 5) } : null };
            int things = -1;
            double lastArrow = double.NaN;
            var r = new Result();
            for (int step = 0; step < 30 * 60 * 6 && match.Phase != SlicePhase.Over; step++)
            {
                match.Step(Dt);
                double now = match.Time;
                if (match.Things != things)
                {
                    things = match.Things;
                    // a guess while waiting for the arrow
                    foreach (var p in players)
                        if (p != null && !p.Profile.Masher && !p.Profile.Still && p.Rng.NextDouble() < p.Profile.Early)
                            p.Planned.Add((now + level.Drop + 0.2 + p.Rng.NextDouble() * level.WaitMin, Rotate(SliceLevel.DirectionOf(level.Ways[p.Rng.Next(level.Ways.Length)]), 10f, p.Rng), Speed(p)));
                }
                if (match.Phase == SlicePhase.Arrow && match.ArrowAt != lastArrow)
                {
                    lastArrow = match.ArrowAt;
                    foreach (var p in players) if (p != null) Plan(p, match, level);
                }
                for (int k = 0; k < 2; k++)
                {
                    var p = players[k];
                    if (p == null) continue;
                    if (p.Profile.Masher) Mash(p, now, level);
                    // what the player does now: the cut's start passes (its capture time stays), the camera sends it late
                    for (int i = p.Planned.Count - 1; i >= 0; i--)
                        if (p.Planned[i].t <= now)
                        {
                            var c = p.Planned[i];
                            p.Planned.RemoveAt(i);
                            p.Sent.Add((c.t, c.d, c.speed, c.t + 0.12 + p.Rng.NextDouble() * 0.06));
                        }
                    p.Sent.Sort((x, y) => x.t.CompareTo(y.t));
                    while (p.Sent.Count > 0 && p.Sent[0].arrives <= now)
                    {
                        var c = p.Sent[0];
                        p.Sent.RemoveAt(0);
                        match.Cut(k, c.t, c.d, c.speed);
                    }
                    match.SawUntil(k, now - 0.15);
                    // a mixed-up player waits out the caution and cuts again, the right way this time
                    if (match.Phase == SlicePhase.Arrow && match.Sides[k].Stunned(now) && p.Planned.Count == 0 && !p.Profile.Masher)
                    {
                        double again = match.Sides[k].StunnedUntil + 0.25 + p.Rng.NextDouble() * 0.2 * (p.Profile.Reaction / 0.5f);
                        p.Planned.Add((again, Rotate(SliceLevel.DirectionOf(match.Way), p.Profile.AngleSd, p.Rng), Speed(p)));
                    }
                }
                match.Events.Clear();
            }
            r.Winner = match.Winner;
            r.Score0 = match.Sides[0].Points;
            r.Score1 = match.Sides[1].Points;
            r.Minutes = (float)(match.Time / 60.0);
            r.Things = match.Things;
            r.Wrong = match.Sides[0].Wrong;
            r.Early = match.Sides[0].Early;
            r.WindUps = match.Sides[0].WindUps;
            r.MeanReaction = match.Sides[0].MeanReaction;
            return r;
        }

        static float Speed(Player p) => p.Profile.SpeedMin + (float)p.Rng.NextDouble() * (p.Profile.SpeedMax - p.Profile.SpeedMin);

        /// <summary>The arrow showed: this player's cut (and a wind-up, or a mix-up first).</summary>
        static void Plan(Player p, SpeedSlice match, SliceLevel level)
        {
            var prof = p.Profile;
            if (prof.Masher || prof.Still) return;
            p.Planned.Clear();
            double start = match.ArrowAt + DisplayLag + Math.Max(0.2, prof.Reaction + Gauss(p.Rng) * prof.ReactionSd);
            float speed = Speed(p);
            var way = match.Way;
            if (p.Rng.NextDouble() < prof.Wrong)
            {
                var others = new List<SliceWay>();
                foreach (var w in level.Ways) if (w != way) others.Add(w);
                way = others[p.Rng.Next(others.Count)];
            }
            var d = Rotate(SliceLevel.DirectionOf(way), prof.AngleSd, p.Rng);
            if (p.Rng.NextDouble() < prof.WindUp)
            {
                // the sword drawn back quickly: the arrow's way back (raised for a chop: no cut the camera reports)
                var back = Rotate(-SliceLevel.DirectionOf(way), 15f, p.Rng);
                if (back.y < 0.55f) p.Planned.Add((start - 0.22 - p.Rng.NextDouble() * 0.08, back, speed * (0.6f + 0.3f * (float)p.Rng.NextDouble())));
            }
            p.Planned.Add((start, d, speed));
        }

        static void Mash(Player p, double now, SliceLevel level)
        {
            if (now < p.NextMash) return;
            p.NextMash = now + 0.35 + p.Rng.NextDouble() * 0.2;
            var ways = (SliceWay[])Enum.GetValues(typeof(SliceWay));
            p.Planned.Add((now, Rotate(SliceLevel.DirectionOf(ways[p.Rng.Next(ways.Length)]), 15f, p.Rng), Speed(p)));
        }

        static Vector2 Rotate(Vector2 v, float sdDegrees, System.Random rng)
        {
            float a = Gauss(rng) * sdDegrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        static float Gauss(System.Random rng)
        {
            double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
        }
    }
}
