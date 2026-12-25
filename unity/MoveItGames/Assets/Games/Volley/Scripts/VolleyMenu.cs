using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>
    /// The choices on the title: who plays (one, two against each other, two together), what (a match or a tournament), how hard. The remote's ↑ ↓ pick a row, ← → change it;
    /// everything is remembered. Two against each other always play one match, and two need the camera. Drawn by <see cref="VolleyHud"/>.
    /// </summary>
    public sealed class VolleyMenu
    {
        public enum Row { Players, Game, Difficulty }
        public const int Rows = 3;

        public VolleyMode Mode = VolleyMode.Solo;
        public VolleyFormat Format = VolleyFormat.Match;
        public VolleyDifficulty Difficulty = VolleyDifficulty.Easy;
        public Row Selected;

        static readonly VolleyMode[] PlayerChoices = { VolleyMode.Solo, VolleyMode.Versus, VolleyMode.Together };
        const string ModeKey = "volley.mode", FormatKey = "volley.format", DifficultyKey = "volley.difficulty";

        public void Load()
        {
            Mode = (VolleyMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, (int)VolleyMode.Solo), 0, 2);
            Format = (VolleyFormat)Mathf.Clamp(PlayerPrefs.GetInt(FormatKey, (int)VolleyFormat.Match), 0, 1);
            Difficulty = (VolleyDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, (int)VolleyDifficulty.Easy), 0, 2);
        }

        public void Save()
        {
            PlayerPrefs.SetInt(ModeKey, (int)Mode);
            PlayerPrefs.SetInt(FormatKey, (int)Format);
            PlayerPrefs.SetInt(DifficultyKey, (int)Difficulty);
            PlayerPrefs.Save();
        }

        public VolleyFormat FormatFor(VolleyMode mode) => mode == VolleyMode.Versus ? VolleyFormat.Match : Format;

        /// <summary>The remote's arrows. True when a choice changed (it's saved); <paramref name="moved"/> when only the row did.</summary>
        public bool Handle(bool up, bool down, bool left, bool right, bool camera, out bool moved)
        {
            moved = false;
            if (up || down)
            {
                Selected = (Row)(((int)Selected + (down ? 1 : -1) + Rows) % Rows);
                moved = true;
                return false;
            }
            int step = right ? 1 : left ? -1 : 0;
            if (step == 0) return false;
            switch (Selected)
            {
                case Row.Players:
                    if (!camera) return false;
                    int i = System.Array.IndexOf(PlayerChoices, Mode);
                    Mode = PlayerChoices[(i + step + PlayerChoices.Length) % PlayerChoices.Length];
                    break;
                case Row.Game:
                    if (Mode == VolleyMode.Versus) return false;
                    Format = Format == VolleyFormat.Match ? VolleyFormat.Tournament : VolleyFormat.Match;
                    break;
                default:
                {
                    var before = Difficulty;
                    Difficulty = (VolleyDifficulty)Mathf.Clamp((int)Difficulty + step, 0, 2);
                    if (Difficulty == before) return false;
                    break;
                }
            }
            Save();
            return true;
        }
    }
}
