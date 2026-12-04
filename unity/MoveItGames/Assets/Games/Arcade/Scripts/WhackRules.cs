using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// Godit! (whack-a-mole; reworked 2026-11-22, the user: "godit should only be horizontal with the hitting"): the
    /// fairground's cabinet, five holes in one row across the player's reach (Bob's Space Racers' Whac-A-Mole has five in
    /// a row too), and a mallet in each hand. The hands move along the row (only sideways: every hole is at the same
    /// height) and a mole is bonked by bringing a hand down onto it: the hand's height crossing <see cref="TableY"/>
    /// (belly height) on the way down, over the mole's hole. The hand must come back up past the line again to strike
    /// again, so a hand resting low doesn't bonk whatever comes up under it, and sweeping sideways down low bonks nothing.
    /// The columns touch (a strike anywhere along the row lands in a hole), the outer ones reach further out.
    ///
    /// The pose model's glitches: each hand goes through a median of its last three samples (a jump of one frame never
    /// gets through), and a strike needs the median above the line before (two samples). Golden moles are worth three;
    /// from the 10th second hedgehogs come up too (a strike on one costs points and a moment's daze); moles in a row raise
    /// the points (x2 after 4, x3 after 8, x4 after 12); the last <see cref="FrenzyTime"/> seconds are the frenzy (moles
    /// quicker and more of them, points doubled). A strike on an empty hole is just the table (no penalty).
    /// </summary>
    public sealed class WhackRules : MachineRules
    {
        public override Machine Booth => Machine.Whack;

        /// <summary>The holes along the row, torso lengths from where the hips stood (the spread applied).</summary>
        public static readonly float[] Holes = { -1.2f, -0.6f, 0f, 0.6f, 1.2f };
        /// <summary>The strike line: a hand coming down past it over a hole strikes (torso lengths above the hips).</summary>
        public const float TableY = 0.55f;
        /// <summary>A hand must be this far above the line to be lifted (ready to strike again).</summary>
        public const float Lift = 0.08f;
        /// <summary>How far past the outer holes a strike still lands in them.</summary>
        public const float OuterReach = 0.45f;
        public const float RiseTime = 0.14f, SinkTime = 0.18f, HitShow = 0.55f;
        public const int MolePoints = 10, GoldPoints = 30, HedgehogPoints = -20;
        public const float GoldChance = 0.09f, Daze = 0.6f, FrenzyTime = 10f;

        public enum Kind { Mole, Gold, Hedgehog }
        public enum State { Rising, Up, Hit, Sinking }

        public sealed class Critter
        {
            public int Id, Hole;
            public Kind Kind;
            public State State;
            public float StateTime, UpFor;
            /// <summary>How far out of its hole, 0..1 (drawing).</summary>
            public float Out => State switch
            {
                State.Rising => Mathf.Clamp01(StateTime / RiseTime),
                State.Sinking => 1f - Mathf.Clamp01(StateTime / SinkTime),
                State.Hit => 1f - Mathf.Clamp01((StateTime - 0.25f) / (HitShow - 0.25f)),
                _ => 1f,
            };
        }

        /// <summary>One hand's strike state: its last three samples (the median), whether it's lifted (ready).</summary>
        public sealed class HandState
        {
            public readonly Vector2[] Raw = new Vector2[3];
            public int Samples;
            public Vector2 At;
            public bool Lifted, Seen;
            public float LastStrike = -9f;
            public int LastHole = -1;

            public void Reset()
            {
                Samples = 0;
                Lifted = false;
                Seen = false;
            }
        }

        public sealed class Board
        {
            public readonly List<Critter> Critters = new List<Critter>();
            public readonly float[] HoleFreeAt = new float[Holes.Length];
            public readonly HandState[] Hands = { new HandState(), new HandState() };
            public readonly System.Random Rng;
            public float NextSpawn = 0.8f, Dazed;
            public int Combo, BestCombo, Hits, Golds, Escapes, Hedgehogs, Strikes, LastHole = -1;
            public Board(int seed) => Rng = new System.Random(seed);
            /// <summary>The points a mole is worth now: x1, x2 after 4 in a row, x3 after 8, x4 after 12.</summary>
            public int Multiplier => 1 + Mathf.Min(3, Combo / 4);
        }

        public readonly Board[] Boards;
        /// <summary>The holes' spread (1; two players' cabinets are narrower: 0.8).</summary>
        public readonly float Spread;
        int _ids;
        bool _frenzyAnnounced;

        public WhackRules(int players, float duration = 60f, int seed = 1, float spread = 1f) : base(players, duration)
        {
            Spread = spread;
            Boards = new Board[Players];
            for (int p = 0; p < Players; p++) Boards[p] = new Board(seed);
        }

        /// <summary>The last seconds: quicker moles, double points.</summary>
        public bool Frenzy => Time >= Duration - FrenzyTime;

        // the ramp (k = 0 .. 1 over the booth's minute)
        float SpawnEvery(float k) => Mathf.Lerp(1.1f, 0.55f, k) * (Frenzy ? 0.6f : 1f);
        float UpTime(float k) => Mathf.Lerp(1.7f, 0.95f, k) * (Frenzy ? 0.85f : 1f);
        int MaxUp(float k) => Frenzy ? 4 : k < 0.25f ? 1 : k < 0.6f ? 2 : 3;
        float HedgehogChance(float k) => Time < 10f ? 0f : Mathf.Lerp(0.12f, 0.2f, k);

        public float HoleX(int h) => Holes[h] * Spread;

        /// <summary>The hole a strike at <paramref name="x"/> lands in (the columns touch; past the ends it still counts a
        /// little way), or -1.</summary>
        public int HoleAt(float x)
        {
            float half = 0.3f * Spread;
            for (int h = 0; h < Holes.Length; h++)
            {
                float lo = HoleX(h) - half - (h == 0 ? OuterReach : 0f);
                float hi = HoleX(h) + half + (h == Holes.Length - 1 ? OuterReach : 0f);
                if (x >= lo && x < hi) return h;
            }
            return -1;
        }

        public Vector2 HolePoint(int h) => new Vector2(HoleX(h), TableY);

        protected override void OnStep(float dt, StageBody[] bodies)
        {
            float k = Progress;
            if (Frenzy && !_frenzyAnnounced)
            {
                _frenzyAnnounced = true;
                for (int p = 0; p < Players; p++) Emit(EventKind.Frenzy, p, new Vector2(0f, TableY));
            }
            for (int p = 0; p < Players; p++)
            {
                var b = Boards[p];
                var body = BodyOf(bodies, p);
                b.Dazed = Mathf.Max(0f, b.Dazed - dt);
                b.NextSpawn -= dt;
                int up = 0;
                foreach (var c in b.Critters)
                    if (c.State is State.Rising or State.Up) up++;
                if (b.NextSpawn <= 0f && up < MaxUp(k) && Spawn(p, b, k)) b.NextSpawn = SpawnEvery(k) * Range(b.Rng, 0.75f, 1.25f);
                else if (b.NextSpawn <= 0f) b.NextSpawn = 0.1f;
                Advance(p, b, dt);
                Hands(p, b, body);
            }
        }

        bool Spawn(int p, Board b, float k)
        {
            var free = new List<int>();
            for (int h = 0; h < Holes.Length; h++)
            {
                if (Time < b.HoleFreeAt[h] || h == b.LastHole) continue;
                bool taken = false;
                foreach (var c in b.Critters)
                    if (c.Hole == h) taken = true;
                if (!taken) free.Add(h);
            }
            if (free.Count == 0) return false;
            int hole = free[b.Rng.Next(free.Count)];
            double roll = b.Rng.NextDouble();
            var kind = roll < HedgehogChance(k) ? Kind.Hedgehog : roll < HedgehogChance(k) + GoldChance ? Kind.Gold : Kind.Mole;
            var critter = new Critter { Id = ++_ids, Hole = hole, Kind = kind, State = State.Rising, UpFor = UpTime(k) * Range(b.Rng, 0.85f, 1.15f) };
            b.Critters.Add(critter);
            b.LastHole = hole;
            Emit(EventKind.Spawn, p, HolePoint(hole), item: critter.Id, variant: (int)kind);
            return true;
        }

        void Advance(int p, Board b, float dt)
        {
            for (int i = b.Critters.Count - 1; i >= 0; i--)
            {
                var c = b.Critters[i];
                c.StateTime += dt;
                switch (c.State)
                {
                    case State.Rising when c.StateTime >= RiseTime:
                        c.State = State.Up;
                        c.StateTime = 0f;
                        break;
                    case State.Up when c.StateTime >= c.UpFor:
                        c.State = State.Sinking;
                        c.StateTime = 0f;
                        if (c.Kind != Kind.Hedgehog)
                        {
                            b.Escapes++;
                            b.Combo = 0;
                            Emit(EventKind.Escape, p, HolePoint(c.Hole), item: c.Id, variant: (int)c.Kind);
                        }
                        break;
                    case State.Hit when c.StateTime >= HitShow:
                    case State.Sinking when c.StateTime >= SinkTime:
                        b.HoleFreeAt[c.Hole] = Time + 0.3f;
                        b.Critters.RemoveAt(i);
                        break;
                }
            }
        }

        static Part HandPart(int h) => h == 0 ? Part.LeftHand : Part.RightHand;

        static float Median(float a, float b, float c) => Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), c));

        void Hands(int p, Board b, StageBody body)
        {
            for (int h = 0; h < 2; h++)
            {
                var s = b.Hands[h];
                var part = HandPart(h);
                if (body == null || !body.Sees(part))
                {
                    s.Reset();
                    continue;
                }
                s.Raw[s.Samples % 3] = body[part];
                s.Samples++;
                if (s.Samples < 3)
                {
                    s.At = body[part];
                    s.Seen = true;
                    s.Lifted = s.At.y > TableY + Lift;
                    continue;
                }
                var at = new Vector2(Median(s.Raw[0].x, s.Raw[1].x, s.Raw[2].x), Median(s.Raw[0].y, s.Raw[1].y, s.Raw[2].y));
                float before = s.At.y;
                s.At = at;
                s.Seen = true;
                if (at.y > TableY + Lift)
                {
                    s.Lifted = true;
                    continue;
                }
                // coming down past the line, lifted before: a strike where the hand is along the row
                if (!s.Lifted || at.y > TableY || before <= TableY) continue;
                s.Lifted = false;
                Strike(p, b, h, at.x);
            }
        }

        void Strike(int p, Board b, int hand, float x)
        {
            int hole = HoleAt(x);
            var s = b.Hands[hand];
            s.LastStrike = Time;
            s.LastHole = hole;
            b.Strikes++;
            if (hole < 0 || b.Dazed > 0f)
            {
                Emit(EventKind.Thunk, p, new Vector2(x, TableY), item: -1, hand: hand);
                return;
            }
            Critter target = null;
            foreach (var c in b.Critters)
                if (c.Hole == hole && c.State is State.Rising or State.Up) target = c;
            if (target == null)
            {
                Emit(EventKind.Thunk, p, HolePoint(hole), item: -1, variant: hole, hand: hand);
                return;
            }
            Bonk(p, b, target, hand);
        }

        void Bonk(int p, Board b, Critter c, int hand)
        {
            c.State = State.Hit;
            c.StateTime = 0f;
            var at = HolePoint(c.Hole);
            if (c.Kind == Kind.Hedgehog)
            {
                b.Hedgehogs++;
                b.Combo = 0;
                b.Dazed = Daze;
                Add(p, HedgehogPoints);
                Emit(EventKind.Bad, p, at, HedgehogPoints, item: c.Id, variant: (int)c.Kind, hand: hand);
                return;
            }
            b.Combo++;
            b.BestCombo = Mathf.Max(b.BestCombo, b.Combo);
            int points = (c.Kind == Kind.Gold ? GoldPoints : MolePoints) * b.Multiplier * (Frenzy ? 2 : 1);
            if (c.Kind == Kind.Gold) b.Golds++;
            b.Hits++;
            Add(p, points);
            Emit(c.Kind == Kind.Gold ? EventKind.Gold : EventKind.Hit, p, at, points, b.Combo, c.Id, (int)c.Kind, hand: hand);
        }
    }
}
