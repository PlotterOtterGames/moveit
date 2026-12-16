using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Tennis
{
    /// <summary>
    /// A real court (metres; doubles is played: the alleys are in after the serve): the net along x at z = 0, the player's
    /// team (0) at z &lt; 0 facing +z, the other team (1) at z &gt; 0 facing -z. x grows to the right as the player sees it
    /// (the camera is behind team 0).
    /// </summary>
    public static class Court
    {
        public const float HalfLength = 11.885f;
        /// <summary>The doubles sidelines (the net posts stand outside them).</summary>
        public const float HalfWidth = 5.485f;
        /// <summary>The singles sidelines: the service boxes' width.</summary>
        public const float SinglesHalfWidth = 4.115f;
        /// <summary>The service line's distance from the net.</summary>
        public const float ServiceLine = 6.40f;
        public const float NetCenter = 0.914f, NetPost = 1.07f;
        /// <summary>The posts stand this far outside the doubles sidelines.</summary>
        public const float PostX = HalfWidth + 0.914f;
        /// <summary>A real ball (the rules; the game draws it bigger so it reads on a TV).</summary>
        public const float BallRadius = 0.033f;

        /// <summary>-1 for team 0's half (z &lt; 0), +1 for team 1's.</summary>
        public static float Side(int team) => team == 0 ? -1f : 1f;

        /// <summary>A team's own right, in x: team 0 faces +z (right = +x), team 1 faces -z (right = -x).</summary>
        public static float RightSign(int team) => team == 0 ? 1f : -1f;

        /// <summary>The net's height at x: it sags to the middle.</summary>
        public static float NetHeight(float x)
        {
            float k = Mathf.Clamp01(Mathf.Abs(x) / PostX);
            return NetCenter + (NetPost - NetCenter) * k * k;
        }

        /// <summary>The team whose half <paramref name="z"/> is in.</summary>
        public static int TeamAt(float z) => z < 0f ? 0 : 1;

        /// <summary>A bounce at <paramref name="p"/> is in <paramref name="team"/>'s half of the court (a ball touching a
        /// line is in): the doubles court with its alleys, or the singles court.</summary>
        public static bool InCourt(Vector3 p, int team, bool doubles = true)
        {
            float depth = p.z * Side(team);
            float half = doubles ? HalfWidth : SinglesHalfWidth;
            return depth >= 0f && depth <= HalfLength + BallRadius && Mathf.Abs(p.x) <= half + BallRadius;
        }

        /// <summary>A serve bouncing at <paramref name="p"/> is in the box of <paramref name="receiver"/>: the deuce
        /// box is on the receiver's right, the advantage box on its left.</summary>
        public static bool InServiceBox(Vector3 p, int receiver, bool deuceCourt)
        {
            float depth = p.z * Side(receiver);
            float across = p.x * RightSign(receiver) * (deuceCourt ? 1f : -1f);
            return depth >= 0f && depth <= ServiceLine + BallRadius && across >= -BallRadius && across <= SinglesHalfWidth + BallRadius;
        }
    }

    /// <summary>The ball: where, how fast, its spin (+1 = heavy topspin, -1 = slice) and the rally's pace it was hit at.</summary>
    public struct BallState
    {
        public Vector3 Position, Velocity;
        public float Spin;
        /// <summary>
        /// The rally's pace this ball was hit at (<see cref="TennisMatch.PaceFor"/>; 0 counts as 1). Below 1 (a rally's
        /// slow start) time runs that much slower for it (<see cref="TimeScale"/>): it flies the arc it would at pace 1,
        /// only slower, gravity and drag with it. Above 1 it was hit that much harder (TennisMatch's Launch):
        /// it flies flatter and sooner to the same spot under the same gravity. (Until 2026-12-06 the pace sped up time
        /// at every pace: at the top pace the ball fell at twice gravity; as a harder hit only, the slow start was a moon
        /// ball 6.7 m high.)
        /// </summary>
        public float Pace;

        public BallState(Vector3 position, Vector3 velocity, float spin = 0f, float pace = 1f)
        {
            Position = position;
            Velocity = velocity;
            Spin = spin;
            Pace = pace;
        }

        /// <summary>How fast time runs for this ball: its <see cref="Pace"/> below 1, else 1 (a default, zero, pace
        /// counting as 1).</summary>
        public float TimeScale => Pace > 0f ? Mathf.Min(1f, Pace) : 1f;
    }

    /// <summary>What happened to the ball during one step.</summary>
    public enum BallEvent { None, Bounce, Net }

    /// <summary>One point of a predicted path.</summary>
    public struct PathPoint
    {
        public double Time;
        public BallState Ball;
        /// <summary>Bounces so far (counted on the whole court).</summary>
        public int Bounces;
        public BallEvent Event;
    }

    /// <summary>
    /// The ball's flight, after Wii Sports' tennis (read from its code on 2026-12-06: docs/wii-tennis.md): gravity a little
    /// stronger than Earth's, air drag (a ball leaves the racket quick and slows on its way), spin that dies away, a push
    /// from topspin that dips the ball, building up only as the ball nears the net (it never pulls a shot into the net: the
    /// dip comes after it), a slice whose lift is mostly turned into speed (it skids on, low and quick), and bounces that
    /// keep two thirds of the fall (<see cref="Restitution"/>) and lose speed along the court to friction (at most a fifth
    /// of the fall's speed: the ball comes on instead of dying). Fixed steps with gravity and drag integrated exactly (the spin's push held over a
    /// step), so a path predicted ahead is the path the ball will fly (players run to where it will really be), and
    /// <see cref="Aim"/>, which flies the same steps, lands the ball where it aims.
    /// </summary>
    public static class BallPhysics
    {
        /// <summary>m/s² (Wii: 0.00216 decimetres per (1/240 s)², 12.44: its arcs a little snappier than Earth's).</summary>
        public const float Gravity = 12.44f;
        /// <summary>Air drag, per second: the velocity times e^(-Drag t) (Wii: × 0.9986 every 1/240 s; a ball loses
        /// 29 % of its speed in a second).</summary>
        public const float Drag = 0.336f;
        /// <summary>The spin dies away, per second (Wii: × 0.995 every 1/240 s: 70 % gone in a second).</summary>
        public const float SpinDecay = 1.2f;
        /// <summary>The spin's push at full spin, per m/s of the ball's speed (m/s²; Wii: 5.73e-3 × the spin in radians a
        /// step × the speed a step, its heaviest topspin 0.523 rad a step, 240 steps a second): at 25 m/s heavy topspin
        /// pulls the ball down with 18 m/s² on top of gravity.</summary>
        public const float Lift = 0.72f;
        /// <summary>The spin's push grows in over this far before the net ((1 - |z| / this)² while the ball heads for the
        /// net, all of it past the net; Wii: 125 decimetres).</summary>
        public const float LiftReach = 12.5f;
        /// <summary>A backspin's push is turned this far from lifting the ball to pushing it on (degrees; Wii: 75).</summary>
        const float BackspinTurn = 75f;
        /// <summary>A bounce keeps this much of the fall's speed: a grass court's (Wii's court keeps 0.75, its walls and
        /// net posts 0.5; its rally is flatter than ours: with 0.75 our slower, higher balls came up to 1.7-2.1 m behind
        /// the baseline, with 0.68 they are met at the baseline at 0.5-1.5 m).</summary>
        public const float Restitution = 0.68f;
        /// <summary>A bounce's friction takes at most this much of the fall's speed off the ball's speed along the court
        /// (Wii: 0.2); less with topspin (it kicks on), more with a slice (it grips).</summary>
        public const float Friction = 0.2f;
        public const float Step = 1f / 120f;
        static readonly float StepDrag = Mathf.Exp(-Drag * Step), StepSpin = Mathf.Exp(-SpinDecay * Step);
        static readonly float BackspinLift = Mathf.Cos(BackspinTurn * Mathf.Deg2Rad), BackspinOn = Mathf.Sin(BackspinTurn * Mathf.Deg2Rad);

        /// <summary>The ball is rolling (or lying) on the ground: no more bounces, gravity no longer pulls it.</summary>
        public static bool Resting(in BallState b) => b.Position.y <= Court.BallRadius + 1e-4f && Mathf.Abs(b.Velocity.y) < 1e-3f;

        /// <summary>The ball's acceleration besides the drag: gravity and its spin's push (both slowed with its time:
        /// <see cref="BallState.TimeScale"/>).</summary>
        public static Vector3 Acceleration(in BallState b)
        {
            if (Resting(b)) return Vector3.zero;
            float s = b.TimeScale;
            var a = new Vector3(0f, -Gravity * s * s, 0f);
            var v = b.Velocity;
            float speed = v.magnitude, along = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            if (b.Spin == 0f || speed < 0.05f || along < 1e-3f) return a;
            float push = Lift * s * Mathf.Abs(b.Spin) * speed;
            if (v.z * b.Position.z < 0f)
            {
                // still heading for the net: only a little of it yet
                float k = 1f - Mathf.Min(1f, Mathf.Abs(b.Position.z) / LiftReach);
                push *= k * k;
            }
            // across the flight and downward: the velocity turned a quarter turn down in its vertical plane
            var down = new Vector3(v.y * v.x / along, -along, v.y * v.z / along) / speed;
            if (b.Spin > 0f) return a + down * push;
            return a - down * (push * BackspinLift) + v * (push * BackspinOn / speed);
        }

        /// <summary>A ball at <paramref name="p"/> with <paramref name="v"/>, <paramref name="t"/> s later under the drag
        /// <paramref name="k"/> (<paramref name="decay"/> = e^(-k t)) and a constant acceleration <paramref name="a"/>:
        /// exact.</summary>
        static void Drift(Vector3 p, Vector3 v, Vector3 a, float k, float t, float decay, out Vector3 position, out Vector3 velocity)
        {
            var terminal = a / k;
            position = p + terminal * t + (v - terminal) * ((1f - decay) / k);
            velocity = terminal + (v - terminal) * decay;
        }

        /// <summary>The drag on this ball (per second of the game's time).</summary>
        static float DragOf(in BallState b) => Drag * b.TimeScale;

        /// <summary>Where the ball will be <paramref name="t"/> s on (a fraction of a step: no bounce or net; never below
        /// the ground). For drawing it between steps.</summary>
        public static Vector3 PositionAfter(in BallState b, float t)
        {
            float k = DragOf(b);
            Drift(b.Position, b.Velocity, Acceleration(b), k, t, Mathf.Exp(-k * t), out var p, out _);
            p.y = Mathf.Max(Court.BallRadius, p.y);
            return p;
        }

        /// <summary>One step of flight (no net, no ground): <see cref="Advance"/> and <see cref="Aim"/> fly the same.</summary>
        static void Fly(ref BallState b, float dt, out Vector3 before, out Vector3 velocityBefore, out Vector3 a, out float k)
        {
            before = b.Position;
            velocityBefore = b.Velocity;
            a = Acceleration(b);
            float s = b.TimeScale;
            k = Drag * s;
            bool step = dt == Step && s == 1f;
            Drift(before, velocityBefore, a, k, dt, step ? StepDrag : Mathf.Exp(-k * dt), out b.Position, out b.Velocity);
            b.Spin *= step ? StepSpin : Mathf.Exp(-SpinDecay * s * dt);
        }

        /// <summary>Back to the moment within the step the ball touched the ground (else a fast ball bounces up to a step,
        /// 20 cm, past where it landed: a ball on the line could be called out): its time into the step.</summary>
        static float Touch(Vector3 before, Vector3 velocityBefore, Vector3 a, float k, float dt, out Vector3 position, out Vector3 velocity)
        {
            float lo = 0f, hi = dt;
            for (int i = 0; i < 16; i++)
            {
                float m = 0.5f * (lo + hi);
                Drift(before, velocityBefore, a, k, m, Mathf.Exp(-k * m), out var q, out _);
                if (q.y > Court.BallRadius) lo = m;
                else hi = m;
            }
            Drift(before, velocityBefore, a, k, hi, Mathf.Exp(-k * hi), out position, out velocity);
            position.y = Court.BallRadius;
            return hi;
        }

        /// <summary>Advances the ball by <paramref name="dt"/> (at most one <see cref="Step"/> for exact bounces).</summary>
        public static BallEvent Advance(ref BallState b, float dt)
        {
            Fly(ref b, dt, out var before, out var velocityBefore, out var a, out float k);

            // the net: crossing z = 0 below the tape (inside the posts)
            if ((before.z < 0f) != (b.Position.z < 0f) && Mathf.Abs(b.Velocity.z) > 1e-4f)
            {
                float share = -before.z / (b.Position.z - before.z);
                var at = Vector3.Lerp(before, b.Position, share);
                if (Mathf.Abs(at.x) <= Court.PostX && at.y - Court.BallRadius < Court.NetHeight(at.x))
                {
                    float back = before.z < 0f ? -1f : 1f;
                    b.Position = new Vector3(at.x, at.y, back * (Court.BallRadius + 0.02f));
                    b.Velocity = new Vector3(b.Velocity.x * 0.2f, Mathf.Max(0f, b.Velocity.y) * 0.2f, -b.Velocity.z * 0.1f);
                    b.Spin = 0f;
                    return BallEvent.Net;
                }
            }

            if (b.Position.y < Court.BallRadius && b.Velocity.y < 0f)
            {
                Touch(before, velocityBefore, a, k, dt, out b.Position, out var v);
                float fall = -v.y, along = Mathf.Sqrt(v.x * v.x + v.z * v.z), spin = b.Spin;
                float loss = Mathf.Min(along, Friction * fall * (1f - 0.6f * Mathf.Clamp(spin, -1f, 1f)));
                float keep = along > 1e-5f ? (along - loss) / along : 0f;
                b.Velocity = new Vector3(v.x * keep, fall * Restitution, v.z * keep);
                b.Spin = spin * 0.4f;
                if (b.Velocity.y < 0.6f * b.TimeScale)   // (a slow-motion ball's bounces are as high as a quick one's)
                {
                    b.Velocity.y = 0f;     // rolling
                    b.Velocity *= 0.9f;
                }
                return BallEvent.Bounce;
            }
            return BallEvent.None;
        }

        /// <summary>
        /// The path from <paramref name="start"/> for <paramref name="seconds"/>, one point per step (the first is the
        /// start itself). Stops early after <paramref name="maxBounces"/> bounces or at the net.
        /// </summary>
        public static void Predict(BallState start, double startTime, float seconds, List<PathPoint> into, int maxBounces = 2)
        {
            into.Clear();
            var b = start;
            int bounces = 0;
            into.Add(new PathPoint { Time = startTime, Ball = b });
            int steps = Mathf.CeilToInt(seconds / Step);
            for (int i = 1; i <= steps; i++)
            {
                var e = Advance(ref b, Step);
                if (e == BallEvent.Bounce) bounces++;
                into.Add(new PathPoint { Time = startTime + i * Step, Ball = b, Bounces = bounces, Event = e });
                if (e == BallEvent.Net || bounces >= maxBounces) break;
            }
        }

        /// <summary>The ball on a predicted path at <paramref name="time"/> (between points: interpolated).</summary>
        public static BallState At(List<PathPoint> path, double time)
        {
            if (path.Count == 0) return default;
            if (time <= path[0].Time) return path[0].Ball;
            for (int i = 1; i < path.Count; i++)
            {
                if (path[i].Time < time) continue;
                var a = path[i - 1];
                var b = path[i];
                float k = (float)((time - a.Time) / System.Math.Max(1e-6, b.Time - a.Time));
                if (b.Event != BallEvent.None) return k < 0.5f ? a.Ball : b.Ball;   // don't blend across a bounce
                return new BallState(Vector3.Lerp(a.Ball.Position, b.Ball.Position, k), Vector3.Lerp(a.Ball.Velocity, b.Ball.Velocity, k), b.Ball.Spin);
            }
            return path[path.Count - 1].Ball;
        }

        /// <summary>
        /// The launch velocity that lands a ball from <paramref name="from"/> on <paramref name="to"/> (on the ground),
        /// leaving the racket at <paramref name="speed"/> m/s along the court (it slows on its way: the drag), clearing the
        /// net by <paramref name="clearance"/> (the arc is raised, by hitting it slower, until it does).
        /// <paramref name="flightTime"/> is the time to the bounce. Flown by the same steps as the ball itself.
        /// </summary>
        public static Vector3 Aim(Vector3 from, Vector3 to, float speed, float spin, float clearance, out float flightTime)
        {
            float dx = to.x - from.x, dz = to.z - from.z;
            float dist = Mathf.Max(0.5f, Mathf.Sqrt(dx * dx + dz * dz));
            float ux = dx / dist, uz = dz / dist;
            bool crosses = (from.z < 0f) != (to.z < 0f);
            speed = Mathf.Max(2f, speed);
            Vector3 v = default;
            flightTime = 0f;
            for (int i = 0; i < 60; i++)
            {
                v = LandAt(from, ux, uz, speed, spin, dist, out flightTime, out float netY, out float netX);
                if (!crosses || clearance <= -10f || float.IsNaN(netY) || netY - Court.BallRadius >= Court.NetHeight(netX) + clearance) break;
                speed *= 0.96f;
            }
            return v;
        }

        /// <summary>The launch at <paramref name="speed"/> along (<paramref name="ux"/>, <paramref name="uz"/>) whose
        /// flight lands <paramref name="dist"/> away: its upward speed found by regula falsi on the distance it lands at
        /// (which grows with it).</summary>
        static Vector3 LandAt(Vector3 from, float ux, float uz, float speed, float spin, float dist, out float time, out float netY, out float netX)
        {
            float Off(float vy, out float t, out float ny, out float nx)
            {
                var p = Land(from, new Vector3(ux * speed, vy, uz * speed), spin, out t, out ny, out nx);
                return (p.x - from.x) * ux + (p.z - from.z) * uz - dist;
            }
            // a bracket around the drag-free arc's upward speed
            float t0 = dist / speed;
            float guess = (Court.BallRadius - from.y + 0.5f * Gravity * t0 * t0) / t0;
            float lo = guess - 2f, hi = guess + 2f;
            float fLo = Off(lo, out time, out netY, out netX), fHi = Off(hi, out time, out netY, out netX);
            for (int i = 0; i < 12 && fLo > 0f; i++) { lo -= 4f; fLo = Off(lo, out time, out netY, out netX); }
            for (int i = 0; i < 12 && fHi < 0f; i++) { hi += 4f; fHi = Off(hi, out time, out netY, out netX); }
            // Illinois: regula falsi that halves the stale end's value
            float vy = hi, f = fHi;
            int side = 0;
            for (int i = 0; i < 40 && Mathf.Abs(f) > 0.005f; i++)
            {
                vy = fHi - fLo != 0f ? (lo * fHi - hi * fLo) / (fHi - fLo) : 0.5f * (lo + hi);
                f = Off(vy, out time, out netY, out netX);
                if (f > 0f)
                {
                    hi = vy;
                    fHi = f;
                    if (side == 1) fLo *= 0.5f;
                    side = 1;
                }
                else
                {
                    lo = vy;
                    fLo = f;
                    if (side == -1) fHi *= 0.5f;
                    side = -1;
                }
            }
            Off(vy, out time, out netY, out netX);
            return new Vector3(ux * speed, vy, uz * speed);
        }

        /// <summary>A flight to where it first touches the ground (the net let through), flown by the same steps as
        /// <see cref="Advance"/>: where, when (<paramref name="time"/>), and how high it crosses the net
        /// (<paramref name="netY"/>, at <paramref name="netX"/>; NaN if it doesn't).</summary>
        static Vector3 Land(Vector3 from, Vector3 v, float spin, out float time, out float netY, out float netX)
        {
            var b = new BallState(from, v, spin);
            netY = float.NaN;
            netX = 0f;
            for (int i = 0; i < 2400; i++)
            {
                Fly(ref b, Step, out var before, out var velocityBefore, out var a, out float k);
                if ((before.z < 0f) != (b.Position.z < 0f) && float.IsNaN(netY))
                {
                    float share = -before.z / (b.Position.z - before.z);
                    netY = Mathf.Lerp(before.y, b.Position.y, share);
                    netX = Mathf.Lerp(before.x, b.Position.x, share);
                }
                if (b.Position.y < Court.BallRadius && b.Velocity.y < 0f)
                {
                    time = i * Step + Touch(before, velocityBefore, a, k, Step, out var p, out _);
                    return p;
                }
            }
            time = 2400 * Step;
            return b.Position;
        }

        /// <summary>A launch that drops into the net (a mistake): aimed at <paramref name="to"/> but too low to clear it.</summary>
        public static Vector3 IntoTheNet(Vector3 from, Vector3 to, float speed)
        {
            float dz = to.z - from.z, dx = to.x - from.x;
            float dist = Mathf.Max(0.5f, Mathf.Sqrt(dx * dx + dz * dz));
            float vx = dx / dist * Mathf.Max(2f, speed), vz = dz / dist * Mathf.Max(2f, speed);
            // reach the net at about half its height (short of it is too low)
            float lo = -10f, hi = 20f;
            for (int i = 0; i < 30; i++)
            {
                float vy = 0.5f * (lo + hi);
                Land(from, new Vector3(vx, vy, vz), 0f, out _, out float netY, out _);
                if (float.IsNaN(netY) || netY < Court.NetCenter * 0.5f) lo = vy;
                else hi = vy;
            }
            return new Vector3(vx, 0.5f * (lo + hi), vz);
        }
    }
}
