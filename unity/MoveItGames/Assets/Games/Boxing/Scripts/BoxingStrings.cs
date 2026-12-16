using static MoveIt.Games.CommonStrings;

namespace MoveIt.Games.Boxing
{
    /// <summary>Superboks!-only UI text (shared text lives in <see cref="CommonStrings"/>). All the Albanian needs the
    /// user's review (2026-11-18; the overhaul's new lines 2026-11-19; 2026-12-12 "less is more": the calls, popups, tips
    /// and lines that told the player what to do are gone).</summary>
    public static partial class BoxingStrings
    {
        public static string Title => T("Superboks!", "Superboks!");
        public static string Hero => T("SUPERBOKS", "SUPERBOKS");

        // the waiting screen's menu
        public static string DifficultyRow => T("Vështirësia", "Difficulty");
        public static string FightRow => T("Ndeshja", "Fight");
        public static string OutfitRow => T("Veshja", "Outfit");
        public static string GlovesRow => T("Dorezat", "Gloves");
        public static string Difficulty(BoxingDifficulty d) => d switch
        {
            BoxingDifficulty.Easy => T("LEHTË", "EASY"),
            BoxingDifficulty.Medium => T("MESATARE", "MEDIUM"),
            _ => T("VËSHTIRË", "HARD"),
        };
        public static string FightOf(int n, int total) => T($"Ndeshja {n} / {total}", $"Fight {n} / {total}");
        public static string MenuHint => T("↑ ↓ ← →  ·  OK: boks!", "↑ ↓ ← →  ·  OK: fight!");

        // the four places of the climb
        public static string Stage(int stage) => stage switch
        {
            0 => T("Palestra", "The Gym"),
            1 => T("Çatia", "The Roof"),
            2 => T("Mali", "The Mountain"),
            _ => T("Yjet", "The Stars"),
        };


        // the moves (the map's little figures)
        public static string MovePunch => T("Grushto", "Punch");
        public static string MoveBlock => T("Blloko", "Block");
        public static string MoveDodge => T("Anoju", "Lean");
        public static string MoveDuck => T("Ulu", "Duck");
        public static string MoveSuper => T("Super!", "Super!");
        public static string KeyboardHelp => T("J K grushta · U aperkat · B në bark · ↑ dorezat lart · ← → anoju · ↓ ulu · S super",
                                               "J K punches · U uppercut · B at the body · ↑ gloves up · ← → lean · ↓ duck · S super");

        // the fight
        public static string Round(int n) => T($"RAUNDI {n}", $"ROUND {n}");
        public static string FinalRound => T("RAUNDI I FUNDIT", "FINAL ROUND");
        public static string GetUp => T("NGRIHU!", "GET UP!");
        public static string KO => T("NOKAUT!", "KNOCKOUT!");
        public static string TKO => T("NOKAUT TEKNIK!", "TECHNICAL KNOCKOUT!");
        public static string WonOnPoints => T("Fitore me pikë!", "Won on points!");
        public static string LostOnPoints => T("Humbe me pikë", "Lost on points");


        // the results
        public static string YouWon => T("Fitove!", "You won!");
        public static string YouLost => T("Humbe!", "You lost!");
        public static string TryAgain => T("Ngri duart: provo përsëri", "Raise your hands: try again");
        public static string NextFight => T("Ngri duart: ndeshja tjetër", "Raise your hands: next fight");
        public static string BackToMap => T("← →: harta", "← →: the map");
        public static string NewBelt => T("Rrip i ri!", "New belt!");
        public static string NewGloves => T("Doreza të reja!", "New gloves!");
        public static string NewOutfit => T("Veshje e re!", "New outfit!");
        public static string Champion => T("KAMPION I YJEVE!", "CHAMPION OF THE STARS!");
        public static string StarWin => T("Fitore", "Win");
        public static string StarNoDown => T("Pa rënë", "Never down");
        public static string StarKO => T("Nokaut i shpejtë", "Quick knockout");
        public static string Punches(int landed, int thrown) => T($"Grushta: {landed} nga {thrown}", $"Punches: {landed} of {thrown}");
    }
}
