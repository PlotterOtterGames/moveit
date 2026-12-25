using System;

namespace MoveIt.Games.Runner
{
    /// <summary>What a thing on the path asks for.</summary>
    public enum Rule { Jump, Duck, Dodge, Egg }

    /// <summary>What stands on the path: art/vrapo's models by their names.</summary>
    public enum Piece { Log, Trunk, Dolmen, LongNeck, Boulder, Horned, Egg }

    /// <summary>One thing on the course: its lane (-1, 0, 1; 0 when it lies right across), how far along its middle is (m), an egg's height.</summary>
    public struct Spawn
    {
        public Piece Piece;
        public int Lane;
        public float At, Height;
        /// <summary>A long-neck: which side he stands on (-1 left, 1 right).</summary>
        public int Side;
        public Rule Rule => RunnerRules.RuleOf(Piece);
        public bool Wide => RunnerRules.IsWide(Piece);
    }

    /// <summary>
    /// Vrapo!'s rules (2026-12-23), no engine. What one sees is what one hits: every thing is as big as its model
    /// (<see cref="RunnerSizes"/>, measured in Blender), less a little on each side in the player's favour.
    ///
    /// The jump is quick up, a moment in the air, quick down: the camera and the screen already take a tenth of a second, so
    /// Dino's first picture of a jump is a hand's breadth off the ground and he is at the top a quarter of a second after it. The old
    /// one (an even arc of 0.8 s) had him at the top when the player had landed again.
    /// </summary>
    public static class RunnerRules
    {
        public const float LaneWidth = 2.2f;

        public const float JumpHeight = 1.5f, JumpRise = 0.24f, JumpHang = 0.13f, JumpFall = 0.25f;
        public const float JumpTime = JumpRise + JumpHang + JumpFall;
        /// <summary>A jump this shortly before landing isn't lost: it is made on landing.</summary>
        public const float JumpKept = 0.26f;
        public const float FastFall = 2.4f;               // ducking in the air: down at once
        public const float SlideLeast = 0.45f;

        // Dino
        public const float StandHeight = 1.75f, SlideHeight = 1.0f, HalfWidth = 0.38f, HalfDepth = 0.30f;
        /// <summary>What a touch forgives: at the top of a log, under a stone, at the sides.</summary>
        public const float ForgiveTop = 0.12f, ForgiveUnder = 0.10f, ForgiveSide = 0.26f;
        /// <summary>
        /// The world stands still this long when he touches something: the moment one feels, and time for the camera. A picture
        /// takes a tenth of a second to become a move; the jump the player made in time but the game hasn't heard of yet counts.
        /// </summary>
        public const float TouchHold = 0.15f;

        // eggs shield: a bump costs them all (they scatter), with none the run is over
        public const float TripSeconds = 0.75f, SafeSeconds = 1.7f, TripSlows = 0.62f, TripRecovers = 1.6f;

        public const float EggHeight = 0.95f, EggReach = 0.5f;

        public const float StartSpeed = 9f, MaxSpeed = 20f, Acceleration = 0.12f;
        public static float SpeedAt(float seconds) => Math.Min(MaxSpeed, StartSpeed + Acceleration * seconds);

        public static Rule RuleOf(Piece p) => p switch
        {
            Piece.Log or Piece.Trunk => Rule.Jump,
            Piece.Dolmen or Piece.LongNeck => Rule.Duck,
            Piece.Boulder or Piece.Horned => Rule.Dodge,
            _ => Rule.Egg,
        };

        public static bool IsWide(Piece p) => p is Piece.Trunk or Piece.LongNeck;

        public static RunnerSize SizeOf(Piece p) => p switch
        {
            Piece.Log => RunnerSizes.Log,
            Piece.Trunk => RunnerSizes.Trunk,
            Piece.Dolmen => RunnerSizes.Dolmen,
            Piece.LongNeck => RunnerSizes.LongNeck,
            Piece.Boulder => RunnerSizes.Boulder,
            Piece.Horned => RunnerSizes.Horned,
            _ => RunnerSizes.Egg,
        };

        /// <summary>The feet's height so many seconds into a jump.</summary>
        public static float JumpAt(float t)
        {
            if (t <= 0f || t >= JumpTime) return 0f;
            if (t < JumpRise) { float k = 1f - t / JumpRise; return JumpHeight * (1f - k * k); }
            t -= JumpRise;
            if (t < JumpHang) return JumpHeight;
            float f = (t - JumpHang) / JumpFall;
            return JumpHeight * (1f - f * f);
        }

        /// <summary>Does Dino (x, his feet, his top) touch the thing when he has run this far?</summary>
        public static bool Touches(in Spawn s, float distance, float x, float feet, float top)
        {
            var size = SizeOf(s.Piece);
            float z = distance - s.At;
            if (z < size.From - HalfDepth || z > size.To + HalfDepth) return false;
            if (!s.Wide && Math.Abs(x - s.Lane * LaneWidth) > size.Half + HalfWidth - ForgiveSide) return false;
            return s.Rule switch
            {
                Rule.Jump => feet < size.Top - ForgiveTop,
                Rule.Duck => top > size.Under + ForgiveUnder && feet < size.Top,
                Rule.Dodge => feet < size.Top - ForgiveTop,
                _ => false,
            };
        }

        public static bool Picks(in Spawn s, float distance, float x, float feet, float top)
        {
            float z = distance - s.At;
            return s.Rule == Rule.Egg && Math.Abs(z) < 0.55f && Math.Abs(x - s.Lane * LaneWidth) < 0.95f && s.Height > feet - EggReach && s.Height < top + EggReach;
        }
    }
}
