using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    public enum RideKind { Balloon, Big, Bar, Board }

    /// <summary>One thing on the way.</summary>
    public sealed class RideThing
    {
        public RideKind Kind;
        /// <summary>How far along it is (m), when the car gets there (s of the ride's clock).</summary>
        public float S;
        public double At;
        /// <summary>Whose it is (0 the left seat, 1 the right); -1: everybody's.</summary>
        public int Seat;
        /// <summary>A balloon's place (torso lengths from the middle of its rider's shoulders).</summary>
        public Vector2 Place;
        /// <summary>A balloon's colour; a board's shape a seat.</summary>
        public int Colour;
        public readonly int[] Shape = { -1, -1 };
        /// <summary>The number of its group: balloons that belong together.</summary>
        public int Group;
        /// <summary>Which hand's a balloon is; whether the other one has one at the same time.</summary>
        public int Side;
        public bool Both;
    }

    /// <summary>
    /// What stands on the way of a ride: the same number of a ride always has the same things. A thing every <see cref="RideRules.Gap"/> seconds: balloons for one hand, for both, held out,
    /// swept over, left and right by turns; red and white bars to duck under; yellow boards with a shape to make; the big striped balloon that takes both hands (of two riders one hand each).
    /// Some places of the way ask for their own: the lift for the first balloons, the drop and the loop for both arms up, the dark tent for glowing ones by turns.
    /// </summary>
    public sealed class RideCourse
    {
        public readonly RideRules Rules;
        public readonly RideTrack Track;
        public readonly List<RideThing> Things = new List<RideThing>();
        /// <summary>How long the whole ride takes, from the car's start to its stop.</summary>
        public readonly double Whole;
        /// <summary>How many balloons there are for a seat.</summary>
        public readonly int[] Of = { 0, 0 };

        readonly float[] _t;
        readonly System.Random _rnd;
        int _group;

        // the way's own places (m along; art/ride/track.py)
        public const float LiftFrom = 27f, LiftTo = 78f, DropFrom = 94f, DropTo = 119f, TentFrom = 204f, TentTo = 230f, WaterFrom = 292f, WaterTo = 330f, LoopFrom = 341f, LoopTo = 379f, HomeFrom = 748f;

        public RideCourse(RideTrack track, RideRules rules)
        {
            Track = track;
            Rules = rules;
            _rnd = new System.Random(9100 + rules.Ride * 77);
            // when the car is where: off from the station, on at the ride's pace, softly to its place again
            int n = track.Count;
            _t = new float[n + 1];
            float t = 0f;
            for (int i = 0; i < n; i++)
            {
                _t[i] = t;
                t += track.Step / SpeedAt((i + 0.5f) * track.Step + track.Stand);
            }
            _t[n] = t;
            Whole = t;
            Lay();
            Things.Sort((a, b) => a.At.CompareTo(b.At));
            foreach (var q in Things)
                for (int k = 0; k < rules.Players; k++)
                    if (q.Seat < 0 || q.Seat == k) Of[k] += Worth(q.Kind);
        }

        public static int Worth(RideKind kind) => kind switch { RideKind.Big => RideRules.OnBig, RideKind.Bar => RideRules.OnBar, RideKind.Board => RideRules.OnBoard, _ => 1 };

        /// <summary>The car's speed at a place of the way on this ride (m/s).</summary>
        public float SpeedAt(float s)
        {
            float gone = Track.Wrap(s - Track.Stand), left = Track.Length - gone;
            float v = Track.Speed(s) * Rules.Pace;
            v = Mathf.Min(v, 0.8f + gone * 1.1f);
            return Mathf.Min(v, 0.5f + Mathf.Sqrt(2f * 2.6f * Mathf.Max(0f, left)));
        }

        /// <summary>How far the car has gone after that many seconds (m from where it stood); and the other way round.</summary>
        public float GoneAt(double clock)
        {
            if (clock <= 0) return 0f;
            if (clock >= Whole) return Track.Length;
            int a = 0, b = _t.Length - 1;
            while (b - a > 1)
            {
                int m = (a + b) / 2;
                if (_t[m] <= clock) a = m; else b = m;
            }
            return (a + (float)(clock - _t[a]) / Mathf.Max(1e-5f, _t[b] - _t[a])) * Track.Step;
        }
        public double ClockAt(float s)
        {
            float f = Track.Wrap(s - Track.Stand) / Track.Step;
            int i = Mathf.Min((int)f, _t.Length - 2);
            return _t[i] + (_t[i + 1] - _t[i]) * (f - i);
        }

        // ---------------------------------------------------------------- laid out

        float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);
        bool Chance(float p) => _rnd.NextDouble() < p;

        void Add(RideKind kind, double at, int seat, Vector2 place, int colour, int side)
        {
            float s = Track.Wrap(GoneAt(at) + Track.Stand);
            Things.Add(new RideThing { Kind = kind, S = s, At = at, Seat = seat, Place = place, Colour = colour, Group = _group, Side = side });
        }

        /// <summary>A balloon for each seat: they all do the same (Dino too: he has one of his own beside it). <paramref name="both"/>: there is one for the other hand as well; then the ones
        /// between two riders hang higher, there is no room for two side by side.</summary>
        void Balloon(double at, int side, float degrees, int colour, bool both = false)
        {
            for (int k = 0; k < Rules.Players; k++)
            {
                bool between = Rules.Players == 2 && both && (k == 0 ? side > 0 : side < 0);
                Add(RideKind.Balloon, at, k, RideRules.HandAt(side, between ? Mathf.Max(degrees, 60f) : degrees), colour, side);
                Things[Things.Count - 1].Both = both;
            }
        }

        int Colour() => _rnd.Next(4);

        /// <summary>One of the ways balloons come; a long one only where there is time for it. Returns how long it takes.</summary>
        float Balloons(double at, int way, double until)
        {
            if (way == 4 && at + 1.95 > until || at + 1.0 > until) way = 1;
            _group++;
            int c = Colour(), side = Chance(0.5f) ? 1 : -1;
            float quick = Mathf.Lerp(0.19f, 0.145f, Rules.Strength);
            switch (way)
            {
                case 0:     // one
                    Balloon(at, side, _rnd.Next(3) * 28f, c);
                    return 0f;
                case 1:     // one for each hand
                {
                    float a = _rnd.Next(3) * 28f;
                    Balloon(at, 1, a, c, true);
                    Balloon(at, -1, a, c, true);
                    return 0f;
                }
                case 2:     // a hand held out
                {
                    float a = _rnd.Next(3) * 26f;
                    for (int i = 0; i < 4; i++) Balloon(at + i * quick, side, a, c);
                    return 3 * quick;
                }
                case 3:     // a hand swept up or down
                {
                    bool up = Chance(0.6f);
                    for (int i = 0; i < 5; i++) Balloon(at + i * quick, side, up ? i * 17f : 68f - i * 17f, c);
                    return 4 * quick;
                }
                case 4:     // left and right by turns
                {
                    float gap = Mathf.Lerp(0.62f, 0.46f, Rules.Strength), a = 18f + _rnd.Next(2) * 26f;
                    int n = Rules.Strength > 0.4f ? 4 : 3;
                    for (int i = 0; i < n; i++) Balloon(at + i * gap, i % 2 == 0 ? side : -side, a, (c + i % 2) % 4);
                    return (n - 1) * gap;
                }
                default:    // both arms swept up like wings
                    for (int i = 0; i < 4; i++)
                    {
                        Balloon(at + i * quick * 1.1f, 1, i * 20f, c, true);
                        Balloon(at + i * quick * 1.1f, -1, i * 20f, c, true);
                    }
                    return 3 * quick * 1.1f;
            }
        }

        void Big(double at) { _group++; Add(RideKind.Big, at, -1, Rules.Players == 2 ? Vector2.zero : new Vector2(0f, 1.18f), 0, 0); }
        void Bar(double at) { _group++; Add(RideKind.Bar, at, -1, Vector2.zero, 0, 0); }

        int _lastShape = -1;
        void Board(double at, int shape = -1)
        {
            _group++;
            if (shape < 0) do shape = _rnd.Next(Rules.Shapes); while (shape == _lastShape);
            _lastShape = shape;
            Add(RideKind.Board, at, -1, Vector2.zero, 0, 0);
            var b = Things[Things.Count - 1];
            b.Shape[0] = shape;
            // later on two riders make two shapes
            b.Shape[1] = Rules.Players == 2 && Rules.Ride > 2 && Chance(0.6f) ? _rnd.Next(Rules.Shapes) : shape;
        }

        void Lay()
        {
            bool first = Rules.Ride == 1;
            // up the lift, slowly: the first balloons
            double lift0 = ClockAt(LiftFrom + 9f), lift1 = ClockAt(LiftTo - 4f);
            if (first)
            {
                _group++; Balloon(lift0 + 2.6, 1, 34f, 0);
                _group++; Balloon(lift0 + 5.4, -1, 34f, 1);
                _group++; Balloon(lift0 + 8.2, 1, 42f, 3, true); Balloon(lift0 + 8.2, -1, 42f, 3, true);
            }
            else
            {
                double t = lift0 + 0.8;
                int k = Rules.Ride;
                double drop = ClockAt(DropFrom + 2f) - 0.75;
                while (t < Math.Min(lift1 - 0.4, drop)) { t += Balloons(t, new[] { 1, 3, 4, 2 }[k++ % 4], drop) + Mathf.Max(1.5f, Rules.Gap * 0.95f); }
            }
            // the drop: arms up
            Rows(DropFrom + 2f, DropTo - 1f, first ? 5 : 6, 55f);
            // the loop too
            Rows(LoopFrom + 3f, LoopTo - 5f, 4, 58f);
            // the dark tent: left and right
            double d0 = ClockAt(TentFrom + 5f), d1 = ClockAt(TentTo - 1f);
            _group++;
            int n = Mathf.Max(3, Mathf.FloorToInt((float)(d1 - d0) / Mathf.Lerp(0.60f, 0.48f, Rules.Strength)) + 1);
            for (int i = 0; i < n; i++) Balloon(d0 + (d1 - d0) * i / (n - 1), i % 2 == 0 ? 1 : -1, 30f, i % 4);
            // between them one thing after the other
            Fill(DropTo + 14f, TentFrom - 9f, first ? 1 : 0);
            Fill(TentTo + 20f, WaterFrom - 11f, 2);
            Fill(WaterFrom + 2f, LoopFrom - 9f, 3);
            Fill(LoopTo + 13f, HomeFrom - 13f, 4);
            // the last one, before the brakes
            Big(ClockAt(HomeFrom));
        }

        void Rows(float s0, float s1, int n, float degrees)
        {
            _group++;
            double a = ClockAt(s0), b = ClockAt(s1);
            for (int i = 0; i < n; i++)
            {
                double t = a + (b - a) * i / (n - 1);
                Balloon(t, 1, degrees, i % 4, true);
                Balloon(t, -1, degrees, i % 4, true);
            }
        }

        readonly List<int> _bag = new List<int>();
        /// <summary>What comes next, out of a bag that has everything in it: 0 balloons, 1 a bar, 2 a board, 3 the big one.</summary>
        int Draw(int last)
        {
            for (int again = 0; ; again++)
            {
                if (_bag.Count == 0)
                {
                    _bag.AddRange(Rules.Strength < 0.3f ? new[] { 0, 0, 0, 1, 2, 2 } : new[] { 0, 0, 0, 1, 1, 2, 2, 2 });
                    if (Rules.Ride > 1) _bag.Add(3);
                }
                int i = _rnd.Next(_bag.Count), k = _bag[i];
                if (k != last || k == 0 && again > 3 || again > 12) { _bag.RemoveAt(i); return k; }
            }
        }

        void Fill(float s0, float s1, int part)
        {
            double t = ClockAt(s0), end = ClockAt(s1);
            int last = -1, i = 0;
            bool first = Rules.Ride == 1;
            while (t < end)
            {
                int k = Draw(last);
                // the first ride: each new thing by itself, in its place
                if (first && part == 1) k = i switch { 0 => 2, 1 => 0, _ => 1 };
                if (part == 4 && k == 3 && end - t < 4) k = 2;       // (the last one is a big one)
                if (part == 3) k = i == 0 ? 0 : k == 1 ? 0 : k;      // (in the water nobody ducks)
                float takes = 0f;
                switch (k)
                {
                    case 0:
                        takes = Balloons(t, part == 3 ? 5 : first ? new[] { 1, 2, 3, 0, 4 }[_rnd.Next(5)] : _rnd.Next(6), end);
                        break;
                    case 1: Bar(t); break;
                    case 2: Board(t, first && part == 1 ? 0 : -1); break;
                    default: Big(t); break;
                }
                // now and then two at once: something in the hands right after a bar
                if (k == 1 && Rules.Strength > 0.35f && t + 1.4 < end && Chance(0.5f)) takes = 0.75f + Balloons(t + 0.75, 1, end);
                last = k;
                i++;
                t += takes + Rules.Gap * R(0.94f, 1.08f);
            }
        }
    }
}
