using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>Wii Sports Boxing's six punch kinds, in its own order (its table at 0x803CA740; docs/wii-boxing.md
    /// "Review and re-study").</summary>
    public enum PunchKind
    {
        /// <summary>The weaker hand's straight when it isn't part of a combo: half a straight's damage.</summary>
        Jab,
        /// <summary>A fist held high or at the chest, jolted. On its own it counts half; right after the other hand's punch
        /// landed (a combo) in full, whichever hand throws it.</summary>
        Straight,
        /// <summary>A normal jolt from a glove held low at the waist: goes in under every guard, weak.</summary>
        BodyJab,
        /// <summary>A big jolt from a glove held low: slow, no guard stops it, lands on the body.</summary>
        Uppercut,
        /// <summary>A big jolt from a glove held high: slow, swings out and round to its side.</summary>
        Hook,
        /// <summary>A punch that can't hurt (Wii's sixth kind: unused here, kept for the table).</summary>
        Dead,
    }

    /// <summary>What the controller (here: the hand) did, as Wii's recogniser reads it: a jolt over its recent average
    /// (Wii: more than 0.4 g), or a big one (more than 1.6 g: always a full-strength punch).</summary>
    public enum Jolt { Normal, Big }

    /// <summary>A glove's punch: ready where its hand is held, on its way (there is no wind-up: Wii's punch leaves at once,
    /// slower when weaker), on what it hit, coming back.</summary>
    public enum PunchState { Ready, Out, OnTarget, Back }

    public enum HitClass { Small, Medium, Big, Counter }

    public enum FighterState { Boxing, Down, KnockedOut }

    /// <summary>How the computer holds its gloves, each with its own hole (ours; the rules are Wii's: a glove stops what meets
    /// it, a hook on the side it comes round): before the face (a hook goes round them, the body is open), at the cheeks (a
    /// straight goes between them, the body is open), low before the belly (the face is open), at the ribs (against swings at the
    /// body: the face is open, and a straight goes in between).</summary>
    public enum GuardShape { Front, Cheeks, Low, Ribs }

    /// <summary>The game slowed down for a moment (Wii's presets at 0x803CA120): to this share of its speed, easing in, held,
    /// easing out (frames).</summary>
    public readonly struct SlowMoment
    {
        public readonly float To;
        public readonly int In, Hold, Out;
        public SlowMoment(float to, int @in, int hold, int @out) { To = to; In = @in; Hold = hold; Out = @out; }
        public int Frames => In + Hold + Out;

        /// <summary>The speed after <paramref name="frame"/> frames.</summary>
        public float At(int frame) =>
            frame < In ? Mathf.Lerp(1f, To, (frame + 1f) / In)
            : frame < In + Hold ? To
            : Mathf.Lerp(To, 1f, (frame - In - Hold + 1f) / Mathf.Max(1, Out));
    }

    /// <summary>One kind's row of Wii's punch table (the columns the rules here use), and how its glove flies.</summary>
    public readonly struct KindInfo
    {
        /// <summary>Damage at full strength, landing square (Wii: 5, 10, 6, 15, 15, 0).</summary>
        public readonly float Damage;
        /// <summary>The glove's speed out, a share of a straight's (Wii: 1, 1, 0.8, 0.5, 0.5, 0.3).</summary>
        public readonly float Out;
        /// <summary>Its speed back (Wii: 1.5, 1, 1.3, 0.7, 0.6, 0.3).</summary>
        public readonly float Back;
        /// <summary>How long the glove stays on its target divides by this (Wii: 5, 1, 1, 0.5, 0.8, 1).</summary>
        public readonly float Hold;
        /// <summary>How late it gets going: the share of its way after a share u of its time is u to this power (fitted on
        /// the gloves' places recorded in Dolphin: a straight creeps, then snaps; a body jab goes evenly).</summary>
        public readonly float Snap;

        public KindInfo(float damage, float @out, float back, float hold, float snap)
        {
            Damage = damage; Out = @out; Back = back; Hold = hold; Snap = snap;
        }
    }

    /// <summary>
    /// Every number of a bout, in metres and seconds. Wii's own where they were read from its code or measured in Dolphin
    /// (docs/wii-boxing.md "Review and re-study (2026-12-15)"); ours, and marked so, for the bodies' sizes (Wii's boxers are
    /// Miis: their heads stand ~2 m apart, ours 1.1: lengths ahead are Wii's x 0.06 m a decimetre).
    /// </summary>
    public static class RingRules
    {
        // ---- the clock (Wii: a 60 Hz game, the gloves' physics in 8 sub-steps a frame)
        public const float FrameRate = 60f;
        public const float Frame = 1f / FrameRate;
        public const int SubSteps = 8;

        // ---- the punch table (0x803CA740)
        public static readonly KindInfo[] Kinds =
        {
            new KindInfo(5f, 1f, 1.5f, 5f, 3f),        // jab
            new KindInfo(10f, 1f, 1f, 1f, 3f),         // straight
            new KindInfo(6f, 0.8f, 1.3f, 1f, 1.4f),    // body jab
            new KindInfo(15f, 0.5f, 0.7f, 0.5f, 2.7f), // uppercut
            new KindInfo(15f, 0.5f, 0.6f, 0.8f, 2.4f), // hook
            new KindInfo(0f, 0.3f, 0.3f, 1f, 1f),      // dead
        };

        public static KindInfo Of(PunchKind kind) => Kinds[(int)kind];

        // ---- a punch's time
        /// <summary>A full-strength straight goes its whole way in 8.5 frames and comes back from there in 18 (measured: a
        /// straight at 0.9 meets a face 8 frames after it's asked for, a hook at 0.9 after 17, an uppercut at 0.57 after 20,
        /// a straight at 0.1 after 16).</summary>
        public const float OutSeconds = 8.5f / 60f, BackSeconds = 18f / 60f;
        /// <summary>Wii's punch speed is (0.4 + 0.6 × strength) of its full speed.</summary>
        public const float SpeedAtWeakest = 0.4f;
        /// <summary>The weakest punch's strength (Wii: at least 0.1).</summary>
        public const float MinStrength = 0.1f;
        /// <summary>(1.3 landed, where Wii's number is 1: our heads stand nearer the punch's end than Miis', and it comes back from
        /// there in 13 frames as measured.) How quickly a glove comes back by how its punch ended (Wii: 1 landed, 0.8 missed or stopped, 0.6 off a
        /// guard): a blocked hook keeps its boxer open for more than a second.</summary>
        public const float BackLanded = 1.3f, BackMissed = 0.8f, BackBlocked = 0.6f;
        /// <summary>Wii's recogniser cools down 20 frames after a punch (the camera's reader, <see cref="RingReader"/>; the
        /// fight itself asks only that the glove is home again, which takes longer except for a jab).</summary>
        public const float Cooldown = 20f / 60f;
        /// <summary>The glove stays on what it hit 1.5 frames per point of damage, and at the end of a miss 3 frames, divided
        /// by its kind's hold (Wii).</summary>
        public const float HoldFramesPerDamage = 1.5f, MissHoldFrames = 3f;

        // ---- strength
        /// <summary>A punch is as strong as its jolt times how close together the gloves are held (Wii: full within 5 dm of
        /// each other seen from the front, nothing left at 10): metres between the gloves.</summary>
        public const float GlovesTogether = 0.22f, GlovesApart = 0.85f;

        // ---- combos (Wii's counter at the boxer's +0xDC)
        /// <summary>After a punch lands, the other hand's next one is a combo for this many frames, by how many have landed in
        /// a row (its table at 0x803CACF8).</summary>
        public static readonly int[] ComboFrames = { 40, 20, 8, 8, 4, 2 };

        // ---- damage
        public const float HealthPerDamage = 0.02f;
        public const float BodyShare = 0.5f;
        /// <summary>The weaker hand's punches take this much of it (Wii's flag 0x20: not a handicap for the player).</summary>
        public const float WeakHandShare = 0.8f;
        /// <summary>A lone straight counts this much.</summary>
        public const float LoneStraight = 0.5f;
        public const float KnockdownMinimum = 0.06f, TooSmallLoss = 0.001f;
        public const float SmallTo = 3f, BigFrom = 7f;
        /// <summary>How square a punch lands, seen from above: the cosine between its way and the surface; under the first it
        /// slides past (no hit at all), over the second it's square. Damage counts 0.1 at the least square, 1 at the most.
        /// (Wii's rule; our cosines, for our head: a lean of ~0.12 m makes a straight miss, its ~3 dm.)</summary>
        public const float GrazeCosine = 0.76f, SquareCosine = 0.95f, LeastSquare = 0.1f;
        /// <summary>An uppercut comes up into the body: never squarer than this (measured 0.44).</summary>
        public const float UppercutSquare = 0.45f;
        /// <summary>A blocked punch stays stuck on the glove as if it had landed this square (measured: a straight 0.35, a hook
        /// square): a blocked hook sticks for 24 frames, a straight for 3.</summary>
        public const float BlockSquare = 0.35f;
        /// <summary>A blocked punch comes back as from this share of its way at least (ours: our gloves stand further ahead than
        /// Wii's and stop it sooner, where Wii's is stopped at 0.86-0.9 and takes 27 frames home).</summary>
        public const float BlockedAt = 0.88f;

        // ---- stagger
        public const float StaggerPerHealth = 3f, StaggerMaxPerHit = 0.3f;
        public const float StaggerRamp = 0.992f;
        public const float StaggerDrain = 0.012f;

        // ---- being hit, blocking, counters
        /// <summary>A boxer who's hit can't punch for half a second, and a punch of its own on the way is stopped (Wii: 30
        /// frames from the first hit; more hits meanwhile don't make it longer).</summary>
        public const float HitSeconds = 30f / 60f;
        /// <summary>The glove a punch was blocked with is knocked aside: it can't punch for 10 frames (the other one can).</summary>
        public const float BlockKnockSeconds = 10f / 60f;
        public const float BlockKnock = 0.06f;
        /// <summary>A counter: the other's last punch is at least this far on its way, or still stuck at its end (Wii: 0.5).</summary>
        public const float CounterFrom = 0.5f;

        // ---- the count and the rounds
        public const float CountSeconds = 50f / 60f;
        public const float CountAfter = 1.2f;
        public const float StaysDownFrom = 10f;
        public const int Rounds = 3;
        public const float RoundSeconds = 60f;
        public const float BetweenRoundsHealth = 0.1f;
        public const float BetweenRoundsSeconds = 3f;
        /// <summary>The judges give a round to whoever lost less health in it by more than this; else it's even (Wii).</summary>
        public const float RoundMargin = 0.1f;

        // ---- the ring and the bodies (ours), metres, each fighter's own frame: x its right, y up, z toward the other
        /// <summary>(0.8 until 2026-12-15 night: a glove then flew 0.3 m of it, 36 %, where Wii's flies 60 %: a punch hardly showed.)</summary>
        public const float Distance = 1.2f;
        public const float HeadY = 1.62f, HeadZ = 0.05f, HeadRadius = 0.115f;
        public const float ShoulderY = 1.44f, ShoulderHalf = 0.19f;
        public const float TorsoLow = 1.04f, TorsoHigh = 1.28f, TorsoRadius = 0.14f;
        public const float GloveRadius = 0.07f;
        /// <summary>A lean to the side moves the head this far (Wii: 9 dm of the 20 between the heads), the belly two thirds
        /// of it; leaning back this far takes the head out of a punch's reach.</summary>
        public const float MaxLean = 0.34f, MaxBack = 0.2f;
        public const float LeanSpeed = 2.6f, BackSpeed = 1.6f;
        /// <summary>A person's duck (ours: Wii has none): the head at most this much lower, the belly this share of it. A punch at
        /// the face passes over a head 0.2 m down; one at the chest meets it.</summary>
        public const float MaxDown = 0.42f, DownSpeed = 3.2f, BellyDown = 0.6f;

        // ---- what a hit does to a body (measured in Dolphin, 2026-12-15 night: react.py; a lone straight snaps the head back
        // 2 dm in 5 frames, the body 0.9; a one-two 2.5 and 2.1; a hook 2.8 and 1.7 to its far side; the gloves fly 1.5 up and
        // 1.6 back, or 3.4 aside; the head swings back within ~45 frames, the body within a second and a half)
        /// <summary>How far a hit throws the head, the body and the gloves (metres), and more per point of damage, up to this
        /// much damage. (Ours a little more than Wii's: no arms, no faces to tell it by.)
        /// (2026-12-17, with strengths that differ: less from the least and more per point, so that a tap nudges and a full swing throws.
        /// A hard lone straight 12 cm as Wii's, a tap 5, a full swing 28.)</summary>
        public const float HeadKnock = 0.04f, HeadKnockPer = 0.016f, BodyKnock = 0.016f, BodyKnockPer = 0.0092f,
            GlovesKnock = 0.035f, GlovesKnockPer = 0.0135f, KnockDamageMost = 15f;
        public const float MostHeadKnock = 0.32f, MostBodyKnock = 0.22f, MostGlovesKnock = 0.3f, MostGlovesApart = 0.2f;
        /// <summary>They get there at this rate (1/s), and fade with these times (s).</summary>
        public const float KnockRise = 30f, HeadKnockFades = 0.3f, BodyKnockFades = 0.6f, GlovesKnockFades = 0.3f;
        /// <summary>A blocked punch pushes both a little (metres).</summary>
        public const float BlockPush = 0.035f;

        // ---- the slow moments (Wii's, and when: slow.py, 2026-12-15 night)
        /// <summary>A big hit: half speed for half a second. A counter: the game all but stops. A knockdown.</summary>
        public static readonly SlowMoment SlowBig = new SlowMoment(0.5f, 6, 20, 6), SlowCounter = new SlowMoment(0.05f, 3, 25, 8),
            SlowDown = new SlowMoment(0.1f, 6, 20, 6);
        /// <summary>Not again sooner than this after the last one (ours: free hands land two big ones a second, and a slow
        /// moment is one only if the rest is quick).</summary>
        public const float SlowEvery = 3f;

        /// <summary>How quickly a resting glove follows where its hand is held.</summary>
        public const float GloveFollow = 18f;
        /// <summary>A glove held lower than this (metres below the shoulders) is "low": its normal jolt is a body jab, its
        /// big one an uppercut (Wii: the controller flat or lower).</summary>
        public const float LowFrom = -0.2f;

        // ---- the punches' ways
        /// <summary>Every punch ends this far ahead of its puncher, whatever it meets (Wii: 18 dm from the glove): a head
        /// leaning back ~0.12 m is out of reach.</summary>
        public const float Reach = 1.08f;
        /// <summary>A hook swings this far out to its side (Wii: 7-10 dm), an uppercut dips this far (Wii: ~4.5 dm).</summary>
        public const float HookSwing = 0.34f, UppercutDip = 0.18f;

        /// <summary>Where the gloves are held, about the shoulders (the right glove; the left mirrored). Wii places a glove by
        /// how its controller is held: upright = before the face, level = low at the waist, in between in between.</summary>
        public static readonly Vector3 HighGuard = new Vector3(0.09f, 0.17f, 0.28f);
        /// <summary>Before the chest: stops straights at the chest, leaves the face open.</summary>
        public static readonly Vector3 ChestGuard = new Vector3(0.09f, -0.05f, 0.28f);
        /// <summary>Across the belly: the body guard (the controllers tilted inward).</summary>
        public static readonly Vector3 BodyGuard = new Vector3(0.06f, -0.15f, 0.28f);
        /// <summary>Low at the waist, apart, ready to punch the body (the controller flat).</summary>
        public static readonly Vector3 LowHold = new Vector3(0.14f, -0.3f, 0.2f);
        public static readonly Vector3 HandsDown = new Vector3(0.2f, -0.45f, 0.1f);

        public static bool IsLow(Vector3 held) => held.y < LowFrom;

        /// <summary>Where the right glove is in each of the computer's guards.</summary>
        public static Vector3 HandOf(GuardShape shape) => shape switch
        {
            GuardShape.Cheeks => new Vector3(0.2f, 0.15f, 0.08f),
            GuardShape.Low => new Vector3(0.09f, -0.18f, 0.28f),
            GuardShape.Ribs => new Vector3(0.21f, -0.2f, 0.06f),
            _ => new Vector3(0.08f, 0.17f, 0.28f),
        };

        /// <summary>The computer closed up all round (its turn is next: <see cref="RingCpu"/>), and spent after its punches came to
        /// nothing: the gloves down and apart.</summary>
        public static readonly Vector3 ShellHold = new Vector3(0.075f, 0.1f, 0.2f), OpenHold = new Vector3(0.27f, -0.2f, 0.16f);

        /// <summary>The guard that stops this punch (an uppercut none does: the gloves come down to where it came from).</summary>
        public static GuardShape ShapeAgainst(PunchKind kind, bool body) =>
            kind == PunchKind.Uppercut ? GuardShape.Low : kind == PunchKind.Hook ? (body ? GuardShape.Ribs : GuardShape.Cheeks) :
            body ? GuardShape.Low : GuardShape.Front;

        // ---- the free gloves of a person in front of the camera (ours; docs/wii-boxing.md "The free gloves")
        /// <summary>A free glove's punch carries it ahead to the other within this long, the weakest and the strongest (s). Hooks
        /// and uppercuts go a longer way round: this much longer. A punch is read ~0.14 s after it set off and is on the TV
        /// ~0.12-0.15 s after that, when the real fist (0.25-0.35 s) is out already: every hundredth of its flight is one the
        /// person waits for (2026-12-21, "it doesn't feel responsive at all"; 0.12, 0.1 and 1.5 before, without the way to the TV
        /// in the sum; shorter still a glove jumps a third of a metre between two pictures). On the recording a punch heard for
        /// 0.05 s instead of 0.1 is still told as well: 77 of 79, 74 their kind.</summary>
        public const float FreeOutWeak = 0.095f, FreeOutStrong = 0.08f, FreeRound = 1.4f;
        /// <summary>A punch in a pause goes this share of its way to one who stands there: not into a face nothing happens to.</summary>
        public const float AirReach = 0.7f;
        /// <summary>It stays on what it hit this long, longer per point of damage (Wii's 1.5 frames a point is a hit's weight; a
        /// hand doesn't wait that long), then comes back to the hand.</summary>
        public const float FreeHold = 0.04f, FreeHoldPer = 0.005f, FreeBack = 0.14f;
        /// <summary>Across and up a punching glove stays its hand's, drawn this much to what it's aimed at as it arrives: a
        /// real punch at the TV ends well across the body in the picture.</summary>
        public const float FreeAssist = 0.92f;
        /// <summary>It comes to its height and its line first (the lower the power the sooner), ahead last: a punch coming up from
        /// the waist must not run into gloves at the chest on its way to the face.</summary>
        public const float FreeDraw = 0.7f, FreeSnap = 2f;
        /// <summary>A swing goes this far out beside the head (or the ribs) before it turns in, further the further round the hand
        /// really came: round gloves held before the face, into gloves held at the cheeks.</summary>
        public const float FreeHookOut = 0.33f, FreeHookWidest = 0.5f;
        /// <summary>A straight bends round too, at most this much of a swing: real ones do.</summary>
        public const float StraightBends = 0.4f;
        /// <summary>A punch on its way listens to the hand for this share of it, and takes to what it sees at this rate (1/s).</summary>
        public const float FreeListens = 0.65f, FreeTurns = 32f;
        /// <summary>After it lands a punch goes on this far (metres): a swing across, an uppercut up, a straight ahead; less at the
        /// body; and takes this much longer for it (s).</summary>
        public const float FollowAcross = 0.34f, FollowUp = 0.34f, FollowAhead = 0.05f, FollowBody = 0.55f, FollowSeconds = 0.06f;
        /// <summary>A hand this high is at the face, lower at the body (metres about the shoulders; the screen's words, and a body
        /// punch whose hand came up after all).</summary>
        public const float FreeFaceFrom = -0.1f, FreeFaceAfterAll = 0.2f;
        /// <summary>A free glove guards taller than it is: heights count this much when a punch meets it (a camera can't tell the
        /// chin from the chest: ~5 cm); gloves at the face don't cover the belly.</summary>
        public const float FreeGuardTall = 0.55f, FreeGuardWide = 0.85f;
        /// <summary>Being hit keeps a person from punching only this long (Wii's half second read as lost punches).</summary>
        public const float FreeHitSeconds = 8f / 60f;
        /// <summary>And a person's punch keeps the computer from punching this long by its class (small, medium, big, counter):
        /// free hands land twice a second, where Wii's gloves take longer to come home, and its half a second each time would
        /// never let it punch at all.</summary>
        public static readonly float[] HitByFreeSeconds = { 8f / 60f, 16f / 60f, 24f / 60f, 30f / 60f };
        /// <summary>A person's punches take this share of Wii's health: they land two or three times as many.</summary>
        public const float FreeDamage = 0.55f;
        /// <summary>And rock it this much less for what they take: two punches a second never let the stagger drain, and every
        /// knockdown would be a knockout.</summary>
        public const float FreeStagger = 0.45f;
        /// <summary>Two people against each other (2026-12-25): both land as many as one does on the computer, and neither is worn down by
        /// the ladder's <see cref="Fighter.Tough"/>: the share of Wii's health a punch takes, and how much it rocks. Being down counts this much toward the
        /// ten they don't get up from: the fourth time is always the last.</summary>
        public const float PeopleDamage = 0.22f, PeopleStagger = 0.5f, PeopleDowns = 1.3f;
        /// <summary>A boxer whose own punch is drawn back or on its way takes this share of a person's punch that isn't big.</summary>
        public const float Rolled = 0.5f;
        /// <summary>The computer's punches hurt a person as if thrown at least this hard (Wii's weakest boxers take 1 % a hit:
        /// nothing to look out for), though they fly as slowly as they're weak.</summary>
        public const float LeastHurt = 0.4f;
        /// <summary>A person's body punch takes this share of its damage (Wii's is half: there it goes in under every guard).</summary>
        public const float FreeBodyShare = 0.75f;
        /// <summary>A person's counter adds at least this much: a punch that comes while the other's glove is on its way, or
        /// still coming back from one that didn't land (Wii: only until it starts back; a camera is ~0.2 s late).</summary>
        public const float FreeCounterLeast = 4f;

        /// <summary>A point in one fighter's frame as the other sees it.</summary>
        public static Vector3 ToOther(Vector3 p) => new Vector3(-p.x, p.y, Distance - p.z);

        /// <summary>The height a punch is thrown at: straight ahead from where its glove is held (so a fist at the chin goes at
        /// the face, one at the chest at the chest); a body jab and an uppercut go in low, under the gloves.</summary>
        public static float TargetHeight(PunchKind kind, float heldY) => kind switch
        {
            PunchKind.BodyJab => TorsoLow - 0.02f,
            PunchKind.Uppercut => TorsoLow + 0.1f,
            _ => ShoulderY + Mathf.Max(heldY, LowFrom) * 0.95f,
        };

        public static HitClass ClassOf(float damage, bool counter, bool lone) =>
            counter ? HitClass.Counter : lone || damage <= SmallTo ? HitClass.Small : damage > BigFrom ? HitClass.Big : HitClass.Medium;
    }
}
