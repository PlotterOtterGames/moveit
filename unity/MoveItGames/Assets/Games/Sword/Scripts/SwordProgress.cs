using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MoveIt.Games.Sword
{
    /// <summary>What a won (or lost) duel brought, for the results screen.</summary>
    public sealed class DuelReward
    {
        public bool Won, FirstWin;
        public int Stars, NewStars;
        /// <summary>A place's champion beaten for the first time at this difficulty: its banner.</summary>
        public bool Banner;
        /// <summary>The champion's sword, new to the hero (any difficulty): its index (<see cref="SwordProgress.SwordCount"/>).</summary>
        public int NewSword = -1;
        public readonly List<int> NewOutfits = new List<int>();
        /// <summary>The whole climb done at this difficulty for the first time.</summary>
        public bool Champion;
    }

    /// <summary>
    /// The climb's progress, kept on the box (no accounts, nothing sold), like Superboks!'s: per difficulty, the best stars
    /// of every duel (0 = not won yet; each opens when the one before is won); a place's champion beaten = its banner at
    /// that difficulty; the champions' swords to carry (any difficulty); the stars of every difficulty together open the
    /// hero's outfits. Pure logic (tests); <c>SwordGame</c> keeps it in PlayerPrefs with <see cref="Save"/> /
    /// <see cref="Load"/>. Saved as "s1".
    /// </summary>
    public sealed class SwordProgress
    {
        public const int Difficulties = 3;
        /// <summary>Stars (all difficulties together, 108 at most) that open each outfit (the first is the hero's own).</summary>
        public static readonly int[] OutfitStars = { 0, 5, 12, 20, 30, 42, 58, 80 };
        /// <summary>The hero's own sword, then each place champion's.</summary>
        public static int SwordCount => 1 + SwordCampaign.Stages.Length;

        readonly int[,] _stars = new int[Difficulties, SwordCampaign.Fights];
        public int Outfit, Sword, Difficulty;
        /// <summary>The duel chosen on the map, per difficulty.</summary>
        public readonly int[] Selected = new int[Difficulties];
        /// <summary>The place two players duel at (the menu's choice: any place opened at any difficulty).</summary>
        public int VersusStage;
        /// <summary>The menu's players: 0 one, 1 against each other, 2 together.</summary>
        public int Players;
        /// <summary>The map's game: 0 the duel (the climb), 1 Speed Slice, 2 Showdown (2026-12-08, after Wii Sports Resort's
        /// Swordplay; saved at the end of "s1": older saves load as the duel).</summary>
        public int Game;
        public const int Games = 3;
        public int Fights, Wins;

        public int StarsOf(SwordDifficulty d, int fight) => _stars[(int)d, fight];
        public bool Won(SwordDifficulty d, int fight) => _stars[(int)d, fight] > 0;
        public bool Unlocked(SwordDifficulty d, int fight) => fight <= 0 || fight < SwordCampaign.Fights && Won(d, fight - 1);

        /// <summary>The first duel not won yet at <paramref name="d"/> (the last when all are).</summary>
        public int Next(SwordDifficulty d)
        {
            for (int i = 0; i < SwordCampaign.Fights; i++)
                if (!Won(d, i)) return i;
            return SwordCampaign.Fights - 1;
        }

        public bool Banner(SwordDifficulty d, int stage) => Won(d, stage * SwordCampaign.FightsPerStage + SwordCampaign.FightsPerStage - 1);
        public bool ClimbDone(SwordDifficulty d) => Won(d, SwordCampaign.Fights - 1);

        /// <summary>A place two players may duel at: the lake always, the others once reached at any difficulty.</summary>
        public bool StageOpen(int stage)
        {
            if (stage <= 0) return true;
            for (int d = 0; d < Difficulties; d++)
                if (Unlocked((SwordDifficulty)d, stage * SwordCampaign.FightsPerStage)) return true;
            return false;
        }

        public int TotalStars
        {
            get
            {
                int n = 0;
                foreach (int s in _stars) n += s;
                return n;
            }
        }

        public int StarsAt(SwordDifficulty d)
        {
            int n = 0;
            for (int i = 0; i < SwordCampaign.Fights; i++) n += _stars[(int)d, i];
            return n;
        }

        public int OutfitsUnlocked
        {
            get
            {
                int total = TotalStars, n = 0;
                foreach (int s in OutfitStars) if (total >= s) n++;
                return n;
            }
        }

        /// <summary>Sword 0 = the hero's own; sword s = place s-1's champion's, the hero's once beaten at any difficulty.</summary>
        public bool SwordUnlocked(int s)
        {
            if (s <= 0) return true;
            if (s >= SwordCount) return false;
            for (int d = 0; d < Difficulties; d++)
                if (Banner((SwordDifficulty)d, s - 1)) return true;
            return false;
        }

        /// <summary>A duel played: counts it, keeps the best stars, opens what it opens.</summary>
        public DuelReward Record(SwordDifficulty d, int fight, bool won, int stars)
        {
            var r = new DuelReward { Won = won, Stars = won ? Math.Max(1, Math.Min(3, stars)) : 0 };
            Fights++;
            if (!won) return r;
            Wins++;
            int before = _stars[(int)d, fight];
            int outfitsBefore = OutfitsUnlocked;
            bool[] swords = new bool[SwordCount];
            for (int s = 0; s < SwordCount; s++) swords[s] = SwordUnlocked(s);
            bool climbBefore = ClimbDone(d);
            r.FirstWin = before == 0;
            r.NewStars = Math.Max(0, r.Stars - before);
            _stars[(int)d, fight] = Math.Max(before, r.Stars);
            var o = SwordCampaign.Opponent(fight);
            r.Banner = o.Champion && before == 0;
            for (int s = 0; s < SwordCount; s++)
                if (!swords[s] && SwordUnlocked(s)) r.NewSword = s;
            for (int i = outfitsBefore; i < OutfitsUnlocked; i++) r.NewOutfits.Add(i);
            r.Champion = !climbBefore && ClimbDone(d);
            if (fight + 1 < SwordCampaign.Fights && Selected[(int)d] == fight) Selected[(int)d] = fight + 1;
            return r;
        }

        // ------------------------------------------------------------------ saving

        const string Version = "s1";

        public string Save()
        {
            var sb = new StringBuilder(Version);
            for (int d = 0; d < Difficulties; d++)
            {
                sb.Append(';');
                for (int i = 0; i < SwordCampaign.Fights; i++) sb.Append((char)('0' + _stars[d, i]));
            }
            sb.Append(';').Append(Outfit).Append(';').Append(Sword).Append(';').Append(Difficulty);
            for (int d = 0; d < Difficulties; d++) sb.Append(';').Append(Selected[d]);
            sb.Append(';').Append(Fights).Append(';').Append(Wins).Append(';').Append(VersusStage).Append(';').Append(Players);
            sb.Append(';').Append(Game);
            return sb.ToString();
        }

        public static SwordProgress Load(string text)
        {
            var p = new SwordProgress();
            if (string.IsNullOrEmpty(text) || !text.StartsWith(Version + ";", StringComparison.Ordinal)) return p;
            try
            {
                var parts = text.Split(';');
                if (parts.Length < Difficulties + 1) return p;
                for (int d = 0; d < Difficulties; d++)
                {
                    // a duel's stars are a digit 0..3 each: anything else is no save of ours
                    var stars = parts[d + 1];
                    if (stars.Length != SwordCampaign.Fights) return new SwordProgress();
                    for (int i = 0; i < SwordCampaign.Fights; i++)
                    {
                        if (stars[i] < '0' || stars[i] > '3') return new SwordProgress();
                        p._stars[d, i] = stars[i] - '0';
                    }
                }
                int k = Difficulties + 1;
                int Int(int fallback) => k < parts.Length && int.TryParse(parts[k++], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
                p.Outfit = Int(0);
                p.Sword = Int(0);
                p.Difficulty = Math.Max(0, Math.Min(Difficulties - 1, Int(0)));
                for (int d = 0; d < Difficulties; d++) p.Selected[d] = Math.Max(0, Math.Min(SwordCampaign.Fights - 1, Int(0)));
                p.Fights = Int(0);
                p.Wins = Int(0);
                p.VersusStage = Math.Max(0, Math.Min(SwordCampaign.Stages.Length - 1, Int(0)));
                p.Players = Math.Max(0, Math.Min(2, Int(0)));
                p.Game = Math.Max(0, Math.Min(Games - 1, Int(0)));
                if (p.Outfit >= p.OutfitsUnlocked) p.Outfit = 0;
                if (!p.SwordUnlocked(p.Sword)) p.Sword = 0;
                if (!p.StageOpen(p.VersusStage)) p.VersusStage = 0;
                for (int d = 0; d < Difficulties; d++)
                    if (!p.Unlocked((SwordDifficulty)d, p.Selected[d])) p.Selected[d] = p.Next((SwordDifficulty)d);
            }
            catch (Exception)
            {
                return new SwordProgress();
            }
            return p;
        }

        /// <summary>Test hook: sets a duel's stars.</summary>
        public void SetStars(SwordDifficulty d, int fight, int stars) => _stars[(int)d, fight] = Math.Max(0, Math.Min(3, stars));
    }
}
