using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// Boks! (2026-12-14): a bout after Wii Sports Boxing, bare bones: the rules are <see cref="RingFight"/>, the person's
    /// side is read from the camera by <see cref="RingReader"/> (or the keyboard) as Wii reads its controllers (rebuilt on
    /// 2026-12-15 on what Dolphin showed: docs/wii-boxing.md), the computer is a <see cref="RingCpu"/>
    /// from <see cref="RingRoster"/>. How a punch feels (2026-12-16, after Wii's: docs/wii-boxing.md "The punch's feel"):
    /// <see cref="RingFeel"/>'s numbers, <see cref="RingFx"/>'s bursts and trails, <see cref="RingSounds"/>. How it looks
    /// (2026-12-17, after Wii's: "How it looks" there): <see cref="RingBoxer"/>s in a <see cref="RingArena"/>, placed by
    /// <see cref="RingStage"/>, the camera low and far behind the person's see-through boxer, rising over somebody who's down;
    /// the two of them before the bout, the winner after it; <see cref="RingHud"/> for the few things the screen says. H (or
    /// PerfLab hud=full) adds what the camera reads and what each punch did. No menus or music yet.
    /// </summary>
    public sealed class RingGame : MonoBehaviour
    {
        [SerializeField] RingArt art;

        /// <summary>The person's side plays itself (PerfLab autoplay=1, the P key, tests).</summary>
        public static bool Autoplay;
        /// <summary>Tests: the opponent the scene starts against (-1 = the first).</summary>
        public static int StartOpponent = -1;
        /// <summary>The two stand face to face before each bout (tests go straight in).</summary>
        public static bool Intro = true;

        public RingFight Fight { get; private set; }
        public int Opponent { get; private set; }
        public RingReader Reader => _reader;
        /// <summary>The computer's side (its style is its own copy: tests may change it).</summary>
        public RingCpu Cpu => _cpu;
        /// <summary>Punches the camera has read since the scene started (tests).</summary>
        public int CameraPunches { get; private set; }
        public string InputSource { get; private set; } = "";

        readonly RingReader _reader = new RingReader();
        RingCpu _cpu;
        RingPerson _self;
        readonly List<string> _log = new List<string>();
        Camera _camera;
        Vector3 _kick, _kickTo;
        float _roll, _rollTo, _shake;
        RingFx _fx;
        RingSounds _sounds;
        RingArena _arena;
        RingHud _hud;
        MotionDebugOverlay _mirror;
        bool _mirrorWasVisible;
        readonly Vector3[] _shadows = new Vector3[6];
        readonly Vector4[] _dizzy = new Vector4[2];
        readonly Vector2[] _beside = new Vector2[2];
        bool _details, _lab;
        /// <summary>The picture now: the bout, or one of the two round it; seconds into it.</summary>
        enum Shot { Bout, Versus, After }
        Shot _shot = Shot.Bout;
        float _shotFor, _flash, _stripsIn, _cardIn;
        const float VersusSeconds = 2.7f;
        /// <summary>When the camera last showed the person, and since when without a break (unscaled s); whether there's a
        /// camera at work at all.</summary>
        float _seenAt = -10f, _seenSince = -1f;
        bool _byCamera;
        int _seed = 1;

        readonly RingBoxer[] _boxers = new RingBoxer[2];

        /// <summary>Real seconds since the last frame (the picture-by-picture tests': a sixtieth, however long it took).</summary>
        static float RealDelta => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        static string T(string sq, string en) => CommonStrings.Albanian ? sq : en;

        void Start()
        {
            useGUILayout = false;
            // (only for this visit: it mustn't still box by itself when someone comes back to play)
            _lab = PerfSwitches.Get("autoplay") == "1";
            Autoplay |= _lab;
            _details = PerfSwitches.Get("hud") == "full";
            int.TryParse(PerfSwitches.Get("opponent"), out int fromLab);
            _camera = Camera.main;
            if (_camera != null) _camera.fieldOfView = FieldOfView;
            _arena = new RingArena(art);
            _boxers[0] = new RingBoxer(0, "You", art, RingLook.You);
            _boxers[1] = new RingBoxer(1, "Opponent", art, RingLook.Opponent(0));
            _fx = new RingFx(transform, art.effects, art.screenEffects);
            _hud = new RingHud(art.sheet);
            _sounds = new RingSounds(gameObject);
            // your boxer in the ring is the mirror: the skeleton only beside the details
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null) _mirrorWasVisible = _mirror.Visible;
            GameAudio.StopMusic();  // Wii's bouts have none: the crowd and the punches
            if (PerfSwitches.Get("opponent") == "") fromLab = PlayerPrefs.GetInt(OpponentKey, 0);
            NewFight(StartOpponent >= 0 ? StartOpponent : Mathf.Clamp(fromLab, 0, RingRoster.Opponents.Length - 1));
        }

        const string OpponentKey = "ring.opponent";

        /// <summary>Another opponent, from now on (the remote's ← →, or the next one after a win).</summary>
        void Choose(int opponent)
        {
            int n = RingRoster.Opponents.Length;
            _next = false;
            NewFight((opponent + n) % n);
            if (StartOpponent < 0 && PerfSwitches.Get("opponent") == "") PlayerPrefs.SetInt(OpponentKey, Opponent);
        }

        public void NewFight(int opponent)
        {
            Opponent = Mathf.Clamp(opponent, 0, RingRoster.Opponents.Length - 1);
            Fight = new RingFight();
            Fight.Fighters[0].IsPlayer = true;
            Fight.Fighters[0].Free = true;
            Fight.OnEvent += OnFightEvent;
            _cpu = new RingCpu(RingRoster.Opponents[Opponent].Clone(), 1, _seed++);
            _self = new RingPerson(RingRoster.Player("good"), 0, _seed++);
            _reader.Reset();
            RingLog.Start($"against {RingRoster.Opponents[Opponent].Name}, the gloves {HandAhead.Milliseconds} ms ahead");
            RingPoses.Start(RingRoster.Opponents[Opponent].Name);
            _ways[0].Left = _ways[1].Left = 0f;
            _log.Clear();
            _boxers[1].Look(RingLook.Opponent(Opponent));
            foreach (var b in _boxers) b.Reset();
            _fx.Clear();
            _hud.Clear();
            _stripsIn = 0f;
            if (Intro && !_lab) Take(Shot.Versus);
            else Ring();
        }

        /// <summary>The bell: from here on they box.</summary>
        void Ring()
        {
            Take(Shot.Bout);
            _sounds.On(new FightEvent { Kind = FightEventKind.RoundStart, Count = 1, Fighter = -1 }, 1f);
            _hud.Burn(Fights, 1.1f);
        }

        static RingPicture Fights => CommonStrings.Albanian ? RingSheet.FireFightSq : RingSheet.FireFightEn;
        static RingPicture Falls => CommonStrings.Albanian ? RingSheet.FireDownSq : RingSheet.FireDownEn;

        /// <summary>Another picture: a cut, through white.</summary>
        void Take(Shot shot)
        {
            if (shot != _shot && (shot != Shot.Versus || _shot == Shot.After)) _flash = 1f;
            _shot = shot;
            _shotFor = 0f;
            _eye = Vector3.zero;
            _kick = _kickTo = Vector3.zero;
            _roll = _rollTo = _shake = 0f;
            foreach (var b in _boxers) b?.Reset();
            _boxers[0]?.SeeThrough(shot == Shot.Bout);
            _arena?.Corner(shot == Shot.Versus);
            _arena?.Lamps(shot != Shot.Bout);
            _fx?.Clear();
            if (shot == Shot.After && Fight.Winner >= 0) _fx.Confetti(WinnerAt, 130);
        }

        void OnDestroy()
        {
            RingLog.Step(now: true);
            RingPoses.Stop();
            if (_lab) Autoplay = false;
            BoxGraphics.FpsSetElsewhere = false;
            foreach (var b in _boxers) b?.Destroy();
            _fx?.Destroy();
            _arena?.Destroy();
            _hud?.Dispose();
            if (_mirror != null) _mirror.Visible = _mirrorWasVisible;
        }

        /// <summary>The effects, the sounds and the boxers as drawn (tests).</summary>
        public RingFx Effects => _fx;
        public RingSounds Sounds => _sounds;
        public RingBoxer Boxer(int i) => _boxers[i];

        /// <summary>On the box it keeps its 60 frames a second while someone boxes: the gloves are 30 ms closer to the hands than
        /// at 30, and a late frame now and then costs less than that (<see cref="BoxGraphics"/> would go down to 30 for 20 s
        /// after a rough two seconds). With nobody there it rests at 30.</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            bool resting = Waiting && Time.unscaledTime - _seenAt > 10f;
            int fps = resting ? 30 : 60;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        void Update()
        {
            KeepPace();
            GameNavigation.HandleCommonKeys();
            if (RemoteInput.BackNotBackspace && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Menu")
            {
                GameNavigation.BackToMenu();
                return;
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < RingRoster.Opponents.Length; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) NewFight(i);
                if (kb.pKey.wasPressedThisFrame) Autoplay = !Autoplay;
                if (kb.hKey.wasPressedThisFrame) _details = !_details;
            }
            _overFor = Fight.Phase == FightPhase.Over ? _overFor + Time.unscaledDeltaTime : 0f;
            if (Fight.Phase == FightPhase.Over && (RemoteInput.Confirm || _next))
                Choose(Fight.Winner == 0 ? Opponent + 1 : Opponent);
            // whom to box, with the remote (without a camera the arrows lean)
            if (Application.isMobilePlatform || _byCamera || Fight.Phase == FightPhase.Over)
            {
                if (RemoteInput.Left) Choose(Opponent - 1);
                else if (RemoteInput.Right) Choose(Opponent + 1);
                else if (RemoteInput.Up)
                {
                    HandAhead.Next();
                    RingLog.Add($"{Fight.Time,8:0.00} the gloves look {HandAhead.Milliseconds} ms ahead");
                }
            }

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (_shot != Shot.Versus || !Waiting) _shotFor += RealDelta;  // (it begins when somebody's there)
            if (_shot == Shot.Versus && !Waiting && (_shotFor > VersusSeconds || _shotFor > 0.5f && (RemoteInput.Confirm || Autoplay))) Ring();
            // the last count has burnt out: the winner's picture
            if (_shot == Shot.Bout && _overFor > (Fight.End == FightEnd.KnockOut ? KnockoutFor : 1.2f)) Take(Shot.After);
            ReadPerson(dt);
            if (!Waiting && _shot != Shot.Versus)
            {
                _cpu.Think(Fight, dt);
                Fight.Step(dt);
            }
            RingLog.Step();
            Draw();
        }

        static readonly int[] Sides = { -1, 1 };

        /// <summary>The bout stands still: the camera is on and the person isn't (or only just) in front of it.</summary>
        public bool Waiting { get; private set; }
        const float LostAfter = 0.8f, StepsInFor = 0.7f;

        /// <summary>Tests: the person's side holds this, whatever the camera or keys say.</summary>
        public FighterInput? HeldForTests;

        /// <summary>The person's side: the game itself, the camera, or the keyboard and remote.</summary>
        void ReadPerson(float dt)
        {
            var me = Fight.Fighters[0];
            Waiting = false;
            if (HeldForTests.HasValue)
            {
                InputSource = "test";
                me.Input = HeldForTests.Value;
                return;
            }
            if (Autoplay)
            {
                InputSource = "autoplay";
                _self.Think(Fight, dt);
                return;
            }
            var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
            float clock = Time.unscaledTime;
            bool seen = body != null && body.IsTracking;
            _byCamera |= seen || MotionSystem.Instance != null && MotionSystem.Instance.IsConnected;
            if (seen)
            {
                if (_seenSince < 0f || clock - _seenAt > LostAfter) _seenSince = clock;
                _seenAt = clock;
                Waiting = clock - _seenSince < StepsInFor;
                InputSource = "camera";
                double now = Time.unscaledTimeAsDouble;
                if (_reader.Read(body, now))
                {
                    if (!Waiting && Fight.Phase != FightPhase.Over) RingPoses.Add(body, Fight.Time);
                    foreach (var p in _reader.Punches) Thrown(me, p);
                    foreach (var m in _reader.NearMisses)
                        RingLog.Add($"{Fight.Time - 0.2f,8:0.00}   ({(m.Side < 0 ? "L" : "R")} rushed, no punch: {m.Why}; from {m.From} at {m.At} sure {m.Sure:0.0})");
                    foreach (int side in Sides)
                    {
                        var g = me.Glove(side);
                        // (a punch held back while being hit goes on being the hand too)
                        if (g.Coming || g.Held) Fight.Press(0, side, _reader.Force(side), _reader.Now(side, g.Held ? g.HeldShape.Kind : g.Kind, g.Held ? g.HeldShape.Body : g.AtBody));
                        Follow(side, g);
                    }
                }
                // every frame, between the camera's samples too: the gloves are the hands
                me.Input = _reader.InputAt(now, Time.unscaledDeltaTime);
                return;
            }
            if (_byCamera)
            {
                // lost for a moment: the gloves stay where they were; for longer (or nobody has come yet), the bout waits
                InputSource = "camera";
                Waiting = clock - _seenAt > LostAfter;
                if (Waiting && PunchKey()) _byCamera = false;
                return;
            }
            InputSource = "keys";
            Keys(me);
        }

        /// <summary>The camera read a punch: its glove goes, and the punch list says when, what came of it, and (a little later) where the
        /// hand went on to.</summary>
        void Thrown(Fighter me, in SeenPunch p)
        {
            CameraPunches++;
            var h = _reader.Of(p.Side);
            string how = "";
            if (Waiting || _shot == Shot.Versus) how = " (not thrown: the bout hasn't begun)";
            else
            {
                _asking = true;
                if (!Fight.Punch(0, p.Side, new PunchShape { Kind = p.Kind, Body = p.Body, Round = p.Round }, p.Strength)) how = " (not thrown: this hand's last one is still on its way)";
                _asking = false;
                var g = me.Glove(p.Side);
                if (g.Held) how = " (held: being hit)";
                else if (g.Air) how = $" (in the air: {(Fight.Phase != FightPhase.Count ? Fight.Phase.ToString() : me.Boxing ? "the other is down" : "you are down")})";
            }
            string line = $"{(p.Side < 0 ? "L" : "R")} {p.Kind}{(p.Body ? " body" : "")} {p.Strength:0.00} from {h.From} at {h.Place}" +
                          $" v {h.Velocity} round {p.Round:0.0} sure {h.Sure:0.0}{(h.Doubtful ? " doubtful" : "")}{how}";
            Debug.Log("[Ring] " + line);
            RingLog.Add($"{Fight.Time,8:0.00} {line}");
            var way = _ways[p.Side < 0 ? 0 : 1];
            way.Left = FollowedFor;
            way.At = Time.unscaledTime;
            way.Places.Clear();
        }

        /// <summary>Where a hand that punched went next (for the punch list).</summary>
        sealed class HandsWay
        {
            public float Left, At;
            public readonly System.Text.StringBuilder Places = new System.Text.StringBuilder();
        }

        readonly HandsWay[] _ways = { new HandsWay(), new HandsWay() };
        const float FollowedFor = 0.3f;
        bool _asking;

        void Follow(int side, Glove g)
        {
            var way = _ways[side < 0 ? 0 : 1];
            if (way.Left <= 0f) return;
            var h = _reader.Of(side);
            way.Places.Append($" ({h.Place.x:0.00},{h.Place.y:0.00},{h.Place.z:0.00}{(h.Sure < _reader.SureFrom ? "?" : "")})");
            way.Left = FollowedFor - (Time.unscaledTime - way.At);
            if (way.Left > 0f) return;
            RingLog.Add($"{Fight.Time,8:0.00}   {(side < 0 ? "L" : "R")} went{way.Places}: {g.Kind}{(g.AtBody ? " body" : "")} {g.Strength:0.00}");
            PunchesOn(g.Strength);  // (as hard as it got: first seen, every punch is light still)
        }

        float _overFor, _askedAt = -10f;
        bool _next;
        const float KnockoutFor = 2.2f, AsksAfter = KnockoutFor + 1.4f, AsksWithin = 2f, AsksStrength = 0.3f;

        /// <summary>The bout is over and the person goes on punching (with the remote out of reach, or not having seen that it's over:
        /// the user's first bout had thirteen such): two real ones start the next.</summary>
        void PunchesOn(float strength)
        {
            if (Fight.Phase != FightPhase.Over || _overFor < AsksAfter || strength < AsksStrength) return;
            _next |= Time.unscaledTime - _askedAt < AsksWithin;
            _askedAt = Time.unscaledTime;
        }

        /// <summary>Someone plays with the keys although a camera is on.</summary>
        static bool PunchKey()
        {
            var kb = Keyboard.current;
            return kb != null && (kb.fKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame);
        }

        /// <summary>Without a camera, Wii's controls on keys: the gloves high before the face unless held otherwise (C held: at
        /// the chest; G held: across the belly, the body guard; B held: both low at the waist, the controller flat);
        /// ← → lean, ↓ duck (the dodges); F the left hand's normal jolt, R its big one; J the right's normal, U its big
        /// one (a jab or a straight at the height the hand is held, a hook; low: a body jab, an uppercut); Shift = a light
        /// punch; the remote's OK = a right straight.</summary>
        void Keys(Fighter me)
        {
            var kb = Keyboard.current;
            var guard = RingRules.HighGuard;
            float lean = 0f, down = 0f;
            if (kb != null)
            {
                if (kb.cKey.isPressed) guard = RingRules.ChestGuard;
                if (kb.gKey.isPressed) guard = RingRules.BodyGuard;
                if (kb.bKey.isPressed) guard = RingRules.LowHold;
                if (kb.leftArrowKey.isPressed) lean -= RingRules.MaxLean * 0.8f;
                if (kb.rightArrowKey.isPressed) lean += RingRules.MaxLean * 0.8f;
                if (kb.downArrowKey.isPressed) down = 0.34f;
            }
            var input = FighterInput.Guard(guard);
            input.Lean = lean;
            input.Down = down;
            me.Input = input;
            if (kb == null) return;
            float strength = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed ? 0.35f : 1f;
            bool low = RingRules.IsLow(guard);
            var big = low ? PunchKind.Uppercut : PunchKind.Hook;
            var small = low ? PunchKind.BodyJab : PunchKind.Straight;
            if (kb.fKey.wasPressedThisFrame) Fight.Punch(0, -1, small, strength);
            if (kb.rKey.wasPressedThisFrame) Fight.Punch(0, -1, big, strength);
            if (kb.jKey.wasPressedThisFrame) Fight.Punch(0, 1, small, strength);
            if (kb.uKey.wasPressedThisFrame) Fight.Punch(0, 1, big, strength);
            if (RemoteInput.Confirm && Fight.Phase != FightPhase.Over && _shot == Shot.Bout) Fight.Punch(0, 1, PunchKind.Straight, 1f);  // OK, Enter, Space
        }

        void OnFightEvent(FightEvent e)
        {
            _sounds.On(e, Fight.TimeScale);
            if (_byCamera)
            {
                // (the punches as they're read have their own lines: here one that was held and goes now)
                if (e.Kind == FightEventKind.Thrown && e.Fighter == 0 && !_asking) RingLog.Add($"{e.Time,8:0.00}   {(e.Side < 0 ? "L" : "R")} goes now, the hit over");
                else if (e.Kind == FightEventKind.RoundStart || e.Kind == FightEventKind.RoundEnd) RingLog.Add($"{e.Time,8:0.00} {e.Kind} {e.Count}");
                else if (e.Kind != FightEventKind.Thrown && e.Kind != FightEventKind.Count) RingLog.Add($"{"",4}{e}");
            }
            if (e.Kind == FightEventKind.KnockedOut || e.Kind == FightEventKind.Decision) RingPoses.Stop();
            switch (e.Kind)
            {
                case FightEventKind.Thrown:
                    return;
                case FightEventKind.Landed:
                case FightEventKind.Blocked:
                    Feel(e);
                    break;
                case FightEventKind.Missed:
                    if (e.Fighter == 1 && !e.Stopped && Dodging) _sounds.Past();
                    break;
                case FightEventKind.Knockdown:
                    _fx.Hit(_lastHit, _lastWay * 1.6f, _boxers[e.Fighter].HeadAt, RingFeel.Knockdown, RingFeel.ColourOf(e.Fighter, false));
                    _shake = Mathf.Max(_shake, RingFeel.Knockdown.Shake);
                    _hud.Burn(Falls, 0.95f, 0.38f);  // (the punch first, then the word)
                    _hud.ShowPie(e.Fighter, 30f);  // (it shows empty through the count, and fills as they get up)
                    break;
                case FightEventKind.Count:
                    if (e.Count >= 1 && e.Count <= 10) _hud.Burn(RingSheet.Counts[e.Count - 1], RingRules.CountSeconds * 0.96f);
                    break;
                case FightEventKind.GotUp:
                    _hud.HidePie(e.Fighter, 2.2f);
                    _hud.Burn(Fights, 1f);
                    break;
                case FightEventKind.KnockedOut:
                    _hud.Burn(RingSheet.FireKo, KnockoutFor - 0.1f);
                    break;
                case FightEventKind.RoundStart:
                    _hud.Burn(Fights, 1.1f);
                    break;
            }
            _log.Add(e.ToString());
            if (_log.Count > 9) _log.RemoveAt(0);
        }

        Vector3 _lastHit, _lastWay;
        /// <summary>Half a glove's length, as it's drawn.</summary>
        const float GloveDrawn = 0.15f;

        /// <summary>The person is out of the way: leaning or ducking.</summary>
        bool Dodging => Mathf.Abs(Fight.Fighters[0].Lean) > 0.1f || Fight.Fighters[0].Down > 0.1f;

        /// <summary>What a punch that meets something looks like: the burst where it lands, the head it turns, the glove it
        /// flattens, and for one on the person the lines over the screen and the view rolling over.</summary>
        void Feel(FightEvent e)
        {
            int hit = 1 - e.Fighter;
            var f = Fight.Fighters[e.Fighter];
            var o = Fight.Fighters[hit];
            var glove = RingBoxer.World(e.Fighter, f.Glove(e.Side).Position);
            if (e.Kind == FightEventKind.Blocked)
            {
                _fx.Block(glove + RingBoxer.Way(e.Fighter, Vector3.forward) * GloveDrawn, e.Strength);
                _boxers[e.Fighter].Flatten(e.Side, RingFeel.SquashOnBlock);
                _boxers[hit].Flatten(-1, RingFeel.SquashOnBlock * 0.6f);
                _boxers[hit].Flatten(1, RingFeel.SquashOnBlock * 0.6f);
                if (hit == 0) _kickTo += new Vector3(0f, 0f, -0.06f);
                return;
            }
            var target = e.Body ? RingBoxer.World(hit, (o.TorsoLow + o.TorsoHigh) * 0.5f) : RingBoxer.World(hit, o.Head);
            if (e.Body) target.y = Mathf.Clamp(glove.y, RingBoxer.World(hit, o.TorsoLow).y, RingBoxer.World(hit, o.TorsoHigh).y);
            var at = Vector3.MoveTowards(glove, target, GloveDrawn);
            var way = RingBoxer.Way(hit, RingFight.WayOf(e.Punch, e.Side));
            var look = RingFeel.Of(e.Class, e.Body, e.Damage);
            _fx.Hit(at, way, RingBoxer.World(hit, o.Head), look, RingFeel.ColourOf(hit, e.Counter));
            _lastHit = at;
            _lastWay = way;
            _boxers[hit].Hit(e);
            _hud.ShowPie(hit);
            _boxers[e.Fighter].Flatten(e.Side, RingFeel.Squash(e.Class));
            _shake = Mathf.Max(_shake, look.Shake);
            if (hit == 0)
            {
                // your head goes back and over with the punch, and the view with it
                float d = Mathf.Clamp01(0.35f + e.Damage / 12f);
                _kickTo += new Vector3(e.Punch == PunchKind.Hook ? e.Side * 0.12f : 0f, e.Body ? -0.06f : 0.04f, -0.2f) * d;
                _rollTo = Mathf.Clamp(_rollTo - e.Side * RingFeel.Roll(e.Class, e.Punch), -14f, 14f);
                _fx.Lines(RingFeel.LinesReach(e.Class));
            }
            else if (e.Class >= HitClass.Big) _kickTo += new Vector3(0f, -0.02f, 0.12f);
        }

        // ---- drawing

        void Draw()
        {
            float real = RealDelta;
            _flash = Mathf.Max(0f, _flash - real * 3.2f);
            _sounds.Step(real, Waiting ? 1f : Fight.TimeScale, Waiting);
            _arena.Step(real, _shot == Shot.After ? 0.85f : Waiting ? 0f : _sounds.Excited);
            switch (_shot)
            {
                case Shot.Versus: DrawVersus(real); break;
                case Shot.After: DrawAfter(real); break;
                default: DrawBout(real); break;
            }
            if (_mirror != null) _mirror.Visible = _details;
        }

        /// <summary>Soft darkness on the canvas: under the body, and a smaller one under each glove.</summary>
        void ShadowsOf(int i, Vector3 body, float wide)
        {
            _shadows[i * 3] = new Vector3(body.x, wide, body.z);
            for (int k = 0; k < 2; k++)
            {
                var g = _boxers[i].GloveAt(k * 2 - 1);
                _shadows[i * 3 + 1 + k] = new Vector3(g.x, Mathf.Lerp(0.21f, 0.13f, g.y), g.z);
            }
        }

        void DrawBout(float real)
        {
            float step = Waiting ? 0f : Mathf.Min(Time.deltaTime, 0.1f), bout = step * Fight.TimeScale;
            for (int i = 0; i < 2; i++)
            {
                var b = _boxers[i];
                var f = Fight.Fighters[i];
                float own = f.Free ? step : bout;
                b.Draw(f, bout, own);
                foreach (int side in Sides)
                {
                    var g = f.Glove(side);
                    float round = !g.Punching ? 0f : f.Free ? Mathf.Max(g.Bend, g.Lift) : g.Kind == PunchKind.Hook || g.Kind == PunchKind.Uppercut ? 1f : 0f;
                    _fx.Glove(i * 2 + (side < 0 ? 0 : 1), b.GloveAt(side), i == 0 ? RingLook.YourGlove : RingLook.TheirGlove, g.Punching, own, round);
                }
                if (b.LandsNow)
                {
                    _sounds.Mat();
                    _fx.Dust(new Vector3(b.HeadAt.x, 0f, b.HeadAt.z));
                    _shake = Mathf.Max(_shake, 0.04f);
                }
                bool up = f.State == FighterState.Boxing;
                var head = b.HeadAt;
                var hips = b.HipsAt;
                ShadowsOf(i, up ? hips : (hips + head) * 0.5f, up ? 0.36f : 0.62f);
                _dizzy[i] = new Vector4(head.x, head.y, head.z, up ? Mathf.InverseLerp(RingFeel.DizzyFrom, RingFeel.DizzyFrom + 0.12f, f.Stagger) : 0f);
            }
            var me = Fight.Fighters[0];
            // a dodge leaves ghosts of the head where the punch goes by
            var them = Fight.Fighters[1];
            if ((them.Left.Coming || them.Right.Coming) && Dodging && _boxers[0].HeadSpeed > 0.7f)
                _fx.Ghost(_boxers[0].HeadAt, RingBoxer.HeadRadius, RingFeel.OnYou);
            _fx.Step(bout, Waiting ? 0f : real);
            // Wii's picture, measured in Dolphin: a long lens low behind the person's see-through boxer (2.35 m behind it, 1.3 m up,
            // 30 degrees, looking 9 down), the other seen through its head; it goes a little with their lean and their duck. While
            // someone is down it rises slowly over the two of them as the count goes on (3.2 m up, looking 35 down).
            bool down = me.State != FighterState.Boxing || them.State != FighterState.Boxing;
            _downFor = down ? _downFor + real : 0f;
            float over = down ? 1f - Mathf.Exp(-Mathf.Max(0f, _downFor - 0.25f) * 1.25f) : 0f;
            float lean = me.Lean * RingStage.Across;
            // (when it's the person lying there, from further back: they lie nearest)
            var above = me.State != FighterState.Boxing ? new Vector3(0.04f, 3.25f, -4.75f) : new Vector3(0.04f, 3.15f, -3.55f);
            var eye = Vector3.Lerp(new Vector3(0.04f + lean * 0.42f, 1.30f - me.Down * 0.45f, -3.34f), above, over);
            float pitch = Mathf.Lerp(8.9f - me.Down * 4f, me.State != FighterState.Boxing ? 34f : 35f, over);
            float ease = 1f - Mathf.Exp(-real * (down ? 6f : 14f));
            if (_eye == Vector3.zero) { _eye = eye; _pitch = pitch; }
            _eye = Vector3.Lerp(_eye, eye, ease);
            _pitch = Mathf.Lerp(_pitch, pitch, ease);
            // a blow kicks it and it swings back
            _kick = Vector3.Lerp(_kick, _kickTo, 1f - Mathf.Exp(-real * 40f));
            _roll = Mathf.Lerp(_roll, _rollTo, 1f - Mathf.Exp(-real * 40f));
            _kickTo *= Mathf.Exp(-real * 7f);
            _rollTo *= Mathf.Exp(-real * 3.2f);
            _shake *= Mathf.Exp(-real * 11f);
            float t = Time.unscaledTime;
            var shake = new Vector3(Mathf.Sin(t * 91f), Mathf.Sin(t * 113f + 1f), 0f) * (_shake * 1.3f);
            var turn = Quaternion.Euler(_pitch, -lean * 1.5f, 0f);
            // a slow moment draws you in a little
            float lens = Mathf.Lerp(FieldOfView - 2.5f, FieldOfView, Fight.TimeScale);
            Film(_eye + _kick + turn * shake, turn * Quaternion.Euler(_kick.z * 20f, 0f, _roll), _camera == null ? lens : Mathf.Lerp(_camera.fieldOfView, lens, 1f - Mathf.Exp(-real * 12f)));
            for (int i = 0; i < 2 && _camera != null; i++)
            {
                // a pie beside whoever it's about: yours to the left of your body, theirs to the right of their head
                var v = _camera.WorldToViewportPoint(down ? (_boxers[i].HipsAt + _boxers[i].HeadAt) * 0.5f : i == 0 ? new Vector3(_boxers[0].HipsAt.x, 0.72f, -RingStage.Apart * 0.5f) : _boxers[1].HeadAt);
                _beside[i] = new Vector2(v.x + (i == 0 ? -0.215f : 0.20f), 1f - v.y);
            }
            _hud.Step(real, Fight, _beside);
            _stripsIn = Mathf.MoveTowards(_stripsIn, Fight.Phase == FightPhase.Boxing || Fight.Phase == FightPhase.BetweenRounds ? 1f : 0f, real * 5f);
            _cardIn = Mathf.MoveTowards(_cardIn, Waiting ? 1f : 0f, real * 6f);
        }

        void Film(Vector3 eye, Quaternion turn, float lens)
        {
            if (_camera == null) return;
            _camera.transform.SetPositionAndRotation(eye, turn);
            _camera.fieldOfView = lens;
            _fx.Draw(_camera, _shadows, _dizzy);
        }

        /// <summary>Before the bout: the two side by side in the ring, the corner of each behind them.</summary>
        void DrawVersus(float real)
        {
            float ring = RingStage.RingAhead, t = _shotFor, near = 0.10f * Mathf.Exp(-t * 2.2f);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                var at = new Vector3(s * 0.92f, 0f, ring - 0.2f);
                _boxers[i].Stand(RingPose.Ready, at, 180f + s * 26f, t, real);
                ShadowsOf(i, at, 0.36f);
                _dizzy[i] = Vector4.zero;
            }
            _fx.Step(real, real);
            Film(new Vector3(0f, 0.80f, ring - 3.55f + near), Quaternion.Euler(-1.5f, 0f, 0f), 38f);
            _cardIn = Mathf.MoveTowards(_cardIn, Waiting ? 1f : 0f, real * 6f);
        }

        static Vector3 WinnerAt => new Vector3(0f, 0f, RingStage.RingAhead - 0.1f);

        /// <summary>After it: whoever won in the middle of the ring under the lamps, the other small in the corner behind.</summary>
        void DrawAfter(float real)
        {
            float t = _shotFor;
            bool draw = Fight.Winner < 0;
            for (int i = 0; i < 2; i++)
            {
                bool won = i == Fight.Winner;
                var at = draw ? new Vector3(i == 0 ? -0.55f : 0.55f, 0f, RingStage.RingAhead) : won ? WinnerAt : new Vector3(1.62f, 0f, RingStage.RingAhead + 2.0f);
                _boxers[i].Stand(draw ? RingPose.Ready : won ? RingPose.Won : RingPose.Lost, at, draw ? 180f : won ? 184f : 206f, t, real);
                ShadowsOf(i, at, 0.36f);
                _dizzy[i] = Vector4.zero;
            }
            _fx.Step(real, real);
            // from low at its side round to its front
            float come = Mathf.Exp(-t * 1.3f);
            var eye = Vector3.Lerp(new Vector3(0f, 0.27f, -1.2f), new Vector3(1.9f, 0.36f, -0.35f), come);
            var look = WinnerAt + new Vector3(0f, 0.84f, 0f);
            Film(eye, Quaternion.LookRotation(look - eye), 45f);
        }

        Vector3 _eye;
        float _pitch, _downFor;
        const float FieldOfView = 30f;
        // ---- the debug HUD

        GUIStyle _text;

        void OnGUI()
        {
            if (Fight == null || _hud == null) return;
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;
            if (Event.current.type == EventType.Repaint)
            {
                _hud.Begin(w);
                switch (_shot)
                {
                    case Shot.Versus:
                        if (Waiting) _hud.Choice(Opponent);
                        else _hud.Versus(Opponent, _shotFor, VersusSeconds - _shotFor);
                        break;
                    case Shot.After:
                        _hud.Over(Fight.Winner, (Fight.Winner == 0 ? Opponent + 1 : Opponent) % RingRoster.Opponents.Length, _shotFor);
                        break;
                    default:
                        // (whom to box can be chosen while nobody stands there and as a bout begins: the arrows beside the name)
                        bool choose = (Application.isMobilePlatform || _byCamera) && (Waiting || Fight.Round == 1 && Fight.RoundClock < 6f);
                        _hud.Bout(Fight, Opponent, _stripsIn, choose ? 1f : 0f);
                        if (!Waiting) _hud.Word();
                        break;
                }
                _hud.StepIn(_cardIn);
                _hud.Flash(_flash);
                _hud.Draw(GUI.matrix);
            }
            if (!_details) return;
            _text ??= new GUIStyle(GUI.skin.label) { fontSize = 20, richText = true, normal = { textColor = Color.white } };
            var me = Fight.Fighters[0];
            // what the person's side reads
            var i = me.Input;
            string Glove(Glove g) =>
                $"{(me.Input.Held(g.Side).y >= RingRules.FreeFaceFrom ? T("fytyra", "face") : T("trupi", "body"))}   {g.State}" +
                $"{(me.StunLeft > 0f ? " (hit)" : "")}   {(g.Strength > 0f ? $"{g.Kind} {g.Strength:0.0}" : "")}";
            Label(new Rect(40, 40, 900, 230),
                $"<b>{T("Hyrja", "Input")}: {InputSource}</b>{(Autoplay ? "  (P)" : "")}\n" +
                $"lean {me.Lean:+0.00;-0.00} m   down {me.Down:0.00} m   turn {me.Turn:0}" +
                $"   combo {me.Combo} ({me.ComboShare(-me.ComboHand):0.0})\n" +
                $"L held ({i.LeftHeld.x:+0.00;-0.00}, {i.LeftHeld.y:+0.00;-0.00})  {Glove(me.Left)}\n" +
                $"R held ({i.RightHeld.x:+0.00;-0.00}, {i.RightHeld.y:+0.00;-0.00})  {Glove(me.Right)}\n" +
                $"{T("kamera", "camera")}: {CameraPunches} {T("grushta", "punches")}   cpu: {_cpu.Mode}, {_cpu.Shape}",
                TextAnchor.UpperLeft);
            Label(new Rect(w - 760, 40, 720, 360), string.Join("\n", _log), TextAnchor.UpperLeft, 15);
            Label(new Rect(40, 1050, w - 80, 26),
                T("Taste: ← → anoju · ↓ ulu · C dorezat te gjoksi · B dorezat poshtë · G mbro barkun · F / R e majta (goditje / e madhe) · J / U e djathta · Shift e lehtë · 1-7 kundërshtari · P vetë",
                  "Keys: ← → lean · ↓ duck · C gloves at the chest · B gloves low · G body guard · F / R left (jolt / big jolt) · J / U right · Shift light · 1-7 opponent · P autoplay"),
                TextAnchor.UpperLeft, 15);
        }

        void Label(Rect r, string text, TextAnchor anchor, int size = 20)
        {
            _text.alignment = anchor;
            _text.fontSize = size;
            GUI.Label(r, text, _text);
        }
    }
}
