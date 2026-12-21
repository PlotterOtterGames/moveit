using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// The computer duellist after Wii's (docs/wii-sword.md "The computer"): a brain that chooses, its sword's moves as Wii's
    /// motion manager makes them. Between attacks it stands in a stance or behind a guard (a line among Wii's eight
    /// directions), choosing again now and then, and walks round the other. In reach and free it attacks at its rate: its
    /// sword drawn back the other way first and held (the tell), then the lunge and the cut; sometimes a feint (another cut
    /// shown first) or a combo. When the other cuts at it, it guards with its rate, turning the guard across the cut as often
    /// as its record says, if it can in time; after its guard stopped a cut it strikes straight back into the recoil at its
    /// counter rate. <b>It watches the other's sword</b> (Wii's, read and measured 2026-12-17): a guard it holds between attacks
    /// turns across the line the other holds its sword in as often as its record says (so a cut along the sword's own line is
    /// stopped, and the other has to change its line quicker than the guard turns), its stance answers the other's lean, and
    /// the strong ones raise their guard again out of a recoil. It writes the same <see cref="DuelInput"/> and calls the same
    /// <see cref="BladeDuel.StartCut"/> as a person's camera does. Engine-free.
    /// </summary>
    public sealed class BladeCpu
    {
        public readonly CpuStyle Style;
        readonly int _me;
        readonly System.Random _rng;

        float _now, _holdLeft, _guardAngle, _swordAngle = 60f, _circle, _circleLeft, _busyUntil;
        bool _guarding, _rechoose, _following, _stanceFollow, _staggerGuard;
        /// <summary>The other's sword as this one has seen it (time, line in its own view, how much shows), to be read
        /// <see cref="CpuStyle.Reaction"/> late.</summary>
        readonly float[] _eyeTime = new float[64], _eyeAngle = new float[64], _eyeShown = new float[64];
        int _eyeCount;
        float _defendAt = -1f, _defendAngle, _defendUntil = -1f;
        float _counterAt = -1f, _comboAt = -1f;
        int _comboLeft;
        Vector2 _lastWay = Vector2.right;

        /// <summary>It attacks again only this long after it was last busy (its cut, a recoil, a hit taken; ours: Wii's tells
        /// are shorter, so its duellists are busy less).</summary>
        public static float Breather = 0.5f;
        /// <summary>Farther than this from the middle it doesn't circle outward (m).</summary>
        public static float SafeFromMiddle = 3.5f;

        /// <summary>Cuts it has seen coming and guarded against in time, attacks, counters (the game's log and tests).</summary>
        public int Defended, Attacks, Counters;

        public BladeCpu(CpuStyle style, int me, int seed)
        {
            Style = style;
            _me = me;
            _rng = new System.Random(seed);
        }

        float Next => (float)_rng.NextDouble();
        bool Chance(float p) => Next < p;

        /// <summary>Wii's eight guard directions as lines (degrees, 0 = level).</summary>
        static readonly float[] GuardLines = { 0f, 45f, 90f, 135f };

        /// <summary>The ways its cuts go, in its own view, and how often (ours: Wii's nine stance directions draw back to
        /// these; up-cuts are rare).</summary>
        static readonly Vector2[] Ways =
        {
            new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, -1f), new Vector2(0.71f, -0.71f), new Vector2(-0.71f, -0.71f),
            new Vector2(0f, 1f), new Vector2(0.71f, 0.71f), new Vector2(-0.71f, 0.71f),
        };
        static readonly float[] WayWeights = { 3f, 3f, 3f, 2f, 2f, 1f, 0.5f, 0.5f };

        Vector2 AnyWay()
        {
            float total = 0f;
            foreach (var w in WayWeights) total += w;
            float pick = Next * total;
            for (int i = 0; i < Ways.Length; i++)
            {
                pick -= WayWeights[i];
                if (pick <= 0f) return Ways[i].normalized;
            }
            return Ways[0];
        }

        public void Think(BladeDuel duel, float dt)
        {
            _now = duel.Time;
            var me = duel.Duellists[_me];
            var other = duel.Duellists[1 - _me];
            Watch(other);
            if (duel.Phase != DuelPhase.Fighting)
            {
                _defendAt = _counterAt = _comboAt = -1f;
                _comboLeft = 0;
                Write(me, false);
                return;
            }

            foreach (var e in duel.Events)
            {
                if (e.Kind == DuelEventKind.Cut && e.Duellist == other.Index && Chance(Style.DefendRate))
                {
                    // it sees the cut coming: a guard across it (or any line), up after its reaction
                    var way = BladeRules.AsOtherSees(e.Way);
                    _defendAngle = Chance(Style.DefendFollow)
                        ? Mathf.Repeat(Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg + 90f, 180f)
                        : GuardLines[_rng.Next(GuardLines.Length)];
                    _defendAt = _now + Style.Reaction;
                }
                else if (e.Kind == DuelEventKind.Blocked && e.Duellist == other.Index && Chance(Style.CounterRate))
                    _counterAt = _now + Mathf.Min(Style.Reaction, 0.15f);
                else if ((e.Kind == DuelEventKind.Hit || e.Kind == DuelEventKind.Missed) && e.Duellist == _me && _comboLeft > 0)
                    _comboAt = _now + Style.ComboWait;
                else if ((e.Kind == DuelEventKind.Blocked || e.Kind == DuelEventKind.Clash) && e.Duellist == _me)
                {
                    _comboLeft = 0;
                    // knocked back: the strong ones get their guard up again before the recoil is over (Wii's stagger defence)
                    _staggerGuard = e.Kind == DuelEventKind.Blocked && Chance(Style.StaggerDefense);
                    if (_staggerGuard) _following = Chance(Style.GuardFollow);
                }
                else if (e.Kind == DuelEventKind.Hit && e.Duellist == other.Index)
                    _comboLeft = 0;
            }

            if (_defendAt >= 0f && _now >= _defendAt)
            {
                _defendAt = -1f;
                // from a stance, a guard or its own wind-up (the attack dropped: its sword was ready)
                if (me.Free || me.Stance == Stance.Windup)
                {
                    _guarding = true;
                    _guardAngle = _defendAngle;
                    _defendUntil = _now + Mathf.Max(Style.HoldSeconds, 0.7f);
                    Defended++;
                }
            }

            if (me.Free && _counterAt >= 0f && _now >= _counterAt)
            {
                _counterAt = -1f;
                // straight back into the recoil: a short draw-back
                if (Attack(duel, Style.Tell * 0.35f, false)) Counters++;
            }
            else if (me.Free && _comboAt >= 0f && _now >= _comboAt)
            {
                _comboAt = -1f;
                _comboLeft--;
                Attack(duel, Style.ComboWait * 0.5f + 0.1f, true);
            }
            // Wii's: it attacks while the player is within reach and free (not cutting or walking back from a cut)
            else if ((me.Stance == Stance.Ready || me.Stance == Stance.Guard) && _now >= _defendUntil && _now >= _busyUntil
                     && (other.Stance == Stance.Ready || other.Stance == Stance.Guard)
                     && _counterAt < 0f && _comboAt < 0f && duel.Gap <= BladeRules.Reach + BladeRules.LungeMax
                     && Chance(1f - Mathf.Exp(-Style.AttackRate * dt)))
            {
                _comboLeft = Chance(Style.ComboShare) ? Mathf.Max(0, Style.ComboMax - 1) : 0;
                Attacks++;
                Attack(duel, Style.Tell * (0.9f + 0.2f * Next), false);
            }

            // after its own cut (or being hit, or blocked): back behind its stance or guard at once, a breather before attacking
            if (!me.Free || me.Stance == Stance.Returning)
            {
                _busyUntil = _now + Breather;
                _rechoose = true;
                if (me.Stance == Stance.Recoil) _guarding = _staggerGuard;
            }
            else if (_rechoose)
            {
                _rechoose = false;
                _holdLeft = 0f;
            }
            // between attacks: a stance or a guard, chosen again now and then (never in the middle of its own cut)
            _holdLeft -= dt;
            if (_holdLeft <= 0f && me.Free && _now >= _defendUntil)
            {
                _holdLeft = Style.HoldSeconds * (0.9f + 0.2f * Next);
                _guarding = Chance(Style.GuardShare);
                _following = _guarding && Chance(Style.GuardFollow);
                _stanceFollow = !_guarding && Chance(Style.StanceFollow);
                _staggerGuard = false;
                if (!_following) _guardAngle = GuardLines[_rng.Next(GuardLines.Length)];
                _swordAngle = 30f + 120f * Next;
            }
            Follow(dt);
            _circleLeft -= dt;
            if (_circleLeft <= 0f)
            {
                _circleLeft = 1.5f + 2.5f * Next;
                _circle = Chance(Style.Circling) ? (Chance(0.5f) ? -1f : 1f) : 0f;
            }
            // near the edge it doesn't walk round toward the water (ours; Wii's only drifts)
            if (me.FromMiddle > SafeFromMiddle && _circle != 0f)
            {
                var toward = other.Position - me.Position;
                var round = new Vector2(toward.y, -toward.x) * _circle;
                if (Vector2.Dot(round, me.Position) > 0f) _circle = 0f;
            }
            Write(me, _guarding);
        }

        /// <summary>What it sees of the other's sword this frame (its line turned into this one's own view).</summary>
        void Watch(Duellist other)
        {
            int i = _eyeCount % _eyeTime.Length;
            _eyeTime[i] = _now;
            _eyeAngle[i] = BladeRules.AsOtherSees(other.Stance == Stance.Guard ? other.GuardAngle : other.Input.SwordAngle);
            _eyeShown[i] = other.Stance == Stance.Guard ? 1f : other.Input.SwordShown;
            _eyeCount++;
        }

        /// <summary>The other's sword as it was <see cref="CpuStyle.Reaction"/> ago: false if nothing that old is seen yet.</summary>
        bool Seen(out float angle, out float shown)
        {
            angle = shown = 0f;
            int n = Mathf.Min(_eyeCount, _eyeTime.Length);
            for (int k = 0; k < n; k++)
            {
                int i = (_eyeCount - 1 - k + _eyeTime.Length * 4) % _eyeTime.Length;
                if (_now - _eyeTime[i] < Style.Reaction) continue;
                angle = _eyeAngle[i];
                shown = _eyeShown[i];
                return true;
            }
            return false;
        }

        /// <summary>A guard that follows the other's sword turns across its line (Wii's: square to the player's blade within
        /// 6-9 frames); a stance that follows leans as the other's sword does (each in its own view, as Wii's did).</summary>
        void Follow(float dt)
        {
            if (!Seen(out float angle, out float shown) || shown < 0.3f) return;
            if (_guarding && _following)
            {
                float target = Mathf.Repeat(angle + 90f, 180f);
                float d = Mathf.DeltaAngle(_guardAngle * 2f, target * 2f) * 0.5f;
                float turn = BladeRules.GuardTurnRate * Style.TurnShare * dt;
                _guardAngle = Mathf.Repeat(_guardAngle + Mathf.Clamp(d, -turn, turn), 180f);
            }
            if (_stanceFollow) _swordAngle = Mathf.Repeat(BladeRules.AsOtherSees(angle), 180f);
        }

        bool Attack(BladeDuel duel, float windup, bool combo)
        {
            var way = combo ? new Vector2(-_lastWay.y, _lastWay.x) : AnyWay();
            if (combo && Chance(0.5f)) way = -way;
            var cut = Cut.Of(way, Style.SwingSpeed * (0.9f + 0.2f * Next));
            if (!combo && Chance(Style.FeintShare))
            {
                cut.Feint = true;
                cut.ShownWay = new Vector2(-way.y, way.x);  // Wii's: turned 90 degrees
                windup *= 1.25f;
            }
            _guarding = false;
            _lastWay = way;
            return duel.StartCut(_me, cut, windup);
        }

        void Write(Duellist me, bool guard)
        {
            me.Input = new DuelInput
            {
                Guard = guard, GuardAngle = _guardAngle, SwordAngle = _swordAngle, SwordShown = 0.8f,
                Hand = new Vector2(0.25f, -0.35f), Circle = _circle,
            };
        }
    }
}
