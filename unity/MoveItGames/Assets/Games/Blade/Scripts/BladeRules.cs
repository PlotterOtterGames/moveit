using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// Every number of Dueli!'s duel. Wii's (Wii Sports Resort's Swordplay Duel, run in Dolphin and read from its code on
    /// 2026-12-16: docs/wii-sword.md "Running the duel in Dolphin") are marked so, converted from its decimetres and 60 Hz
    /// frames; the rest are ours (a camera reads a body, not a remote), marked so too. Metres, seconds, degrees.
    /// </summary>
    public static class BladeRules
    {
        /// <summary>The duel steps in Wii's frames.</summary>
        public const float Frame = 1f / 60f;

        // ---- the field (ours, 2026-12-25: a way between two old trees instead of Wii's round platform over the sea; nobody falls)

        /// <summary>Where the two start: this far either side of the middle (Wii's: 2.28 m), each before a tree of their own.</summary>
        public const float StartOffset = 2.28f;
        /// <summary>A duellist driven back this far from the middle has its back against its tree; the tree's own middle.</summary>
        public const float BackAt = 4.6f, TreeAt = 5.35f;
        /// <summary>This near its tree a duellist is cornered: the next hit knocks the sword out of its hand, and the round is the other's.</summary>
        public const float Corner = 0.95f;
        /// <summary>How far beside the way they step at most, and before the tree; how fast they come back to its middle.</summary>
        public const float Side = 0.85f, SideAtTree = 0.18f, SideBack = 0.35f;

        // ---- moving (Wii's, measured)

        /// <summary>How far apart duellists hover: out of reach (Wii's: 1.9-2.1 m).</summary>
        public const float HoverGap = 1.95f;
        /// <summary>Walking (Wii's: ~0.2 dm a frame after a push). A pushed duellist walks back in this share of its push
        /// (Wii's: 0.4 m of 0.76); the gap is mended only once it's this far off the hover gap (ours).</summary>
        public const float WalkSpeed = 1.2f, WalkBackShare = 0.5f, HoverBandIn = 0.25f, HoverBandOut = 0.35f;
        /// <summary>A cut carries its duellist this far toward the other at most (Wii's: 19 dm -> 6 dm, 13 dm, in 8 frames),
        /// to this gap at the closest.</summary>
        public const float LungeMax = 1.4f, LungeGap = 0.65f, LungeSeconds = 0.13f;
        /// <summary>A person's cut is known only once their arm is half through it and the camera's picture has come and gone: theirs
        /// meets the other this soon (ours, 2026-12-23: with Wii's 0.13 s it landed after the arm had stopped).</summary>
        public const float PersonLungeSeconds = 0.08f;
        /// <summary>A cut that comes while its duellist is still busy with the last one waits this long for its turn (ours: a second
        /// quick swing was lost).</summary>
        public const float CutWaits = 0.45f;
        /// <summary>After its cut a duellist slides back to the hover gap in about this long (Wii's: ~45 frames), and cuts
        /// again only once it's this far through (ours: Wii's needs its sword back; a quicker one let nonstop swinging keep the
        /// other hurt).</summary>
        public const float ReturnSeconds = 0.75f, ReturnBeforeCut = 0.35f;
        /// <summary>A cut reaches the other only from this close (Wii's: a 1 m blade from a hand 0.3-0.5 m in front of a body
        /// ~0.2 m deep: ~1.3 m).</summary>
        public const float Reach = 1.3f;

        // ---- the blade (Wii's, read)

        /// <summary>The blade from the hand, the pommel behind it (Wii's: 10 dm and 2 dm, a capsule 3 cm thick).</summary>
        public const float BladeLength = 1f, PommelLength = 0.2f, BladeThickness = 0.03f;

        // ---- hits (Wii's, read and measured)

        /// <summary>A cut's class from its speed in Wii's own measure, the blade's turn in degrees a 60 Hz frame: under 8 light,
        /// under 13 medium, from 13 heavy.</summary>
        public const float MediumFrom = 8f, HeavyFrom = 13f;
        /// <summary>A hit pushes its target along the cut by 0.15 × the speed in dm a frame at first (Wii's): a medium one
        /// (12.7) threw the player 2 dm in its first frame and ~0.7 m in all. Ours: that as metres per unit of speed, spent with
        /// this time constant.</summary>
        public const float PushPerSpeed = 0.055f, PushSeconds = 0.1f;
        /// <summary>Even the lightest hit moves its target this much; a hit on one who's open (recoiling, winding up, walking
        /// back) throws it this much further (ours: Wii's heaviest hits knock their target aside).</summary>
        public const float MinPush = 0.3f, CounterPush = 1.5f;
        /// <summary>How much of a push goes the way the blade went across (the rest straight back from the attacker): Wii
        /// pushes along the blade's own motion, which with its dash is forward and across (ours: the share, small: the way
        /// leads to the tree).</summary>
        public const float PushAcross = 0.28f;
        /// <summary>A hit duellist can't guard or cut for this long by class (Wii's: a flinch, a flinch and 15 frames, a knock
        /// aside and 15 frames; ours: the seconds).</summary>
        public static readonly float[] HurtSeconds = { 0f, 0.2f, 0.35f, 0.6f };

        // ---- the guard (Wii's, read and measured)

        /// <summary>A guard stops a cut whose way crosses its blade by more than this (degrees): Wii's test is the guard within
        /// 50 degrees of the cut's turning axis, which is square to its way.</summary>
        public const float GuardCrossing = 40f;
        /// <summary>A blocked cutter's sword bounces back and it's open (Wii's clips: 14 frames knocked back, a slide of up to
        /// 30, a stunned loop, 18 to recover; a cut 15 frames after the block landed. Ours: the seconds).</summary>
        public const float RecoilSeconds = 1f;
        /// <summary>A blocked cut still pushes the blocker this much (Wii's: 0.6-1.2 dm).</summary>
        public const float BlockPush = 0.08f;
        /// <summary>Two cuts that meet (both cutting into each other within this) clash: both bounce (Wii has a sword-on-sword
        /// hit, `WS2_swf_hit_sword01`; ours: the window and the bounce).</summary>
        public const float ClashWindow = 0.12f, ClashSeconds = 0.35f;
        /// <summary>A recoiling duellist may raise its guard again from this far into its recoil (Wii's: the strong computers'
        /// "stagger defence", a guard chosen while staggered, 0.3-0.8 of the time by rank; ours: when, and that a person can too).</summary>
        public const float StaggerGuardAfter = 0.85f;
        /// <summary>A sword held without the guard stops nothing, at any angle (Wii's, measured 2026-12-17: Ryan's slash hit a
        /// player holding the blade upright, the line that blocks it with B held). Only the guard blocks.</summary>
        public const bool HeldSwordBlocks = false;

        // ---- the computer watching the other's sword (Wii's, read and measured 2026-12-17)

        /// <summary>A computer's guard that follows the other's sword lies across the line the sword is held in (Wii's: its
        /// guard turned to within ~20 degrees of square to the player's blade in 6-9 frames); it turns this fast (degrees a
        /// second; Wii's ~8 a frame at first) after seeing it this late (ours: a camera's sword is read late, its own eyes on
        /// top).</summary>
        public const float GuardTurnRate = 480f;

        // ---- rounds (Wii's, read)

        /// <summary>A round lasts this long (Wii's: 45 s). Then it goes to whoever has driven the other back by at least
        /// <see cref="Ground"/> (how far the middle between them has moved); nearer than that, the next hit decides (ours). First to
        /// two rounds.</summary>
        public const float RoundSeconds = 45f, Ground = 0.35f;
        public const int RoundsToWin = 2, Rounds = 3;
        /// <summary>The pause before a round starts and after it ends (ours).</summary>
        public const float ReadySeconds = 1.6f, AfterSeconds = 2.2f;
        /// <summary>The sword flies this long before the round is over (ours).</summary>
        public const float DisarmSeconds = 1f;

        /// <summary>A cut's class (1 light, 2 medium, 3 heavy) from its speed in Wii's measure.</summary>
        public static int ClassOf(float speed) => speed >= HeavyFrom ? 3 : speed >= MediumFrom ? 2 : 1;

        /// <summary>Does a guard whose blade lies at <paramref name="guardAngle"/> stop a cut going <paramref name="cutWay"/>?
        /// Both in the guard holder's own view (x its right, y up; the guard's angle 0 = level, 90 = upright, folded to 0..180).
        /// The cut is stopped if its way crosses the blade by more than <see cref="GuardCrossing"/>.</summary>
        public static bool Stops(float guardAngle, Vector2 cutWay)
        {
            if (cutWay.sqrMagnitude < 1e-6f) return true;
            float way = Mathf.Atan2(cutWay.y, cutWay.x) * Mathf.Rad2Deg;
            return Crossing(guardAngle, way) > GuardCrossing;
        }

        /// <summary>The angle (0..90) between two lines given by their angles in degrees.</summary>
        public static float Crossing(float a, float b)
        {
            float d = Mathf.Abs(Mathf.Repeat(a - b, 180f));
            return d > 90f ? 180f - d : d;
        }

        /// <summary>A way in one duellist's view as the other sees it: they face each other, so its right is the other's
        /// left.</summary>
        public static Vector2 AsOtherSees(Vector2 way) => new Vector2(-way.x, way.y);

        /// <summary>A guard's angle as the other sees it.</summary>
        public static float AsOtherSees(float angle) => Mathf.Repeat(180f - angle, 180f);
    }
}
