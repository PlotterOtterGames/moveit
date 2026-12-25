// Written by tools/zana/hud.py: don't edit.
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>A picture on Zana!'s sheet (zana_ui.png): its place there and its size on a 1080 screen.</summary>
    public readonly struct Pic
    {
        public readonly Rect Uv;
        public readonly float W, H;
        public Pic(int x, int y, int w, int h)
        {
            Uv = new Rect((x + 0.5f) / 2048f, 1f - (y + h - 0.5f) / 1536f, (w - 1f) / 2048f, (h - 1f) / 1536f);
            W = w;
            H = h;
        }
    }

    public static class ZanaSheet
    {
        public static readonly Pic Back = new Pic(544, 885, 170, 226);
        public static readonly Pic Band = new Pic(1783, 1121, 64, 64);
        public static readonly Pic Bead = new Pic(1931, 1121, 37, 37);
        public static readonly Pic BeadOn = new Pic(1978, 1121, 37, 37);
        public static readonly Pic Before = new Pic(1972, 885, 64, 102);
        public static readonly Pic Bell = new Pic(762, 1121, 118, 123);
        public static readonly Pic BellNot = new Pic(890, 1121, 118, 123);
        public static readonly Pic Both = new Pic(1760, 534, 170, 226);
        public static readonly Pic Bubble = new Pic(1160, 534, 230, 230);
        public static readonly Pic Come = new Pic(364, 885, 170, 226);
        public static readonly Pic Core = new Pic(1857, 1121, 64, 64);
        public static readonly Pic Digit0 = new Pic(1940, 534, 104, 128);
        public static readonly Pic Digit1 = new Pic(662, 1121, 90, 125);
        public static readonly Pic Digit2 = new Pic(1865, 885, 97, 127);
        public static readonly Pic Digit3 = new Pic(4, 1121, 100, 126);
        public static readonly Pic Digit4 = new Pic(546, 1121, 106, 125);
        public static readonly Pic Digit5 = new Pic(114, 1121, 99, 126);
        public static readonly Pic Digit6 = new Pic(223, 1121, 99, 126);
        public static readonly Pic Digit7 = new Pic(441, 1121, 95, 126);
        public static readonly Pic Digit8 = new Pic(1752, 885, 103, 128);
        public static readonly Pic Digit9 = new Pic(332, 1121, 99, 126);
        public static readonly Pic Dot = new Pic(1709, 1121, 64, 64);
        public static readonly Pic Enter = new Pic(1084, 885, 170, 226);
        public static readonly Pic Glow = new Pic(1444, 885, 160, 160);
        public static readonly Pic Halo = new Pic(894, 534, 256, 256);
        public static readonly Pic Lock = new Pic(1554, 1121, 75, 92);
        public static readonly Pic Moon = new Pic(1458, 1121, 86, 94);
        public static readonly Pic Name = new Pic(4, 534, 880, 341);
        public static readonly Pic Next = new Pic(1278, 1121, 64, 102);
        public static readonly Pic Ok = new Pic(1264, 885, 170, 226);
        public static readonly Pic One = new Pic(4, 885, 170, 226);
        public static readonly Pic Petal = new Pic(1639, 1121, 60, 92);
        public static readonly Pic Puff = new Pic(1018, 1121, 120, 120);
        public static readonly Pic Raise = new Pic(1400, 534, 170, 226);
        public static readonly Pic Raise2 = new Pic(1580, 534, 170, 226);
        public static readonly Pic Shade = new Pic(1614, 885, 128, 128);
        public static readonly Pic Spark = new Pic(1352, 1121, 96, 96);
        public static readonly Pic Stand = new Pic(1864, 4, 170, 226);
        public static readonly Pic Star = new Pic(1148, 1121, 120, 120);
        public static readonly Pic Step = new Pic(904, 885, 170, 226);
        public static readonly Pic Telly = new Pic(724, 885, 170, 226);
        public static readonly Pic Two = new Pic(184, 885, 170, 226);
        public static readonly Pic Wand0 = new Pic(4, 4, 300, 520);
        public static readonly Pic Wand1 = new Pic(314, 4, 300, 520);
        public static readonly Pic Wand2 = new Pic(624, 4, 300, 520);
        public static readonly Pic Wand3 = new Pic(934, 4, 300, 520);
        public static readonly Pic Wand4 = new Pic(1244, 4, 300, 520);
        public static readonly Pic Wand5 = new Pic(1554, 4, 300, 520);
        public static readonly Pic White = new Pic(4, 1257, 24, 24);
        public static readonly Pic[] Digits = { Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9 };
        public static readonly Pic[] Wands = { Wand0, Wand1, Wand2, Wand3, Wand4, Wand5 };
        /// <summary>How far down a wand's picture its star's middle is.</summary>
        public const float WandHeart = 0.25f;
        /// <summary>The signs' colours, by <see cref="Sign"/>.</summary>
        public static readonly Color32[] Colours = { new Color32(62, 127, 230, 255), new Color32(240, 86, 63, 255), new Color32(19, 167, 155, 255), new Color32(245, 158, 22, 255), new Color32(232, 96, 154, 255), new Color32(122, 91, 216, 255) };
    }
}
