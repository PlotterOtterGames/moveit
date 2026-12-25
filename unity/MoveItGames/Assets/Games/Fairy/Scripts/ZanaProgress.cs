using System;
using System.Collections.Generic;
using System.Globalization;

namespace MoveIt.Games.Fairy
{
    /// <summary>What a family keeps of its nights (text in the player's preferences): the bells of every night won, the signs they know, how many play.</summary>
    public sealed class ZanaProgress
    {
        readonly List<int> _bells = new List<int>();
        /// <summary>Signs drawn before (bits): a new one is shown first.</summary>
        public int Known;
        public bool Two;
        /// <summary>The last night open: one after the last one won.</summary>
        public int Open => _bells.Count + 1;
        public int Freed;

        /// <summary>One to three for a night won, 0 for one not yet.</summary>
        public int Bells(int night) => night >= 1 && night <= _bells.Count ? _bells[night - 1] : 0;

        /// <summary>A night was won.</summary>
        public void Win(int night, int bells)
        {
            bells = Math.Max(1, Math.Min(3, bells));
            if (night == Open) _bells.Add(bells);
            else if (night >= 1 && night < Open) _bells[night - 1] = Math.Max(_bells[night - 1], bells);
        }

        public string Save()
        {
            var c = new char[_bells.Count];
            for (int i = 0; i < c.Length; i++) c[i] = (char)('0' + _bells[i]);
            return string.Format(CultureInfo.InvariantCulture, "z1;{0};{1};{2};{3}", new string(c), Known, Two ? 1 : 0, Freed);
        }

        public static ZanaProgress Load(string text)
        {
            var p = new ZanaProgress();
            var a = (text ?? "").Split(';');
            if (a.Length < 5 || a[0] != "z1") return p;
            foreach (char c in a[1]) if (c >= '1' && c <= '3') p._bells.Add(c - '0');
            int.TryParse(a[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out p.Known);
            p.Two = a[3] == "1";
            int.TryParse(a[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out p.Freed);
            return p;
        }
    }
}
