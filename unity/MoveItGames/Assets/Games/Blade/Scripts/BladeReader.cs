using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Blade
{
    /// <summary>A cut the camera saw: its way in the person's own view (x their right, y up), its speed in Wii's measure, whether
    /// its path crosses the other's body, which hand (-1 left, +1 right, 0 both together).</summary>
    public struct SeenCut
    {
        public Cut Cut;
        public int Hand;
    }

    /// <summary>The person's sword as drawn this frame: where the hilt is (torso lengths about the shoulders' middle, x their
    /// right, y up), which way the blade points (x right, y up, z toward the other; unit), how far the arm reaches toward the
    /// other (0 at the body .. 1 straight at it); in a guard, the other hand's place on the blade.</summary>
    public struct SwordPose
    {
        public Vector2 Hilt;
        public Vector3 Blade;
        public float Reach;
        public bool Guard;
        public Vector2 Other;
        /// <summary>The sword hand: -1 left, +1 right, 0 both together on the hilt.</summary>
        public int Hand;
    }

    /// <summary>
    /// A person in front of the camera as Wii's remote and B button (docs/wii-sword.md "Dueli!", reworked 2026-12-17 after the
    /// user's play test: "the sword more responsive to the movement of the hand; a way to tell blocking from attacking"). Hands in
    /// torso lengths about the shoulders' middle, x their right, y up.
    /// <list type="bullet">
    /// <item><b>The sword is the hand</b> (Wii's MotionPlus: the blade where the remote points, always): its hilt where the sword
    /// hand is, the blade along the arm from its shoulder (the arm's 3D line from its picture and its length: an arm that looks
    /// short points at the other), lifted a little as a fist holds a sword. Drawn from the camera's samples on the camera's clock
    /// (<see cref="PoseAt"/>, Boks!'s gloves' timing), not posed by the rules. Its line in the picture (<see cref="SwordAngle"/>)
    /// is what the computer watches: Wii's computer turns its guard across the player's sword.</item>
    /// <item><b>Two hands apart = the guard</b> (Wii's B held): both hands up and apart, as a sword held at both ends; the line
    /// between them is the blade (0 = level, 90 = upright), turned with the hands at once (nothing has to be held still, so a
    /// guard can be turned across a cut that's coming). It goes when a hand drops or they come together.</item>
    /// <item><b>One hand (or both together on the hilt) swung fast = a cut</b> (Wii's hard swing): fast enough and far enough,
    /// its way the way it went from where it set off, its speed its quickest (× <see cref="SpeedToWii"/>). Upward it must be
    /// quicker (raising the sword is how people wind up), the arm coming back after a cut is none, and in a guard only a hand
    /// that leaves the other still breaks out into a cut (turning the guard moves both). Reported once (<see cref="Cuts"/>) and
    /// refined (<see cref="Current"/>) while the hand goes on.</item>
    /// <item><b>The pose model's jumps</b>: a hand more than <see cref="MaxStep"/> away in one sample waits where it was for up to
    /// <see cref="JumpSeconds"/>.</item>
    /// </list>
    /// Engine-free.
    /// </summary>
    public sealed class BladeReader
    {
        public float MinVisibility = 0.35f;
        /// <summary>The guard: both hands above <see cref="GuardAbove"/> (the hips are at about -1), one of them above
        /// <see cref="GuardTop"/>, at least <see cref="GuardSpread"/> apart, for <see cref="GuardHold"/>; it lets go below
        /// <see cref="GuardBelow"/> or closer than <see cref="GuardLetGo"/>.</summary>
        public float GuardAbove = -0.75f, GuardTop = -0.3f, GuardSpread = 0.5f, GuardWide = 2.4f, GuardLetGo = 0.35f, GuardBelow = -0.9f, GuardHold = 0.08f;
        /// <summary>A hand above this holds the sword (the other hanging): it becomes the sword hand.</summary>
        public float RaisedAbove = -0.7f;
        /// <summary>A cut: this fast (torso lengths a second; upward this fast: raising the sword is no cut), this far from where
        /// the hand set off. (Before 2026-12-17: 3 and 0.5, which started the lunge late.)</summary>
        public float CutSpeed = 2.6f, UpCutSpeed = 6f, MinTravel = 0.32f;
        /// <summary>Within this long after a cut, a move back the other way is the arm coming back (or down to rest), not a
        /// cut, unless it's at least this quick (a back-slash meant as one).</summary>
        public float ReturnWindow = 1f, ReturnSpeed = 6f;
        /// <summary>The hand has set off once it's quicker than this; a cut ends once it's slower, or after this long.</summary>
        public float MovingSpeed = 1.2f, CutSeconds = 0.4f;
        /// <summary>Wii's measure (degrees a frame of the blade's turn) per torso length a second of the hand (ours).</summary>
        public float SpeedToWii = 2.2f, MaxWii = 26f;
        /// <summary>Both hands closer than this hold one hilt: they move as one, a two-handed cut.</summary>
        public float Together = 0.45f;
        /// <summary>A hand that moved less than this has stayed where it was (holding the guard's other end).</summary>
        public float StillTravel = 0.2f;
        /// <summary>The other's body in the picture (as a mirror): a cut must pass within this far of the middle and between
        /// these heights (forgiving: the blade is a metre).</summary>
        public float BodyHalfWidth = 0.95f, BodyTop = 1.05f, BodyBottom = -1.8f;
        public float MaxStep = 0.7f, JumpSeconds = 0.24f;
        /// <summary>The drawn blade: the arm's line lifted by this much and tipped this much toward the other (a fist holds a
        /// sword up from its forearm).</summary>
        public float BladeLift = 0.3f, BladeAhead = 0.2f;
        /// <summary>An arm's length (torso lengths) learnt from how far the hand gets from its shoulder: never under / over these,
        /// forgotten at this rate a second (someone stepping back).</summary>
        public float ArmMin = 0.9f, ArmMax = 1.5f, ArmForget = 0.03f;
        /// <summary>The drawn hands run this many camera frames behind the newest sample and glide on past it this long (s):
        /// Boks!'s gloves (110 ms behind the hand at 60 frames a second).</summary>
        public float ShownMargin = 0f, ShownGlide = 0.06f;
        /// <summary>The drawn hands' One Euro filter (cutoff, beta, speed cutoff) as a reader is made.</summary>
        public static Vector3 ShownFilter = new Vector3(1.2f, 3f, 3f);

        public sealed class Hand
        {
            internal readonly int Side;
            internal readonly Vector2[] At = new Vector2[16];
            internal readonly double[] Times = new double[16];
            internal int Count;
            public Vector2 Place;
            public float Speed;
            internal Vector2 SetOff;
            internal double SetOffAt;
            internal bool Moving, Armed = true;
            internal double AwaySince = -1, SeenAt;
            internal float Reach = 1.15f;
            internal readonly HandInterpolator Shown = new HandInterpolator(ShownFilter.x, ShownFilter.y, ShownFilter.z) { AheadUnit = 1f };
            internal Hand(int side) { Side = side; }
            internal void Reset() { Count = 0; Moving = false; Armed = true; AwaySince = -1; Speed = 0f; Shown.Reset(); }
            internal Vector2 Back(int n) => At[(Count - 1 - n + 160) % 16];
            internal double TimeBack(int n) => Times[(Count - 1 - n + 160) % 16];
        }

        public readonly Hand Left = new Hand(-1), Right = new Hand(1);
        /// <summary>Cuts that started with the last sample read.</summary>
        public readonly List<SeenCut> Cuts = new List<SeenCut>(2);
        /// <summary>The cut under way (refined each sample), if any.</summary>
        public SeenCut? Current { get; private set; }
        public bool Guard { get; private set; }
        public float GuardAngle { get; private set; } = 90f;
        /// <summary>The sword hand: the one raised alone (or the one that cut last); the right at first.</summary>
        public int SwordHand { get; private set; } = 1;
        /// <summary>Both hands together on the hilt.</summary>
        public bool TwoHanded { get; private set; }
        /// <summary>Where the hilt is (newest sample).</summary>
        public Vector2 SwordAt { get; private set; } = new Vector2(0.3f, -0.4f);
        /// <summary>The sword's line in the picture (0..180, 0 = level), newest sample: in a guard the guard's, else the arm's.</summary>
        public float SwordAngle { get; private set; } = 60f;
        /// <summary>How much of the blade lies across the picture (0 = pointing straight at the other: no line to see).</summary>
        public float SwordShown { get; private set; }
        public int Jumps { get; private set; }

        float _unit, _shoulderHalf = 0.4f;
        bool _started;
        double _lastTime = double.NegativeInfinity, _guardSince = -1, _unguardSince = -1, _cutStart;
        int _cutHand;
        Vector2 _cutFrom, _cutMin, _cutMax, _lastWay;
        float _cutPeak;
        double _lastEnd = double.NegativeInfinity;

        public Hand Of(int side) => side < 0 ? Left : Right;

        public void Reset()
        {
            _started = false;
            _lastTime = double.NegativeInfinity;
            Left.Reset();
            Right.Reset();
            Cuts.Clear();
            Current = null;
            Guard = TwoHanded = false;
            _guardSince = _unguardSince = -1;
            _lastEnd = double.NegativeInfinity;
        }

        /// <summary>Reads <paramref name="body"/>'s newest camera sample (false if it's the one read before), received at
        /// <paramref name="localNow"/> (the game's clock, for drawing it).</summary>
        public bool Read(Body body, double localNow)
        {
            if (body == null || body.SampleTime <= _lastTime) return false;
            Read(body.SampleTime, body.Joints, body.Raw, body.Visibility, localNow);
            return true;
        }

        /// <summary>One sample: the smooth joints (the body's place, its size) and the raw ones (the hands).</summary>
        public void Read(double time, Vector3[] smooth, Vector3[] raw, float[] visibility) => Read(time, smooth, raw, visibility, time);

        public void Read(double time, Vector3[] smooth, Vector3[] raw, float[] visibility, double localNow)
        {
            Cuts.Clear();
            float dt = Mathf.Clamp((float)(time - _lastTime), 0f, 0.25f);
            if (time - _lastTime > 0.5) { Left.Reset(); Right.Reset(); Current = null; }
            _lastTime = time;
            var shoulders = Mid(smooth, Joint.LeftShoulder, Joint.RightShoulder);
            var hips = Mid(smooth, Joint.LeftHip, Joint.RightHip);
            float torso = Vector2.Distance(shoulders, hips);
            if (torso < 1e-3f) return;
            if (!_started) { _started = true; _unit = torso; }
            _unit = Mathf.Lerp(_unit, torso, 1f - Mathf.Exp(-dt / 2f));
            float half = Mathf.Abs(smooth[(int)Joint.RightShoulder].x - smooth[(int)Joint.LeftShoulder].x) * 0.5f / _unit;
            _shoulderHalf = Mathf.Lerp(_shoulderHalf, Mathf.Clamp(half, 0.15f, 0.6f), 1f - Mathf.Exp(-dt / 1f));

            Sample(Left, Joint.LeftWrist, time, raw, visibility, shoulders, localNow, dt);
            Sample(Right, Joint.RightWrist, time, raw, visibility, shoulders, localNow, dt);
            Cutting(time);
            Guarding(time);
            Holding();
        }

        void Sample(Hand h, Joint wrist, double time, Vector3[] raw, float[] visibility, Vector3 shoulders, double localNow, float dt)
        {
            if (visibility[(int)wrist] < MinVisibility) return;
            var w = raw[(int)wrist];
            var at = new Vector2((w.x - shoulders.x) / _unit, (w.y - shoulders.y) / _unit);
            if (h.Count > 0)
            {
                float since = (float)(time - h.SeenAt);
                if (Vector2.Distance(at, h.Place) > MaxStep * Mathf.Max(1f, since * 30f))
                {
                    if (h.AwaySince < 0) { h.AwaySince = time; Jumps++; }
                    if (time - h.AwaySince < JumpSeconds) return;
                    h.Count = 0;  // it stayed there: the hand really is there
                }
            }
            h.AwaySince = -1;
            h.SeenAt = time;
            int i = h.Count % 16;
            h.At[i] = at;
            h.Times[i] = time;
            h.Count++;
            h.Place = at;
            h.Shown.Sample(time, at, true, localNow);
            // the arm's length: as far as the hand has got from its shoulder lately
            float reach = Vector2.Distance(at, ShoulderOf(h.Side));
            h.Reach = Mathf.Clamp(Mathf.Max(h.Reach - ArmForget * dt, reach), ArmMin, ArmMax);
            // speed over two samples (one sample's noise halved)
            if (h.Count >= 3)
            {
                float span = (float)(time - h.TimeBack(2));
                h.Speed = span > 1e-3f ? Vector2.Distance(at, h.Back(2)) / span : 0f;
            }
            else h.Speed = 0f;
            if (!h.Moving && h.Speed >= MovingSpeed)
            {
                h.Moving = true;
                h.SetOff = h.Count >= 3 ? h.Back(2) : at;
                h.SetOffAt = h.Count >= 3 ? h.TimeBack(2) : time;
            }
            else if (h.Moving && h.Speed < MovingSpeed * 0.8f) h.Moving = false;
            if (!h.Moving && h.Speed < MovingSpeed * 0.8f) h.Armed = true;
        }

        Vector2 ShoulderOf(int side) => new Vector2(side * _shoulderHalf, 0f);

        void Cutting(double time)
        {
            if (Current.HasValue)
            {
                var moving = _cutHand == 0 ? (Left.Speed + Right.Speed) * 0.5f : Of(_cutHand).Speed;
                var at = HandAt(_cutHand);
                _cutPeak = Mathf.Max(_cutPeak, moving);
                Grow(at);
                if (moving < MovingSpeed || time - _cutStart > CutSeconds)
                {
                    _lastWay = Current.Value.Cut.Way;
                    _lastEnd = time;
                    Current = null;
                    return;
                }
                Current = Seen(_cutHand, at);
                return;
            }
            if (Left.Count == 0 || Right.Count == 0)
            {
                var only = Left.Count > 0 ? Left : Right.Count > 0 ? Right : null;
                if (only != null) TryCut(only.Side, time);
                return;
            }
            // in a guard only one hand breaking out while the other has held still all the while is a cut: turning the guard
            // moves both (and one of them stops a sample before the other)
            if (Guard)
            {
                if (Left.Moving && StayedSince(Right, Left.SetOffAt)) TryCut(-1, time);
                else if (Right.Moving && StayedSince(Left, Right.SetOffAt)) TryCut(1, time);
                return;
            }
            // both hands together: one two-handed cut; else each hand on its own (not both alike, raising a guard)
            bool together = Vector2.Distance(Left.Place, Right.Place) < Together;
            if (together)
            {
                if (Left.Armed && Right.Armed && Left.Moving && Right.Moving) TryCut(0, time);
                return;
            }
            // both moving the same way or mirrored (raising or lowering a guard, spreading the hands): no cut, however the two
            // speed up and slow down (at the end of such a move one hand is still quick for a sample while the other isn't)
            if (Left.Moving && Right.Moving)
            {
                var l = (Left.Place - Left.SetOff).normalized;
                var r = (Right.Place - Right.SetOff).normalized;
                if (Vector2.Dot(l, r) > 0.3f || Vector2.Dot(l, new Vector2(-r.x, r.y)) > 0.6f) return;
            }
            var first = Right.Speed >= Left.Speed ? Right : Left;
            var second = first == Right ? Left : Right;
            if (!TryCut(first.Side, time)) TryCut(second.Side, time);
        }

        bool TryCut(int side, double time)
        {
            var h = side == 0 ? null : Of(side);
            if (h != null && (!h.Armed || !h.Moving)) return false;
            float speed = side == 0 ? (Left.Speed + Right.Speed) * 0.5f : h.Speed;
            var at = HandAt(side);
            var from = side == 0 ? (Left.SetOff + Right.SetOff) * 0.5f : h.SetOff;
            var travel = at - from;
            if (travel.magnitude < MinTravel) return false;
            float need = travel.normalized.y > 0.5f ? UpCutSpeed : CutSpeed;
            if (time - _lastEnd < ReturnWindow && Vector2.Dot(travel.normalized, _lastWay) < -0.3f) need = Mathf.Max(need, ReturnSpeed);
            if (speed < need) return false;
            _cutHand = side;
            _cutStart = time;
            _cutFrom = from;
            _cutMin = Vector2.Min(from, at);
            _cutMax = Vector2.Max(from, at);
            _cutPeak = speed;
            if (side == 0) { Left.Armed = Right.Armed = false; }
            else { h.Armed = false; SwordHand = side; }
            Guard = false;
            _guardSince = -1;
            var seen = Seen(side, at);
            Current = seen;
            Cuts.Add(seen);
            return true;
        }

        void Grow(Vector2 at)
        {
            _cutMin = Vector2.Min(_cutMin, at);
            _cutMax = Vector2.Max(_cutMax, at);
        }

        SeenCut Seen(int side, Vector2 at)
        {
            var travel = at - _cutFrom;
            var cut = Cut.Of(travel.sqrMagnitude > 1e-6f ? travel : Vector2.down, Mathf.Min(_cutPeak * SpeedToWii, MaxWii));
            // its path passes by the other's body (seen as a mirror of one's own): near the middle, between head and legs
            float nearest = _cutMin.x > 0f ? _cutMin.x : _cutMax.x < 0f ? -_cutMax.x : 0f;
            cut.Reaches = nearest <= BodyHalfWidth && _cutMax.y >= BodyBottom && _cutMin.y <= BodyTop;
            return new SeenCut { Cut = cut, Hand = side };
        }

        Vector2 HandAt(int side) => side == 0 ? (Left.Place + Right.Place) * 0.5f : Of(side).Place;

        /// <summary>The hand hasn't moved more than <see cref="StillTravel"/> since <paramref name="since"/>.</summary>
        bool StayedSince(Hand h, double since)
        {
            if (h.Speed >= MovingSpeed) return false;
            int n = Mathf.Min(h.Count, 15);
            for (int k = 0; k < n; k++)
            {
                if (Vector2.Distance(h.Back(k), h.Place) > StillTravel) return false;
                if (h.TimeBack(k) <= since) return true;
            }
            return true;
        }

        void Guarding(double time)
        {
            if (Current.HasValue) { Guard = false; _guardSince = -1; return; }
            var spread = Right.Place - Left.Place;
            bool both = Left.Count > 0 && Right.Count > 0;
            bool up = both && Left.Place.y > GuardAbove && Right.Place.y > GuardAbove && Mathf.Max(Left.Place.y, Right.Place.y) > GuardTop;
            bool apart = spread.magnitude >= GuardSpread && spread.magnitude <= GuardWide;
            if (!Guard)
            {
                if (up && apart)
                {
                    if (_guardSince < 0) _guardSince = time;
                    if (time - _guardSince >= GuardHold) { Guard = true; _unguardSince = -1; GuardAngle = LineAngle(spread); }
                }
                else _guardSince = -1;
                return;
            }
            bool holds = both && Left.Place.y > GuardBelow && Right.Place.y > GuardBelow && spread.magnitude >= GuardLetGo;
            if (!holds)
            {
                if (_unguardSince < 0) _unguardSince = time;
                if (time - _unguardSince >= GuardHold) { Guard = false; _guardSince = -1; }
                return;
            }
            _unguardSince = -1;
            // the blade follows the hands' line (doubled angles: a line has no head), only the sample's noise taken off
            float target = LineAngle(spread);
            float d = Mathf.DeltaAngle(GuardAngle * 2f, target * 2f) * 0.5f;
            GuardAngle = Mathf.Repeat(GuardAngle + d * 0.8f, 180f);
        }

        /// <summary>Which hand holds the sword and where it points, from the newest samples.</summary>
        void Holding()
        {
            bool both = Left.Count > 0 && Right.Count > 0;
            TwoHanded = both && !Guard && Vector2.Distance(Left.Place, Right.Place) < Together;
            if (!Guard && !Current.HasValue && both)
            {
                bool l = Left.Place.y > RaisedAbove, r = Right.Place.y > RaisedAbove;
                if (l != r) SwordHand = l ? -1 : 1;
            }
            if (Guard)
            {
                SwordAt = Of(SwordHand).Place;
                SwordAngle = GuardAngle;
                SwordShown = 1f;
                return;
            }
            var hilt = TwoHanded ? (Left.Place + Right.Place) * 0.5f : Of(SwordHand).Place;
            var shoulder = TwoHanded ? Vector2.zero : ShoulderOf(SwordHand);
            float reach = TwoHanded ? Mathf.Max(Left.Reach, Right.Reach) : Of(SwordHand).Reach;
            var blade = BladeOf(hilt, shoulder, reach, BladeLift, BladeAhead);
            SwordAt = hilt;
            var flat = new Vector2(blade.x, blade.y);
            SwordShown = flat.magnitude;
            if (SwordShown > 0.2f) SwordAngle = LineAngle(flat);
        }

        /// <summary>The sword as drawn at <paramref name="localNow"/>: the hands on the camera's clock (smooth between samples,
        /// a little behind the hand), the blade along the arm or, in a guard, from the sword hand to the other.</summary>
        public SwordPose PoseAt(double localNow, float frameDt)
        {
            var l = Shown(Left, localNow, frameDt);
            var r = Shown(Right, localNow, frameDt);
            if (Guard)
            {
                var hilt = SwordHand < 0 ? l : r;
                var other = SwordHand < 0 ? r : l;
                var line = other - hilt;
                if (line.magnitude < 0.2f)
                {
                    float a = GuardAngle * Mathf.Deg2Rad;
                    line = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f;
                }
                var blade = new Vector3(line.x, line.y, line.magnitude * 0.15f).normalized;
                return new SwordPose { Hilt = hilt, Blade = blade, Reach = 0.55f, Guard = true, Other = other, Hand = SwordHand };
            }
            bool together = Left.Count > 0 && Right.Count > 0 && Vector2.Distance(l, r) < Together;
            var at = together ? (l + r) * 0.5f : SwordHand < 0 ? l : r;
            var shoulder = together ? Vector2.zero : ShoulderOf(SwordHand);
            float reach = together ? Mathf.Max(Left.Reach, Right.Reach) : Of(SwordHand).Reach;
            var b = BladeOf(at, shoulder, reach, BladeLift, BladeAhead);
            return new SwordPose
            {
                Hilt = at, Blade = b, Reach = ArmAhead(at, shoulder, reach), Guard = false, Other = SwordHand < 0 ? r : l,
                Hand = together ? 0 : SwordHand,
            };
        }

        Vector2 Shown(Hand h, double localNow, float frameDt)
        {
            if (!h.Shown.HasSample) return new Vector2(h.Side * 0.3f, -1f);
            h.Shown.Margin = ShownMargin;
            h.Shown.MaxExtrapolation = ShownGlide;
            return h.Shown.Evaluate(localNow, frameDt, out _);
        }

        /// <summary>How far an arm reaches toward the other (0..1): what of its length the picture doesn't show.</summary>
        public static float ArmAhead(Vector2 hand, Vector2 shoulder, float armLength)
        {
            float flat = Mathf.Clamp01(Vector2.Distance(hand, shoulder) / Mathf.Max(armLength, 0.1f));
            return Mathf.Sqrt(1f - flat * flat);
        }

        /// <summary>A sword held in the hand at <paramref name="hand"/>: the arm's line from <paramref name="shoulder"/> in 3D
        /// (an arm that looks shorter than its length points toward the other), lifted and tipped forward a little (x right, y up,
        /// z toward the other; unit).</summary>
        public static Vector3 BladeOf(Vector2 hand, Vector2 shoulder, float armLength, float lift, float ahead)
        {
            var arm = hand - shoulder;
            float len = arm.magnitude;
            float flat = Mathf.Clamp01(len / Mathf.Max(armLength, 0.1f));
            float forward = Mathf.Sqrt(1f - flat * flat);
            var dir = len > 1e-4f ? new Vector3(arm.x / len * flat, arm.y / len * flat, forward) : Vector3.forward;
            return (dir + new Vector3(0f, lift, ahead)).normalized;
        }

        /// <summary>A line's angle, 0..180 (0 = level, 90 = upright).</summary>
        public static float LineAngle(Vector2 v) => Mathf.Repeat(Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg, 180f);

        static Vector3 Mid(Vector3[] j, Joint a, Joint b) => (j[(int)a] + j[(int)b]) * 0.5f;
    }
}
