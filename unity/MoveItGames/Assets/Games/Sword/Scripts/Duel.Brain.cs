using System;
using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// The opponent's mind, kept small and readable like Superboks!'s (the user: "don't over-AI it, keep it well designed";
    /// before that, about boxing: "I want the enemy as an actual AI making decisions", not quick-time prompts). Every
    /// opponent runs the same few rules; its <see cref="OpponentProfile"/> and its place in the climb set how well:
    /// <list type="bullet">
    /// <item><b>It sees</b> the hero with its own reaction time (<see cref="SwordLevel.Reaction"/>): the shield, where the
    /// head is, a duck or a jump.</item>
    /// <item><b>It attacks</b> on its own rhythm (<see cref="SwordLevel.AttackGap"/>, sooner against a lowered shield), and
    /// picks the cut for the opening it sees: a slash under a flat shield, a chop over an upright one, a sweep at someone
    /// standing behind any shield, a chop at a ducker, a slash from the side the hero leans to. A smart one
    /// (<see cref="SwordLevel.Smart"/>) picks the best nearly always, a weak one nearly at random. Combos, and a
    /// champion's power attack now and then.</item>
    /// <item><b>It aims</b> where it sees the head, following it through the first part of its wind-up
    /// (<see cref="SwordLevel.Track"/>), then the aim is fixed: a head that moves now escapes.</item>
    /// <item><b>It defends</b> some of the hero's cuts as they come (<see cref="SwordLevel.DefendSkill"/>): its shield to
    /// where the cut goes, or a sidestep; then it may strike straight back (<see cref="SwordLevel.CounterRate"/>).</item>
    /// <item><b>It reacts</b> to being cut: a flinch; after cuts in a row it hides behind its shield (a two-handed chop
    /// breaks it); after more, it's dizzy. Its shield drifts to where it was being cut.</item>
    /// </list>
    /// Two have a trick of their own: the drummer's fixed beat (<see cref="OpponentProfile.Rhythm"/>) and the shadow, who
    /// learns the hero's favourite cut and guards against it (<see cref="OpponentProfile.Mirror"/>).
    /// </summary>
    public sealed partial class Duel
    {
        /// <summary>Test hook: it neither attacks nor defends on its own (its stance guard still stops what it covers).</summary>
        public bool Passive { get; set; }
        /// <summary>The aim is fixed (the moment in the wind-up after which a head that moves escapes).</summary>
        public bool Committed => _committed;
        /// <summary>The hero's favourite cut as the shadow has learnt it (0 chop, 1 slash, 2 two-handed), -1 none yet.</summary>
        public int Favourite => _favourite;

        /// <summary>Through its wind-up (this share of it) its shield stays where it was: a cut round it lands (and may stop
        /// the attack), one into it is blocked. (Half of it, like Superboks!'s guard, let a flailing player land most cuts in
        /// the opponents' tells.)</summary>
        public const float GuardedWindUp = 1f;

        double _holdUntil = double.NegativeInfinity, _guardUntil = double.NegativeInfinity, _thinkAt, _nextAttack, _guardChangeAt;
        bool _committed, _counterNext;
        float _commitAt, _dizzyCooldown;
        int _rhythmStep, _favourite = -1;
        int _lastSide = 1;
        // the hero's cuts that met its shield (or nothing) since one last landed
        int _bounced;
        // where the hero's cuts have been landing lately (from above, from the sides), and which cuts the hero swings
        float _hitHigh, _hitSide;
        readonly float[] _kinds = new float[3];

        /// <summary>The drummer's beat: from one cut's start to the next's (s), room for its slowest cut and a pause.</summary>
        double Beat => Level.Tell * 1.08f + Level.StrikeTime + MaxWait + Level.Recover + Level.AttackGap * 0.5f;

        /// <summary>What it saw of the hero.</summary>
        struct Seen
        {
            public bool Valid, Ducking, Jumping;
            public Guard Shield;
            public Vector2 Head;
        }

        void InitBrain()
        {
            _thinkAt = 0.6;
            _nextAttack = 0.9 + Level.AttackGap * 0.4;
            Foe.Guard = PreferredGuard();
            _guardChangeAt = Level.GuardHold;
        }

        void RoundBegins()
        {
            _counterNext = false;
            _nextAttack = Time + SwordLevel.StartSeconds + 0.6 + Level.AttackGap * 0.3;
            Hold(0.6f);
        }

        /// <summary>No attacks of its own for <paramref name="seconds"/>.</summary>
        void Hold(float seconds)
        {
            if (Time + seconds > _holdUntil) _holdUntil = Time + seconds;
        }

        // ------------------------------------------------------------------ seeing the hero

        Seen Perceive()
        {
            if (Hero.Poses.Count == 0) return new Seen { Valid = false };
            double at = Math.Min(Time - Level.Reaction, Hero.SawUntil);
            var p = PoseAt(Hero, at);
            bool broken = at < Hero.ShieldBrokenUntil;
            return new Seen
            {
                Valid = true, Shield = broken ? Guard.Open : p.Shield, Head = p.Head, Ducking = p.Head.y < -0.08f, Jumping = p.Head.y > 0.06f,
            };
        }

        /// <summary>The hero's cut, as it learns of it: it may block or sidestep it.</summary>
        void SeesSwing(Cut cut)
        {
            int kind = cut == Cut.Chop ? 0 : cut == Cut.Slash ? 1 : 2;
            for (int k = 0; k < _kinds.Length; k++) _kinds[k] *= 0.85f;
            _kinds[kind] += 1f;
            if (Opponent.Mirror)
            {
                int best = 0;
                for (int k = 1; k < _kinds.Length; k++) if (_kinds[k] > _kinds[best]) best = k;
                _favourite = _kinds[best] >= 2.5f ? best : -1;
            }
            if (Passive) return;
            var f = Foe;
            // winding up it trusts its shield (it doesn't give up its attack to block: flailing at it didn't stop its
            // attacks); out of a flinch or late in its recovery it defends
            bool ready = f.Act is Act.Ready or Act.Blocking || Gathered(f)
                         || f.Act == Act.Recover && f.ActTime > f.ActLength * 0.5f;
            if (!ready) return;
            if (Covers(f.Guard, cut))
            {
                // its shield is there already: it keeps it there (winding up, it goes on: the shield takes the cut), and
                // may strike back out of the block
                if (f.Act == Act.WindUp) return;
                if (f.Act != Act.Blocking) f.Set(Act.Blocking, BlockTime * 2f);
                // the hero's sword bounces off: Wii's computer strikes into that recoil at its rank's counter rate
                if (Rand() < Level.CounterRate) _counterNext = true;
                return;
            }
            // cuts bouncing off its shield one after another: a smart one reads the wild swinging and defends more
            float p = Level.DefendSkill * (f.Act == Act.Recover ? 0.5f : 1f) * (1f + 0.3f * Math.Min(3, _bounced) * Level.Smart);
            p = Mathf.Min(0.9f, p);
            // the shadow reads the hero's favourite cut
            if (Opponent.Mirror && kind == _favourite) p = Mathf.Min(0.85f, p + 0.35f);
            if (Rand() >= p) return;
            if (f.Act == Act.WindUp) CancelAttack();
            // a sidestep, or the shield to where it goes (a two-handed chop knocks any shield aside: a sidestep)
            bool slip = cut == Cut.Cleave || Rand() < Opponent.Slip;
            if (slip) f.Set(Act.Slipping, SlipTime);
            else
            {
                ChangeGuard(cut == Cut.Chop ? Guard.High : Guard.Front, 0.9f);
                f.Set(Act.Blocking, BlockTime * 2.5f);
            }
            Add(new DuelEvent { Kind = DuelEventKind.Defends, Fighter = 1, Attacker = 0, Cut = cut, Outcome = slip ? Outcome.Missed : Outcome.Blocked });
            _counterNext = Rand() < Level.CounterRate;
        }

        /// <summary>The hero's cut went into its shield.</summary>
        void CutBlocked()
        {
            _bounced++;
            var f = Foe;
            if (f.Act is Act.Ready or Act.Blocking) f.Set(Act.Blocking, Mathf.Max(BlockTime, f.ActLength - f.ActTime));
        }

        /// <summary>A hero cut landed: what it does to it (a trade, a flinch as long as the cut was hard, hiding behind the
        /// shield, dizzy).</summary>
        void TookCut(Cut cut, bool interrupted, bool broke, HitClass cls = HitClass.Medium)
        {
            var f = Foe;
            _bounced = 0;
            if (cut == Cut.Slash) _hitSide += 1f;
            else _hitHigh += 1f;
            if (f.Act is Act.Strike or Act.Impact or Act.Throwing) return;   // a trade: its cut comes anyway
            if (f.Act == Act.WindUp && !interrupted) return;                 // it takes it and strikes
            if (interrupted) CancelAttack();
            if (Hero.Combo >= Level.ComboToDizzy && _dizzyCooldown <= 0f)
            {
                f.Set(Act.Dizzy, Level.DizzyTime);
                _dizzyCooldown = 6f;
                _counterNext = false;
                Add(new DuelEvent { Kind = DuelEventKind.Dizzy, Fighter = 1, Combo = Hero.Combo });
                return;
            }
            if (broke)
            {
                // its shield knocked aside: off balance, open
                f.Set(Act.Staggered, Level.Staggered);
                _counterNext = false;
                return;
            }
            if (f.Act is Act.Dizzy or Act.Staggered or Act.Taunt) return;   // open: more cuts until its time is up
            if (Hero.Combo >= Level.CoverAfter)
            {
                // cuts in a row: it hides behind its shield (a two-handed chop breaks it), and may strike out of it
                f.Set(Act.Covering, CoverTime);
                if (Rand() < Level.CounterRate * 0.5f) _counterNext = true;
                Add(new DuelEvent { Kind = DuelEventKind.Covers, Fighter = 1, Combo = Hero.Combo });
                return;
            }
            // Wii's three classes: a light cut a short flinch, a hard one knocks it round for a quarter second more
            f.Set(Act.Hurt, SwordLevel.HurtOf(cls));
            // a strong one shrugs a light cut off and strikes straight back (mashing at it isn't free); never a hard one
            float shrug = cls == HitClass.Small ? 0.9f : cls == HitClass.Medium ? 0.45f : 0f;
            if (Rand() < Level.CounterRate * shrug * Level.Strength) _counterNext = true;
        }

        // ------------------------------------------------------------------ every step

        void Brain(float dt)
        {
            var f = Foe;
            if (_dizzyCooldown > 0f) _dizzyCooldown -= dt;
            _hitHigh *= Mathf.Exp(-dt / 3f);
            _hitSide *= Mathf.Exp(-dt / 3f);
            switch (f.Act)
            {
                case Act.Ready:
                    if (Time >= _guardUntil && Time >= _guardChangeAt) ChangeGuard(PreferredGuard(), 0f);
                    Think();
                    break;
                case Act.WindUp:
                    if (!_committed && f.ActTime >= _commitAt) Commit();
                    if (f.ActTime < f.ActLength) break;
                    if (!_committed) Commit();
                    if (f.Attack.Cut == Cut.Bolt)
                    {
                        Throw();
                        break;
                    }
                    f.Set(Act.Strike, Level.StrikeTime);
                    Add(new DuelEvent { Kind = DuelEventKind.Strike, Fighter = 0, Attacker = 1, Cut = f.Attack.Cut, Side = f.Attack.Side, Aim = f.Attack.Aim });
                    break;
                case Act.Strike:
                    if (f.ActTime < f.ActLength) break;
                    _impactAt = Time;
                    f.Set(Act.Impact, MaxWait);
                    goto case Act.Impact;
                case Act.Impact:
                    // the hitstop: the result once the camera has told what the hero did just before the blade arrived
                    if (Hero.SawUntil < _impactAt - DecideLead && f.ActTime < MaxWait) break;
                    Resolve();
                    break;
                case Act.Blocking:
                case Act.Slipping:
                case Act.Covering:
                    // out of a defence that worked, straight into the counter
                    if (_counterNext && f.ActTime >= Mathf.Min(f.ActLength, BlockTime) * 0.8f && !Passive && Time >= _holdUntil)
                    {
                        StartCounter();
                        break;
                    }
                    if (f.ActTime >= f.ActLength) f.Set(Act.Ready, 0f);
                    break;
                case Act.Hurt:
                    // out of a flinch it decides at once (a flurry starved its mind)
                    if (f.ActTime >= f.ActLength)
                    {
                        f.Set(Act.Ready, 0f);
                        _thinkAt = Math.Min(_thinkAt, Time);
                    }
                    break;
                case Act.Recover: case Act.Staggered: case Act.Dizzy: case Act.Taunt: case Act.Throwing:
                    if (f.ActTime >= f.ActLength) f.Set(Act.Ready, 0f);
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
                // a drummer: its cuts in order, each starting on its beat (the beat is its weakness: it can be read)
                if (Time < _nextAttack) return;
                var m = Opponent.Moves[_rhythmStep % Opponent.Moves.Length].cut;
                var a = new DuelAttack { Cut = m, Side = _rhythmStep / Opponent.Moves.Length % 2 == 0 ? -1 : 1 };
                _rhythmStep++;
                double beat = Math.Max(_nextAttack, Time - 0.1);
                Begin(a);
                _nextAttack = beat + Beat;
                return;
            }
            if (Time < _thinkAt) return;
            _thinkAt = Time + Level.ThinkInterval * (0.7f + 0.6f * Rand());
            var seen = Perceive();
            // a lowered shield is a reason to go now
            double due = _nextAttack - (seen.Valid && seen.Shield == Guard.Open ? Level.AttackGap * 0.25 * Level.Smart : 0.0);
            if (Time < due)
            {
                // nothing to do yet: once in a while a champion shows off when it's winning (not at someone swinging at it)
                if (Rand() < Opponent.Taunt * 0.02f && Line < -0.6f && Calm)
                {
                    Foe.Set(Act.Taunt, TauntTime);
                    Add(new DuelEvent { Kind = DuelEventKind.Taunt, Fighter = 1 });
                }
                return;
            }
            Decide(seen);
        }

        /// <summary>The cut to make, by what it sees: each of its cuts weighted by how open the hero is to it.</summary>
        void Decide(Seen seen)
        {
            var o = Opponent;
            bool shield = seen.Valid && seen.Shield != Guard.Open;
            // a power attack now and then (champions): more against a raised shield (they go through it)
            if (o.Specials.Length > 0 && Rand() < Level.SpecialShare * (shield ? 1.4f : 1f))
            {
                var special = o.Specials[_rng.Next(o.Specials.Length)];
                Begin(new DuelAttack { Cut = special, Side = SideFor(special, seen.Head.x) });
                return;
            }
            Span<float> worth = stackalloc float[8];
            int n = Math.Min(8, o.Moves.Length);
            for (int i = 0; i < n; i++) worth[i] = o.Moves[i].weight * Opening(o.Moves[i].cut, seen.Valid ? seen.Shield : Guard.Open, seen.Ducking,
                                                                                 seen.Jumping, seen.Valid ? seen.Head.x : 0f, Level.ShieldExact);
            var m = o.Moves[Choose(worth.Slice(0, n))].cut;
            int follow = Rand() < Level.ComboChance ? (Rand() < 0.3f ? 2 : 1) : 0;
            Begin(new DuelAttack { Cut = m, Side = SideFor(m, seen.Head.x), Follow = follow });
        }

        /// <summary>Picks an option by what it's worth: a smart fighter the best one (nearly always), a weak one nearly at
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

        /// <summary>How open the hero is to <paramref name="cut"/> as it sees them: a flat shield leaves the sides open, an
        /// upright one the top, any shield the legs; a ducker the top, a jumper anything but the legs.</summary>
        public static float Opening(Cut cut, Guard shield, bool ducking, bool jumping, float lean, bool exact)
        {
            bool stops = SwordCampaign.ShieldStops(shield, cut, exact);
            float open = stops ? 0.35f : shield == Guard.Open ? 1.2f : 1.6f;
            switch (cut)
            {
                case Cut.Chop: return open * (ducking ? 2f : 1f);
                case Cut.Slash: return open * (ducking ? 0.4f : 1f) * (Mathf.Abs(lean) > 0.05f ? 1.4f : 1f);
                case Cut.Thrust: return open * (ducking ? 0.6f : 1.05f);
                case Cut.Sweep: return (shield != Guard.Open ? 1.5f : 0.9f) * (jumping ? 0.3f : 1f) * (ducking ? 1.3f : 1f);
                default: return 1f;
            }
        }

        /// <summary>The side a slash (a sweep, a spin, the fire) comes from: the side the hero leans to (it catches a lean),
        /// else either.</summary>
        int SideFor(Cut cut, float lean)
        {
            if (!FromSide(cut)) return 0;
            if (Mathf.Abs(lean) > 0.04f && Rand() < 0.4f + 0.5f * Level.Smart) return lean > 0f ? 1 : -1;
            return Rand() < 0.5f ? -1 : 1;
        }

        // ------------------------------------------------------------------ its attacks

        /// <summary>Starts the wind-up of <paramref name="a"/>; the aim follows the hero until <see cref="SwordLevel.Track"/>
        /// of the wind-up, then it's fixed.</summary>
        void Begin(DuelAttack a, Vector2? aim = null)
        {
            if (!FromSide(a.Cut)) a.Side = 0;
            else if (a.Side == 0) a.Side = Rand() < 0.5f ? -1 : 1;
            float tell = Level.TellFor(a.Cut) * (a.Quick ? 0.55f : 1f);
            if (Opponent.TellJitter > 0f && !a.Power) tell *= 1f + (Rand() * 2f - 1f) * Opponent.TellJitter;
            // a feint (Wii's strong duellists): the wind-up shows the cut the other shield stops, and the blade turns into
            // the one it chose at the commit (the shield raised for what it showed is the wrong one)
            a.Feint = false;
            if (!aim.HasValue && !a.Quick && !Opponent.Rhythm && Level.FeintShare > 0f && Rand() < Level.FeintShare)
            {
                var shown = FeintOf(a.Cut);
                if (shown != a.Cut)
                {
                    a.Feint = true;
                    a.FeintTo = a.Cut;
                    a.Cut = shown;
                    a.Side = FromSide(shown) ? (Rand() < 0.5f ? -1 : 1) : 0;
                    tell = Level.TellFor(shown) * (1f + (Rand() * 2f - 1f) * Opponent.TellJitter);
                }
            }
            a.Committed = double.NaN;
            _committed = false;
            _commitAt = tell * (a.Quick ? 0.5f : Level.Track);
            if (aim.HasValue)
            {
                a.Aim = aim.Value;
                a.Committed = Time;
                _committed = true;
            }
            Foe.Attack = a;
            Foe.Set(Act.WindUp, tell);
            if (FromSide(a.Cut)) _lastSide = a.Side;
            Foe.Thrown++;
            Add(new DuelEvent { Kind = DuelEventKind.WindUp, Fighter = 0, Attacker = 1, Cut = a.Cut, Side = a.Side });
            if (!_committed && _commitAt <= 0f) Commit();
        }

        /// <summary>What a feint shows for the cut it means: the one the other shield stops (a slash's drawn-back sword for a
        /// chop, a raised one for a slash or a thrust).</summary>
        static Cut FeintOf(Cut c) => c switch { Cut.Chop => Cut.Slash, Cut.Slash => Cut.Chop, Cut.Thrust => Cut.Chop, _ => c };

        /// <summary>Fixes the aim: where it sees the hero's head now, with its error. A feint turns here, and leaves at least
        /// <see cref="FeintLeft"/> of its wind-up to see it.</summary>
        void Commit()
        {
            _committed = true;
            var a = Foe.Attack;
            var seen = Perceive();
            if (a.Feint)
            {
                a.Feint = false;
                a.Cut = a.FeintTo;
                a.Side = SideFor(a.Cut, seen.Valid ? seen.Head.x : 0f);
                if (FromSide(a.Cut)) _lastSide = a.Side;
                Foe.ActLength = Mathf.Max(Foe.ActLength, Foe.ActTime + FeintLeft);
                Foe.Feints++;
                Add(new DuelEvent { Kind = DuelEventKind.Feint, Fighter = 0, Attacker = 1, Cut = a.Cut, Side = a.Side });
            }
            var aim = seen.Valid ? seen.Head : Vector2.zero;
            aim += new Vector2(Gauss(), Gauss() * 0.6f) * Level.AimError;
            // slashes, spins and the fire go across at a standing head's height: never above it
            if (a.Cut is Cut.Slash or Cut.Spin or Cut.Fire) aim.y = Mathf.Min(aim.y, 0f);
            a.Aim = aim;
            a.Committed = Time;
            Foe.Attack = a;
        }

        float Gauss()
        {
            float u = Mathf.Max(1e-6f, Rand()), v = Rand();
            return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * v);
        }

        static bool Has((Cut cut, float weight)[] moves, Cut c)
        {
            foreach (var m in moves) if (m.cut == c) return true;
            return false;
        }

        /// <summary>Straight out of a defence: a quick slash or thrust.</summary>
        void StartCounter()
        {
            _counterNext = false;
            Foe.CountersMade++;
            var o = Opponent;
            var m = Has(o.Moves, Cut.Thrust) && Rand() < 0.5f ? Cut.Thrust : Has(o.Moves, Cut.Slash) ? Cut.Slash : Cut.Chop;
            Begin(new DuelAttack { Cut = m, Side = -_lastSide, Quick = true });
        }

        void CancelAttack(Act next = Act.Ready, float length = 0f)
        {
            var f = Foe;
            if (f.Act is not (Act.WindUp or Act.Strike or Act.Impact)) return;
            var a = f.Attack;
            a.Follow = 0;
            f.Attack = a;
            f.Set(next, length);
            _nextAttack = Math.Max(_nextAttack, Time + Level.AttackGap * 0.6);
        }

        /// <summary>After its cut resolved: the combo's next cut, or open for a moment (staggered after a dodge), or showing
        /// off after a hit.</summary>
        void AfterAttack(DuelAttack a, Outcome outcome)
        {
            var f = Foe;
            // the drummer keeps its beat (set when the cut started); the others vary their rhythm
            if (!Opponent.Rhythm) _nextAttack = Time + Level.AttackGap * (0.6f + 0.8f * Rand());
            // into the hero's shield: Wii's recoil, its sword knocked back, open for a moment (the hero's counter), unless
            // a strong one presses its combo on round the shield (Wii's "retry")
            if (outcome == Outcome.Blocked && !a.Power && !(a.Follow > 0 && Rand() < Level.RetryShare))
            {
                f.Set(Act.Staggered, Level.Recoil);
                f.Recoils++;
                Add(new DuelEvent { Kind = DuelEventKind.Recoil, Fighter = 1, Attacker = 0, Cut = a.Cut, Side = a.Side });
                return;
            }
            if (a.Follow > 0 && outcome != Outcome.Dodged)
            {
                var next = new DuelAttack { Cut = ComboNext(a.Cut, outcome), Quick = true, Follow = a.Follow - 1 };
                next.Side = FromSide(next.Cut) ? (a.Side == 0 ? 1 : -a.Side) : 0;
                Begin(next);
                return;
            }
            if (outcome == Outcome.Dodged)
            {
                f.Set(Act.Staggered, Level.Staggered * (a.Power ? 1.3f : 1f));
                return;
            }
            if (outcome == Outcome.Hit && Calm && Rand() < Opponent.Taunt * 0.6f)
            {
                f.Set(Act.Taunt, TauntTime);
                Add(new DuelEvent { Kind = DuelEventKind.Taunt, Fighter = 1 });
                return;
            }
            f.Set(Act.Recover, Level.Recover * (outcome == Outcome.Blocked ? 1f : 0.6f));
        }

        /// <summary>The hero hasn't swung for a while: room to show off.</summary>
        bool Calm => Hero.Swings.Count == 0 || Time - Hero.Swings[Hero.Swings.Count - 1] > 1.2;

        /// <summary>A combo's next cut: the natural pairs (a chop then a slash, a slash then a thrust...), round the shield
        /// if the first was blocked.</summary>
        Cut ComboNext(Cut first, Outcome outcome)
        {
            var o = Opponent;
            Cut want = first switch
            {
                Cut.Chop => Cut.Slash,
                Cut.Slash => Rand() < 0.5f ? Cut.Thrust : Cut.Chop,
                Cut.Thrust => Cut.Slash,
                Cut.Sweep => Cut.Chop,
                _ => Cut.Slash,
            };
            if (outcome == Outcome.Blocked && Rand() < Level.Smart)
            {
                // round the shield it met
                var shield = Hero.LastPose.Shield;
                want = shield == Guard.High ? Cut.Slash : shield == Guard.Front ? Cut.Chop : want;
                if (Has(o.Moves, Cut.Sweep) && Rand() < 0.35f) want = Cut.Sweep;
            }
            if (Has(o.Moves, want)) return want;
            return SwordCampaign.IsPower(first) || first == Cut.Bolt ? o.Moves[0].cut : first;
        }

        // ------------------------------------------------------------------ its guard

        Guard PreferredGuard()
        {
            // the shadow guards against the hero's favourite cut
            if (Opponent.Mirror && _favourite >= 0 && _favourite < 2 && Rand() < 0.8f) return _favourite == 0 ? Guard.High : Guard.Front;
            // it covers where it was being cut
            if (_hitHigh + _hitSide > 1.5f && Rand() < Level.Smart) return _hitHigh > _hitSide ? Guard.High : Guard.Front;
            if (Rand() < Level.OpenShare) return Guard.Open;
            float high = Opponent.HighGuard, front = Opponent.FrontGuard;
            if (high + front <= 0f) return Guard.Open;
            return Rand() * (high + front) < high ? Guard.High : Guard.Front;
        }

        /// <summary>Its shield to <paramref name="guard"/>, kept there at least <paramref name="seconds"/>.</summary>
        void ChangeGuard(Guard guard, float seconds)
        {
            _guardChangeAt = Time + Level.GuardHold * (0.7f + 0.6f * Rand());
            if (seconds > 0f) _guardUntil = Math.Max(_guardUntil, Time + seconds);
            if (guard == Foe.Guard) return;
            Foe.Guard = guard;
            Add(new DuelEvent { Kind = DuelEventKind.GuardChange, Fighter = 1 });
        }
    }
}
