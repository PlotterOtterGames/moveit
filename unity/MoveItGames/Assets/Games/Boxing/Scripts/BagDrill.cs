using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// The sandbag (docs/wii-boxing.md: Wii's bag swings with every punch and, at the end, flies off its chain, hits the
    /// wall and the floor): punch it as often and as hard as you can for half a minute.
    /// <list type="bullet">
    /// <item>A punch's points are Wii's punch table's: its kind (a hook or an uppercut half again a straight) times how
    /// hard (the camera's speed of the fist: 6 points for the slowest straight a camera reads, 14 for a hard one; a hook
    /// or an uppercut 9 .. 21).</item>
    /// <item>Punches that come quickly one after another build a combo (each within <see cref="ComboGap"/> of the last):
    /// every punch in a row adds a tenth, up to double.</item>
    /// <item>The view swings the bag by each punch's power and side; when the whistle goes it flies off its chain as far
    /// as the score sends it.</item>
    /// </list>
    /// </summary>
    public sealed class BagDrill : Drill
    {
        public const float Seconds = 30f;
        /// <summary>Punches in a row: each within this long (s) of the one before.</summary>
        public const float ComboGap = 0.9f;
        /// <summary>The combo's bonus a punch in a row, and the most it reaches (×2).</summary>
        public const float ComboStep = 0.1f;
        public const int ComboMax = 10;
        /// <summary>One hand can't punch twice within this (s): the keys held down, a glitch.</summary>
        public const float SameHand = 0.12f;

        public int Punches { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        /// <summary>The hardest punch's points.</summary>
        public int Hardest { get; private set; }
        readonly double[] _lastHand = { double.NegativeInfinity, double.NegativeInfinity };
        double _last = double.NegativeInfinity;

        public BagDrill(int seed) : base(DrillKind.Bag, Seconds, seed) { }

        protected override void Run(float dt) { }

        /// <summary>How hard a punch seen at <paramref name="speed"/> (torso lengths a second) was, 0 .. 1 (as
        /// <see cref="BoxingLevel.PunchDamage"/>: from 2.2, the slowest the camera reads, to 6).</summary>
        public static float Hardness(float speed) => Mathf.Clamp01((speed - 2.2f) / 3.8f);

        /// <summary>A punch's points before the combo.</summary>
        public static int PointsOf(Blow blow, float speed) =>
            Mathf.RoundToInt((blow == Blow.Straight ? 1f : 1.5f) * (6f + 8f * Hardness(speed)));

        protected override void Punched(double time, bool right, Blow blow, bool body, float speed)
        {
            int h = right ? 1 : 0;
            if (time - _lastHand[h] < SameHand) return;
            _lastHand[h] = time;
            Combo = time - _last <= ComboGap ? Combo + 1 : 1;
            _last = time;
            BestCombo = Mathf.Max(BestCombo, Combo);
            float mult = 1f + ComboStep * Mathf.Min(Combo - 1, ComboMax);
            int points = Mathf.RoundToInt(PointsOf(blow, speed) * mult);
            Punches++;
            Score += points;
            Hardest = Mathf.Max(Hardest, PointsOf(blow, speed));
            Later(Bout.PunchTravel(blow), new DrillEvent
            {
                Kind = DrillEventKind.BagHit, Right = right, Blow = blow, Body = body, Points = points, Combo = Combo, Power = Hardness(speed),
            });
        }
    }
}
