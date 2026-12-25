// Written by tools/blade/hud.py: don't edit.
using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>A picture on Dueli!'s sheet (blade_ui.png): its place there and its size on a 1080 screen.</summary>
    public readonly struct BladePicture
    {
        public readonly Rect Uv;
        public readonly float W, H;
        public BladePicture(int x, int y, int w, int h)
        {
            Uv = new Rect(x / 2048f, 1f - (y + h) / 2048f, w / 2048f, h / 2048f);
            W = w;
            H = h;
        }
    }

    /// <summary>A word in both languages.</summary>
    public readonly struct BladeWord
    {
        readonly BladePicture _sq, _en;
        public BladeWord(BladePicture sq, BladePicture en) { _sq = sq; _en = en; }
        public BladePicture Now => CommonStrings.Albanian ? _sq : _en;
    }

    public static class BladeSheet
    {
        public static readonly BladeWord Round1 = new BladeWord(new BladePicture(1206, 1288, 273, 61), new BladePicture(0, 1378, 256, 61));
        public static readonly BladeWord Round2 = new BladeWord(new BladePicture(646, 1288, 274, 61), new BladePicture(1485, 1288, 257, 61));
        public static readonly BladeWord Round3 = new BladeWord(new BladePicture(926, 1288, 274, 61), new BladePicture(1748, 1288, 257, 61));
        public static readonly BladeWord Ready = new BladeWord(new BladePicture(1185, 794, 265, 117), new BladePicture(791, 794, 388, 140));
        public static readonly BladeWord Fight = new BladeWord(new BladePicture(312, 794, 473, 147), new BladePicture(0, 276, 466, 178));
        public static readonly BladeWord LastHit = new BladeWord(new BladePicture(0, 950, 902, 128), new BladePicture(1024, 950, 470, 108));
        public static readonly BladeWord Won = new BladeWord(new BladePicture(0, 460, 618, 167), new BladePicture(824, 276, 755, 167));
        public static readonly BladeWord Lost = new BladeWord(new BladePicture(698, 633, 586, 155), new BladePicture(0, 633, 692, 155));
        public static readonly BladeWord Wins = new BladeWord(new BladePicture(1144, 460, 468, 167), new BladePicture(624, 460, 514, 167));
        public static readonly BladeWord ModeDuel = new BladeWord(new BladePicture(830, 1378, 146, 49), new BladePicture(982, 1378, 131, 49));
        public static readonly BladeWord ModeCut = new BladeWord(new BladePicture(482, 1378, 171, 60), new BladePicture(262, 1378, 214, 60));
        public static readonly BladeWord Again = new BladeWord(new BladePicture(426, 1445, 158, 40), new BladePicture(1119, 1378, 130, 49));
        public static readonly BladeWord Next = new BladeWord(new BladePicture(1255, 1378, 121, 49), new BladePicture(712, 1445, 106, 40));
        public static readonly BladeWord Menu = new BladeWord(new BladePicture(659, 1378, 165, 49), new BladePicture(996, 1445, 126, 39));
        public static readonly BladeWord Start = new BladeWord(new BladePicture(824, 1445, 74, 40), new BladePicture(590, 1445, 116, 40));
        public static readonly BladeWord Replay = new BladeWord(new BladePicture(1688, 1378, 194, 48), new BladePicture(1888, 1378, 138, 48));
        public static readonly BladeWord NewFoe = new BladeWord(new BladePicture(102, 1445, 318, 41), new BladePicture(1382, 1378, 300, 48));
        public static readonly BladeWord HowGuard = new BladeWord(new BladePicture(0, 1541, 356, 37), new BladePicture(705, 1497, 393, 37));
        public static readonly BladeWord HowCut = new BladeWord(new BladePicture(716, 1541, 314, 37), new BladePicture(0, 1497, 285, 38));
        public static readonly BladeWord HowSlice = new BladeWord(new BladePicture(1500, 1497, 378, 37), new BladePicture(1572, 1445, 328, 38));
        public static readonly BladeWord Back = new BladeWord(new BladePicture(362, 1541, 348, 37), new BladePicture(1128, 1445, 438, 38));
        public static readonly BladeWord BothIn = new BladeWord(new BladePicture(1104, 1497, 390, 37), new BladePicture(291, 1497, 408, 37));
        public static readonly BladeWord You = new BladeWord(new BladePicture(1645, 1195, 100, 86), new BladePicture(1127, 1195, 179, 87));
        public static readonly BladeWord P1 = new BladeWord(new BladePicture(383, 1084, 385, 104), new BladePicture(774, 1084, 376, 104));
        public static readonly BladeWord P2 = new BladeWord(new BladePicture(1500, 950, 386, 105), new BladePicture(0, 1084, 377, 105));
        public static readonly BladePicture ArrowBig = new BladePicture(1692, 0, 300, 190);
        public static readonly BladePicture BeadBlue = new BladePicture(904, 1445, 40, 40);
        public static readonly BladePicture BeadNone = new BladePicture(2002, 950, 40, 40);
        public static readonly BladePicture BeadRed = new BladePicture(950, 1445, 40, 40);
        public static readonly BladePicture ButtonOff = new BladePicture(1885, 1195, 128, 84);
        public static readonly BladePicture ButtonOn = new BladePicture(1751, 1195, 128, 84);
        public static readonly BladePicture Caution = new BladePicture(648, 276, 170, 170);
        public static readonly BladePicture Check = new BladePicture(472, 276, 170, 170);
        public static readonly BladePicture Chevron = new BladePicture(1998, 0, 44, 60);
        public static readonly BladePicture DarkAri = new BladePicture(1930, 460, 110, 110);
        public static readonly BladePicture DarkBora = new BladePicture(1456, 794, 110, 110);
        public static readonly BladePicture DarkDea = new BladePicture(1920, 794, 110, 110);
        public static readonly BladePicture DarkLea = new BladePicture(1688, 794, 110, 110);
        public static readonly BladePicture DarkMaks = new BladePicture(908, 950, 110, 110);
        public static readonly BladePicture DarkNiko = new BladePicture(1572, 794, 110, 110);
        public static readonly BladePicture DarkTomi = new BladePicture(1804, 794, 110, 110);
        public static readonly BladePicture Digit0 = new BladePicture(1156, 1084, 86, 99);
        public static readonly BladePicture Digit1 = new BladePicture(1961, 1084, 75, 97);
        public static readonly BladePicture Digit2 = new BladePicture(1517, 1084, 81, 99);
        public static readonly BladePicture Digit3 = new BladePicture(1339, 1084, 83, 99);
        public static readonly BladePicture Digit4 = new BladePicture(1867, 1084, 88, 97);
        public static readonly BladePicture Digit5 = new BladePicture(1604, 1084, 83, 98);
        public static readonly BladePicture Digit6 = new BladePicture(1428, 1084, 83, 99);
        public static readonly BladePicture Digit7 = new BladePicture(1782, 1084, 79, 98);
        public static readonly BladePicture Digit8 = new BladePicture(1248, 1084, 85, 99);
        public static readonly BladePicture Digit9 = new BladePicture(1693, 1084, 83, 98);
        public static readonly BladePicture FaceAri = new BladePicture(1774, 460, 150, 150);
        public static readonly BladePicture FaceBora = new BladePicture(1290, 633, 150, 150);
        public static readonly BladePicture FaceDea = new BladePicture(0, 794, 150, 150);
        public static readonly BladePicture FaceLea = new BladePicture(1602, 633, 150, 150);
        public static readonly BladePicture FaceMaks = new BladePicture(156, 794, 150, 150);
        public static readonly BladePicture FaceNiko = new BladePicture(1446, 633, 150, 150);
        public static readonly BladePicture FaceTomi = new BladePicture(1758, 633, 150, 150);
        public static readonly BladePicture FaceYou = new BladePicture(1751, 276, 150, 150);
        public static readonly BladePicture FaceYou2 = new BladePicture(1618, 460, 150, 150);
        public static readonly BladePicture Flower = new BladePicture(296, 1288, 64, 64);
        public static readonly BladePicture FlowerNone = new BladePicture(366, 1288, 64, 64);
        public static readonly BladePicture Glow = new BladePicture(1585, 276, 160, 160);
        public static readonly BladePicture KeyOk = new BladePicture(576, 1288, 64, 64);
        public static readonly BladePicture KeySides = new BladePicture(436, 1288, 64, 64);
        public static readonly BladePicture KeyUps = new BladePicture(506, 1288, 64, 64);
        public static readonly BladePicture Lock = new BladePicture(0, 1288, 72, 84);
        public static readonly BladePicture NameAri = new BladePicture(1490, 1195, 149, 86);
        public static readonly BladePicture NameBora = new BladePicture(493, 1195, 218, 87);
        public static readonly BladePicture NameDea = new BladePicture(937, 1195, 184, 87);
        public static readonly BladePicture NameLea = new BladePicture(1312, 1195, 172, 87);
        public static readonly BladePicture NameMaks = new BladePicture(0, 1195, 255, 87);
        public static readonly BladePicture NameNiko = new BladePicture(717, 1195, 214, 87);
        public static readonly BladePicture NameTomi = new BladePicture(261, 1195, 226, 87);
        public static readonly BladePicture Panel = new BladePicture(1914, 633, 128, 128);
        public static readonly BladePicture Person = new BladePicture(1356, 0, 330, 230);
        public static readonly BladePicture PictureCut = new BladePicture(306, 0, 300, 270);
        public static readonly BladePicture PictureGuard = new BladePicture(0, 0, 300, 270);
        public static readonly BladePicture PlayMarks = new BladePicture(0, 1445, 96, 46);
        public static readonly BladePicture Players1 = new BladePicture(206, 1288, 84, 78);
        public static readonly BladePicture Players2 = new BladePicture(78, 1288, 122, 78);
        public static readonly BladePicture Soft = new BladePicture(1907, 276, 128, 128);
        public static readonly BladePicture Title = new BladePicture(612, 0, 738, 230);
        public static readonly BladePicture Tree = new BladePicture(1892, 950, 104, 104);
        public static readonly BladePicture White = new BladePicture(2019, 1195, 24, 24);
        public static readonly BladePicture[] Digits = { Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9 };
        /// <summary>The ladder's, in order (BladeRoster).</summary>
        public static readonly BladePicture[] Faces = { FaceAri, FaceBora, FaceNiko, FaceLea, FaceTomi, FaceDea, FaceMaks };
        public static readonly BladePicture[] Darks = { DarkAri, DarkBora, DarkNiko, DarkLea, DarkTomi, DarkDea, DarkMaks };
        public static readonly BladePicture[] Names = { NameAri, NameBora, NameNiko, NameLea, NameTomi, NameDea, NameMaks };
        public static readonly BladeWord[] Rounds = { Round1, Round2, Round3 };
    }
}
