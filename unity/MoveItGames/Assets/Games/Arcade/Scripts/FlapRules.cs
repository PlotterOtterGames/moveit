using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// A flap of both arms from the camera (Zogu!): both hands moving down together, quickly, is a flap; one hand alone,
    /// arms held still, lowered slowly or raised, and the pose model's glitches are not. Each hand's height goes through a
    /// median of its last three samples (a one-frame glitch never gets through) and a flap needs both hands faster than
    /// <see cref="DownSpeed"/> two samples running (a two-frame glitch is one step down, then one back: never two in a
    /// row), at 30 or the box's 15 samples a second for two players. A flap is ready again once both hands have come back
    /// up a little (or after half a second). Its strength follows how fast the arms came down (big flaps fly higher).
    /// Torso lengths relative to the shoulders, so it doesn't matter where the player stands.
    /// </summary>
    public sealed class FlapDetector
    {
        /// <summary>Both hands at least this fast downward (torso lengths a second), two samples running, is a flap.
        /// Lowering the arms in a second or so peaks at ~1.9; a child's small quick flap is ~3-5, a big one 5-8.</summary>
        public const float DownSpeed = 2.5f;
        /// <summary>Hands this far back up from their lowest point arm the next flap.</summary>
        public const float Rearm = 0.25f;

        readonly float[,] _raw = new float[2, 3];
        readonly float[] _y = new float[2], _lowest = new float[2], _lastV = new float[2];
        readonly int[] _fast = new int[2];
        int _samples;
        bool _armed = true;
        float _sinceFlap = 10f;

        public int Flaps { get; private set; }
        /// <summary>The last flap's strength, 0.6 .. 1.4.</summary>
        public float Strength { get; private set; }

        public void Reset()
        {
            _samples = 0;
            _armed = true;
            _sinceFlap = 10f;
            _fast[0] = _fast[1] = 0;
        }

        /// <summary>One sample of the body; true when a flap happened.</summary>
        public bool Update(StageBody body, float dt)
        {
            _sinceFlap += dt;
            if (body == null || !body.Sees(Part.LeftHand) || !body.Sees(Part.RightHand) || dt <= 0f)
            {
                _samples = 0;
                _fast[0] = _fast[1] = 0;
                return false;
            }
            float shoulders = body.Shoulders.y;
            float yl = body[Part.LeftHand].y - shoulders, yr = body[Part.RightHand].y - shoulders;
            int slot = _samples % 3;
            _raw[0, slot] = yl;
            _raw[1, slot] = yr;
            _samples++;
            if (_samples < 3)
            {
                for (int h = 0; h < 2; h++) _y[h] = _lowest[h] = h == 0 ? yl : yr;
                return false;
            }
            for (int h = 0; h < 2; h++)
            {
                float m = Median(_raw[h, 0], _raw[h, 1], _raw[h, 2]);
                float v = (m - _y[h]) / dt;
                _y[h] = m;
                _lowest[h] = Mathf.Min(_lowest[h], m);
                _fast[h] = v < -DownSpeed ? _fast[h] + 1 : 0;
                _lastV[h] = v;
            }
            if (!_armed && (_sinceFlap > 0.5f || _y[0] - _lowest[0] > Rearm && _y[1] - _lowest[1] > Rearm)) _armed = true;
            if (_armed && _fast[0] >= 2 && _fast[1] >= 2)
            {
                _armed = false;
                _sinceFlap = 0f;
                _lowest[0] = _y[0];
                _lowest[1] = _y[1];
                Strength = Mathf.Clamp(-(_lastV[0] + _lastV[1]) * 0.5f / 5f, 0.6f, 1.4f);
                Flaps++;
                return true;
            }
            return false;
        }

        static float Median(float a, float b, float c) => Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), c));
    }

    /// <summary>
    /// Zogu! (flap your arms to fly a little bird over the fun fair at night, after Kinect Adventures' Space Pop and Wii
    /// Fit Plus's bird flight; its obstacles since 2026-11-23, the user: "need some physical looking obstacles and not
    /// clouds, need to make it more challenging in multiplayer"): the bird flies on by itself; every flap of both arms
    /// lifts it, and it glides down slowly between flaps. Stars to collect (a chain of them without a bump is worth more),
    /// balloons to pop, rings to fly through, and from the 4th second the fair's own things in the way: striped poles
    /// rising from below (over them), hot-air balloons (under them), gates of both (through the gap), a slalom; a line of
    /// stars always shows the way past. A bump knocks the bird back and down for a moment and costs a few points and the
    /// chain (no game over). The sky's height is 0 (the ground) to 1 (the top); along it, distance in the same units.
    /// Two players: two birds side by side in one sky. Each has their own stars in their colour, their lines at heights
    /// far apart, so the two ways cross; gold stars and the rings go to whoever gets there first; the birds bump into each
    /// other; the obstacles come more often and a little quicker.
    /// </summary>
    public sealed class FlapRules : MachineRules
    {
        public override Machine Booth => Machine.Flap;

        public enum ThingKind { Star, Balloon, Ring, Pole, HotAir }

        public const float Gravity = 1.2f, Lift = 0.62f, MaxRise = 0.95f, MaxFall = 0.85f;
        public const float Ground = 0.07f, Ceiling = 0.94f, BirdRadius = 0.07f;
        /// <summary>Where the birds are on the screen (distance ahead of the left edge, in sky heights), and how much
        /// sky is ahead of them.</summary>
        public const float BirdX = 0.55f, Ahead = 1.4f;
        public const int StarPoints = 10, GoldPoints = 15, BalloonPoints = 25, RingPoints = 30, BumpPoints = -10;
        /// <summary>A star's points go up by this for every <see cref="ChainStep"/> in a row without a bump (at most 3x).</summary>
        public const int ChainBonus = 5, ChainStep = 5;
        public const float Tumble = 0.7f;
        /// <summary>The obstacles in sky units: a pole's half width (it rises from below the sky to its top); a hot-air
        /// balloon's envelope (an ellipse round its middle) and the basket hanging under it on its ropes (half width, from
        /// the middle down to the basket's bottom).</summary>
        public const float PoleHalf = 0.03f, EnvelopeRx = 0.11f, EnvelopeRy = 0.14f, BasketHalf = 0.035f, BasketBottom = 0.26f;
        /// <summary>The bird's radius against the obstacles (a little forgiving: a graze of its feathers isn't a bump).</summary>
        public const float HitRadius = BirdRadius * 0.75f;
        /// <summary>No obstacles before this second (the first patterns are only stars).</summary>
        public const float ObstaclesFrom = 4f;
        /// <summary>Two birds bump into each other at most this often (seconds).</summary>
        public const float NudgeEvery = 0.9f;

        public sealed class Bird
        {
            public float Y = 0.5f, Vy, Stunned, FlapAge = 9f, Tilt;
            public int Stars, Balloons, Rings, Bumps, Flaps, Chain, BestChain, Nudges;
            /// <summary>Two players fly a little apart in distance, so both birds show.</summary>
            public float Offset;
            /// <summary>Knocked back by a bump (sky units behind its place); it flies back up to its place.</summary>
            public float Push;
            public float NudgedAt = -9f;
        }

        public sealed class Thing
        {
            public int Id, Variant;
            public ThingKind Kind;
            public float X, Y, Phase;
            /// <summary>A star's player (-1 = anyone's: gold; 0 or 1 = that player's own, in their colour).</summary>
            public int Owner = -1;
            /// <summary>A pole's top; a hot-air balloon's resting middle (it bobs a little round it).</summary>
            public float Top;
            public bool Done;
            public int TakenBy = -1;
            public float DoneAge;
            public float Radius => Kind switch { ThingKind.Star => 0.065f, ThingKind.Balloon => 0.075f, ThingKind.Ring => 0.085f, _ => 0.1f };
            public bool Obstacle => Kind is ThingKind.Pole or ThingKind.HotAir;
            /// <summary>A hot-air balloon's lowest point (its basket's bottom), a pole's top.</summary>
            public float Bottom => Kind == ThingKind.HotAir ? Y - BasketBottom : Top;
        }

        public readonly Bird[] Birds;
        public readonly FlapDetector[] Detectors;
        public readonly List<Thing> Things = new List<Thing>();
        /// <summary>How far the sky has scrolled.</summary>
        public float Distance { get; private set; }
        public float Speed => Mathf.Lerp(0.42f, 0.7f, Progress) * (Players == 2 ? 1.06f : 1f);
        readonly System.Random _rng;
        float _nextPattern = 0.6f;
        int _ids, _ownerTurn;

        public FlapRules(int players, float duration = 60f, int seed = 1) : base(players, duration)
        {
            _rng = new System.Random(seed);
            Birds = new Bird[Players];
            Detectors = new FlapDetector[Players];
            for (int p = 0; p < Players; p++)
            {
                // two birds close enough in distance to bump into each other, apart enough that both show
                Birds[p] = new Bird { Offset = Players == 2 ? (p == 0 ? 0.05f : -0.05f) : 0f, Y = Players == 2 ? (p == 0 ? 0.6f : 0.4f) : 0.5f };
                Detectors[p] = new FlapDetector();
            }
        }

        /// <summary>The share of patterns that bring obstacles (more as the minute goes on, more for two players).</summary>
        float ObstacleShare(float k) => Mathf.Lerp(0.42f, 0.62f, k) + (Players == 2 ? 0.12f : 0f);
        /// <summary>Half a gate's gap.</summary>
        public float GapHalf => Mathf.Lerp(0.19f, 0.15f, Progress);

        /// <summary>A flap from the keys or a test: player <paramref name="p"/> flaps with <paramref name="strength"/>.</summary>
        public void Flap(int p, float strength = 1f)
        {
            var bird = Birds[p];
            if (bird.Stunned > 0f) return;
            // a flap always lifts it by about the same (still rising, a little more): steady hops a child can steer with
            bird.Vy = Mathf.Min(MaxRise, Mathf.Max(bird.Vy, 0f) * 0.5f + Lift * Mathf.Clamp(strength, 0.6f, 1.4f));
            bird.FlapAge = 0f;
            bird.Flaps++;
            Emit(EventKind.Flap, p, new Vector2(BirdAt(p), bird.Y));
        }

        public float BirdAt(int p) => Distance + Birds[p].Offset + Birds[p].Push;

        protected override void OnStep(float dt, StageBody[] bodies)
        {
            Distance += Speed * dt;
            Spawn();
            foreach (var t in Things)
            {
                t.Phase += dt;
                if (t.Done) t.DoneAge += dt;
                if (t.Kind == ThingKind.HotAir) t.Y = t.Top + Mathf.Sin(t.Phase * 0.9f) * 0.02f;
            }
            for (int p = 0; p < Players; p++)
            {
                if (Detectors[p].Update(BodyOf(bodies, p), dt)) Flap(p, Detectors[p].Strength);
                Fly(p, dt);
            }
            Nudge();
            Things.RemoveAll(t => t.X < Distance - BirdX - 0.3f || t.Done && t.DoneAge > 0.7f);
        }

        void Fly(int p, float dt)
        {
            var bird = Birds[p];
            bird.FlapAge += dt;
            bird.Push = Mathf.MoveTowards(bird.Push, 0f, 0.14f * dt);
            if (bird.Stunned > 0f)
            {
                bird.Stunned -= dt;
                bird.Vy = Mathf.Max(bird.Vy - Gravity * 1.3f * dt, -MaxFall);
            }
            else bird.Vy = Mathf.Max(bird.Vy - Gravity * dt, -MaxFall * (bird.FlapAge < 0.4f ? 1f : 0.55f));   // gliding between flaps
            bird.Y += bird.Vy * dt;
            if (bird.Y < Ground)
            {
                bird.Y = Ground;
                bird.Vy = 0f;
            }
            if (bird.Y > Ceiling)
            {
                bird.Y = Ceiling;
                bird.Vy = Mathf.Min(bird.Vy, 0f);
            }
            bird.Tilt = Mathf.Lerp(bird.Tilt, Mathf.Clamp(bird.Vy * 30f, -35f, 35f), Mathf.Clamp01(dt * 8f));
            float x = BirdAt(p);
            foreach (var t in Things)
            {
                if (t.Done) continue;
                float dx = t.X - x, dy = t.Y - bird.Y;
                switch (t.Kind)
                {
                    case ThingKind.Star when (t.Owner < 0 || t.Owner == p) && dx * dx + dy * dy <= Sq(t.Radius + BirdRadius):
                        bird.Stars++;
                        bird.Chain++;
                        bird.BestChain = Mathf.Max(bird.BestChain, bird.Chain);
                        int points = (t.Owner < 0 && Players == 2 ? GoldPoints : StarPoints) + ChainBonus * Mathf.Min(3, (bird.Chain - 1) / ChainStep);
                        Take(p, t, bird.Chain, points, EventKind.Star);
                        break;
                    case ThingKind.Balloon when dx * dx + dy * dy <= Sq(t.Radius + BirdRadius):
                        bird.Balloons++;
                        Take(p, t, 0, BalloonPoints, EventKind.Pop);
                        break;
                    case ThingKind.Ring when Mathf.Abs(dx) < 0.03f && Mathf.Abs(dy) <= t.Radius - 0.01f:
                        bird.Rings++;
                        Take(p, t, 0, RingPoints, EventKind.Ring);
                        break;
                    case ThingKind.Pole:
                    case ThingKind.HotAir:
                        if (bird.Stunned <= 0f && Hits(t, x, bird.Y)) Bump(p, bird, t, x);
                        break;
                }
            }
        }

        /// <summary>Does a bird at (<paramref name="x"/>, <paramref name="y"/>) touch obstacle <paramref name="t"/>?</summary>
        public static bool Hits(Thing t, float x, float y)
        {
            const float r = HitRadius;
            if (t.Kind == ThingKind.Pole) return Gap(x, y, t.X - PoleHalf, t.X + PoleHalf, -1f, t.Top) < r;
            if (t.Kind != ThingKind.HotAir) return false;
            float ex = (x - t.X) / (EnvelopeRx + r), ey = (y - t.Y) / (EnvelopeRy + r);
            if (ex * ex + ey * ey < 1f) return true;
            // the basket and its ropes up to the envelope
            return Gap(x, y, t.X - BasketHalf, t.X + BasketHalf, t.Y - BasketBottom, t.Y - EnvelopeRy + 0.02f) < r;
        }

        /// <summary>How far a point is outside a box (0 inside).</summary>
        static float Gap(float x, float y, float x0, float x1, float y0, float y1)
        {
            float dx = Mathf.Max(0f, Mathf.Max(x0 - x, x - x1)), dy = Mathf.Max(0f, Mathf.Max(y0 - y, y - y1));
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        void Bump(int p, Bird bird, Thing t, float x)
        {
            bird.Bumps++;
            bird.Stunned = Tumble;
            bird.Vy = -0.3f;
            bird.Push = -0.09f;
            bird.Chain = 0;
            Add(p, BumpPoints);
            Emit(EventKind.Bump, p, new Vector2(x, bird.Y), BumpPoints, item: t.Id, variant: (int)t.Kind);
        }

        /// <summary>Two birds that meet push each other apart (the upper one up, the lower one down): no harm done.</summary>
        void Nudge()
        {
            if (Players < 2) return;
            Bird a = Birds[0], b = Birds[1];
            float dx = BirdAt(0) - BirdAt(1), dy = a.Y - b.Y, d = 2f * BirdRadius * 0.9f;
            if (dx * dx + dy * dy >= d * d || Time - a.NudgedAt < NudgeEvery) return;
            Bird upper = dy >= 0f ? a : b, lower = dy >= 0f ? b : a;
            upper.Vy = Mathf.Max(upper.Vy, 0.42f);
            lower.Vy = Mathf.Min(lower.Vy, -0.42f);
            a.NudgedAt = b.NudgedAt = Time;
            a.Nudges++;
            b.Nudges++;
            Emit(EventKind.Touch, dy >= 0f ? 0 : 1, new Vector2((BirdAt(0) + BirdAt(1)) / 2f, (a.Y + b.Y) / 2f));
        }

        static float Sq(float v) => v * v;

        void Take(int p, Thing t, int combo, int points, EventKind kind)
        {
            t.Done = true;
            t.TakenBy = p;
            t.DoneAge = 0f;
            Add(p, points);
            Emit(kind, p, new Vector2(t.X, t.Y), points, combo, t.Id, t.Variant);
        }

        /// <summary>Patterns ahead of the birds: stars, a ring, balloons; and from <see cref="ObstaclesFrom"/> the fair's
        /// obstacles, each with its line of stars showing the way past.</summary>
        void Spawn()
        {
            float front = Distance + Ahead;
            float k = Progress;
            while (_nextPattern < front && Left > 1.5f)
            {
                float start = Mathf.Max(_nextPattern, Distance + 0.8f);
                bool obstacle = Time >= ObstaclesFrom && _rng.NextDouble() < ObstacleShare(k);
                float end = obstacle ? Obstacles(start, k) : Free(start);
                _nextPattern = end + Mathf.Lerp(0.35f, 0.15f, k);
            }
        }

        float Free(int pattern, float start, float mid, int owner)
        {
            switch (pattern)
            {
                case 0:   // an arc of stars
                    for (int i = 0; i < 5; i++) Star(start + i * 0.13f, Mathf.Clamp(mid + 0.16f * Mathf.Sin(i / 4f * Mathf.PI), 0.2f, 0.88f), owner);
                    return start + 0.55f;
                case 1:   // a line going up or down
                    float slope = _rng.NextDouble() < 0.5 ? 0.07f : -0.07f;
                    for (int i = 0; i < 5; i++) Star(start + i * 0.13f, Mathf.Clamp(mid + slope * (i - 2), 0.2f, 0.88f), owner);
                    return start + 0.5f;
                case 2:   // a ring with stars leading into it
                    Star(start, mid, owner);
                    Star(start + 0.12f, mid, owner);
                    Place(ThingKind.Ring, start + 0.32f, mid);
                    return start + 0.45f;
                case 3:   // balloons at two heights
                    Place(ThingKind.Balloon, start, Mathf.Clamp(mid + 0.18f, 0.28f, 0.85f), _rng.Next(4));
                    Place(ThingKind.Balloon, start + 0.3f, Mathf.Clamp(mid - 0.18f, 0.28f, 0.85f), _rng.Next(4));
                    return start + 0.4f;
                default:  // a dive: high, low, high
                    for (int i = 0; i < 6; i++) Star(start + i * 0.12f, Mathf.Clamp(0.5f + 0.3f * Mathf.Cos(i / 5f * Mathf.PI * 2f), 0.2f, 0.88f), owner);
                    return start + 0.6f;
            }
        }

        /// <summary>A free pattern (no obstacles): one player's gold stars; for two, the arcs and lines once in each
        /// bird's colour, at heights far apart (one bird's way crosses the other's).</summary>
        float Free(float start)
        {
            int pattern = _rng.Next(Time < 4f ? 2 : 5);
            float mid = Range(_rng, 0.25f, 0.75f);
            if (Players == 1 || pattern >= 2) return Free(pattern, start, mid, -1) + 0.35f;
            int first = _ownerTurn++ % 2;
            float apart = Range(_rng, 0.3f, 0.42f);
            float other = mid > 0.5f ? Mathf.Max(0.2f, mid - apart) : Mathf.Min(0.8f, mid + apart);
            return Mathf.Max(Free(pattern, start, mid, first), Free(pattern, start + 0.065f, other, 1 - first)) + 0.35f;
        }

        /// <summary>An obstacle and its stars (gold: anyone's): a pole to fly over, a hot-air balloon to fly under, a gate
        /// to fly through, and from a third of the way in a slalom (over a pole, then under a balloon).</summary>
        float Obstacles(float start, float k)
        {
            int kind = _rng.Next(k < 0.33f ? 3 : 4);
            float x = start + 0.3f;
            switch (kind)
            {
                case 0:
                {
                    float top = Range(_rng, 0.3f, Mathf.Lerp(0.5f, 0.6f, k));
                    Pole(x, top);
                    for (int i = 0; i < 5; i++) Star(x - 0.24f + i * 0.12f, Mathf.Min(0.88f, top + 0.12f + 0.06f * Mathf.Sin(i / 4f * Mathf.PI)), -1);
                    return start + 0.85f;
                }
                case 1:
                {
                    float bottom = Range(_rng, 0.48f, 0.66f);
                    HotAir(x, bottom);
                    for (int i = 0; i < 4; i++) Star(x - 0.18f + i * 0.12f, bottom - 0.14f, -1);
                    return start + 0.95f;
                }
                case 2:
                {
                    float g = Range(_rng, 0.36f, 0.62f), half = GapHalf;
                    Pole(x, g - half);
                    HotAir(x, g + half);
                    for (int i = 0; i < 3; i++) Star(x - 0.12f + i * 0.12f, g, -1);
                    return start + 0.95f;
                }
                default:
                {
                    float top = Range(_rng, 0.3f, 0.42f), bottom = Range(_rng, 0.52f, 0.64f);
                    float x2 = x + 0.58f;
                    Pole(x, top);
                    HotAir(x2, bottom);
                    for (int i = 0; i < 3; i++) Star(x - 0.12f + i * 0.12f, top + 0.13f, -1);
                    for (int i = 0; i < 2; i++) Star(x2 - 0.06f + i * 0.12f, bottom - 0.14f, -1);
                    return start + 1.45f;
                }
            }
        }

        void Star(float x, float y, int owner) => Place(ThingKind.Star, x, y).Owner = owner;

        void Pole(float x, float top) => Place(ThingKind.Pole, x, top).Top = top;

        /// <summary>A hot-air balloon whose basket's bottom is at <paramref name="bottom"/>.</summary>
        void HotAir(float x, float bottom)
        {
            var t = Place(ThingKind.HotAir, x, bottom + BasketBottom, _rng.Next(3));
            t.Top = t.Y;
        }

        Thing Place(ThingKind kind, float x, float y, int variant = 0)
        {
            var t = new Thing { Id = ++_ids, Kind = kind, X = x, Y = y, Variant = variant, Phase = Range(_rng, 0f, 6.28f) };
            Things.Add(t);
            return t;
        }
    }
}
