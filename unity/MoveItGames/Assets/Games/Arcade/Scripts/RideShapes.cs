// Written by art/ride/shapes.py: don't edit.
namespace MoveIt.Games.Arcade
{
    /// <summary>A shape one makes at a yellow board: both arms, each its upper and its lower half, in degrees over straight out to the side; L is the one on the left of the screen.</summary>
    public readonly struct RideShape
    {
        public readonly string Name;
        public readonly float UpperL, LowerL, UpperR, LowerR;
        public RideShape(string name, float upperL, float lowerL, float upperR, float lowerR) { Name = name; UpperL = upperL; LowerL = lowerL; UpperR = upperR; LowerR = lowerR; }
        /// <summary>The arms are straight: only where the hands are counts.</summary>
        public bool Straight => UpperL == LowerL && UpperR == LowerR;

        /// <summary>In the order one meets them as the rides go on.</summary>
        public static readonly RideShape[] All =
        {
            new RideShape("Up", 52f, 52f, 52f, 52f),
            new RideShape("Wide", 0f, 0f, 0f, 0f),
            new RideShape("SlashRight", -42f, -42f, 48f, 48f),
            new RideShape("SlashLeft", 48f, 48f, -42f, -42f),
            new RideShape("Low", -40f, -40f, -40f, -40f),
            new RideShape("SignRight", 0f, 0f, 60f, 60f),
            new RideShape("SignLeft", 60f, 60f, 0f, 0f),
            new RideShape("Strong", 6f, 84f, 6f, 84f),
            new RideShape("CactusRight", 6f, -78f, 6f, 84f),
            new RideShape("CactusLeft", 6f, 84f, 6f, -78f),
        };
    }
}
