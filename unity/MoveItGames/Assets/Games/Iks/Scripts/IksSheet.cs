// Written by tools/iks/hud.py: don't edit.
using UnityEngine;

namespace MoveIt.Games.Iks
{
    /// <summary>A picture on Iks!'s sheet (iks_ui.png): its place there and its size on a 1080 screen.</summary>
    public readonly struct Pic
    {
        public readonly Rect Uv;
        public readonly float W, H;
        public Pic(int x, int y, int w, int h)
        {
            Uv = new Rect((x + 0.5f) / 1024f, 1f - (y + h - 0.5f) / 1024f, (w - 1f) / 1024f, (h - 1f) / 1024f);
            W = w;
            H = h;
        }
    }

    public static class IksSheet
    {
        public static readonly Pic Back = new Pic(716, 4, 170, 226);
        public static readonly Pic Bead = new Pic(956, 238, 37, 37);
        public static readonly Pic BeadOn = new Pic(208, 596, 37, 37);
        public static readonly Pic Bit = new Pic(1001, 238, 20, 12);
        public static readonly Pic Both = new Pic(182, 4, 170, 226);
        public static readonly Pic Come = new Pic(538, 4, 170, 226);
        public static readonly Pic Crown = new Pic(891, 472, 132, 99);
        public static readonly Pic Digit0 = new Pic(852, 238, 96, 116);
        public static readonly Pic Digit1 = new Pic(800, 472, 83, 114);
        public static readonly Pic Digit2 = new Pic(403, 472, 89, 115);
        public static readonly Pic Digit3 = new Pic(106, 472, 92, 115);
        public static readonly Pic Digit4 = new Pic(500, 472, 98, 114);
        public static readonly Pic Digit5 = new Pic(305, 472, 90, 115);
        public static readonly Pic Digit6 = new Pic(206, 472, 91, 115);
        public static readonly Pic Digit7 = new Pic(705, 472, 87, 114);
        public static readonly Pic Digit8 = new Pic(4, 472, 94, 116);
        public static readonly Pic Digit9 = new Pic(606, 472, 91, 114);
        public static readonly Pic Enter = new Pic(360, 238, 170, 226);
        public static readonly Pic Floor = new Pic(4, 596, 96, 96);
        public static readonly Pic Glow = new Pic(894, 4, 128, 128);
        public static readonly Pic Ok = new Pic(538, 238, 170, 226);
        public static readonly Pic Shade = new Pic(716, 238, 128, 128);
        public static readonly Pic Stand = new Pic(4, 4, 170, 226);
        public static readonly Pic Star = new Pic(108, 596, 92, 89);
        public static readonly Pic Step = new Pic(182, 238, 170, 226);
        public static readonly Pic Telly = new Pic(4, 238, 170, 226);
        public static readonly Pic Two = new Pic(360, 4, 170, 226);
        public static readonly Pic White = new Pic(253, 596, 24, 24);
        public static readonly Pic[] Digits = { Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9 };
    }
}
