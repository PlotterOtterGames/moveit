using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// What a fighter's hands and body ask for: Wii's input record, one glove's held place per hand (Wii: how its
    /// controller is held) and the lean. A player's camera writes it (<see cref="RingReader"/>), the computer writes the same
    /// (<see cref="RingCpu"/>). Punches are asked for with <see cref="RingFight.Throw"/>.
    /// </summary>
    public struct FighterInput
    {
        /// <summary>Where each glove is held, about the middle of the shoulders, in the fighter's frame (x its right, y up,
        /// z ahead), metres. High = before the face, low = at the waist (<see cref="RingRules.IsLow"/>).</summary>
        public Vector3 LeftHeld, RightHeld;
        /// <summary>The head's sideways lean (metres, + = the fighter's right) and how far it leans back (metres, ≥ 0): Wii's
        /// two dodges (both controllers tilted to a side, or raised back). Wii has no duck.</summary>
        public float Lean, Back;
        /// <summary>A person's own body (ours): how far they duck (metres, ≥ 0) and how far their shoulders are turned (degrees,
        /// + = the right one ahead; only drawn).</summary>
        public float Down, Turn;

        /// <summary>Both gloves at the same place (the right one; the left mirrored), as a height and how far apart.</summary>
        public static Vector3 Hold(float x, float y, float z = 0.28f) => new Vector3(x, y, z);

        public static FighterInput Guard(Vector3 right) => Guard(new Vector3(-right.x, right.y, right.z), right);

        public static FighterInput Guard(Vector3 left, Vector3 right) => new FighterInput { LeftHeld = left, RightHeld = right };

        public Vector3 Held(int side) => side < 0 ? LeftHeld : RightHeld;

        public static Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);
    }

    /// <summary>One glove: a sphere that rests where its hand is held and flies ahead when it punches.</summary>
    public sealed class Glove
    {
        /// <summary>-1 the left glove, +1 the right.</summary>
        public readonly int Side;
        public Vector3 Position;
        public Vector3 Velocity;
        public PunchState State;
        public PunchKind Kind;
        public Jolt Jolt;
        public float Strength;
        /// <summary>The damage it would do landing square (its kind's, halved for a lone straight), at full strength.</summary>
        public float Damage;
        /// <summary>A straight or a jab outside a combo (always a small hit), and how much the punch homes in (0 = straight
        /// ahead, towards 1 = at the other's nearest point: Wii's combo).</summary>
        public bool Lone;
        public float Homing;
        /// <summary>Out: 0 → 1, the share of its time. Back: from where it stopped down to 0.</summary>
        public float Progress;
        /// <summary>The punch's way: from where it was thrown to its end, swinging out by <see cref="Swing"/> (a hook aside, an
        /// uppercut down).</summary>
        public Vector3 From, To, Swing;
        public Vector3 BackFrom;
        /// <summary>A free glove's punch: where the other's head and body stood across as it was thrown (a lean after that is
        /// a dodge).</summary>
        public float HeadX, HeadY, BodyX;
        /// <summary>This punch landed; or it was blocked or dodged (not one stopped on its way by a hit or the other hand).</summary>
        public bool Landed, Wasted;
        public float BackProgress, BackSpeed;
        public float HoldFrames, HoldLeft;
        /// <summary>Knocked aside by a punch it blocked: it can't punch until this is 0.</summary>
        public float KnockLeft;
        public int Punches;
        /// <summary>Which of the fighter's punches this one was (the later of its two gloves' is its last punch).</summary>
        public int Serial;
        public float ThrownAt = -10f;

        public Glove(int side) { Side = side; }

        public bool Punching => State == PunchState.Out || State == PunchState.OnTarget;
        /// <summary>On its way to the other.</summary>
        public bool Coming => State == PunchState.Out;

        /// <summary>Wii's phase of a punch: 0..1 on its way, 1..2 on its target (or stuck at the end of a miss), 2..3 coming
        /// back, 0 at rest.</summary>
        public float Phase => State switch
        {
            PunchState.Out => Progress,
            PunchState.OnTarget => 1f + (HoldFrames > 0f ? 1f - Mathf.Clamp01(HoldLeft * RingRules.FrameRate / HoldFrames) : 0.99f),
            PunchState.Back => 3f - (BackProgress > 0f ? Progress / BackProgress : 0f),
            _ => 0f,
        };

        public Vector3 PathAt(float u)
        {
            var info = RingRules.Of(Kind);
            float bump = Kind == PunchKind.Hook ? Mathf.Sin(Mathf.PI * Mathf.Pow(u, 1.8f))
                : Kind == PunchKind.Uppercut ? Mathf.Sin(Mathf.PI * Mathf.Pow(u, 1.45f)) : 0f;
            return Vector3.LerpUnclamped(From, To, Mathf.Pow(u, info.Snap)) + Swing * bump;
        }

        /// <summary>The punch ends where it is: after holding there, the glove comes back, <paramref name="back"/> times as
        /// quickly as a landed one.</summary>
        public void End(float holdFrames, float back)
        {
            State = PunchState.OnTarget;
            HoldFrames = Mathf.Floor(holdFrames) / RingRules.Of(Kind).Hold;
            HoldLeft = HoldFrames * RingRules.Frame;
            BackSpeed = back;
            Velocity = Vector3.zero;
        }

        /// <summary>A free glove's punch ends where it is: a moment there, then back to the hand.</summary>
        internal void EndFree(float damage)
        {
            State = PunchState.OnTarget;
            HoldLeft = RingRules.FreeHold + RingRules.FreeHoldPer * Mathf.Min(damage, RingRules.KnockDamageMost);
            HoldFrames = HoldLeft * RingRules.FrameRate;
            Velocity = Vector3.zero;
        }

        internal void Return()
        {
            State = PunchState.Back;
            BackFrom = Position;
            BackProgress = Mathf.Max(Progress, 0.05f);
            Progress = BackProgress;
        }
    }

    /// <summary>One boxer: a head sphere and a torso capsule that lean, and two gloves, in its own frame (x its right, y up,
    /// z toward the other, the feet's middle at the origin).</summary>
    public sealed class Fighter
    {
        public readonly int Index;
        /// <summary>A person plays it (for the screen: the rules are the same for both, as Wii's).</summary>
        public bool IsPlayer;
        /// <summary>Its gloves are a person's hands (the camera): each is where its hand is, all the time, also while it punches;
        /// <see cref="RingFight.Punch"/> carries it ahead. Not free: Wii's gloves, held, thrown and coming home by themselves
        /// (the computer, the keys).</summary>
        public bool Free;
        /// <summary>The dominant hand (Wii: the Remote's).</summary>
        public int Dominant = 1;
        public FighterInput Input = FighterInput.Guard(RingRules.HighGuard);
        public float Lean, Back, Down;
        /// <summary>How far its shoulders are turned (degrees, + = the right one ahead): a person's own, the computer's from its
        /// punches. Only drawn.</summary>
        public float Turn;
        public readonly Glove Left = new Glove(-1), Right = new Glove(1);
        public readonly Glove[] Gloves;

        public FighterState State;
        public float Health = 1f, MaxHealth = 1f, Stagger;
        public int FramesSinceHit = 100000;
        public int Knockdowns;
        public float GetUpAt;
        /// <summary>Hit a moment ago: it can't punch until this is 0.</summary>
        public float StunLeft;
        /// <summary>Where hits have thrown its head, its body and its gloves (its own frame, metres): they get there in a few
        /// frames and swing back slowly. They're really there: a head knocked back is further away, gloves knocked up cover
        /// nothing. (The second of each pair is where it's being thrown to.)</summary>
        public Vector3 HeadOff, BodyOff, GlovesOff;
        internal Vector3 HeadTo, BodyTo, GlovesTo;
        /// <summary>How much it takes to wear it down, and how much its punches take (1 = Wii's rules; the ladder's climb).</summary>
        public float Tough = 1f, Hurts = 1f;
        /// <summary>Closed up behind its gloves: they go to whatever comes, only an uppercut gets through. Committed: its punch is
        /// drawn back or on its way, and only a big hit or a counter stops it. (Both ours, the computer's.)</summary>
        public bool Shell, Committed;
        /// <summary>What last hit it, and how many have (the computer covers up against it).</summary>
        public PunchKind LastHit;
        public bool LastHitBody;
        public int HitsTaken;
        /// <summary>The way the punch that put it down went (its own frame) and how hard: more the more rocked it was (Wii
        /// throws a boxer up to 4.5 times as far on the knockdown punch).</summary>
        public Vector3 FallWay;
        public float FallForce;
        /// <summary>The hand it's drawing back before a punch (0 = none) and how far along that tell is (0..1): written by
        /// the computer, read by the screen and the simulated people.</summary>
        public int Tell;
        public float TellAt;

        /// <summary>Wii's combo: punches landed in a row, the hand that landed the last one, and the time left for the other
        /// hand's next.</summary>
        public int Combo, ComboHand;
        public float ComboLeft;

        public int Thrown, Landed, Missed, Blocks, KnockdownsScored;
        /// <summary>The health it lost in each round (the judges').</summary>
        public readonly float[] LostInRound = new float[RingRules.Rounds];
        public int LastSerial { get; internal set; }

        public Fighter(int index)
        {
            Index = index;
            Gloves = new[] { Left, Right };
        }

        public Glove Glove(int side) => side < 0 ? Left : Right;

        // a lean moves the whole upper body (Wii: the belly two thirds as far as the head), leaning back lowers it a little
        public Vector3 Head => new Vector3(Lean, RingRules.HeadY - Back * 0.4f - Down, RingRules.HeadZ - Back) + HeadOff + BodyOff;
        public Vector3 Shoulders => new Vector3(Lean * 0.85f, RingRules.ShoulderY - Back * 0.3f - Down, -Back * 0.8f) + BodyOff;
        public Vector3 TorsoLow => new Vector3(Lean * 0.65f, RingRules.TorsoLow - Down * RingRules.BellyDown, -Back * 0.45f) + BodyOff * 0.7f;
        public Vector3 TorsoHigh => new Vector3(Lean * 0.85f, RingRules.TorsoHigh - Back * 0.2f - Down, -Back * 0.7f) + BodyOff;
        public Vector3 ShoulderOf(int side) => Shoulders + new Vector3(side * RingRules.ShoulderHalf, 0f, 0f);

        public Vector3 RestOf(int side)
        {
            var h = Input.Held(side);
            h.x = Mathf.Clamp(h.x, -0.42f, 0.42f);
            h.y = Mathf.Clamp(h.y, -0.6f, 0.42f);
            h.z = Mathf.Clamp(h.z, -0.2f, 0.42f);
            return Shoulders + h + GlovesOff;
        }

        public bool Boxing => State == FighterState.Boxing;

        /// <summary>Its guard is up only while neither glove is punching or coming back (Wii: a glove stops a punch only if
        /// both are at rest): throw a punch and the other glove stops nothing.</summary>
        public bool Guarding => Left.State == PunchState.Ready && Right.State == PunchState.Ready;

        /// <summary>This glove stops what meets it: Wii's only with both at rest, a person's whenever it isn't punching itself. Gloves a hit has just knocked aside stop nothing.</summary>
        public bool Guards(Glove g) =>
            Free ? g.State == PunchState.Ready || g.State == PunchState.Back : Guarding && StunLeft <= 0f;

        /// <summary>The glove of its latest punch.</summary>
        public Glove Last => Left.Serial > Right.Serial ? Left : Right;

        /// <summary>1 with the gloves together, 0 wide apart, seen from the front: what Wii scales a punch's strength by.</summary>
        public float Together
        {
            get
            {
                var d = Input.RightHeld - Input.LeftHeld;
                d.z = 0f;
                return 1f - Mathf.InverseLerp(RingRules.GlovesTogether, RingRules.GlovesApart, d.magnitude);
            }
        }

        /// <summary>How much of a combo's time is left for a punch of this hand (0: no combo: none landed, too long ago, or the
        /// same hand again).</summary>
        public float ComboShare(int side) =>
            Combo > 0 && side != ComboHand && ComboLeft > 0f ? ComboLeft * RingRules.FrameRate / RingRules.ComboFrames[Combo - 1] : 0f;

        /// <summary>A punch of this hand landed: one more in the combo, and the time for the other hand starts over.</summary>
        public void LandedWith(int side)
        {
            Combo = Mathf.Min(Combo + 1, RingRules.ComboFrames.Length);
            ComboHand = side;
            ComboLeft = RingRules.ComboFrames[Combo - 1] * RingRules.Frame;
        }

        internal void EndCombo()
        {
            Combo = 0;
            ComboLeft = 0f;
            ComboHand = 0;
        }

        internal void ResetGloves()
        {
            HeadOff = BodyOff = GlovesOff = HeadTo = BodyTo = GlovesTo = Vector3.zero;
            foreach (var g in Gloves)
            {
                g.State = PunchState.Ready;
                g.Position = RestOf(g.Side);
                g.Velocity = Vector3.zero;
                g.HoldLeft = g.KnockLeft = 0f;
            }
            StunLeft = 0f;
            EndCombo();
        }
    }
}
