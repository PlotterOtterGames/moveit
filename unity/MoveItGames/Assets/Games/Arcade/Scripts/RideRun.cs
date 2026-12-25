using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>A rider as the camera saw them at one moment (<see cref="T"/>: the ride's clock). Hands and elbows in torso lengths from the middle of the shoulders, + right as on the
    /// screen; <see cref="Down"/>: how far under their standing height the shoulders are.</summary>
    public struct RidePose
    {
        public double T;
        public Vector2 HandL, HandR, ElbowL, ElbowR;
        public bool SureL, SureR;
        public float Down, Lean;
        public Vector2 Hand(int side) => side < 0 ? HandL : HandR;
        public Vector2 Elbow(int side) => side < 0 ? ElbowL : ElbowR;
        public bool Sure(int side) => side < 0 ? SureL : SureR;
    }

    public enum RideNewsKind { Pop, Missed, Big, Under, Bonk, Through, Crash }

    /// <summary>What has just happened to a rider.</summary>
    public readonly struct RideNews
    {
        public readonly RideNewsKind Kind;
        public readonly RideThing Thing;
        public readonly int Seat, Row;
        public RideNews(RideNewsKind kind, RideThing thing, int seat, int row) { Kind = kind; Thing = thing; Seat = seat; Row = row; }
    }

    /// <summary>
    /// One ride: the car's clock, what each rider's arms and head meet on the way, the balloons they have. No engine objects. A thing is judged as the car gets there, by what the camera has
    /// told till then: a shape held, a head kept low a moment before counts, so the camera's own delay (about a tenth of a second, more for two) costs nobody anything they can see coming.
    /// A balloon swept off late is told late: it still counts, and bursts then.
    /// </summary>
    public sealed class RideRun
    {
        public readonly RideCourse Course;
        public readonly RideRules Rules;
        public double Clock { get; private set; }
        /// <summary>How far the car has gone (m from where it stood), where that is on the way, how fast it is.</summary>
        public float Gone { get; private set; }
        public float S => Course.Track.Wrap(Gone + Course.Track.Stand);
        public float Speed => Over ? 0f : Course.SpeedAt(S);
        public bool Over => Clock >= Course.Whole;
        public int Players => Rules.Players;
        /// <summary>A seat's balloons, and how many things in a row it has got.</summary>
        public readonly int[] Balloons = { 0, 0 }, Row = { 0, 0 };
        /// <summary>What happened since it was last cleared (whoever draws it clears it).</summary>
        public readonly List<RideNews> News = new List<RideNews>();
        /// <summary>The first thing that isn't settled yet.</summary>
        public int From { get; private set; }

        sealed class Mark { public readonly bool[] Had = new bool[2], HadL = new bool[2], HadR = new bool[2], Done = new bool[2]; }
        readonly Mark[] _marks;
        readonly RidePose[][] _poses = { new RidePose[24], new RidePose[24] };
        readonly int[] _n = { 0, 0 };

        public RideRun(RideCourse course)
        {
            Course = course;
            Rules = course.Rules;
            _marks = new Mark[course.Things.Count];
            for (int i = 0; i < _marks.Length; i++) _marks[i] = new Mark();
        }

        public float Share(int seat) => Course.Of[seat] == 0 ? 0f : (float)Balloons[seat] / Course.Of[seat];
        public bool Done(int thing, int seat) => _marks[thing].Done[seat];
        public bool Takes(RideThing t, int seat) => seat < Players && (t.Seat < 0 || t.Seat == seat);
        public bool Knows(int seat) => _n[seat] > 0;
        public RidePose Pose(int seat) => _poses[seat][0];

        /// <summary>A new picture of a rider (its time on this clock, never before the last one's).</summary>
        public void See(int seat, in RidePose p)
        {
            if (seat >= Players) return;
            var h = _poses[seat];
            bool follows = _n[seat] > 0 && p.T - h[0].T < 0.25;
            var before = h[0];
            for (int i = h.Length - 1; i > 0; i--) h[i] = h[i - 1];
            h[0] = p;
            _n[seat] = Mathf.Min(_n[seat] + 1, h.Length);
            for (int i = From; i < Course.Things.Count; i++)
            {
                var t = Course.Things[i];
                if (t.At - RideRules.Early > p.T) break;
                var m = _marks[i];
                if (!Takes(t, seat) || m.Done[seat] || p.T > t.At + RideRules.Late || t.Kind is RideKind.Bar or RideKind.Board) continue;
                if (t.Kind == RideKind.Balloon)
                {
                    for (int side = -1; side <= 1; side += 2)
                        if (p.Sure(side) && Near(t.Place, follows && before.Sure(side) ? before.Hand(side) : p.Hand(side), p.Hand(side)) < Rules.Reach) m.Had[seat] = true;
                    continue;
                }
                if (Players == 2)
                {
                    // a hand each: the one toward the other
                    int side = seat == 0 ? 1 : -1;
                    if (p.Sure(side) && Vector2.Distance(BigPlace(seat, side), p.Hand(side)) < Rules.Reach + 0.10f) m.Had[seat] = true;
                }
                else
                {
                    if (p.SureL && Vector2.Distance(BigPlace(seat, -1), p.HandL) < Rules.Reach + 0.06f) m.HadL[seat] = true;
                    if (p.SureR && Vector2.Distance(BigPlace(seat, 1), p.HandR) < Rules.Reach + 0.06f) m.HadR[seat] = true;
                    m.Had[seat] = m.HadL[seat] && m.HadR[seat];
                }
            }
        }

        /// <summary>Where a hand goes for the big balloon: one rider's both, over the head; of two riders the ones between them.</summary>
        public Vector2 BigPlace(int seat, int side) => Players == 2 ? RideRules.HandAt(seat == 0 ? 1 : -1, 34f) : new Vector2(side * 0.30f, 0.98f);

        static float Near(Vector2 p, Vector2 a, Vector2 b)
        {
            var d = b - a;
            float t = d.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
            return Vector2.Distance(p, a + d * t);
        }

        /// <summary>How well a pose is that shape: 1 or less is good enough. Only which way the arms point counts, not how long they are.</summary>
        public float OffShape(in RidePose p, int shape)
        {
            var s = RideShape.All[shape];
            float worst = 0f;
            for (int side = -1; side <= 1; side += 2)
            {
                if (!p.Sure(side)) return 9f;
                float upper = side < 0 ? s.UpperL : s.UpperR, lower = side < 0 ? s.LowerL : s.LowerR;
                Vector2 shoulder = new Vector2(side * RideRules.Shoulder, 0f), hand = p.Hand(side), elbow = p.Elbow(side);
                if (s.Straight)
                {
                    if (Vector2.Distance(hand, shoulder) < 0.42f) return 9f;
                    worst = Mathf.Max(worst, Apart(hand - shoulder, side, upper) / Rules.Off);
                    worst = Mathf.Max(worst, Apart(elbow - shoulder, side, upper) / (Rules.Off * 1.25f));       // (bent arms are another shape)
                    continue;
                }
                // (a forearm pointing at the television has no way it points)
                if (Vector2.Distance(hand, elbow) < 0.14f) return 9f;
                worst = Mathf.Max(worst, Apart(elbow - shoulder, side, upper) / (Rules.Off * 1.25f));
                worst = Mathf.Max(worst, Apart(hand - elbow, side, lower) / (Rules.Off * 1.10f));
            }
            return worst;
        }

        static float Apart(Vector2 way, int side, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return Vector2.Angle(way, new Vector2(side * Mathf.Cos(a), Mathf.Sin(a)));
        }

        /// <summary>Where a shape has that side's elbow and hand (torso lengths from the middle of the shoulders).</summary>
        public static void Places(in RideShape s, int side, out Vector2 elbow, out Vector2 hand)
        {
            float a = (side < 0 ? s.UpperL : s.UpperR) * Mathf.Deg2Rad, b = (side < 0 ? s.LowerL : s.LowerR) * Mathf.Deg2Rad;
            const float upper = RideRules.Arm * 0.53f, lower = RideRules.Arm * 0.47f;
            elbow = new Vector2(side * (RideRules.Shoulder + Mathf.Cos(a) * upper), Mathf.Sin(a) * upper);
            hand = elbow + new Vector2(side * Mathf.Cos(b), Mathf.Sin(b)) * lower;
        }

        /// <summary>A rider makes that shape just now, as far as the camera has told.</summary>
        public bool Makes(int seat, int shape) => _n[seat] > 0 && OffShape(_poses[seat][0], shape) <= 1f;
        public bool Ducks(int seat) => _n[seat] > 0 && _poses[seat][0].Down >= Rules.Duck;

        bool Did(int seat, RideThing t)
        {
            var h = _poses[seat];
            double from = t.At - (t.Kind == RideKind.Bar ? RideRules.DuckBefore : RideRules.ShapeBefore);
            for (int i = 0; i < _n[seat] && h[i].T >= from - 0.02; i++)
                if (t.Kind == RideKind.Bar ? h[i].Down >= Rules.Duck : OffShape(h[i], t.Shape[seat]) <= 1f) return true;
            return false;
        }

        public void Step(double dt)
        {
            Clock += dt;
            Gone = Course.GoneAt(Clock);
            for (int i = From; i < Course.Things.Count; i++)
            {
                var t = Course.Things[i];
                if (t.At - 0.03 > Clock) break;
                var m = _marks[i];
                bool all = true;
                // (of two riders both hands or none)
                bool big = t.Kind == RideKind.Big && Players == 2, both = big && m.Had[0] && m.Had[1];
                for (int k = 0; k < Players; k++)
                {
                    if (!Takes(t, k) || m.Done[k]) continue;
                    if (t.Kind is RideKind.Balloon or RideKind.Big)
                    {
                        if (big ? both : m.Had[k])
                        {
                            m.Done[k] = true;
                            Balloons[k] += RideCourse.Worth(t.Kind);
                            Row[k]++;
                            News.Add(new RideNews(t.Kind == RideKind.Big ? RideNewsKind.Big : RideNewsKind.Pop, t, k, Row[k]));
                        }
                        else if (Clock > t.At + RideRules.Late + RideRules.Wait)
                        {
                            m.Done[k] = true;
                            Row[k] = 0;
                            News.Add(new RideNews(RideNewsKind.Missed, t, k, 0));
                        }
                        else all = false;
                        continue;
                    }
                    if (Clock < t.At) { all = false; continue; }
                    bool did = Did(k, t);
                    m.Done[k] = true;
                    if (did) { Balloons[k] += RideCourse.Worth(t.Kind); Row[k]++; }
                    else Row[k] = 0;
                    News.Add(new RideNews(t.Kind == RideKind.Bar ? did ? RideNewsKind.Under : RideNewsKind.Bonk : did ? RideNewsKind.Through : RideNewsKind.Crash, t, k, Row[k]));
                }
                if (all && i == From) From++;
            }
        }
    }

    /// <summary>What is kept: which ride one is on, how gentle it is, the best share of each (with one rider, with two), as text.</summary>
    public sealed class RideProgress
    {
        public int Ride = 1, Help;
        public readonly int[] Best = new int[RideRules.Rides + 1];

        public RideProgress(string text = "")
        {
            var p = (text ?? "").Split(';');
            if (p.Length < 4 || p[0] != "v3") return;
            if (int.TryParse(p[1], out int ride)) Ride = Mathf.Clamp(ride, 1, RideRules.Rides);
            if (int.TryParse(p[2], out int help)) Help = Mathf.Clamp(help, 0, 3);
            var b = p[3].Split(',');
            for (int i = 0; i < b.Length && i < RideRules.Rides; i++) if (int.TryParse(b[i], out int v)) Best[i + 1] = Mathf.Clamp(v, 0, 100);
        }

        public override string ToString()
        {
            var b = new string[RideRules.Rides];
            for (int i = 0; i < b.Length; i++) b[i] = Best[i + 1].ToString();
            return $"v3;{Ride};{Help};{string.Join(",", b)}";
        }

        /// <summary>A ride is over with that share of its balloons (of two riders the better one's). True: it was the best on it so far. With a star the next one comes; without, the same again, gentler.</summary>
        public bool Record(int ride, float share)
        {
            int per = Mathf.RoundToInt(share * 100f);
            bool best = per > Best[ride];
            if (best) Best[ride] = per;
            if (RideRules.StarsFor(share) > 0)
            {
                Help = share > 0.62f ? Mathf.Max(0, Help - 1) : Help;
                Ride = ride % RideRules.Rides + 1;
            }
            else
            {
                Ride = ride;
                Help = Mathf.Min(3, Help + 1);
            }
            return best;
        }
    }
}
