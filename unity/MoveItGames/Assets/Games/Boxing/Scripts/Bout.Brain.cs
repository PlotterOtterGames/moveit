using System;
using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// The opponent's mind: a boxer that decides, kept small and readable (2026-11-19 overhaul, user: "don't over-AI it,
    /// keep it well designed"; 2026-12-12 rework, user: "the ai more behaving like ai and not quick time events, but rather
    /// boxing like in the wii game, where you move the hands to try and find openings"). Its two gloves are physical
    /// (<see cref="HoldOf"/>), the hero's too (<see cref="HeroPose.Guards"/>). Every opponent runs the same few rules; its
    /// <see cref="OpponentProfile"/> and its place in the climb set how well:
    /// <list type="bullet">
    /// <item><b>It sees</b> the hero with its own reaction time (<see cref="BoxingLevel.Reaction"/>): where the gloves are
    /// (which of the face's and the body's two sides they leave open), the head and the hips.</item>
    /// <item><b>It attacks</b> on its own rhythm (<see cref="BoxingLevel.AttackGap"/>, sooner when it sees an opening),
    /// into the zone it sees open: a straight or a hook down a side whose face no glove guards, a body blow into a side
    /// whose belly is open, an uppercut up the middle against gloves held high. A smart one
    /// (<see cref="BoxingLevel.Smart"/>) finds the opening nearly always, a weak one throws nearly at random. The glove it
    /// throws with leaves its own zone open until it's back (<see cref="GloveOut"/>): the hero's chance.</item>
    /// <item><b>It aims</b> where it sees the head (the hips for a body blow), following it through the first part of its
    /// wind-up (<see cref="BoxingLevel.Track"/>), then the aim is fixed: a head that moves now escapes; a glove brought
    /// into the zone blocks.</item>
    /// <item><b>It guards</b> with its gloves (Wii's: a glove where the punch goes is the block): each glove holds the
    /// face or the body on its side, or hangs down, by its stance; it sees some of the hero's punches coming
    /// (<see cref="BoxingLevel.DefendSkill"/>) and puts the glove on that side into that zone (or slips the head), and it
    /// moves its gloves to where it was being hit. Then it may hit straight back (<see cref="BoxingLevel.CounterRate"/>)
    /// into the side the hero's punching glove left open.</item>
    /// <item><b>It reacts</b> to being hit: a flinch; after punches in a row it covers up (an uppercut breaks the cover);
    /// after more, it's dizzy.</item>
    /// </list>
    /// Two have a trick of their own: the robot's fixed rhythm (<see cref="OpponentProfile.Rhythm"/>) and the shadow, who
    /// learns the hero's favourite zone and guards it (<see cref="OpponentProfile.Mirror"/>).
    /// </summary>
    public sealed partial class Bout
    {
        /// <summary>Test hook: it neither attacks nor defends on its own (its stance guard still covers).</summary>
        public bool Passive { get; set; }
        /// <summary>The aim is fixed (the moment in the wind-up after which a head that moves escapes).</summary>
        public bool Committed => _committed;
        /// <summary>The hero's favourite zone as the shadow has learnt it (<see cref="ZoneOf"/>: 0 / 1 the face's left /
        /// right, 2 / 3 the body's, 4 the uppercut), -1 none yet.</summary>
        public int Favourite => _favourite;

        double _holdUntil = double.NegativeInfinity, _guardUntil = double.NegativeInfinity, _thinkAt, _nextAttack, _guardChangeAt;
        bool _committed, _counterNext;
        float _commitAt;
        int _rhythmStep, _favourite = -1;
        int _lastSide = 1;
        // where the hero's punches have been landing lately (by zone), and which zones the hero punches (the shadow)
        readonly float[] _hitZone = new float[5];
        readonly float[] _kinds = new float[5];
        readonly double[] _gloveUntil = { double.NegativeInfinity, double.NegativeInfinity };

        /// <summary>After this many punches landed in a row it covers up (four for the gentlest).</summary>
        int CoverAfter => Level.Strength < 0.3f ? 4 : 3;

        /// <summary>The robot's beat: from one punch's start to the next's (s), room for its slowest punch and a pause.</summary>
        double Beat => Level.Tell + Level.StrikeTime + MaxWait + Level.Recover + Level.AttackGap * 0.5f;

        /// <summary>What it saw of the hero.</summary>
        struct Seen
        {
            public bool Guard, Valid;
            public Vector2 Head;
            public float BodyX;
            public HeroPose Pose;
            /// <summary>Whether zone z (<see cref="ZoneOf"/>) is guarded by a glove.</summary>
            public bool Guarded(int z) => Valid && z < 4 && Pose.Guards(z >= 2, (z & 1) == 0 ? -1 : 1);
        }

        void InitBrain()
        {
            _thinkAt = 0.6;
            _nextAttack = 0.9 + Level.AttackGap * 0.4;
            _hold[0] = PreferredHold(-1);
            _hold[1] = PreferredHold(1);
            _guardChangeAt = Level.GuardHold;
        }

        void RoundBegins()
        {
            _counterNext = false;
            _nextAttack = Time + BoxingLevel.StartSeconds + 0.6 + Level.AttackGap * 0.3;
            Hold(0.6f);
        }

        /// <summary>No attacks of its own for <paramref name="seconds"/>.</summary>
        void Hold(float seconds)
        {
            if (Time + seconds > _holdUntil) _holdUntil = Time + seconds;
        }

        // ------------------------------------------------------------------ seeing the hero

        /// <summary>The hero as it sees them now: the camera's pose its reaction time ago.</summary>
        Seen Perceive()
        {
            if (_poses.Count == 0) return new Seen { Valid = false };
            double at = Math.Min(Time - Level.Reaction, _sawUntil);
            var p = PoseAt(at);
            return new Seen { Valid = true, Guard = p.Guard, Head = p.Head, BodyX = p.BodyX, Pose = p };
        }

        /// <summary>The hero's punch down the screen's <paramref name="side"/>, as it learns of it: a glove already in
        /// that zone blocks it (it keeps it there); else it may put the glove on that side there in time, or slip it.</summary>
        void SeesPunch(bool right, Blow blow, bool body, int side)
        {
            _lastSide = side;
            int zone = ZoneOf(blow, body, side);
            for (int k = 0; k < _kinds.Length; k++) _kinds[k] *= 0.85f;
            _kinds[zone] += 1f;
            if (Opponent.Mirror)
            {
                int best = 0;
                for (int k = 1; k < _kinds.Length; k++) if (_kinds[k] > _kinds[best]) best = k;
                _favourite = _kinds[best] >= 2.5f ? best : -1;
            }
            if (Passive) return;
            bool ready = State is Foe.Ready or Foe.Blocking
                         || State == Foe.Recover && StateTime > StateLength * 0.5f
                         || State == Foe.WindUp && StateTime < StateLength * GuardedWindUp * 0.6f && !Attack.Special;
            if (!ready) return;
            if (GloveCovers(side, blow, body))
            {
                // its glove is there already: it keeps it there, and may punch back out of the block
                if (State == Foe.WindUp) CancelAttack();
                if (State != Foe.Blocking) SetState(Foe.Blocking, BlockTime * 2f);
                KeepHold(side, blow, body, 0.9f);
                // a punch into its glove leaves the puncher's side open: it may punch straight back into it
                if (Rand() < Level.CounterRate) _counterNext = true;
                return;
            }
            float p = Level.DefendSkill * (State == Foe.Recover ? 0.5f : 1f);
            // the shadow reads the hero's favourite zone
            if (Opponent.Mirror && zone == _favourite) p = Mathf.Min(0.85f, p + 0.35f);
            if (Rand() >= p) return;
            if (State == Foe.WindUp) CancelAttack();
            // a slip (the head aside: not against a body blow), or the glove on that side into the zone (an uppercut: a
            // glove down to the body, in its way)
            bool slip = !body && Rand() < (blow == Blow.Uppercut ? Opponent.Slip * 0.5f + 0.2f : Opponent.Slip);
            if (slip) SetState(Foe.Slipping, SlipTime);
            else
            {
                if (blow == Blow.Uppercut && !body) SetHold(side < 0 ? -1 : 1, GloveAt.Body, 0.9f);
                else SetHold(side, body ? GloveAt.Body : GloveAt.Face, 0.9f);
                SetState(Foe.Blocking, BlockTime * 2.5f);
            }
            Add(new BoutEvent { Kind = BoutEventKind.Defends, Fighter = 1, Blow = blow, Body = body, Right = right, Side = side,
                                Outcome = slip ? Outcome.Missed : Outcome.Blocked });
            _counterNext = Rand() < Level.CounterRate;
        }

        /// <summary>The glove that guards that punch's zone stays there a while.</summary>
        void KeepHold(int side, Blow blow, bool body, float seconds)
        {
            if (blow == Blow.Uppercut && !body)
            {
                for (int i = 0; i < 2; i++)
                    if (_hold[i] == GloveAt.Body) _gloveUntil[i] = Math.Max(_gloveUntil[i], Time + seconds);
                return;
            }
            int g = side < 0 ? 0 : 1;
            _gloveUntil[g] = Math.Max(_gloveUntil[g], Time + seconds);
        }

        /// <summary>The hero's punch went into its gloves.</summary>
        void PunchBlocked()
        {
            if (State is Foe.Ready or Foe.Blocking) SetState(Foe.Blocking, Mathf.Max(BlockTime, StateLength - StateTime));
        }

        /// <summary>A hero punch landed: what it does to it (a trade, a flinch, covering up, dizzy).</summary>
        void TookPunch(int zone, bool interrupted, bool coverBroken)
        {
            _hitZone[zone] += 1f;
            if (State is Foe.Strike or Foe.Impact or Foe.Throwing) return;   // a trade: its punch comes anyway
            if (State == Foe.WindUp && !interrupted) return;                 // it takes it and punches
            if (interrupted) CancelAttack();
            if (Combo >= Level.ComboToDizzy && _dizzyCooldown <= 0f || coverBroken && Combo >= Level.ComboToDizzy - 1 && _dizzyCooldown <= 0f)
            {
                SetState(Foe.Dizzy, Level.DizzyTime);
                _dizzyCooldown = 6f;
                _counterNext = false;
                Add(new BoutEvent { Kind = BoutEventKind.Dizzy, Fighter = 1, Combo = Combo });
                return;
            }
            if (State is Foe.Dizzy or Foe.Staggered or Foe.Taunt) return;   // open: more punches until its time is up
            if (Combo >= CoverAfter && !coverBroken)
            {
                // punches in a row: it covers up (an uppercut gets through), and may punch back out of it
                ChangeGuard(_hitZone[2] + _hitZone[3] > _hitZone[0] + _hitZone[1] ? Guard.Low : Guard.High, CoverTime + 1f);
                SetState(Foe.Covering, CoverTime);
                if (Rand() < Level.CounterRate * 0.5f) _counterNext = true;
                Add(new BoutEvent { Kind = BoutEventKind.Covers, Fighter = 1, Combo = Combo });
                return;
            }
            SetState(Foe.Hurt, HurtTime);
            // a strong one shrugs a punch off and hits straight back (mashing at it isn't free), the more readily the less
            // the hero guards
            var seen = Perceive();
            bool guarded = seen.Valid && (seen.Guarded(0) || seen.Guarded(1) || seen.Guarded(2) || seen.Guarded(3));
            if (Rand() < Level.CounterRate * (guarded ? 0.3f : 0.6f) * Level.Strength) _counterNext = true;
        }

        // ------------------------------------------------------------------ every step

        void Brain(float dt)
        {
            if (_dizzyCooldown > 0f) _dizzyCooldown -= dt;
            for (int z = 0; z < _hitZone.Length; z++) _hitZone[z] *= Mathf.Exp(-dt / 3f);
            switch (State)
            {
                case Foe.Ready:
                    if (Time >= _guardUntil && Time >= _guardChangeAt) Restance();
                    Think();
                    break;
                case Foe.WindUp:
                    if (!_committed && StateTime >= _commitAt) Commit();
                    if (StateTime < StateLength) break;
                    if (!_committed) Commit();
                    if (Attack.Attack == Boxing.Attack.Fireball)
                    {
                        Throw();
                        break;
                    }
                    SetState(Foe.Strike, Level.StrikeTime);
                    Add(new BoutEvent { Kind = BoutEventKind.Strike, Fighter = 1, Attack = Attack.Attack, Side = Attack.Side, Aim = Attack.Aim });
                    break;
                case Foe.Strike:
                    if (StateTime < StateLength) break;
                    _impactAt = Time;
                    SetState(Foe.Impact, MaxWait);
                    goto case Foe.Impact;
                case Foe.Impact:
                    // the hitstop: the result once the camera has told what the hero did just before the impact
                    if (_sawUntil < _impactAt - DecideLead && StateTime < MaxWait) break;
                    Resolve();
                    break;
                case Foe.Blocking:
                case Foe.Slipping:
                case Foe.Covering:
                    // out of a defence that worked, straight into the counter
                    if (_counterNext && StateTime >= Mathf.Min(StateLength, BlockTime) * 0.8f && !Passive && Time >= _holdUntil)
                    {
                        StartCounter();
                        break;
                    }
                    if (StateTime >= StateLength) SetState(Foe.Ready, 0f);
                    break;
                case Foe.Recover: case Foe.Staggered: case Foe.Hurt: case Foe.Dizzy:
                case Foe.Taunt: case Foe.Throwing: case Foe.GettingUp:
                    if (StateTime >= StateLength) SetState(Foe.Ready, 0f);
                    break;
            }
        }

        // ------------------------------------------------------------------ deciding

        void Think()
        {
            if (Passive || Time < _holdUntil) return;
            if (_counterNext)
            {
                StartCounter();
                return;
            }
            if (Opponent.Rhythm)
            {
                // a machine: its punches in order, each starting on its beat, its hands taking turns (the beat is its
                // weakness: it can be read)
                if (Time < _nextAttack) return;
                var m = Opponent.Moves[_rhythmStep % Opponent.Moves.Length].attack;
                int hand = _rhythmStep / Opponent.Moves.Length % 2 == 0 ? -1 : 1;
                if (!Campaign.FromSide(m)) hand = _rhythmStep % 2 == 0 ? hand : -hand;
                var a = new PlannedAttack { Attack = m, Side = hand, Hand = hand };
                _rhythmStep++;
                double beat = Math.Max(_nextAttack, Time - 0.1);
                Begin(a);
                _nextAttack = beat + Beat;
                return;
            }
            if (Time < _thinkAt) return;
            _thinkAt = Time + Level.ThinkInterval * (0.7f + 0.6f * Rand());
            var seen = Perceive();
            // an opening it sees is a reason to go now; no guard at all, sooner still
            int open = 0;
            for (int z = 0; z < 4; z++) if (seen.Valid && !seen.Guarded(z)) open++;
            double due = _nextAttack - (open == 4 ? Level.AttackGap * 0.5 * Level.Smart : open > 0 ? Level.AttackGap * 0.25 * Level.Smart : 0.0);
            if (Time < due)
            {
                // nothing to do yet: once in a while a champion shows off when it's winning
                if (Rand() < Opponent.Taunt * 0.02f && Health / MaxHealth > HeroHealth / HeroMax + 0.2f)
                {
                    SetState(Foe.Taunt, TauntTime);
                    Add(new BoutEvent { Kind = BoutEventKind.Taunt, Fighter = 1 });
                }
                return;
            }
            Decide(seen);
        }

        /// <summary>The punch to throw and the side to throw it down, by what it sees: each of its punches down each side
        /// weighted by whether a glove guards the zone it goes to.</summary>
        void Decide(Seen seen)
        {
            var o = Opponent;
            bool highGuard = seen.Guarded(0) && seen.Guarded(1);
            bool ducking = seen.Valid && seen.Head.y < -0.08f;
            float lean = seen.Valid ? seen.Head.x : 0f;
            // a power punch now and then (champions): more against a guarded face (they go through gloves)
            if (o.Specials.Length > 0 && Rand() < Level.SpecialShare * (highGuard ? 1.4f : 1f))
            {
                var special = o.Specials[_rng.Next(o.Specials.Length)];
                int side = SideFor(special, lean);
                Begin(new PlannedAttack { Attack = special, Side = side, Hand = side == 0 ? (Rand() < 0.5f ? -1 : 1) : side });
                return;
            }
            Span<float> worth = stackalloc float[16];
            Span<int> move = stackalloc int[16], hand = stackalloc int[16];
            int n = 0;
            for (int i = 0; i < o.Moves.Length && n < 15; i++)
            {
                var m = o.Moves[i];
                if (m.attack == Boxing.Attack.Uppercut)
                {
                    // up the middle: no glove stops it, the answer to a high guard (and to a ducking head)
                    worth[n] = m.weight * (highGuard ? 1.6f : 0.7f) * (ducking ? 2f : 1f);
                    move[n] = i;
                    hand[n++] = lean > 0.04f ? 1 : lean < -0.04f ? -1 : Rand() < 0.5f ? -1 : 1;
                    continue;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    int zone = (m.attack == Boxing.Attack.Body ? 2 : 0) + (side < 0 ? 0 : 1);
                    float w = m.weight * 0.5f * Opening(seen.Guarded(zone));
                    // a hook catches a head that leans its way
                    if (m.attack == Boxing.Attack.Hook && lean * side > 0.05f) w *= 3f;
                    worth[n] = w;
                    move[n] = i;
                    hand[n++] = side;
                }
            }
            int k = Choose(worth.Slice(0, n));
            var att = o.Moves[move[k]].attack;
            int follow = Rand() < Level.ComboChance ? (Rand() < 0.3f ? 2 : 1) : 0;
            Begin(new PlannedAttack { Attack = att, Side = Campaign.FromSide(att) ? hand[k] : 0, Hand = hand[k], Follow = follow });
        }

        /// <summary>Picks an option by what it's worth: a smart boxer the best one (nearly always), a weak one nearly at
        /// random (the worths flattened).</summary>
        int Choose(ReadOnlySpan<float> worth)
        {
            float sharp = 1f / Mathf.Lerp(1.6f, 0.3f, Level.Smart);
            float total = 0f;
            Span<float> w = stackalloc float[worth.Length];
            for (int i = 0; i < worth.Length; i++)
            {
                w[i] = worth[i] > 0f ? Mathf.Pow(worth[i], sharp) : 0f;
                total += w[i];
            }
            if (total <= 0f) return 0;
            float r = Rand() * total;
            for (int i = 0; i < w.Length; i++)
            {
                if (r < w[i]) return i;
                r -= w[i];
            }
            return w.Length - 1;
        }

        /// <summary>How much an open zone is worth against a guarded one.</summary>
        public static float Opening(bool guarded) => guarded ? 0.3f : 1.6f;

        /// <summary>The side a hook (a haymaker, lightning) comes from: the side the hero leans to (a hook catches a lean),
        /// else either.</summary>
        int SideFor(Attack m, float lean)
        {
            if (!Campaign.FromSide(m)) return 0;
            if (Mathf.Abs(lean) > 0.04f && Rand() < 0.4f + 0.5f * Level.Smart) return lean > 0f ? 1 : -1;
            return Rand() < 0.5f ? -1 : 1;
        }

        // ------------------------------------------------------------------ its attacks

        /// <summary>Starts the wind-up of <paramref name="a"/>; the aim follows the hero until <see cref="BoxingLevel.Track"/>
        /// of the wind-up, then it's fixed.</summary>
        void Begin(PlannedAttack a, Vector2? aim = null)
        {
            if (!Campaign.FromSide(a.Attack)) a.Side = 0;
            else if (a.Side == 0) a.Side = a.Hand != 0 ? a.Hand : Rand() < 0.5f ? -1 : 1;
            if (Campaign.FromSide(a.Attack)) a.Hand = a.Side;
            else if (a.Hand == 0) a.Hand = Rand() < 0.5f ? -1 : 1;
            float tell = Level.TellFor(a.Attack) * (a.Quick ? 0.55f : 1f);
            if (Opponent.TellJitter > 0f && !a.Special) tell *= 1f + (Rand() * 2f - 1f) * Opponent.TellJitter;
            a.Committed = double.NaN;
            Attack = a;
            _committed = false;
            _commitAt = tell * (a.Quick ? 0.5f : Level.Track);
            if (aim.HasValue)
            {
                var fixedAttack = Attack;
                fixedAttack.Aim = aim.Value;
                fixedAttack.Committed = Time;
                Attack = fixedAttack;
                _committed = true;
            }
            SetState(Foe.WindUp, tell);
            FoeThrown++;
            if (a.Body) FoeBody++;
            else FoeHead++;
            Add(new BoutEvent { Kind = BoutEventKind.WindUp, Fighter = 1, Attack = a.Attack, Side = a.Side });
            if (!_committed && _commitAt <= 0f) Commit();
        }

        /// <summary>Fixes the aim: where it sees the hero's head (the hips) now, with its error.</summary>
        void Commit()
        {
            _committed = true;
            var a = Attack;
            var seen = Perceive();
            Vector2 aim;
            if (!seen.Valid) aim = Vector2.zero;
            else if (a.Body) aim = new Vector2(seen.BodyX, -0.45f);
            else aim = seen.Head;
            aim += new Vector2(Gauss(), Gauss() * 0.6f) * Level.AimError;
            if (a.Attack == Boxing.Attack.Sweep) aim.y = 0f;   // across at a standing head's height: under it escapes
            else if (a.Attack is Boxing.Attack.Hook or Boxing.Attack.Haymaker)
                aim.y = Mathf.Min(aim.y, 0f);   // a swing at the head's height (never high over a standing head)
            a.Aim = aim;
            a.Committed = Time;
            Attack = a;
        }

        float Gauss()
        {
            float u = Mathf.Max(1e-6f, Rand()), v = Rand();
            return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * v);
        }

        static bool Has((Attack attack, float weight)[] moves, Attack a)
        {
            foreach (var m in moves) if (m.attack == a) return true;
            return false;
        }

        /// <summary>Straight out of a defence: a quick punch into the side the hero's punching glove left open.</summary>
        void StartCounter()
        {
            _counterNext = false;
            FoeCounters++;
            var o = Opponent;
            Attack m = Has(o.Moves, Boxing.Attack.Cross) ? Boxing.Attack.Cross : Boxing.Attack.Jab;
            if (Has(o.Moves, Boxing.Attack.Hook) && Rand() < 0.35f) m = Boxing.Attack.Hook;
            Begin(new PlannedAttack { Attack = m, Side = _lastSide, Hand = _lastSide, Quick = true });
        }

        void CancelAttack()
        {
            if (State is not (Foe.WindUp or Foe.Strike)) return;
            var a = Attack;
            a.Follow = 0;
            Attack = a;
            SetState(Foe.Ready, 0f);
            _nextAttack = Math.Max(_nextAttack, Time + Level.AttackGap * 0.6);
        }

        /// <summary>After its punch resolved: the combo's next punch, or open for a moment (staggered after a dodge),
        /// or showing off after a hit.</summary>
        void AfterPunch(PlannedAttack a, Outcome outcome)
        {
            // the robot keeps its beat (set when the punch started); the others vary their rhythm
            if (!Opponent.Rhythm) _nextAttack = Time + Level.AttackGap * (0.6f + 0.8f * Rand());
            if (a.Follow > 0 && outcome != Outcome.Dodged)
            {
                // the other hand next (a one-two), round the glove if the first was blocked
                var next = new PlannedAttack { Attack = ComboNext(a.Attack, outcome), Quick = true, Follow = a.Follow - 1, Hand = -a.Hand };
                next.Side = Campaign.FromSide(next.Attack) ? next.Hand : 0;
                Begin(next);
                return;
            }
            if (outcome == Outcome.Dodged)
            {
                SetState(Foe.Staggered, Level.Staggered * (a.Special ? 1.3f : 1f));
                return;
            }
            if (outcome == Outcome.Hit && Rand() < Opponent.Taunt * 0.6f)
            {
                SetState(Foe.Taunt, TauntTime);
                Add(new BoutEvent { Kind = BoutEventKind.Taunt, Fighter = 1 });
                return;
            }
            SetState(Foe.Recover, Level.Recover * (outcome == Outcome.Blocked ? 1f : 0.6f));
        }

        /// <summary>A combo's next punch: the natural pairs (a jab then the cross, a cross then the hook, a hook then an
        /// uppercut...), under the gloves if the first was blocked.</summary>
        Attack ComboNext(Attack first, Outcome outcome)
        {
            var o = Opponent;
            Attack want = first switch
            {
                Boxing.Attack.Jab => Boxing.Attack.Cross,
                Boxing.Attack.Cross => Boxing.Attack.Hook,
                Boxing.Attack.Hook => Rand() < 0.5f ? Boxing.Attack.Body : Boxing.Attack.Uppercut,
                Boxing.Attack.Body => Boxing.Attack.Hook,
                Boxing.Attack.Uppercut => Boxing.Attack.Cross,
                _ => Boxing.Attack.Jab,
            };
            if (outcome == Outcome.Blocked && Rand() < Level.Smart)
                want = Has(o.Moves, Boxing.Attack.Body) ? Boxing.Attack.Body : Boxing.Attack.Uppercut;
            if (Has(o.Moves, want)) return want;
            return Campaign.IsSpecial(first) ? o.Moves[0].attack : first;
        }

        // ------------------------------------------------------------------ its gloves

        /// <summary>Where the glove on the screen's <paramref name="side"/> goes while it waits: the zone it keeps being
        /// hit in on that side (a smart one), the shadow's guess, else its stance (<see cref="OpponentProfile.HighGuard"/>,
        /// <see cref="OpponentProfile.LowGuard"/>, down now and then: <see cref="BoxingLevel.OpenShare"/>).</summary>
        GloveAt PreferredHold(int side)
        {
            int g = side < 0 ? 0 : 1;
            // the shadow guards the hero's favourite zone
            if (Opponent.Mirror && _favourite >= 0 && Rand() < 0.8f)
            {
                if (_favourite == 4) return GloveAt.Body;   // an uppercut: a glove low, in its way
                if (((_favourite & 1) == 0 ? -1 : 1) == side) return _favourite >= 2 ? GloveAt.Body : GloveAt.Face;
            }
            // it covers where it was being hit on this side (an uppercut: low, in its way)
            float face = _hitZone[g], body = _hitZone[2 + g] + _hitZone[4] * 0.5f;
            if (face + body > 1f && Rand() < Level.Smart) return body > face ? GloveAt.Body : GloveAt.Face;
            if (Rand() < Level.OpenShare) return GloveAt.Down;
            float high = Opponent.HighGuard, low = Opponent.LowGuard * Mathf.Lerp(0.3f, 1f, Level.Strength);
            if (high + low <= 0f) return GloveAt.Down;
            return Rand() * (high + low) < high ? GloveAt.Face : GloveAt.Body;
        }

        /// <summary>While it waits: one glove at a time reconsiders its place (a guard that changes is easy to follow).</summary>
        void Restance()
        {
            _guardChangeAt = Time + Level.GuardHold * (0.7f + 0.6f * Rand());
            int g = _restanceGlove ^= 1;
            if (Time < _gloveUntil[g]) g ^= 1;
            if (Time < _gloveUntil[g]) return;
            SetHoldIndex(g, PreferredHold(g == 0 ? -1 : 1), 0f);
        }

        int _restanceGlove;

        /// <summary>The glove on the screen's <paramref name="side"/> to <paramref name="hold"/>, kept there at least
        /// <paramref name="seconds"/>.</summary>
        void SetHold(int side, GloveAt hold, float seconds) => SetHoldIndex(side < 0 ? 0 : 1, hold, seconds);

        void SetHoldIndex(int g, GloveAt hold, float seconds)
        {
            if (seconds > 0f) _gloveUntil[g] = Math.Max(_gloveUntil[g], Time + seconds);
            if (_hold[g] == hold) return;
            _hold[g] = hold;
            Add(new BoutEvent { Kind = BoutEventKind.GuardChange, Fighter = 1, Side = g == 0 ? -1 : 1 });
        }

        /// <summary>Both gloves to <paramref name="guard"/> (high: the face, low: the body, open: down), kept there at least
        /// <paramref name="seconds"/>.</summary>
        void ChangeGuard(Guard guard, float seconds)
        {
            _guardChangeAt = Time + Level.GuardHold * (0.7f + 0.6f * Rand());
            if (seconds > 0f) _guardUntil = Math.Max(_guardUntil, Time + seconds);
            var h = guard == Guard.High ? GloveAt.Face : guard == Guard.Low ? GloveAt.Body : GloveAt.Down;
            SetHoldIndex(0, h, seconds);
            SetHoldIndex(1, h, seconds);
        }
    }
}
