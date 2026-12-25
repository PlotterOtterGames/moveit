using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>Who somebody is: their model in art/blade/people.blend (by its name there: shape, colours, face), their sword's colour.</summary>
    public sealed class FolkLook
    {
        public string Name;
        public Color Team;
        public string Sword = "Sword";
        public string Key => $"{Name}/{Sword}/{ColorUtility.ToHtmlStringRGB(Team)}";
    }

    /// <summary>Who there is in Dueli!, the things' insides, the day's colours: one place for every colour the code gives.</summary>
    public static class BladeLooks
    {
        public static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;

        public static readonly Color Blue = Hex("#2F6FE4"), Red = Hex("#E8413C");

        static FolkLook Of(string name, Color team, string sword = "Sword") => new FolkLook { Name = name, Team = team, Sword = sword };
        public static readonly FolkLook You = Of("You", Blue), You2 = Of("You2", Red), Judge = Of("Judge", Blue, null);

        /// <summary>The ladder's (BladeRoster.Opponents, in its order).</summary>
        public static readonly FolkLook[] Ladder = { Of("Ari", Red), Of("Bora", Red), Of("Niko", Red), Of("Lea", Red), Of("Tomi", Red), Of("Dea", Red), Of("Maks", Red) };

        // ---- what gets cut (art/blade/things.py): its piece, its inside, a rind of this share of the way in, the drops that fly

        public readonly struct Thing
        {
            public readonly string Piece;
            public readonly Color Inside, Rind, Drops;
            public readonly float RindShare;
            public readonly bool Seeds;
            public Thing(string piece, string inside, string rind, float rindShare, string drops, bool seeds = false)
            {
                Piece = piece; Inside = Hex(inside); Rind = Hex(rind); RindShare = rindShare; Drops = Hex(drops); Seeds = seeds;
            }
        }

        public static readonly Thing[] Things =
        {
            new Thing("Cut_Melon", "#F2404A", "#DDF2B0", 0.10f, "#FF6A6A", seeds: true), new Thing("Cut_Log", "#F0CC94", "#8E5C32", 0.07f, "#D9A868"), new Thing("Cut_Candle", "#FFF4DA", "#F6E2B8", 0.12f, "#FFFFFF"),
            new Thing("Cut_Cheese", "#FFE27A", "#E8A62A", 0.06f, "#FFE27A"), new Thing("Cut_Pencil", "#F0CC94", "#FFC21E", 0.14f, "#F0CC94"), new Thing("Cut_Pumpkin", "#FFC052", "#E87818", 0.12f, "#FFA53A"),
            new Thing("Cut_Bread", "#FFF0CC", "#C9803A", 0.08f, "#F2CE8C"), new Thing("Cut_Corn", "#FFF2B4", "#F6BC22", 0.18f, "#FFD23C"), new Thing("Cut_Cake", "#F6D9A6", "#F7B6CC", 0.08f, "#F7B6CC"),
            new Thing("Cut_Pepper", "#FFD9C0", "#E2281F", 0.16f, "#FF5A4A"),
        };

        // ---- the day

        public readonly struct Day
        {
            public readonly Color Tint, SkyLow, SkyHigh, CloudDark, CloudLight, Haze;
            public Day(string tint, string low, string high, string dark, string light, string haze)
            {
                Tint = Hex(tint); SkyLow = Hex(low); SkyHigh = Hex(high); CloudDark = Hex(dark); CloudLight = Hex(light); Haze = Hex(haze);
            }
        }
        /// <summary>The three rounds: a clear morning, the afternoon, the sun going down. (The field is painted for the first; the tint takes it on.)</summary>
        public static readonly Day[] Days =
        {
            new Day("#FFFFFF", "#FFE0CC", "#5FAAE8", "#F3D3D0", "#FFFDF6", "#F6DCCB"),
            new Day("#FFECC9", "#FFE2B0", "#6FAFDC", "#EFC2A6", "#FFF6DC", "#F6D8AE"),
            new Day("#F8BCA6", "#FFA06C", "#6A68B6", "#AE6590", "#FFC494", "#EFA284"),
        };
        public static readonly Color Petal = Hex("#FFC3D6"), PetalDeep = Hex("#F48DB2"), PetalPale = Hex("#FFEAF0");
    }
}
