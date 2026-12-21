using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>How a simulated person duels (tests' balance and PerfLab's autoplay). Ours: Wii can't tell us how people play.</summary>
    public sealed class PersonStyle
    {
        public string Name = "";
        /// <summary>Seconds from seeing something to moving (on top of the camera's lag).</summary>
        public float Reaction = 0.3f;
        /// <summary>Sets its guard across a tell this often (else a wrong line), this far off (degrees, spread).</summary>
        public float GuardSkill = 0.8f, GuardError = 15f;
        /// <summary>Cuts along the computer's guard this often (else any way).</summary>
        public float ReadGuard = 0.7f;
        /// <summary>Strikes into an opening (the other recoiling, winding up, hurt) this often.</summary>
        public float Counter = 0.7f;
        /// <summary>Cuts of its own a second while nothing happens.</summary>
        public float Aggression = 0.3f;
        /// <summary>Its cuts' speeds (Wii's measure; ~2.2 × the hand's speed in torso lengths a second: a child's arm is as quick
        /// as an adult's in its own torso lengths).</summary>
        public float SwingMin = 8f, SwingMax = 16f;
        /// <summary>Holds a guard while waiting (else stands open).</summary>
        public bool Guards = true, Attacks = true;
        /// <summary>A camera's cut sometimes goes past the other (beside it, over its head).</summary>
        public float WildCut = 0.05f;
        /// <summary>From taking its sword to where a cut starts (the arm along the cut's line: what the other sees) to the cut
        /// (s); and how much of its sword shows across the picture while it waits (0.3: pointed at the other, a fencer's; 0.8:
        /// held up).</summary>
        public float Aim = 0.15f, HoldShown = 0.5f;
    }

    /// <summary>
    /// A simulated person in front of the camera: everything it does reaches the duel <see cref="Lag"/> late (the camera and
    /// the pose model); it sees the computer's tell after its reaction and sets a guard across the cut shown, follows a feint if
    /// quick enough, strikes into the other's openings and otherwise cuts now and then, along the other's guard if it reads
    /// it. Engine-free.
    /// </summary>
    public sealed class BladePerson
    {
        public readonly PersonStyle Style;
        readonly int _me;
        readonly System.Random _rng;
        public float Lag = 0.12f;

        struct Plan { public float At; public bool IsCut, IsAim; public Cut Cut; public bool Guard; public float Angle, Shown; }
        readonly List<Plan> _plans = new List<Plan>();
        float _now, _guardAngle = 90f, _seenWindupAt = -1f, _nextOwn, _heldAngle = 70f, _heldShown = 0.5f, _idleLeft;
        bool _guard;
        Vector2 _seenShown;
        int _attemptedFor = -1;

        public static readonly Dictionary<string, PersonStyle> Styles = new Dictionary<string, PersonStyle>
        {
            ["perfect"] = new PersonStyle { Name = "perfect", Reaction = 0.18f, GuardSkill = 1f, GuardError = 6f, ReadGuard = 1f, Counter = 1f, Aggression = 0.5f, SwingMin = 12f, SwingMax = 19f, WildCut = 0f, Aim = 0.08f, HoldShown = 0.3f },
            ["good"] = new PersonStyle { Name = "good", Reaction = 0.25f, GuardSkill = 0.9f, GuardError = 12f, ReadGuard = 0.8f, Counter = 0.85f, Aggression = 0.4f, SwingMin = 9f, SwingMax = 17f, Aim = 0.14f, HoldShown = 0.35f },
            ["careful child"] = new PersonStyle { Name = "careful child", Reaction = 0.38f, GuardSkill = 0.75f, GuardError = 20f, ReadGuard = 0.5f, Counter = 0.6f, Aggression = 0.3f, SwingMin = 7f, SwingMax = 15f, WildCut = 0.15f, Aim = 0.3f, HoldShown = 0.7f },
            ["child"] = new PersonStyle { Name = "child", Reaction = 0.5f, GuardSkill = 0.5f, GuardError = 28f, ReadGuard = 0.25f, Counter = 0.4f, Aggression = 0.5f, SwingMin = 7f, SwingMax = 15f, WildCut = 0.25f, Aim = 0.35f, HoldShown = 0.8f },
            ["masher"] = new PersonStyle { Name = "masher", Reaction = 0.3f, GuardSkill = 0f, ReadGuard = 0f, Counter = 0f, Aggression = 1.5f, SwingMin = 8f, SwingMax = 16f, Guards = false, WildCut = 0.1f, Aim = 0.15f, HoldShown = 0.7f },
            ["turtle"] = new PersonStyle { Name = "turtle", Reaction = 0.3f, GuardSkill = 0.9f, GuardError = 12f, Counter = 0f, Aggression = 0f, Attacks = false },
            ["still"] = new PersonStyle { Name = "still", Guards = false, Attacks = false, Counter = 0f, Aggression = 0f, GuardSkill = 0f },
        };

        public BladePerson(PersonStyle style, int me, int seed)
        {
            Style = style;
            _me = me;
            _rng = new System.Random(seed);
            _guard = style.Guards;
            _nextOwn = 1f;
        }

        float Next => (float)_rng.NextDouble();
        bool Chance(float p) => Next < p;
        float Gauss() => (float)(System.Math.Sqrt(-2.0 * System.Math.Log(1.0 - _rng.NextDouble())) * System.Math.Cos(2.0 * System.Math.PI * _rng.NextDouble()));

        public void Think(BladeDuel duel, float dt)
        {
            _now = duel.Time;
            var me = duel.Duellists[_me];
            var other = duel.Duellists[1 - _me];
            if (duel.Phase != DuelPhase.Fighting)
            {
                _plans.Clear();
                Write(me);
                return;
            }

            // a tell: the guard across what it shows (a feint seen turning: again, if quick enough)
            if (other.Stance == Stance.Windup && Style.Guards)
            {
                bool fresh = _seenWindupAt < 0f || other.Clock < 0.05f && _now - _seenWindupAt > 0.2f;
                bool turned = (other.Cut.ShownWay - _seenShown).sqrMagnitude > 0.1f;
                if (fresh || turned)
                {
                    _seenWindupAt = _now;
                    _seenShown = other.Cut.ShownWay;
                    var way = BladeRules.AsOtherSees(other.Cut.ShownWay);
                    float across = Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg + 90f;
                    float angle = Chance(Style.GuardSkill) ? across + Gauss() * Style.GuardError : across + 90f + Gauss() * 20f;
                    Schedule(new Plan { At = _now + Style.Reaction, Guard = true, Angle = angle });
                }
            }
            if (other.Stance != Stance.Windup) _seenWindupAt = -1f;

            // an opening: strike into it once
            bool open = other.Stance == Stance.Recoil || other.Stance == Stance.Windup && other.Clock < 0.1f || other.Stance == Stance.Hurt;
            int openingId = open ? Mathf.RoundToInt((duel.Time - other.Clock) * 60f) : -1;
            if (Style.Attacks && open && openingId != _attemptedFor)
            {
                _attemptedFor = openingId;
                if (Chance(Style.Counter)) PlanCut(duel, other, Style.Reaction);
            }
            // a cut of its own now and then (sooner, if it reads them, while the other holds no guard)
            if (Style.Attacks && me.Free && !other.Cutting && _now >= _nextOwn)
            {
                _nextOwn = _now + (Style.Aggression > 0f ? -Mathf.Log(1f - Next * 0.999f) / Style.Aggression : 1e9f);
                PlanCut(duel, other, 0.05f);
            }
            else if (Style.Attacks && me.Free && other.Stance == Stance.Ready && _plans.Count == 0
                     && Chance(Style.ReadGuard * Style.Aggression * dt * 2f))
                PlanCut(duel, other, Style.Reaction);
            // where it holds its sword while waiting, changed now and then
            _idleLeft -= dt;
            if (_idleLeft <= 0f && _plans.Count == 0)
            {
                _idleLeft = 1f + 1.5f * Next;
                _heldAngle = 180f * Next;
                _heldShown = Mathf.Clamp01(Style.HoldShown + (Next - 0.5f) * 0.3f);
            }

            for (int i = 0; i < _plans.Count; i++)
            {
                var p = _plans[i];
                if (_now < p.At) continue;
                _plans.RemoveAt(i--);
                if (p.IsCut)
                {
                    duel.StartCut(_me, p.Cut);
                    if (Style.Guards) _guard = true;
                }
                else if (p.IsAim)
                {
                    _heldAngle = p.Angle;
                    _heldShown = p.Shown;
                    _idleLeft = 0.6f;
                }
                else
                {
                    _guard = p.Guard;
                    _guardAngle = p.Angle;
                }
            }
            Write(me);
        }

        void PlanCut(BladeDuel duel, Duellist other, float after)
        {
            Vector2 way;
            if (other.Stance == Stance.Guard && Chance(Style.ReadGuard))
            {
                // along its guard, as the other's line looks from here
                float a = (BladeRules.AsOtherSees(other.GuardAngle) + Gauss() * 10f) * Mathf.Deg2Rad;
                way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (way.y > 0.3f || Chance(0.5f) && way.y > -0.3f) way = -way;  // mostly downward or across
            }
            else
            {
                float a = (Next * 360f) * Mathf.Deg2Rad;
                way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            var cut = Cut.Of(way, Style.SwingMin + (Style.SwingMax - Style.SwingMin) * Next);
            cut.Reaches = !Chance(Style.WildCut);
            // the camera sees it late: the sword hand goes to where the cut starts (its line, which the other sees; out of a
            // guard the other hand stays and the guard holds until the sword hand breaks out), then the swing
            Schedule(new Plan { At = _now + after, IsAim = true, Angle = BladeReader.LineAngle(way), Shown = 0.9f });
            Schedule(new Plan { At = _now + after + Style.Aim, Guard = false, Angle = _guardAngle });
            Schedule(new Plan { At = _now + after + Style.Aim + Lag, IsCut = true, Cut = cut });
        }

        void Schedule(Plan p)
        {
            if (!p.IsCut) p.At += Lag;
            if (p.IsCut) _plans.RemoveAll(q => q.IsCut);  // one cut planned at a time
            _plans.Add(p);
        }

        void Write(Duellist me)
        {
            me.Input = new DuelInput
            {
                Guard = _guard && Style.Guards, GuardAngle = Mathf.Repeat(_guardAngle, 180f),
                Hand = new Vector2(0.3f, -0.3f), SwordAngle = Mathf.Repeat(_heldAngle, 180f), SwordShown = _heldShown,
            };
        }
    }
}
