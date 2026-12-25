// Written by tools/ride/hud.py: don't edit.
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>A picture on the ride's sheet (ride_ui.png): its place there and its size on a 1080 screen.</summary>
    public readonly struct RidePicture
    {
        public readonly Rect Uv;
        public readonly float W, H;
        public RidePicture(int x, int y, int w, int h)
        {
            Uv = new Rect(x / 2048f, 1f - (y + h) / 1024f, w / 2048f, h / 1024f);
            W = w;
            H = h;
        }
    }

    public static class RideSheet
    {
        public static readonly RidePicture Balloon = new RidePicture(1857, 0, 89, 131);
        public static readonly RidePicture BalloonRed = new RidePicture(1954, 0, 89, 131);
        public static readonly RidePicture BalloonYellow = new RidePicture(1913, 317, 89, 131);
        public static readonly RidePicture Big = new RidePicture(1649, 0, 200, 250);
        public static readonly RidePicture Chevron = new RidePicture(464, 852, 54, 84);
        public static readonly RidePicture Come = new RidePicture(0, 594, 200, 250);
        public static readonly RidePicture Crown = new RidePicture(198, 852, 130, 96);
        public static readonly RidePicture Digit0 = new RidePicture(634, 594, 96, 116);
        public static readonly RidePicture Digit1 = new RidePicture(1790, 594, 83, 114);
        public static readonly RidePicture Digit2 = new RidePicture(1393, 594, 89, 115);
        public static readonly RidePicture Digit3 = new RidePicture(1096, 594, 92, 115);
        public static readonly RidePicture Digit4 = new RidePicture(1490, 594, 98, 114);
        public static readonly RidePicture Digit5 = new RidePicture(1295, 594, 90, 115);
        public static readonly RidePicture Digit6 = new RidePicture(1196, 594, 91, 115);
        public static readonly RidePicture Digit7 = new RidePicture(1695, 594, 87, 114);
        public static readonly RidePicture Digit8 = new RidePicture(738, 594, 94, 116);
        public static readonly RidePicture Digit9 = new RidePicture(1596, 594, 91, 114);
        public static readonly RidePicture Duck = new RidePicture(1081, 317, 200, 250);
        public static readonly RidePicture Flag = new RidePicture(534, 594, 92, 120);
        public static readonly RidePicture Hands = new RidePicture(1497, 317, 200, 250);
        public static readonly RidePicture LogoEn = new RidePicture(0, 317, 1073, 269);
        public static readonly RidePicture LogoSq = new RidePicture(0, 0, 1225, 309);
        public static readonly RidePicture Ok = new RidePicture(83, 852, 107, 107);
        public static readonly RidePicture One = new RidePicture(0, 852, 75, 110);
        public static readonly RidePicture Paper = new RidePicture(406, 594, 120, 120);
        public static readonly RidePicture Pill = new RidePicture(336, 852, 120, 90);
        public static readonly RidePicture Pop = new RidePicture(1233, 0, 200, 250);
        public static readonly RidePicture PopLeft = new RidePicture(1441, 0, 200, 250);
        public static readonly RidePicture Shape = new RidePicture(1289, 317, 200, 250);
        public static readonly RidePicture Stand = new RidePicture(1705, 317, 200, 250);
        public static readonly RidePicture StarOff = new RidePicture(968, 594, 120, 115);
        public static readonly RidePicture StarOn = new RidePicture(840, 594, 120, 115);
        public static readonly RidePicture Tick = new RidePicture(526, 852, 77, 77);
        public static readonly RidePicture Ticket = new RidePicture(208, 594, 190, 126);
        public static readonly RidePicture Two = new RidePicture(1881, 594, 131, 110);
        public static readonly RidePicture White = new RidePicture(2010, 317, 24, 24);
        public static readonly RidePicture[] Digits = { Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9 };
        public static RidePicture Logo => CommonStrings.Albanian ? LogoSq : LogoEn;
    }
}
