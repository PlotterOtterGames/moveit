// Written by tools/vrapo/hud.py: don't edit.
using UnityEngine;

namespace MoveIt.Games.Runner
{
    /// <summary>A picture on Vrapo!'s sheet (vrapo_ui.png): its place there and its size on a 1080 screen.</summary>
    public readonly struct RunnerPicture
    {
        public readonly Rect Uv;
        public readonly float W, H;
        public RunnerPicture(int x, int y, int w, int h)
        {
            Uv = new Rect(x / 1024f, 1f - (y + h) / 1536f, w / 1024f, h / 1536f);
            W = w;
            H = h;
        }
    }

    public static class RunnerSheet
    {
        public static readonly RunnerPicture Back = new RunnerPicture(534, 550, 170, 226);
        public static readonly RunnerPicture Bead = new RunnerPicture(947, 0, 37, 37);
        public static readonly RunnerPicture BeadOn = new RunnerPicture(956, 784, 37, 37);
        public static readonly RunnerPicture Come = new RunnerPicture(356, 550, 170, 226);
        public static readonly RunnerPicture Digit0 = new RunnerPicture(356, 784, 96, 116);
        public static readonly RunnerPicture Digit1 = new RunnerPicture(300, 1018, 83, 114);
        public static readonly RunnerPicture Digit2 = new RunnerPicture(859, 784, 89, 115);
        public static readonly RunnerPicture Digit3 = new RunnerPicture(562, 784, 92, 115);
        public static readonly RunnerPicture Digit4 = new RunnerPicture(0, 1018, 98, 114);
        public static readonly RunnerPicture Digit5 = new RunnerPicture(761, 784, 90, 115);
        public static readonly RunnerPicture Digit6 = new RunnerPicture(662, 784, 91, 115);
        public static readonly RunnerPicture Digit7 = new RunnerPicture(205, 1018, 87, 114);
        public static readonly RunnerPicture Digit8 = new RunnerPicture(460, 784, 94, 116);
        public static readonly RunnerPicture Digit9 = new RunnerPicture(106, 1018, 91, 114);
        public static readonly RunnerPicture Duck = new RunnerPicture(0, 550, 170, 226);
        public static readonly RunnerPicture Egg = new RunnerPicture(391, 1018, 90, 108);
        public static readonly RunnerPicture Enter = new RunnerPicture(0, 784, 170, 226);
        public static readonly RunnerPicture Flag = new RunnerPicture(890, 550, 103, 130);
        public static readonly RunnerPicture Hands = new RunnerPicture(486, 300, 170, 226);
        public static readonly RunnerPicture JumpHigh = new RunnerPicture(842, 300, 170, 226);
        public static readonly RunnerPicture JumpLow = new RunnerPicture(664, 300, 170, 226);
        public static readonly RunnerPicture LogoEn = new RunnerPicture(0, 300, 478, 242);
        public static readonly RunnerPicture LogoSq = new RunnerPicture(0, 0, 761, 292);
        public static readonly RunnerPicture Metre = new RunnerPicture(489, 1018, 92, 70);
        public static readonly RunnerPicture Ok = new RunnerPicture(178, 784, 170, 226);
        public static readonly RunnerPicture Stand = new RunnerPicture(769, 0, 170, 226);
        public static readonly RunnerPicture Step = new RunnerPicture(178, 550, 170, 226);
        public static readonly RunnerPicture Telly = new RunnerPicture(712, 550, 170, 226);
        public static readonly RunnerPicture White = new RunnerPicture(992, 0, 24, 24);
        public static readonly RunnerPicture[] Digits = { Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9 };
        public static RunnerPicture Logo => CommonStrings.Albanian ? LogoSq : LogoEn;
    }
}
