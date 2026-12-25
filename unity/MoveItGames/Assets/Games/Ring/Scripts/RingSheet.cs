// Written by tools/boks/hud.py: don't edit.
using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>A picture on Boks!'s sheet (boks_ui.png): its place there and its size on a 1080 screen.</summary>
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

    /// <summary>A word in both languages.</summary>
    public readonly struct RingWord
    {
        readonly RingPicture _sq, _en;
        public RingWord(RingPicture sq, RingPicture en) { _sq = sq; _en = en; }
        public RingPicture Now => CommonStrings.Albanian ? _sq : _en;
    }

    public static class RingSheet
    {
        public static readonly RingWord WordFight = new RingWord(new RingPicture(1520, 1036, 431, 146), new RingPicture(0, 544, 456, 177));
        public static readonly RingWord WordDown = new RingWord(new RingPicture(926, 884, 587, 148), new RingPicture(1520, 884, 491, 146));
        public static readonly RingWord WordKo = new RingWord(new RingPicture(0, 316, 566, 222), new RingPicture(0, 316, 566, 222));
        public static readonly RingWord WordWon = new RingWord(new RingPicture(1310, 1330, 491, 136), new RingPicture(696, 1330, 608, 136));
        public static readonly RingWord WordLost = new RingWord(new RingPicture(1142, 1472, 482, 130), new RingPicture(558, 1472, 577, 130));
        public static readonly RingWord WordDraw = new RingWord(new RingPicture(0, 1338, 552, 131), new RingPicture(1630, 1472, 365, 130));
        public static readonly RingWord WordWinsRed = new RingWord(new RingPicture(0, 884, 920, 163), new RingPicture(0, 1196, 689, 136));
        public static readonly RingWord WordWinsBlue = new RingWord(new RingPicture(0, 1054, 944, 136), new RingPicture(950, 1188, 735, 136));
        public static readonly RingWord WordChampion = new RingWord(new RingPicture(1234, 714, 675, 163), new RingPicture(462, 714, 766, 164));
        public static readonly RingWord WordLastRound = new RingWord(new RingPicture(934, 1742, 700, 95), new RingPicture(934, 1844, 516, 94));
        public static readonly RingPicture Badge = new RingPicture(1808, 1188, 132, 132);
        public static readonly RingPicture Belt1 = new RingPicture(0, 1610, 250, 120);
        public static readonly RingPicture Belt2 = new RingPicture(256, 1610, 250, 120);
        public static readonly RingPicture Belt3 = new RingPicture(0, 1736, 250, 120);
        public static readonly RingPicture BigStar = new RingPicture(382, 1736, 118, 118);
        public static readonly RingPicture BigStarOff = new RingPicture(506, 1742, 118, 118);
        public static readonly RingPicture Chevron = new RingPicture(1898, 1742, 40, 64);
        public static readonly RingPicture Clock = new RingPicture(630, 1742, 184, 116);
        public static readonly RingPicture Colon = new RingPicture(898, 1856, 17, 37);
        public static readonly RingPicture Count1 = new RingPicture(572, 516, 136, 190);
        public static readonly RingPicture Count10 = new RingPicture(782, 294, 277, 194);
        public static readonly RingPicture Count2 = new RingPicture(1478, 502, 147, 192);
        public static readonly RingPicture Count3 = new RingPicture(1066, 492, 151, 192);
        public static readonly RingPicture Count4 = new RingPicture(1224, 518, 159, 189);
        public static readonly RingPicture Count5 = new RingPicture(892, 494, 150, 192);
        public static readonly RingPicture Count6 = new RingPicture(1632, 502, 151, 191);
        public static readonly RingPicture Count7 = new RingPicture(1790, 502, 143, 190);
        public static readonly RingPicture Count8 = new RingPicture(572, 316, 155, 194);
        public static readonly RingPicture Count9 = new RingPicture(734, 494, 151, 192);
        public static readonly RingPicture Digit0 = new RingPicture(1850, 1904, 42, 52);
        public static readonly RingPicture Digit1 = new RingPicture(0, 1924, 36, 50);
        public static readonly RingPicture Digit2 = new RingPicture(1564, 1906, 40, 51);
        public static readonly RingPicture Digit3 = new RingPicture(134, 1922, 41, 51);
        public static readonly RingPicture Digit4 = new RingPicture(376, 1922, 44, 50);
        public static readonly RingPicture Digit5 = new RingPicture(182, 1922, 40, 51);
        public static readonly RingPicture Digit6 = new RingPicture(228, 1922, 40, 51);
        public static readonly RingPicture Digit7 = new RingPicture(426, 1922, 38, 50);
        public static readonly RingPicture Digit8 = new RingPicture(1516, 1906, 42, 52);
        public static readonly RingPicture Digit9 = new RingPicture(274, 1922, 40, 51);
        public static readonly RingPicture FaceArta = new RingPicture(402, 1476, 128, 128);
        public static readonly RingPicture FaceBeni = new RingPicture(536, 1608, 128, 128);
        public static readonly RingPicture FaceDritan = new RingPicture(804, 1608, 128, 128);
        public static readonly RingPicture FaceElira = new RingPicture(1474, 1608, 128, 128);
        public static readonly RingPicture FaceGenti = new RingPicture(1072, 1608, 128, 128);
        public static readonly RingPicture FaceGoni = new RingPicture(1340, 1608, 128, 128);
        public static readonly RingPicture FaceKampioni = new RingPicture(1742, 1608, 128, 128);
        public static readonly RingPicture FaceLori = new RingPicture(1206, 1608, 128, 128);
        public static readonly RingPicture FaceMbreti = new RingPicture(1876, 1608, 128, 128);
        public static readonly RingPicture FaceMira = new RingPicture(670, 1608, 128, 128);
        public static readonly RingPicture FaceSara = new RingPicture(938, 1608, 128, 128);
        public static readonly RingPicture FaceToni = new RingPicture(1608, 1608, 128, 128);
        public static readonly RingPicture FaceYou = new RingPicture(134, 1476, 128, 128);
        public static readonly RingPicture FaceYou2 = new RingPicture(268, 1476, 128, 128);
        public static readonly RingPicture Lock = new RingPicture(1456, 1906, 54, 54);
        public static readonly RingPicture MoveBody = new RingPicture(1682, 252, 161, 244);
        public static readonly RingPicture MoveDuck = new RingPicture(1144, 282, 154, 204);
        public static readonly RingPicture MoveGuard = new RingPicture(1850, 252, 146, 244);
        public static readonly RingPicture MoveHook = new RingPicture(782, 0, 195, 288);
        public static readonly RingPicture MoveJab = new RingPicture(984, 0, 154, 284);
        public static readonly RingPicture MoveLean = new RingPicture(1326, 268, 146, 244);
        public static readonly RingPicture MoveReady = new RingPicture(1144, 0, 176, 276);
        public static readonly RingPicture MoveStand = new RingPicture(1496, 252, 180, 244);
        public static readonly RingPicture MoveUpper = new RingPicture(1326, 0, 164, 262);
        public static readonly RingPicture NameArta = new RingPicture(630, 1864, 127, 54);
        public static readonly RingPicture NameBeni = new RingPicture(1898, 1874, 121, 54);
        public static readonly RingPicture NameDritan = new RingPicture(320, 1862, 169, 54);
        public static readonly RingPicture NameElira = new RingPicture(764, 1864, 127, 54);
        public static readonly RingPicture NameGenti = new RingPicture(1456, 1844, 148, 55);
        public static readonly RingPicture NameGoni = new RingPicture(0, 1862, 128, 55);
        public static readonly RingPicture NameKampioni = new RingPicture(1640, 1834, 251, 64);
        public static readonly RingPicture NameLori = new RingPicture(1734, 1904, 109, 54);
        public static readonly RingPicture NameMbreti = new RingPicture(134, 1862, 179, 54);
        public static readonly RingPicture NameMira = new RingPicture(496, 1866, 125, 54);
        public static readonly RingPicture NameSara = new RingPicture(1898, 1812, 128, 55);
        public static readonly RingPicture NameToni = new RingPicture(1610, 1904, 117, 54);
        public static readonly RingPicture Ok = new RingPicture(820, 1742, 108, 108);
        public static readonly RingPicture One = new RingPicture(1788, 1742, 84, 86);
        public static readonly RingPicture Panel = new RingPicture(256, 1736, 120, 120);
        public static readonly RingPicture Pill = new RingPicture(628, 1924, 96, 44);
        public static readonly RingPicture Pip = new RingPicture(730, 1924, 22, 22);
        public static readonly RingPicture Soft = new RingPicture(0, 1476, 128, 128);
        public static readonly RingPicture Star = new RingPicture(42, 1924, 40, 40);
        public static readonly RingPicture StarOff = new RingPicture(88, 1924, 40, 40);
        public static readonly RingPicture StepIn = new RingPicture(1496, 0, 404, 245);
        public static readonly RingPicture Tick = new RingPicture(320, 1922, 50, 50);
        public static readonly RingPicture Title = new RingPicture(0, 0, 776, 310);
        public static readonly RingPicture Two = new RingPicture(1640, 1742, 142, 86);
        public static readonly RingPicture White = new RingPicture(898, 1900, 24, 24);
        public static readonly RingPicture[] Digits = { Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9 };
        public static readonly RingPicture[] Counts = { Count1, Count2, Count3, Count4, Count5, Count6, Count7, Count8, Count9, Count10 };
        public static readonly RingPicture[] Belts = { Belt1, Belt2, Belt3 };
        /// <summary>The opponents, as RingRoster has them.</summary>
        public static readonly RingPicture[] Faces = { FaceArta, FaceBeni, FaceMira, FaceDritan, FaceSara, FaceGenti, FaceLori, FaceGoni, FaceElira, FaceToni, FaceKampioni, FaceMbreti };
        public static readonly RingPicture[] Names = { NameArta, NameBeni, NameMira, NameDritan, NameSara, NameGenti, NameLori, NameGoni, NameElira, NameToni, NameKampioni, NameMbreti };
        public static readonly RingPicture[] Yours = { FaceYou, FaceYou2 };
    }
}
