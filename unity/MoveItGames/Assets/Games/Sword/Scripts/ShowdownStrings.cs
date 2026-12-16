using static MoveIt.Games.CommonStrings;

namespace MoveIt.Games.Sword
{
    /// <summary>Showdown's text and the map's game row (2026-12-08). All of the Albanian needs the user's review.</summary>
    public static class ShowdownStrings
    {
        // the map's first row: the game
        public static string GameRow => T("Loja", "Game");
        public static string GameName(int game) => game switch
        {
            1 => T("PRERJA", "SPEED SLICE"),
            2 => T("PËRBALLJA", "SHOWDOWN"),
            _ => T("DUELI", "DUEL"),
        };
        /// <summary>The line under the logo for a game (null: the duel's own).</summary>
        public static string GameLine(int game) => game switch
        {
            2 => T("Rrëzoji në ujë një nga një, deri te kampioni!", "Knock them into the water one by one, up to the champion!"),
            1 => SliceStrings.Line,
            _ => null,
        };

        public static string Title => T("Përballja!", "Showdown!");
        public static string StageRow => T("Etapa", "Stage");
        public static string StageOf(int n, int total) => T($"Etapa {n} / {total}", $"Stage {n} / {total}");
        /// <summary>The path's scroll: who waits at a stage's end.</summary>
        public static string AtTheEnd(string name) => T($"Në fund: {name}", $"At the end: {name}");
        public static string Locked => T("Kalo etapën e mëparshme", "Clear the stage before");
        /// <summary>The stage's card: what it brings.</summary>
        public static string StageTip(int stage) => stage switch
        {
            0 => T("Godit i pari; mburoja i ndal, pastaj godit!", "Cut first; the shield stops them, then strike!"),
            1 => T("Këmbëgjatët fshijnë poshtë: kërce!", "The long-legged ones sweep low: jump!"),
            2 => T("Shumë mburoja: godit aty ku s'janë!", "Many shields: cut where they aren't!"),
            _ => T("Gjithçka bashkë, dhe Kalorësi i Dragoit!", "All of it together, and the Dragon Knight!"),
        };

        // playing
        public static string Wave(int n) => T($"Vala {n}!", $"Wave {n}!");
        public static string LastWave => T("Vala e fundit!", "The last wave!");
        public static string TheChampion => T("Kampioni!", "The champion!");
        public static string Balloons => T("Godit balonat: zemra!", "Pop the balloons: hearts!");
        public static string HeartBack => T("Zemër!", "A heart!");
        public static string InRow(int n) => T($"{n} RRESHT!", $"{n} IN A ROW!");
        /// <summary>Under the combo's number (the lettering: capitals).</summary>
        public static string ComboLabel => T("RRESHT", "IN A ROW");
        public static string Armoured => T("S'u ndal: mbrohu!", "Not stopped: defend!");
        public static string Bounced => T("U kthye!", "Bounced!");
        public static string BouncedTip => T("Goditja në mburojë të kthehet: godit aty ku s'është!", "A cut into a shield bounces back: cut where it isn't!");
        public static string ChargeTip => T("Vjen duke sulmuar: mbrohu, pastaj godit!", "It comes in swinging: defend, then strike!");
        public static string SweepTip => SwordStrings.JumpTip;
        public static string Remaining(int n) => T($"Mbetën: {n}", $"Left: {n}");

        // the end
        public static string Cleared => T("Etapa u kalua!", "Stage cleared!");
        public static string StarCleared => T("Etapa e kaluar", "Stage cleared");
        public static string StarHearts(int n) => n <= 1 ? T("Humbe 1 zemër a më pak", "Lost 1 heart or less") : T($"Humbe {n} zemra a më pak", $"Lost {n} hearts or less");
        public static string StarCombo(int n) => T($"{n} goditje rresht", $"{n} cuts in a row");
        public static string DownCount(int n, int total) => T($"Në ujë: {n} / {total}", $"Into the water: {n} / {total}");
        public static string BestCombo(int n) => T($"Më shumë rresht: {n}", $"Best combo: {n}");
        public static string NewBestCombo => T("Rekord i ri rresht!", "A new best combo!");
        public static string PathDone => T("Shtegu u pastrua!", "The path is clear!");
        public static string NextStage => T("Dy duart lart: etapa tjetër!", "Both hands up: the next stage!");
        public static string Again => T("Dy duart lart: sërish!", "Both hands up: again!");
    }
}
