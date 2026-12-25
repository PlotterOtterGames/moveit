using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Blade
{
    public enum SlicePhase { Coming, Waiting, Shown, Cut, Over }

    public enum SliceEventKind { Comes, Lands, Arrow, Point, Wrong, Early, MatchPoint, Won }

    public struct SliceEvent
    {
        public SliceEventKind Kind;
        public int Side, Thing;
        public Vector2 Way;
        /// <summary>From the arrow to the cut (s).</summary>
        public float After;
    }

    /// <summary>
    /// Cutting by the arrow, after Wii Sports Resort's Speed Slice (docs/wii-sword.md): the same thing lands before both, after a wait
    /// nobody knows an arrow shows which way, and the first to cut that way has the point; first to ten. A cut another way, or before
    /// the arrow, and that one has to wait three seconds (Wii's caution). The computer's: Wii's own response and swing by rank, with its
    /// rubber band (quicker when it's behind, slower ahead), a camera's lag on top. Engine-free.
    /// </summary>
    public sealed class BladeSlice
    {
        /// <summary>First to this many (Wii's).</summary>
        public const int To = 10;
        /// <summary>Wrong or early: this long without a sword (Wii's 180 frames for its own; a person's half: a camera misreads now and
        /// then).</summary>
        public const float CautionSeconds = 3f, PersonCaution = 1.5f;
        /// <summary>How far off the arrow a cut may go (degrees; ours).</summary>
        public const float Tolerance = 42f;
        /// <summary>A swing back the other way is how people draw: it's only wrong if no right cut follows this soon (ours).</summary>
        public const float DrawBack = 0.5f;
        public const float ComeSeconds = 0.75f, CutSeconds = 1.75f, WaitFrom = 0.7f, WaitTo = 2.3f;

        public readonly int[] Points = new int[2];
        public readonly float[] Caution = new float[2];
        public SlicePhase Phase { get; private set; } = SlicePhase.Coming;
        public float Clock { get; private set; }
        public int Thing { get; private set; } = -1;
        public Vector2 Way { get; private set; }
        public int Winner { get; private set; } = -1;
        /// <summary>Who had the last point.</summary>
        public int Last { get; private set; } = -1;
        /// <summary>The first person's quickest cut so far (s after the arrow; 0 = none).</summary>
        public float Quickest { get; private set; }
        /// <summary>The computer's sword: when it cuts (s after the arrow), whether it will be the wrong way.</summary>
        public float CpuAt { get; private set; } = -1f;
        public Vector2 CpuWay { get; private set; }

        public event Action<SliceEvent> OnEvent;

        readonly CpuStyle _cpu;
        readonly System.Random _rng;
        readonly int _things;
        readonly bool _slants;
        float _wait;
        readonly float[] _drawn = { -1f, -1f };
        readonly List<int> _bag = new List<int>();

        /// <summary><paramref name="cpu"/>: whom the second side is played by (null = a person).</summary>
        public BladeSlice(CpuStyle cpu, int things, int seed, bool slants = true)
        {
            _cpu = cpu;
            _things = things;
            _rng = new System.Random(seed);
            _slants = slants;
            Next();
        }

        float R(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

        void Next()
        {
            if (_bag.Count == 0) for (int i = 0; i < _things; i++) _bag.Add(i);
            int k = _rng.Next(_bag.Count);
            if (_bag[k] == Thing && _bag.Count > 1) k = (k + 1) % _bag.Count;
            Thing = _bag[k];
            _bag.RemoveAt(k);
            var ways = _slants
                ? new[] { Vector2.left, Vector2.right, Vector2.down, new Vector2(-1f, -1f), new Vector2(1f, -1f) }
                : new[] { Vector2.left, Vector2.right, Vector2.down };
            var way = ways[_rng.Next(ways.Length)].normalized;
            if (Vector2.Dot(way, Way) > 0.99f && _rng.NextDouble() < 0.6) way = ways[_rng.Next(ways.Length)].normalized;
            Way = way;
            _wait = R(WaitFrom, WaitTo);
            CpuAt = -1f;
            Go(SlicePhase.Coming);
            Say(SliceEventKind.Comes, -1);
        }

        void Go(SlicePhase p) { Phase = p; Clock = 0f; _drawn[0] = _drawn[1] = -1f; }
        /// <summary>Tests: this is the arrow now.</summary>
        public void Ask(Vector2 way) { if (Phase == SlicePhase.Shown) { Way = way.normalized; CpuWay = Way; } }

        void Say(SliceEventKind k, int side, float after = 0f) => OnEvent?.Invoke(new SliceEvent { Kind = k, Side = side, Thing = Thing, Way = Way, After = after });

        /// <summary>From the arrow to the computer's cut, the points as they stand (s): Wii's response, its draw-back and wait by rank,
        /// the rubber band.</summary>
        public static float CpuSeconds(CpuStyle cpu, int mine, int theirs)
        {
            float band = 0.3f * Mathf.Clamp((theirs - mine) / 5f, -1f, 1f);
            float response = Mathf.Clamp01(cpu.SliceResponse + band), s = Mathf.Clamp01(cpu.SliceSpeed + band);
            float draw = (30f + 90f * (1f - s)) / (1f + 9f * s);
            return (17f - 13f * response + draw + cpu.SliceWait) / 60f + BladeRoster.CameraLag;
        }

        public void Step(float dt)
        {
            if (Phase == SlicePhase.Over) return;
            Clock += dt;
            for (int i = 0; i < 2; i++) Caution[i] = Mathf.Max(0f, Caution[i] - dt);
            switch (Phase)
            {
                case SlicePhase.Coming:
                    if (Clock < ComeSeconds) return;
                    Go(SlicePhase.Waiting);
                    Say(SliceEventKind.Lands, -1);
                    return;
                case SlicePhase.Waiting:
                    if (Clock < _wait) return;
                    Go(SlicePhase.Shown);
                    if (_cpu != null)
                    {
                        CpuAt = CpuSeconds(_cpu, Points[1], Points[0]) * R(0.86f, 1.16f);
                        CpuWay = _rng.NextDouble() < _cpu.SliceWrong ? new Vector2(-Way.y, Way.x) : Way;
                    }
                    Say(SliceEventKind.Arrow, -1);
                    return;
                case SlicePhase.Shown:
                    // drawn back, and nothing came of it: that was the cut
                    for (int i = 0; i < 2; i++)
                        if (_drawn[i] >= 0f && Clock - _drawn[i] > DrawBack) { _drawn[i] = -1f; Wrong(i, SliceEventKind.Wrong); }
                    if (CpuAt >= 0f && Clock >= CpuAt && Caution[1] <= 0f)
                    {
                        var way = CpuWay;
                        CpuAt = Clock + CautionSeconds + CpuSeconds(_cpu, Points[1], Points[0]) * 0.6f;   // (if this one's wrong)
                        CpuWay = Way;
                        Cut(1, way);
                    }
                    return;
                case SlicePhase.Cut:
                    if (Clock >= CutSeconds) Next();
                    return;
            }
        }

        /// <summary>Would a cut going this way have the point just now?</summary>
        public bool Fits(Vector2 way) => Phase == SlicePhase.Shown && way.sqrMagnitude > 1e-6f && Vector2.Angle(way, Way) <= Tolerance;

        /// <summary>Side <paramref name="side"/> cuts this way. True if it's the point.</summary>
        public bool Cut(int side, Vector2 way, bool firm = true)
        {
            if (Phase == SlicePhase.Over || Phase == SlicePhase.Cut || Caution[side] > 0f || way.sqrMagnitude < 1e-6f) return false;
            if (Phase is SlicePhase.Coming or SlicePhase.Waiting)
            {
                // while it's still in the air nothing counts yet, nor does a light swing (raising the sword)
                if (Phase == SlicePhase.Waiting && firm && Clock > 0.15f) Wrong(side, SliceEventKind.Early);
                return false;
            }
            float off = Vector2.Angle(way, Way);
            if (off > Tolerance)
            {
                if (off > 180f - 50f || way.y > 0.6f && way.y > Mathf.Abs(way.x)) { if (_drawn[side] < 0f) _drawn[side] = Clock; }
                else if (firm) Wrong(side, SliceEventKind.Wrong);
                return false;
            }
            Points[side]++;
            Last = side;
            if (side == 0 && (Quickest <= 0f || Clock < Quickest)) Quickest = Clock;
            float after = Clock;
            bool won = Points[side] >= To;
            Go(won ? SlicePhase.Over : SlicePhase.Cut);
            if (won) Winner = side;
            Say(SliceEventKind.Point, side, after);
            if (won) Say(SliceEventKind.Won, side);
            else if (Points[side] == To - 1 && Points[1 - side] < To - 1) Say(SliceEventKind.MatchPoint, side);
            return true;
        }

        void Wrong(int side, SliceEventKind kind)
        {
            Caution[side] = _cpu != null && side == 1 ? CautionSeconds : PersonCaution;
            _drawn[side] = -1f;
            Say(kind, side);
        }
    }
}
