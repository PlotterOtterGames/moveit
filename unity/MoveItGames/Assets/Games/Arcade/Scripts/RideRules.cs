using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// Every number of the ride (2026-12-25), by which ride it is: the first is slow with few things, each one after it a little quicker and fuller, to the twelfth. Whoever went home with few
    /// balloons gets the same ride again, quietly gentler (<see cref="Help"/>). Hands are measured in torso lengths from the middle of the shoulders, + right on the screen: a child's reach is a child's.
    /// </summary>
    public sealed class RideRules
    {
        public const int Rides = 12;

        /// <summary>0 the first ride .. 1 the last.</summary>
        public readonly float Strength;
        public readonly int Ride, Players;

        public RideRules(int ride, int players = 1, int help = 0)
        {
            Ride = Mathf.Clamp(ride, 1, Rides);
            Players = Mathf.Clamp(players, 1, 2);
            Strength = Mathf.Clamp01((Ride - 1 - 1.6f * help) / (Rides - 1f));
        }

        float By(float first, float last) => first + (last - first) * Strength;

        /// <summary>The car's own speed times this.</summary>
        public float Pace => By(0.80f, 1.16f);
        /// <summary>From one thing to the next (s).</summary>
        public float Gap => By(2.25f, 1.38f);
        /// <summary>How near a hand has to be to a balloon (torso lengths).</summary>
        public float Reach => By(0.50f, 0.42f);
        /// <summary>A hand that was there this long before the balloon comes still has it; this long after it can still be got (s).</summary>
        public const float Early = 0.26f, Late = 0.20f;
        /// <summary>How low one has to be under a bar (torso lengths under standing height), and since when before it that counts (s).</summary>
        public float Duck => By(0.20f, 0.25f);
        public const float DuckBefore = 0.34f;
        /// <summary>How far off a shape's directions an arm may be (degrees); how long before the board it counts (s).</summary>
        public float Off => By(34f, 26f);
        public const float ShapeBefore = 0.42f;
        /// <summary>How long after a balloon has gone by the camera may still tell of a hand that had it (s).</summary>
        public const float Wait = 0.30f;
        /// <summary>What a shape and a bar are worth: the balloons that hang on them.</summary>
        public const int OnBoard = 3, OnBar = 2, OnBig = 5;
        /// <summary>How many of the shapes one may meet.</summary>
        public int Shapes => Mathf.Clamp(Ride + 1, 2, RideShape.All.Length);

        /// <summary>The share of all balloons for one, two, three stars.</summary>
        public static readonly float[] Stars = { 0.40f, 0.70f, 0.92f };
        public static int StarsFor(float share) => share >= Stars[2] ? 3 : share >= Stars[1] ? 2 : share >= Stars[0] ? 1 : 0;

        /// <summary>The middle of a shoulder (torso lengths from between them); a hand at the end of an arm in that direction.</summary>
        public const float Shoulder = 0.376f, Arm = 0.88f;
        public static Vector2 HandAt(int side, float degrees, float far = Arm)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(side * (Shoulder + Mathf.Cos(a) * far), Mathf.Sin(a) * far);
        }
    }
}
