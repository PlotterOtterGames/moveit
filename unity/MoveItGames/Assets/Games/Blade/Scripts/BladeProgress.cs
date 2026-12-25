using System;
using System.Globalization;

namespace MoveIt.Games.Blade
{
    /// <summary>What Dueli! remembers, saved as text: how far up the ladder in each game, the quickest cut, what has been taught.</summary>
    public sealed class BladeProgress
    {
        /// <summary>Opponents beaten in the duel and in the cutting, in order.</summary>
        public int Duel, Cut;
        /// <summary>The quickest right cut (hundredths of a second after the arrow; 0 = none yet).</summary>
        public int Quickest;
        /// <summary>Has been shown how to hold and swing; how to cut by the arrow.</summary>
        public bool TaughtDuel, TaughtCut;

        public int Foes = 7;
        public int DuelOpen => Math.Min(Duel, Foes - 1);
        public int CutOpen => Math.Min(Cut, Foes - 1);

        /// <summary>Beaten: true if it's the first time (the next one steps up).</summary>
        public bool WonDuel(int foe) { if (foe != Duel) return false; Duel++; return true; }
        public bool WonCut(int foe) { if (foe != Cut) return false; Cut++; return true; }

        public string Save() => string.Format(CultureInfo.InvariantCulture, "b2 {0} {1} {2} {3} {4}", Duel, Cut, Quickest, TaughtDuel ? 1 : 0, TaughtCut ? 1 : 0);

        /// <summary>("b1", up to 2026-12-23, had the walk's stars after the same five.)</summary>
        public static BladeProgress Load(string text, int foes = 7)
        {
            var p = new BladeProgress { Foes = foes };
            var parts = (text ?? "").Split(' ');
            if (parts.Length < 6 || parts[0] != "b1" && parts[0] != "b2") return p;
            var v = new int[6];
            for (int i = 1; i < 6; i++)
                if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out v[i]) || v[i] < 0) return p;
            p.Duel = Math.Min(v[1], foes); p.Cut = Math.Min(v[2], foes); p.Quickest = v[3]; p.TaughtDuel = v[4] == 1; p.TaughtCut = v[5] == 1;
            return p;
        }
    }
}
