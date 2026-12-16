using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>Superboks!'s three trainings, after Wii Sports Boxing's (docs/wii-boxing.md, "Training").</summary>
    public enum DrillKind
    {
        /// <summary>Wii's Tamayoke: the coach throws balls at the hero, lean or duck out of their way.</summary>
        Dodge,
        /// <summary>Wii's Mituchi: the coach holds up mitts, punch the open one with its hand and its punch.</summary>
        Mitts,
        /// <summary>The sandbag: as many and as hard as you can until the whistle; then it flies off its chain.</summary>
        Bag,
    }

    public enum DrillPhase { Starting, Running, Over }

    public enum DrillEventKind
    {
        /// <summary>The drill starts (after "ready?").</summary>
        Go,
        /// <summary>The coach draws his arm back for a throw (<see cref="DrillEvent.Ball"/>).</summary>
        WindUp,
        /// <summary>A ball leaves the coach's hand.</summary>
        Release,
        /// <summary>A ball went by: the head wasn't where it went.</summary>
        Dodged,
        /// <summary>A ball hit the hero.</summary>
        Hit,
        /// <summary>The throws got harder (<see cref="DrillEvent.Level"/>).</summary>
        LevelUp,
        /// <summary>The coach holds up a new pattern of mitts (<see cref="MittsDrill.Current"/>).</summary>
        MittsUp,
        /// <summary>An open mitt punched (<see cref="DrillEvent.Perfect"/>: with its punch too); fired as the glove lands.</summary>
        MittHit,
        /// <summary>The closed mitt punched: the coach's "no".</summary>
        MittNo,
        /// <summary>The mitts' time ran out.</summary>
        MittMissed,
        /// <summary>Every open mitt of a call punched.</summary>
        CallDone,
        /// <summary>A punch into the sandbag, as the glove lands (<see cref="DrillEvent.Points"/>, <see cref="DrillEvent.Power"/>).</summary>
        BagHit,
        /// <summary>The whistle: no more throws, calls or punches (what is under way still finishes).</summary>
        TimeUp,
        Over,
    }

    public struct DrillEvent
    {
        public DrillEventKind Kind;
        /// <summary>A ball's index in <see cref="DodgeDrill.Balls"/>; a mitt's in its call.</summary>
        public int Ball, Mitt;
        public BallKind BallKind;
        public int Points, Score, Level, Combo;
        public bool Right, Perfect, Body;
        public Blow Blow;
        /// <summary>The sandbag: how hard the punch was (0 .. 1).</summary>
        public float Power;
        /// <summary>A ball: where it went and where the head was (metres, the head's frame).</summary>
        public Vector2 Aim, Head;
    }

    /// <summary>
    /// One training drill (2026-12-07, after Wii Sports Boxing's three: docs/wii-boxing.md). Pure logic like
    /// <see cref="Bout"/>: <see cref="Step"/> runs it; the game feeds the camera's news with the drill time it saw it
    /// (<see cref="Punch"/>, <see cref="Pose"/>, <see cref="SawUntil"/>), the tests feed simulated players. What the
    /// camera saw decides, never when the game heard of it: a ball's arrival and a call's end wait up to
    /// <see cref="MaxWait"/> for the camera's news of that moment (its lag is ~0.1-0.17 s on the box).
    /// <list type="bullet">
    /// <item><see cref="DodgeDrill"/>: dodge the coach's balls until the third hit; the score is dodged minus hit (Wii's).</item>
    /// <item><see cref="MittsDrill"/>: punch the open mitt for a minute; its hand and its punch.</item>
    /// <item><see cref="BagDrill"/>: pound the sandbag for half a minute.</item>
    /// </list>
    /// Each has a best kept in <see cref="BoxingProgress"/> and medals (<see cref="MedalOf"/>), like Wii's trainings.
    /// </summary>
    public abstract class Drill
    {
        public readonly DrillKind Kind;
        protected readonly System.Random Rng;

        /// <summary>From the start to "go!" (s): "ready?" on the screen.</summary>
        public const float StartSeconds = 2.2f;
        /// <summary>The longest anything waits for the camera's news of its moment (s).</summary>
        public const float MaxWait = 0.25f;
        /// <summary>A defence is judged on what the camera saw this long before the ball arrived and earlier (s).</summary>
        public const float DecideLead = 0.05f;
        /// <summary>Nobody reacts quicker than this (s): a punch seen this soon after something appeared was meant for
        /// what was there before.</summary>
        public const float MinReaction = 0.15f;

        public double Time { get; private set; }
        public DrillPhase Phase { get; private set; } = DrillPhase.Starting;
        public float PhaseTime { get; private set; }
        /// <summary>How long the drill runs (s, from "go!").</summary>
        public float Duration { get; protected set; }
        /// <summary>The whistle has gone: nothing new starts.</summary>
        public bool TimeIsUp { get; private set; }
        public float TimeLeft => Phase == DrillPhase.Starting ? Duration : Phase == DrillPhase.Over || TimeIsUp ? 0f : Mathf.Max(0f, Duration - PhaseTime);
        public int Score { get; protected set; }
        public int Medal => MedalOf(Kind, Score);
        /// <summary>The newest pose the camera told.</summary>
        public HeroPose LastPose { get; private set; }
        public readonly List<DrillEvent> Events = new List<DrillEvent>();

        readonly List<(double time, HeroPose pose)> _poses = new List<(double, HeroPose)>();
        double _sawUntil = double.NegativeInfinity;
        readonly List<(double at, DrillEvent e)> _landing = new List<(double, DrillEvent)>();

        protected Drill(DrillKind kind, float duration, int seed)
        {
            Kind = kind;
            Duration = duration;
            Rng = new System.Random(seed);
        }

        public static Drill Create(DrillKind kind, int seed) => kind switch
        {
            DrillKind.Dodge => new DodgeDrill(seed),
            DrillKind.Mitts => new MittsDrill(seed),
            _ => new BagDrill(seed),
        };

        protected float Rand() => (float)Rng.NextDouble();

        // ------------------------------------------------------------------ medals (Wii's trainings give bronze .. platinum)

        /// <summary>The scores that earn bronze, silver, gold and platinum, per drill (set on simulated players:
        /// TrainingTests.Medals_ByPlayer: a child earns bronze or silver, a good player gold, only the best platinum).</summary>
        public static readonly int[][] MedalScores =
        {
            new[] { 8, 18, 32, 50 },        // dodging: dodged minus hit, until the third hit
            new[] { 25, 55, 90, 130 },      // mitts: 2 a perfect punch, 1 a good one, minus 2 a closed mitt punched, in a minute
            new[] { 600, 1100, 1800, 2600 },  // the sandbag: points in half a minute
        };

        /// <summary>0 = no medal, 1 bronze, 2 silver, 3 gold, 4 platinum.</summary>
        public static int MedalOf(DrillKind kind, int score)
        {
            var s = MedalScores[(int)kind];
            int m = 0;
            while (m < s.Length && score >= s[m]) m++;
            return m;
        }

        // ------------------------------------------------------------------ the camera's news

        /// <summary>What the hero's body showed in a camera sample at drill time <paramref name="time"/> (every sample, in
        /// order; keys: every step).</summary>
        public void Pose(double time, HeroPose pose)
        {
            if (_poses.Count > 0 && time < _poses[_poses.Count - 1].time) time = _poses[_poses.Count - 1].time;
            _poses.Add((time, pose));
            LastPose = pose;
            while (_poses.Count > 2 && Time - _poses[1].time > 4.0) _poses.RemoveAt(0);
        }

        /// <summary>The camera has told everything the hero did up to drill time <paramref name="time"/>.</summary>
        public void SawUntil(double time)
        {
            if (time > _sawUntil) _sawUntil = time;
        }

        protected double Seen => _sawUntil;

        /// <summary>A punch the camera saw at drill time <paramref name="time"/>: which hand, its kind, at the body or the
        /// head, how fast (torso lengths a second).</summary>
        public void Punch(double time, bool right, Blow blow, bool body, float speed)
        {
            if (Phase != DrillPhase.Running || TimeIsUp && time > Time0 + Duration) return;
            Punched(time, right, blow, body, speed);
        }

        protected virtual void Punched(double time, bool right, Blow blow, bool body, float speed) { }

        /// <summary>The drill time of "go!".</summary>
        protected double Time0 { get; private set; }

        /// <summary>Whether the head (or the hips) escaped <paramref name="a"/> at any moment the camera saw within
        /// <paramref name="window"/> before <paramref name="decide"/> (the pose held at the window's start counts too);
        /// <paramref name="head"/> = where it was (its escape, if it escaped).</summary>
        protected bool Escaped(PlannedAttack a, float radius, double decide, float window, out Vector2 head)
        {
            head = Vector2.zero;
            bool any = false;
            double from = decide - window;
            for (int i = _poses.Count - 1; i >= 0; i--)
            {
                var (t, p) = _poses[i];
                if (t > decide) continue;
                if (!any) head = p.Head;
                any = true;
                if (!Bout.Meets(a, p.Head, p.BodyX, radius))
                {
                    head = p.Head;
                    return true;
                }
                if (t <= from) break;
            }
            return !any && !Bout.Meets(a, Vector2.zero, 0f, radius);
        }

        /// <summary>The head as the camera last saw it (where the coach aims).</summary>
        protected Vector2 HeadSeen => LastPose.Head;

        // ------------------------------------------------------------------ the clock

        public void Step(float dt)
        {
            if (dt <= 0f || Phase == DrillPhase.Over) return;
            Time += dt;
            PhaseTime += dt;
            if (Phase == DrillPhase.Starting)
            {
                if (PhaseTime >= StartSeconds)
                {
                    Phase = DrillPhase.Running;
                    PhaseTime = 0f;
                    Time0 = Time;
                    Add(new DrillEvent { Kind = DrillEventKind.Go });
                    Begin();
                }
                return;
            }
            Run(dt);
            for (int i = 0; i < _landing.Count; i++)
            {
                if (_landing[i].at > Time) continue;
                Add(_landing[i].e);
                _landing.RemoveAt(i--);
            }
            if (!TimeIsUp && (PhaseTime >= Duration || _stop))
            {
                TimeIsUp = true;
                Add(new DrillEvent { Kind = DrillEventKind.TimeUp, Score = Score });
                Whistle();
            }
            if (TimeIsUp && _landing.Count == 0 && Settled)
            {
                Phase = DrillPhase.Over;
                Add(new DrillEvent { Kind = DrillEventKind.Over, Score = Score });
            }
        }

        bool _stop;

        /// <summary>Ends the drill before its time (the dodging's third hit): as the whistle.</summary>
        protected void Stop() => _stop = true;

        protected virtual void Begin() { }
        protected abstract void Run(float dt);
        /// <summary>The whistle went: stop what shouldn't go on.</summary>
        protected virtual void Whistle() { }
        /// <summary>Nothing under way any more (after the whistle, the drill ends when this is true).</summary>
        protected virtual bool Settled => true;

        protected void Add(DrillEvent e)
        {
            e.Score = Score;
            Events.Add(e);
        }

        /// <summary>An event that happens as a punch lands, <paramref name="delay"/> from now (the glove's way).</summary>
        protected void Later(float delay, DrillEvent e) => _landing.Add((Time + delay, e));

        /// <summary>Test hook: skips "ready?".</summary>
        public void SkipReady()
        {
            while (Phase == DrillPhase.Starting) Step(0.05f);
        }

        /// <summary>Test hook: the whistle in <paramref name="seconds"/>.</summary>
        public void EndIn(float seconds) => Duration = Mathf.Max(0f, PhaseTime + seconds);
    }
}
