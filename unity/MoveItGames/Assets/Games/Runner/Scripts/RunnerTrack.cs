using System;
using System.Collections.Generic;

namespace MoveIt.Games.Runner
{
    /// <summary>
    /// Vrapo!'s course, laid out ahead of the runner in designed patterns: eggs arc over a log at the jump's own height (they
    /// show when to jump), lines of eggs lead into the free lane and weave from lane to lane, what lies right across is one piece (a
    /// fallen tree, a long-neck's neck). Every run begins with eggs in the middle lane, then teaches one move at a time: jump, duck,
    /// go round, each announced by its picture (RunnerHud); harder combinations come with time. No engine: RunnerTrackTests.
    /// </summary>
    public sealed class RunnerTrack
    {
        public const float FirstRow = 46f;
        public const float MinRowGap = 15f, RowInterval = 1.6f;
        public const float EasySeconds = 22f, MediumSeconds = 48f;

        readonly Random _rng;
        float _nextRow;
        int _row, _lastPattern = -1;

        public RunnerTrack(int seed)
        {
            _rng = new Random(seed);
            _nextRow = FirstRow;
        }

        public float NextRow => _nextRow;

        /// <summary>Where a long-neck has room from a place on: how far along, on which side (RunnerWorld knows the trees).</summary>
        public Func<float, (float at, int side)> RoomForNeck;

        /// <summary>Lays out rows up to <paramref name="upTo"/> metres along the course, for a run that is <paramref name="runTime"/> seconds
        /// old at <paramref name="speed"/> m/s.</summary>
        public void Fill(float upTo, float runTime, float speed, List<Spawn> into)
        {
            if (_row == 0 && upTo > 20f)
            {
                EggLine(into, 0, 22f, 5);        // the first eggs: what one runs for, and the first bump forgiven
                _row = 1;
            }
            while (_nextRow < upTo)
            {
                // how old the run will be when he gets there
                float then = runTime + Math.Max(0f, _nextRow - (upTo - Ahead)) / Math.Max(1f, speed);
                float v = Math.Max(speed, RunnerRules.SpeedAt(then));
                float gap = Math.Max(MinRowGap, v * RowInterval);
                _nextRow = Row(_nextRow, then, v, gap, into) + gap;
                _row++;
            }
        }

        /// <summary>How far ahead of the runner the game asks for rows.</summary>
        public const float Ahead = 130f;

        int Lane() => _rng.Next(-1, 2);
        int OtherLane(int lane) { int pick = _rng.Next(-1, 1); return pick >= lane ? pick + 1 : pick; }
        bool Chance(double p) => _rng.NextDouble() < p;

        /// <summary>Returns where the row stands in the end.</summary>
        float Row(float z, float runTime, float speed, float gap, List<Spawn> into)
        {
            int patterns = runTime < EasySeconds ? 4 : runTime < MediumSeconds ? 7 : 9;
            int pattern = _rng.Next(patterns);
            if (pattern == _lastPattern) pattern = _rng.Next(patterns);   // fewer repeats in a row
            // the first three rows are the three moves, one each
            if (_row <= 3) pattern = _row == 1 ? 1 : _row == 2 ? 2 : 0;
            _lastPattern = pattern;
            int free = Lane();
            switch (pattern)
            {
                case 0: // one thing to go round, eggs leading into a free lane
                {
                    int a = _row <= 3 ? 0 : OtherLane(free);
                    if (_row <= 3) free = Chance(0.5) ? 1 : -1;
                    Add(into, Round(), a, z);
                    EggLine(into, free, z - 6f, 5);
                    break;
                }
                case 1: // a fallen tree right across, eggs arcing over it
                    Add(into, Piece.Trunk, 0, z);
                    EggArc(into, _row <= 3 ? 0 : Lane(), z, speed);
                    break;
                case 2: // a long neck right across, eggs low under it
                {
                    int side = -1;
                    if (RoomForNeck != null) (z, side) = RoomForNeck(z);
                    into.Add(new Spawn { Piece = Piece.LongNeck, At = z, Side = side });
                    EggLine(into, _row <= 3 ? 0 : Lane(), z - 2.4f, 3, height: 0.5f, spacing: 2.4f);
                    break;
                }
                case 3: // a breather: eggs weaving from lane to lane
                    EggWeave(into, z - 4f, free);
                    break;
                case 4: // two things to go round: find the free lane
                    for (int lane = -1; lane <= 1; lane++)
                        if (lane != free) Add(into, Round(), lane, z);
                    EggLine(into, free, z - 4f, 5);
                    break;
                case 5: // one to go round, a log, a free lane: the log's eggs are the braver way
                case 6: // one to go round, a stone gate, a free lane
                {
                    int a = OtherLane(free), b = -free - a;
                    Add(into, Round(), a, z);
                    Add(into, pattern == 5 ? Piece.Log : Piece.Dolmen, b, z);
                    if (pattern == 5) EggArc(into, b, z, speed);
                    else EggLine(into, b, z - 2.4f, 3, height: 0.5f, spacing: 2.4f);
                    break;
                }
                case 7: // logs in two lanes, the third blocked: jump
                {
                    int a = OtherLane(free);
                    for (int lane = -1; lane <= 1; lane++) Add(into, lane == a ? Round() : Piece.Log, lane, z);
                    EggArc(into, free, z, speed);
                    break;
                }
                default: // a quick double: over the tree, then round something
                {
                    Add(into, Piece.Trunk, 0, z);
                    float second = z + Math.Max(10f, speed * 0.95f);
                    if (second < z + gap - 7f)
                    {
                        int a = Lane();
                        Add(into, Round(), a, second);
                        EggLine(into, OtherLane(a), second - 2f, 3);
                    }
                    else EggArc(into, Lane(), z, speed);
                    break;
                }
            }
            return z;
        }

        Piece Round() => Chance(0.4) ? Piece.Horned : Piece.Boulder;

        static void Add(List<Spawn> into, Piece piece, int lane, float at) => into.Add(new Spawn { Piece = piece, Lane = lane, At = at });

        static void EggLine(List<Spawn> into, int lane, float from, int count, float height = RunnerRules.EggHeight, float spacing = 2.4f)
        {
            for (int i = 0; i < count; i++) into.Add(new Spawn { Piece = Piece.Egg, Lane = lane, At = from + i * spacing, Height = height });
        }

        /// <summary>Eggs along the jump's own way over a thing at <paramref name="at"/>, its middle over the thing's middle.</summary>
        static void EggArc(List<Spawn> into, int lane, float at, float speed)
        {
            const int n = 5;
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n * RunnerRules.JumpTime;
                into.Add(new Spawn { Piece = Piece.Egg, Lane = lane, At = at + (t - RunnerRules.JumpTime * 0.5f) * speed, Height = RunnerRules.JumpAt(t) + 0.85f });
            }
        }

        void EggWeave(List<Spawn> into, float from, int start)
        {
            int lane = start, dir = lane == 1 ? -1 : lane == -1 ? 1 : Chance(0.5) ? 1 : -1;
            for (int i = 0; i < 6; i++)
            {
                into.Add(new Spawn { Piece = Piece.Egg, Lane = lane, At = from + i * 2.6f, Height = RunnerRules.EggHeight });
                if (i % 2 != 1) continue;
                if (lane + dir > 1 || lane + dir < -1) dir = -dir;
                lane += dir;
            }
        }
    }
}
