// Written by tools/volley/hud.py: don't edit.
using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>A picture on Volejboll!'s sheet (volley_ui.png): its place there and its size on a 1080 screen.</summary>
    public readonly struct VolleyPicture
    {
        public readonly Rect Uv;
        public readonly float W, H;
        public VolleyPicture(int x, int y, int w, int h)
        {
            Uv = new Rect(x / 2048f, 1f - (y + h) / 2048f, w / 2048f, h / 2048f);
            W = w;
            H = h;
        }
    }

    /// <summary>A word in both languages.</summary>
    public readonly struct VolleyWord
    {
        readonly VolleyPicture _sq, _en;
        public VolleyWord(VolleyPicture sq, VolleyPicture en) { _sq = sq; _en = en; }
        public VolleyPicture Now => CommonStrings.Albanian ? _sq : _en;
    }

    public static class VolleySheet
    {
        public static readonly VolleyWord WordOut = new VolleyWord(new VolleyPicture(0, 1555, 455, 116), new VolleyPicture(1647, 1281, 265, 116));
        public static readonly VolleyWord WordNet = new VolleyWord(new VolleyPicture(1445, 685, 407, 139), new VolleyPicture(1763, 1423, 258, 115));
        public static readonly VolleyWord WordBlock = new VolleyWord(new VolleyPicture(844, 1555, 345, 115), new VolleyPicture(461, 1555, 377, 115));
        public static readonly VolleyWord WordWon = new VolleyWord(new VolleyPicture(0, 1281, 491, 136), new VolleyPicture(695, 1139, 608, 136));
        public static readonly VolleyWord WordWonTwo = new VolleyWord(new VolleyPicture(497, 1281, 474, 136), new VolleyPicture(1309, 1139, 608, 136));
        public static readonly VolleyWord WordLost = new VolleyWord(new VolleyPicture(1146, 1423, 473, 126), new VolleyPicture(0, 1423, 567, 126));
        public static readonly VolleyWord WordLostTwo = new VolleyWord(new VolleyPicture(1111, 1281, 530, 127), new VolleyPicture(573, 1423, 567, 126));
        public static readonly VolleyWord WordWinsRed = new VolleyWord(new VolleyPicture(772, 516, 920, 162), new VolleyPicture(0, 1139, 689, 136));
        public static readonly VolleyWord WordWinsYellow = new VolleyWord(new VolleyPicture(0, 997, 1017, 136), new VolleyPicture(1023, 997, 893, 136));
        public static readonly VolleyWord WordChampion = new VolleyWord(new VolleyPicture(764, 685, 675, 162), new VolleyPicture(0, 516, 766, 163));
        public static readonly VolleyWord WordChampionTwo = new VolleyWord(new VolleyPicture(0, 685, 758, 162), new VolleyPicture(862, 306, 846, 163));
        public static readonly VolleyWord WordRound1 = new VolleyWord(new VolleyPicture(1355, 1677, 349, 60), new VolleyPicture(0, 1763, 391, 51));
        public static readonly VolleyWord WordRound2 = new VolleyWord(new VolleyPicture(955, 1677, 394, 60), new VolleyPicture(397, 1763, 312, 49));
        public static readonly VolleyWord WordRound3 = new VolleyWord(new VolleyPicture(1710, 1677, 190, 60), new VolleyPicture(715, 1763, 141, 48));
        public static readonly VolleyWord WordOne = new VolleyWord(new VolleyPicture(1621, 1763, 138, 42), new VolleyPicture(1458, 1763, 157, 42));
        public static readonly VolleyWord WordVersus = new VolleyWord(new VolleyPicture(148, 1864, 141, 35), new VolleyPicture(295, 1864, 134, 35));
        public static readonly VolleyWord WordTogether = new VolleyWord(new VolleyPicture(0, 1864, 142, 35), new VolleyPicture(1114, 1763, 174, 43));
        public static readonly VolleyWord WordMatch = new VolleyWord(new VolleyPicture(1294, 1763, 158, 42), new VolleyPicture(435, 1864, 123, 35));
        public static readonly VolleyWord WordCup = new VolleyWord(new VolleyPicture(564, 1864, 112, 35), new VolleyPicture(1473, 1820, 234, 35));
        public static readonly VolleyWord WordEasy = new VolleyWord(new VolleyPicture(682, 1864, 110, 35), new VolleyPicture(1765, 1763, 94, 42));
        public static readonly VolleyWord WordMedium = new VolleyWord(new VolleyPicture(1865, 1763, 183, 35), new VolleyPicture(1881, 1820, 156, 35));
        public static readonly VolleyWord WordHard = new VolleyWord(new VolleyPicture(1713, 1820, 162, 35), new VolleyPicture(798, 1864, 93, 35));
        public static readonly VolleyPicture Ball = new VolleyPicture(1906, 1677, 60, 60);
        public static readonly VolleyPicture Bang = new VolleyPicture(1922, 997, 96, 96);
        public static readonly VolleyPicture BigCup = new VolleyPicture(1706, 0, 200, 200);
        public static readonly VolleyPicture Chevron = new VolleyPicture(2002, 685, 34, 54);
        public static readonly VolleyPicture Digit0 = new VolleyPicture(1986, 516, 56, 68);
        public static readonly VolleyPicture Digit1 = new VolleyPicture(2000, 1281, 47, 66);
        public static readonly VolleyPicture Digit2 = new VolleyPicture(651, 1677, 52, 67);
        public static readonly VolleyPicture Digit3 = new VolleyPicture(474, 1677, 53, 67);
        public static readonly VolleyPicture Digit4 = new VolleyPicture(767, 1677, 58, 66);
        public static readonly VolleyPicture Digit5 = new VolleyPicture(709, 1677, 52, 67);
        public static readonly VolleyPicture Digit6 = new VolleyPicture(533, 1677, 53, 67);
        public static readonly VolleyPicture Digit7 = new VolleyPicture(831, 1677, 50, 66);
        public static readonly VolleyPicture Digit8 = new VolleyPicture(414, 1677, 54, 68);
        public static readonly VolleyPicture Digit9 = new VolleyPicture(592, 1677, 53, 67);
        public static readonly VolleyPicture FaceAltin = new VolleyPicture(1008, 853, 138, 138);
        public static readonly VolleyPicture FaceAna = new VolleyPicture(1728, 853, 138, 138);
        public static readonly VolleyPicture FaceArben = new VolleyPicture(432, 853, 138, 138);
        public static readonly VolleyPicture FaceBesa = new VolleyPicture(288, 853, 138, 138);
        public static readonly VolleyPicture FaceBledi = new VolleyPicture(1584, 853, 138, 138);
        public static readonly VolleyPicture FaceDea = new VolleyPicture(1152, 853, 138, 138);
        public static readonly VolleyPicture FaceDrita = new VolleyPicture(0, 853, 138, 138);
        public static readonly VolleyPicture FaceDriton = new VolleyPicture(1872, 853, 138, 138);
        public static readonly VolleyPicture FaceErion = new VolleyPicture(1296, 853, 138, 138);
        public static readonly VolleyPicture FaceIlir = new VolleyPicture(144, 853, 138, 138);
        public static readonly VolleyPicture FaceJona = new VolleyPicture(576, 853, 138, 138);
        public static readonly VolleyPicture FaceKejsi = new VolleyPicture(1440, 853, 138, 138);
        public static readonly VolleyPicture FaceLuan = new VolleyPicture(720, 853, 138, 138);
        public static readonly VolleyPicture FaceMate = new VolleyPicture(1698, 516, 138, 138);
        public static readonly VolleyPicture FaceMate2 = new VolleyPicture(1858, 685, 138, 138);
        public static readonly VolleyPicture FaceRina = new VolleyPicture(864, 853, 138, 138);
        public static readonly VolleyPicture FaceYou = new VolleyPicture(1876, 306, 138, 138);
        public static readonly VolleyPicture FaceYou2 = new VolleyPicture(1842, 516, 138, 138);
        public static readonly VolleyPicture IconBall = new VolleyPicture(1755, 1555, 132, 80);
        public static readonly VolleyPicture IconCup = new VolleyPicture(1893, 1555, 132, 80);
        public static readonly VolleyPicture IconLevel1 = new VolleyPicture(0, 1677, 132, 80);
        public static readonly VolleyPicture IconLevel2 = new VolleyPicture(138, 1677, 132, 80);
        public static readonly VolleyPicture IconLevel3 = new VolleyPicture(276, 1677, 132, 80);
        public static readonly VolleyPicture IconOne = new VolleyPicture(1341, 1555, 132, 80);
        public static readonly VolleyPicture IconTogether = new VolleyPicture(1617, 1555, 132, 80);
        public static readonly VolleyPicture IconVersus = new VolleyPicture(1479, 1555, 132, 80);
        public static readonly VolleyPicture Low = new VolleyPicture(426, 0, 250, 300);
        public static readonly VolleyPicture Ok = new VolleyPicture(1918, 1281, 76, 76);
        public static readonly VolleyPicture PairAna = new VolleyPicture(277, 1820, 255, 38);
        public static readonly VolleyPicture PairBesa = new VolleyPicture(0, 1820, 271, 38);
        public static readonly VolleyPicture PairDea = new VolleyPicture(1027, 1820, 230, 38);
        public static readonly VolleyPicture PairDrita = new VolleyPicture(1263, 1820, 204, 38);
        public static readonly VolleyPicture PairJona = new VolleyPicture(538, 1820, 246, 38);
        public static readonly VolleyPicture PairKejsi = new VolleyPicture(862, 1763, 246, 47);
        public static readonly VolleyPicture PairRina = new VolleyPicture(790, 1820, 231, 38);
        public static readonly VolleyPicture Panel = new VolleyPicture(977, 1281, 128, 128);
        public static readonly VolleyPicture Pill = new VolleyPicture(1923, 1139, 120, 80);
        public static readonly VolleyPicture Ready = new VolleyPicture(1194, 0, 250, 300);
        public static readonly VolleyPicture Ring = new VolleyPicture(1714, 306, 156, 156);
        public static readonly VolleyPicture Soft = new VolleyPicture(1912, 0, 128, 128);
        public static readonly VolleyPicture Stand = new VolleyPicture(1450, 0, 250, 300);
        public static readonly VolleyPicture StepIn = new VolleyPicture(0, 0, 420, 300);
        public static readonly VolleyPicture Swing = new VolleyPicture(938, 0, 250, 300);
        public static readonly VolleyPicture Tick = new VolleyPicture(887, 1677, 62, 62);
        public static readonly VolleyPicture Tile = new VolleyPicture(1625, 1423, 132, 116);
        public static readonly VolleyPicture Title = new VolleyPicture(0, 306, 856, 204);
        public static readonly VolleyPicture Up = new VolleyPicture(682, 0, 250, 300);
        public static readonly VolleyPicture Vs = new VolleyPicture(1195, 1555, 140, 83);
        public static readonly VolleyPicture White = new VolleyPicture(2020, 306, 24, 24);
        public static readonly VolleyPicture[] Digits = { Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9 };
        /// <summary>The computer's fourteen, as VolleyLevel.Names; the seven pairs.</summary>
        public static readonly VolleyPicture[] Faces = { FaceDrita, FaceIlir, FaceBesa, FaceArben, FaceJona, FaceLuan, FaceRina, FaceAltin, FaceDea, FaceErion, FaceKejsi, FaceBledi, FaceAna, FaceDriton };
        public static readonly VolleyPicture[] Pairs = { PairDrita, PairBesa, PairJona, PairRina, PairDea, PairKejsi, PairAna };
        public static readonly VolleyWord[] Rounds = { WordRound1, WordRound2, WordRound3 };
    }
}
