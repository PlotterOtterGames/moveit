using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>The balls the coach throws, each its own look, sound, speed and size (Wii's box_ball.brres has a tennis
    /// ball, a baseball, a golf ball and a bowling ball among others).</summary>
    public enum BallKind
    {
        /// <summary>Light and slow, its path bending (the curving levels).</summary>
        PingPong,
        Tennis,
        /// <summary>Quicker than a tennis ball.</summary>
        Baseball,
        /// <summary>Small and quick.</summary>
        Golf,
        /// <summary>Big and slow, thrown with both hands: a big lean or a duck.</summary>
        Bowling,
    }

    public enum BallState
    {
        /// <summary>The coach's wind-up (the tell): not thrown yet.</summary>
        Coming,
        Flying,
        Dodged,
        Hit,
    }

    /// <summary>One ball: when the coach starts its throw, lets it go and when it arrives at the hero (drill time),
    /// where it goes (fixed as it leaves his hand).</summary>
    public sealed class ThrownBall
    {
        public BallKind Kind;
        /// <summary>The coach's hand: 0 his left (the screen's right: he faces the hero), 1 his right, 2 both.</summary>
        public int Hand;
        public double WindUpAt, ReleaseAt, ArrivesAt, JudgedAt;
        /// <summary>Its aim's offset from the head the coach sees: zero, or a side ball beside it.</summary>
        public Vector2 Offset;
        /// <summary>Where it goes (metres in the hero's head's frame: x = the screen's right, y up; zero = where the head
        /// stands), fixed at <see cref="ReleaseAt"/>.</summary>
        public Vector2 Aim;
        /// <summary>How far its path bows sideways at mid-flight (m, signed; drawing only: it still goes to its aim).</summary>
        public float Curve;
        /// <summary>How close to its line it still hits (m).</summary>
        public float Radius;
        public BallState State;
        /// <summary>Where the head was when it was judged.</summary>
        public Vector2 Head;
        public int Throw;
    }

    /// <summary>
    /// Dodging, Wii Sports Boxing's Tamayoke (docs/wii-boxing.md; its table at 0x803CA510, read again 2026-12-07): the coach
    /// throws balls at the hero's head until the third one hits (at most <see cref="Seconds"/>); lean or duck so the head
    /// isn't where the ball goes. The score is dodged minus hit (never below zero), Wii's own; the throws get harder as it
    /// climbs (ten levels, Wii's numbers; a whole-body lean seen by a camera is slower than Wii's tilted remote, so a
    /// minute reached only the middle levels and every good player scored the same: the third hit ends it instead):
    /// <list type="bullet">
    /// <item>each level's ball speed (0.8, 1, 1.1, 1.1, 1.3, 2, 0.7, 2, 1.5, 2), its spin (the path's bend), the pause
    /// after a throw (Wii's 20, 16, 4, 8, 2, 3, 3, 5, 10, 5 frames), the score past which the next level starts (3, 6,
    /// 10, 15, 25, 35, 40, 50, 55), the chance of a special ball (a bowling ball or a golf ball) and its two patterns (one
    /// most of the time, the other three times in ten): 1 one ball, 2 two balls (the second beside the head), 3 the same
    /// with a baseball beside it;</item>
    /// <item>a ball is aimed at the head as the camera last showed it when it leaves the coach's hand (his wind-up is the
    /// tell); a ball beside the head says which way not to go; what the camera saw in the quarter second before it
    /// arrives decides (<see cref="Window"/>; the arrival waits for the camera's news, as <see cref="Bout"/>'s punches
    /// do), with <see cref="Bout.Meets"/>' geometry: the head out of the ball's reach (<see cref="ThrownBall.Radius"/>) at
    /// any moment of it = dodged.</item>
    /// </list>
    /// </summary>
    public sealed class DodgeDrill : Drill
    {
        public struct DodgeLevel
        {
            public float Speed, Spin;
            /// <summary>Wii's extra pause after a throw (frames of 60 a second).</summary>
            public int Pause;
            /// <summary>The score past which the next level starts.</summary>
            public int Next;
            /// <summary>Chance of a special ball (a bowling ball or a golf ball, half each).</summary>
            public float Special;
            /// <summary>The throw's pattern seven times in ten, and three times in ten.</summary>
            public int Pattern, PatternRare;

            public DodgeLevel(float speed, float spin, int pause, int next, float special, int pattern, int rare)
            {
                Speed = speed;
                Spin = spin;
                Pause = pause;
                Next = next;
                Special = special;
                Pattern = pattern;
                PatternRare = rare;
            }
        }

        /// <summary>Wii's ten levels (SP2E01's SportsPackUP.dol, 0x803CA510, 0x18 bytes a level).</summary>
        public static readonly DodgeLevel[] Levels =
        {
            new DodgeLevel(0.8f, 0.1f, 20, 3, 0f, 1, 1),
            new DodgeLevel(1.0f, 0.1f, 16, 6, 0f, 1, 1),
            new DodgeLevel(1.1f, 0.5f, 4, 10, 0.1f, 2, 1),
            new DodgeLevel(1.1f, 0.6f, 8, 15, 0.4f, 3, 1),
            new DodgeLevel(1.3f, 1.0f, 2, 25, 0.6f, 3, 3),
            new DodgeLevel(2.0f, 0.3f, 3, 35, 0.1f, 1, 3),
            new DodgeLevel(0.7f, 1.5f, 3, 40, 0.1f, 3, 1),
            new DodgeLevel(2.0f, 0.3f, 5, 50, 0.5f, 3, 1),
            new DodgeLevel(1.5f, 0f, 10, 55, 0f, 3, 2),
            new DodgeLevel(2.0f, 1.0f, 5, 1000, 0.25f, 1, 1),
        };

        /// <summary>The most it lasts (s): the coach tires.</summary>
        public const float Seconds = 100f;
        /// <summary>The hit that ends it.</summary>
        public const int Lives = 3;
        /// <summary>A dodge counts if the camera saw it at any moment this long (s) before the ball arrived.</summary>
        public const float Window = 0.25f;
        /// <summary>A second ball beside the head: this far beside it (m), let go this long after the first (s).</summary>
        public const float SideOffset = 0.24f, SecondDelay = 0.14f;
        /// <summary>After a throw (all its balls judged): a breather (s), more after a hit.</summary>
        public const float Gap = 0.35f, HitGap = 0.5f;

        public int Level { get; private set; }
        public int Dodges { get; private set; }
        public int Hits { get; private set; }
        public int Throws { get; private set; }
        /// <summary>Every ball thrown (the view draws the recent ones).</summary>
        public readonly List<ThrownBall> Balls = new List<ThrownBall>();
        /// <summary>The newest throw's balls start at this index in <see cref="Balls"/>.</summary>
        public int ThrowStart { get; private set; }

        double _nextThrow = double.MaxValue;
        bool _throwHit;

        public DodgeDrill(int seed) : base(DrillKind.Dodge, Seconds, seed) { }

        /// <summary>How close to its line a ball still hits the head (m): a tennis ball 0.11 (between the fight's easy and
        /// hard punches), the bowling ball half again.</summary>
        public static float RadiusOf(BallKind kind) => kind switch
        {
            BallKind.PingPong => 0.1f,
            BallKind.Golf => 0.085f,
            BallKind.Bowling => 0.16f,
            _ => 0.11f,
        };

        /// <summary>A ball's flight from the coach's hand to the hero (s) at the level's <paramref name="speed"/>: 1.15 s
        /// at Wii's slowest 0.8, 0.61 s at its quickest 2.</summary>
        public static float FlightOf(BallKind kind, float speed) => (0.25f + 0.72f / Mathf.Max(0.3f, speed)) * kind switch
        {
            BallKind.Bowling => 1.25f,
            BallKind.Golf => 0.85f,
            BallKind.Baseball => 0.88f,
            BallKind.PingPong => 1.1f,
            _ => 1f,
        };

        /// <summary>The coach's wind-up before he lets a ball go (s): the tell.</summary>
        public static float WindUpOf(float speed) => 0.42f + 0.2f / Mathf.Max(0.3f, speed);

        protected override void Begin() => _nextThrow = Time + 0.3;

        protected override bool Settled
        {
            get
            {
                for (int i = ThrowStart; i < Balls.Count; i++)
                    if (Balls[i].State is BallState.Coming or BallState.Flying) return false;
                return true;
            }
        }

        protected override void Run(float dt)
        {
            bool waiting = false;
            for (int i = ThrowStart; i < Balls.Count; i++)
            {
                var b = Balls[i];
                if (b.State == BallState.Coming && Time >= b.ReleaseAt)
                {
                    // it leaves his hand: at the head as the camera last showed it (or beside it)
                    b.Aim = HeadSeen + b.Offset + new Vector2(Gauss(0.015f), Gauss(0.012f));
                    b.State = BallState.Flying;
                    Add(new DrillEvent { Kind = DrillEventKind.Release, Ball = i, BallKind = b.Kind, Aim = b.Aim });
                }
                if (b.State == BallState.Flying && Time >= b.ArrivesAt)
                {
                    // the camera's news of the moment it arrives decides; wait for it (a hitstop), never longer than MaxWait
                    if (Seen < b.ArrivesAt - DecideLead && Time - b.ArrivesAt < MaxWait)
                    {
                        waiting = true;
                        continue;
                    }
                    Judge(i, b);
                }
                if (b.State is BallState.Coming or BallState.Flying) waiting = true;
            }
            if (!waiting && Throws > 0 && double.IsPositiveInfinity(_nextThrow))
                _nextThrow = Time + Gap + Levels[Level].Pause / 60f + (_throwHit ? HitGap : 0f);
            if (!TimeIsUp && Time >= _nextThrow) Plan();
        }

        void Judge(int i, ThrownBall b)
        {
            var a = new PlannedAttack { Attack = Attack.Jab, Aim = b.Aim };
            bool dodged = Escaped(a, b.Radius, b.ArrivesAt - DecideLead, Window, out var head);
            b.Head = head;
            b.JudgedAt = Time;
            if (dodged)
            {
                b.State = BallState.Dodged;
                Dodges++;
            }
            else
            {
                b.State = BallState.Hit;
                Hits++;
                _throwHit = true;
                if (Hits >= Lives) Stop();
            }
            Score = Mathf.Max(0, Dodges - Hits);
            Add(new DrillEvent
            {
                Kind = dodged ? DrillEventKind.Dodged : DrillEventKind.Hit, Ball = i, BallKind = b.Kind, Aim = b.Aim, Head = head, Level = Level,
            });
        }

        /// <summary>The next throw: Wii's level step (one a throw, once the score is past the level's mark), then the
        /// level's pattern.</summary>
        void Plan()
        {
            if (Level < Levels.Length - 1 && Score > Levels[Level].Next)
            {
                Level++;
                Add(new DrillEvent { Kind = DrillEventKind.LevelUp, Level = Level });
            }
            var level = Levels[Level];
            int pattern = Rand() < 0.7f ? level.Pattern : level.PatternRare;
            if (Rand() < level.Special) pattern = Rand() < 0.5f ? 4 : 5;
            ThrowStart = Balls.Count;
            Throws++;
            _throwHit = false;
            _nextThrow = double.PositiveInfinity;
            int hand = Rng.Next(2);
            int side = Rand() < 0.5f ? -1 : 1;
            switch (pattern)
            {
                case 2:
                    Ball(BallKind.Tennis, hand, Vector2.zero, 0f, level);
                    Ball(BallKind.Tennis, 1 - hand, new Vector2(side * SideOffset, 0f), SecondDelay, level);
                    break;
                case 3:
                    Ball(BallKind.Tennis, hand, Vector2.zero, 0f, level);
                    Ball(BallKind.Baseball, 1 - hand, new Vector2(side * SideOffset, 0f), SecondDelay, level);
                    break;
                case 4:
                    Ball(BallKind.Bowling, 2, Vector2.zero, 0f, level);
                    break;
                case 5:
                    Ball(BallKind.Golf, hand, Vector2.zero, 0f, level);
                    break;
                default:
                    Ball(level.Spin >= 1f ? BallKind.PingPong : BallKind.Tennis, hand, Vector2.zero, 0f, level);
                    break;
            }
        }

        void Ball(BallKind kind, int hand, Vector2 offset, float delay, DodgeLevel level)
        {
            float wind = WindUpOf(level.Speed) * (kind == BallKind.Bowling ? 1.3f : 1f);
            var b = new ThrownBall
            {
                Kind = kind, Hand = hand, Offset = offset, Throw = Throws,
                WindUpAt = Time, ReleaseAt = Time + wind + delay,
                Curve = level.Spin * 0.3f * (Rand() < 0.5f ? -1f : 1f) * (kind == BallKind.Bowling ? 0.3f : 1f),
                Radius = RadiusOf(kind),
            };
            b.ArrivesAt = b.ReleaseAt + FlightOf(kind, level.Speed);
            Balls.Add(b);
            Add(new DrillEvent { Kind = DrillEventKind.WindUp, Ball = Balls.Count - 1, BallKind = kind, Level = Level });
        }

        float Gauss(float sigma)
        {
            double u = System.Math.Max(1e-9, Rng.NextDouble()), v = Rng.NextDouble();
            return (float)(System.Math.Sqrt(-2 * System.Math.Log(u)) * System.Math.Cos(2 * System.Math.PI * v)) * sigma;
        }

        /// <summary>Test hook: the level (as if the score had climbed there).</summary>
        public void SetLevel(int level) => Level = Mathf.Clamp(level, 0, Levels.Length - 1);
    }
}
