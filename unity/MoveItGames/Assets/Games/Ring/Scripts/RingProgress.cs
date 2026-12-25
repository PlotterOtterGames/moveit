using System;
using System.Text;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// What one has won in Boks! (2026-12-25), kept as a line of text: up to three stars for every opponent of the ladder
    /// (<see cref="RingRoster.Opponents"/>): one for beating them, one for a knockout, one for never having been down. The next opponent
    /// comes once the one before is beaten; the fourth of each place is its boss and gives a belt. Somebody who keeps losing to the
    /// same one isn't told anything: that opponent gets a little easier each time (<see cref="Help"/>), until they are beaten.
    /// </summary>
    public sealed class RingProgress
    {
        public const int Places = 3, InPlace = 4;
        const string Version = "r1";

        readonly int[] _stars = new int[RingRoster.Opponents.Length], _lost = new int[RingRoster.Opponents.Length];

        /// <summary>A star's bit: beaten, knocked out, never down.</summary>
        public const int Won = 1, KnockedOut = 2, NeverDown = 4;

        public static int PlaceOf(int opponent) => Math.Min(Places - 1, opponent / InPlace);
        public static bool IsBoss(int opponent) => opponent % InPlace == InPlace - 1;

        public bool Beaten(int opponent) => _stars[opponent] != 0;
        public int StarsOf(int opponent) => Count(_stars[opponent]);
        public bool Has(int opponent, int star) => (_stars[opponent] & star) != 0;
        public int Losses(int opponent) => _lost[opponent];

        /// <summary>One may box them: the first, whoever comes after one that's beaten, and everybody beaten already.</summary>
        public bool Open(int opponent) => opponent == 0 || Beaten(opponent) || Beaten(opponent - 1);

        /// <summary>The first one not beaten yet (the last, once all are).</summary>
        public int Next
        {
            get
            {
                for (int i = 0; i < _stars.Length; i++) if (!Beaten(i)) return i;
                return _stars.Length - 1;
            }
        }

        public bool Belt(int place) => Beaten(place * InPlace + InPlace - 1);
        public bool Done => Beaten(_stars.Length - 1);

        public int Stars
        {
            get
            {
                int n = 0;
                foreach (int s in _stars) n += Count(s);
                return n;
            }
        }

        static int Count(int s) => (s & 1) + (s >> 1 & 1) + (s >> 2 & 1);

        /// <summary>The stars a bout just won gives (0 = it wasn't).</summary>
        public static int StarsFor(RingFight fight) =>
            fight.Winner != 0 ? 0 : Won | (fight.End == FightEnd.KnockOut ? KnockedOut : 0) | (fight.Fighters[0].Knockdowns == 0 ? NeverDown : 0);

        /// <summary>A bout against <paramref name="opponent"/> is over: the stars that are new.</summary>
        public int Took(int opponent, int stars)
        {
            if (stars == 0)
            {
                if (_lost[opponent] < 99) _lost[opponent]++;
                return 0;
            }
            int fresh = stars & ~_stars[opponent];
            _stars[opponent] |= stars;
            _lost[opponent] = 0;
            return fresh;
        }

        /// <summary>How much of an opponent is left after this many bouts lost to them in a row: what it takes to wear them down, and what
        /// their punches take.</summary>
        public static (float tough, float hurts) Help(int losses)
        {
            int n = Math.Max(0, losses);
            return (Math.Max(0.4f, (float)Math.Pow(0.86, n)), Math.Max(0.35f, (float)Math.Pow(0.84, n)));
        }

        /// <summary>The opponent as they box this one now.</summary>
        public CpuStyle Style(int opponent)
        {
            var s = RingRoster.Opponents[opponent].Clone();
            var (tough, hurts) = Help(_lost[opponent]);
            s.Tough *= tough;
            s.Hurts *= hurts;
            return s;
        }

        public string Save()
        {
            var sb = new StringBuilder(Version);
            for (int i = 0; i < _stars.Length; i++) sb.Append(i == 0 ? '|' : ',').Append(_stars[i]);
            for (int i = 0; i < _lost.Length; i++) sb.Append(i == 0 ? '|' : ',').Append(_lost[i]);
            return sb.ToString();
        }

        public static RingProgress Load(string text)
        {
            var p = new RingProgress();
            var parts = (text ?? "").Split('|');
            if (parts.Length < 3 || parts[0] != Version) return p;
            Read(parts[1], p._stars, 7);
            Read(parts[2], p._lost, 99);
            // (nobody is beaten before the one below them)
            for (int i = 1; i < p._stars.Length; i++) if (!p.Beaten(i - 1)) p._stars[i] = 0;
            return p;
        }

        static void Read(string list, int[] into, int most)
        {
            var parts = list.Split(',');
            for (int i = 0; i < into.Length && i < parts.Length; i++)
                if (int.TryParse(parts[i], out int v)) into[i] = Math.Min(most, Math.Max(0, v));
        }
    }
}
