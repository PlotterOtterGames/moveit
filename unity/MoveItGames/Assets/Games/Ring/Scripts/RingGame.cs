using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// Boks! (2026-12-14 the bout after Wii Sports Boxing: docs/wii-boxing.md; 2026-12-25 the full game with a look of its own). One person
    /// goes up a ladder of twelve (<see cref="RingRoster"/>, <see cref="RingProgress"/>): four in the neighbourhood's club, four on the square
    /// by the sea, four on the big night, the last of each four a boss with a belt. Or two people box each other, each behind their own
    /// see-through boxer in their half of the screen (<see cref="RingSeries"/>). The rules are <see cref="RingFight"/>, a person is read by a
    /// <see cref="RingPlayer"/>, the computer is a <see cref="RingCpu"/>. This is the house: the title, the two before a bout, the bout, whoever
    /// won; how a punch feels is <see cref="RingFeel"/>, <see cref="RingFx"/>, <see cref="RingSounds"/>. Drawn by <see cref="RingBoxer"/>s in a
    /// <see cref="RingArena"/> through <see cref="RingView"/>s; the few things the screen says: <see cref="RingHud"/>. H (or PerfLab hud=full)
    /// adds what the camera reads and what each punch did.
    /// </summary>
    public sealed class RingGame : MonoBehaviour
    {
        [SerializeField] RingArt art;

        /// <summary>Whoever a person would be plays itself (PerfLab autoplay=1, the P key, tests).</summary>
        public static bool Autoplay;
        /// <summary>Tests: the opponent the scene starts a bout against (-1 = the title); two people at once.</summary>
        public static int StartOpponent = -1;
        public static bool StartTwo;
        /// <summary>The two stand face to face before each bout (tests go straight in).</summary>
        public static bool Intro = true;
        /// <summary>What is won is kept (tests: no).</summary>
        public static bool Saving = true;

        /// <summary>The picture now.</summary>
        public enum Shot { Title, Versus, Bout, After }
        public Shot Now { get; private set; } = Shot.Title;

        public RingFight Fight { get; private set; }
        /// <summary>Against whom, or (on the title) who is picked.</summary>
        public int Opponent { get; private set; }
        /// <summary>How many people play.</summary>
        public int People { get; private set; } = 1;
        public RingProgress Progress { get; private set; } = new RingProgress();
        public RingSeries Series { get; private set; } = new RingSeries();
        public readonly RingPlayer[] Players = { new RingPlayer(0), new RingPlayer(1) };
        public RingReader Reader => Players[0].Reader;
        /// <summary>The computer's side (its style is its own copy: tests may change it).</summary>
        public RingCpu Cpu { get; private set; }
        public int CameraPunches => Players[0].CameraPunches;
        public string InputSource => Players[0].Source;
        /// <summary>The bout stands still: the camera is on and somebody isn't (or only just) in front of it.</summary>
        public bool Waiting { get; private set; }
        /// <summary>Tests: the first person holds this, whatever the camera or keys say.</summary>
        public FighterInput? HeldForTests { get => Players[0].Held; set => Players[0].Held = value; }

        /// <summary>The effects, the sounds, the screen, the cameras and the boxers as drawn (tests).</summary>
        public RingFx Effects => _fx;
        public RingSounds Sounds => _sounds;
        public RingHud Hud => _hud;
        public RingBoxer Boxer(int i) => _boxers[i];
        public RingArena Arena => _arena;

        readonly RingPerson[] _selves = new RingPerson[2];
        readonly PlayerSlots _slots = new PlayerSlots { Area = new PlayArea(BodyPart.Hips, 0.2f) };
        readonly RingBoxer[] _boxers = new RingBoxer[2];
        readonly RingView[] _views = new RingView[2];
        readonly Vector4[] _dizzy = new Vector4[2];
        readonly bool[] _there = new bool[2], _ready = new bool[2];
        readonly List<string> _log = new List<string>();
        RingFx _fx;
        RingSounds _sounds;
        RingArena _arena;
        RingHud _hud;
        RingLessons _lessons;
        MotionDebugOverlay _mirror;
        bool _mirrorWasVisible, _details, _lab, _next, _took;
        int _asked = 1, _seed = 1, _stars, _fresh, _belt = -1;
        float _shotFor, _overFor, _flash, _barsIn, _teachIn, _askedAt = -10f, _busyAt;
        readonly float[] _stepIn = new float[2];

        const string SavedKey = "ring.progress", PickKey = "ring.opponent", PeopleKey = "ring.people", LessonsKey = "ring.lessons";
        const float VersusSeconds = 2.6f, KnockoutFor = 2.2f, AsksWithin = 2f, AsksStrength = 0.3f;

        /// <summary>Real seconds since the last frame (the picture-by-picture tests': a sixtieth, however long it took).</summary>
        static float RealDelta => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
        static readonly int[] Sides = { -1, 1 };

        void Start()
        {
            useGUILayout = false;
            // (only for this visit: it mustn't still box by itself when someone comes back to play)
            _lab = PerfSwitches.Get("autoplay") == "1";
            Autoplay |= _lab;
            _details = PerfSwitches.Get("hud") == "full";
            RingLooks.Read(art.people);
            SmoothEdges(true);
            if (Saving) Progress = RingProgress.Load(PlayerPrefs.GetString(SavedKey, ""));
            _lessons = new RingLessons(Saving ? PlayerPrefs.GetInt(LessonsKey, 0) : 0);
            _arena = new RingArena(art);
            _views[0] = new RingView(0, Camera.main);
            _fx = new RingFx(transform, art.effects, art.screenEffects);
            for (int i = 0; i < 2; i++)
            {
                _boxers[i] = new RingBoxer(i, art);
                Players[i].Punched = PunchesOn;
            }
            _hud = new RingHud(art.sheet);
            _sounds = new RingSounds(gameObject);
            // your boxer in the ring is the mirror: the skeleton only beside the details
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null) _mirrorWasVisible = _mirror.Visible;
            _busyAt = Time.unscaledTime;
            int.TryParse(PerfSwitches.Get("opponent"), out int foe);
            foe = Mathf.Clamp(foe, 0, RingRoster.Opponents.Length - 1);
            bool two = PerfSwitches.Get("mode") == "versus" || StartTwo;
            if (StartOpponent >= 0 && !two) NewFight(StartOpponent);
            else if (two) NewMatch();
            else if (_lab || PerfSwitches.Get("opponent") != "") NewFight(foe);
            else Title(Saving ? PlayerPrefs.GetInt(PeopleKey, 1) : 1);
        }

        int _samplesBefore;

        /// <summary>Smooth edges, four samples a pixel (the graphics chip keeps them in its tiles, as in Vishu! and Zana!). PerfLab: msaa=1|2|4.</summary>
        void SmoothEdges(bool on)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)) return;
            if (on)
            {
                _samplesBefore = urp.msaaSampleCount;
                urp.msaaSampleCount = int.TryParse(PerfSwitches.Get("msaa"), out int n) ? n : 4;
            }
            else if (_samplesBefore > 0) urp.msaaSampleCount = _samplesBefore;
            QualitySettings.antiAliasing = urp.msaaSampleCount > 1 ? urp.msaaSampleCount : 0;  // (the screen itself: the camera draws straight into it)
        }

        void OnDestroy()
        {
            RingLog.Step(now: true);
            RingPoses.Stop();
            if (_lab) Autoplay = false;
            BoxGraphics.FpsSetElsewhere = false;
            BoxGraphics.SetSplit(false);
            SmoothEdges(false);
            if (_asked > 1) AndroidMotionService.SetPeople(1);
            _fx?.Destroy();
            _hud?.Dispose();
            if (_mirror != null) _mirror.Visible = _mirrorWasVisible;
        }

        // ---- the pictures, one after another

        /// <summary>The title, for one or two people.</summary>
        public void Title(int people)
        {
            if (Now != Shot.Title) Series = new RingSeries();
            Opponent = Saving ? Mathf.Clamp(PlayerPrefs.GetInt(PickKey, Progress.Next), 0, RingRoster.Opponents.Length - 1) : Progress.Next;
            if (!Progress.Open(Opponent)) Opponent = Progress.Next;
            Ask(people);
            GameAudio.PlayMusic("ring", 0.8f);
            Take(Shot.Title);
            Stage();
        }

        /// <summary>The camera service follows as many as play.</summary>
        void Ask(int people)
        {
            People = people;
            if (Saving && !_lab && PerfSwitches.Get("mode") == "") PlayerPrefs.SetInt(PeopleKey, people);
            _slots.ClearReady();
            if (people == _asked) return;
            _asked = people;
            _slots.Clear();
            var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
            if (people == 1) AndroidMotionService.SetPeople(1, keep: body != null ? body.ServiceTrack : 0);
            else AndroidMotionService.SetPeople(2, BoxGraphics.Current.TwoPlayerRuns);
        }

        /// <summary>Who stands in which ring now.</summary>
        void Stage()
        {
            _boxers[0].Be(RingLooks.Yours[0]);
            _boxers[1].Be(People == 2 ? RingLooks.Yours[1] : RingRoster.Opponents[Opponent].Name);
            // (two people box by the sea first, then in the next place each bout)
            int place = People == 2 ? (1 + Series.Won[0] + Series.Won[1]) % RingProgress.Places : RingProgress.PlaceOf(Opponent);
            if (_arena.Now >= 0 && place != _arena.Now) _flash = 1f;
            _arena.Go(place, two: People == 2);
        }

        /// <summary>A bout for one, against this one.</summary>
        public void NewFight(int opponent)
        {
            Ask(1);
            Opponent = Mathf.Clamp(opponent, 0, RingRoster.Opponents.Length - 1);
            if (Saving && !Autoplay) PlayerPrefs.SetInt(PickKey, Opponent);
            Fight = new RingFight();
            Cpu = new RingCpu(Progress.Style(Opponent), 1, _seed++);
            RingLog.Start($"against {RingRoster.Opponents[Opponent].Name}, the gloves {HandAhead.Milliseconds} ms ahead");
            RingPoses.Start(RingRoster.Opponents[Opponent].Name);
            Begin();
        }

        /// <summary>A bout for two.</summary>
        public void NewMatch()
        {
            Ask(2);
            Fight = new RingFight();
            Fight.Fighters[1].IsPlayer = Fight.Fighters[1].Free = true;
            Cpu = null;
            Series.Ready(Fight);
            Begin();
        }

        void Begin()
        {
            Fight.Fighters[0].IsPlayer = Fight.Fighters[0].Free = true;
            Fight.OnEvent += OnFightEvent;
            for (int i = 0; i < 2; i++)
            {
                _selves[i] = new RingPerson(RingRoster.Player("good"), i, _seed++);
                Players[i].Reset();
                Players[i].Logged = i == 0 && People == 1;
            }
            _log.Clear();
            _next = _took = false;
            _overFor = _barsIn = 0f;
            _fx.Clear();
            _hud.Clear();
            GameAudio.StopMusic();  // (bouts have none: the crowd and the punches)
            Take(Intro && !_lab ? Shot.Versus : Shot.Bout);
            Stage();
            if (Now == Shot.Bout) Bell();
        }

        /// <summary>From here on they box.</summary>
        void Bell()
        {
            if (Now != Shot.Bout) Take(Shot.Bout);
            _sounds.On(new FightEvent { Kind = FightEventKind.RoundStart, Count = 1, Fighter = -1 }, 1f);
            _hud.Say(RingSheet.WordFight.Now, 1f);
        }

        /// <summary>Another picture: a cut, through white.</summary>
        void Take(Shot shot)
        {
            if (shot != Now) _flash = 1f;
            Now = shot;
            _shotFor = 0f;
            foreach (var v in _views) v?.Cut();
            bool bout = shot == Shot.Bout, split = bout && People == 2;
            for (int i = 0; i < 2; i++)
            {
                _boxers[i].Reset();
                _boxers[i].SeeThrough(bout && (i == 0 || People == 2), split);
            }
            if (split && _views[1] == null) _views[1] = new RingView(1, Second());
            if (_views[1] != null) _views[1].Camera.enabled = split;
            _views[0].Camera.rect = split ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0f, 0f, 1f, 1f);
            BoxGraphics.SetSplit(split);
            _fx?.Clear();
            if (shot == Shot.After && (Fight.Winner == 0 || People == 2 && Fight.Winner == 1)) _fx.Confetti(WinnerAt, 130);
        }

        Camera Second()
        {
            var go = new GameObject("Second Camera");
            go.transform.SetParent(transform, false);
            var c = go.AddComponent<Camera>();
            c.CopyFrom(_views[0].Camera);
            c.rect = new Rect(0.5f, 0f, 0.5f, 1f);
            c.depth = _views[0].Camera.depth + 1f;
            return c;
        }

        /// <summary>The bout is over: what it gave.</summary>
        void Took()
        {
            _took = true;
            _stars = _fresh = 0;
            _belt = -1;
            if (People == 2)
            {
                Series.Took(Fight.Winner);
                return;
            }
            _stars = RingProgress.StarsFor(Fight);
            bool first = Fight.Winner == 0 && !Progress.Beaten(Opponent);
            _fresh = Progress.Took(Opponent, _stars);
            if (first && RingProgress.IsBoss(Opponent)) _belt = RingProgress.PlaceOf(Opponent);
            if (!Saving || Autoplay) return;
            PlayerPrefs.SetString(SavedKey, Progress.Save());
            PlayerPrefs.SetInt(PickKey, After);
            PlayerPrefs.SetInt(LessonsKey, _lessons.Known);
            PlayerPrefs.Save();
        }

        /// <summary>Whom one boxes after this bout: the next one up after a win, the same again after a loss.</summary>
        int After => Fight.Winner == 0 ? Mathf.Min(Opponent + 1, RingRoster.Opponents.Length - 1) : Opponent;

        void GoOn()
        {
            _next = false;
            if (People == 2) NewMatch();
            else if (_lab) NewFight(PerfSwitches.Get("opponent") != "" ? Opponent : (Opponent + 1) % RingRoster.Opponents.Length);
            else if (_belt == RingProgress.Places - 1) Title(1);  // (nobody left: the ladder with all its stars)
            else NewFight(After);
        }

        // ---- every frame

        /// <summary>On the box it keeps its 60 frames a second while someone boxes: the gloves are 30 ms closer to the hands than at 30. A split
        /// screen that can't keep them runs at a steady 30 until its bout is over; with nobody there it rests.</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            float now = Time.unscaledTime;
            bool someone = Players[0].UnseenFor < 1f || Players[1].UnseenFor < 1f || _slots.Present > 0;
            if (someone || Keyboard.current != null && Keyboard.current.anyKey.isPressed || RemoteInput.Confirm || Autoplay) _busyAt = now;
            bool split = Now == Shot.Bout && People == 2;
            if (!split) _late = _frames = 0;
            else if (Application.targetFrameRate == 60 && _shotFor > 2f)
            {
                _frames++;
                if (Time.unscaledDeltaTime > 0.022f) _late++;
                if (_frames >= 240)
                {
                    _halfPace |= _late > 70;
                    _late = _frames = 0;
                }
            }
            if (Now != Shot.Bout) _halfPace = false;
            float quiet = now - _busyAt;
            int fps = Now == Shot.Title && quiet > 30f ? 10 : quiet > 10f || split && _halfPace ? 30 : 60;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        int _late, _frames;
        bool _halfPace;

        void Update()
        {
            KeepPace();
            GameNavigation.HandleCommonKeys();
            if (RemoteInput.BackNotBackspace)
            {
                // out of a bout to the title, out of the title home
                if (Now != Shot.Title && !_lab) { GameAudio.Sfx("ui_back", 0.6f); Title(People); }
                else if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Menu") { GameNavigation.BackToMenu(); return; }
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < 9; i++) if (kb[Key.Digit1 + i].wasPressedThisFrame) NewFight(i);
                if (kb.digit0Key.wasPressedThisFrame) NewFight(9);
                if (kb.minusKey.wasPressedThisFrame) NewFight(10);
                if (kb.equalsKey.wasPressedThisFrame) NewFight(11);
                if (kb.pKey.wasPressedThisFrame) Autoplay = !Autoplay;
                if (kb.hKey.wasPressedThisFrame) _details = !_details;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            var motion = MotionSystem.Instance;
            _slots.Locked = Now == Shot.Bout || Now == Shot.Versus;
            if (motion != null) _slots.Update(motion.Tracker.Bodies);
            if (Now == Shot.Title) Choosing();
            else Boxing(dt, motion);
            RingLog.Step();
            Draw();
        }

        /// <summary>The title: the remote chooses, OK or raised hands begin.</summary>
        void Choosing()
        {
            _shotFor += RealDelta;
            Waiting = false;
            if (RemoteInput.Up && People == 2 || RemoteInput.Down && People == 1)
            {
                GameAudio.Sfx("ui_move", 0.6f);
                Ask(3 - People);
                _flash = 0.6f;
                Stage();
            }
            else if (People == 1 && (RemoteInput.Left || RemoteInput.Right))
            {
                int to = Opponent + (RemoteInput.Right ? 1 : -1);
                bool can = to >= 0 && to < RingRoster.Opponents.Length && Progress.Open(to);
                GameAudio.Sfx(can ? "ui_move" : "ui_back", can ? 0.6f : 0.35f);
                if (can)
                {
                    Opponent = to;
                    Stage();
                    if (Saving) PlayerPrefs.SetInt(PickKey, to);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                _there[i] = _slots[i].Present;
                if (_ready[i] != _slots[i].Ready && _slots[i].Ready) GameAudio.Sfx("ui_select", 0.7f);
                _ready[i] = _slots[i].Ready;
            }
            if (_shotFor < 0.6f) { _slots.ClearReady(); return; }
            bool begin = RemoteInput.Confirm || (People == 1 ? _ready[0] || _ready[1] : _ready[0] && _ready[1] && !_slots.TooClose);
            if (!begin) return;
            GameAudio.Sfx("ui_select", 0.8f);
            _slots.ClearReady();
            if (People == 2) NewMatch();
            else NewFight(Opponent);
        }

        void Boxing(float dt, MotionSystem motion)
        {
            _overFor = Fight.Phase == FightPhase.Over ? _overFor + Time.unscaledDeltaTime : 0f;
            if (Fight.Phase == FightPhase.Over && (RemoteInput.Confirm && _overFor > 0.5f || _next || _lab && _overFor > 6f))
            {
                if (!_took) Took();
                GoOn();
            }
            // how far ahead the gloves are drawn, to compare on the TV (without a camera the arrows lean)
            if ((Application.isMobilePlatform || Players[0].ByCamera) && RemoteInput.Up)
            {
                HandAhead.Next();
                RingLog.Add($"{Fight.Time,8:0.00} the gloves look {HandAhead.Milliseconds} ms ahead");
            }
            if (Now != Shot.Versus || !Waiting) _shotFor += RealDelta;  // (it begins when they're there)
            if (Now == Shot.Versus && !Waiting && (_shotFor > VersusSeconds || _shotFor > 0.5f && (RemoteInput.Confirm || Autoplay))) Bell();
            // the last count is over: the winner's picture
            if (Now == Shot.Bout && _overFor > (Fight.End == FightEnd.KnockOut ? KnockoutFor : 1.2f))
            {
                if (!_took) Took();
                Take(Shot.After);
                bool won = Fight.Winner == 0 || People == 2 && Fight.Winner == 1;
                if (won) GameAudio.Jingle(_belt >= 0 ? "jingle_ring_belt" : "jingle_ring_win");
                else GameAudio.Sfx("ring_ooh", 0.6f, 0.85f);
            }
            bool camera = motion != null && motion.IsConnected, began = Now != Shot.Versus;
            Waiting = false;
            for (int i = 0; i < People; i++)
            {
                var p = Players[i];
                if (Autoplay && !p.Held.HasValue) p.PlaysItself(_selves[i], Fight, dt);
                else p.Read(Fight, People == 2 ? _slots[i].Body : motion != null ? motion.ActiveBody : null, camera, began);
                Waiting |= p.Away;
            }
            if (Waiting || Now == Shot.Versus) return;
            Cpu?.Think(Fight, dt);
            Fight.Step(dt);
        }

        /// <summary>The bout is over and somebody goes on punching: two real ones start the next (the remote may be out of reach).</summary>
        void PunchesOn(float strength)
        {
            if (Now != Shot.After || _shotFor < (_belt >= 0 ? 3.4f : 1.9f) || strength < AsksStrength) return;
            _next |= Time.unscaledTime - _askedAt < AsksWithin;
            _askedAt = Time.unscaledTime;
        }

        // ---- what happens in the bout

        void OnFightEvent(FightEvent e)
        {
            _sounds.On(e, Fight.TimeScale, two: People == 2);
            if (Players[0].Logged && Players[0].ByCamera)
            {
                // (the punches as they're read have their own lines: here one that was held and goes now)
                if (e.Kind == FightEventKind.Thrown && e.Fighter == 0 && !Players[0].Asking) RingLog.Add($"{e.Time,8:0.00}   {(e.Side < 0 ? "L" : "R")} goes now, the hit over");
                else if (e.Kind == FightEventKind.RoundStart || e.Kind == FightEventKind.RoundEnd) RingLog.Add($"{e.Time,8:0.00} {e.Kind} {e.Count}");
                else if (e.Kind != FightEventKind.Thrown && e.Kind != FightEventKind.Count) RingLog.Add($"{"",4}{e}");
            }
            if (e.Kind == FightEventKind.KnockedOut || e.Kind == FightEventKind.Decision) RingPoses.Stop();
            if (People == 1 && !Autoplay) _lessons.On(e, 0, Cpu.Shape, Fight.Fighters[1].Shell);
            switch (e.Kind)
            {
                case FightEventKind.Thrown:
                    return;
                case FightEventKind.Landed:
                case FightEventKind.Blocked:
                    Feel(e);
                    break;
                case FightEventKind.Missed:
                    if (Fight.Fighters[1 - e.Fighter].Free && !e.Stopped && Dodging(1 - e.Fighter)) _sounds.Past();
                    break;
                case FightEventKind.Knockdown:
                    _fx.Hit(_lastHit, _lastWay * 1.6f, _boxers[e.Fighter].HeadAt, RingFeel.Knockdown, RingFeel.ColourOf(e.Fighter, false), EyeOf(1 - e.Fighter));
                    foreach (var v in _views) v?.Shake(RingFeel.Knockdown.Shake);
                    _hud.Say(RingSheet.WordDown.Now, 0.95f, 0.38f);  // (the punch first, then the word)
                    break;
                case FightEventKind.Count:
                    if (e.Count >= 1 && e.Count <= 10) _hud.Say(RingSheet.Counts[e.Count - 1], RingRules.CountSeconds * 0.96f, 0f, counts: true);
                    break;
                case FightEventKind.GotUp:
                    _hud.Say(RingSheet.WordFight.Now, 0.8f);
                    break;
                case FightEventKind.KnockedOut:
                    _hud.Say(RingSheet.WordKo.Now, KnockoutFor - 0.1f);
                    break;
                case FightEventKind.RoundStart:
                    _hud.Say((e.Count == RingRules.Rounds ? RingSheet.WordLastRound : RingSheet.WordFight).Now, 1.1f);
                    break;
            }
            _log.Add(e.ToString());
            if (_log.Count > 9) _log.RemoveAt(0);
        }

        Vector3 _lastHit, _lastWay;
        /// <summary>Half a glove's length, as it's drawn.</summary>
        const float GloveDrawn = 0.15f;

        /// <summary>Out of the way: leaning or ducking.</summary>
        bool Dodging(int i) => Mathf.Abs(Fight.Fighters[i].Lean) > 0.1f || Fight.Fighters[i].Down > 0.1f;

        /// <summary>Whose eye a punch by this one is best seen from: their own, or the person's.</summary>
        Vector3 EyeOf(int fighter) => (fighter == 1 && People == 2 && _views[1] != null ? _views[1] : _views[0]).Eye;

        /// <summary>What a punch that meets something looks like: the star where it lands, the head it turns, the glove it flattens, and for
        /// one on a person the lines over their screen and their view rolling over.</summary>
        void Feel(FightEvent e)
        {
            int hit = 1 - e.Fighter;
            var f = Fight.Fighters[e.Fighter];
            var o = Fight.Fighters[hit];
            var by = Fight.Fighters[e.Fighter].Free ? _views[e.Fighter] : null;
            var on = o.Free ? _views[hit] : null;
            var glove = RingBoxer.World(e.Fighter, f.Glove(e.Side).Position);
            if (e.Kind == FightEventKind.Blocked)
            {
                _fx.Block(glove + RingBoxer.Way(e.Fighter, Vector3.forward) * GloveDrawn, e.Strength, EyeOf(e.Fighter));
                _boxers[e.Fighter].Flatten(e.Side, RingFeel.SquashOnBlock);
                foreach (int side in Sides) _boxers[hit].Flatten(side, RingFeel.SquashOnBlock * 0.6f);
                on?.Push(new Vector3(0f, 0f, -0.06f));
                return;
            }
            var target = e.Body ? RingBoxer.World(hit, (o.TorsoLow + o.TorsoHigh) * 0.5f) : RingBoxer.World(hit, o.Head);
            if (e.Body) target.y = Mathf.Clamp(glove.y, RingBoxer.World(hit, o.TorsoLow).y, RingBoxer.World(hit, o.TorsoHigh).y);
            var at = Vector3.MoveTowards(glove, target, GloveDrawn);
            var way = RingBoxer.Way(hit, RingFight.WayOf(e.Punch, e.Side));
            var look = RingFeel.Of(e.Class, e.Body, e.Damage);
            _fx.Hit(at, way, RingBoxer.World(hit, o.Head), look, RingFeel.ColourOf(People == 2 ? 1 : hit, e.Counter), EyeOf(e.Fighter));
            _lastHit = at;
            _lastWay = way;
            _boxers[hit].Hit(e);
            _hud.Hit(hit);
            _boxers[e.Fighter].Flatten(e.Side, RingFeel.Squash(e.Class));
            on?.Shake(look.Shake);
            by?.Shake(look.Shake * (on != null ? 0.6f : 1f));
            if (on != null)
            {
                // your head goes back and over with the punch, and the view with it
                float d = Mathf.Clamp01(0.35f + e.Damage / 12f);
                on.Push(new Vector3(e.Punch == PunchKind.Hook ? e.Side * 0.12f : 0f, e.Body ? -0.06f : 0.04f, -0.2f) * d);
                on.Roll(-e.Side * RingFeel.Roll(e.Class, e.Punch));
                _fx.Lines(hit, RingFeel.LinesReach(e.Class));
            }
            if (by != null && e.Class >= HitClass.Big) by.Push(new Vector3(0f, -0.02f, 0.12f));
        }

        // ---- drawing

        void Draw()
        {
            float real = RealDelta;
            _flash = Mathf.Max(0f, _flash - real * 3.2f);
            bool bout = Now == Shot.Bout || Now == Shot.Versus;
            _sounds.Step(real, Waiting || !bout ? 1f : Fight.TimeScale, Waiting || Now == Shot.Title);
            _arena.Step(real, Now == Shot.After ? 0.85f : Now == Shot.Title ? 0.12f : Waiting ? 0f : _sounds.Excited);
            _dizzy[0] = _dizzy[1] = Vector4.zero;
            switch (Now)
            {
                case Shot.Title: DrawTitle(real); break;
                case Shot.Versus: DrawVersus(real); break;
                case Shot.After: DrawAfter(real); break;
                default: DrawBout(real); break;
            }
            _fx.Draw(_views[0].Camera, _views[1] != null && _views[1].Camera.enabled ? _views[1].Camera : null, _dizzy);
            for (int i = 0; i < 2; i++) _stepIn[i] = Mathf.MoveTowards(_stepIn[i], Now != Shot.Title && Now != Shot.After && i < People && Players[i].Away ? 1f : 0f, real * 6f);
            if (_mirror != null) _mirror.Visible = _details;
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
                    _fx.Glove(i * 2 + (side < 0 ? 0 : 1), b.GloveAt(side), b.GloveColour, g.Punching, own, round);
                }
                if (b.LandsNow)
                {
                    _sounds.Mat();
                    _fx.Dust(new Vector3(b.HeadAt.x, 0f, b.HeadAt.z));
                    foreach (var v in _views) v?.Shake(0.04f);
                }
                var head = b.HeadAt;
                _dizzy[i] = new Vector4(head.x, head.y, head.z, f.State == FighterState.Boxing ? Mathf.InverseLerp(RingFeel.DizzyFrom, RingFeel.DizzyFrom + 0.12f, f.Stagger) : 0f);
            }
            // a dodge leaves ghosts of the head where the punch goes by
            for (int i = 0; i < People; i++)
            {
                var them = Fight.Fighters[1 - i];
                if ((them.Left.Coming || them.Right.Coming) && Dodging(i) && _boxers[i].HeadSpeed > 0.7f)
                    _fx.Ghost(_boxers[i].HeadAt, RingBoxer.HeadRadius, RingFeel.OnBlock);
            }
            _fx.Step(bout, Waiting ? 0f : real);
            // (half a screen is narrow: it follows whoever lies there)
            Vector3? lies = null;
            for (int i = 0; i < 2 && People == 2; i++) if (Fight.Fighters[i].State != FighterState.Boxing) lies = (_boxers[i].HipsAt + _boxers[i].HeadAt) * 0.5f;
            for (int i = 0; i < People; i++) _views[i].Bout(Fight.Fighters[i], Fight.Fighters[1 - i], Fight.TimeScale, real, lies);
            _hud.Step(real, Fight);
            _barsIn = Mathf.MoveTowards(_barsIn, 1f, real * 4f);
            _lessons.Step(step);
            bool teach = People == 1 && !Waiting && !Autoplay && Fight.Phase == FightPhase.Boxing && _shotFor > 1.3f && _lessons.Now != RingLessons.Move.None;
            _teachIn = Mathf.MoveTowards(_teachIn, teach ? 1f : 0f, real * 5f);
            if (teach) _teaches = _lessons.Now;
        }

        RingLessons.Move _teaches;

        /// <summary>The title: the two of them in the ring, over their own shoulders the place.</summary>
        void DrawTitle(float real)
        {
            float ring = _arena.Middle, t = Time.unscaledTime;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                _boxers[i].Stand(_ready[i] && People == 2 ? RingPose.Won : RingPose.Ready, new Vector3(s * 0.62f, 0f, ring + 0.1f), 180f + s * 24f, t, real);
            }
            _fx.Step(real, real);
            _views[0].Look(new Vector3(0.32f * Mathf.Sin(t * 0.17f), 1.12f, ring - 4.3f), new Vector3(0f, 0.86f, ring), 36f);
        }

        /// <summary>Before the bout: the two in the middle, gloves together.</summary>
        void DrawVersus(float real)
        {
            float ring = _arena.Middle, t = _shotFor;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f, come = 0.34f * Mathf.Exp(-t * 3.2f);
                _boxers[i].Stand(RingPose.Touch, new Vector3(s * (0.70f + come), 0f, ring + 0.2f), s < 0f ? 98f : 262f, t, real);
            }
            if (People == 1 && RingProgress.IsBoss(Opponent) && t >= RingHud.BeltAt && t - real < RingHud.BeltAt) _sounds.Boss();
            if (t >= 1.1f && t - real < 1.1f)
            {
                var at = new Vector3(0f, 0.98f, ring + 0.1f);
                _fx.Block(at, 0.7f, _views[0].Eye);
                _sounds.Touch();
            }
            _fx.Step(real, real);
            float near = 0.35f * Mathf.Exp(-t * 1.8f);
            _views[0].Look(new Vector3(0f, 0.98f, ring - 3.3f - near), new Vector3(0f, 0.74f, ring + 0.2f), 34f);
        }

        Vector3 WinnerAt => new Vector3(0f, 0f, _arena.Middle - 0.1f);

        /// <summary>After it: whoever won in the middle of the ring, the other small in the corner behind.</summary>
        void DrawAfter(float real)
        {
            float t = _shotFor, ring = _arena.Middle;
            bool draw = Fight.Winner < 0;
            for (int i = 0; i < 2; i++)
            {
                bool won = i == Fight.Winner;
                var at = draw ? new Vector3(i == 0 ? -0.55f : 0.55f, 0f, ring) : won ? WinnerAt : new Vector3(1.62f, 0f, ring + 2.0f);
                _boxers[i].Stand(draw ? RingPose.Ready : won ? RingPose.Won : RingPose.Lost, at, draw ? 180f : won ? 184f : 206f, t, real);
            }
            _fx.Step(real, real);
            // from low at its side round to its front
            float come = Mathf.Exp(-t * 1.3f);
            var eye = Vector3.Lerp(new Vector3(0f, 0.50f, ring - 3.8f), new Vector3(1.9f, 0.46f, ring - 1.95f), come);
            _views[0].Look(eye, WinnerAt + new Vector3(0f, Mathf.Lerp(1.04f, 0.86f, come), 0f), 45f);  // (the word and the stars above them)
        }

        // ---- the screen

        GUIStyle _text;

        void OnGUI()
        {
            if (_hud == null) return;
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;
            if (Event.current.type == EventType.Repaint)
            {
                bool remote = Application.isMobilePlatform || !Players[0].ByCamera || Application.isEditor;
                int foe = People == 2 ? -1 : Opponent;
                _hud.Begin(w);
                switch (Now)
                {
                    case Shot.Title:
                        _hud.Title(People, Opponent, Progress, Series, _there, _ready, _slots.TooClose, remote);
                        break;
                    case Shot.Versus:
                        if (!Waiting) _hud.Versus(foe, _shotFor, VersusSeconds - _shotFor);
                        break;
                    case Shot.After:
                        _hud.Over(Fight.Winner, foe, After, RingStars, _fresh, _belt, Series, _shotFor);
                        break;
                    default:
                        if (People == 2) _hud.Divide();
                        _hud.Bout(Fight, foe, _barsIn);
                        _hud.Teach(_teaches, _teachIn, _shotFor);
                        if (!Waiting) _hud.Word();
                        break;
                }
                if (People == 1) _hud.StepIn(-1, _stepIn[0]);
                else for (int i = 0; i < 2; i++) _hud.StepIn(Now == Shot.Versus && Players[0].Away && Players[1].Away ? -1 : i, _stepIn[i]);
                _hud.Flash(_flash);
                _hud.Draw(GUI.matrix);
            }
            if (_details && Fight != null) Details(w);
        }

        int RingStars => (_stars & 1) + (_stars >> 1 & 1) + (_stars >> 2 & 1);

        void Details(float w)
        {
            _text ??= new GUIStyle(GUI.skin.label) { fontSize = 20, richText = true, normal = { textColor = Color.white } };
            for (int k = 0; k < People; k++)
            {
                var me = Fight.Fighters[k];
                var i = me.Input;
                string Glove(Glove g) =>
                    $"{(me.Input.Held(g.Side).y >= RingRules.FreeFaceFrom ? "face" : "body")}   {g.State}{(me.StunLeft > 0f ? " (hit)" : "")}   {(g.Strength > 0f ? $"{g.Kind} {g.Strength:0.0}" : "")}";
                Label(new Rect(40 + k * w * 0.5f, 170, 900, 230),
                    $"<b>{Players[k].Source}</b>{(Autoplay ? "  (P)" : "")}  {Players[k].CameraPunches} punches\n" +
                    $"lean {me.Lean:+0.00;-0.00} m   down {me.Down:0.00} m   turn {me.Turn:0}   combo {me.Combo} ({me.ComboShare(-me.ComboHand):0.0})\n" +
                    $"L held ({i.LeftHeld.x:+0.00;-0.00}, {i.LeftHeld.y:+0.00;-0.00})  {Glove(me.Left)}\n" +
                    $"R held ({i.RightHeld.x:+0.00;-0.00}, {i.RightHeld.y:+0.00;-0.00})  {Glove(me.Right)}" + (Cpu != null ? $"\ncpu: {Cpu.Mode}, {Cpu.Shape}" : ""), 20);
            }
            if (People == 1) Label(new Rect(w - 760, 170, 720, 360), string.Join("\n", _log), 15);
        }

        void Label(Rect r, string text, int size)
        {
            _text.alignment = TextAnchor.UpperLeft;
            _text.fontSize = size;
            GUI.Label(r, text, _text);
        }
    }
}
