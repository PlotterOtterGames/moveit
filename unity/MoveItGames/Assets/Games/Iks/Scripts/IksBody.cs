using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Iks
{
    /// <summary>A part of the body, for where the paint lands and stays.</summary>
    public enum Part { Head, Torso, UpperArmL, ForearmL, UpperArmR, ForearmR, ThighL, ShinL, ThighR, ShinR }

    /// <summary>A thick line: what a limb and a stroke of paint both are.</summary>
    public readonly struct Capsule
    {
        public readonly Vector2 A, B;
        public readonly float R;
        public readonly Part Part;

        public Capsule(Vector2 a, Vector2 b, float r, Part part = Part.Torso)
        {
            A = a;
            B = b;
            R = r;
            Part = part;
        }

        /// <summary>The gap between two (under 0: how deep they go into each other), and where on this one they are closest.</summary>
        public float Gap(in Capsule o, out Vector2 at)
        {
            float d = Segments(A, B, o.A, o.B, out at);
            return d - R - o.R;
        }

        public float Gap(in Capsule o) => Gap(o, out _);

        /// <summary>Do they touch? (Most are far apart: their boxes say so.)</summary>
        public bool Touches(in Capsule o)
        {
            float r = R + o.R;
            if (Mathf.Min(A.x, B.x) - r > Mathf.Max(o.A.x, o.B.x) || Mathf.Max(A.x, B.x) + r < Mathf.Min(o.A.x, o.B.x)) return false;
            if (Mathf.Min(A.y, B.y) - r > Mathf.Max(o.A.y, o.B.y) || Mathf.Max(A.y, B.y) + r < Mathf.Min(o.A.y, o.B.y)) return false;
            return Gap(o) < 0f;
        }

        /// <summary>The distance of two segments; <paramref name="on"/> the closest point of the first.</summary>
        static float Segments(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 on)
        {
            Vector2 r = b - a, s = d - c;
            float cross = r.x * s.y - r.y * s.x;
            if (Mathf.Abs(cross) > 1e-9f)
            {
                Vector2 q = c - a;
                float t = (q.x * s.y - q.y * s.x) / cross, u = (q.x * r.y - q.y * r.x) / cross;
                if (t >= 0f && t <= 1f && u >= 0f && u <= 1f)
                {
                    on = a + r * t;
                    return 0f;
                }
            }
            on = a;
            float best = Point(a, c, d, out _);
            void Try(float dist, Vector2 at, ref Vector2 o)
            {
                if (dist >= best) return;
                best = dist;
                o = at;
            }
            Try(Point(b, c, d, out _), b, ref on);
            float f = Point(c, a, b, out var p);
            Try(f, p, ref on);
            f = Point(d, a, b, out p);
            Try(f, p, ref on);
            return best;
        }

        static float Point(Vector2 p, Vector2 a, Vector2 b, out Vector2 at)
        {
            Vector2 ab = b - a;
            float l = ab.sqrMagnitude, t = l < 1e-12f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l);
            at = a + ab * t;
            return Vector2.Distance(p, at);
        }
    }

    /// <summary>
    /// A body in the camera's picture (view space: x to the screen's right, y up, picture heights), as Iks! sees it: the seventeen joints with a
    /// thickness. There is no cut-out of the person on the box, so what touches the paint is worked out from this.
    /// </summary>
    public sealed class Figure
    {
        public readonly Vector2[] J = new Vector2[Skeleton.JointCount];
        /// <summary>The camera is sure of this joint. What it isn't sure of never touches anything (in doubt for the player).</summary>
        public readonly bool[] Sure = new bool[Skeleton.JointCount];
        /// <summary>The torso's length in the picture: everything is measured in it, so a child and a grown-up play the same game.</summary>
        public float Unit;

        // how thick a body is, torso lengths
        public const float HeadR = 0.25f, ArmR = 0.085f, ForearmR = 0.075f, HandR = 0.085f, ThighR = 0.13f, ShinR = 0.095f, HandOut = 0.16f;

        public Vector2 this[Joint j] => J[(int)j];
        public Vector2 Shoulders => (this[Joint.LeftShoulder] + this[Joint.RightShoulder]) * 0.5f;
        public Vector2 Hips => (this[Joint.LeftHip] + this[Joint.RightHip]) * 0.5f;
        public bool Seen(Joint j) => Sure[(int)j];
        /// <summary>The body itself was seen (its trunk).</summary>
        public bool Whole => Unit > 1e-4f && Seen(Joint.LeftShoulder) && Seen(Joint.RightShoulder) && Seen(Joint.LeftHip) && Seen(Joint.RightHip);

        public void CopyFrom(Figure o)
        {
            System.Array.Copy(o.J, J, J.Length);
            System.Array.Copy(o.Sure, Sure, Sure.Length);
            Unit = o.Unit;
        }

        /// <summary>The body as thick lines. Only what the camera is sure of.</summary>
        public void Capsules(List<Capsule> to)
        {
            to.Clear();
            float u = Unit;
            Vector2 ls = this[Joint.LeftShoulder], rs = this[Joint.RightShoulder], lh = this[Joint.LeftHip], rh = this[Joint.RightHip];
            if (Whole)
            {
                Vector2 s = (ls + rs) * 0.5f, h = (lh + rh) * 0.5f;
                to.Add(new Capsule(ls, rs, 0.10f * u, Part.Torso));
                to.Add(new Capsule(ls, lh, 0.10f * u, Part.Torso));
                to.Add(new Capsule(rs, rh, 0.10f * u, Part.Torso));
                to.Add(new Capsule(s, h, 0.20f * u, Part.Torso));
                if (Seen(Joint.Nose))
                {
                    // the head's middle is a little over the nose, on the line up from the shoulders
                    var n = this[Joint.Nose];
                    var up = (n - s).sqrMagnitude > 1e-8f ? (n - s).normalized : Vector2.up;
                    var c = n + up * (0.05f * u);
                    to.Add(new Capsule(c - up * (0.03f * u), c + up * (0.05f * u), HeadR * u, Part.Head));
                }
            }
            Limb(to, Joint.LeftShoulder, Joint.LeftElbow, ArmR, Part.UpperArmL);
            Limb(to, Joint.RightShoulder, Joint.RightElbow, ArmR, Part.UpperArmR);
            Forearm(to, Joint.LeftElbow, Joint.LeftWrist, Part.ForearmL);
            Forearm(to, Joint.RightElbow, Joint.RightWrist, Part.ForearmR);
            Limb(to, Joint.LeftHip, Joint.LeftKnee, ThighR, Part.ThighL);
            Limb(to, Joint.RightHip, Joint.RightKnee, ThighR, Part.ThighR);
            Limb(to, Joint.LeftKnee, Joint.LeftAnkle, ShinR, Part.ShinL);
            Limb(to, Joint.RightKnee, Joint.RightAnkle, ShinR, Part.ShinR);
        }

        void Limb(List<Capsule> to, Joint a, Joint b, float r, Part part)
        {
            if (Seen(a) && Seen(b)) to.Add(new Capsule(this[a], this[b], r * Unit, part));
        }

        void Forearm(List<Capsule> to, Joint elbow, Joint wrist, Part part)
        {
            if (!Seen(elbow) || !Seen(wrist)) return;
            Vector2 e = this[elbow], w = this[wrist];
            to.Add(new Capsule(e, w, ForearmR * Unit, part));
            to.Add(new Capsule(w, Hand(elbow, wrist), HandR * Unit, part));
        }

        /// <summary>The hand's end: a little on past the wrist.</summary>
        public Vector2 Hand(Joint elbow, Joint wrist)
        {
            Vector2 e = this[elbow], w = this[wrist];
            float d = Vector2.Distance(e, w);
            return d < 1e-5f ? w : w + (w - e) / d * Mathf.Min(HandOut * Unit, d);
        }

        /// <summary>The two joints a part lies between.</summary>
        public static (Joint a, Joint b) Ends(Part p) => p switch
        {
            Part.UpperArmL => (Joint.LeftShoulder, Joint.LeftElbow),
            Part.ForearmL => (Joint.LeftElbow, Joint.LeftWrist),
            Part.UpperArmR => (Joint.RightShoulder, Joint.RightElbow),
            Part.ForearmR => (Joint.RightElbow, Joint.RightWrist),
            Part.ThighL => (Joint.LeftHip, Joint.LeftKnee),
            Part.ShinL => (Joint.LeftKnee, Joint.LeftAnkle),
            Part.ThighR => (Joint.RightHip, Joint.RightKnee),
            Part.ShinR => (Joint.RightKnee, Joint.RightAnkle),
            _ => (Joint.Nose, Joint.Nose),
        };

        /// <summary>The place and the way of a part, for paint that stays on it: its start, and its direction with its length.</summary>
        public (Vector2 from, Vector2 along) Frame(Part p)
        {
            switch (p)
            {
                case Part.Torso: return (Hips, Shoulders - Hips);
                case Part.Head:
                    var up = this[Joint.Nose] - Shoulders;
                    return (this[Joint.Nose], up.sqrMagnitude > 1e-8f ? up.normalized * Unit : new Vector2(0f, Unit));
                default:
                    var (a, b) = Ends(p);
                    return (this[a], this[b] - this[a]);
            }
        }
    }

    /// <summary>How somebody is built, torso lengths: a child's head sits differently and its legs are shorter. Learnt while they stand there.</summary>
    public sealed class Build
    {
        public float ShoulderHalf = 0.36f, HipHalf = 0.21f, Nose = 0.42f, UpperArm = 0.54f, Forearm = 0.50f, Thigh = 0.80f, Shin = 0.78f;

        /// <summary>Takes in a body as the camera sees it: a limb is as long as it was ever seen (pointing at the camera it looks shorter), slowly forgotten.</summary>
        public void Learn(Figure f, float seconds)
        {
            if (!f.Whole) return;
            float u = f.Unit, k = 1f - Mathf.Exp(-seconds / 1.2f);
            ShoulderHalf = Mathf.Lerp(ShoulderHalf, Mathf.Clamp(Vector2.Distance(f[Joint.LeftShoulder], f[Joint.RightShoulder]) * 0.5f / u, 0.28f, 0.46f), k);
            HipHalf = Mathf.Lerp(HipHalf, Mathf.Clamp(Vector2.Distance(f[Joint.LeftHip], f[Joint.RightHip]) * 0.5f / u, 0.14f, 0.30f), k);
            if (f.Seen(Joint.Nose)) Nose = Mathf.Lerp(Nose, Mathf.Clamp(Vector2.Distance(f[Joint.Nose], f.Shoulders) / u, 0.30f, 0.62f), k);
            UpperArm = Longest(UpperArm, f, Joint.LeftShoulder, Joint.LeftElbow, Joint.RightShoulder, Joint.RightElbow, 0.44f, 0.66f, seconds);
            Forearm = Longest(Forearm, f, Joint.LeftElbow, Joint.LeftWrist, Joint.RightElbow, Joint.RightWrist, 0.40f, 0.60f, seconds);
            Thigh = Longest(Thigh, f, Joint.LeftHip, Joint.LeftKnee, Joint.RightHip, Joint.RightKnee, 0.62f, 0.95f, seconds);
            Shin = Longest(Shin, f, Joint.LeftKnee, Joint.LeftAnkle, Joint.RightKnee, Joint.RightAnkle, 0.60f, 0.95f, seconds);
        }

        static float Longest(float now, Figure f, Joint a, Joint b, Joint c, Joint d, float least, float most, float seconds)
        {
            float seen = 0f;
            if (f.Seen(a) && f.Seen(b)) seen = Vector2.Distance(f[a], f[b]) / f.Unit;
            if (f.Seen(c) && f.Seen(d)) seen = Mathf.Max(seen, Vector2.Distance(f[c], f[d]) / f.Unit);
            if (seen <= 0f) return now;
            seen = Mathf.Clamp(seen, least, most);
            return Mathf.Lerp(now, seen, 1f - Mathf.Exp(-seconds / (seen > now ? 0.5f : 25f)));
        }

        public Build Copy() => (Build)MemberwiseClone();

        public static Build Child => new Build { ShoulderHalf = 0.35f, HipHalf = 0.20f, Nose = 0.52f, UpperArm = 0.50f, Forearm = 0.46f, Thigh = 0.70f, Shin = 0.68f };
    }

    /// <summary>
    /// A way to stand, in numbers a body can do: from it the page is made (the paint goes round it), and simulated players and the pictures of the
    /// tests are drawn with it. Angles in degrees; an arm hangs at 0, points to its own side at 90 and up at 180; a bend turns the forearm on, the same way.
    /// </summary>
    public struct Stance
    {
        /// <summary>The feet's middle, sideways from where one stood (torso lengths, + the screen's right).</summary>
        public float X;
        /// <summary>0 standing .. 1 squatting.</summary>
        public float Crouch;
        /// <summary>The trunk tips this much to the screen's right.</summary>
        public float Lean;
        public float ArmL, BendL, ArmR, BendR;
        /// <summary>A leg out to its side.</summary>
        public float LegL, LegR;
        /// <summary>Off the floor, torso lengths.</summary>
        public float Air;

        /// <summary>The same way in a mirror.</summary>
        public Stance Mirrored => new Stance { X = -X, Crouch = Crouch, Lean = -Lean, ArmL = ArmR, BendL = BendR, ArmR = ArmL, BendR = BendL, LegL = LegR, LegR = LegL, Air = Air };

        public static Stance Lerp(in Stance a, in Stance b, float t) => new Stance
        {
            X = Mathf.Lerp(a.X, b.X, t), Crouch = Mathf.Lerp(a.Crouch, b.Crouch, t), Lean = Mathf.Lerp(a.Lean, b.Lean, t),
            ArmL = Mathf.Lerp(a.ArmL, b.ArmL, t), BendL = Mathf.Lerp(a.BendL, b.BendL, t), ArmR = Mathf.Lerp(a.ArmR, b.ArmR, t), BendR = Mathf.Lerp(a.BendR, b.BendR, t),
            LegL = Mathf.Lerp(a.LegL, b.LegL, t), LegR = Mathf.Lerp(a.LegR, b.LegR, t), Air = Mathf.Lerp(a.Air, b.Air, t),
        };

        /// <summary>Standing there as one does.</summary>
        public static readonly Stance Rest = new Stance { ArmL = 12f, BendL = -4f, ArmR = 12f, BendR = -4f, LegL = 5f, LegR = 5f };

        /// <summary>The body standing this way. <paramref name="floor"/>: the middle between the feet as one stands at rest (view space).</summary>
        public void Place(Build b, Vector2 floor, float unit, Figure to)
        {
            to.Unit = unit;
            for (int i = 0; i < to.Sure.Length; i++) to.Sure[i] = true;
            static Vector2 Dir(float deg) => new Vector2(Mathf.Sin(deg * Mathf.Deg2Rad), -Mathf.Cos(deg * Mathf.Deg2Rad));   // 0 down, + to the right
            // the legs: squatting the knees go out and the thighs come toward the camera (they look shorter)
            float squat = Crouch, tip = Lean;
            float thigh = b.Thigh * Mathf.Lerp(1f, 0.42f, squat), shin = b.Shin * Mathf.Lerp(1f, 0.80f, squat);
            float outL = LegL + 34f * squat, outR = LegR + 34f * squat;
            float Down(float leg, float o) => thigh * Mathf.Cos(o * Mathf.Deg2Rad) + shin * Mathf.Cos(Mathf.Lerp(o, leg * 0.5f, squat) * Mathf.Deg2Rad);
            float hip = Mathf.Max(Down(LegL, outL), Down(LegR, outR)) + Air;
            Vector2 at = floor + new Vector2(X, hip) * unit;
            var up = new Vector2(Mathf.Sin(Lean * Mathf.Deg2Rad), Mathf.Cos(Lean * Mathf.Deg2Rad));
            var right = new Vector2(up.y, -up.x);
            // leaning, the hips go a little the other way
            at -= right * (unit * 0.25f * Mathf.Sin(Lean * Mathf.Deg2Rad));
            void Set(Joint j, Vector2 p) => to.J[(int)j] = p;
            // (view space is a mirror: the player's right is the screen's right)
            Vector2 rh = at + right * (b.HipHalf * unit), lh = at - right * (b.HipHalf * unit), s = at + up * unit;
            Vector2 rs = s + right * (b.ShoulderHalf * unit), ls = s - right * (b.ShoulderHalf * unit);
            Set(Joint.LeftHip, lh);
            Set(Joint.RightHip, rh);
            Set(Joint.LeftShoulder, ls);
            Set(Joint.RightShoulder, rs);
            var nose = s + up * (b.Nose * unit);
            Set(Joint.Nose, nose);
            Set(Joint.LeftEye, nose + (up * 0.07f - right * 0.07f) * unit);
            Set(Joint.RightEye, nose + (up * 0.07f + right * 0.07f) * unit);
            Set(Joint.LeftEar, nose + (up * 0.03f - right * 0.15f) * unit);
            Set(Joint.RightEar, nose + (up * 0.03f + right * 0.15f) * unit);
            void Arm(Joint elbow, Joint wrist, Vector2 from, float arm, float bend, float side)
            {
                var e = from + Dir(side * arm - tip * 0.35f) * (b.UpperArm * unit);
                Set(elbow, e);
                Set(wrist, e + Dir(side * (arm + bend) - tip * 0.35f) * (b.Forearm * unit));
            }
            Arm(Joint.RightElbow, Joint.RightWrist, rs, ArmR, BendR, 1f);
            Arm(Joint.LeftElbow, Joint.LeftWrist, ls, ArmL, BendL, -1f);
            void Leg(Joint knee, Joint ankle, Vector2 from, float leg, float o, float side, float crouch)
            {
                var k = from + Dir(side * o) * (thigh * unit);
                Set(knee, k);
                Set(ankle, k + Dir(side * Mathf.Lerp(o, leg * 0.5f, crouch)) * (shin * unit));
            }
            Leg(Joint.RightKnee, Joint.RightAnkle, rh, LegR, outR, 1f, Crouch);
            Leg(Joint.LeftKnee, Joint.LeftAnkle, lh, LegL, outL, -1f, Crouch);
        }
    }
}
