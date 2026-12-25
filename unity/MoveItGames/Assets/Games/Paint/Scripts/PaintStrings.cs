using static MoveIt.Games.CommonStrings;

namespace MoveIt.Games.Paint
{
    /// <summary>Pikturo!-only UI text (shared text lives in <see cref="CommonStrings"/>). Albanian to be reviewed by a native speaker.</summary>
    public static class PaintStrings
    {
        static string Side(bool right) => right ? "djathtë" : "majtë";
        static string SideEn(bool right) => right ? "right" : "left";

        public static string RaiseAHand => T("Ngri dorën për të pikturuar", "Raise a hand to paint");
        // two hands: one paints, the other lets it
        public static string RaiseToPaint(bool right) => T($"Ngri dorën e {Side(!right)} për të pikturuar", $"Raise your {SideEn(!right)} hand to paint");
        public static string RaiseBrush(bool right) => T($"Pikturo me dorën e {Side(right)}", $"Paint with your {SideEn(right)} hand");
        public static string HandButton(bool right) => T(right ? "Dora: D" : "Dora: M", right ? "Hand: R" : "Hand: L");
        public static string HandSwapped(bool right) => T($"Tani pikturon dora e {Side(right)}", $"Now your {SideEn(right)} hand paints");

        public static string WayName(PaintWay way) => way switch
        {
            PaintWay.Strokes => T("Penel", "Brush strokes"),
            PaintWay.Easy => T("E lirë", "Free"),
            PaintWay.StrokesTwoHands => T("Penel me dy duar", "Brush, two hands"),
            _ => T("Me dy duar", "Two hands"),
        };
        public static string WayChanged(PaintWay way) => way switch
        {
            PaintWay.Strokes => T("Penel: vijat dalin të pastra", "Brush strokes: the lines come out clean"),
            PaintWay.Easy => T("E lirë: peneli shkon saktë ku shkon dora", "Free: the brush goes exactly where your hand goes"),
            PaintWay.StrokesTwoHands => T("Penel me dy duar: njëra vizaton, tjetra rri lart", "Brush, two hands: one draws while the other is up"),
            _ => T("Me dy duar: njëra pikturon, tjetra rri lart", "Two hands: one paints while the other is up"),
        };

        public static string MouseHelp => UnityEngine.Application.isMobilePlatform ? CommonStrings.NoMotionService : T("Kamera nuk është aktive: pikturo me mausin", "Camera service not running: paint with the mouse");
        public static string WaitingCamera => T("Duke pritur figurën e kamerës…", "Waiting for the camera picture…");
        public static string StepIn => T("Dil para kamerës", "Step in front of the camera");
        public static string NothingToUndo => T("Nuk ka më për të kthyer", "Nothing more to undo");
        public static string Bravo => T("Bravo!", "Well done!");

        public static string Undo => T("Kthe", "Undo");
        public static string Size => T("Madhësia", "Size");
        public static string Symmetry => T("Simetri", "Mirror");
        public static string Page => T("Faqe", "Pages");
        public static string Clear => T("Fshi", "Clear");
        public static string CameraMode => T("Kamera", "Camera");
        public static string PaperMode => T("Letër", "Paper");
        public static string Photo => T("Foto", "Photo");
    }
}
