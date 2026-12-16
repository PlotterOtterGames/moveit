using System;
using System.Globalization;
using System.Text;

namespace MoveIt.Games.Sword
{
    /// <summary>What a Showdown stage played brought (the results screen).</summary>
    public sealed class ShowdownReward
    {
        public bool Won, FirstWin, NewBestCombo;
        public int Stars, NewStars;
        /// <summary>The whole path done at this difficulty for the first time.</summary>
        public bool PathDone;
    }

    /// <summary>
    /// Showdown's progress, kept on the box beside the climb's (its own PlayerPrefs key: the climb's "s1" save is untouched):
    /// per difficulty the best stars of each of the path's stages (each opens when the one before is cleared), the stage
    /// chosen, the best combo. Pure logic (tests); saved as "d1".
    /// </summary>
    public sealed class ShowdownProgress
    {
        public static int Stages => ShowdownLevel.Paths.Length;
        readonly int[,] _stars = new int[SwordProgress.Difficulties, ShowdownLevel.Paths.Length];
        public readonly int[] Selected = new int[SwordProgress.Difficulties];
        public readonly int[] BestCombo = new int[SwordProgress.Difficulties];
        public int Runs, Wins;

        public int StarsOf(SwordDifficulty d, int stage) => _stars[(int)d, stage];
        public bool Cleared(SwordDifficulty d, int stage) => _stars[(int)d, stage] > 0;
        public bool Unlocked(SwordDifficulty d, int stage) => stage <= 0 || stage < Stages && Cleared(d, stage - 1);
        public bool PathDone(SwordDifficulty d) => Cleared(d, Stages - 1);

        public int Next(SwordDifficulty d)
        {
            for (int i = 0; i < Stages; i++)
                if (!Cleared(d, i)) return i;
            return Stages - 1;
        }

        /// <summary>A stage played: counts it, keeps the best stars and combo, moves the map on to the next stage.</summary>
        public ShowdownReward Record(SwordDifficulty d, int stage, bool won, int stars, int bestCombo)
        {
            var r = new ShowdownReward { Won = won, Stars = won ? Math.Max(1, Math.Min(3, stars)) : 0 };
            Runs++;
            if (bestCombo > BestCombo[(int)d])
            {
                r.NewBestCombo = BestCombo[(int)d] > 0;
                BestCombo[(int)d] = bestCombo;
            }
            if (!won) return r;
            Wins++;
            int before = _stars[(int)d, stage];
            bool pathBefore = PathDone(d);
            r.FirstWin = before == 0;
            r.NewStars = Math.Max(0, r.Stars - before);
            _stars[(int)d, stage] = Math.Max(before, r.Stars);
            r.PathDone = !pathBefore && PathDone(d);
            if (stage + 1 < Stages && Selected[(int)d] == stage) Selected[(int)d] = stage + 1;
            return r;
        }

        const string Version = "d1";

        public string Save()
        {
            var sb = new StringBuilder(Version);
            for (int d = 0; d < SwordProgress.Difficulties; d++)
            {
                sb.Append(';');
                for (int i = 0; i < Stages; i++) sb.Append((char)('0' + _stars[d, i]));
            }
            for (int d = 0; d < SwordProgress.Difficulties; d++) sb.Append(';').Append(Selected[d]);
            for (int d = 0; d < SwordProgress.Difficulties; d++) sb.Append(';').Append(BestCombo[d]);
            sb.Append(';').Append(Runs).Append(';').Append(Wins);
            return sb.ToString();
        }

        public static ShowdownProgress Load(string text)
        {
            var p = new ShowdownProgress();
            if (string.IsNullOrEmpty(text) || !text.StartsWith(Version + ";", StringComparison.Ordinal)) return p;
            try
            {
                var parts = text.Split(';');
                if (parts.Length < SwordProgress.Difficulties + 1) return p;
                for (int d = 0; d < SwordProgress.Difficulties; d++)
                {
                    var stars = parts[d + 1];
                    if (stars.Length != Stages) return new ShowdownProgress();
                    for (int i = 0; i < Stages; i++)
                    {
                        if (stars[i] < '0' || stars[i] > '3') return new ShowdownProgress();
                        p._stars[d, i] = stars[i] - '0';
                    }
                }
                int k = SwordProgress.Difficulties + 1;
                int Int(int fallback) => k < parts.Length && int.TryParse(parts[k++], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
                for (int d = 0; d < SwordProgress.Difficulties; d++) p.Selected[d] = Math.Max(0, Math.Min(Stages - 1, Int(0)));
                for (int d = 0; d < SwordProgress.Difficulties; d++) p.BestCombo[d] = Math.Max(0, Int(0));
                p.Runs = Int(0);
                p.Wins = Int(0);
                for (int d = 0; d < SwordProgress.Difficulties; d++)
                    if (!p.Unlocked((SwordDifficulty)d, p.Selected[d])) p.Selected[d] = p.Next((SwordDifficulty)d);
            }
            catch (Exception)
            {
                return new ShowdownProgress();
            }
            return p;
        }

        /// <summary>Test hook: a stage's stars.</summary>
        public void SetStars(SwordDifficulty d, int stage, int stars) => _stars[(int)d, stage] = Math.Max(0, Math.Min(3, stars));
    }
}
