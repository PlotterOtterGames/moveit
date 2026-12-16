using System;
using System.Globalization;
using System.Text;

namespace MoveIt.Games.Sword
{
    /// <summary>What a Speed Slice match brought, for the results card.</summary>
    public sealed class SliceReward
    {
        public bool Won;
        /// <summary>The next rival on the ladder opened (its number), else -1.</summary>
        public int NewRival = -1;
        /// <summary>The whole ladder beaten at this difficulty for the first time.</summary>
        public bool LadderDone;
        /// <summary>A quicker cut than ever at this difficulty (s from the arrow).</summary>
        public bool NewRecord;
    }

    /// <summary>
    /// Speed Slice's ladder (2026-12-08): per difficulty, the climb's twelve knights one after another as rivals (beating
    /// one opens the next), the one chosen on the map, the quickest cut ever; the map's players. Its own save under
    /// "sword.slice" ("c1"), apart from the climb's: the duel's progress is untouched. Pure logic (tests).
    /// </summary>
    public sealed class SliceProgress
    {
        public const int Difficulties = 3;
        /// <summary>Rivals beaten at each difficulty (the ladder: rival n opens when n are beaten).</summary>
        public readonly int[] Beaten = new int[Difficulties];
        public readonly int[] Selected = new int[Difficulties];
        /// <summary>The quickest right cut ever at each difficulty (s from the arrow; +inf: none yet).</summary>
        public readonly float[] Fastest = { float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity };
        /// <summary>The map's players: 0 against the computer, 1 two players side by side.</summary>
        public int Players;
        public int Matches, Wins;

        public static int Rivals => SwordCampaign.Fights;

        public bool Unlocked(SwordDifficulty d, int rival) => rival >= 0 && rival < Rivals && rival <= Beaten[(int)d];
        public bool Beat(SwordDifficulty d, int rival) => rival < Beaten[(int)d];
        public bool LadderDone(SwordDifficulty d) => Beaten[(int)d] >= Rivals;

        /// <summary>A match played against <paramref name="rival"/> (or between two players: rival -1).</summary>
        public SliceReward Record(SwordDifficulty d, int rival, bool won, float fastest)
        {
            var r = new SliceReward { Won = won };
            int i = (int)d;
            Matches++;
            if (fastest > 0f && fastest < Fastest[i])
            {
                r.NewRecord = !float.IsPositiveInfinity(Fastest[i]);
                Fastest[i] = fastest;
            }
            if (!won || rival < 0) return r;
            Wins++;
            if (rival == Beaten[i] && Beaten[i] < Rivals)
            {
                Beaten[i]++;
                if (Beaten[i] < Rivals) r.NewRival = Beaten[i];
                else r.LadderDone = true;
                if (Selected[i] == rival && Beaten[i] < Rivals) Selected[i] = Beaten[i];
            }
            return r;
        }

        const string Version = "c1";

        public string Save()
        {
            var sb = new StringBuilder(Version);
            sb.Append(';').Append(string.Join(",", Beaten));
            sb.Append(';').Append(string.Join(",", Selected));
            sb.Append(';').Append(Players).Append(';').Append(Matches).Append(';').Append(Wins).Append(';');
            for (int d = 0; d < Difficulties; d++)
            {
                if (d > 0) sb.Append(',');
                sb.Append(float.IsPositiveInfinity(Fastest[d]) ? "-" : Fastest[d].ToString("0.000", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public static SliceProgress Load(string text)
        {
            var p = new SliceProgress();
            if (string.IsNullOrEmpty(text) || !text.StartsWith(Version + ";", StringComparison.Ordinal)) return p;
            try
            {
                var parts = text.Split(';');
                int[] Ints(string s)
                {
                    var bits = s.Split(',');
                    var v = new int[Difficulties];
                    for (int d = 0; d < Difficulties && d < bits.Length; d++)
                        v[d] = int.Parse(bits[d], NumberStyles.Integer, CultureInfo.InvariantCulture);
                    return v;
                }
                var beaten = Ints(parts[1]);
                var selected = Ints(parts[2]);
                for (int d = 0; d < Difficulties; d++)
                {
                    p.Beaten[d] = Math.Max(0, Math.Min(Rivals, beaten[d]));
                    p.Selected[d] = Math.Max(0, Math.Min(Math.Min(Rivals - 1, p.Beaten[d]), selected[d]));
                }
                p.Players = Math.Max(0, Math.Min(1, int.Parse(parts[3], CultureInfo.InvariantCulture)));
                p.Matches = int.Parse(parts[4], CultureInfo.InvariantCulture);
                p.Wins = int.Parse(parts[5], CultureInfo.InvariantCulture);
                var fast = parts[6].Split(',');
                for (int d = 0; d < Difficulties && d < fast.Length; d++)
                    if (fast[d] != "-" && float.TryParse(fast[d], NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && f > 0f)
                        p.Fastest[d] = f;
            }
            catch (Exception)
            {
                return new SliceProgress();
            }
            return p;
        }
    }
}
