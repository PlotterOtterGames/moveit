using UnityEngine;

// Written by tools/home/hud.py: don't change it here.
namespace MoveIt.Shell
{
    /// <summary>A picture on the home screen's sheet (home_ui.png): its place there and its size on a 1080 screen.</summary>
    public readonly struct HomePicture
    {
        public readonly Rect Uv;
        public readonly float W, H;
        public HomePicture(int x, int y, int w, int h)
        {
            Uv = new Rect(x / 2048f, 1f - (y + h) / 1024f, w / 2048f, h / 1024f);
            W = w;
            H = h;
        }
    }

    public static class HomeSheet
    {
        public static readonly HomePicture Again = new HomePicture(898, 647, 96, 96);
        public static readonly HomePicture Android = new HomePicture(1002, 647, 96, 96);
        public static readonly HomePicture Camera = new HomePicture(1106, 647, 96, 96);
        public static readonly HomePicture Check = new HomePicture(1210, 647, 96, 96);
        public static readonly HomePicture Corner = new HomePicture(1314, 647, 96, 96);
        public static readonly HomePicture Cross = new HomePicture(1418, 647, 96, 96);
        public static readonly HomePicture Device = new HomePicture(1522, 647, 96, 96);
        public static readonly HomePicture Disc = new HomePicture(626, 647, 128, 128);
        public static readonly HomePicture Erase = new HomePicture(1626, 647, 96, 96);
        public static readonly HomePicture Gear = new HomePicture(1730, 647, 96, 96);
        public static readonly HomePicture Glow = new HomePicture(613, 460, 160, 160);
        public static readonly HomePicture House = new HomePicture(1834, 647, 96, 96);
        public static readonly HomePicture Key = new HomePicture(1938, 647, 96, 96);
        public static readonly HomePicture Language = new HomePicture(8, 799, 96, 96);
        public static readonly HomePicture Left = new HomePicture(112, 799, 96, 96);
        public static readonly HomePicture Lock = new HomePicture(216, 799, 96, 96);
        public static readonly HomePicture LogoD = new HomePicture(476, 8, 159, 232);
        public static readonly HomePicture LogoFigure = new HomePicture(1094, 249, 187, 186);
        public static readonly HomePicture LogoN = new HomePicture(949, 460, 128, 159);
        public static readonly HomePicture LogoT = new HomePicture(643, 8, 112, 213);
        public static readonly HomePicture LogoU = new HomePicture(1085, 460, 128, 159);
        public static readonly HomePicture NameBoks = new HomePicture(763, 8, 520, 206);
        public static readonly HomePicture NameDueli = new HomePicture(1289, 249, 586, 183);
        public static readonly HomePicture NameIks = new HomePicture(8, 8, 460, 233);
        public static readonly HomePicture NameLunapark = new HomePicture(1221, 460, 610, 153);
        public static readonly HomePicture NamePikturo = new HomePicture(8, 460, 597, 179);
        public static readonly HomePicture NameTenis = new HomePicture(545, 249, 541, 198);
        public static readonly HomePicture NameVishu = new HomePicture(1291, 8, 528, 203);
        public static readonly HomePicture NameVolejboll = new HomePicture(8, 647, 610, 144);
        public static readonly HomePicture NameVrapo = new HomePicture(8, 249, 529, 203);
        public static readonly HomePicture Ok = new HomePicture(320, 799, 120, 96);
        public static readonly HomePicture Person = new HomePicture(448, 799, 96, 96);
        public static readonly HomePicture Persons = new HomePicture(552, 799, 120, 96);
        public static readonly HomePicture Photo = new HomePicture(680, 799, 96, 96);
        public static readonly HomePicture Play = new HomePicture(784, 799, 96, 96);
        public static readonly HomePicture Plug = new HomePicture(888, 799, 96, 96);
        public static readonly HomePicture Right = new HomePicture(992, 799, 96, 96);
        public static readonly HomePicture Ring = new HomePicture(762, 647, 128, 128);
        public static readonly HomePicture Round = new HomePicture(1096, 799, 96, 96);
        public static readonly HomePicture RoundLine = new HomePicture(1200, 799, 96, 96);
        public static readonly HomePicture Shade = new HomePicture(781, 460, 160, 160);
        public static readonly HomePicture Star = new HomePicture(1304, 799, 96, 96);
        public static readonly HomePicture Ticket = new HomePicture(1408, 799, 96, 96);
        public static readonly HomePicture Trash = new HomePicture(1512, 799, 96, 96);
        public static readonly HomePicture Version = new HomePicture(1616, 799, 96, 96);
        public static readonly HomePicture Volume = new HomePicture(1720, 799, 96, 96);
        public static readonly HomePicture White = new HomePicture(8, 903, 16, 16);
        public static readonly HomePicture Wifi = new HomePicture(1824, 799, 96, 96);
        public static readonly HomePicture WifiOff = new HomePicture(1928, 799, 96, 96);
        /// <summary>The logo's pieces: where each stands, in parts of the logo's height from its left top corner (the head is the plain disc).</summary>
        public const float LogoWide = 3.4045f;
        public static readonly Rect[] LogoAt =
        {
            new Rect(0.0000f, 0.0847f, 0.4746f, 0.9153f),   // LogoT
            new Rect(0.5678f, 0.3220f, 0.5424f, 0.6780f),   // LogoU
            new Rect(1.2034f, 0.3220f, 0.5424f, 0.6780f),   // LogoN
            new Rect(1.8390f, 0.0000f, 0.6780f, 1.0000f),   // LogoD
            new Rect(2.6011f, 0.1188f, 0.8034f, 0.7964f),   // LogoFigure
            new Rect(2.8706f, 0.1644f, 0.2644f, 0.2644f),   // LogoHead
        };
        public static readonly HomePicture[] LogoPieces = { LogoT, LogoU, LogoN, LogoD, LogoFigure };
    }
}
