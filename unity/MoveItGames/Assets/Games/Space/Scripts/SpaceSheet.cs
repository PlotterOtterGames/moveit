// Written by tools/space/hud.py: don't edit.
using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>A picture on Yjet!'s sheet (yjet_ui.png): its place there and its size on a 1080 screen.</summary>
    public readonly struct SpacePicture
    {
        public readonly Rect Uv;
        public readonly float W, H;
        public SpacePicture(int x, int y, int w, int h)
        {
            Uv = new Rect(x / 2048f, 1f - (y + h) / 1024f, w / 2048f, h / 1024f);
            W = w;
            H = h;
        }
    }

    public static class SpaceSheet
    {
        public static readonly SpacePicture Back = new SpacePicture(842, 372, 170, 226);
        public static readonly SpacePicture Ball = new SpacePicture(1948, 372, 59, 59);
        public static readonly SpacePicture BallOff = new SpacePicture(0, 606, 45, 45);
        public static readonly SpacePicture Bead = new SpacePicture(53, 606, 37, 37);
        public static readonly SpacePicture BeadOn = new SpacePicture(98, 606, 37, 37);
        public static readonly SpacePicture Chevron = new SpacePicture(1870, 372, 70, 104);
        public static readonly SpacePicture Come = new SpacePicture(664, 372, 170, 226);
        public static readonly SpacePicture Enter = new SpacePicture(1198, 372, 170, 226);
        public static readonly SpacePicture Hands = new SpacePicture(308, 372, 170, 226);
        public static readonly SpacePicture Level = new SpacePicture(1567, 0, 300, 226);
        public static readonly SpacePicture LogoEn = new SpacePicture(718, 0, 841, 303);
        public static readonly SpacePicture LogoSq = new SpacePicture(0, 0, 710, 364);
        public static readonly SpacePicture Low = new SpacePicture(0, 372, 300, 226);
        public static readonly SpacePicture Ok = new SpacePicture(1376, 372, 170, 226);
        public static readonly SpacePicture Run = new SpacePicture(1554, 372, 170, 226);
        public static readonly SpacePicture Stand = new SpacePicture(1875, 0, 170, 226);
        public static readonly SpacePicture StarBig = new SpacePicture(1732, 372, 130, 124);
        public static readonly SpacePicture Step = new SpacePicture(486, 372, 170, 226);
        public static readonly SpacePicture Telly = new SpacePicture(1020, 372, 170, 226);
        public static readonly SpacePicture White = new SpacePicture(2015, 372, 24, 24);
        public static SpacePicture Logo => CommonStrings.Albanian ? LogoSq : LogoEn;
    }
}
