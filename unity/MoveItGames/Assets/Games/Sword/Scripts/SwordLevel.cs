using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// Every number of one duel: how strong the opponent is (its place in the climb and the difficulty, then its own way
    /// of fighting) and how forgiving the rules are with the player (the difficulty), like Superboks!'s
    /// <c>BoxingLevel</c>: strength 0 = the gentlest (long tells, small pushes, an open guard), 1 = the strongest (short
    /// tells, combos, big pushes, defending and striking back). Distances are metres on the platform: the duel is a
    /// tug-of-war along it (<see cref="Duel.Line"/>), a cut that lands pushes its target back, past its edge it falls in
    /// (Wii Sports Resort's Swordplay).
    /// </summary>
    public sealed class SwordLevel
    {
        public SwordDifficulty Difficulty;
        public float Strength;
        /// <summary>The opponent (null in a duel between two players).</summary>
        public OpponentProfile Opponent;
        /// <summary>Two players drive the hero together (each one's cuts count: the opponent is pushed less by each).</summary>
        public bool Together;
        /// <summary>Two players against each other: no opponent's mind, the same pushes both ways.</summary>
        public bool Versus;

        // ------------------------------------------------------------------ the opponent

        /// <summary>Wind-up (the tell) of an ordinary cut, a thrust and a power attack (s): its body showing what comes.</summary>
        public float Tell, QuickTell, PowerTell;
        /// <summary>From the end of the wind-up to the blade arriving (s).</summary>
        public float StrikeTime;
        /// <summary>How far a plain cut of the opponent's pushes the hero (m), and the hero's (or the other player's) pushes
        /// it (m).</summary>
        public float PushOnHero, PushOnFoe;
        /// <summary>Open after its cut (s); after one that met nothing (staggered: cuts count more); dizzy.</summary>
        public float Recover, Staggered, DizzyTime;
        /// <summary>Chance a cut landing in its wind-up stops the attack.</summary>
        public float InterruptChance;
        /// <summary>Share of the time its guard is open while it waits; how long its guard stays the same (s).</summary>
        public float OpenShare, GuardHold;
        /// <summary>Share of its attacks that are power attacks (champions).</summary>
        public float SpecialShare;
        /// <summary>A magic ball's flight (s).</summary>
        public float BoltFlight;
        /// <summary>It hides behind its shield after this many cuts landed in a row.</summary>
        public int CoverAfter;

        // ------------------------------------------------------------------ its mind (Duel.Brain.cs)

        /// <summary>How long ago the hero it sees is (s).</summary>
        public float Reaction;
        /// <summary>How often it decides (s); the time between its attacks on average (s).</summary>
        public float ThinkInterval, AttackGap;
        /// <summary>How well it picks the cut for the opening it sees (0 = nearly at random, 1 = the best nearly always).</summary>
        public float Smart;
        /// <summary>Chance it blocks or sidesteps a hero cut its shield doesn't stop already; chance it strikes back after.</summary>
        public float DefendSkill, CounterRate;
        /// <summary>Chance a cut is followed by another.</summary>
        public float ComboChance;
        /// <summary>Its aim follows the hero through this share of its wind-up, then it's fixed: moving after that escapes.</summary>
        public float Track;
        /// <summary>How far off its aim lands, typically (m).</summary>
        public float AimError;

        // ------------------------------------------------------------------ after Wii Sports Resort's Swordplay (docs/wii-sword.md)

        /// <summary>Its rank among Wii's hundred computer duellists (99 the weakest .. 25), where its defence, its counters,
        /// its feints and its combos' persistence come from (<see cref="WiiSwordplay"/>).</summary>
        public float WiiRank;
        /// <summary>Chance a wind-up turns into the other cut at its commit (a feint: a chop's raised sword comes across, a
        /// slash comes down). Wii keeps feints for its top third, and here they're half as frequent: a camera's lag.</summary>
        public float FeintShare;
        /// <summary>Chance a combo goes on after one of its cuts was blocked; else the cutter recoils.</summary>
        public float RetryShare;
        /// <summary>A cut stopped by a shield leaves its cutter recoiling this long (s): Wii's sword knocked back, the
        /// blocker's moment to strike (a cut into a recoil counts as a counter).</summary>
        public float Recoil;
        /// <summary>How far the slowest cut pushes against a plain one (the hardest pushes 1.25): Wii pushes its target by the
        /// sword's own speed. The gentlest difficulty keeps a lazy swing nearly whole.</summary>
        public float SlowPush = 0.85f;

        // ------------------------------------------------------------------ the rules (the difficulty)

        /// <summary>A defence counts if shown at any moment this long (s) before the decision (just before the blade arrives).</summary>
        public float DefenceWindow;
        /// <summary>How close to its line a cut still hits (m): a smaller one is dodged by a smaller move.</summary>
        public float HitRadius;
        /// <summary>Share of a cut's push a shield that stops it still lets through (the blocker slides back).</summary>
        public float BlockPush;
        /// <summary>The shield must be held the right way (flat over the head for a chop, upright for a slash); else any
        /// raised shield stops every ordinary cut (the gentlest difficulty).</summary>
        public bool ShieldExact;
        /// <summary>Two blades meeting: a cut landing this close (s) to the other's arriving clashes with it.</summary>
        public float ClashWindow;
        /// <summary>Cuts landed in a row that make it dizzy.</summary>
        public int ComboToDizzy;
        /// <summary>Power (0 .. 1 = the super) a dodge, a block, a counter, a plain landed cut and a clash bring.</summary>
        public float PowerDodge, PowerBlock, PowerCounter, PowerHit, PowerClash;
        /// <summary>How far the super pushes (m).</summary>
        public float SuperPush;
        /// <summary>Blocks in a row (within <see cref="Duel.BreakWindow"/>) that knock a player's shield aside.</summary>
        public int BlocksToBreak = 3;

        public float RoundSeconds = 45f;
        public int RoundsToWin = 2;
        /// <summary>The platform's half length (m): its edges at ±this from its middle.</summary>
        public float Half = 3f;
        /// <summary>How far apart the two duellists stand (m).</summary>
        public float Gap = 1.8f;
        /// <summary>Sudden death (the clock ran out): the platform's ends fall away until each has this much behind it (m).</summary>
        public float SuddenRoom = 0.5f;
        public const float StartSeconds = 1.8f, FallSeconds = 2.8f, RestSeconds = 2.2f;

        static float Lerp(float a, float b, float t) => a + (b - a) * Mathf.Clamp01(t);

        /// <summary>Duel <paramref name="number"/>'s strength at <paramref name="difficulty"/> (0 .. 1).</summary>
        public static float StrengthOf(SwordDifficulty difficulty, int number)
        {
            float t = SwordCampaign.Fights <= 1 ? 0f : number / (float)(SwordCampaign.Fights - 1);
            return difficulty switch
            {
                SwordDifficulty.Easy => Lerp(0f, 0.45f, t),
                SwordDifficulty.Medium => Lerp(0.2f, 0.75f, t),
                _ => Lerp(0.45f, 1f, t),
            };
        }

        public static SwordLevel For(SwordDifficulty difficulty, int number, bool together = false) =>
            For(difficulty, SwordCampaign.Opponent(number), StrengthOf(difficulty, number), together);

        public static SwordLevel For(SwordDifficulty difficulty, OpponentProfile o, float s, bool together = false)
        {
            s = Mathf.Clamp01(s);
            var l = new SwordLevel { Difficulty = difficulty, Strength = s, Opponent = o, Together = together };
            l.Tell = Lerp(1.05f, 0.58f, s) * o.Tell;
            l.QuickTell = Lerp(0.8f, 0.45f, s) * o.Tell;
            l.PowerTell = Lerp(1.5f, 1.0f, s) * Mathf.Sqrt(o.Tell);
            l.StrikeTime = Lerp(0.26f, 0.16f, s);
            l.PushOnHero = Lerp(0.3f, 0.55f, s) * o.Power;
            // two players' cuts both count: each pushes less (they cut twice as often)
            l.PushOnFoe = Lerp(0.3f, 0.2f, s) / o.Weight * (o.Champion ? 0.92f : 1f) * (together ? 0.7f : 1f);
            l.Recover = Lerp(0.9f, 0.45f, s);
            l.Staggered = Lerp(1.25f, 0.7f, s);
            l.DizzyTime = Lerp(1.7f, 1.05f, s);
            l.InterruptChance = Lerp(0.5f, 0.05f, s);
            l.OpenShare = Mathf.Clamp(Lerp(0.4f, 0.1f, s) * o.OpenGuard, 0.05f, 0.9f);
            l.GuardHold = Lerp(3.4f, 2.0f, s);
            l.SpecialShare = o.Specials.Length == 0 ? 0f : Lerp(0.2f, 0.32f, s);
            l.BoltFlight = Lerp(1.35f, 0.95f, s);
            l.CoverAfter = o.CoverAfter > 0 ? o.CoverAfter : s < 0.3f ? 4 : 3;
            // its mind
            l.Reaction = Lerp(0.42f, 0.15f, s);
            l.ThinkInterval = Lerp(0.36f, 0.15f, s);
            l.AttackGap = Lerp(2.3f, 0.9f, s) / o.Aggression * (together ? 0.9f : 1f);
            l.Smart = Lerp(0.2f, 0.92f, s);
            // its defence, its counters, its feints and how it presses a combo: Wii's curves by rank
            l.WiiRank = WiiSwordplay.Rank(s);
            l.DefendSkill = Mathf.Clamp(WiiSwordplay.DefenseAt(l.WiiRank) * o.Defense, 0f, 0.75f);
            l.CounterRate = Mathf.Clamp(WiiSwordplay.CounterAt(l.WiiRank) * 0.75f * o.Counter, 0f, 0.85f);
            l.FeintShare = WiiSwordplay.FeintAt(l.WiiRank) * 0.5f * o.Feint;
            l.RetryShare = WiiSwordplay.RetryAt(l.WiiRank);
            l.Recoil = Lerp(0.85f, 0.5f, s);
            l.ComboChance = Mathf.Clamp(Lerp(0.05f, 0.38f, s) * o.Combo, 0f, 0.75f);
            l.Track = Lerp(0.3f, 0.72f, s);
            l.AimError = Lerp(0.06f, 0.015f, s);
            Rules(l, difficulty);
            l.SuperPush /= Mathf.Sqrt(o.Weight);
            return l;
        }

        /// <summary>Two players against each other at <paramref name="difficulty"/> (its rules: how exact the shield, the
        /// windows): the same pushes both ways.</summary>
        public static SwordLevel ForVersus(SwordDifficulty difficulty)
        {
            var l = new SwordLevel { Difficulty = difficulty, Strength = 0.5f, Versus = true };
            l.Tell = 0.8f;
            l.QuickTell = 0.6f;
            l.PowerTell = 1.2f;
            l.StrikeTime = 0.2f;
            l.PushOnHero = l.PushOnFoe = 0.28f;
            l.Staggered = 0.9f;
            l.Recoil = 0.6f;
            l.DizzyTime = 1.2f;
            Rules(l, difficulty);
            return l;
        }

        static void Rules(SwordLevel l, SwordDifficulty difficulty)
        {
            switch (difficulty)
            {
                case SwordDifficulty.Easy:
                    l.DefenceWindow = 0.3f;
                    l.HitRadius = 0.085f;
                    l.BlockPush = 0.12f;
                    l.ShieldExact = false;
                    l.ClashWindow = 0.14f;
                    l.ComboToDizzy = 4;
                    l.PowerDodge = 0.2f;
                    l.PowerBlock = 0.07f;
                    l.PowerCounter = 0.05f;
                    l.PowerHit = 0.015f;
                    l.PowerClash = 0.08f;
                    l.SuperPush = 1.0f;
                    l.RoundSeconds = 50f;
                    l.SlowPush = 0.95f;
                    break;
                case SwordDifficulty.Medium:
                    l.DefenceWindow = 0.2f;
                    l.HitRadius = 0.105f;
                    l.BlockPush = 0.2f;
                    l.ShieldExact = true;
                    l.ClashWindow = 0.09f;
                    l.ComboToDizzy = 5;
                    l.PowerDodge = 0.16f;
                    l.PowerBlock = 0.05f;
                    l.PowerCounter = 0.04f;
                    l.PowerHit = 0.01f;
                    l.PowerClash = 0.06f;
                    l.SuperPush = 0.9f;
                    l.RoundSeconds = 45f;
                    l.SlowPush = 0.85f;
                    break;
                default:
                    l.DefenceWindow = 0.12f;
                    l.HitRadius = 0.125f;
                    l.BlockPush = 0.25f;
                    l.ShieldExact = true;
                    l.ClashWindow = 0.07f;
                    l.ComboToDizzy = 6;
                    l.PowerDodge = 0.13f;
                    l.PowerBlock = 0.04f;
                    l.PowerCounter = 0.035f;
                    l.PowerHit = 0.008f;
                    l.PowerClash = 0.05f;
                    l.SuperPush = 0.8f;
                    l.RoundSeconds = 45f;
                    l.SlowPush = 0.8f;
                    break;
            }
        }

        /// <summary>The wind-up of <paramref name="cut"/>.</summary>
        public float TellFor(Cut cut) => cut switch
        {
            Cut.Thrust => QuickTell,
            Cut.Sweep => Tell * 1.08f,
            Cut.Bolt => PowerTell * 0.75f,
            _ when SwordCampaign.IsPower(cut) => PowerTell,
            _ => Tell,
        };

        /// <summary>How much more than a plain chop a cut pushes (its kind).</summary>
        public static float PushOf(Cut cut) => cut switch
        {
            Cut.Slash => 0.95f,
            Cut.Cleave => 1.25f,
            Cut.Thrust => 0.9f,
            Cut.Sweep => 1.05f,
            Cut.Smash => 1.8f,
            Cut.Spin => 1.6f,
            Cut.Lunge => 1.7f,
            Cut.Bolt => 1.25f,
            Cut.Fire => 1.7f,
            _ => 1f,
        };

        /// <summary>A player's cut swung harder pushes more (Wii pushes by the sword's own speed): from <see cref="SlowPush"/>
        /// for a swing seen at 3 torso lengths a second up to 1.25 for one at 9.</summary>
        public float SpeedBonus(float speed) => SlowPush + (1.25f - SlowPush) * Mathf.Clamp01((speed - 3f) / 6f);

        /// <summary>A cut's class by how fast the camera saw it (torso lengths a second), after Wii's three hit classes (its
        /// sword speeds under 8, under 13, above: the same 1 : 1.6 step here).</summary>
        public const float SmallBelow = 4f, BigFrom = 6.5f;

        public static HitClass ClassOf(float speed) => speed < SmallBelow ? HitClass.Small : speed < BigFrom ? HitClass.Medium : HitClass.Big;

        /// <summary>How long a cut of class <paramref name="c"/> makes its target flinch (s): Wii's biggest class adds a
        /// quarter second (its 15 frames) and knocks the body round.</summary>
        public static float HurtOf(HitClass c) => c switch { HitClass.Small => 0.25f, HitClass.Big => 0.6f, _ => 0.35f };
    }

    /// <summary>How hard a cut landed (Wii Sports Resort's three hit classes: each its own flinch, sound, spark and shake).</summary>
    public enum HitClass { Small, Medium, Big }
}
