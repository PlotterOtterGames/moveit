using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>A Showdown enemy's kind, after the enemies' table on Wii Sports Resort's disc (docs/wii-sword.md "Showdown"):
    /// the plain one-hit soldiers most of a stage is made of, the bigger ones that take two hits, the ones that hold a guard
    /// (Wii's stance-guard records: they hardly attack, they strike back when a cut bounces off their shield), the stage's boss
    /// (here the place's champion), and the breather's balloons.</summary>
    public enum EnemyKind
    {
        /// <summary>One cut. Chops and slashes (thrusts from the castle on).</summary>
        Soldier,
        /// <summary>Big and round: two cuts (one hard cut). Heavy chops.</summary>
        Brute,
        /// <summary>Long-legged: two cuts. Thrusts, and sweeps at the legs from the cove on (jump).</summary>
        Tall,
        /// <summary>Holds its shield flat over its head or upright in front: cut where it isn't (two hands break it); a cut
        /// into it bounces and it strikes straight back.</summary>
        Guard,
        /// <summary>The place's champion at the path's end: many cuts, its stance guard, its power attack.</summary>
        Boss,
    }

    /// <summary>
    /// Every number of one Showdown stage (2026-12-08): the path's four places are its stages (the lake, the cove, the castle,
    /// the clouds), each a few waves of enemies and the place's champion at the end. How strong the enemies are comes from the
    /// difficulty and the stage (<see cref="StrengthOf"/>), like <see cref="SwordLevel"/>'s climb; the rules' forgiveness
    /// (the defence window, how near a cut must come, whether the shield must be the right one) is the duel's own for the
    /// difficulty. Wii's Showdown enemies hold their swords back 25-55 frames on top of a slow draw (0.8-1.7 s in all) and
    /// never guard against a cut; ours are as slow and readable, slower still for a camera and a child.
    /// </summary>
    public sealed class ShowdownLevel
    {
        public SwordDifficulty Difficulty;
        /// <summary>The stage (0 = the lake .. 3 = the clouds).</summary>
        public int Stage;
        public float Strength;
        /// <summary>The boss: the place's champion (its moves, its power attack, its look).</summary>
        public OpponentProfile Boss;
        /// <summary>The waves, each its enemies in the order they come.</summary>
        public EnemyKind[][] Waves;

        // ------------------------------------------------------------------ the hero

        public int Hearts;
        /// <summary>The power (0 .. 1 = the super) a knocked-out enemy, a block, a dodge brings.</summary>
        public float PowerKnockOut, PowerBlock, PowerDodge, PowerHit;
        /// <summary>After a cut lands on the hero: no other cut lands for this long (s).</summary>
        public float Invulnerable = 1.1f;

        // ------------------------------------------------------------------ the enemies

        /// <summary>The wind-up (the tell) of an ordinary cut, a counter, a power attack (s): its body showing what comes.</summary>
        public float Tell, QuickTell, PowerTell;
        /// <summary>From the end of the wind-up to the blade arriving (s).</summary>
        public float StrikeTime;
        /// <summary>From stepping up to its first attack (s, a soldier's; each kind its own share, ±30 %): a player who cuts
        /// first knocks a soldier off before it swings.</summary>
        public float Patience;
        /// <summary>Between its attacks after the first (s).</summary>
        public float AttackGap;
        /// <summary>How long ago the hero it sees is (s); its aim follows the hero through this share of its wind-up; how far
        /// off its aim lands (m).</summary>
        public float Reaction, Track, AimError;
        /// <summary>Open after its cut (s); after one that met nothing (dodged); after one that went into the shield (Wii's
        /// recoil).</summary>
        public float Recover, Staggered, Recoil;
        /// <summary>A guard's (and the boss's) chance to strike straight back after a cut bounced off its shield; how long its
        /// shield stays in one place (s); the boss's share of the time with no shield up.</summary>
        public float CounterRate, GuardHold, BossOpen;
        /// <summary>The boss's cuts; the share of its attacks that are its power attack.</summary>
        public int BossLife;
        public float SpecialShare;
        /// <summary>Thrusts among the soldiers' cuts (the castle on); sweeps among the talls' (the cove on).</summary>
        public bool SoldierThrusts, TallSweeps;
        /// <summary>The share of enemies that step up already winding up (a charge: defend first).</summary>
        public float ChargeShare;
        /// <summary>A brute's share of the time with its shield down; a soldier's share of the time with it up (most are Wii's
        /// grunts in a plain stance; more hold their buckler up further along the path).</summary>
        public float BruteOpen, SoldierGuard;
        /// <summary>The hero's sword knocked back off a shield: no cut for this long (s; Wii's recoil, its stunned loop).</summary>
        public float HeroRecoil;
        /// <summary>The chance a cut landing in a brute's, a guard's, the boss's wind-up stops the attack (the soldiers' and the
        /// tall ones' always stops: they're Wii's grunts); else the cut lands and its own comes all the same.</summary>
        public float BruteStops, GuardStops, BossStops;

        // ------------------------------------------------------------------ the rules (the difficulty: the duel's)

        public float DefenceWindow, HitRadius, ClashWindow;
        public bool ShieldExact;

        // ------------------------------------------------------------------ the stage

        /// <summary>Balloons rising after each wave (a cut pops one: a heart back).</summary>
        public int Balloons;
        public float BreatherSeconds = 3.6f;
        /// <summary>The best combo that earns the stage's third star.</summary>
        public int ComboStar;
        /// <summary>Hearts that may be lost for the second star.</summary>
        public int HeartStar;

        public const float StartSeconds = 2.2f, BossInSeconds = 2.6f, ArriveSeconds = 0.75f, StepSeconds = 0.55f, FallSeconds = 2.4f;
        /// <summary>The hero's mark on the walkway (m along it, the place's middle 0), the engaged enemy this far in front of
        /// it, the ones waiting behind that one this far apart, at most this many on the walkway at once.</summary>
        public const float HeroZ = -1.45f, Gap = 1.8f, QueueGap = 0.78f;
        public const int OnWalkway = 4;

        static float Lerp(float a, float b, float t) => a + (b - a) * Mathf.Clamp01(t);

        /// <summary>Stage <paramref name="stage"/>'s strength at <paramref name="difficulty"/> (0 .. 1).</summary>
        public static float StrengthOf(SwordDifficulty difficulty, int stage)
        {
            float t = stage / (float)(Paths.Length - 1);
            return difficulty switch
            {
                SwordDifficulty.Easy => Lerp(0f, 0.3f, t),
                SwordDifficulty.Medium => Lerp(0.25f, 0.6f, t),
                _ => Lerp(0.5f, 0.9f, t),
            };
        }

        static EnemyKind S => EnemyKind.Soldier;
        static EnemyKind B => EnemyKind.Brute;
        static EnemyKind T => EnemyKind.Tall;
        static EnemyKind G => EnemyKind.Guard;

        /// <summary>
        /// The path: each place's waves (after Wii's stage table, shorter: Wii's 35-70 enemies a stage are cut down in a
        /// second each with a remote; a camera's cut takes longer). The lake teaches cutting and the shield; the cove adds the
        /// long-legged ones' sweeps (jump); the castle more shields (cut where it isn't); the clouds all of it.
        /// </summary>
        public static readonly EnemyKind[][][] Paths =
        {
            new[] { new[] { S, S, S }, new[] { S, S, B, S }, new[] { S, G, S, S, S }, new[] { S, B, S, G, S }, new[] { B, S, G, S, S } },
            new[] { new[] { S, S, T, S }, new[] { S, B, S, T, S }, new[] { G, S, S, T, S }, new[] { S, B, T, G, S }, new[] { T, S, G, S, B } },
            new[] { new[] { S, G, S, S }, new[] { B, S, G, T, S }, new[] { S, S, G, B, S, T }, new[] { G, T, S, G, B }, new[] { S, G, B, S, T, G } },
            new[] { new[] { S, T, B, S, G }, new[] { G, S, G, B, S }, new[] { S, T, S, G, B, S }, new[] { B, G, T, S, G }, new[] { T, G, B, S, G, S, B } },
        };

        /// <summary>Stage <paramref name="stage"/> at <paramref name="difficulty"/>.</summary>
        public static ShowdownLevel For(SwordDifficulty difficulty, int stage)
        {
            stage = Mathf.Clamp(stage, 0, Paths.Length - 1);
            float s = StrengthOf(difficulty, stage);
            var boss = SwordCampaign.Stages[stage].Opponents[SwordCampaign.FightsPerStage - 1];
            var l = new ShowdownLevel { Difficulty = difficulty, Stage = stage, Strength = s, Boss = boss, Waves = Paths[stage] };
            // the forgiveness of the rules: the duel's own at this difficulty
            var duel = SwordLevel.For(difficulty, boss, s);
            l.DefenceWindow = duel.DefenceWindow;
            l.HitRadius = duel.HitRadius;
            l.ClashWindow = duel.ClashWindow;
            l.ShieldExact = duel.ShieldExact;
            l.Hearts = difficulty switch { SwordDifficulty.Easy => 6, SwordDifficulty.Medium => 5, _ => 3 };
            l.Balloons = difficulty switch { SwordDifficulty.Easy => 3, SwordDifficulty.Medium => 2, _ => 1 };
            l.ComboStar = difficulty == SwordDifficulty.Hard ? 15 : 10;
            l.HeartStar = difficulty == SwordDifficulty.Easy ? 2 : 1;
            l.PowerKnockOut = Lerp(0.07f, 0.045f, s);
            l.PowerHit = 0.02f;
            l.PowerBlock = Lerp(0.08f, 0.05f, s);
            l.PowerDodge = Lerp(0.14f, 0.1f, s);
            // Wii's grunts: a slow draw and a long hold; ours a little longer still for the camera's lag
            l.Tell = Lerp(1.45f, 0.85f, s);
            l.QuickTell = Lerp(1.0f, 0.62f, s);
            l.PowerTell = Lerp(1.65f, 1.15f, s);
            l.StrikeTime = Lerp(0.26f, 0.18f, s);
            l.Patience = Lerp(1.5f, 0.7f, s);
            l.ChargeShare = Lerp(0.15f, 0.55f, s);
            l.BruteOpen = Lerp(0.45f, 0.25f, s);
            l.SoldierGuard = Lerp(0.15f, 0.7f, s);
            l.HeroRecoil = Lerp(0.5f, 0.65f, s);
            l.BruteStops = Lerp(0.55f, 0.1f, s);
            l.GuardStops = Lerp(0.65f, 0.2f, s);
            l.BossStops = Lerp(0.35f, 0.05f, s);
            l.AttackGap = Lerp(2.3f, 1.15f, s);
            l.Reaction = Lerp(0.42f, 0.2f, s);
            l.Track = Lerp(0.3f, 0.65f, s);
            l.AimError = Lerp(0.06f, 0.02f, s);
            l.Recover = Lerp(0.9f, 0.5f, s);
            l.Staggered = Lerp(1.25f, 0.75f, s);
            l.Recoil = Lerp(0.85f, 0.55f, s);
            l.CounterRate = Lerp(0.45f, 0.9f, s);
            l.GuardHold = Lerp(3.4f, 2.0f, s);
            l.BossOpen = Lerp(0.5f, 0.2f, s);
            l.BossLife = difficulty switch { SwordDifficulty.Easy => 6, SwordDifficulty.Medium => 8, _ => 10 } + stage;
            l.SpecialShare = Lerp(0.22f, 0.32f, s);
            l.SoldierThrusts = stage >= 2;
            l.TallSweeps = stage >= 1;
            return l;
        }

        /// <summary>How many cuts an enemy of <paramref name="kind"/> takes.</summary>
        public int LifeOf(EnemyKind kind) => kind switch
        {
            EnemyKind.Brute or EnemyKind.Tall => 2,
            EnemyKind.Boss => BossLife,
            _ => 1,
        };

        /// <summary>Its patience against a soldier's: a guard waits behind its shield, a tall one is quick to thrust.</summary>
        public static float PatienceOf(EnemyKind kind) => kind switch
        {
            EnemyKind.Brute => 1.1f,
            EnemyKind.Tall => 0.9f,
            EnemyKind.Guard => 1.8f,
            EnemyKind.Boss => 0.9f,
            _ => 1f,
        };

        /// <summary>The chance a cut landing in its wind-up stops the attack.</summary>
        public float StopsWindUp(EnemyKind kind) => kind switch
        {
            EnemyKind.Brute => BruteStops,
            EnemyKind.Guard => GuardStops,
            EnemyKind.Boss => BossStops,
            EnemyKind.Tall => 0.8f,
            _ => 1f,
        };

        /// <summary>How long its wind-up is against a soldier's (a brute is slower, a boss a little quicker).</summary>
        public static float TellOf(EnemyKind kind) => kind switch
        {
            EnemyKind.Brute => 1.12f,
            EnemyKind.Boss => 0.92f,
            _ => 1f,
        };

        /// <summary>Every enemy of the stage, the boss included.</summary>
        public int EnemyCount
        {
            get
            {
                int n = 1;
                foreach (var w in Waves) n += w.Length;
                return n;
            }
        }
    }
}
