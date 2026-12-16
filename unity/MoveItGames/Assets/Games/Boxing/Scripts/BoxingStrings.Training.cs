using static MoveIt.Games.CommonStrings;

namespace MoveIt.Games.Boxing
{
    /// <summary>The trainings' words (2026-12-07). The Albanian needs the user's review.</summary>
    public static partial class BoxingStrings
    {
        // the map
        public static string ModeRow => T("Loja", "Play");
        public static string ModeClimb => T("Ngjitja", "The climb");
        public static string Training => T("Stërvitja", "Training");
        public static string TrainingLine => T("Me trajnerin", "With the coach");
        public static string DrillName(DrillKind k) => k switch
        {
            DrillKind.Dodge => T("Shmangu!", "Dodge!"),
            DrillKind.Mitts => T("Dorashkat", "The mitts"),
            _ => T("Thesi", "The sandbag"),
        };
        /// <summary>What the drill is (the map's card).</summary>
        public static string DrillLine(DrillKind k) => k switch
        {
            DrillKind.Dodge => T("Shmangu topave. Tre goditje: mbaron.", "Dodge the balls. Three hits: it's over."),
            DrillKind.Mitts => T("Godit dorashkën e hapur.", "Punch the open mitt."),
            _ => T("Godit thesin: 30 sekonda.", "Punch the bag: 30 seconds."),
        };
        public static string MoveHook => T("Anash", "Hook");
        public static string MoveUpper => T("Nga poshtë", "Uppercut");
        public static string DrillReady => T("Gati?", "Ready?");
        public static string DrillGo => T("FILLO!", "GO!");
        public static string DrillTime => T("KOHA!", "TIME!");
        public static string DrillOverHits => T("MJAFT!", "THAT'S IT!");
        public static string DrillLevel(int n) => T($"NIVELI {n}!", $"LEVEL {n}!");
        public static string DrillPerfect => T("Bukur!", "Perfect!");
        public static string DrillGood => T("Mirë!", "Good!");
        public static string DrillNo => T("JO!", "NO!");

        // the HUD
        public static string Score => T("PIKË", "SCORE");
        public static string Best(int n) => T($"Më e mira: {n}", $"Best: {n}");
        public static string Level => T("NIVELI", "LEVEL");
        public static string Streak => T("RRESHT", "STREAK");
        public static string Combo => T("SERI", "COMBO");
        public static string Punches(int n) => T($"{n} grushta", $"{n} punches");
        public static string KeyboardHelpTraining => T("← → anoju · ↓ ulu · J K drejt · U I anash · N M nga poshtë",
                                                       "← → lean · ↓ duck · J K straight · U I hook · N M uppercut");

        // the results
        public static string Medal(int m) => m switch
        {
            1 => T("Medalje bronzi", "Bronze medal"),
            2 => T("Medalje argjendi", "Silver medal"),
            3 => T("Medalje ari", "Gold medal"),
            4 => T("Medalje platini!", "Platinum medal!"),
            _ => T("Pa medalje", "No medal"),
        };
        public static string ForNext(int medal, int score) => medal switch
        {
            0 => T($"Për bronz: {score}", $"Bronze at {score}"),
            1 => T($"Për argjend: {score}", $"Silver at {score}"),
            2 => T($"Për ar: {score}", $"Gold at {score}"),
            _ => T($"Për platin: {score}", $"Platinum at {score}"),
        };
        public static string NewBest => T("REKORD I RI!", "NEW BEST!");
        public static string DodgeStats(int dodged, int hit, int level) =>
            T($"Shmangur {dodged} · Goditur {hit} · Niveli {level}", $"Dodged {dodged} · Hit {hit} · Level {level}");
        public static string MittsStats(int perfect, int good, int no) =>
            T($"Bukur {perfect} · Mirë {good} · Jo {no}", $"Perfect {perfect} · Good {good} · No {no}");
        public static string BagStats(int punches, int hardest, int combo) =>
            T($"Grushta {punches} · Më i forti {hardest} · Seria {combo}", $"Punches {punches} · Hardest {hardest} · Combo {combo}");
        public static string DrillAgain => T("Ngri duart: përsëri", "Raise your hands: again");
    }
}
