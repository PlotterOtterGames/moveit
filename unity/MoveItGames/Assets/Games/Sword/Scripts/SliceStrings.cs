using static MoveIt.Games.CommonStrings;

namespace MoveIt.Games.Sword
{
    /// <summary>Speed Slice's text (2026-12-08). All of the Albanian needs the user's review.</summary>
    public static class SliceStrings
    {
        public static string Title => T("PRERJA!", "SPEED SLICE!");
        public static string Line => T("Shiko shigjetën dhe prije i pari në atë drejtim!", "Watch the arrow and be the first to cut that way!");
        public static string RivalRow => T("Kundërshtari", "Rival");
        public static string RivalOf(string name, int n, int total) => T($"{name} ({n} / {total})", $"{name} ({n} / {total})");
        public static string Locked => T("Mund kundërshtarin e mëparshëm", "Beat the rival before");
        public static string Ladder => T("Shkallët e prerjes", "The slicing ladder");
        public static string FirstTo(int n) => T($"I pari në {n} pikë fiton", $"First to {n} points wins");
        public static string Fastest(float s) => T($"Më e shpejta: {s:0.00} s", $"Quickest: {s:0.00} s");
        public static string HowTo => T("Kur del shigjeta, prit në atë drejtim!", "When the arrow shows, cut that way!");
        public static string MoveAcross => T("Prit anash", "Cut across");
        public static string MoveDown => T("Prit poshtë", "Cut down");
        public static string KeyboardHelp => T("Kamera nuk është aktive: luaj me tastierë (← → ↓ prit · Z X tërthorazi poshtë)",
                                               "No camera: play with the keyboard (← → ↓ cut · Z X diagonally down)");
        public static string Tip(SwordDifficulty d) => d switch
        {
            SwordDifficulty.Easy => T("Majtas, djathtas ose poshtë: vetëm drejtimi ka rëndësi.", "Left, right or down: only the way matters."),
            SwordDifficulty.Medium => T("Edhe tërthorazi poshtë! Mos prit para shigjetës.", "Diagonally down too! Don't cut before the arrow."),
            _ => T("Kundërshtarë të shpejtë: shiko, pastaj prit menjëherë!", "Quick rivals: look, then cut at once!"),
        };

        // playing
        public static string Ready => T("Gati?", "Ready?");
        public static string Cut => T("PRIT!", "CUT!");
        public static string Point => T("Pikë!", "Point!");
        public static string TheirPoint => T("Pikë për ta", "Their point");
        public static string Wrong => T("Drejtim i gabuar!", "Wrong way!");
        public static string Early => T("Prit shigjetën!", "Wait for the arrow!");
        public static string Caution => T("Prit...", "Wait...");
        public static string Missed => T("Askush s'e preu", "Nobody cut it");
        public static string MatchPoint => T("PIKA E FUNDIT!", "MATCH POINT!");
        public static string TheyCutWrong => T("Gabuan!", "They missed!");
        public static string Reaction(float s) => T($"{s:0.00} s", $"{s:0.00} s");

        // the end
        public static string YouWon => T("FITORE!", "YOU WIN!");
        public static string YouLost => T("HUMBE!", "YOU LOST!");
        public static string PlayerWon(int n) => T($"FITON LOJTARI {n}!", $"PLAYER {n} WINS!");
        public static string NewRival(string name) => T($"Kundërshtar i ri: {name}", $"New rival: {name}");
        public static string LadderDone => T("I munde të gjithë!", "You beat them all!");
        public static string NewRecord => T("Rekord i ri shpejtësie!", "New speed record!");
        public static string Score(int a, int b) => $"{a} : {b}";
        public static string Cuts(int right, int wrong) => T($"Prerje: {right}   Gabime: {wrong}", $"Cuts: {right}   Mistakes: {wrong}");
        public static string Average(float s) => T($"Mesatarja: {s:0.00} s", $"Average: {s:0.00} s");
        public static string AgainOrMap => T("Duart lart: përsëri  ·  Shigjeta: harta", "Hands up: again  ·  Arrow: the map");
    }
}
