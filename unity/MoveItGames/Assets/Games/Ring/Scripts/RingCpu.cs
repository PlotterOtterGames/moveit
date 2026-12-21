using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// A computer boxer's numbers, each 0..1. Wii has no 39 hand-made boxers: it blends five rows by skill (docs/wii-boxing.md
    /// "The computer boxer, read in full") and adds three bytes of character; <see cref="At"/> does the same.
    /// </summary>
    public sealed class CpuStyle
    {
        public string Name = "";
        public float Skill;
        /// <summary>How long it waits to be in front of you before it throws anyway or gives up (1.5 s at 0 .. 0.5 s at 1), and
        /// how much it presses on after a miss.</summary>
        public float Pressure;
        /// <summary>How far it sways while it waits (0.1 .. 0.8 of a full lean).</summary>
        public float Sway;
        /// <summary>How soon after a landed punch it goes on (its glove nearly home at 0, still on you at 1).</summary>
        public float Hurry;
        /// <summary>Its punches' strength, ±10 %: a weak punch is slow.</summary>
        public float Power;
        /// <summary>How readily it starts once it's in front of you, and when it isn't.</summary>
        public float Starts, StartsAside;
        /// <summary>How often the first punch is its stronger hand's.</summary>
        public float OwnHand;
        /// <summary>After a landed punch: another, with the other hand; after a blocked or missed one: another go.</summary>
        public float Follows, Again;
        /// <summary>How quickly it comes to your line while attacking.</summary>
        public float Chase;
        /// <summary>How often a punch is a big one, a hook (half as often for the first of a run).</summary>
        public float Big;
        /// <summary>How quickly and exactly it lines up (it counts as in front of you within 0.07 .. 0.04 m).</summary>
        public float Exact;
        /// <summary>How often being hit changes its mind: it strikes back, or moves off your line.</summary>
        public float WhenHit;
        /// <summary>Its first punch's tell: the glove drawn back for 45 frames times this.</summary>
        public float WindUp;

        // ---- character (Wii: three bytes a boxer)
        /// <summary>The guards it keeps to, each with its hole (<see cref="GuardShape"/>), and how long it stays in one before it
        /// takes another (s). It also punches from there: from before its face at the face, from low at the body. (Wii gives
        /// each boxer one guard height; the shapes are ours.)</summary>
        public GuardShape[] Homes = { GuardShape.Front };
        public float Stays = 3f;
        /// <summary>Hit this many times in a row it closes up, and then it's its turn to punch; after that its gloves stay where
        /// the last hit came in, so the next one has to come another way. (Ours: Wii's never covers up.)</summary>
        public int CoversAfter = 3;
        /// <summary>How often it strikes straight back with its other hand when a punch ends in its gloves. (Ours; in Wii the
        /// blocked glove is stuck long enough for it.)</summary>
        public float Answers = 0.4f;
        /// <summary>Against a person: what it takes to wear it down and what its punches take (<see cref="Fighter.Tough"/>).</summary>
        public float Tough = 1f, Hurts = 1f;
        /// <summary>How often a first punch from a high guard goes at the body (the hand comes down for it as it's drawn back).</summary>
        public float Low;
        /// <summary>How often it throws although it never got in front of you.</summary>
        public float Wild = 0.5f;

        // ---- one that reads you (ours, 2026-12-17, asked for as "a very difficult" one to test against; 0 for Wii's ladder)
        /// <summary>How often it takes what it sees of you for what's coming: a hand drawn out wide is a swing, and its gloves go to that
        /// side of its head (or its ribs), or it ducks under it. It sees only what you show, <see cref="SeesAfter"/> frames late.</summary>
        public float Reads;
        public int SeesAfter = 10;
        /// <summary>How often it punches where your gloves aren't, as it sees them.</summary>
        public float Seeks;
        /// <summary>How often its next guard is the one against what you've been throwing.</summary>
        public float Learns;
        /// <summary>Up to this many more punches in a turn than its skill gives it.</summary>
        public int Combo;
        /// <summary>Its pauses, a share of the others': after its turn, open after a punch that came to nothing.</summary>
        public float Rests = 1f;
        /// <summary>It may attack at any time, not only in Wii's spells of a second and two thirds.</summary>
        public bool Restless;
        /// <summary>How quickly it moves its head (Wii's = 1: so slowly that its sway is a few centimetres), and how quickly it weaves
        /// from side to side: with both it slips what is thrown at where it was.</summary>
        public float Quick = 1f, Weave = 1f;
        /// <summary>See <see cref="Fighter.KeepsGuard"/> and <see cref="Fighter.Shaken"/>.</summary>
        public bool KeepsGuard;
        public float Shaken = 1f;

        /// <summary>Never throws, or never moves at all (tests, the pictures).</summary>
        public bool Passive, Still;

        public CpuStyle Clone() => (CpuStyle)MemberwiseClone();

        static readonly float[] Skills = { 0f, 0.1f, 1f / 3f, 2f / 3f, 1f };
        // pressure, sway, hurry, power, starts, starts aside, own hand, again, follows, chase, big, exact, when hit, wind-up
        static readonly float[][] Rows =
        {
            new[] { 0.08f, 0.04f, 0.08f, 0.00f, 0.4f, 0.8f, 0.95f, 0.3f, 0.15f, 0.1f, 0.00f, 0.0f, 0.1f, 1.00f },
            new[] { 0.25f, 0.06f, 0.20f, 0.24f, 0.5f, 0.6f, 0.70f, 0.4f, 0.30f, 0.2f, 0.00f, 0.1f, 0.1f, 0.80f },
            new[] { 0.40f, 0.30f, 0.40f, 0.47f, 0.55f, 0.5f, 0.65f, 0.4f, 0.40f, 0.25f, 0.04f, 0.25f, 0.15f, 0.70f },
            new[] { 0.70f, 0.55f, 0.30f, 0.67f, 0.6f, 0.3f, 0.55f, 0.45f, 0.45f, 0.4f, 0.30f, 0.4f, 0.3f, 0.65f },
            new[] { 0.85f, 0.80f, 0.60f, 0.86f, 0.7f, 0.25f, 0.60f, 0.45f, 0.45f, 0.45f, 0.35f, 0.8f, 0.45f, 0.45f },
        };

        /// <summary>The boxer of a skill (0 = Wii's first, its punches at the least strength; 1 = its champion).</summary>
        public static CpuStyle At(string name, float skill, float wild, params GuardShape[] homes)
        {
            int i = 0;
            while (i < Skills.Length - 2 && skill > Skills[i + 1]) i++;
            float t = Mathf.InverseLerp(Skills[i], Skills[i + 1], skill);
            float V(int k) => Mathf.Lerp(Rows[i][k], Rows[i + 1][k], t);
            return new CpuStyle
            {
                Name = name, Skill = skill, Wild = wild, Homes = homes.Length > 0 ? homes : new[] { GuardShape.Front },
                Pressure = V(0), Sway = V(1), Hurry = V(2), Power = V(3), Starts = V(4), StartsAside = V(5), OwnHand = V(6),
                Again = V(7), Follows = V(8), Chase = V(9), Big = V(10), Exact = V(11), WhenHit = V(12), WindUp = V(13),
            };
        }
    }

    /// <summary>
    /// The computer's side of a bout, after Wii's (0x80342E30 .. 0x803481B8): at 60 frames a second it writes the same input
    /// record a player's camera writes and throws with <see cref="RingFight.Throw"/>. It never reacts to a punch on its way:
    /// what saves it is that it's never still, and (ours, 2026-12-15 night: a person's free hands never stop, where Wii's
    /// blocked glove is out for a second) that a bout has <b>turns</b>: yours, while it sways behind a guard that always has a
    /// hole; hit a few times in a row it closes up for a moment, and then, or when its mood takes it, it's its turn: one to
    /// three punches, each told, which small hits don't stop. Blocked or dodged, it's spent: its gloves drop and it's wide
    /// open for a moment. A punch into its gloves it often answers at once. It sways, comes to your line and sways again; its mood gives it spells of a
    /// second and two thirds in which it may start an attack, and as long in which it doesn't; it starts then, at any time
    /// when your guard is wide open in front of it, or when a punch of yours missed. Three first punches in four are told: the
    /// glove drawn back (0.75 s for the weakest boxer, a third of a second for the champion). If it lands, the other hand
    /// may follow at once, with no tell; if not, the stronger boxers mostly move about a while before the next: they punch
    /// harder and quicker, not oftener. Hit, it sometimes strikes back or moves off your line.
    /// <para>The last one (<see cref="CpuStyle.Reads"/>) also looks at you, as a person would and as late: at a hand drawn back for
    /// a swing, at what you throw most, at where your gloves aren't. It can be fooled the same ways: draw back wide and go straight,
    /// change what you throw, and make it miss.</para>
    /// </summary>
    public sealed class RingCpu
    {
        public readonly CpuStyle Style;
        public readonly int Me;
        readonly System.Random _random;

        public string Mode { get; private set; } = "";

        enum Doing { Sway, LineUp, Approach, Tell, Punching, MoveOff, Shell, Open }

        Doing _doing;
        float _timer, _length, _clock, _phase, _amplitude, _turn, _accumulator, _offLine;
        int _side = 1;
        bool _hasty, _answer;
        int _seenHits = 100000, _seenMisses, _hitsTaken, _blocks, _row, _more;
        GuardShape _after;
        float _aim;
        FighterInput _input;
        float _shapeLeft, _calm = RoundCalm;

        // what it has seen of the other, a frame each, and what it makes of it
        struct Look { public Vector3 Left, Right; }
        readonly Look[] _looks = new Look[32];
        int _looked, _tallied;
        readonly bool[] _wide = new bool[2];
        GuardShape _expects;
        float _expectLeft, _duckLeft;
        readonly float[] _thrown = new float[4];
        /// <summary>It's ducking under a swing it saw coming; it has its gloves where it expects one (tests, the screen).</summary>
        public bool Ducking => _duckLeft > 0f;
        public bool Expecting => _expectLeft > 0f;

        /// <summary>The guard it's in, and whether it just covered up.</summary>
        public GuardShape Shape { get; private set; }
        public bool Covering { get; private set; }

        public RingCpu(CpuStyle style, int me, int seed = 1)
        {
            Style = style;
            Me = me;
            _random = new System.Random(seed);
            _clock = Rand;
            Shape = Style.Homes[0];
            _shapeLeft = Style.Stays * RingRules.FrameRate * About;
            Start(Doing.Sway);
        }

        float Rand => (float)_random.NextDouble();
        /// <summary>±10 %.</summary>
        float About => 0.9f + 0.2f * Rand;

        /// <summary>One of its spells in which it may attack.</summary>
        public bool InTheMood => Style.Restless || Mathf.Sin(2f * Mathf.PI * _clock) > 0f;

        /// <summary>The computer for <paramref name="dt"/> seconds: writes its input, throws when it will.</summary>
        public void Think(RingFight fight, float dt)
        {
            _accumulator += dt * fight.TimeScale;
            while (_accumulator >= RingRules.Frame * 0.999f)
            {
                _accumulator -= RingRules.Frame;
                ThinkFrame(fight);
            }
        }

        void ThinkFrame(RingFight fight)
        {
            var f = fight.Fighters[Me];
            var o = fight.Other(f);
            f.Tough = o.Free ? Style.Tough : 1f;
            f.Hurts = o.Free ? Style.Hurts : 1f;
            f.KeepsGuard = Style.KeepsGuard;
            f.Shaken = Style.Shaken;
            f.Tell = 0;
            f.Shell = f.Committed = false;
            if (Style.Still || fight.Phase != FightPhase.Boxing || !f.Boxing)
            {
                Mode = fight.Phase == FightPhase.Boxing ? "still" : "waiting";
                _hitsTaken = f.HitsTaken;
                _blocks = f.Blocks;
                _row = 0;
                _calm = RoundCalm;
                _expectLeft = _duckLeft = 0f;
                if (Covering) Home();
                _input = Guarded();
                Start(Doing.Sway);
                f.Input = _input;
                return;
            }

            _clock = Mathf.Repeat(_clock + 0.005f, 1f);  // (Wii's mood: 200 frames round)
            _timer += 1f;
            float line = -o.Lean;                        // your head, in its frame
            bool inFront = Mathf.Abs(f.Lean - line) <= Tolerance(line);

            // hit a moment ago: sometimes it strikes back, or moves off your line
            bool hit = f.FramesSinceHit < _seenHits;
            if (f.FramesSinceHit > 80) _row = 0;
            _seenHits = f.FramesSinceHit;
            bool waits = _doing == Doing.Sway || _doing == Doing.LineUp || _doing == Doing.MoveOff || _doing == Doing.Approach;
            if (hit && waits && Rand < Style.WhenHit) Start(inFront ? Doing.MoveOff : Doing.Approach);
            // hit hard as it drew back, or through its closed gloves: that turn is over
            if (hit && f.StunLeft > 0f && (_doing == Doing.Tell || _doing == Doing.Shell)) Start(Doing.Sway);
            Guard(f);
            Watch(o, waits);

            // a punch into its gloves: the other hand comes straight back, hardly drawn
            if (f.Blocks != _blocks)
            {
                _blocks = f.Blocks;
                if (!Style.Passive && waits && Rand < Style.Answers)
                {
                    _more = 0;
                    Start(Doing.Tell);
                    _answer = true;
                    _side = f.Left.KnockLeft > 0f ? 1 : -1;
                    _length = AnswerFrames + 20f * Style.WindUp;
                }
            }

            // a punch of yours that went by: its chance
            var yours = o.Last;
            bool missed = yours.State == PunchState.OnTarget && o.Missed != _seenMisses;
            if (missed) _seenMisses = o.Missed;

            bool waiting = _doing == Doing.Sway || _doing == Doing.LineUp;
            if (waiting && !Style.Passive)
            {
                float align = 1f - Mathf.Abs(f.Lean - line) / Tolerance(line);
                _calm--;
                bool go = _calm <= 0f && InTheMood && Rand < (align > 0f ? Style.Starts * align : Style.StartsAside);
                go |= _calm <= 0f && inFront && Rand * Style.Pressure >= Covered(o) && Rand < Style.Starts;
                if (go || missed) Start(Doing.Approach);
                if (missed && Rand < Style.Reads)
                {
                    // right behind your miss
                    Start(Doing.Tell);
                    _answer = true;
                    _length = AnswerFrames + 12f * Style.WindUp;
                    _more = 1;
                }
            }

            _input = Guarded();
            switch (_doing)
            {
                case Doing.Sway:
                    Mode = InTheMood ? "sway, may attack" : "sway";
                    _phase += _turn;
                    Go(f, _offLine + Mathf.Sin(0.5f * Mathf.PI * Mathf.Cos(Mathf.PI * _phase)) * _amplitude * RingRules.MaxLean, 1f);
                    if (_timer >= _length) Start(Doing.LineUp);
                    break;
                case Doing.LineUp:
                    Mode = "line up";
                    Go(f, line, Style.Exact);
                    if (_timer >= _length) Start(Doing.Sway);
                    break;
                case Doing.MoveOff:
                    Mode = "move off";
                    Go(f, line + _offLine, 1f);
                    if (_timer >= _length) Start(Doing.Sway);
                    break;
                case Doing.Shell:
                    Mode = "closed up";
                    Go(f, 0f, 0.3f);
                    f.Shell = true;
                    _input.Down = 0.1f;
                    if (_timer >= _length)
                    {
                        Shape = _after;
                        Covering = true;
                        _shapeLeft = CoverFrames * About;
                        Start(Style.Passive ? Doing.Sway : Doing.Approach);
                    }
                    break;
                case Doing.Open:
                    Mode = "open";
                    Go(f, 0f, 0.2f);
                    _input.Down = 0.05f;
                    if (_timer >= _length) Start(Doing.Sway);
                    break;
                case Doing.Approach:
                    Mode = "approach";
                    Go(f, line + Weaving(1f), Style.Chase + Style.Pressure);
                    if (inFront || _timer >= _length && Rand < Style.Wild) Start(Doing.Tell);
                    else if (_timer >= _length) Start(Doing.Sway);
                    break;
                case Doing.Tell:
                    Mode = "tell";
                    Go(f, line + Weaving(1f - Mathf.Clamp01(_timer / Mathf.Max(1f, _length))), Style.Chase + Style.Pressure);
                    f.Tell = _side;
                    f.Committed = true;
                    f.TellAt = Mathf.Clamp01(_timer / Mathf.Max(1f, _length));
                    DrawBack(f.TellAt);
                    if (_timer >= _length)
                    {
                        _input = Guarded();
                        f.Tell = 0;
                        Punch(fight, f);
                    }
                    break;
                case Doing.Punching:
                    Mode = "punch";
                    f.Committed = f.Glove(_side).State == PunchState.Out;
                    Go(f, line, Style.Chase + Style.Pressure);
                    AfterThePunch(fight, f);
                    break;
            }
            if (_duckLeft > 0f && _doing != Doing.Tell && _doing != Doing.Punching) _input.Down = DuckDown;
            f.Input = _input;
        }

        const float WideFrom = 0.36f, ExpectFrames = 34f, DuckFrames = 24f, DuckDown = 0.34f;

        Look Seen => _looks[(_looked - 1 - Mathf.Min(Style.SeesAfter, Mathf.Min(_looked - 1, _looks.Length - 1)) + 2 * _looks.Length) % _looks.Length];

        /// <summary>Looks at the other: what it draws back for, and what it throws.</summary>
        void Watch(Fighter o, bool waits)
        {
            if (Style.Reads <= 0f && Style.Seeks <= 0f && Style.Learns <= 0f) return;
            if (_looked >= 2 * _looks.Length) _looked -= _looks.Length;
            _looks[_looked++ % _looks.Length] = new Look { Left = o.Input.LeftHeld, Right = o.Input.RightHeld };
            _expectLeft--;
            _duckLeft--;
            var seen = Seen;
            for (int i = 0; i < 2; i++)
            {
                var hand = i == 0 ? seen.Left : seen.Right;
                bool wide = (i == 0 ? -hand.x : hand.x) > WideFrom;
                if (wide && !_wide[i] && waits && Rand < Style.Reads)
                {
                    bool low = hand.y < -0.16f;
                    if (!low && Rand < 0.4f) _duckLeft = DuckFrames;
                    else
                    {
                        _expects = low ? GuardShape.Ribs : GuardShape.Cheeks;
                        _expectLeft = ExpectFrames;
                    }
                }
                _wide[i] = wide;
            }
            // what each of your punches was, once it's over
            var last = o.Last;
            if (last.State == PunchState.Out || o.LastSerial == _tallied) return;
            _tallied = o.LastSerial;
            for (int i = 0; i < _thrown.Length; i++) _thrown[i] *= 0.82f;
            _thrown[(int)RingRules.ShapeAgainst(last.Kind, last.AtBody || last.Kind == PunchKind.BodyJab)] += 1f;
        }

        /// <summary>The guard against what you've thrown most lately.</summary>
        GuardShape Against()
        {
            float all = 0f;
            foreach (float t in _thrown) all += t;
            float pick = Rand * all;
            // (mostly the one thrown most, now and then another you use: not always the same answer)
            int most = 0;
            for (int i = 1; i < _thrown.Length; i++) if (_thrown[i] > _thrown[most]) most = i;
            if (Rand < 0.6f) return (GuardShape)most;
            for (int i = 0; i < _thrown.Length; i++) if ((pick -= _thrown[i]) <= 0f) return (GuardShape)i;
            return (GuardShape)most;
        }

        /// <summary>Its guard: closes up after a few hits in a row, else goes from one of its own to another now and
        /// then.</summary>
        void Guard(Fighter f)
        {
            if (f.HitsTaken != _hitsTaken)
            {
                _hitsTaken = f.HitsTaken;
                _after = RingRules.ShapeAgainst(f.LastHit, f.LastHitBody);
                // the same again won't do: its gloves go where it was just hit
                if (Rand < Style.Learns)
                {
                    _expects = _after;
                    _expectLeft = ExpectFrames;
                }
                bool itsTurn = _doing == Doing.Tell || _doing == Doing.Punching || _doing == Doing.Shell;
                if (itsTurn) _row = 0;
                else if (++_row >= Style.CoversAfter)
                {
                    _row = 0;
                    Start(Doing.Shell);
                }
            }
            if (_doing != Doing.Sway && _doing != Doing.LineUp && _doing != Doing.MoveOff) return;
            if (--_shapeLeft <= 0f) Home();
        }

        void Home()
        {
            Covering = false;
            var was = Shape;
            Shape = Style.Homes[_random.Next(Style.Homes.Length)];
            if (Shape == was && Style.Homes.Length > 1) Shape = Style.Homes[(System.Array.IndexOf(Style.Homes, was) + 1) % Style.Homes.Length];
            if (Rand < Style.Learns && _thrown[0] + _thrown[1] + _thrown[2] + _thrown[3] > 1.5f) Shape = Against();
            _shapeLeft = Style.Stays * RingRules.FrameRate * About;
        }

        /// <summary>How long it stays covered up, and the least an answer is drawn back (frames).</summary>
        const float CoverFrames = 130f, AnswerFrames = 12f;
        /// <summary>After its turn it's yours: it won't start another of its own accord for this long (the weakest's; the champion
        /// half as long), nor as a round starts.</summary>
        const float CalmFrames = 100f, RoundCalm = 80f;
        /// <summary>How long it's closed up before its turn, and open after one that came to nothing (the weakest's).</summary>
        const float ShellFrames = 36f, OpenFrames = 66f;
        /// <summary>A tell is this much longer than Wii's: what a camera shows of you comes that much later (frames).</summary>
        public const float CameraFrames = 9f;

        void AfterThePunch(RingFight fight, Fighter f)
        {
            var g = f.Glove(_side);
            // it makes up its mind when its glove is this far through (Wii: 1 = on the target, 3 = home); often it looks too
            // early, before the punch has got anywhere, and takes it for one that didn't land (Wii's does)
            float when = 1f + 2f * Mathf.Lerp(0.99f, 0.01f, Style.Hurry);
            if (!_hasty && g.State != PunchState.Ready && g.Phase < when) return;
            if (fight.Other(f).Free && g.State == PunchState.Out) return;  // (a person is judged by what came of it)
            bool landed = !_hasty && f.Combo > 0 && f.ComboHand == _side;
            if (landed && Rand < Style.Follows)
            {
                _side = -_side;
                _more = Mathf.Max(0, _more - 1);
                Punch(fight, f, follow: true);
            }
            else if (_more > 0)
            {
                // its turn goes on: the other hand, drawn back a little
                _more--;
                int side = -_side;
                Start(Doing.Tell);
                _side = side;
                _answer = true;
                _length = AnswerFrames + 22f * Style.WindUp;
            }
            else if (g.Wasted && fight.Other(f).Free) Start(Doing.Open);
            else if (!landed && Rand < Style.Pressure)
            {
                Start(Doing.MoveOff);               // moves about a while without attacking: off your line,
                if (Rand < 0.5f) _offLine = 0f;     // or staying on it
            }
            else if (!landed && InTheMood && Rand < Style.Again) Start(Doing.Approach);
            else Start(Doing.Sway);
        }

        void Punch(RingFight fight, Fighter f, bool follow = false)
        {
            if (follow) _aim = Aim();
            _input = Guarded();
            f.Input = _input;  // the punch goes from where this glove is held now
            bool big = Rand < Style.Big * (follow ? 1f : 0.5f);
            if (fight.Throw(Me, _side, big ? Jolt.Big : Jolt.Normal, Style.Power * About))
            {
                _hasty = Rand < 0.4f;
                Start(Doing.Punching);
            }
            else Start(Doing.Sway);  // hit meanwhile, or its glove was knocked aside
        }

        void Start(Doing what)
        {
            bool itsTurnWas = _doing == Doing.Tell || _doing == Doing.Punching || _doing == Doing.Open;
            if (itsTurnWas && what != Doing.Tell && what != Doing.Punching && what != Doing.Open)
                _calm = Mathf.Lerp(CalmFrames, CalmFrames * 0.5f, Style.Skill) * About * Style.Rests;
            _doing = what;
            _timer = 0f;
            float spell = Mathf.Lerp(120f, 60f, Style.Hurry) * About;
            switch (what)
            {
                case Doing.Sway:
                    _length = spell;
                    _amplitude = Mathf.Lerp(0.1f, 0.8f, Style.Sway) * (0.6f + 0.4f * Rand);
                    _turn = Mathf.Lerp(0.02f, 0.08f, Style.Exact) * Style.Weave * About * (Rand < 0.5f ? -1f : 1f);
                    _offLine = 0f;
                    break;
                case Doing.LineUp:
                    _length = spell;
                    break;
                case Doing.MoveOff:
                    _length = spell;
                    _offLine = (Rand < 0.5f ? -1f : 1f) * Mathf.Lerp(0.3f, 0.5f, Style.Exact) * RingRules.MaxLean;
                    break;
                case Doing.Approach:
                    _length = Mathf.Lerp(90f, 30f, Style.Pressure) * About;
                    _more = (Rand < Style.Follows ? 1 : 0) + (Rand < Style.Skill * 0.6f ? 1 : 0) + (Style.Combo > 0 ? _random.Next(Style.Combo + 1) : 0);
                    break;
                case Doing.Shell:
                    _length = ShellFrames * About;
                    break;
                case Doing.Open:
                    _length = Mathf.Lerp(OpenFrames, OpenFrames * 0.65f, Style.Skill) * About * Mathf.Lerp(0.5f, 1f, Style.Rests);
                    break;
                case Doing.Tell:
                    _side = Rand < Style.OwnHand ? 1 : -1;
                    _aim = Aim();
                    _answer = false;
                    // (Wii: one of its four tells is none; here the weakest always tell)
                    _length = Rand < 0.25f * Style.Skill ? 0f : 45f * Style.WindUp + CameraFrames;
                    break;
            }
        }

        /// <summary>The height it punches from this time, which is where it aims: the face from a high guard, the body from a low
        /// one, or now and then from a high one too.</summary>
        float Aim()
        {
            bool low = Shape == GuardShape.Low || Shape == GuardShape.Ribs || Rand < Style.Low;
            if (Style.Seeks > 0f && _looked > 0 && Rand < Style.Seeks)
            {
                // the face or the body, whichever your gloves leave open
                var seen = Seen;
                float face = Over(seen.Left, 0.15f) + Over(seen.Right, 0.15f), body = Over(seen.Left, -0.17f) + Over(seen.Right, -0.17f);
                low = face > body || face == body && Rand < 0.4f;
            }
            return low ? -0.17f + (Rand * 2f - 1f) * 0.02f : 0.14f + (Rand * 2f - 1f) * 0.05f;
        }

        /// <summary>A quick one weaves in from side to side as it comes, and is on your line only as it punches.</summary>
        float Weaving(float much)
        {
            if (Style.Quick <= 1f) return 0f;
            _phase += Mathf.Abs(_turn);
            return Mathf.Cos(Mathf.PI * _phase) * 0.6f * RingRules.MaxLean * Mathf.Sqrt(much);
        }

        /// <summary>A glove before this height, near the middle.</summary>
        static float Over(Vector3 glove, float y) => Mathf.Abs(glove.x) < 0.22f && Mathf.Abs(glove.y - y) < 0.14f ? 1f : 0f;

        float Tolerance(float line) =>
            Mathf.Lerp(0.1f, 0.2f, Mathf.Abs(line) / RingRules.MaxLean) * (2f - Style.Exact) * RingRules.MaxLean;

        /// <summary>How covered you are, as it sees it: the gloves together and level (1), wide apart or one down (0).</summary>
        static float Covered(Fighter o) =>
            o.Together * (1f - Mathf.InverseLerp(0.05f, 0.5f, Mathf.Abs(o.Left.Position.y - o.Right.Position.y)));

        /// <summary>Moves its head toward <paramref name="x"/>: a share of the way a frame, the keener (0..1) the more (measured:
        /// ~4 % of what's left a frame at most: it comes to your line in a third of a second, not at once).</summary>
        void Go(Fighter f, float x, float keen)
        {
            float v = Mathf.Clamp01(Mathf.Lerp(0.25f, 1.2f, keen));
            _input.Lean = Mathf.Clamp(f.Lean + (x - f.Lean) * Mathf.Min(0.3f, v * 0.04f * Style.Quick), -RingRules.MaxLean, RingRules.MaxLean);
        }

        FighterInput Guarded()
        {
            var i = FighterInput.Guard(_doing == Doing.Shell ? RingRules.ShellHold : _doing == Doing.Open ? RingRules.OpenHold :
                RingRules.HandOf(_expectLeft > 0f ? _expects : Shape));
            if (_doing == Doing.Tell || _doing == Doing.Punching)
            {
                // the punching hand goes to the height it punches from
                if (_side < 0) i.LeftHeld.y = _aim;
                else i.RightHeld.y = _aim;
            }
            return i;
        }

        /// <summary>The tell: the glove drawn back and out to its side, and kept there until it comes.</summary>
        void DrawBack(float t)
        {
            float pull = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / (_answer ? 0.8f : 0.45f)));
            var d = new Vector3(_side * 0.17f, 0.04f, -0.34f) * pull;
            if (_side < 0) _input.LeftHeld += d;
            else _input.RightHeld += d;
        }
    }
}
