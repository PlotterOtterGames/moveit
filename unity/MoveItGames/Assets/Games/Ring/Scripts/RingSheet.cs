// Written by tools/ring/hud.py: don't edit.
using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>A picture on Boks!'s sheet (ring_ui.png): its place there and its size on a 1080 screen.</summary>
    public readonly struct RingPicture
    {
        public readonly Rect Uv;
        public readonly float W, H;
        public RingPicture(int x, int y, int w, int h)
        {
            Uv = new Rect(x / 2048f, 1f - (y + h) / 2048f, w / 2048f, h / 2048f);
            W = w;
            H = h;
        }
    }

    public static class RingSheet
    {
        public static readonly RingPicture Arrow = new RingPicture(1917, 1788, 44, 60);
        public static readonly RingPicture BackEn = new RingPicture(0, 1912, 547, 59);
        public static readonly RingPicture BackSq = new RingPicture(553, 1912, 437, 59);
        public static readonly RingPicture Board = new RingPicture(1496, 766, 282, 186);
        public static readonly RingPicture Bolt = new RingPicture(0, 0, 300, 760);
        public static readonly RingPicture Card = new RingPicture(1102, 1788, 96, 96);
        public static readonly RingPicture DrawEn = new RingPicture(660, 1788, 436, 118);
        public static readonly RingPicture DrawSq = new RingPicture(0, 1788, 654, 118);
        public static readonly RingPicture FaceArta = new RingPicture(1888, 1349, 150, 150);
        public static readonly RingPicture FaceDritan = new RingPicture(0, 1505, 150, 150);
        public static readonly RingPicture FaceGenti = new RingPicture(312, 1505, 150, 150);
        public static readonly RingPicture FaceKampioni = new RingPicture(624, 1505, 150, 150);
        public static readonly RingPicture FaceLori = new RingPicture(468, 1505, 150, 150);
        public static readonly RingPicture FaceMbreti = new RingPicture(780, 1505, 150, 150);
        public static readonly RingPicture FaceMira = new RingPicture(156, 1505, 150, 150);
        public static readonly RingPicture FaceYou = new RingPicture(1732, 1349, 150, 150);
        public static readonly RingPicture Fire1 = new RingPicture(935, 766, 181, 202);
        public static readonly RingPicture Fire10 = new RingPicture(1363, 0, 342, 208);
        public static readonly RingPicture Fire2 = new RingPicture(0, 766, 181, 205);
        public static readonly RingPicture Fire3 = new RingPicture(187, 766, 181, 205);
        public static readonly RingPicture Fire4 = new RingPicture(1122, 766, 181, 202);
        public static readonly RingPicture Fire5 = new RingPicture(374, 766, 181, 205);
        public static readonly RingPicture Fire6 = new RingPicture(561, 766, 181, 204);
        public static readonly RingPicture Fire7 = new RingPicture(1309, 766, 181, 202);
        public static readonly RingPicture Fire8 = new RingPicture(1711, 0, 181, 208);
        public static readonly RingPicture Fire9 = new RingPicture(748, 766, 181, 204);
        public static readonly RingPicture FireDownEn = new RingPicture(1272, 977, 680, 179);
        public static readonly RingPicture FireDownSq = new RingPicture(0, 977, 808, 181);
        public static readonly RingPicture FireFightEn = new RingPicture(732, 0, 625, 223);
        public static readonly RingPicture FireFightSq = new RingPicture(0, 1164, 594, 179);
        public static readonly RingPicture FireKo = new RingPicture(814, 977, 452, 181);
        public static readonly RingPicture Glow = new RingPicture(1259, 1164, 160, 160);
        public static readonly RingPicture Lamp0 = new RingPicture(1342, 1788, 49, 72);
        public static readonly RingPicture Lamp1 = new RingPicture(1397, 1788, 49, 72);
        public static readonly RingPicture Lamp2 = new RingPicture(1452, 1788, 49, 72);
        public static readonly RingPicture Lamp3 = new RingPicture(1507, 1788, 49, 72);
        public static readonly RingPicture Lamp4 = new RingPicture(1562, 1788, 49, 72);
        public static readonly RingPicture Lamp5 = new RingPicture(1617, 1788, 49, 72);
        public static readonly RingPicture Lamp6 = new RingPicture(1672, 1788, 49, 72);
        public static readonly RingPicture Lamp7 = new RingPicture(1727, 1788, 49, 72);
        public static readonly RingPicture Lamp8 = new RingPicture(1782, 1788, 49, 72);
        public static readonly RingPicture Lamp9 = new RingPicture(1837, 1788, 49, 72);
        public static readonly RingPicture LampColon = new RingPicture(1892, 1788, 19, 72);
        public static readonly RingPicture LostEn = new RingPicture(936, 1505, 680, 121);
        public static readonly RingPicture LostSq = new RingPicture(1230, 1661, 494, 120);
        public static readonly RingPicture NameArta = new RingPicture(1239, 1977, 83, 51);
        public static readonly RingPicture NameDritan = new RingPicture(924, 1977, 113, 51);
        public static readonly RingPicture NameGenti = new RingPicture(1043, 1977, 100, 51);
        public static readonly RingPicture NameKampioni = new RingPicture(622, 1977, 170, 51);
        public static readonly RingPicture NameLori = new RingPicture(1328, 1977, 73, 51);
        public static readonly RingPicture NameMbreti = new RingPicture(798, 1977, 120, 51);
        public static readonly RingPicture NameMira = new RingPicture(1149, 1977, 84, 51);
        public static readonly RingPicture NameYouEn = new RingPicture(1407, 1977, 72, 51);
        public static readonly RingPicture NameYouSq = new RingPicture(1485, 1977, 40, 51);
        public static readonly RingPicture Person = new RingPicture(306, 0, 420, 250);
        public static readonly RingPicture PieBack = new RingPicture(600, 1164, 168, 168);
        public static readonly RingPicture PieLines = new RingPicture(774, 1164, 168, 168);
        public static readonly RingPicture PieSlice = new RingPicture(1306, 1788, 30, 80);
        public static readonly RingPicture PlateThem = new RingPicture(866, 1349, 860, 150);
        public static readonly RingPicture PlateYou = new RingPicture(0, 1349, 860, 150);
        public static readonly RingPicture Punch = new RingPicture(1204, 1788, 96, 96);
        public static readonly RingPicture Round1 = new RingPicture(1531, 1977, 46, 46);
        public static readonly RingPicture Round1Lit = new RingPicture(1583, 1977, 46, 46);
        public static readonly RingPicture Round2 = new RingPicture(1635, 1977, 46, 46);
        public static readonly RingPicture Round2Lit = new RingPicture(1687, 1977, 46, 46);
        public static readonly RingPicture Round3 = new RingPicture(1739, 1977, 46, 46);
        public static readonly RingPicture Round3Lit = new RingPicture(1791, 1977, 46, 46);
        public static readonly RingPicture StripThem = new RingPicture(0, 1977, 616, 54);
        public static readonly RingPicture StripYou = new RingPicture(996, 1912, 616, 54);
        public static readonly RingPicture Versus = new RingPicture(948, 1164, 305, 167);
        public static readonly RingPicture White = new RingPicture(1843, 1977, 24, 24);
        public static readonly RingPicture WonEn = new RingPicture(0, 1661, 665, 121);
        public static readonly RingPicture WonSq = new RingPicture(671, 1661, 553, 121);

        public static readonly RingPicture[] Lamps = { Lamp0, Lamp1, Lamp2, Lamp3, Lamp4, Lamp5, Lamp6, Lamp7, Lamp8, Lamp9 };
        public static readonly RingPicture[] Counts = { Fire1, Fire2, Fire3, Fire4, Fire5, Fire6, Fire7, Fire8, Fire9, Fire10 };
        public static readonly RingPicture[] Rounds = { Round1, Round2, Round3 }, RoundsLit = { Round1Lit, Round2Lit, Round3Lit };
        /// <summary>The opponents as RingRoster has them.</summary>
        public static readonly RingPicture[] Faces = { FaceArta, FaceDritan, FaceMira, FaceGenti, FaceLori, FaceKampioni, FaceMbreti }, Names = { NameArta, NameDritan, NameMira, NameGenti, NameLori, NameKampioni, NameMbreti };
    }
}
