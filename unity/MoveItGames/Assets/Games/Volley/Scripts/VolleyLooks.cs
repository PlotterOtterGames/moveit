using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>Who somebody is: their model in art/volley/players.blend (by its name there: shape, hair, face, number) and the colour they wear.</summary>
    public readonly struct PlayerLook
    {
        public readonly string Name;
        public readonly Color Team;
        public PlayerLook(string name, Color team) { Name = name; Team = team; }
        public string Key => $"{Name}/{ColorUtility.ToHtmlStringRGB(Team)}";
    }

    /// <summary>Who plays Volejboll! in which colour. Your side is red (a second player yellow), the other side blue: whoever they are, one sees at once whose
    /// the ball is.</summary>
    public static class VolleyLooks
    {
        static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;
        public static readonly Color Red = Hex("#F2564A"), Yellow = Hex("#FFC02E"), Blue = Hex("#2F7FE8"), White = Color.white;

        public static readonly PlayerLook You = new PlayerLook("You", Red), Mate = new PlayerLook("Mate", Red), Umpire = new PlayerLook("Umpire", White);
        /// <summary>Player 2 and theirs: yellow against player 1, and beside them.</summary>
        public static readonly PlayerLook You2 = new PlayerLook("You2", Yellow), Mate2 = new PlayerLook("Mate2", Yellow);

        /// <summary>The two of the computer's pair <paramref name="opponent"/> (<see cref="VolleyLevel.Names"/> in pairs: their models have their names).</summary>
        public static (PlayerLook a, PlayerLook b) Pair(int opponent)
        {
            int o = ((opponent % VolleyLevel.Pairs) + VolleyLevel.Pairs) % VolleyLevel.Pairs;
            return (new PlayerLook(VolleyLevel.Names[2 * o], Blue), new PlayerLook(VolleyLevel.Names[2 * o + 1], Blue));
        }

        /// <summary>The four of a match: the rules' toys 0, 1 (this side), 2, 3 (the other).</summary>
        public static PlayerLook[] Of(VolleyMode mode, int opponent)
        {
            var (a, b) = Pair(opponent);
            return mode switch
            {
                VolleyMode.Versus => new[] { You, Mate, You2, Mate2 },
                VolleyMode.Together => new[] { You, You2, a, b },
                _ => new[] { You, Mate, a, b },
            };
        }

        /// <summary>A team's colour on the screen.</summary>
        public static Color TeamColour(VolleyMode mode, int team) => team == 0 ? Red : mode == VolleyMode.Versus ? Yellow : Blue;
    }
}
