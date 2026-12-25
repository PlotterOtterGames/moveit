using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>Two people boxing one bout after another (2026-12-25): how many each has won, and what whoever is behind gets for it, without
    /// a word: their next bout takes a little more to knock out and hits a little harder, a step for every bout of the difference. A
    /// parent and a child come closer from bout to bout; two alike never notice.</summary>
    public sealed class RingSeries
    {
        public readonly int[] Won = new int[2];
        public const float Step = 1.07f;
        public const int Most = 7;

        public void Took(int winner) { if (winner >= 0) Won[winner]++; }

        public float Help(int player) => Mathf.Pow(Step, Mathf.Clamp(Won[1 - player] - Won[player], 0, Most));

        public void Ready(RingFight fight)
        {
            for (int i = 0; i < 2; i++) fight.Fighters[i].Tough = fight.Fighters[i].Hurts = Help(i);
        }
    }

    /// <summary>
    /// What a small person beside the ring shows somebody in their first bouts, one move at a time until they have done it: punch, keep the
    /// gloves before the face, get out of the way. Later only the punch that gets past the guard one keeps hitting. Never a word.
    /// </summary>
    public sealed class RingLessons
    {
        public enum Move { None, Jab, Guard, Lean, Hook, Body, Upper }

        readonly int[] _done = new int[4];
        int _wasted;
        float _hint;
        Move _hintIs;
        static readonly int[] Needs = { 0, 4, 2, 2 };

        /// <summary>What has been learnt, a bit a lesson (kept between visits).</summary>
        public int Known { get; private set; }

        public RingLessons(int known) { Known = known; }

        public Move Now
        {
            get
            {
                if (_hint > 0f) return _hintIs;
                for (int i = 1; i <= 3; i++) if ((Known & 1 << i) == 0) return (Move)i;
                return Move.None;
            }
        }

        void Did(Move m)
        {
            int i = (int)m;
            if ((Known & 1 << i) == 0 && ++_done[i] >= Needs[i]) Known |= 1 << i;
        }

        /// <summary>Something happened to player <paramref name="me"/>; <paramref name="guard"/>: how the other holds their gloves now.</summary>
        public void On(in FightEvent e, int me, GuardShape guard, bool closed)
        {
            bool mine = e.Fighter == me;
            if (e.Kind == FightEventKind.Thrown && mine) Did(Move.Jab);
            else if (e.Kind == FightEventKind.Blocked && !mine) Did(Move.Guard);
            else if (e.Kind == FightEventKind.Missed && !mine && !e.Stopped) Did(Move.Lean);
            else if (e.Kind == FightEventKind.Landed && mine) { _wasted = 0; _hint = 0f; }
            else if (e.Kind == FightEventKind.Blocked && mine && ++_wasted >= 4)
            {
                _wasted = 0;
                _hint = 3.5f;
                _hintIs = closed ? Move.Upper : guard switch { GuardShape.Front => Move.Hook, GuardShape.Cheeks => Move.Body, _ => Move.Jab };
            }
        }

        public void Step(float dt) => _hint = Mathf.Max(0f, _hint - dt);
    }
}
