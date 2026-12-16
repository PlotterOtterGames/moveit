using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword
{
    public enum ShowdownPhase
    {
        /// <summary>"Wave N" (or the stage's name): nobody attacks yet.</summary>
        Starting,
        Fighting,
        /// <summary>A wave cut down: balloons rise (a cut pops one: a heart back), then the next wave.</summary>
        Breather,
        /// <summary>The champion leaps onto the walkway: its name.</summary>
        BossIn,
        /// <summary>The boss is down (won) or the hearts are gone (lost).</summary>
        Over,
    }

    /// <summary>Where an enemy is on the walkway.</summary>
    public enum EnemyPlace
    {
        /// <summary>Its wave hasn't room for it on the walkway yet.</summary>
        Offstage,
        /// <summary>Leaping up onto the walkway's far end (<see cref="ShowdownLevel.ArriveSeconds"/>).</summary>
        Arriving,
        /// <summary>Waiting its turn behind the one in front of the hero.</summary>
        Queued,
        /// <summary>Stepping up to the hero (<see cref="ShowdownLevel.StepSeconds"/>).</summary>
        Stepping,
        /// <summary>In front of the hero: the one the hero's cuts reach, the only one that attacks.</summary>
        Engaged,
        /// <summary>Knocked off the walkway: the tumble, the splash.</summary>
        Falling,
        Gone,
    }

    /// <summary>One enemy of a Showdown stage.</summary>
    public sealed class Enemy
    {
        public readonly int Id;
        public readonly EnemyKind Kind;
        /// <summary>Its wave (the boss: <see cref="ShowdownLevel.Waves"/>.Length).</summary>
        public readonly int Wave;
        /// <summary>Which of its kind's looks it wears (the view's).</summary>
        public readonly int Look;
        public EnemyPlace Place { get; internal set; } = EnemyPlace.Offstage;
        /// <summary>How long in <see cref="Place"/> (s).</summary>
        public float PlaceTime { get; internal set; }
        /// <summary>Its slot in the queue (1 = right behind the engaged one).</summary>
        public int Slot { get; internal set; }
        /// <summary>Where it stands along the walkway (m), and where it was when it started moving there.</summary>
        public float Z { get; internal set; }
        internal float FromZ;
        public int Life { get; internal set; }
        public int MaxLife { get; internal set; }
        /// <summary>What it does (the same acts as the duel's opponent, posed the same way).</summary>
        public Act Act { get; internal set; } = Act.Ready;
        public float ActTime { get; internal set; }
        public float ActLength { get; internal set; }
        public DuelAttack Attack { get; internal set; }
        /// <summary>Its shield's place (guards and the boss).</summary>
        public Guard Guard { get; internal set; } = Guard.Open;
        /// <summary>Knocked off from this side (-1 the hero's left, 1 right): which way it tumbles.</summary>
        public int FallSide { get; internal set; }
        internal double NextAttack, GuardUntil;
        internal bool Committed, CounterNext;
        internal float CommitAt;

        public bool Down => Place is EnemyPlace.Falling or EnemyPlace.Gone;
        public bool Boss => Kind == EnemyKind.Boss;
        /// <summary>Carries a shield (a buckler, a big round one, a kite) and stands behind it when it's up (every kind but
        /// the long-legged ones, whose weapon takes both hands).</summary>
        public bool HasShield => Kind != EnemyKind.Tall;

        public Enemy(int id, EnemyKind kind, int wave, int look, int life)
        {
            Id = id;
            Kind = kind;
            Wave = wave;
            Look = look;
            Life = MaxLife = life;
        }

        internal void Set(Act act, float length)
        {
            Act = act;
            ActTime = 0f;
            ActLength = length;
        }

        internal void Move(EnemyPlace place)
        {
            Place = place;
            PlaceTime = 0f;
            FromZ = Z;
        }
    }

    /// <summary>A balloon rising out of the water after a wave: a cut pops it (a heart back, or power).</summary>
    public sealed class Balloon
    {
        public readonly int Id;
        /// <summary>Across (m, the hero's right +) and how long it has been rising (s).</summary>
        public readonly float X;
        public float Age { get; internal set; }
        public bool Popped { get; internal set; }
        public readonly int Colour;
        public Balloon(int id, float x, int colour) { Id = id; X = x; Colour = colour; }
        /// <summary>Its height over the walkway (m): it rises to the hero's sword and bobs there.</summary>
        public float Height => Mathf.Min(1.25f, 0.2f + Age * 1.1f) + 0.05f * Mathf.Sin(Age * 3f + Id);
    }

    public enum ShowdownEventKind
    {
        WaveStart, BreatherStart, BossIn,
        /// <summary>An enemy leaps onto the walkway (<see cref="ShowdownEvent.Enemy"/>).</summary>
        Arrive,
        /// <summary>An enemy steps up in front of the hero.</summary>
        StepUp,
        /// <summary>The hero swung (the cut lands <see cref="Duel.Travel"/> later).</summary>
        Swung,
        /// <summary>The hero's cut arrived: <see cref="ShowdownEvent.Outcome"/> (Hit, Interrupted, Broken, Blocked, Missed).</summary>
        Cut,
        /// <summary>An enemy's life ran out: off the walkway it goes.</summary>
        KnockedOut,
        /// <summary>An enemy's wind-up (its tell) began; its cut on its way.</summary>
        WindUp, Strike,
        /// <summary>An enemy's cut arrived at the hero: Hit, Blocked or Dodged.</summary>
        Attacked,
        /// <summary>The two blades met.</summary>
        Clash,
        /// <summary>The hero's cut bounced off a shield: its sword knocked back (Wii's recoil).</summary>
        Recoil,
        /// <summary>The enemy's cut went into the hero's shield, or met nothing: it's open (a cut now counts double).</summary>
        Opened,
        /// <summary>A guard (or the boss) changed where its shield is.</summary>
        GuardChange,
        HeartLost, HeartGained,
        /// <summary>The combo reached 5, 10, 20, 30...</summary>
        Combo,
        BalloonUp, BalloonPopped,
        PowerFull, SuperStart, SuperHit,
        Won, Lost,
    }

    public struct ShowdownEvent
    {
        public ShowdownEventKind Kind;
        /// <summary>The enemy it is about (its <see cref="Enemy.Id"/>; -1 none).</summary>
        public int Enemy;
        public Cut Cut;
        public int Side;
        public Outcome Outcome;
        public HitClass Class;
        /// <summary>A cut's damage; the combo; the hearts left; the wave.</summary>
        public int Damage, Combo, Hearts, Wave;
        /// <summary>A cut into an opening (a recoil, a stumble): counts double.</summary>
        public bool Counter;
    }

    /// <summary>
    /// One Showdown stage (2026-12-08), after Wii Sports Resort's Showdown (docs/wii-sword.md): a path's place, waves of
    /// simple enemies coming along the walkway, each with a long readable wind-up; cut them down into the water, block or
    /// dodge their cuts, hearts, combos counted (5, 10, 20...), balloons between waves, the place's champion at the end.
    /// Built for a camera and a child, with the duel's rules and nothing else: one enemy at a time stands in front of the
    /// hero (the rest wait their turn behind it); its cut is the duel's (<see cref="Duel.Meets"/>, the shield's two places,
    /// <see cref="SwordCampaign.ShieldStops"/>), judged on what the camera saw just before the blade arrives, the impact
    /// waiting for the camera's news (<see cref="Duel.MaxWait"/>); the hero's cuts are the camera's (<see cref="DuelMoves"/>)
    /// and land <see cref="Duel.Travel"/> after it saw them. No prompts: the enemies' bodies show what comes.
    /// <list type="bullet">
    /// <item><b>Enemies</b> (<see cref="EnemyKind"/>): soldiers fall to one cut, brutes and tall ones to two (a hard cut
    /// counts two), guards hold a shield (cut where it isn't; two hands break it; a cut into it bounces and it strikes back),
    /// the boss many, its power attack through any shield. None of them guards against a cut on its way (Wii's never do):
    /// a cut in its wind-up stops the attack.</item>
    /// <item><b>Defending</b>: a block or a dodge leaves the enemy open (Wii's recoil, a stumble): the next cut counts
    /// double. A cut that lands on the hero costs a heart; no hearts left, the stage is lost.</item>
    /// <item><b>The super</b>: knocked-out enemies, blocks and dodges fill the power; full, both arms up = the golden cut
    /// that knocks every enemy on the walkway into the water (three cuts on the boss).</item>
    /// </list>
    /// Pure logic: <see cref="Step"/> runs it; the game feeds the camera's news with the stage time it saw it
    /// (<see cref="Swing"/>, <see cref="Pose"/>, <see cref="SawUntil"/>); tests feed simulated players.
    /// </summary>
    public sealed class Showdown
    {
        public readonly ShowdownLevel Level;
        readonly System.Random _rng;
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public readonly List<Balloon> Balloons = new List<Balloon>();
        public readonly List<ShowdownEvent> Events = new List<ShowdownEvent>();

        /// <summary>A balloon is in reach (any cut pops it) once it has risen this high over the walkway (m).</summary>
        public const float BalloonReach = 0.7f;
        /// <summary>A cut into an opening (a recoil, a stumble) counts this many.</summary>
        public const int CounterDamage = 2;
        /// <summary>The super's cuts on the boss.</summary>
        public const int SuperDamage = 3;
        public const float SuperRise = Duel.SuperRise, SuperDive = Duel.SuperDive;

        public double Time { get; private set; }
        public ShowdownPhase Phase { get; private set; } = ShowdownPhase.Starting;
        public float PhaseTime { get; private set; }
        /// <summary>The wave being fought (the boss: <see cref="ShowdownLevel.Waves"/>.Length).</summary>
        public int Wave { get; private set; }
        public int Hearts { get; private set; }
        public int HeartsLost { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public float Power { get; private set; }
        public bool Won => Phase == ShowdownPhase.Over && Hearts > 0;
        /// <summary>The hero: what it does (posed from it), how long, how long that lasts.</summary>
        public Act HeroAct { get; private set; } = Act.Ready;
        public float HeroActTime { get; private set; }
        public float HeroActLength { get; private set; }
        /// <summary>The hero's cut bounced off a shield: its sword is knocked back until then (stage time).</summary>
        public double RecoilUntil { get; private set; } = double.NegativeInfinity;
        public DuelPose LastPose { get; private set; }
        /// <summary>The enemy in front of the hero (null while the next steps up).</summary>
        public Enemy Engaged { get; private set; }
        public Enemy BossEnemy { get; private set; }

        // stats
        public int Thrown { get; private set; }
        public int Landed { get; private set; }
        public int KnockedOut { get; private set; }
        public int Blocks { get; private set; }
        public int Dodges { get; private set; }
        public int HitsTaken { get; private set; }
        public int Bounced { get; private set; }
        /// <summary>Cuts swung while the hero's sword was knocked back (dropped).</summary>
        public int Recoiling { get; private set; }
        public int Counters { get; private set; }
        public int BigHits { get; private set; }
        public int Clashes { get; private set; }
        public int Supers { get; private set; }
        public int BalloonsPopped { get; private set; }
        public int EnemyAttacks { get; private set; }

        struct Pending
        {
            public double Lands, Seen;
            public Cut Cut;
            public int Side;
            public float Speed;
        }

        readonly List<Pending> _pending = new List<Pending>();
        readonly List<(double time, DuelPose pose)> _poses = new List<(double, DuelPose)>();
        readonly List<double> _swings = new List<double>();
        double _sawUntil = double.NegativeInfinity, _impactAt, _invulnerableUntil = double.NegativeInfinity;
        bool _powerAnnounced;
        int _nextId, _nextBalloon, _balloonsLeft;
        float _balloonClock;
        readonly int[] _looks = new int[5];

        public Showdown(ShowdownLevel level, int seed = 1)
        {
            Level = level;
            _rng = new System.Random(seed);
            Hearts = level.Hearts;
            Wave = 0;
            Add(new ShowdownEvent { Kind = ShowdownEventKind.WaveStart, Wave = 0 });
        }

        float Rand() => (float)_rng.NextDouble();

        float Gauss()
        {
            float u = Mathf.Max(1e-6f, Rand()), v = Rand();
            return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * v);
        }

        void Add(ShowdownEvent e)
        {
            if (e.Wave == 0) e.Wave = Wave;
            e.Hearts = Hearts;
            if (e.Kind != ShowdownEventKind.Swung && e.Kind != ShowdownEventKind.Combo) e.Combo = Combo;
            Events.Add(e);
        }

        void Set(ShowdownPhase phase)
        {
            Phase = phase;
            PhaseTime = 0f;
        }

        void SetHero(Act act, float length)
        {
            HeroAct = act;
            HeroActTime = 0f;
            HeroActLength = length;
        }

        /// <summary>Where the slot <paramref name="slot"/> of the queue stands (0 = in front of the hero).</summary>
        public static float SlotZ(int slot) => ShowdownLevel.HeroZ + ShowdownLevel.Gap + slot * ShowdownLevel.QueueGap;

        /// <summary>Where enemies leap up onto the walkway from (m along it).</summary>
        public static float FarZ => SlotZ(ShowdownLevel.OnWalkway - 1) + 0.6f;

        public Enemy Find(int id)
        {
            foreach (var e in Enemies) if (e.Id == id) return e;
            return null;
        }

        /// <summary>How many enemies of the stage are still to be cut down (the boss included).</summary>
        public int Remaining
        {
            get
            {
                int n = Level.EnemyCount;
                foreach (var e in Enemies) if (e.Down) n--;
                return n;
            }
        }

        // ------------------------------------------------------------------ the camera's news

        /// <summary>A cut the camera saw at stage time <paramref name="time"/>: its kind, the side a slash comes from (as the
        /// enemy sees it), how fast (torso lengths a second).</summary>
        public void Swing(double time, Cut cut, int side, float speed)
        {
            _swings.Add(time);
            while (_swings.Count > 0 && Time - _swings[0] > 3.0) _swings.RemoveAt(0);
            if (Phase == ShowdownPhase.Over || HeroAct == Act.Super) return;
            // the sword knocked back off a shield (Wii's recoil): no cut until it's back
            if (time < RecoilUntil)
            {
                Recoiling++;
                return;
            }
            Thrown++;
            if (HeroAct is Act.Ready or Act.Recover) SetHero(Act.Strike, Duel.Travel(cut));
            _pending.Add(new Pending { Lands = Time + Duel.Travel(cut), Seen = time, Cut = cut, Side = SwordCampaign.FromSide(cut) ? (side == 0 ? -1 : side) : 0, Speed = speed });
            Add(new ShowdownEvent { Kind = ShowdownEventKind.Swung, Enemy = Engaged?.Id ?? -1, Cut = cut, Side = side });
        }

        /// <summary>What the player's body showed in a camera sample at stage time <paramref name="time"/> (every sample, in
        /// order).</summary>
        public void Pose(double time, DuelPose pose)
        {
            if (_poses.Count > 0 && time < _poses[_poses.Count - 1].time) time = _poses[_poses.Count - 1].time;
            _poses.Add((time, pose));
            LastPose = pose;
            while (_poses.Count > 2 && Time - _poses[1].time > 4.0) _poses.RemoveAt(0);
        }

        /// <summary>The camera has told everything the player did up to stage time <paramref name="time"/>.</summary>
        public void SawUntil(double time)
        {
            if (time > _sawUntil) _sawUntil = time;
        }

        /// <summary>The super from a key (the camera's is both arms up, in <see cref="Pose"/>).</summary>
        public bool Super()
        {
            if (Power < 1f || Phase is not (ShowdownPhase.Fighting or ShowdownPhase.BossIn) || HeroAct == Act.Super) return false;
            if (!AnyOnWalkway()) return false;
            Power = 0f;
            _powerAnnounced = false;
            Supers++;
            SetHero(Act.Super, SuperRise + SuperDive);
            _pending.Clear();
            foreach (var e in Enemies)
                if (OnWalkway(e) && e.Place != EnemyPlace.Arriving) e.Set(Act.Frozen, SuperRise + SuperDive);
            Add(new ShowdownEvent { Kind = ShowdownEventKind.SuperStart, Enemy = -1 });
            return true;
        }

        static bool OnWalkway(Enemy e) => e.Place is EnemyPlace.Arriving or EnemyPlace.Queued or EnemyPlace.Stepping or EnemyPlace.Engaged;

        bool AnyOnWalkway()
        {
            foreach (var e in Enemies) if (OnWalkway(e)) return true;
            return false;
        }

        static DuelPose PoseAt(List<(double time, DuelPose pose)> poses, double at)
        {
            for (int i = poses.Count - 1; i >= 0; i--)
                if (poses[i].time <= at) return poses[i].pose;
            return poses.Count > 0 ? poses[0].pose : default;
        }

        // ------------------------------------------------------------------ the clock

        public void Step(float dt)
        {
            if (dt <= 0f) return;
            Time += dt;
            PhaseTime += dt;
            HeroActTime += dt;
            foreach (var e in Enemies)
            {
                e.PlaceTime += dt;
                e.ActTime += dt;
            }
            switch (Phase)
            {
                case ShowdownPhase.Starting:
                    // cuts between the waves meet nothing
                    _pending.RemoveAll(p => p.Lands <= Time);
                    if (HeroAct is Act.Strike or Act.Recover or Act.Hurt or Act.Staggered && HeroActTime >= HeroActLength) SetHero(Act.Ready, 0f);
                    if (PhaseTime >= ShowdownLevel.StartSeconds)
                    {
                        Set(ShowdownPhase.Fighting);
                        BringWave(Wave);
                    }
                    break;
                case ShowdownPhase.Fighting:
                case ShowdownPhase.BossIn:
                    Fight(dt);
                    break;
                case ShowdownPhase.Breather:
                    BreatherStep(dt);
                    break;
            }
            Walk(dt);
        }

        /// <summary>The wave's enemies made, the first ones leaping onto the walkway.</summary>
        void BringWave(int wave)
        {
            var kinds = Level.Waves[wave];
            for (int i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                int look = _looks[(int)kind]++;
                var e = new Enemy(_nextId++, kind, wave, look, Level.LifeOf(kind)) { Z = FarZ };
                Enemies.Add(e);
            }
            Fill();
        }

        void BringBoss()
        {
            var e = new Enemy(_nextId++, EnemyKind.Boss, Level.Waves.Length, 0, Level.BossLife) { Z = FarZ };
            BossEnemy = e;
            Enemies.Add(e);
            e.Guard = Guard.Front;
            Fill();
        }

        /// <summary>Enemies waiting offstage leap on while the walkway has room; the queue closes up; the front one steps up.</summary>
        void Fill()
        {
            int on = 0;
            foreach (var e in Enemies) if (OnWalkway(e)) on++;
            float delay = 0f;
            foreach (var e in Enemies)
            {
                if (e.Place != EnemyPlace.Offstage || on >= ShowdownLevel.OnWalkway) continue;
                e.Move(EnemyPlace.Arriving);
                e.PlaceTime = -delay;   // one after another
                e.Z = FarZ;
                e.FromZ = FarZ;
                delay += 0.35f;
                on++;
                Add(new ShowdownEvent { Kind = ShowdownEventKind.Arrive, Enemy = e.Id });
            }
            Order();
        }

        /// <summary>The front one of those waiting steps up when there's nobody in front of the hero; the others take their
        /// slots behind it in the order they came.</summary>
        void Order()
        {
            if (Engaged == null && Phase != ShowdownPhase.Over)
                foreach (var e in Enemies)
                    if (e.Place == EnemyPlace.Queued)
                    {
                        Engaged = e;
                        e.Slot = 0;
                        e.Move(EnemyPlace.Stepping);
                        e.Set(Act.Ready, 0f);
                        // a charge: it comes in swinging (its tell longer than the step, to see it and answer)
                        if (e.Kind is EnemyKind.Soldier or EnemyKind.Tall or EnemyKind.Brute && Phase == ShowdownPhase.Fighting
                            && Time >= _invulnerableUntil && Rand() < Level.ChargeShare)
                            StartAttack(e, false, ShowdownLevel.StepSeconds + 0.5f);
                        break;
                    }
            int slot = 1;
            foreach (var e in Enemies)
                if (e != Engaged && e.Place is EnemyPlace.Queued or EnemyPlace.Arriving) e.Slot = slot++;
        }

        /// <summary>Everyone's place along the walkway: arrivals land on their slot, the queue walks up, the one stepping up
        /// reaches the hero.</summary>
        void Walk(float dt)
        {
            bool reorder = false;
            foreach (var e in Enemies)
            {
                switch (e.Place)
                {
                    case EnemyPlace.Arriving:
                    {
                        float u = Mathf.Clamp01(e.PlaceTime / ShowdownLevel.ArriveSeconds);
                        e.Z = Mathf.Lerp(FarZ, SlotZ(Math.Max(1, e.Slot)), u);
                        if (e.PlaceTime >= ShowdownLevel.ArriveSeconds)
                        {
                            e.Move(EnemyPlace.Queued);
                            reorder = true;
                        }
                        break;
                    }
                    case EnemyPlace.Queued:
                        e.Z = Mathf.MoveTowards(e.Z, SlotZ(e.Slot), 1.6f * dt);
                        break;
                    case EnemyPlace.Stepping:
                    {
                        float u = Mathf.Clamp01(e.PlaceTime / ShowdownLevel.StepSeconds);
                        e.Z = Mathf.Lerp(e.FromZ, SlotZ(0), u * u * (3f - 2f * u));
                        if (e.PlaceTime >= ShowdownLevel.StepSeconds)
                        {
                            e.Move(EnemyPlace.Engaged);
                            e.Z = SlotZ(0);
                            Engage(e);
                        }
                        break;
                    }
                    case EnemyPlace.Falling:
                        if (e.PlaceTime >= ShowdownLevel.FallSeconds) e.Move(EnemyPlace.Gone);
                        break;
                }
            }
            if (reorder) Order();
        }

        /// <summary>An enemy stepped up: its patience before its first attack, its guard.</summary>
        void Engage(Enemy e)
        {
            float patience = Level.Patience * ShowdownLevel.PatienceOf(e.Kind) * (0.7f + 0.6f * Rand());
            e.NextAttack = Time + patience;
            if (e.HasShield && e.Act != Act.WindUp) ChangeGuard(e, PreferredGuard(e));
            Add(new ShowdownEvent { Kind = ShowdownEventKind.StepUp, Enemy = e.Id });
        }

        Guard PreferredGuard(Enemy e)
        {
            if (e.Boss && Rand() < Level.BossOpen || e.Kind == EnemyKind.Brute && Rand() < Level.BruteOpen
                || e.Kind == EnemyKind.Soldier && Rand() >= Level.SoldierGuard) return Guard.Open;
            return Rand() < 0.5f ? Guard.High : Guard.Front;
        }

        void ChangeGuard(Enemy e, Guard g)
        {
            e.Guard = g;
            e.GuardUntil = Time + Level.GuardHold * (0.75f + 0.5f * Rand());
            Add(new ShowdownEvent { Kind = ShowdownEventKind.GuardChange, Enemy = e.Id });
        }

        // ------------------------------------------------------------------ the fight

        void Fight(float dt)
        {
            // the hero's super: rising, then the golden cut
            if (HeroAct == Act.Super)
            {
                if (HeroActTime >= SuperRise + SuperDive) SuperHit();
                return;
            }
            if (Phase == ShowdownPhase.BossIn && PhaseTime >= ShowdownLevel.BossInSeconds) Set(ShowdownPhase.Fighting);
            // the camera's super: both arms up with full power
            if (Power >= 1f && LastPose.ArmsUp && Super()) return;
            if (HeroAct is Act.Strike or Act.Recover or Act.Hurt or Act.Staggered && HeroActTime >= HeroActLength) SetHero(Act.Ready, 0f);
            // the hero's cuts arriving
            for (int i = 0; i < _pending.Count; i++)
            {
                var p = _pending[i];
                if (p.Lands > Time) continue;
                _pending.RemoveAt(i--);
                Land(p);
                if (Phase == ShowdownPhase.Over) return;
            }
            var e = Engaged;
            if (e != null && (e.Place == EnemyPlace.Engaged || e.Place == EnemyPlace.Stepping && e.Act == Act.WindUp)) Mind(e);
            if (Phase == ShowdownPhase.Fighting && Engaged == null && !AnyLeft()) WaveDone();
        }

        bool AnyLeft()
        {
            foreach (var e in Enemies) if (!e.Down) return true;
            return false;
        }

        void WaveDone()
        {
            if (Wave >= Level.Waves.Length)
            {
                Finish(true);
                return;
            }
            if (Wave == Level.Waves.Length - 1)
            {
                // the last wave down: the champion leaps on
                Wave++;
                Set(ShowdownPhase.BossIn);
                BringBoss();
                Add(new ShowdownEvent { Kind = ShowdownEventKind.BossIn, Enemy = BossEnemy.Id });
                return;
            }
            Set(ShowdownPhase.Breather);
            _balloonsLeft = Level.Balloons;
            _balloonClock = 0.4f;
            Add(new ShowdownEvent { Kind = ShowdownEventKind.BreatherStart });
        }

        void BreatherStep(float dt)
        {
            if (HeroAct is Act.Strike or Act.Recover or Act.Hurt or Act.Staggered && HeroActTime >= HeroActLength) SetHero(Act.Ready, 0f);
            for (int i = 0; i < _pending.Count; i++)
            {
                var p = _pending[i];
                if (p.Lands > Time) continue;
                _pending.RemoveAt(i--);
                Pop(p);
            }
            foreach (var b in Balloons) if (!b.Popped) b.Age += dt;
            _balloonClock -= dt;
            if (_balloonsLeft > 0 && _balloonClock <= 0f)
            {
                _balloonsLeft--;
                _balloonClock = 0.7f;
                var b = new Balloon(_nextBalloon++, (Rand() * 2f - 1f) * 0.35f, _rng.Next(4));
                Balloons.Add(b);
                Add(new ShowdownEvent { Kind = ShowdownEventKind.BalloonUp, Enemy = b.Id });
            }
            if (PhaseTime >= Level.BreatherSeconds + Level.Balloons * 0.7f)
            {
                Balloons.Clear();
                Wave++;
                Set(ShowdownPhase.Starting);
                PhaseTime = ShowdownLevel.StartSeconds * 0.45f;   // a shorter call between waves
                Add(new ShowdownEvent { Kind = ShowdownEventKind.WaveStart, Wave = Wave });
            }
        }

        /// <summary>A cut in the breather pops the lowest balloon in reach: a heart back (or power when the hearts are
        /// full).</summary>
        void Pop(Pending p)
        {
            Balloon best = null;
            foreach (var b in Balloons)
                if (!b.Popped && b.Height >= BalloonReach && (best == null || b.Age > best.Age)) best = b;
            if (best == null) return;
            best.Popped = true;
            BalloonsPopped++;
            Add(new ShowdownEvent { Kind = ShowdownEventKind.BalloonPopped, Enemy = best.Id, Cut = p.Cut, Side = p.Side });
            if (Hearts < Level.Hearts)
            {
                Hearts++;
                Add(new ShowdownEvent { Kind = ShowdownEventKind.HeartGained });
            }
            else AddPower(Level.PowerKnockOut);
        }

        // ------------------------------------------------------------------ the hero's cut arrives

        void Land(Pending p)
        {
            var e = Engaged;
            var ev = new ShowdownEvent { Kind = ShowdownEventKind.Cut, Enemy = e?.Id ?? -1, Cut = p.Cut, Side = p.Side, Class = SwordLevel.ClassOf(p.Speed) };
            if (e == null || e.Place != EnemyPlace.Engaged || e.Act == Act.Frozen)
            {
                ev.Outcome = Outcome.Missed;
                Add(ev);
                return;
            }
            // blades arriving together clash
            if (e.Act is Act.Strike or Act.Impact && Duel.Cross(p.Cut, e.Attack.Cut)
                && (e.Act == Act.Impact ? p.Lands - _impactAt : e.ActLength - e.ActTime) <= Level.ClashWindow)
            {
                Clashes++;
                e.Set(Act.Recover, Duel.ClashTime);
                e.NextAttack = Time + Level.AttackGap * 0.6f;
                SetHero(Act.Recover, Duel.ClashTime);
                AddPower(Level.PowerBlock);
                Add(new ShowdownEvent { Kind = ShowdownEventKind.Clash, Enemy = e.Id, Cut = p.Cut, Outcome = Outcome.Clashed });
                return;
            }
            // its shield (guards and the boss, standing behind it): where it is stops what crosses it, two hands break it
            bool broke = false;
            if (e.HasShield && e.Act is Act.Ready or Act.Recover or Act.WindUp && e.Guard != Guard.Open)
            {
                if (p.Cut == Cut.Cleave) broke = true;
                else if (Duel.Covers(e.Guard, p.Cut))
                {
                    Bounced++;
                    ev.Outcome = Outcome.Blocked;
                    Add(ev);
                    RecoilUntil = Time + Level.HeroRecoil;
                    SetHero(Act.Staggered, Level.HeroRecoil);
                    Add(new ShowdownEvent { Kind = ShowdownEventKind.Recoil, Enemy = e.Id, Cut = p.Cut, Side = p.Side });
                    // Wii's stance guards strike straight back into the recoil (one already winding up goes on)
                    if (e.Act != Act.WindUp && Rand() < Level.CounterRate) StartAttack(e, quick: true);
                    return;
                }
            }
            bool counter = e.Act == Act.Staggered;
            int damage = 1;
            if (ev.Class == HitClass.Big) damage++;
            if (counter) damage = Math.Max(damage, CounterDamage);
            if (broke)
            {
                damage = Math.Max(damage, CounterDamage);
                ev.Outcome = Outcome.Broken;
                e.Guard = Guard.Open;
                e.GuardUntil = Time + 1.5;
            }
            // into its wind-up: the attack stopped (a flinch), unless an armoured one shrugs it off and its blade still comes
            bool stopped = e.Act == Act.WindUp && Rand() < Level.StopsWindUp(e.Kind);
            if (!broke) ev.Outcome = stopped ? Outcome.Interrupted : Outcome.Hit;
            if (!e.Boss) damage = Math.Min(damage, 2);
            if (counter && ev.Class == HitClass.Small) ev.Class = HitClass.Medium;
            Landed++;
            if (counter) Counters++;
            if (ev.Class == HitClass.Big) BigHits++;
            e.Life = Math.Max(0, e.Life - damage);
            ev.Damage = damage;
            ev.Counter = counter;
            Combo++;
            BestCombo = Math.Max(BestCombo, Combo);
            Add(ev);
            if (Combo == 5 || Combo % 10 == 0) Add(new ShowdownEvent { Kind = ShowdownEventKind.Combo, Combo = Combo });
            AddPower(Level.PowerHit);
            if (e.Life <= 0)
            {
                KnockOut(e, p.Side == 0 ? (Rand() < 0.5f ? -1 : 1) : -p.Side);
                return;
            }
            // a flinch (its attack in its wind-up stopped); an armoured one's wind-up and a cut on its way go on
            if (e.Act == Act.WindUp && !stopped && !broke) return;
            if (e.Act is not (Act.Strike or Act.Impact))
            {
                e.Set(Act.Hurt, SwordLevel.HurtOf(ev.Class) + (e.Boss ? 0f : 0.1f));
                e.NextAttack = Math.Max(e.NextAttack, Time + e.ActLength + Level.AttackGap * 0.5f);
                e.Committed = false;
            }
        }

        /// <summary>An enemy's life is out: off the walkway into the water; the next steps up.</summary>
        void KnockOut(Enemy e, int side)
        {
            e.FallSide = side;
            e.Move(EnemyPlace.Falling);
            e.Set(Act.Falling, ShowdownLevel.FallSeconds);
            KnockedOut++;
            if (e == Engaged) Engaged = null;
            AddPower(e.Boss ? 0f : Level.PowerKnockOut);
            Add(new ShowdownEvent { Kind = ShowdownEventKind.KnockedOut, Enemy = e.Id, Side = side });
            if (e.Boss)
            {
                Finish(true);
                return;
            }
            Fill();
        }

        void SuperHit()
        {
            SetHero(Act.Ready, 0f);
            Add(new ShowdownEvent { Kind = ShowdownEventKind.SuperHit, Enemy = -1 });
            var hit = new List<Enemy>();
            foreach (var e in Enemies) if (OnWalkway(e) && e.Place != EnemyPlace.Arriving) hit.Add(e);
            int side = 1;
            foreach (var e in hit)
            {
                if (e.Boss)
                {
                    e.Life = Math.Max(0, e.Life - SuperDamage);
                    if (e.Life <= 0) { KnockOut(e, side); return; }
                    e.Set(Act.Dizzy, 1.6f);
                    e.NextAttack = Time + 2.4;
                    continue;
                }
                e.Life = 0;
                Combo++;
                BestCombo = Math.Max(BestCombo, Combo);
                KnockOut(e, side = -side);
            }
            foreach (var e in Enemies) if (e.Act == Act.Frozen) e.Set(Act.Ready, 0f);
        }

        void AddPower(float amount)
        {
            if (HeroAct == Act.Super || amount <= 0f) return;
            Power = Mathf.Min(1f, Power + amount);
            if (Power >= 1f && !_powerAnnounced)
            {
                _powerAnnounced = true;
                Add(new ShowdownEvent { Kind = ShowdownEventKind.PowerFull });
            }
        }

        // ------------------------------------------------------------------ the enemy in front of the hero

        void Mind(Enemy e)
        {
            switch (e.Act)
            {
                case Act.Ready:
                    if (e.HasShield && Time >= e.GuardUntil) ChangeGuard(e, PreferredGuard(e));
                    if (Time >= e.NextAttack && Time >= _invulnerableUntil - 0.3 && HeroAct != Act.Super) StartAttack(e, e.CounterNext);
                    break;
                case Act.WindUp:
                    if (!e.Committed && e.ActTime >= e.CommitAt) Commit(e);
                    if (e.ActTime < e.ActLength) break;
                    if (!e.Committed) Commit(e);
                    e.Set(Act.Strike, Level.StrikeTime);
                    Add(new ShowdownEvent { Kind = ShowdownEventKind.Strike, Enemy = e.Id, Cut = e.Attack.Cut, Side = e.Attack.Side });
                    break;
                case Act.Strike:
                    if (e.ActTime < e.ActLength) break;
                    _impactAt = Time;
                    e.Set(Act.Impact, Duel.MaxWait);
                    goto case Act.Impact;
                case Act.Impact:
                    // the result once the camera has told what the hero did just before the blade arrived
                    if (_sawUntil < _impactAt - Duel.DecideLead && e.ActTime < Duel.MaxWait) break;
                    Resolve(e);
                    break;
                case Act.Recover: case Act.Staggered: case Act.Hurt: case Act.Dizzy: case Act.Frozen:
                    if (e.ActTime >= e.ActLength) e.Set(Act.Ready, 0f);
                    break;
            }
        }

        /// <summary>Its cut: what its kind swings (the boss now and then its power attack), its wind-up, its aim following the
        /// hero through part of it.</summary>
        void StartAttack(Enemy e, bool quick, float minTell = 0f)
        {
            e.CounterNext = false;
            var cut = PickCut(e, quick);
            bool power = SwordCampaign.IsPower(cut);
            float tell = power ? Level.PowerTell : (quick ? Level.QuickTell : Level.Tell) * ShowdownLevel.TellOf(e.Kind);
            tell *= 1f + (Rand() * 2f - 1f) * 0.1f;
            tell = Mathf.Max(tell, minTell);
            var a = new DuelAttack { Cut = cut, Quick = quick, Side = SwordCampaign.FromSide(cut) ? (Rand() < 0.5f ? -1 : 1) : 0, Committed = double.NaN };
            e.Attack = a;
            e.Committed = false;
            e.CommitAt = tell * (quick ? 0.5f : Level.Track);
            e.Set(Act.WindUp, tell);
            EnemyAttacks++;
            Add(new ShowdownEvent { Kind = ShowdownEventKind.WindUp, Enemy = e.Id, Cut = cut, Side = a.Side });
        }

        Cut PickCut(Enemy e, bool quick)
        {
            float r = Rand();
            switch (e.Kind)
            {
                case EnemyKind.Brute:
                    return r < 0.65f ? Cut.Chop : Cut.Slash;
                case EnemyKind.Tall:
                    if (Level.TallSweeps && !quick && r < 0.4f) return Cut.Sweep;
                    return r < 0.75f ? Cut.Thrust : Cut.Slash;
                case EnemyKind.Guard:
                    return r < 0.5f ? Cut.Slash : Cut.Chop;
                case EnemyKind.Boss:
                {
                    var o = Level.Boss;
                    if (!quick && o.Specials.Length > 0 && Rand() < Level.SpecialShare) return o.Specials[_rng.Next(o.Specials.Length)];
                    float total = 0f;
                    foreach (var m in o.Moves) total += m.weight;
                    float pick = r * total;
                    foreach (var m in o.Moves)
                    {
                        pick -= m.weight;
                        if (pick <= 0f) return quick && m.cut == Cut.Sweep ? Cut.Slash : m.cut;
                    }
                    return Cut.Chop;
                }
                default:
                    if (Level.SoldierThrusts && r < 0.25f) return Cut.Thrust;
                    return r < 0.6f ? Cut.Chop : Cut.Slash;
            }
        }

        /// <summary>Fixes its aim where it sees the hero's head now (a reaction ago), with its error.</summary>
        void Commit(Enemy e)
        {
            e.Committed = true;
            var a = e.Attack;
            var aim = Vector2.zero;
            if (_poses.Count > 0) aim = PoseAt(_poses, Math.Min(Time - Level.Reaction, _sawUntil)).Head;
            aim += new Vector2(Gauss(), Gauss() * 0.6f) * Level.AimError;
            if (a.Cut is Cut.Slash or Cut.Spin or Cut.Fire) aim.y = Mathf.Min(aim.y, 0f);
            a.Aim = aim;
            a.Committed = Time;
            e.Attack = a;
        }

        /// <summary>Its blade at the hero: where the head was and the shield just before decides (the duel's rule).</summary>
        void Resolve(Enemy e)
        {
            var a = e.Attack;
            var outcome = Defend(a, _impactAt - Duel.DecideLead);
            var ev = new ShowdownEvent { Kind = ShowdownEventKind.Attacked, Enemy = e.Id, Cut = a.Cut, Side = a.Side, Outcome = outcome, Class = a.Power ? HitClass.Big : HitClass.Medium };
            e.NextAttack = Time + Level.AttackGap * (0.7f + 0.6f * Rand());
            switch (outcome)
            {
                case Outcome.Dodged:
                    Dodges++;
                    AddPower(Level.PowerDodge);
                    Add(ev);
                    e.Set(Act.Staggered, Level.Staggered * (a.Power ? 1.3f : 1f));
                    Add(new ShowdownEvent { Kind = ShowdownEventKind.Opened, Enemy = e.Id, Outcome = Outcome.Dodged });
                    break;
                case Outcome.Blocked:
                    Blocks++;
                    AddPower(Level.PowerBlock);
                    Add(ev);
                    // Wii's recoil: its sword knocked back off the shield, open for a moment
                    e.Set(Act.Staggered, Level.Recoil);
                    Add(new ShowdownEvent { Kind = ShowdownEventKind.Opened, Enemy = e.Id, Outcome = Outcome.Blocked });
                    break;
                default:
                    ev.Outcome = Outcome.Hit;
                    if (Time < _invulnerableUntil)
                    {
                        // just cut: it passes harmlessly (the flash after a hit)
                        ev.Outcome = Outcome.Missed;
                        Add(ev);
                        e.Set(Act.Recover, Level.Recover);
                        break;
                    }
                    HitsTaken++;
                    int lost = a.Power && Level.Difficulty != SwordDifficulty.Easy ? 2 : 1;
                    lost = Math.Min(lost, Hearts);
                    Hearts -= lost;
                    HeartsLost += lost;
                    ev.Damage = lost;
                    Combo = 0;
                    _invulnerableUntil = Time + Level.Invulnerable;
                    Add(ev);
                    Add(new ShowdownEvent { Kind = ShowdownEventKind.HeartLost, Enemy = e.Id, Damage = lost });
                    SetHero(Act.Hurt, 0.5f);
                    e.Set(Act.Recover, Level.Recover * 0.7f);
                    if (Hearts <= 0) Finish(false);
                    break;
            }
        }

        /// <summary>The duel's defence (<c>Duel.Defend</c>): the head out of the cut's way at any moment of the window =
        /// dodged; else a shield that stops it = blocked.</summary>
        Outcome Defend(DuelAttack a, double decide)
        {
            bool stops = false, escaped = false, any = false;
            double from = decide - Level.DefenceWindow;
            for (int i = _poses.Count - 1; i >= 0; i--)
            {
                var (time, p) = _poses[i];
                if (time > decide) continue;
                any = true;
                stops |= SwordCampaign.ShieldStops(p.Shield, a.Cut, Level.ShieldExact);
                if (!escaped && !Duel.Meets(a, p.Head, Level.HitRadius)) escaped = true;
                if (time <= from) break;
            }
            if (!any && !Duel.Meets(a, Vector2.zero, Level.HitRadius)) escaped = true;
            if (escaped) return Outcome.Dodged;
            if (stops) return Outcome.Blocked;
            return Outcome.Hit;
        }

        void Finish(bool won)
        {
            _pending.Clear();
            Set(ShowdownPhase.Over);
            if (won) SetHero(Act.Won, 0f);
            else SetHero(Act.Lost, 0f);
            foreach (var e in Enemies)
                if (!e.Down) e.Set(won ? Act.Lost : Act.Won, 0f);
            Add(new ShowdownEvent { Kind = won ? ShowdownEventKind.Won : ShowdownEventKind.Lost });
        }

        /// <summary>The stars a stage earns: one for getting through, one for losing at most <see cref="ShowdownLevel.HeartStar"/>
        /// hearts, one for a combo of <see cref="ShowdownLevel.ComboStar"/>.</summary>
        public int Stars => !Won ? 0 : 1 + (HeartsLost <= Level.HeartStar ? 1 : 0) + (BestCombo >= Level.ComboStar ? 1 : 0);

        // ------------------------------------------------------------------ test hooks

        /// <summary>Test hook: the power.</summary>
        public void SetPower(float power) => Power = Mathf.Clamp01(power);

        /// <summary>Test hook: skips to the fighting with the first enemy in front of the hero.</summary>
        public void Begin()
        {
            while (Phase == ShowdownPhase.Starting || Engaged == null || Engaged.Place != EnemyPlace.Engaged)
            {
                Step(0.05f);
                if (Time > 30) break;
            }
        }

        /// <summary>Test hook: the enemy in front starts <paramref name="cut"/> now, aimed at <paramref name="aim"/> (fixed at
        /// once).</summary>
        public void Throw(Cut cut, Vector2 aim, int side = 1)
        {
            var e = Engaged;
            if (e == null || e.Place != EnemyPlace.Engaged) return;
            float tell = Level.Tell;
            e.Attack = new DuelAttack { Cut = cut, Side = SwordCampaign.FromSide(cut) ? side : 0, Aim = aim, Committed = Time };
            e.Committed = true;
            e.Set(Act.WindUp, tell);
            Add(new ShowdownEvent { Kind = ShowdownEventKind.WindUp, Enemy = e.Id, Cut = cut, Side = side });
        }

        /// <summary>Test hook: the enemy in front holds <paramref name="guard"/> and doesn't attack for a long while.</summary>
        public void HoldGuard(Guard guard, float seconds = 100f)
        {
            var e = Engaged;
            if (e == null) return;
            e.Guard = guard;
            e.GuardUntil = Time + seconds;
            e.NextAttack = Time + seconds;
        }

        /// <summary>Test hook: every enemy of every wave down at once, the boss in front of the hero.</summary>
        public void SkipToBoss()
        {
            _pending.Clear();
            foreach (var e in Enemies) if (!e.Down) e.Move(EnemyPlace.Gone);
            Engaged = null;
            Balloons.Clear();
            Wave = Level.Waves.Length;
            Set(ShowdownPhase.BossIn);
            BringBoss();
            Add(new ShowdownEvent { Kind = ShowdownEventKind.BossIn, Enemy = BossEnemy.Id });
            Begin();
        }
    }
}
