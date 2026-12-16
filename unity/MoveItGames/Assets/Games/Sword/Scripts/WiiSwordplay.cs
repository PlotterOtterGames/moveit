using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// The computer's curves read from Wii Sports Resort's Swordplay on the user's disc (2026-12-08, docs/wii-sword.md):
    /// its duel has a hundred ranked computer duellists (rank 0 the strongest, 99 the weakest), each a record of how often it
    /// attacks, guards, strikes back after a block, feints and keeps a combo going. These are the records' averages over
    /// the bands of ranks where the values change, interpolated between the bands' middles. Shpata!'s climb maps its
    /// strength onto ranks 99 .. 25 (<see cref="Rank"/>): Wii's strongest quarter reacts in a sixth of a second, more than a
    /// camera and a child can answer.
    /// </summary>
    public static class WiiSwordplay
    {
        // the bands' middles (ranks 5-15, 16-28, 29-36, 37-52, 53-68, 69-84, 85-99)
        static readonly float[] Ranks = { 10f, 22f, 32.5f, 44.5f, 60.5f, 76.5f, 92f };
        // the chance it guards when it decides how to stand
        static readonly float[] Defense = { 0.69f, 0.5f, 0.5f, 0.35f, 0.3f, 0.2f, 0.12f };
        // the chance it strikes straight back out of a defence that worked
        static readonly float[] Counter = { 1f, 1f, 0.69f, 0.46f, 0.24f, 0.11f, 0.1f };
        // of its swings, the share that are feints (the cut turns to another way during the swing)
        static readonly float[] Feint = { 0.3f, 0.38f, 0.16f, 0f, 0f, 0f, 0f };
        // after a cut of a combo was blocked, the chance it goes on rather than recoil and back off
        static readonly float[] Retry = { 0.16f, 0.03f, 0.06f, 0f, 0f, 0f, 0f };

        /// <summary>Shpata!'s strength 0 .. 1 as a rank among Wii's duellists (99 .. 25).</summary>
        public static float Rank(float strength) => Mathf.Lerp(99f, 25f, Mathf.Clamp01(strength));

        public static float DefenseAt(float rank) => At(Defense, rank);
        public static float CounterAt(float rank) => At(Counter, rank);
        public static float FeintAt(float rank) => At(Feint, rank);
        public static float RetryAt(float rank) => At(Retry, rank);

        static float At(float[] table, float rank)
        {
            if (rank <= Ranks[0]) return table[0];
            for (int i = 1; i < Ranks.Length; i++)
                if (rank <= Ranks[i])
                    return Mathf.Lerp(table[i - 1], table[i], (rank - Ranks[i - 1]) / (Ranks[i] - Ranks[i - 1]));
            return table[table.Length - 1];
        }
    }
}
