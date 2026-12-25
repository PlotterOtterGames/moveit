using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// The ladder (2026-12-25): twelve computer boxers, weakest first, four in each of three places, the last of each four its boss
    /// (<see cref="RingProgress"/>). They are one kind of boxer on the steps of Wii's ladder (<see cref="CpuStyle.At"/>; Wii has 39, picked
    /// by your skill points) and differ in the guards they keep (<see cref="GuardShape"/>), so each is beaten a little their own way:
    /// Arta's gloves are low and her face is open; Beni's are before his face (hooks go round them, or hit his body); Mira's are at her
    /// cheeks (straight down the middle); then they change, sooner and sooner, and cover up and strike back more.
    /// <para>To change one: their line here (name, skill 0..1, how often they throw wildly, after how many hits they close up, how often they
    /// strike back, how often at the body, how long they keep a guard, their guards). Their looks: art/boks/boxers.blend.</para>
    /// </summary>
    public static class RingRoster
    {
        public static float ToughFirst = 0.8f, ToughLast = 2.7f, HurtsFirst = 0.5f, HurtsLast = 1.5f;

        public static readonly CpuStyle[] Opponents =
        {
            // the club
            Boxer("Arta", 0f, 0.5f, 4, 0.15f, 0f, 9f, GuardShape.Low),
            Boxer("Beni", 0.05f, 0.5f, 4, 0.2f, 0f, 9f, GuardShape.Front),
            Boxer("Mira", 0.12f, 0.4f, 3, 0.3f, 0f, 9f, GuardShape.Cheeks),
            Boxer("Dritan", 0.22f, 0.6f, 3, 0.4f, 0.05f, 6f, GuardShape.Front, GuardShape.Low),
            // the square by the sea
            Boxer("Sara", 0.30f, 0.5f, 3, 0.4f, 0f, 6f, GuardShape.Cheeks, GuardShape.Low),
            Boxer("Genti", 0.40f, 0.4f, 3, 0.45f, 0.1f, 4.5f, GuardShape.Front, GuardShape.Ribs),
            Boxer("Lori", 0.50f, 0.4f, 2, 0.5f, 0.15f, 3.5f, GuardShape.Cheeks, GuardShape.Front),
            Boxer("Goni", 0.62f, 0.5f, 2, 0.6f, 0.2f, 3f, GuardShape.Front, GuardShape.Cheeks, GuardShape.Low),
            // the big night
            Boxer("Elira", 0.72f, 0.3f, 2, 0.6f, 0.2f, 2.8f, GuardShape.Low, GuardShape.Cheeks),
            Boxer("Toni", 0.84f, 0.4f, 2, 0.65f, 0.3f, 2.5f, GuardShape.Front, GuardShape.Ribs),
            Boxer("Kampioni", 1f, 0.5f, 2, 0.75f, 0.35f, 2f, GuardShape.Front, GuardShape.Cheeks, GuardShape.Low),
            King(),
        };

        /// <summary>The last boss's place in <see cref="Opponents"/>.</summary>
        public const int TheKing = 11;

        /// <summary>"Mbreti", over the champion (2026-12-17, the user: "make a very difficult npc as well for me to test against"): he
        /// looks at you. A hand drawn out for a swing finds his gloves there or his head ducked; his guard follows what you throw
        /// most; he punches where your gloves aren't, three to five in a turn, straight behind your misses and blocked punches, and
        /// hardly rests. Still no more than a person could: a quarter of a second behind what you show, every first punch drawn
        /// back, and open for a moment when one of his comes to nothing.</summary>
        static CpuStyle King()
        {
            var s = Boxer("Mbreti", 1f, 0.8f, 2, 0.95f, 0.45f, 1.2f, GuardShape.Front, GuardShape.Cheeks, GuardShape.Low, GuardShape.Ribs);
            s.Power = 0.95f;
            s.Pressure = 0.95f;
            s.WindUp = 0.36f;
            s.Follows = 0.7f;
            s.Big = 0.45f;
            s.Sway = 0.9f;
            s.Exact = 0.9f;
            s.Reads = 0.85f;
            s.Seeks = 0.85f;
            s.Learns = 0.75f;
            s.Combo = 2;
            s.Rests = 0.4f;
            s.Restless = true;
            s.KeepsGuard = true;
            s.Quick = 2.6f;
            s.Weave = 0.6f;
            s.Shaken = 0.5f;
            s.Tough = 2.8f;
            s.Hurts = 1.6f;
            return s;
        }

        static CpuStyle Boxer(string name, float skill, float wild, int coversAfter, float answers, float low, float stays,
            params GuardShape[] homes)
        {
            var s = CpuStyle.At(name, skill, wild, homes);
            s.CoversAfter = coversAfter;
            s.Answers = answers;
            s.Low = low;
            s.Stays = stays;
            s.Tough = Mathf.Lerp(ToughFirst, ToughLast, skill);
            s.Hurts = Mathf.Lerp(HurtsFirst, HurtsLast, skill);
            return s;
        }

        /// <summary>Simulated people for the balance tests and the game playing itself (PerfLab autoplay).</summary>
        public static PersonStyle Player(string kind) => kind switch
        {
            "perfect" => new PersonStyle
            {
                Name = kind, Rest = 0.8f, Power = 0.7f, Spread = 0.2f, Reads = 0.95f, Combos = 0.9f, FollowUp = 0.42f,
                Reaction = 0.18f, Slips = 0.5f, Guards = 0.45f, Punishes = 0.9f, GuardX = 0.12f, GuardY = 0f,
            },
            "good" => new PersonStyle
            {
                Name = kind, Rest = 1f, Power = 0.55f, Spread = 0.25f, Reads = 0.7f, Combos = 0.6f, FollowUp = 0.48f,
                Reaction = 0.25f, Slips = 0.4f, Guards = 0.4f, Punishes = 0.6f, GuardX = 0.17f, GuardY = -0.1f,
            },
            "careful child" => new PersonStyle
            {
                Name = kind, Rest = 1.4f, Power = 0.4f, Spread = 0.2f, Reads = 0.45f, Combos = 0.3f, FollowUp = 0.6f,
                Reaction = 0.35f, Slips = 0.25f, Guards = 0.45f, Punishes = 0.3f, GuardX = 0.17f, GuardY = -0.15f,
            },
            "child" => new PersonStyle
            {
                Name = kind, Rest = 1.2f, Power = 0.35f, Spread = 0.2f, Reads = 0.2f, Combos = 0.25f, FollowUp = 0.6f,
                Reaction = 0.45f, Slips = 0.1f, Guards = 0.15f, Punishes = 0.1f, GuardX = 0.22f, GuardY = -0.25f,
            },
            // arms flailing as fast as a person's do (the recording of 2026-12-15: a punch every 0.45 s, strengths 0.3-1, the
            // middle 0.5)
            "masher" => new PersonStyle { Name = kind, Masher = true, Power = 0.5f, Spread = 0.25f, GuardX = 0.22f, GuardY = -0.25f },
            "turtle" => new PersonStyle { Name = kind, Passive = true, Reaction = 0.3f, Guards = 1f },
            _ => new PersonStyle { Name = "still", Still = true },
        };

        public static readonly string[] Players = { "perfect", "good", "careful child", "child", "masher", "turtle", "still" };
    }

    /// <summary>How a simulated person boxes (tests, the game playing itself).</summary>
    public sealed class PersonStyle
    {
        public string Name = "";
        /// <summary>Seconds between attacks, the swings' strength and its spread.</summary>
        public float Rest = 0.6f, Power = 0.6f, Spread = 0.2f;
        /// <summary>How often it sees the hole in the other's guard and punches there (else whatever comes: the recorded
        /// person's mix); how often the other hand follows a punch that landed, and how soon (s).</summary>
        public float Reads, Combos, FollowUp = 0.3f;
        /// <summary>How long it takes to see a tell or a punch (s), and how often it then dodges (leans, or ducks) or brings the
        /// gloves.</summary>
        public float Reaction = 0.3f, Slips, Guards;
        /// <summary>How often it punches at once when a punch of the other's was dodged or blocked.</summary>
        public float Punishes;
        /// <summary>Everything it does reaches the fight this late (a camera's lag, s).</summary>
        public float Lag = 0.12f;
        /// <summary>Where its hands are while it isn't guarding (metres about the shoulders; the recorded person's hang before
        /// the belly, 0.2 to each side, also while the other hand punches).</summary>
        public float GuardX = 0.09f, GuardY = 0.17f;
        public bool Masher, Passive, Still;
    }

    /// <summary>A simulated person in front of the camera, their gloves free (<see cref="Fighter.Free"/>): sees tells and
    /// punches after its reaction time, leans, ducks or brings its gloves, punches into the hole in the other's guard when it
    /// sees it, follows up with the other hand, strikes back when a punch of the other's came to nothing; all of it late by
    /// the camera's lag.</summary>
    public sealed class RingPerson
    {
        public readonly PersonStyle Style;
        public readonly int Me;
        readonly System.Random _random;
        readonly Queue<(float at, Action act)> _delayed = new Queue<(float, Action)>();
        readonly List<(float at, Action act)> _later = new List<(float, Action)>();
        float _clock, _rest, _dodgeLeft, _leanTo, _downTo, _guardLeft, _guardAt, _outLeft, _outTo;
        int _hand = 1, _outHand, _seenTell, _seenSerial, _seenLanded, _seenWasted;

        public RingPerson(PersonStyle style, int me, int seed = 1)
        {
            Style = style;
            Me = me;
            _random = new System.Random(seed);
            _rest = Rand;
        }

        float Rand => (float)_random.NextDouble();

        /// <summary>The guard the other is in, as anyone sees it: its gloves low, wide, or together before the face.</summary>
        static GuardShape ShapeOf(Fighter o)
        {
            float y = (o.Input.LeftHeld.y + o.Input.RightHeld.y) * 0.5f, x = (o.Input.RightHeld.x - o.Input.LeftHeld.x) * 0.5f;
            return x > 0.15f ? (y < 0f ? GuardShape.Ribs : GuardShape.Cheeks) : y < 0f ? GuardShape.Low : GuardShape.Front;
        }

        public void Think(RingFight fight, float dt)
        {
            _clock += dt;
            while (_delayed.Count > 0 && _delayed.Peek().at <= _clock) _delayed.Dequeue().act();
            var f = fight.Fighters[Me];
            var o = fight.Other(f);
            f.Free = true;
            if (Style.Still)
            {
                f.Input = FighterInput.Guard(RingRules.HandsDown);
                return;
            }
            if (fight.Phase != FightPhase.Boxing || !f.Boxing)
            {
                _later.Clear();
                _dodgeLeft = _guardLeft = 0f;
                _rest = 0.4f + Rand * 0.4f;
                return;
            }
            for (int i = 0; i < _later.Count; i++)
                if (_later[i].at <= _clock)
                {
                    var act = _later[i].act;
                    _later.RemoveAt(i--);
                    act();
                }

            // a tell, or a punch that came without one: seen after the reaction
            bool told = o.Tell != 0 && _seenTell == 0;
            bool untold = o.LastSerial != _seenSerial && o.Last.Coming && _seenTell == 0;
            _seenTell = o.Tell;
            _seenSerial = o.LastSerial;
            if ((told || untold) && !Style.Masher)
            {
                bool slip = Rand < Style.Slips, guard = !slip && Rand < Style.Guards;
                float stay = told ? 0.95f : 0.45f, height = o.Input.Held(told ? o.Tell : o.Last.Side).y;
                int way = Rand < 0.5f ? -1 : 1;
                bool duck = height > 0f && Rand < 0.4f;
                _later.Add((_clock + Style.Reaction, () =>
                {
                    if (slip)
                    {
                        _leanTo = duck ? 0f : way * 0.26f;
                        _downTo = duck ? 0.34f : 0f;
                        _dodgeLeft = stay;
                    }
                    else if (guard) { _guardAt = height > 0f ? 0.15f : -0.15f; _guardLeft = stay; }
                }));
            }

            var input = FighterInput.Guard(FighterInput.Hold(_guardLeft > 0f ? 0.09f : Style.GuardX, _guardLeft > 0f ? _guardAt : Style.GuardY));
            _dodgeLeft -= dt;
            _guardLeft -= dt;
            _rest -= dt;
            if (_dodgeLeft > 0f)
            {
                input.Lean = _leanTo;
                input.Down = _downTo;
            }

            // a punch of theirs that came to nothing: now
            int wasted = o.Missed + f.Blocks;
            if (wasted != _seenWasted)
            {
                _seenWasted = wasted;
                if (!Style.Passive && !Style.Masher && Rand < Style.Punishes)
                    _later.Add((_clock + Style.Reaction * 0.6f, () => Attack(fight, f, o)));
            }

            // the other hand after a punch that landed
            if (f.Landed != _seenLanded)
            {
                _seenLanded = f.Landed;
                if (!Style.Passive && !Style.Masher && Rand < Style.Combos)
                    _later.Add((_clock + Mathf.Max(0f, Style.FollowUp - Style.Lag), () =>
                    {
                        _hand = -f.Last.Side;
                        Attack(fight, f, o);
                    }));
            }

            if (!Style.Passive && _rest <= 0f && _dodgeLeft <= 0f && _later.Count == 0)
            {
                _hand = Style.Masher ? -_hand : Rand < 0.6f ? 1 : -1;
                Attack(fight, f, o);
            }
            if (_outLeft > 0f)
            {
                _outLeft -= dt;
                if (_outHand < 0) input.LeftHeld.y = _outTo;
                else input.RightHeld.y = _outTo;
            }
            Later(() => f.Input = input);
        }

        void Attack(RingFight fight, Fighter f, Fighter o)
        {
            _rest = Style.Masher ? 0.45f : Style.Rest * (0.7f + 0.6f * Rand);
            PunchKind kind;
            float r = Rand;
            if (Rand < Style.Reads)
                kind = ShapeOf(o) switch
                {
                    GuardShape.Low => r < 0.7f ? PunchKind.Straight : PunchKind.Hook,
                    GuardShape.Cheeks => r < 0.7f ? PunchKind.Straight : PunchKind.BodyJab,
                    GuardShape.Ribs => r < 0.6f ? PunchKind.Straight : r < 0.8f ? PunchKind.Hook : PunchKind.BodyJab,
                    _ => r < 0.6f ? PunchKind.Hook : PunchKind.BodyJab,
                };
            else kind = r < 0.55f ? PunchKind.Straight : r < 0.8f ? PunchKind.Hook : r < 0.88f ? PunchKind.Uppercut : PunchKind.BodyJab;
            int side = _hand;
            float strength = Mathf.Clamp01(Style.Power + (Rand * 2f - 1f) * Style.Spread);
            Later(() => fight.Punch(Me, side, kind, strength));
            _outHand = side;
            _outLeft = 0.25f;
            _outTo = kind == PunchKind.BodyJab ? -0.2f : 0.17f;
        }

        void Later(Action act) => _delayed.Enqueue((_clock + Style.Lag, act));
    }
}
