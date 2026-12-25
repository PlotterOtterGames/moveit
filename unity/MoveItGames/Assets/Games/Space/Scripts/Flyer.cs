using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// The jetpack over a small round planet. It flies as the plane of Wii Sports Resort does (docs/wii-plane.md, read from its code): what one sees tips with
    /// the arms at once, the way it goes follows a moment later; it never slides sideways; diving gives speed, climbing costs none; let go and it levels
    /// itself; the engine always pulls it back to its own pace. Nothing here can end a flight: the ground is a soft bounce.
    /// </summary>
    public sealed class Flyer
    {
        /// <summary>Its own pace; the fastest; what the ground leaves of it (m a second).</summary>
        public const float Cruise = 17f, Fastest = 34f, Slowest = 9f;
        /// <summary>How fast it turns with the wings full over (radians a second), how steep it climbs and dives (radians).</summary>
        public const float TurnRate = 1.28f, ClimbAngle = 0.66f, DiveAngle = 0.72f;
        /// <summary>The way follows the hands this many seconds later; what one sees, this many.</summary>
        public const float FollowTurn = 0.13f, FollowClimb = 0.16f, SeenFollows = 0.055f;
        /// <summary>How near the ground it may come, where the ground begins to lift it, how high the air goes (m).</summary>
        public const float Lowest = 1.5f, Cushion = 4.5f, Ceiling = 44f;

        /// <summary>Where on the planet it is (a direction from its middle), which way along the ground it goes, how high over the water.</summary>
        public Vector3 Up, Ahead;
        public float Altitude;
        public float Speed = Cruise;
        /// <summary>Leaning hard it slows down and turns nearly on the spot, so that whoever leans toward something gets there and doesn't circle it.</summary>
        public bool Nimble;
        /// <summary>How high the air goes here (m).</summary>
        public float Top = Ceiling;
        /// <summary>How steep it goes (radians, + up), how fast it turns (radians a second, + right).</summary>
        public float Slope, Turning;
        /// <summary>As drawn: the wings' tilt (+ right wing down), the nose (+ up), radians; the rest of a barrel roll.</summary>
        public float Bank, Nose, Rolling;
        /// <summary>The ground under it (m over the water), and just now's bump into it (0..1).</summary>
        public float Under { get; private set; }
        public float Bumped { get; private set; }
        public float Clearance => Altitude - Under;
        public Vector3 Right => Vector3.Cross(Up, Ahead);
        /// <summary>The way it really goes, up or down included.</summary>
        public Vector3 Way => Ahead * Mathf.Cos(Slope) + Up * Mathf.Sin(Slope);

        int _roll;

        public void Place(Vector3 up, Vector3 ahead, float altitude, float speed = Cruise)
        {
            Up = up.normalized;
            Ahead = (ahead - Up * Vector3.Dot(Up, ahead)).normalized;
            Altitude = altitude;
            Speed = speed;
            Slope = Turning = Bank = Nose = Rolling = 0f;
            _roll = 0;
        }

        /// <summary>A push from a ring, a mote of dust.</summary>
        public void Push(float much) => Speed = Mathf.Min(Fastest, Speed + much);

        /// <summary>One whole turn round itself, that way.</summary>
        public void Roll(int way)
        {
            if (_roll != 0) return;
            _roll = way >= 0 ? 1 : -1;
            Rolling = 0f;
            Push(4f);
        }

        public bool InARoll => _roll != 0;

        /// <param name="roll">-1..1: the hands' tilt, + = right hand down.</param>
        /// <param name="climb">-1..1: the hands' height.</param>
        public void Step(float dt, float roll, float climb, Ground ground)
        {
            roll = Mathf.Clamp(roll, -1f, 1f);
            climb = Mathf.Clamp(climb, -1f, 1f);
            float r = ground.World.Radius;

            // what one sees is the hands themselves
            float seen = 1f - Mathf.Exp(-dt / SeenFollows);
            Bank += (roll * 1.05f - Bank) * seen;
            Nose += (climb * 0.55f + Slope * 0.35f - Nose) * seen;
            if (_roll != 0)
            {
                Rolling += _roll * dt * 2f * Mathf.PI / 0.62f;
                if (Mathf.Abs(Rolling) >= 2f * Mathf.PI) { Rolling = 0f; _roll = 0; }
            }

            // the way it goes: a gentle hand turns gently, a full one tightly (and tighter when it is slow)
            float turn = roll * (0.55f + 0.45f * Mathf.Abs(roll)) * TurnRate * Mathf.Sqrt(Cruise / Mathf.Max(Speed, Nimble ? 7f : 10f));
            Turning += (turn - Turning) * (1f - Mathf.Exp(-dt / FollowTurn));
            float slope = climb > 0f ? climb * ClimbAngle : climb * DiveAngle;

            // the ground ahead lifts it in time, the thin air at the top lets it go no further
            float reach = Mathf.Max(Speed, 8f) / r;
            float need = float.MinValue;
            for (int i = 1; i <= 4; i++)
            {
                float t = 0.22f * i;
                float wanted = ground.Height(Globe.Along(Up, Ahead, reach * t)) + (climb < -0.15f ? 2.1f : Cushion);
                need = Mathf.Max(need, Mathf.Atan2(wanted - Altitude, Speed * t));
            }
            if (need > slope) slope = Mathf.Min(need, 1.05f);
            float top = Mathf.Atan2(Top - Altitude, Speed * 0.7f);
            if (slope > top) slope = Mathf.Max(top, -0.35f);
            Slope += (slope - Slope) * (1f - Mathf.Exp(-dt / FollowClimb));

            // the pace: downhill quickens it, uphill is free, the engine brings it back
            float down = Mathf.Max(0f, -Mathf.Sin(Slope));
            Speed += down * 15f * dt;
            float lean = Nimble ? Mathf.Abs(roll) : 0f, pace = Cruise * (1f - 0.5f * lean * Mathf.Sqrt(lean));
            Speed += (pace - Speed) * (1f - Mathf.Exp(-dt * Mathf.Lerp(Speed > pace ? 0.42f : 1.6f, 3.2f, lean))) * (1f - 0.7f * down);
            Speed = Mathf.Clamp(Speed, Nimble ? 7f : Slowest, Fastest);

            // on its way round the ball
            float ds = Speed * dt;
            float a = ds * Mathf.Cos(Slope) / (r + Altitude);
            var up = (Up * Mathf.Cos(a) + Ahead * Mathf.Sin(a)).normalized;
            Ahead = Ahead * Mathf.Cos(a) - Up * Mathf.Sin(a);
            Up = up;
            Altitude += ds * Mathf.Sin(Slope);
            Ahead = Globe.Turned(Ahead, Up, Turning * dt);
            Ahead = (Ahead - Up * Vector3.Dot(Up, Ahead)).normalized;

            Under = ground.Height(Up);
            Bumped = 0f;
            if (Altitude < Under + Lowest)
            {
                Bumped = Mathf.Clamp01((Under + Lowest - Altitude) * 2f + Mathf.Max(0f, -Slope));
                Altitude = Under + Lowest;
                Slope = Mathf.Max(Slope, 0.12f);
                Speed = Mathf.Max(Slowest, Speed - 14f * dt * Bumped);
            }
        }
    }
}
