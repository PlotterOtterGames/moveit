using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword
{
    public enum Outcome
    {
        Hit,
        /// <summary>Into a shield that stops it: the blocker slides back a little.</summary>
        Blocked,
        /// <summary>The target wasn't where the cut went: the attacker is off balance (staggered: a counter's moment).</summary>
        Dodged,
        /// <summary>A cut that met nothing (the opponent sidestepped it).</summary>
        Missed,
        /// <summary>A cut that landed in the opponent's wind-up and stopped its attack.</summary>
        Interrupted,
        /// <summary>Two blades met: both bounce off, nobody is pushed.</summary>
        Clashed,
        /// <summary>A magic ball swung back at its thrower.</summary>
        Returned,
        /// <summary>A two-handed chop knocked a raised shield (or a cover) aside: it lands and the target staggers.</summary>
        Broken,
    }

    public enum DuelPhase
    {
        /// <summary>"Round N", the horn.</summary>
        Starting,
        Fighting,
        /// <summary>Someone was pushed off the platform (<see cref="Duel.Faller"/>): the fall, the splash.</summary>
        Falling,
        /// <summary>Between rounds: back on the platform.</summary>
        Rest,
        Over,
    }

    /// <summary>What a fighter is doing (the view poses it from this and the time in it). The opponent's mind uses them
    /// all; a player's fighter only <see cref="Ready"/>, <see cref="Strike"/> (its cut on its way), <see cref="Recover"/>
    /// (a clash), <see cref="Hurt"/>, <see cref="Staggered"/>, <see cref="Frozen"/>, <see cref="Super"/> and the end's.</summary>
    public enum Act
    {
        /// <summary>In its stance behind <see cref="Fighter.Guard"/>, deciding.</summary>
        Ready,
        /// <summary>The tell: its sword drawn back for <see cref="Fighter.Attack"/>.</summary>
        WindUp,
        /// <summary>The cut on its way.</summary>
        Strike,
        /// <summary>The blade at the target, the result waiting for the camera's news (a hitstop: at most
        /// <see cref="Duel.MaxWait"/>).</summary>
        Impact,
        Recover,
        /// <summary>Its cut met nothing (or its guard was broken): off balance, open, cuts count more.</summary>
        Staggered,
        Hurt,
        Dizzy,
        /// <summary>Hiding behind its shield after cuts in a row: only a two-handed chop breaks it.</summary>
        Covering,
        /// <summary>Its shield snapped to where a cut was going.</summary>
        Blocking,
        /// <summary>A sidestep: the hero's cut misses.</summary>
        Slipping,
        /// <summary>Showing off after a cut landed: open.</summary>
        Taunt,
        /// <summary>Throwing a magic ball (the wizard).</summary>
        Throwing,
        /// <summary>Waiting while the other's super comes.</summary>
        Frozen,
        /// <summary>A player's super: rising, then the golden cut.</summary>
        Super,
        /// <summary>Pushed off the platform.</summary>
        Falling,
        Out,
        Won,
        Lost,
    }

    /// <summary>What a player's body shows in one camera sample (or the keys held).</summary>
    public struct DuelPose
    {
        /// <summary>The shield: down, held flat over the head (stops chops), or upright in front (stops slashes, thrusts).</summary>
        public Guard Shield;
        /// <summary>Leaning or stepped to a side, as a call: -1 = the screen's left, 1 = right.</summary>
        public int Lean;
        public bool Duck, Jump;
        /// <summary>Both arms straight up: the super, when the power is full.</summary>
        public bool ArmsUp;
        /// <summary>The head's place against where the player stands (metres in the duel): sideways (the screen's right
        /// +), how far it went down (a duck), how far the body went up (a jump).</summary>
        public float HeadX, HeadDrop, Lift;

        public Vector2 Head => new Vector2(HeadX, Lift - HeadDrop);

        /// <summary>The keys' pose: a lean, a duck or a jump moves the head as far as a real one does.</summary>
        public static DuelPose Keys(Guard shield, int lean, bool duck, bool jump) => new DuelPose
        {
            Shield = shield, Lean = lean, Duck = duck, Jump = jump,
            HeadX = lean * KeyMove, HeadDrop = duck ? KeyMove : 0f, Lift = jump ? KeyMove * 0.7f : 0f,
        };

        /// <summary>How far a key's lean or duck moves the head (m).</summary>
        public const float KeyMove = 0.26f;
    }

    /// <summary>A cut under way.</summary>
    public struct DuelAttack
    {
        public Cut Cut;
        /// <summary>The side it comes from, as its target sees it: -1 = the target's screen's left, 1 = right, 0 = straight
        /// (chops, thrusts).</summary>
        public int Side;
        /// <summary>A counter or a combo's next cut: a short tell.</summary>
        public bool Quick;
        /// <summary>More cuts after this one (a combo).</summary>
        public int Follow;
        /// <summary>Where it goes: the target's head as the attacker expects it (metres from where the target stands, x = the
        /// target's screen's right, y up), fixed at <see cref="Committed"/>.</summary>
        public Vector2 Aim;
        /// <summary>When its aim was fixed (match time): moving the head after it takes it out of the cut's way.</summary>
        public double Committed;
        /// <summary>A player's swing speed (torso lengths a second): harder pushes more.</summary>
        public float Speed;
        /// <summary>A feint: its wind-up shows one cut and turns into <see cref="FeintTo"/> at the commit.</summary>
        public bool Feint;
        public Cut FeintTo;
        public bool Power => SwordCampaign.IsPower(Cut);
    }

    public enum DuelEventKind
    {
        RoundStart, RoundEnd, Rest,
        /// <summary>A player swung (the cut lands <see cref="Duel.Travel"/> later).</summary>
        Swung,
        /// <summary>A cut arrived at its target (<see cref="DuelEvent.Fighter"/>): <see cref="DuelEvent.Outcome"/>.</summary>
        Landed,
        WindUp, Strike,
        GuardChange, Dizzy, Taunt,
        /// <summary>The opponent hides behind its shield after cuts in a row.</summary>
        Covers,
        /// <summary>The opponent blocks or sidesteps the hero's cut on its way.</summary>
        Defends,
        /// <summary>Two blades met.</summary>
        Clash,
        /// <summary>A fighter is at its edge (one foot over the water).</summary>
        Teeter,
        /// <summary>A fighter (<see cref="DuelEvent.Fighter"/>) was pushed off.</summary>
        RingOut,
        /// <summary>The clock ran out: the platform's ends fall away.</summary>
        SuddenDeath,
        /// <summary>A player's shield was knocked aside (blocks in a row, a two-handed chop).</summary>
        GuardBroken,
        /// <summary>A cut stopped by a shield: its cutter (<see cref="DuelEvent.Fighter"/>) recoils, the sword knocked back
        /// (Wii Sports Resort's Swordplay): the blocker's moment.</summary>
        Recoil,
        /// <summary>The opponent's wind-up turned into another cut (<see cref="DuelEvent.Cut"/>, the new one).</summary>
        Feint,
        PowerFull, SuperStart, SuperHit,
        BoltThrown,
        /// <summary>The magic ball arrived: hit, dodged, or swung back (<see cref="Outcome.Returned"/>).</summary>
        BoltAt,
        /// <summary>A swung-back ball hit its thrower.</summary>
        BoltBack,
        Over,
    }

    public struct DuelEvent
    {
        public DuelEventKind Kind;
        /// <summary>Who it is about: the target of a cut, who winds up, who fell, who won.</summary>
        public int Fighter;
        /// <summary>Who cut (a <see cref="DuelEventKind.Landed"/>).</summary>
        public int Attacker;
        public Outcome Outcome;
        public Cut Cut;
        public int Side;
        /// <summary>How far the cut pushed its target (m).</summary>
        public float Push;
        /// <summary>Into a staggered, taunting or winding-up opponent, through its cover: counts more.</summary>
        public bool Counter;
        public bool CoverBroken;
        /// <summary>How hard a landed cut was (a player's by its speed; the opponent's: a counter or a combo's next small, a
        /// power attack big).</summary>
        public HitClass Class;
        public int Combo, Round;
        public Vector2 Aim, Head;
    }

    /// <summary>One side of the duel: the hero (or a player), or the climb's opponent.</summary>
    public sealed class Fighter
    {
        public readonly int Index;
        /// <summary>A player (the camera, the keys), else the opponent's mind (Duel.Brain.cs).</summary>
        public bool Human;
        public Act Act { get; internal set; } = Act.Ready;
        /// <summary>How long it has been in <see cref="Act"/> and how long that lasts (s).</summary>
        public float ActTime { get; internal set; }
        public float ActLength { get; internal set; }
        /// <summary>The opponent's stance guard while it waits; a player's shield as the camera last saw it.</summary>
        public Guard Guard { get; internal set; } = Guard.Open;
        /// <summary>Its cut under way (or the last).</summary>
        public DuelAttack Attack { get; internal set; }
        /// <summary>A player's super: 0 .. 1.</summary>
        public float Power { get; internal set; }
        /// <summary>Rounds won.</summary>
        public int Wins { get; internal set; }
        /// <summary>Its cuts landed in a row.</summary>
        public int Combo { get; internal set; }
        public DuelPose LastPose { get; internal set; }
        /// <summary>Its shield was knocked aside: until then (match time) it stops nothing.</summary>
        public double ShieldBrokenUntil { get; internal set; } = double.NegativeInfinity;
        /// <summary>A player's cut went into a shield: until then (match time) its sword is knocked back, and a cut that
        /// lands on it counts as a counter (Wii's recoil).</summary>
        public double RecoilUntil { get; internal set; } = double.NegativeInfinity;

        // stats
        public int Thrown { get; internal set; }
        public int Landed { get; internal set; }
        public int Blocked { get; internal set; }
        public int Counters { get; internal set; }
        public int BestCombo { get; internal set; }
        public int Dodges { get; internal set; }
        public int Blocks { get; internal set; }
        public int HitsTaken { get; internal set; }
        public int Clashes { get; internal set; }
        public int Supers { get; internal set; }
        public int Falls { get; internal set; }
        public int BoltsReturned { get; internal set; }
        public int CoversBroken { get; internal set; }
        public int GuardsBroken { get; internal set; }
        /// <summary>Its cuts that went into a shield and knocked its sword back; hard cuts it landed (Wii's biggest class).</summary>
        public int Recoils { get; internal set; }
        public int BigHits { get; internal set; }
        /// <summary>The opponent's wind-ups that turned into another cut.</summary>
        public int Feints { get; internal set; }
        /// <summary>The opponent's: cuts of the hero it blocked or sidestepped; its counters.</summary>
        public int Defended { get; internal set; }
        public int CountersMade { get; internal set; }

        internal readonly List<(double time, DuelPose pose)> Poses = new List<(double, DuelPose)>();
        internal readonly List<double> Swings = new List<double>();
        internal double SawUntil = double.NegativeInfinity;
        internal double LastLanded = double.NegativeInfinity, LastBlocked = double.NegativeInfinity;
        internal int BlocksInRow, RoundHitsTaken;
        internal bool PowerAnnounced, Teetering;

        public Fighter(int index) => Index = index;

        internal void Set(Act act, float length)
        {
            Act = act;
            ActTime = 0f;
            ActLength = length;
        }
    }

    /// <summary>
    /// One duel on a platform over the water (2026-11-24 overhaul, the user: "I don't like the current gameplay, I want it
    /// more like the box game"): Superboks!'s readable loop with swords, Wii Sports Resort's Swordplay round: a cut that
    /// lands pushes its target back along the platform (<see cref="Line"/>: a tug-of-war), past its edge it falls in and
    /// the round is the other's; first to <see cref="SwordLevel.RoundsToWin"/>. Pure logic: <see cref="Step"/> runs it, the
    /// game feeds the camera's news with the match time it saw it (<see cref="Swing"/>, <see cref="Pose"/>,
    /// <see cref="SawUntil"/>), tests feed simulated players.
    /// <list type="bullet">
    /// <item><b>Cutting</b> (a quick move of the sword hand, <see cref="DuelMoves"/>): across = a slash, down = a chop, both
    /// hands down = a two-handed chop. A cut lands <see cref="Travel"/> after the camera's news, on what the target is doing
    /// then. The opponent's shield stops what crosses it (flat over its head: chops; upright: slashes): cut where it isn't;
    /// a two-handed chop knocks any guard aside (and breaks the cover it hides behind after cuts in a row). Into a
    /// stagger, a taunt or a dizzy head it pushes more; into its wind-up it may stop the attack.</item>
    /// <item><b>Defending</b>: its cuts are physical, aimed where it sees the head, fixed a moment into the wind-up
    /// (<see cref="DuelAttack.Committed"/>); what the camera saw just before the blade arrives decides
    /// (<see cref="SwordLevel.DefenceWindow"/>): out of the cut's way = dodged (it staggers: counter!), the right shield =
    /// blocked (pushed back a little; three in a row knock the shield aside), a cut of the hero's arriving with its blade =
    /// a clash (both bounce). The impact waits up to <see cref="MaxWait"/> for the camera's news (a hitstop).</item>
    /// <item><b>The opponent decides</b> (Duel.Brain.cs): it sees the hero with a reaction time and picks the cut for the
    /// opening (a slash under a flat shield, a chop over an upright one, a sweep at someone standing behind a shield),
    /// combos, blocks or sidesteps some cuts and strikes back, each in its own way (<see cref="OpponentProfile"/>).</item>
    /// <item><b>Rounds</b>: <see cref="SwordLevel.RoundSeconds"/>; the clock out, the platform's ends fall away (sudden
    /// death: Switch Sports' Chambara) until someone falls.</item>
    /// <item><b>The super</b>: landed cuts, dodges, blocks and clashes fill a player's power; full, both arms up = the
    /// golden cut that sends the other flying back.</item>
    /// <item><b>Two players</b> (<see cref="SwordLevel.Versus"/>): both fighters are players, each one's cuts land on what
    /// the other's camera saw, a dodge staggers the cutter, two cuts arriving together clash.</item>
    /// </list>
    /// </summary>
    public sealed partial class Duel
    {
        public readonly SwordLevel Level;
        public OpponentProfile Opponent => Level.Opponent;
        public readonly Fighter[] Fighters = { new Fighter(0), new Fighter(1) };
        public Fighter Hero => Fighters[0];
        public Fighter Foe => Fighters[1];
        readonly System.Random _rng;

        /// <summary>A player's cut lands this long after the game learns of it (s): the blade's way to the target.</summary>
        public static float Travel(Cut cut) => cut switch { Cut.Cleave => 0.2f, Cut.Chop => 0.16f, _ => 0.14f };
        /// <summary>The longest a cut waits at its target for the camera's news (s).</summary>
        public const float MaxWait = 0.25f;
        /// <summary>The defence that counts is the one the camera saw this long before the blade arrives and earlier (s).</summary>
        public const float DecideLead = 0.05f;
        /// <summary>Cuts landed within this of each other (s) make a combo.</summary>
        public const float ComboGap = 1.4f;
        public const float HurtTime = 0.35f, BlockTime = 0.2f, SlipTime = 0.45f, CoverTime = 1.2f, TauntTime = 1.0f, ClashTime = 0.45f;
        public const float SuperRise = 0.55f, SuperDive = 0.35f;
        /// <summary>A swing this long before a magic ball arrives (s) or this long after sends it back.</summary>
        public const float ReturnEarly = 0.45f, ReturnLate = 0.2f;
        /// <summary>A cut landing in a stagger, a taunt, a dizzy head, a wind-up it stopped, knocking a guard aside.</summary>
        public const float StaggerHit = 1.6f, TauntHit = 1.5f, DizzyHit = 1.4f, InterruptHit = 1.25f, BreakHit = 1.1f, TradeHit = 0.6f;
        /// <summary>Share of a cut's push the opponent's shield lets through (Superboks!'s guard lets 8 % of a punch's damage
        /// through; a player's shield lets <see cref="SwordLevel.BlockPush"/> through).</summary>
        public const float FoeBlockPush = 0.06f;
        /// <summary>Closer than this (m) to its edge, a fighter teeters.</summary>
        public const float TeeterZone = 0.45f;
        /// <summary>Blocks within this long (s) of each other are "in a row"; a broken guard stays down this long (s).</summary>
        public const float BreakWindow = 2.5f, GuardBreakTime = 0.9f;
        /// <summary>Sudden death: after this long (s) the platform crumbles under whoever is behind (m a second).</summary>
        public const float SuddenMax = 25f, SuddenCrumble = 0.05f;
        /// <summary>A jump clears a sweep when the head is this far up (m).</summary>
        public const float JumpClear = 0.06f;
        /// <summary>A player's cut into a shield knocks its sword back this long (s; Wii's recoil, shorter: the player can't
        /// be held still); the opponent's cut landing in it counts this much more.</summary>
        public const float PlayerRecoil = 0.45f, RecoilHit = 1.25f;
        /// <summary>A feint leaves at least this much of the wind-up (s) after the blade switches: time to see it.</summary>
        public const float FeintLeft = 0.4f;

        // ------------------------------------------------------------------ the geometry of cuts (metres)

        /// <summary>
        /// Whether <paramref name="a"/> meets a target whose head is at <paramref name="head"/> (x = the target's screen's
        /// right, y up: a duck is negative, a jump positive), <paramref name="r"/> being how close to its line it still
        /// hits (<see cref="SwordLevel.HitRadius"/>). A chop comes down at its aim (aside escapes); a slash sweeps across at
        /// the head's height (under it escapes); a thrust goes at a point (any way off it escapes); a sweep goes at the legs
        /// (only a jump escapes it); the power attacks likewise, bigger.
        /// </summary>
        public static bool Meets(DuelAttack a, Vector2 head, float r)
        {
            var aim = a.Aim;
            switch (a.Cut)
            {
                case Cut.Chop:
                case Cut.Cleave:
                    return Mathf.Abs(head.x - aim.x) <= r;
                case Cut.Smash:
                    return Mathf.Abs(head.x - aim.x) <= r * 1.35f;
                case Cut.Slash:
                    return head.y >= aim.y - r;
                case Cut.Spin:
                    return head.y >= aim.y - r * 1.2f;
                case Cut.Fire:
                    return head.y >= aim.y - r * 1.3f;
                case Cut.Sweep:
                    return head.y < Mathf.Max(JumpClear, r * 0.6f);
                case Cut.Lunge:
                    return (head - aim).magnitude <= r * 1.4f;
                case Cut.Bolt:
                    return (head - aim).magnitude <= r * 1.5f;
                default:   // a thrust
                    return (head - aim).magnitude <= r;
            }
        }

        /// <summary>
        /// A pose that takes the head out of <paramref name="a"/>'s way by <paramref name="move"/> metres, for the simulated
        /// players and the game playing itself (people learn this from the cuts): <paramref name="pick"/> chooses among the
        /// ways out (a step either way, a duck, a jump).
        /// </summary>
        public static DuelPose Escape(DuelAttack a, float move, int pick)
        {
            int either = (pick & 1) == 0 ? -1 : 1;
            DuelPose Lean(int s) => new DuelPose { Lean = s, HeadX = a.Aim.x + s * move };
            DuelPose Duck() => new DuelPose { Duck = true, HeadDrop = move, HeadX = a.Aim.x * 0.5f };
            DuelPose Jump() => new DuelPose { Jump = true, Lift = move * 0.7f };
            switch (a.Cut)
            {
                case Cut.Slash: case Cut.Spin: case Cut.Fire: return Duck();
                case Cut.Sweep: return Jump();
                case Cut.Thrust: case Cut.Lunge: case Cut.Bolt: return pick % 3 == 2 ? Duck() : Lean(either);
                default: return Lean(either);
            }
        }

        /// <summary>Whether the opponent's stance guard <paramref name="guard"/> stops the hero's <paramref name="cut"/>: a flat
        /// shield the chops, an upright one the slashes (the two-handed chop knocks either aside).</summary>
        public static bool Covers(Guard guard, Cut cut) =>
            guard == Guard.High ? cut == Cut.Chop : guard == Guard.Front && cut is Cut.Slash or Cut.Thrust;

        // ------------------------------------------------------------------ the state

        public double Time { get; private set; }
        public DuelPhase Phase { get; private set; } = DuelPhase.Starting;
        public float PhaseTime { get; private set; }
        public int Round { get; private set; } = 1;
        public float RoundClock { get; private set; }
        /// <summary>The clock ran out this round: the platform's ends have fallen away.</summary>
        public bool Sudden { get; private set; }
        /// <summary>The duel's middle along the platform (m, 0 = the platform's middle, + toward the opponent's edge).</summary>
        public float Line { get; private set; }
        /// <summary>The platform's two ends (m): the hero's (behind it, negative) and the opponent's.</summary>
        public float EdgeHero { get; private set; }
        public float EdgeFoe { get; private set; }
        /// <summary>Who was pushed off this round (-1 nobody yet).</summary>
        public int Faller { get; private set; } = -1;
        /// <summary>Who won the duel (-1 not over).</summary>
        public int Winner { get; private set; } = -1;
        public bool HeroWon => Winner == 0;
        /// <summary>A round the hero won without a cut landing on it.</summary>
        public bool CleanRound { get; private set; }

        public readonly List<DuelEvent> Events = new List<DuelEvent>();

        /// <summary>A player's cut on its way: lands at <see cref="Lands"/> on the target (the other fighter).</summary>
        struct Pending
        {
            public int Attacker;
            public double Lands, Seen;
            public DuelAttack Attack;
        }

        readonly List<Pending> _pending = new List<Pending>();
        // a magic ball on its way (the wizard's)
        public bool BoltFlying { get; private set; }
        public double BoltThrown { get; private set; }
        public double BoltArrives { get; private set; }
        public Vector2 BoltAim { get; private set; }
        double _impactAt;
        float _suddenTime;

        public Duel(SwordLevel level, int seed = 1)
        {
            Level = level;
            _rng = new System.Random(seed);
            Hero.Human = true;
            Foe.Human = level.Versus || level.Opponent == null;
            RoundClock = level.RoundSeconds;
            ResetPlatform();
            if (!Foe.Human) InitBrain();
        }

        float Rand() => (float)_rng.NextDouble();

        void ResetPlatform()
        {
            Line = 0f;
            EdgeHero = -Level.Half;
            EdgeFoe = Level.Half;
            Sudden = false;
            _suddenTime = 0f;
            foreach (var f in Fighters) f.Teetering = false;
        }

        /// <summary>Where fighter <paramref name="f"/> stands along the platform (m).</summary>
        public float PositionOf(int f) => f == 0 ? Line - Level.Gap * 0.5f : Line + Level.Gap * 0.5f;

        /// <summary>How much platform fighter <paramref name="f"/> has behind it (m): 0 = at its edge.</summary>
        public float RoomBehind(int f) => f == 0 ? PositionOf(0) - EdgeHero : EdgeFoe - PositionOf(1);

        // ------------------------------------------------------------------ the camera's news

        /// <summary>A player's cut the camera saw at match time <paramref name="time"/>: its kind, the side a slash comes
        /// from (as the target sees it), how fast (torso lengths a second).</summary>
        public void Swing(int fighter, double time, Cut cut, int side, float speed)
        {
            var a = Fighters[fighter];
            if (!a.Human) return;
            a.Swings.Add(time);
            while (a.Swings.Count > 0 && Time - a.Swings[0] > 3.0) a.Swings.RemoveAt(0);
            if (Phase != DuelPhase.Fighting || a.Act is Act.Super or Act.Frozen or Act.Falling or Act.Won or Act.Lost) return;
            var target = Fighters[1 - fighter];
            if (target.Act is Act.Falling or Act.Super) return;
            a.Thrown++;
            var attack = new DuelAttack
            {
                Cut = cut, Side = FromSide(cut) ? (side == 0 ? -1 : side) : 0, Speed = speed, Committed = time,
                // a player aims where the other's head was when they swung
                Aim = target.Human ? HeadAt(target, time) : Vector2.zero,
            };
            a.Attack = attack;
            a.Set(Act.Strike, Travel(cut));
            _pending.Add(new Pending { Attacker = fighter, Lands = Time + Travel(cut), Seen = time, Attack = attack });
            Add(new DuelEvent { Kind = DuelEventKind.Swung, Fighter = 1 - fighter, Attacker = fighter, Cut = cut, Side = attack.Side });
            if (!target.Human) SeesSwing(cut);
        }

        static bool FromSide(Cut cut) => SwordCampaign.FromSide(cut);

        /// <summary>What a player's body showed in a camera sample at match time <paramref name="time"/> (every sample, in
        /// order; keys: every step).</summary>
        public void Pose(int fighter, double time, DuelPose pose)
        {
            var f = Fighters[fighter];
            if (f.Poses.Count > 0 && time < f.Poses[f.Poses.Count - 1].time) time = f.Poses[f.Poses.Count - 1].time;
            f.Poses.Add((time, pose));
            f.LastPose = pose;
            if (f.Human) f.Guard = Time < f.ShieldBrokenUntil ? Guard.Open : pose.Shield;
            while (f.Poses.Count > 2 && Time - f.Poses[1].time > 4.0) f.Poses.RemoveAt(0);
        }

        /// <summary>The camera has told everything player <paramref name="fighter"/> did up to match time
        /// <paramref name="time"/>.</summary>
        public void SawUntil(int fighter, double time)
        {
            var f = Fighters[fighter];
            if (time > f.SawUntil) f.SawUntil = time;
        }

        /// <summary>A player's super from a key (the camera's is both arms up, in <see cref="Pose"/>).</summary>
        public bool Super(int fighter)
        {
            var f = Fighters[fighter];
            var other = Fighters[1 - fighter];
            if (!f.Human || f.Power < 1f || Phase != DuelPhase.Fighting) return false;
            if (f.Act is Act.Super or Act.Frozen or Act.Falling || other.Act is Act.Falling or Act.Super) return false;
            f.Power = 0f;
            f.PowerAnnounced = false;
            f.Supers++;
            f.Set(Act.Super, SuperRise + SuperDive);
            _pending.Clear();
            BoltFlying = false;
            other.Set(Act.Frozen, SuperRise + SuperDive);
            Add(new DuelEvent { Kind = DuelEventKind.SuperStart, Fighter = fighter });
            return true;
        }

        /// <summary>The pose the camera saw of <paramref name="f"/> at match time <paramref name="at"/> (the newest at or before it).</summary>
        static DuelPose PoseAt(Fighter f, double at)
        {
            for (int i = f.Poses.Count - 1; i >= 0; i--)
                if (f.Poses[i].time <= at) return f.Poses[i].pose;
            return f.Poses.Count > 0 ? f.Poses[0].pose : default;
        }

        static Vector2 HeadAt(Fighter f, double at) => f.Poses.Count == 0 ? Vector2.zero : PoseAt(f, at).Head;

        // ------------------------------------------------------------------ the clock

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            Time += dt;
            PhaseTime += dt;
            switch (Phase)
            {
                case DuelPhase.Starting:
                    foreach (var f in Fighters) f.ActTime += dt;
                    if (PhaseTime >= SwordLevel.StartSeconds)
                    {
                        SetPhase(DuelPhase.Fighting);
                        Add(new DuelEvent { Kind = DuelEventKind.RoundStart, Round = Round });
                    }
                    break;
                case DuelPhase.Fighting:
                    Fight(dt);
                    break;
                case DuelPhase.Falling:
                    foreach (var f in Fighters) f.ActTime += dt;
                    if (PhaseTime >= SwordLevel.FallSeconds) RoundOver();
                    break;
                case DuelPhase.Rest:
                    foreach (var f in Fighters) f.ActTime += dt;
                    if (PhaseTime >= SwordLevel.RestSeconds)
                    {
                        Round++;
                        RoundClock = Level.RoundSeconds;
                        ResetPlatform();
                        Faller = -1;
                        foreach (var f in Fighters)
                        {
                            f.Set(Act.Ready, 0f);
                            f.Combo = 0;
                            f.BlocksInRow = 0;
                            f.RoundHitsTaken = 0;
                            f.ShieldBrokenUntil = double.NegativeInfinity;
                            f.RecoilUntil = double.NegativeInfinity;
                        }
                        SetPhase(DuelPhase.Starting);
                        if (!Foe.Human) RoundBegins();
                    }
                    break;
            }
        }

        void SetPhase(DuelPhase phase)
        {
            Phase = phase;
            PhaseTime = 0f;
        }

        void Add(DuelEvent e)
        {
            e.Round = Round;
            Events.Add(e);
        }

        void Fight(float dt)
        {
            foreach (var f in Fighters) f.ActTime += dt;
            // a player's super: rising, then the golden cut
            for (int i = 0; i < 2; i++)
                if (Fighters[i].Act == Act.Super)
                {
                    if (Fighters[i].ActTime >= SuperRise + SuperDive) SuperHit(i);
                    return;
                }
            if (!Sudden)
            {
                RoundClock -= dt;
                if (RoundClock <= 0f)
                {
                    RoundClock = 0f;
                    SuddenDeath();
                }
            }
            else
            {
                _suddenTime += dt;
                if (_suddenTime > SuddenMax)
                {
                    // the platform crumbles under whoever is behind
                    if (Line >= 0f) EdgeFoe -= SuddenCrumble * dt;
                    else EdgeHero += SuddenCrumble * dt;
                    CheckEdges(Line >= 0f ? 1 : 0);
                    if (Phase != DuelPhase.Fighting) return;
                }
            }
            // the camera's super: both arms up with full power
            for (int i = 0; i < 2; i++)
                if (Fighters[i].Human && Fighters[i].Power >= 1f && Fighters[i].LastPose.ArmsUp && Super(i)) return;
            // players' acts that end by themselves
            foreach (var f in Fighters)
                if (f.Human && f.Act is Act.Strike or Act.Recover or Act.Hurt or Act.Staggered or Act.Dizzy or Act.Frozen && f.ActTime >= f.ActLength)
                    f.Set(Act.Ready, 0f);
            // the players' cuts arriving (a player target: once its camera has told the moment, or the wait is over)
            for (int i = 0; i < _pending.Count; i++)
            {
                var p = _pending[i];
                if (p.Lands > Time) continue;
                var target = Fighters[1 - p.Attacker];
                if (target.Human && target.SawUntil < p.Lands - DecideLead && Time - p.Lands < MaxWait) continue;
                _pending.RemoveAt(i--);
                Land(p);
                if (Phase != DuelPhase.Fighting) return;
            }
            if (!Foe.Human) Brain(dt);
            if (Phase == DuelPhase.Fighting) BoltStep();
        }

        // ------------------------------------------------------------------ a cut arrives

        void Land(Pending p)
        {
            var a = Fighters[p.Attacker];
            var t = Fighters[1 - p.Attacker];
            if (t.Act is Act.Falling or Act.Out or Act.Won or Act.Lost or Act.Frozen or Act.Super) return;
            if (ClashesWith(p, t))
            {
                Clash(a, t);
                return;
            }
            var e = new DuelEvent { Kind = DuelEventKind.Landed, Fighter = t.Index, Attacker = a.Index, Cut = p.Attack.Cut, Side = p.Attack.Side };
            if (t.Human) LandOnPlayer(p, a, t, e);
            else LandOnFoe(p, a, t, e);
        }

        /// <summary>The target's own blade arrives together with this cut: the opponent's strike reaching its target within
        /// <see cref="SwordLevel.ClashWindow"/>, or the other player's cut landing that close.</summary>
        bool ClashesWith(Pending p, Fighter t)
        {
            if (!t.Human)
            {
                if (!Cross(p.Attack.Cut, t.Attack.Cut)) return false;
                if (t.Act == Act.Impact) return p.Lands - _impactAt <= Level.ClashWindow;
                if (t.Act == Act.Strike) return t.ActLength - t.ActTime <= Level.ClashWindow;
                return false;
            }
            for (int i = 0; i < _pending.Count; i++)
                if (_pending[i].Attacker == t.Index && Math.Abs(_pending[i].Lands - p.Lands) <= Level.ClashWindow
                    && Cross(p.Attack.Cut, _pending[i].Attack.Cut))
                {
                    _pending.RemoveAt(i);
                    return true;
                }
            return false;
        }

        /// <summary>Two cuts whose blades meet: both coming down (a chop into a chop), or both across (a slash into a slash,
        /// a sweep, a thrust); a chop and a slash pass each other.</summary>
        public static bool Cross(Cut a, Cut b) => Down(a) == Down(b);

        static bool Down(Cut c) => c is Cut.Chop or Cut.Cleave or Cut.Smash;

        /// <summary>Two blades met: both bounce back, nobody is pushed; the players gain a little power.</summary>
        void Clash(Fighter a, Fighter t)
        {
            a.Clashes++;
            t.Clashes++;
            foreach (var f in new[] { a, t })
            {
                if (f.Human)
                {
                    AddPower(f, Level.PowerClash);
                    f.Set(Act.Recover, ClashTime);
                }
                else
                {
                    // its blade bounced: it gathers itself a moment and (the stronger, the surer) cuts again at once
                    CancelAttack(Act.Recover, ClashTime * 0.5f);
                    if (!Passive && Rand() < 0.3f + 0.6f * Level.Smart) _counterNext = true;
                }
            }
            Add(new DuelEvent { Kind = DuelEventKind.Clash, Fighter = t.Index, Attacker = a.Index, Cut = a.Attack.Cut, Outcome = Outcome.Clashed });
        }

        /// <summary>A player's cut arrives at the opponent: its sidestep, its cover, its shield, else it lands (more into an
        /// opening).</summary>
        void LandOnFoe(Pending p, Fighter a, Fighter t, DuelEvent e)
        {
            var cut = p.Attack.Cut;
            float push = Level.PushOnFoe * SwordLevel.PushOf(cut) * Level.SpeedBonus(p.Attack.Speed);
            var cls = SwordLevel.ClassOf(p.Attack.Speed);
            e.Class = cls;
            if (t.Act == Act.Slipping)
            {
                e.Outcome = Outcome.Missed;
                t.Defended++;
                _bounced++;
                Add(e);
                return;
            }
            bool broke = false, coverBroken = false;
            if (t.Act == Act.Covering)
            {
                if (cut == Cut.Cleave) coverBroken = broke = true;
                else
                {
                    Block(e, a, t, push);
                    return;
                }
            }
            else if (t.Act is Act.Ready or Act.Blocking || t.Act == Act.WindUp && t.ActTime < t.ActLength * GuardedWindUp || Gathered(t))
            {
                if (Covers(t.Guard, cut))
                {
                    Block(e, a, t, push);
                    return;
                }
                if (cut == Cut.Cleave && t.Guard != Guard.Open) broke = true;
            }
            float mult = 1f;
            bool counter = false;
            switch (t.Act)
            {
                case Act.WindUp:
                    if (!t.Attack.Power && Rand() < Level.InterruptChance)
                    {
                        mult = InterruptHit;
                        counter = true;
                        e.Outcome = Outcome.Interrupted;
                    }
                    break;
                case Act.Staggered: mult = StaggerHit; counter = true; break;
                case Act.Taunt: mult = TauntHit; counter = true; break;
                case Act.Dizzy: mult = DizzyHit; break;
                case Act.Throwing: mult = InterruptHit; counter = true; break;
                // a trade: its own cut is on its way, it's braced behind it
                case Act.Strike: case Act.Impact: mult = TradeHit; break;
            }
            if (broke)
            {
                mult = Mathf.Max(mult, BreakHit);
                counter = true;
                e.Outcome = Outcome.Broken;
                if (coverBroken) a.CoversBroken++;
                else a.GuardsBroken++;
            }
            // a cut into an opening or a broken guard lands hard whatever its speed
            if (counter && cls == HitClass.Small) e.Class = cls = HitClass.Medium;
            if (cls == HitClass.Big) a.BigHits++;
            push *= mult;
            Landed(a, t, e, push, counter);
            if (Phase != DuelPhase.Fighting) return;
            TookCut(cut, e.Outcome == Outcome.Interrupted, broke, cls);
        }

        /// <summary>The second half of a flinch: it has gathered itself, its shield is back where it was (a flurry doesn't
        /// keep it flinching for ever: its shield and its mind come back between cuts).</summary>
        static bool Gathered(Fighter t) => t.Act == Act.Hurt && t.ActTime >= t.ActLength * 0.5f;

        /// <summary>A cut arrives at a player (two players): what their camera saw just before decides.</summary>
        void LandOnPlayer(Pending p, Fighter a, Fighter t, DuelEvent e)
        {
            var attack = p.Attack;
            float push = (a.Index == 0 ? Level.PushOnFoe : Level.PushOnHero) * SwordLevel.PushOf(attack.Cut) * Level.SpeedBonus(attack.Speed);
            var outcome = Defend(t, attack, p.Lands - DecideLead, out var head);
            e.Aim = attack.Aim;
            e.Head = head;
            e.Class = SwordLevel.ClassOf(attack.Speed);
            switch (outcome)
            {
                case Outcome.Dodged:
                    t.Dodges++;
                    AddPower(t, Level.PowerDodge);
                    e.Outcome = Outcome.Dodged;
                    Add(e);
                    // the cutter is off balance: the other's counter
                    a.Set(Act.Staggered, Level.Staggered);
                    return;
                case Outcome.Blocked:
                    Block(e, a, t, push);
                    return;
                case Outcome.Broken:
                    e.Outcome = Outcome.Broken;
                    a.GuardsBroken++;
                    BreakShield(t);
                    Landed(a, t, e, push * BreakHit, true);
                    return;
            }
            bool counter = t.Act is Act.Staggered or Act.Recover && t.ActTime < t.ActLength;
            if (t.Act == Act.Staggered) push *= StaggerHit;
            else if (t.Act == Act.Dizzy) push *= DizzyHit;
            if (counter && e.Class == HitClass.Small) e.Class = HitClass.Medium;
            if (e.Class == HitClass.Big) a.BigHits++;
            e.Outcome = Outcome.Hit;
            Landed(a, t, e, push, counter);
            if (Phase == DuelPhase.Fighting && t.Act is Act.Ready or Act.Strike) t.Set(Act.Hurt, SwordLevel.HurtOf(e.Class));
        }

        /// <summary>A cut landed: the push, the combo, the power, the stats.</summary>
        void Landed(Fighter a, Fighter t, DuelEvent e, float push, bool counter)
        {
            a.Landed++;
            if (counter) a.Counters++;
            t.HitsTaken++;
            t.RoundHitsTaken++;
            a.Combo = Time - a.LastLanded <= ComboGap ? a.Combo + 1 : 1;
            a.LastLanded = Time;
            a.BestCombo = Math.Max(a.BestCombo, a.Combo);
            t.Combo = 0;
            if (a.Human) AddPower(a, counter ? Level.PowerCounter : Level.PowerHit);
            e.Push = push;
            e.Counter = counter;
            e.CoverBroken = e.Outcome == Outcome.Broken && t.Act == Act.Covering;
            e.Combo = a.Combo;
            if (e.Outcome != Outcome.Interrupted && e.Outcome != Outcome.Broken) e.Outcome = Outcome.Hit;
            Add(e);
            Push(t.Index, push);
        }

        /// <summary>Into a shield that stops it: the blocker slides back a little (three in a row within
        /// <see cref="BreakWindow"/> knock a player's shield aside).</summary>
        void Block(DuelEvent e, Fighter a, Fighter t, float push)
        {
            a.Blocked++;
            if (t.Human)
            {
                t.Blocks++;
                AddPower(t, Level.PowerBlock);
            }
            else t.Defended++;
            e.Outcome = Outcome.Blocked;
            // a player behind a shield slides back (hiding behind it isn't a way to win); the opponent hardly
            e.Push = push * (t.Human ? Level.BlockPush : FoeBlockPush);
            Add(e);
            Push(t.Index, e.Push);
            if (Phase != DuelPhase.Fighting) return;
            // Wii's recoil: the cutter's sword is knocked back off the shield. A player's for a moment (an opponent's cut
            // landing in it counts as a counter); the opponent's in AfterAttack, the other player's (versus) here: staggered,
            // the blocker's moment to strike
            if (a.Human)
            {
                a.Recoils++;
                a.RecoilUntil = Time + PlayerRecoil;
                if (t.Human && a.Act is not (Act.Super or Act.Frozen or Act.Falling)) a.Set(Act.Staggered, Level.Recoil);
                Add(new DuelEvent { Kind = DuelEventKind.Recoil, Fighter = a.Index, Attacker = t.Index, Cut = e.Cut, Side = e.Side });
            }
            if (!t.Human)
            {
                CutBlocked();
                return;
            }
            t.BlocksInRow = Time - t.LastBlocked <= BreakWindow ? t.BlocksInRow + 1 : 1;
            t.LastBlocked = Time;
            if (t.BlocksInRow >= Level.BlocksToBreak) BreakShield(t);
        }

        /// <summary>A player's shield knocked aside: it stops nothing for <see cref="GuardBreakTime"/>, the player staggers.</summary>
        void BreakShield(Fighter t)
        {
            t.BlocksInRow = 0;
            t.ShieldBrokenUntil = Time + GuardBreakTime;
            t.Guard = Guard.Open;
            t.Set(Act.Staggered, GuardBreakTime);
            Add(new DuelEvent { Kind = DuelEventKind.GuardBroken, Fighter = t.Index });
            // the opponent sees the opening: a quick cut while the shield is down
            if (t.Index == 0 && !Foe.Human && !Passive) _counterNext = true;
        }

        void AddPower(Fighter f, float amount)
        {
            if (!f.Human || f.Act is Act.Super) return;
            f.Power = Mathf.Min(1f, f.Power + amount);
            if (f.Power >= 1f && !f.PowerAnnounced)
            {
                f.PowerAnnounced = true;
                Add(new DuelEvent { Kind = DuelEventKind.PowerFull, Fighter = f.Index });
            }
        }

        void SuperHit(int fighter)
        {
            var f = Fighters[fighter];
            var other = Fighters[1 - fighter];
            f.Set(Act.Ready, 0f);
            float push = Level.SuperPush;
            Add(new DuelEvent { Kind = DuelEventKind.SuperHit, Fighter = other.Index, Attacker = fighter, Push = push });
            other.HitsTaken++;
            other.RoundHitsTaken++;
            Push(other.Index, push);
            if (Phase != DuelPhase.Fighting) return;
            if (other.Human) other.Set(Act.Staggered, Level.DizzyTime);
            else
            {
                other.Set(Act.Dizzy, Level.DizzyTime);
                Hold(Level.DizzyTime + 0.6f);
            }
        }

        // ------------------------------------------------------------------ the opponent's cuts arrive

        /// <summary>The opponent's blade at the player: where the head was and the shield just before decides.</summary>
        void Resolve()
        {
            var t = Hero;
            var a = Foe.Attack;
            var outcome = Defend(t, a, _impactAt - DecideLead, out var head);
            var e = new DuelEvent
            {
                Kind = DuelEventKind.Landed, Fighter = 0, Attacker = 1, Cut = a.Cut, Side = a.Side, Outcome = outcome, Aim = a.Aim, Head = head,
            };
            float push = Level.PushOnHero * SwordLevel.PushOf(a.Cut);
            e.Class = a.Power ? HitClass.Big : a.Quick ? HitClass.Small : HitClass.Medium;
            switch (outcome)
            {
                case Outcome.Dodged:
                    t.Dodges++;
                    AddPower(t, Level.PowerDodge);
                    Add(e);
                    break;
                case Outcome.Blocked:
                    Block(e, Foe, t, push);
                    break;
                default:
                    e.Outcome = Outcome.Hit;
                    // into a sword knocked back off its shield: a counter (Wii's recoil, the other way round)
                    bool counter = _impactAt < t.RecoilUntil;
                    if (counter)
                    {
                        push *= RecoilHit;
                        if (e.Class == HitClass.Small) e.Class = HitClass.Medium;
                    }
                    Landed(Foe, t, e, push, counter);
                    break;
            }
            if (Phase != DuelPhase.Fighting) return;
            AfterAttack(a, outcome);
        }

        /// <summary>What a player's defence does against <paramref name="a"/>, judged on what the camera saw from
        /// <see cref="SwordLevel.DefenceWindow"/> before <paramref name="decide"/> up to it: the head out of the cut's way at
        /// any moment = dodged; else a shield that stops it = blocked (a two-handed chop knocks a raised shield aside:
        /// <see cref="Outcome.Broken"/>). <paramref name="head"/> is where the head was (its escape, if it escaped).</summary>
        Outcome Defend(Fighter t, DuelAttack a, double decide, out Vector2 head)
        {
            bool stops = false, raised = false, escaped = false, any = false;
            head = Vector2.zero;
            double from = decide - Level.DefenceWindow;
            bool broken = decide < t.ShieldBrokenUntil;
            for (int i = t.Poses.Count - 1; i >= 0; i--)
            {
                var (time, p) = t.Poses[i];
                if (time > decide) continue;
                if (!any) head = p.Head;
                any = true;
                if (!broken)
                {
                    stops |= SwordCampaign.ShieldStops(p.Shield, a.Cut, Level.ShieldExact);
                    raised |= p.Shield != Guard.Open;
                }
                if (!escaped && !Meets(a, p.Head, Level.HitRadius))
                {
                    escaped = true;
                    head = p.Head;
                }
                if (time <= from) break;
            }
            if (!any && !Meets(a, Vector2.zero, Level.HitRadius)) escaped = true;
            if (escaped) return Outcome.Dodged;
            if (stops) return Outcome.Blocked;
            if (raised && a.Cut == Cut.Cleave) return Outcome.Broken;
            return Outcome.Hit;
        }

        // ------------------------------------------------------------------ magic balls

        void Throw()
        {
            BoltFlying = true;
            BoltThrown = Time;
            BoltArrives = Time + Level.BoltFlight;
            BoltAim = Foe.Attack.Aim;
            Foe.Set(Act.Throwing, 0.55f);
            Add(new DuelEvent { Kind = DuelEventKind.BoltThrown, Fighter = 0, Attacker = 1, Cut = Cut.Bolt, Aim = BoltAim });
            Hold(Level.BoltFlight + 0.4f);
        }

        void BoltStep()
        {
            if (!BoltFlying || Time < BoltArrives) return;
            // wait for the camera's news about the moment it arrives
            if (Hero.SawUntil < BoltArrives + ReturnLate && Time - BoltArrives < MaxWait) return;
            BoltFlying = false;
            bool swung = false;
            foreach (double t in Hero.Swings)
                if (t >= BoltArrives - ReturnEarly && t <= BoltArrives + ReturnLate) swung = true;
            var e = new DuelEvent { Kind = DuelEventKind.BoltAt, Fighter = 0, Attacker = 1, Cut = Cut.Bolt, Aim = BoltAim };
            if (swung)
            {
                e.Outcome = Outcome.Returned;
                Hero.BoltsReturned++;
                Add(e);
                AddPower(Hero, Level.PowerDodge * 1.5f);
                float push = Level.PushOnFoe * 2.2f;
                Add(new DuelEvent { Kind = DuelEventKind.BoltBack, Fighter = 1, Attacker = 0, Push = push, Counter = true });
                Foe.HitsTaken++;
                Push(1, push);
                if (Phase != DuelPhase.Fighting) return;
                if (Foe.Act is Act.Ready or Act.Recover or Act.Throwing) Foe.Set(Act.Hurt, 0.7f);
                return;
            }
            var a = new DuelAttack { Cut = Cut.Bolt, Aim = BoltAim };
            var outcome = Defend(Hero, a, BoltArrives - DecideLead, out var head);
            e.Head = head;
            if (outcome == Outcome.Dodged)
            {
                e.Outcome = Outcome.Dodged;
                Hero.Dodges++;
                AddPower(Hero, Level.PowerDodge);
                Add(e);
                return;
            }
            e.Outcome = Outcome.Hit;
            float bp = Level.PushOnHero * SwordLevel.PushOf(Cut.Bolt);
            e.Push = bp;
            Hero.HitsTaken++;
            Hero.RoundHitsTaken++;
            Add(e);
            Push(0, bp);
        }

        // ------------------------------------------------------------------ the platform

        /// <summary>Fighter <paramref name="target"/> slides back <paramref name="metres"/>; past its edge it falls in.</summary>
        void Push(int target, float metres)
        {
            if (metres <= 0f) return;
            Line += target == 1 ? metres : -metres;
            CheckEdges(target);
        }

        void CheckEdges(int target)
        {
            if (PositionOf(1) > EdgeFoe)
            {
                RingOut(1);
                return;
            }
            if (PositionOf(0) < EdgeHero)
            {
                RingOut(0);
                return;
            }
            var f = Fighters[target];
            float room = RoomBehind(target);
            if (!f.Teetering && room < TeeterZone)
            {
                f.Teetering = true;
                Add(new DuelEvent { Kind = DuelEventKind.Teeter, Fighter = target });
            }
            for (int i = 0; i < 2; i++)
                if (Fighters[i].Teetering && RoomBehind(i) > TeeterZone + 0.15f) Fighters[i].Teetering = false;
        }

        /// <summary>Fighter <paramref name="f"/> went over its edge: the fall, the splash; the round is the other's.</summary>
        void RingOut(int f)
        {
            _pending.Clear();
            BoltFlying = false;
            Faller = f;
            var fell = Fighters[f];
            var stood = Fighters[1 - f];
            fell.Falls++;
            fell.Set(Act.Falling, SwordLevel.FallSeconds);
            stood.Set(Act.Ready, 0f);
            SetPhase(DuelPhase.Falling);
            Add(new DuelEvent { Kind = DuelEventKind.RingOut, Fighter = f });
        }

        /// <summary>The clock ran out: the platform's ends fall away until each has <see cref="SwordLevel.SuddenRoom"/> behind
        /// it; the round goes on until someone falls.</summary>
        void SuddenDeath()
        {
            Sudden = true;
            _suddenTime = 0f;
            EdgeHero = Mathf.Max(EdgeHero, PositionOf(0) - Level.SuddenRoom);
            EdgeFoe = Mathf.Min(EdgeFoe, PositionOf(1) + Level.SuddenRoom);
            Add(new DuelEvent { Kind = DuelEventKind.SuddenDeath });
        }

        void RoundOver()
        {
            int winner = 1 - Faller;
            var w = Fighters[winner];
            w.Wins++;
            if (winner == 0 && Hero.RoundHitsTaken == 0) CleanRound = true;
            Add(new DuelEvent { Kind = DuelEventKind.RoundEnd, Fighter = winner });
            if (w.Wins >= Level.RoundsToWin)
            {
                Finish(winner);
                return;
            }
            Fighters[Faller].Set(Act.Ready, 0f);
            SetPhase(DuelPhase.Rest);
            Add(new DuelEvent { Kind = DuelEventKind.Rest, Fighter = winner });
        }

        void Finish(int winner)
        {
            Winner = winner;
            _pending.Clear();
            BoltFlying = false;
            SetPhase(DuelPhase.Over);
            Fighters[winner].Set(Act.Won, 0f);
            Fighters[1 - winner].Set(Act.Lost, 0f);
            Add(new DuelEvent { Kind = DuelEventKind.Over, Fighter = winner });
        }

        /// <summary>The stars a won duel earns: one for the win, one for never falling in, one for a round won without being
        /// cut.</summary>
        public int Stars
        {
            get
            {
                if (Phase != DuelPhase.Over || !HeroWon) return 0;
                int stars = 1;
                if (Hero.Falls == 0) stars++;
                if (CleanRound) stars++;
                return stars;
            }
        }

        // ------------------------------------------------------------------ test hooks

        /// <summary>Test hook: a player's power.</summary>
        public void SetPower(int fighter, float power) => Fighters[fighter].Power = Mathf.Clamp01(power);

        /// <summary>Test hook: where the duel stands on the platform.</summary>
        public void SetLine(float line) => Line = line;

        /// <summary>Test hook: player <paramref name="fighter"/>'s sword knocked back for <paramref name="seconds"/> from now.</summary>
        public void SetRecoil(int fighter, float seconds) => Fighters[fighter].RecoilUntil = Time + seconds;

        /// <summary>Test hook: the opponent holds <paramref name="guard"/> for a long while and doesn't attack on its own.</summary>
        public void HoldGuard(Guard guard, float seconds = 100f)
        {
            Foe.Guard = guard;
            _guardUntil = Time + seconds;
            Hold(seconds);
        }

        /// <summary>Test hook: the opponent starts <paramref name="cut"/> now, aimed where the hero's head is (or at
        /// <paramref name="aim"/>, fixed at once).</summary>
        public void Throw(Cut cut, int side = 0, int follow = 0, Vector2? aim = null)
        {
            if (Phase != DuelPhase.Fighting || Foe.Human) return;
            Begin(new DuelAttack { Cut = cut, Side = FromSide(cut) ? (side == 0 ? -1 : side) : 0, Follow = follow }, aim);
        }

        /// <summary>Test hook: skips to the fighting (after the horn).</summary>
        public void Begin()
        {
            while (Phase == DuelPhase.Starting) Step(0.05f);
        }

        /// <summary>Test hook: the round clock.</summary>
        public void SetClock(float seconds) => RoundClock = seconds;
    }
}
