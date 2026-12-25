// Written by art/vrapo/export.py: every obstacle's size, measured on its model. Don't edit by hand.
namespace MoveIt.Games.Runner
{
    /// <summary>A thing on the path as its model is (m): to each side of its middle, its top, what's free under it, from where to where along the path.</summary>
    public readonly struct RunnerSize
    {
        public readonly float Half, Top, Under, From, To;
        public RunnerSize(float half, float top, float under, float from, float to) { Half = half; Top = top; Under = under; From = from; To = to; }
    }

    public static class RunnerSizes
    {
        public static readonly RunnerSize Log = new RunnerSize(0.97f, 0.60f, 0.00f, -0.43f, 0.29f);
        public static readonly RunnerSize Trunk = new RunnerSize(5.18f, 0.61f, 0.00f, -0.47f, 0.33f);
        public static readonly RunnerSize Dolmen = new RunnerSize(1.21f, 1.70f, 1.18f, -0.47f, 0.41f);
        public static readonly RunnerSize LongNeck = new RunnerSize(9.90f, 1.84f, 1.17f, -0.40f, 0.32f);
        public static readonly RunnerSize Boulder = new RunnerSize(1.15f, 1.95f, 0.00f, -1.11f, 0.92f);
        public static readonly RunnerSize Horned = new RunnerSize(1.06f, 2.15f, 0.00f, -1.51f, 2.44f);
        public static readonly RunnerSize Egg = new RunnerSize(0.24f, 0.30f, 0.00f, -0.24f, 0.24f);
        public static readonly RunnerSize Gate = new RunnerSize(4.46f, 3.88f, 0.00f, -0.21f, 0.28f);

        /// <summary>How many different stretches of valley there are (Vrapo.fbx Stretch0 ...).</summary>
        public const int Stretches = 6;
        /// <summary>Where a long-neck has room beside the path: in which stretch, on which side, from where to where in it (m).</summary>
        public static readonly (int stretch, int side, float from, float to)[] NeckRoom =
        {
            (0, 1, 10.5f, 13.0f),
            (1, -1, 4.5f, 7.5f),
            (2, 1, 7.0f, 9.0f),
            (3, -1, 11.5f, 14.0f),
            (4, 1, 14.5f, 18.5f),
            (5, -1, 15.5f, 17.5f),
        };
    }
}
