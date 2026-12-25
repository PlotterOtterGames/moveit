using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>What a hit looks like, by how big it was.</summary>
    public readonly struct HitLook
    {
        /// <summary>The burst's radius (metres), its spikes, the streaks and sparks flying out of it, the sweat drops off the one
        /// hit.</summary>
        public readonly float Burst;
        public readonly int Spikes, Streaks, Sparks, Drops;
        /// <summary>A ring running out from it (metres, 0 = none).</summary>
        public readonly float Ring;
        /// <summary>The view's shake (metres).</summary>
        public readonly float Shake;

        public HitLook(float burst, int spikes, int streaks, int sparks, int drops, float ring, float shake)
        {
            Burst = burst; Spikes = spikes; Streaks = streaks; Sparks = sparks; Drops = drops; Ring = ring; Shake = shake;
        }
    }

    /// <summary>
    /// How a punch feels, in numbers (2026-12-16): Wii Sports Boxing's effects, read from its effect file (how many, how long)
    /// and photographed frame by frame in Dolphin (how big, where), docs/wii-boxing.md "The punch's feel". Everything here is
    /// only seen and heard: the rules (<see cref="RingRules"/>) don't know it. Times are in the bout's own seconds, so a slow
    /// moment holds the effects in the air as Wii's does.
    /// </summary>
    public static class RingFeel
    {
        const float Frame = RingRules.Frame;

        // ---- a hit (Wii: one star 7 frames, 5 / 6 / 8 streaks 7 frames, 4 / 14 / 15 sparks 8 frames, the big one's ring 16,
        // ~10 sweat drops 40 ± 35 % frames)
        public const float BurstLife = 8 * Frame, StreakLife = 9 * Frame, SparkLife = 14 * Frame, RingLife = 11 * Frame,
            DropLife = 40 * Frame, DropVaries = 0.35f;

        /// <summary>Small to big: under a head, a head, three heads (Wii's light straight, full straight, hook). A straight on its
        /// own is always a small hit, but a hard one bursts bigger than a touch (Wii's too); and within each size the harder the
        /// bigger (a tap hardly shows).</summary>
        public static HitLook Of(HitClass size, bool body, float damage)
        {
            float hard = Mathf.Clamp01(damage / 5f), mid = Mathf.InverseLerp(RingRules.SmallTo, RingRules.BigFrom, damage),
                big = Mathf.InverseLerp(RingRules.BigFrom, 15f, damage);
            var look = size switch
            {
                HitClass.Small => new HitLook(Mathf.Lerp(0.13f, 0.34f, hard), 9, 3 + (int)(2 * hard), 2 + (int)(7 * hard), (int)(9 * hard), 0f, 0.007f * hard),
                HitClass.Medium => new HitLook(Mathf.Lerp(0.35f, 0.46f, mid), 11, 6, 9 + (int)(3 * mid), 9 + (int)(2 * mid), 0f, Mathf.Lerp(0.008f, 0.013f, mid)),
                HitClass.Big => new HitLook(Mathf.Lerp(0.52f, 0.66f, big), 14, 8, 13 + (int)(5 * big), 12 + (int)(5 * big), Mathf.Lerp(0.5f, 0.75f, big), Mathf.Lerp(0.016f, 0.029f, big)),
                _ => new HitLook(0.7f, 16, 12, 22, 20, 0.85f, 0.035f),
            };
            // a body blow: duller, no sweat off the face
            return body ? new HitLook(look.Burst * 0.92f, look.Spikes, look.Streaks, look.Sparks / 2, 0, look.Ring * 0.8f, look.Shake) : look;
        }

        /// <summary>The knockdown punch, whatever it was.</summary>
        public static readonly HitLook Knockdown = new HitLook(0.6f, 16, 12, 18, 18, 0.8f, 0.045f);

        // ---- a block (Wii: a pale green ring that pops out with little dashes, 7 frames, smaller than any hit's burst)
        public const float BlockLife = 8 * Frame, BlockRing = 0.23f;
        public const int BlockDashes = 10;

        // ---- colours (ours, 2026-12-25: sunny, whoever is hit; coral on the person's own; a block is cool)
        public static readonly Color OnThem = new Color(1f, 0.80f, 0.24f), OnYou = new Color(1f, 0.47f, 0.38f),
            OnCounter = new Color(1f, 0.60f, 0.08f), OnBlock = new Color(0.80f, 0.92f, 1f), Sweat = new Color(0.88f, 0.96f, 1f);

        public static Color ColourOf(int hitFighter, bool counter) => hitFighter == 0 ? OnYou : counter ? OnCounter : OnThem;

        // ---- the head: it turns away from the punch (Wii: a straight ~50 degrees, a hook ~70 and over onto its side)
        /// <summary>How quickly a hit turns the head, and how long it takes to turn back.</summary>
        public const float TurnRise = 28f, TurnHold = 0.16f, TurnFades = 0.2f;

        /// <summary>Where a landed punch turns the head of the one it hit (degrees, its own frame: x = down, y = to its right,
        /// z = over to its left), as Unity's Euler angles.</summary>
        public static Vector3 HeadTurn(PunchKind punch, int side, bool body, float damage)
        {
            float d = Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(damage / 9f));
            // into the belly it folds over the glove, at the ribs over to that side, up under them it's jolted up
            if (body)
                return punch switch
                {
                    PunchKind.Hook => new Vector3(16f, side * -14f, side * 30f) * d,
                    PunchKind.Uppercut => new Vector3(38f, side * 6f, 0f) * d,
                    _ => new Vector3(28f, side * 8f, 0f) * d,
                };
            return punch switch
            {
                PunchKind.Hook => new Vector3(-6f, side * 72f, side * -42f) * d,
                PunchKind.Uppercut => new Vector3(-58f, side * 14f, 0f) * d,
                _ => new Vector3(-16f, side * 48f, side * -12f) * d,
            };
        }

        /// <summary>How long the face shows it (bout seconds).</summary>
        public static float HurtSeconds(HitClass size) => size switch
        {
            HitClass.Small => 0.3f, HitClass.Medium => 0.42f, HitClass.Big => 0.6f, _ => 0.8f,
        };

        // ---- a glove: drawn out as it flies, flattened on what it hits, wobbling back
        public const float SquashFades = 0.11f, SquashSwing = 26f;
        /// <summary>The share of its length a glove loses as it lands.</summary>
        public static float Squash(HitClass size) => size switch
        {
            HitClass.Small => 0.2f, HitClass.Medium => 0.3f, HitClass.Big => 0.42f, _ => 0.48f,
        };
        public const float SquashOnBlock = 0.28f;
        /// <summary>How much longer a glove is drawn per metre a second over <see cref="TrailFrom"/>, and at most.</summary>
        public const float Stretch = 0.035f, MostStretch = 0.22f;

        // ---- its trail (Wii: a wisp in the glove's colour behind every thrown glove, each piece of it gone after 7-8 frames)
        public const float TrailLife = 9 * Frame, TrailFrom = 2.2f, TrailFull = 5f, TrailWidth = 0.17f;
        /// <summary>A swing's or an uppercut's stays this much longer and is this much wider: its whole way round shows (ours: Wii's
        /// hook is twice as slow).</summary>
        public const float TrailLonger = 1.1f, TrailWider = 0.45f;

        // ---- being hit (Wii: orange lines in from the screen's edges, drawing back over 24 frames; your own boxer turns solid
        // for ~0.6 s; the view rolls over and comes back)
        public const float LinesLife = 24 * Frame, SolidHold = 0.22f, SolidFades = 0.35f, SolidAlpha = 0.92f;
        public const int Lines = 34;

        /// <summary>How far in from the screen's edges the longest lines reach (0..1 of the way to the middle).</summary>
        public static float LinesReach(HitClass size) => size switch
        {
            HitClass.Small => 0.4f, HitClass.Medium => 0.5f, HitClass.Big => 0.62f, _ => 0.72f,
        };

        /// <summary>How far the view rolls (degrees) for a hit on the person.</summary>
        public static float Roll(HitClass size, PunchKind punch) => (size switch
        {
            HitClass.Small => 4.5f, HitClass.Medium => 7f, HitClass.Big => 10f, _ => 12f,
        }) * (punch == PunchKind.Hook ? 1.2f : 1f);

        // ---- rocked: from here the next knockdown is close to a knockout (Wii: the count = 2 x (4 x stagger + knockdowns))
        public const float DizzyFrom = 0.7f;
    }
}
