using System;
using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Joint = MoveIt.Motion.Joint;
using Random = UnityEngine.Random;

namespace MoveIt.Games.Volley
{
    /// <summary>
    /// Volejboll!: beach volleyball, two against two, for one or two people (the rules, 2026-11-07/08, are <see cref="VolleyMatch"/>; how it looks, moves and sounds was made
    /// anew on 2026-12-25). Both hands together low receive a ball, both hands up set it for the other one, one hand hits it over; as their hitter jumps one chooses: both hands
    /// up block a smash, low receives a tip. The people run to the ball by themselves, and the arms of the one it comes to are the player's own (<see cref="VolleyArms"/>).
    /// <list type="bullet">
    /// <item><b>The screen</b> (<see cref="VolleyHud"/>): the title over a match that plays itself, with who plays, what and how hard (<see cref="VolleyMenu"/>); in a match two
    /// score tiles; a small white person shows a move until one has made it (<see cref="Learnt"/>), again after two misses.</item>
    /// <item><b>Two players</b> (<see cref="PlayerSlots"/>: player 1 on the left): together one each, or against each other on the two halves of the screen.</item>
    /// <item>Without a camera: ↓ = receive, ↑ = set / block, space / OK = hit.</item>
    /// </list>
    /// </summary>
    public sealed class VolleyGame : MonoBehaviour
    {
        public enum Phase { Waiting, Intro, Playing, MatchEnd, Bracket, Results }

        [SerializeField] VolleyKit kit = new VolleyKit();
        [SerializeField, Tooltip("Points to win a match (two clear, at most this + 3).")] int pointsToWin = 7;

        /// <summary>It plays itself (PerfLab autoplay=1, tests).</summary>
        public static bool Autoplay;
        const float IntroSeconds = 3.2f, MatchEndSeconds = 3.6f;
        const string CupsKey = "volley.cups";
        public const float JoinWait = 4f;

        public Phase Current { get; private set; }
        public VolleyMatch Match => _match;
        public VolleyMode Mode { get; private set; } = VolleyMode.Solo;
        public VolleyFormat Format { get; private set; }
        public VolleyDifficulty Difficulty { get; private set; }
        public VolleyTournament Tournament => Format == VolleyFormat.Tournament ? _tournament : null;
        public VolleyMenu Menu => _menu;
        public VolleyMode NextMode { get => _menu.Mode; set => _menu.Mode = value; }
        public PlayerSlots Slots => _slots;
        /// <summary>Practice (tests): no score, the computer returns everything and times the player's balls to <see cref="PracticeContact"/>.</summary>
        public bool Practice { get; set; }
        public Func<int, double, double> PracticeContact { get; set; }
        public Func<int, Attack> PracticeAttack { get; set; }
        public int FirstServer { get; set; }
        public event Action<VolleyEvent> MatchEvents;
        /// <summary>Every move the camera saw while playing, with the player and its match time (tests).</summary>
        public event Action<int, MoveEvent, double> MovesSeen;
        public int GlitchesIgnored => _humans[0].Moves.Ignored + _humans[1].Moves.Ignored;
        public IReadOnlyList<VolleyPlayerView> Views => _views;
        public Camera SplitCamera => _second != null && _second.Camera.enabled ? _second.Camera : null;
        public VolleyStage Stage => _stage;
        public VolleyFx Fx => _fx;
        public VolleySounds Sounds => _sounds;
        public VolleyCamera View => _first;
        /// <summary>How the match's clock runs just now (a held moment at a hard hit).</summary>
        public float Held { get; private set; } = 1f;

        /// <summary>How often each move was made well: shown on the screen until twice (the defence three times).</summary>
        sealed class Learnt
        {
            public int Bump, Set, Hit, Defence, MissedBump, MissedSet, MissedHit, MissedDefence;
            public bool Shows(Move m) => m switch { Move.Bump => Bump < 2 || MissedBump >= 2, Move.Set => Set < 2 || MissedSet >= 2, _ => Hit < 2 || MissedHit >= 2 };
            public bool ShowsDefence => Defence < 3 || MissedDefence >= 2;
        }

        /// <summary>One player's input.</summary>
        sealed class Human
        {
            public readonly VolleyMoves Moves = new VolleyMoves();
            public readonly List<MoveEvent> Seen = new List<MoveEvent>();
            public readonly VolleyArms Arms = new VolleyArms();
            public Learnt Learnt = new Learnt();
            public double LastSample;
            public Body Body;
            /// <summary>The one of their two they're moving now.</summary>
            public int Active;
            public Move Hint;
            public float HintAge = -1f, ChoiceAge = -1f;
        }
        readonly Human[] _humans = { new Human(), new Human() };

        BodyInput _input;
        MotionDebugOverlay _mirror;
        bool _mirrorWasVisible;
        VolleyMatch _match;
        VolleyStage _stage;
        VolleyBall _ball;
        VolleyFx _fx;
        VolleyHud _hud;
        VolleySounds _sounds;
        VolleyCamera _first, _second;
        readonly VolleyPlayerView[] _views = new VolleyPlayerView[4];
        readonly string[] _viewLooks = new string[4];
        readonly VolleyMenu _menu = new VolleyMenu();
        readonly VolleyPilot[] _pilots = { new VolleyPilot(0, 11), new VolleyPilot(1, 23) };
        VolleyTournament _tournament;
        float _phaseTime, _hold, _holdAt = 1f, _bangAge = -1f, _crowd, _busyAt, _stepAt;
        bool _paused, _smash, _lab;
        int _longestRally, _people = 1;
        readonly PlayerSlots _slots = new PlayerSlots { Area = Area };
        float _readySince = -1f;
        Vector3 _winners;
        Transform _world;
        // keys without a camera: the pose a key holds (until when)
        Move _keyPose;
        float _keyPoseUntil;

        /// <summary>The knees in the picture (the receive is low), room for an arm swung out and above the head.</summary>
        static readonly PlayArea Area = new PlayArea(BodyPart.Knees, side: 0.3f, above: 0.3f);

        // ---------------------------------------------------------------- it opens and closes

        void Start()
        {
            useGUILayout = false;
            _input = BodyInput.Instance != null ? BodyInput.Instance : FindAnyObjectByType<BodyInput>();
            PlayerGate.Use(_input, Area);
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null) { _mirrorWasVisible = _mirror.Visible; _mirror.Visible = false; }     // (the player's own arms are the mirror)
            _menu.Load();
            _lab = PerfSwitches.Get("autoplay") == "1";
            if (_lab) Autoplay = true;
            switch (PerfSwitches.Get("mode"))      // (for this visit only)
            {
                case "versus": _menu.Mode = VolleyMode.Versus; break;
                case "together": _menu.Mode = VolleyMode.Together; break;
                case "solo": _menu.Mode = VolleyMode.Solo; break;
            }
            var camera = Camera.main;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = 0.12f;
            camera.farClipPlane = 900f;
            _first = new VolleyCamera(camera) { Team = 0 };
            _world = new GameObject("World").transform;
            _stage = new VolleyStage(kit, _world);
            _ball = new VolleyBall(kit, _world);
            _fx = new VolleyFx(_world, kit.effects);
            _hud = new VolleyHud(kit.ui);
            _sounds = new VolleySounds(gameObject);
            _busyAt = Time.unscaledTime;
            Difficulty = _menu.Difficulty;
            if (_lab) StartRun(_menu.Mode);
            else ToTitle();
        }

        void OnDestroy()
        {
            if (_lab) Autoplay = false;
            BoxGraphics.FpsSetElsewhere = false;
            BoxGraphics.SetSplit(false);
            AndroidMotionService.SetFocus(0);
            if (_people > 1) AndroidMotionService.SetPeople(1);
            foreach (var v in _views) v?.Destroy();
            _stage?.Destroy();
            _ball?.Destroy();
            _fx?.Destroy();
            _hud?.Dispose();
            if (_mirror != null) _mirror.Visible = _mirrorWasVisible;
        }

        static string CupKey(VolleyMode mode, VolleyDifficulty d) => $"{CupsKey}{(mode == VolleyMode.Together ? "2" : "")}.{(int)d}";

        /// <summary>The title: a match that plays itself goes on behind it.</summary>
        void ToTitle()
        {
            _tournament = null;
            Mode = VolleyMode.Solo;
            Format = VolleyFormat.Match;
            _stage.Hour(VolleyHour.Day);
            NewMatch(VolleyLevel.For(VolleyDifficulty.Easy, 1, Random.Range(0, VolleyLevel.Pairs)));
            _hud.Fade(0.35f);
            SetPhase(Phase.Waiting);
            GameAudio.PlayMusic("volley");
        }

        void NewMatch(VolleyLevel level)
        {
            if (_match != null) _match.Events -= OnMatchEvent;
            _match = new VolleyMatch(level, pointsToWin, Random.Range(0, 1 << 30), FirstServer, Mode)
            {
                Practice = Practice && Mode == VolleyMode.Solo, PracticeContact = PracticeContact, PracticeAttack = PracticeAttack,
            };
            _match.Events += OnMatchEvent;
            _match.Begin();
            var looks = VolleyLooks.Of(Mode, level.Opponent);
            float began = Time.realtimeSinceStartup;
            int made = 0;
            for (int i = 0; i < 4; i++)
            {
                if (_views[i] != null && _viewLooks[i] == looks[i].Key) continue;
                _views[i]?.Destroy();
                _views[i] = new VolleyPlayerView(kit, looks[i], _world);
                _viewLooks[i] = looks[i].Key;
                made++;
            }
            if (made > 0) Debug.Log($"[Volley] {made} players made in {(Time.realtimeSinceStartup - began) * 1000f:0} ms");
            Detail();
            foreach (var h in _humans) { h.Moves.Reset(); h.HintAge = h.ChoiceAge = -1f; h.Active = 0; }
            _fx.Clear();
            _hold = 0f;
        }

        /// <summary>Seen from near by, a person's whole model; the far side's plainer one while they play, everybody's on two halves.</summary>
        void Detail()
        {
            for (int i = 0; i < 4; i++)
                if (_views[i] != null) _views[i].Low = Current is Phase.Waiting or Phase.Playing && (Mode == VolleyMode.Versus || i >= 2);
        }

        void SetPhase(Phase phase)
        {
            Current = phase;
            Detail();
            _phaseTime = 0f;
            if (phase is Phase.Waiting or Phase.Results or Phase.Bracket) _slots.ClearReady();
            _readySince = -1f;
            Halves();
            if (phase != Phase.Results) Debug.Log($"[Volley] {phase}");
            else
            {
                var t = Tournament;
                string how = t != null ? (t.Won ? "won the tournament" : $"out in round {t.Round + 1}")
                    : Mode == VolleyMode.Versus ? $"player {_match.Score.Winner + 1} won" : _match.Score.Winner == 0 ? "won" : "lost";
                Debug.Log($"[Volley] Results {Mode} {Format} {Difficulty}: {how}, longest rally {_longestRally}");
            }
        }

        bool Split => Mode == VolleyMode.Versus && Current is Phase.Intro or Phase.Playing && Mode == VolleyMode.Versus;

        /// <summary>Two against each other: a half of the screen each, player 1's on the left where they stand.</summary>
        void Halves()
        {
            bool split = Split;
            if (split && _second == null)
            {
                var go = new GameObject("Second Camera");
                go.transform.SetParent(transform, false);
                var c = go.AddComponent<Camera>();
                c.CopyFrom(_first.Camera);
                c.depth = _first.Camera.depth + 1f;
                c.rect = new Rect(0.5f, 0f, 0.5f, 1f);
                _second = new VolleyCamera(c) { Team = 1 };
            }
            if (_second != null) _second.Camera.enabled = split;
            _first.Camera.rect = split ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0f, 0f, 1f, 1f);
            BoxGraphics.SetSplit(split);
        }

        // ---------------------------------------------------------------- each frame

        void Update()
        {
            KeepPace();
            if (GameNavigation.HandleCommonKeys(Current is not (Phase.Waiting or Phase.Results))) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            _phaseTime += dt;
            var tracker = MotionSystem.Instance != null ? MotionSystem.Instance.Tracker : null;
            _slots.Locked = Current is Phase.Intro or Phase.Playing or Phase.MatchEnd or Phase.Bracket && Mode != VolleyMode.Solo;
            if (tracker != null) _slots.Update(tracker.Bodies);
            AskForPeople();
            if (Current == Phase.Playing && !Autoplay) HandleKeys();
            ReadBodies(dt);

            // a held moment at a hard hit
            _hold -= dt;
            Held = Mathf.MoveTowards(Held, _hold > 0f ? _holdAt : 1f, dt * (_hold > 0f ? 60f : 14f));
            float step = dt * Held;

            switch (Current)
            {
                case Phase.Waiting:
                    Play(step, true);
                    if (_match.Phase == VolleyPhase.Over) NewMatch(VolleyLevel.For(VolleyDifficulty.Easy, 1, Random.Range(0, VolleyLevel.Pairs)));
                    if (HandleMenu()) break;
                    if (ReadyToGo(_menu.Mode, true, out bool alone)) StartRun(alone ? VolleyMode.Solo : _menu.Mode);
                    break;
                case Phase.Intro:
                    if (Split && _phaseTime >= VolleyCamera.HalvesSeconds && _phaseTime - dt < VolleyCamera.HalvesSeconds)
                    {
                        _hud.Fade(0.25f);
                        foreach (var v in _views) v.Cut();
                    }
                    if (_phaseTime >= IntroSeconds) { _sounds.Play("whistle"); SetPhase(Phase.Playing); }
                    break;
                case Phase.Playing:
                    _paused = !Autoplay && (Mode == VolleyMode.Solo ? !UsingKeys && PlayerGate.ShouldPause(_input) : TwoPlayersPaused());
                    if (!_paused) Play(step, Autoplay);
                    if (_match.Phase == VolleyPhase.Over) EndMatch();
                    break;
                case Phase.MatchEnd:
                    _match.Step(step);
                    if (_phaseTime >= MatchEndSeconds) SetPhase(_tournament != null && !_tournament.Over ? Phase.Bracket : Phase.Results);
                    break;
                case Phase.Bracket:
                    if (_phaseTime > 1.5f && ReadyToGo(Mode, false, out _)) StartMatch(_tournament.Level);
                    break;
                case Phase.Results:
                    _match.Step(step);
                    if (_phaseTime < 1.5f) break;
                    if (_lab && _phaseTime > 4f) { StartRun(Mode); break; }
                    if (RemoteInput.Up || RemoteInput.Down || RemoteInput.Left || RemoteInput.Right) { _sounds.Play("pick"); ToTitle(); break; }
                    if (ReadyToGo(Mode, true, out bool again)) StartRun(again ? VolleyMode.Solo : Mode);
                    break;
            }
            bool still = Current == Phase.Playing && _paused;
            Show(still ? 0f : step, still ? 0f : dt);
            _hud.Step(dt);
            _sounds.Level = Current == Phase.Waiting ? 0.4f : 1f;
            _crowd = Mathf.MoveTowards(_crowd, _match.Phase == VolleyPhase.Rally ? Mathf.Clamp01(0.45f + 0.06f * _match.Crossings) : 0.55f, dt * 0.5f);
            _sounds.Step(dt, _crowd);
        }

        void Play(float step, bool pilots)
        {
            if (pilots) for (int k = 0; k < _match.Humans; k++) _pilots[k].Step(_match);
            _match.Step(step);
        }

        void Hold(float seconds, float at) { _hold = Mathf.Max(_hold, seconds); _holdAt = at; }

        /// <summary>On the box: 60 while somebody plays (the arms follow closer), 30 on the quiet screens and for two halves, 10 with nobody there for half a minute.</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            float now = Time.unscaledTime;
            bool somebody = MotionSystem.Instance != null && MotionSystem.Instance.ActiveBody is { IsTracking: true };
            if (somebody || Keyboard.current != null && Keyboard.current.anyKey.isPressed || RemoteInput.Confirm || Autoplay) _busyAt = now;
            bool quick = Current is Phase.Playing or Phase.Intro && !Split && now - _busyAt < 10f;
            int fps = now - _busyAt > 30f ? 10 : quick ? 60 : 30;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        bool UsingKeys => Mode == VolleyMode.Solo && (_input == null || _input.UsingKeyboard || PlayerGate.State(_input) == GateState.NoService);
        bool HasCamera => PlayerGate.State(_input) != GateState.NoService;

        /// <summary>The box's pose AI: two people while two play or a two-player game is chosen (taking turns on its NPU), else one.</summary>
        void AskForPeople()
        {
            bool one = (Current == Phase.Waiting ? _menu.Mode : Mode) == VolleyMode.Solo;
            _people = one ? 1 : 2;
            if (one)
            {
                var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
                AndroidMotionService.SetPeople(1, keep: body != null ? body.ServiceTrack : 0);
            }
            else AndroidMotionService.SetPeople(2, BoxGraphics.Current.TwoPlayerRuns);
        }

        bool HandleMenu()
        {
            bool up = RemoteInput.Up, down = RemoteInput.Down, left = RemoteInput.Left, right = RemoteInput.Right;
            if (!(up || down || left || right)) return false;
            if (_menu.Handle(up, down, left, right, HasCamera, out bool moved))
            {
                _sounds.Level = 1f;
                _sounds.Play("pick", 1f, 1.2f);
                _readySince = -1f;
                _slots.ClearReady();
            }
            else if (moved) { _sounds.Level = 1f; _sounds.Play("pick", 0.8f); }
            if (_input != null && HasCamera) _input.PreferBody();
            return true;
        }

        bool ReadyToGo(VolleyMode mode, bool allowAlone, out bool alone)
        {
            alone = false;
            if (mode == VolleyMode.Solo)
            {
                _readySince = -1f;
                _slots.ClearReady();
                return (_input != null && PlayerGate.StartPressed(_input)) || RemoteInput.Confirm;
            }
            if ((_slots[0].Ready && _slots[1].Ready) || (RemoteInput.Confirm && _slots.BothCanPlay)) return true;
            int ready = _slots[0].Ready ? 0 : _slots[1].Ready ? 1 : -1;
            if (!allowAlone || ready < 0 || _slots.Present >= 2)
            {
                _readySince = -1f;
                return false;
            }
            if (_readySince < 0f) _readySince = Time.time;
            if (Time.time - _readySince < JoinWait) return false;
            MotionSystem.Instance?.Tracker.SetActive(_slots[ready].Body);
            alone = true;
            return true;
        }

        /// <summary>What hands up (or OK) does on the screen showing (tests).</summary>
        public void Continue()
        {
            switch (Current)
            {
                case Phase.Waiting: StartRun(_menu.Mode); break;
                case Phase.Bracket: StartMatch(_tournament.Level); break;
                case Phase.Results: StartRun(Mode); break;
            }
        }

        void StartRun(VolleyMode mode)
        {
            Mode = mode;
            Format = _lab ? VolleyFormat.Match : _menu.FormatFor(mode);
            Difficulty = _menu.Difficulty;
            if (_input != null && HasCamera) _input.PreferBody();
            _longestRally = 0;
            _readySince = -1f;
            _slots.ClearReady();
            foreach (var h in _humans) { h.Moves.Reset(); h.Learnt = new Learnt(); }
            _tournament = Format == VolleyFormat.Tournament ? new VolleyTournament(Difficulty, Random.Range(0, 1 << 30), pointsToWin) : null;
            GameAudio.StopMusic(1.2f);
            _sounds.Level = 1f;
            _sounds.Play("choose");
            StartMatch(_tournament != null ? _tournament.Level : mode == VolleyMode.Versus ? VolleyLevel.Versus() : VolleyLevel.For(Difficulty, 1, Random.Range(0, VolleyLevel.Pairs)));
        }

        void StartMatch(VolleyLevel level)
        {
            GameAudio.StopMusic(1.2f);
            NewMatch(level);
            Debug.Log($"[Volley] {(Tournament != null ? $"Round {_tournament.Round + 1}" : "Match")} {Mode} {Difficulty} (strength {level.Strength:0.0})" +
                      $"{(Mode == VolleyMode.Versus ? "" : $" vs {level.TeamName}")}{(Practice ? " (practice)" : "")}");
            _stage.Hour(Tournament == null ? VolleyHour.Day : _tournament.Round switch { 0 => VolleyHour.Morning, 1 => VolleyHour.Golden, _ => VolleyHour.Sunset });
            if (Mode == VolleyMode.Solo)
            {
                if (_input != null && _input.Gestures != null) _input.Gestures.Recenter();
            }
            else _slots.Recenter();
            _hud.Fade(0.3f);
            _hud.NoWord();
            SetPhase(Phase.Intro);
        }

        void EndMatch()
        {
            _longestRally = Mathf.Max(_longestRally, _match.LongestRally);
            int winner = Mathf.Max(0, _match.Score.Winner);
            bool won = winner == 0;
            var t = Tournament;
            if (t != null && !Practice)
            {
                t.Record(won, _match.Score.Points(0), _match.Score.Points(1));
                if (t.Won && !Autoplay)
                {
                    string key = CupKey(Mode, Difficulty);
                    PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
                    PlayerPrefs.Save();
                }
            }
            GameAudio.Jingle(won || Mode == VolleyMode.Versus ? "jingle_win" : "jingle_gameover");
            // whoever has won, beside each other before the net, seen from there
            for (int k = 0; k < 2; k++)
            {
                var p = _match.Players[winner * 2 + k];
                _views[p.Index].Cut();
                p.Position = p.Target = VolleyMatch.Spot(winner, k == 0 ? -0.62f : 0.62f, 7.4f);
                p.Velocity = Vector2.zero;
                p.Mood = 1;
            }
            _winners = VolleyStage.At(VolleyMatch.Spot(winner, 0f, 7.4f));
            _stage.Cheer(1f, 5f);
            if (won || Mode == VolleyMode.Versus) _fx.Confetti(_winners + new Vector3(0f, 1.6f, 0f), 2.6f, t != null && t.Won ? 170 : 90);
            _hud.Fade(0.3f);
            _hud.NoWord();
            for (int k = 0; k < _match.Humans; k++)
            {
                var s = _match.Stats[k];
                Debug.Log($"[Volley] {Mode}: player {k + 1} bumps {s.Bumps}, sets {s.Sets}, spikes {s.Spikes} ({s.Perfect} perfect), pushes {s.Pushes}, serves {s.Serves} ({s.Aces} aces), missed {s.Missed}, " +
                          $"wrong {s.Wrong}, out of reach {s.OutOfReach}; blocks {s.Blocks}, tips dug {s.TipsDug}, beaten by tips {s.Beaten}, smashes received low {s.TooHard}, not blocked {s.Unblocked}");
            }
            Debug.Log($"[Volley] Match {(Mode == VolleyMode.Versus ? $"won by player {winner + 1}" : won ? "won" : "lost")} {_match.Score.Points(0)}-{_match.Score.Points(1)}, longest rally {_match.LongestRally}" +
                      (t != null ? $"; tournament: {(t.Won ? "won" : t.Out ? "out" : $"next round {t.Round + 1} vs {t.NameOf(t.Opponent)}")}" : ""));
            SetPhase(Phase.MatchEnd);
        }

        bool TwoPlayersPaused()
        {
            for (int k = 0; k < 2; k++) if (!_slots[k].SeenWithin(0.6f) || !_slots[k].Calibrated) return true;
            return false;
        }

        // ---------------------------------------------------------------- what the player does

        /// <summary>Keys and the remote without a camera; a pose key holds the pose a moment (a remote's press is short).</summary>
        void HandleKeys()
        {
            if (_paused || !UsingKeys) return;
            var kb = Keyboard.current;
            if (RemoteInput.Down || (kb != null && kb.bKey.wasPressedThisFrame)) Key(Move.Bump);
            if (RemoteInput.Up || (kb != null && kb.vKey.wasPressedThisFrame)) Key(Move.Set);
            bool held = kb != null && (kb.downArrowKey.isPressed && _keyPose == Move.Bump || kb.upArrowKey.isPressed && _keyPose == Move.Set);
            if (_keyPose != Move.None && (Time.time < _keyPoseUntil || held)) _match.See(0, _keyPose, _match.Time);
            if (RemoteInput.Confirm)
            {
                _match.See(0, Move.Hit, _match.Time, 7f, new Vector2(0.2f, -1f).normalized);
                _sounds.Play("swing", 0.8f);
            }
            _match.SawUntil(0, _match.Time);

            void Key(Move pose)
            {
                _keyPose = pose;
                _keyPoseUntil = Time.time + 0.6f;
            }
        }

        Body BodyOf(int slot) => Mode == VolleyMode.Solo
            ? (slot == 0 && MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null)
            : _slots[slot].Body;

        void ReadBodies(float dt)
        {
            bool waiting = Current is Phase.Waiting or Phase.Results;
            int players = waiting ? (_slots.Present == 2 ? 2 : 1) : _match.Humans;
            for (int k = 0; k < players; k++)
            {
                var body = waiting && _slots.Present == 2 ? _slots[k].Body : BodyOf(k);
                ReadBody(k, body);
                _humans[k].Arms.Read(body);
            }
            for (int k = 0; k < 2; k++) _humans[k].Arms.Step(dt);
        }

        /// <summary>
        /// A new camera sample of player <paramref name="slot"/>: the moves reader takes the wrists (raw, relative to the shoulders seen in the same frame; it filters the pose
        /// model's glitches itself), and what it saw goes to the rules with the match time the camera saw it, then how far the camera has told everything.
        /// </summary>
        void ReadBody(int slot, Body body)
        {
            var h = _humans[slot];
            if (body != h.Body)
            {
                h.Body = body;
                h.Moves.Reset();
                h.Arms.Reset();
                h.LastSample = 0;
            }
            if (body == null || !body.IsTracking || body.SampleTime == h.LastSample) return;
            h.LastSample = body.SampleTime;
            var raw = body.Raw;
            var shoulders = ((Vector2)raw[(int)Joint.LeftShoulder] + (Vector2)raw[(int)Joint.RightShoulder]) * 0.5f;
            h.Seen.Clear();
            h.Moves.Update(body.SampleTime, shoulders, body.FastTorsoLength, raw[(int)Joint.LeftWrist], body.Visibility[(int)Joint.LeftWrist],
                           raw[(int)Joint.RightWrist], body.Visibility[(int)Joint.RightWrist], h.Seen);
            bool playing = Current == Phase.Playing && !_paused && !UsingKeys && !Autoplay && slot < _match.Humans;
            if (!playing) return;
            double nowUnix = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            double age = Math.Max(0.0, Math.Min(_match.HitLag, nowUnix - body.SampleTime));
            double at = _match.Time - age;   // the match time of this sample
            foreach (var e in h.Seen)
            {
                double t = at - (body.SampleTime - e.Time);
                _match.See(slot, e.Move, t, e.Speed, e.Direction, e.RightHand);
                MovesSeen?.Invoke(slot, e, t);
                if (e.Move == Move.Hit)
                    Debug.Log($"[Volley] Hit{(Mode == VolleyMode.Solo ? "" : $" by player {slot + 1}")} {(e.RightHand ? "right" : "left")} {e.Speed:0.0} torso/s dir ({e.Direction.x:0.0}, {e.Direction.y:0.0}), seen {age * 1000:0} ms ago");
            }
            if (!double.IsNegativeInfinity(h.Moves.Settled)) _match.SawUntil(slot, at - (body.SampleTime - h.Moves.Settled));
        }

        // ---------------------------------------------------------------- what happens in the match

        void OnMatchEvent(VolleyEvent e)
        {
            MatchEvents?.Invoke(e);
            var who = e.Player >= 0 ? _match.Players[e.Player] : null;
            int owner = who != null && !Autoplay && Current == Phase.Playing ? who.Controller : -1;
            var learnt = owner >= 0 ? _humans[owner].Learnt : null;
            var at = VolleyStage.At(e.Position);
            switch (e.Kind)
            {
                case VolleyEventKind.Touch:
                    OnTouch(e, who, learnt, at);
                    break;
                case VolleyEventKind.Land:
                {
                    var v = _match.BallVelocity;
                    float speed = v.magnitude;
                    _sounds.Play("sand", Mathf.Clamp(0.45f + speed * 0.045f, 0.45f, 1f));
                    _fx.Land(at, new Vector3(v.x * VolleyStage.Wide, v.y, v.z * VolleyStage.Long));
                    _fx.Streak(0f, Color.white);
                    if (_smash) _first.Shake(0.5f);
                    if (!e.In && Current == Phase.Playing) _hud.Word(VolleySheet.WordOut, 1.15f);
                    break;
                }
                case VolleyEventKind.Net:
                    _sounds.Play("net");
                    _stage.HitNet(at, Mathf.Clamp01(_match.LastPower + 0.3f));
                    _ball.Press(Vector3.forward, 0.3f);
                    _fx.Streak(0f, Color.white);
                    if (Current == Phase.Playing) _hud.Word(VolleySheet.WordNet, 1.15f);
                    break;
                case VolleyEventKind.Missed:
                    if (learnt == null) break;
                    if (e.Attack == Attack.Smash) learnt.MissedDefence++;
                    else if (e.Number == 1) learnt.MissedBump++;
                    else if (e.Number == 2) learnt.MissedSet++;
                    else learnt.MissedHit++;
                    break;
                case VolleyEventKind.Defence:
                    if (learnt != null) { if (e.Correct) { learnt.Defence++; learnt.MissedDefence = 0; } else learnt.MissedDefence++; }
                    if (Current == Phase.Playing)
                        Debug.Log($"[Volley] Defence{(Mode == VolleyMode.Solo ? "" : $" of player {(who != null ? who.Controller + 1 : 0)}")}: {e.Attack} met with {e.Choice} ({(e.Correct ? "right" : "wrong")}), block rate {_match.BlockRate:0.00}");
                    break;
                case VolleyEventKind.Dive:
                case VolleyEventKind.OutOfReach:
                    _sounds.Play("ooh", 0.7f);
                    break;
                case VolleyEventKind.Point:
                    OnPoint(e);
                    break;
            }
        }

        void OnTouch(VolleyEvent e, VolleyPlayer who, Learnt learnt, Vector3 at)
        {
            var way = _match.BallVelocity;
            _smash = false;
            float hard = e.Touch switch { Touch.Spike => Mathf.Lerp(0.55f, 1f, e.Power), Touch.Block => 0.9f, Touch.Serve => 0.5f, Touch.Set => 0.1f, _ => 0.22f };
            _ball.Press(e.Touch is Touch.Set or Touch.Bump ? Vector3.up : way, hard);
            _fx.Streak(0f, Color.white);
            switch (e.Touch)
            {
                case Touch.Bump:
                    _sounds.Play("bump", e.Late ? 1f : 0.9f);
                    if (learnt != null) { learnt.Bump++; learnt.MissedBump = 0; }
                    break;
                case Touch.Set:
                    _sounds.Play("set");
                    if (learnt != null) { learnt.Set++; learnt.MissedSet = 0; }
                    break;
                case Touch.Spike:
                {
                    bool big = e.Power > 0.5f;
                    _smash = big;
                    _sounds.Play(big ? "smash" : "smack", 0.75f + 0.25f * e.Power, Mathf.Lerp(1.08f, 0.94f, e.Power));
                    _fx.Touch(at, hard);
                    _fx.Streak(Mathf.InverseLerp(0.25f, 0.8f, e.Power), Color.white);
                    if (big) { Hold(e.Perfect ? 0.075f : 0.05f, 0.06f); Shake(e.Perfect ? 0.8f : 0.55f); }
                    if (learnt != null) { learnt.Hit++; learnt.MissedHit = 0; }
                    break;
                }
                case Touch.Serve:
                    _sounds.Play("smack", 0.7f, 1.06f);
                    if (learnt != null) { learnt.Hit++; learnt.MissedHit = 0; }
                    break;
                case Touch.Block:
                    _sounds.Play("block");
                    _fx.Touch(at, 0.75f);
                    Hold(0.09f, 0.05f);
                    Shake(0.9f);
                    _stage.Cheer(0.8f, 1.2f);
                    if (Current == Phase.Playing) _hud.Word(VolleySheet.WordBlock, 1.1f);
                    break;
                case Touch.Shank:
                    _sounds.Play("shank");
                    if (learnt != null) { if (e.Attack == Attack.Smash) learnt.MissedDefence++; else learnt.MissedBump++; }
                    break;
                default:
                    _sounds.Play("smack", 0.5f, 1.15f);
                    break;
            }
            if (Current != Phase.Playing) return;
            Debug.Log($"[Volley] {e.Touch} #{e.Number} by {(who != null && who.Controller >= 0 ? (Mode == VolleyMode.Solo ? "the player" : $"player {who.Controller + 1}") : "the computer")}{(e.Late ? " (late)" : "")} " +
                      $"power {e.Power:0.00}{(e.Perfect ? " perfect" : "")} at ({e.Position.x:0.0}, {e.Position.y:0.0}, {e.Position.z:0.0}), pace {_match.Pace:0.00}");
        }

        void Shake(float much) { _first.Shake(much); _second?.Shake(much); }

        void OnPoint(VolleyEvent e)
        {
            bool ours = e.Team == 0 || Mode == VolleyMode.Versus;
            _longestRally = Mathf.Max(_longestRally, _match.LongestRally);
            _stage.Point(e.Team);
            _stage.Cheer(ours ? 0.95f : 0.45f, ours ? 1.9f : 1.0f);
            _sounds.Play("whistle", 0.8f);
            _sounds.Play(ours ? "cheer" : "aww", ours ? 1f : 0.7f);
            if (_match.Crossings >= 6) _sounds.Play("clap", 0.9f);
            _hud.Scored(e.Team);
            if (Practice || Current != Phase.Playing) return;
            Debug.Log($"[Volley] Point to {(e.Team == 0 ? "us" : "them")} ({e.Reason}): {_match.Score.Points(0)}-{_match.Score.Points(1)}, rally {_match.Crossings}");
        }

        // ---------------------------------------------------------------- shown

        void Show(float step, float dt)
        {
            bool seen = Current is Phase.Playing or Phase.Waiting, over = Current is Phase.MatchEnd or Phase.Results or Phase.Bracket;
            var ball = _match.BallLive ? VolleyStage.At(_match.BallPosition) : _views[_match.Server.Index].Holds;
            var velocity = _match.BallVelocity;
            // whose arms the player moves: the one the ball comes to, else the one before their hitter, else the same as before
            for (int k = 0; k < _match.Humans; k++)
            {
                var h = _humans[k];
                var c = _match.Next;
                if (_match.Coming.Active && _match.Coming.Defender == k && _match.Coming.Blocker != null) h.Active = _match.Coming.Blocker.Index;
                else if (c.Active && c.Player != null && c.Player.Controller == k) h.Active = c.Player.Index;
                if (_match.Players[h.Active].Controller != k) h.Active = Mode == VolleyMode.Solo ? 0 : Mode == VolleyMode.Versus ? 2 * k : k;
            }
            bool rally = _match.Phase is VolleyPhase.Rally or VolleyPhase.Toss || _match.Phase == VolleyPhase.Serve && Current != Phase.Intro;
            for (int i = 0; i < 4; i++)
            {
                var p = _match.Players[i];
                var v = _views[i];
                int owner = p.Controller;
                var around = new VolleyPlayerView.Around
                {
                    Ball = over ? _first.Camera.transform.position + Vector3.up * 0.2f : ball, Rally = rally, Mate = _views[i ^ 1], Won = over, Behind = Current is Phase.Playing && (p.Team == 0 || Mode == VolleyMode.Versus),
                    Arms = Current == Phase.Playing && !Autoplay && !UsingKeys && owner >= 0 && _humans[owner].Active == i ? _humans[owner].Arms : null,
                    // before a match the others stand side by side, then run to their places (two halves: each pair in its own)
                    Stands = Current != Phase.Intro ? (Vector3?)null
                        : Split ? _phaseTime < VolleyCamera.HalvesSeconds ? new Vector3((i & 1) == 0 ? -0.50f : 0.50f, 0f, p.Team == 0 ? -3.1f : 3.1f) : (Vector3?)null
                        : p.Team == 1 && _phaseTime < VolleyCamera.PairSeconds ? new Vector3((i & 1) == 0 ? -0.62f : 0.62f, 0f, 3.3f) : (Vector3?)null,
                };
                v.Animate(p, _match.Time, step, around);
                if (step <= 0f || !seen && !over) continue;
                if (v.TookOff) { _fx.Kick(v.Feet, Vector3.zero, 0.7f); if (p.BlockAt >= 0 || p.Attack is Attack.Smash) _sounds.Play("swing", 0.5f); }
                if (v.Landed) { _fx.Kick(v.Feet, Vector3.zero, 0.8f); if (seen) _sounds.Play("step", 1f, 0.8f); }
                if (v.Slid) { _fx.Kick(v.Feet, new Vector3(0f, 0f, p.Team == 0 ? 1.5f : -1.5f), 2f); _sounds.Play("slide"); }
                if (v.Clapped.HasValue && Current != Phase.Bracket) { _sounds.Play("clap", 0.35f); _fx.Touch(v.Clapped.Value, 0.35f); }
                float speed = p.Velocity.magnitude;
                if (speed > 3.5f && Time.time > _stepAt && v.JumpHeight < 0.03f)
                {
                    _stepAt = Time.time + 0.11f;
                    _fx.Kick(v.Feet, new Vector3(-p.Velocity.x, 0f, -p.Velocity.y) * 0.12f, 0.25f);
                    _sounds.Play("step", 0.7f);
                }
            }
            if (!_match.BallLive) ball = _views[_match.Server.Index].Holds;     // (where its hands are now)
            bool there = seen || Current == Phase.Intro;
            _ball.Visible = there;
            _ball.Show(ball, new Vector3(velocity.x * VolleyStage.Wide, velocity.y, velocity.z * VolleyStage.Long), step, !_match.BallLive || _match.BallResting);

            var shot = Current switch { Phase.Waiting or Phase.Bracket => VolleyShot.Title, Phase.Intro => VolleyShot.Versus, Phase.Playing => VolleyShot.Play, _ => VolleyShot.Winner };
            float facing = Mathf.Max(0, _match.Score.Winner) == 0 ? 1f : -1f;
            _first.Step(shot, _match, ball, dt, _winners, facing, Split);
            if (_second != null && _second.Camera.enabled) _second.Step(shot, _match, ball, dt, _winners, facing, true);
            _stage.Step(dt, over ? _winners + Vector3.up : ball);
            _fx.Step(step, there ? ball : (Vector3?)null, _first.Camera);

            // what the small person shows
            for (int k = 0; k < 2; k++)
            {
                var h = _humans[k];
                var c = _match.Next;
                var t = _match.Coming;
                bool on = Current == Phase.Playing && !_paused && k < _match.Humans && !Autoplay;
                bool choice = on && t.Active && t.Defender == k && t.Kind != Attack.Free && h.Learnt.ShowsDefence;
                h.ChoiceAge = choice ? (h.ChoiceAge < 0f ? 0f : h.ChoiceAge + dt) : -1f;
                var wants = c.Number switch { 1 => Move.Bump, 2 => Move.Set, _ => Move.Hit };
                bool shows = on && !choice && !(t.Active && t.Defender == k) && c.Active && c.Player != null && c.Player.Controller == k && !c.Missed && h.Learnt.Shows(wants) && (c.Number != 0 || _match.Phase == VolleyPhase.Toss);
                if (!shows) h.HintAge = -1f;
                else if (h.HintAge < 0f || h.Hint != wants) { h.Hint = wants; h.HintAge = 0f; }
                else h.HintAge += dt;
            }
            var threat = _match.Coming;
            bool bang = Current == Phase.Playing && threat.Active && threat.Kind == Attack.Smash && _match.Level.ShowTell && _match.Time >= threat.TellAt;
            _bangAge = bang ? (_bangAge < 0f ? 0f : _bangAge + dt) : -1f;
        }

        /// <summary>A place in the world on the 1080 screen.</summary>
        Vector2 OnScreen(Vector3 world, Camera c)
        {
            var v = c.WorldToViewportPoint(world);
            float x = c.rect.x + v.x * c.rect.width, y = c.rect.y + v.y * c.rect.height;
            return v.z <= 0f ? new Vector2(-1000f, -1000f) : new Vector2(x * _hud.W, (1f - y) * 1080f);
        }

        static readonly VolleyPicture[] Us = { VolleySheet.FaceYou, VolleySheet.FaceMate }, Both = { VolleySheet.FaceYou, VolleySheet.FaceYou2 }, Second = { VolleySheet.FaceYou2, VolleySheet.FaceMate2 };
        VolleyPicture[] Ours => Mode == VolleyMode.Together ? Both : Us;

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || _hud == null) return;
            float w = GameHud.Begin();
            _hud.Begin(w);
            if (Split) _hud.Divide();
            Color ca = VolleyLooks.TeamColour(Mode, 0), cb = VolleyLooks.TeamColour(Mode, 1);
            var score = _match.Score;
            switch (Current)
            {
                case Phase.Waiting:
                    _hud.Title(_menu, HasCamera, PlayerPrefs.GetInt(CupKey(_menu.Mode, _menu.Difficulty), 0), _phaseTime);
                    Starts(_menu.Mode, w - 330f, w);
                    break;
                case Phase.Intro:
                    if (_phaseTime < 2.0f)
                    {
                        int o = _match.Level.Opponent;
                        _hud.Versus(Ours, Mode == VolleyMode.Versus ? Second : new[] { VolleySheet.Faces[2 * o], VolleySheet.Faces[2 * o + 1] }, Mode == VolleyMode.Versus ? (VolleyPicture?)null : VolleySheet.Pairs[o], ca, cb,
                                    Tournament != null ? VolleySheet.Rounds[Mathf.Clamp(_tournament.Round, 0, 2)] : (VolleyWord?)null, _phaseTime, 2.0f - _phaseTime);
                    }
                    break;
                case Phase.Playing:
                    if (!Practice) _hud.Score(score.Points(0), score.Points(1), ca, cb, _match.Phase is VolleyPhase.PointOver or VolleyPhase.Over ? -1 : _match.Server.Team, _phaseTime / 0.35f);
                    for (int k = 0; k < _match.Humans; k++)
                    {
                        float x = Mode == VolleyMode.Solo ? w * 0.5f : k == 0 ? w * 0.25f : w * 0.75f;
                        var h = _humans[k];
                        if (h.ChoiceAge >= 0f) _hud.Choice(x, h.ChoiceAge, _match.ShowsNow(k));
                        else if (h.HintAge >= 0f) _hud.Hint(h.Hint, x, h.HintAge, false);
                    }
                    if (_bangAge >= 0f && _match.Coming.Hitter != null)
                        _hud.Bang(OnScreen(_views[_match.Coming.Hitter.Index].Figure.HeadAt + Vector3.up * 0.52f, _match.Coming.Team == 0 && _second != null ? _second.Camera : _first.Camera), _bangAge);
                    if (_paused) Paused(w);
                    _hud.Words();
                    break;
                case Phase.MatchEnd:
                case Phase.Results:
                {
                    int winner = Mathf.Max(0, score.Winner);
                    bool cup = Tournament != null && _tournament.Won, two = Mode == VolleyMode.Together;
                    var word = Mode == VolleyMode.Versus ? (winner == 0 ? VolleySheet.WordWinsRed : VolleySheet.WordWinsYellow)
                        : cup ? (two ? VolleySheet.WordChampionTwo : VolleySheet.WordChampion)
                        : winner == 0 ? (two ? VolleySheet.WordWonTwo : VolleySheet.WordWon) : two ? VolleySheet.WordLostTwo : VolleySheet.WordLost;
                    _hud.Result(word, score.Points(0), score.Points(1), ca, cb, cup, Current == Phase.MatchEnd ? _phaseTime : 9f);
                    if (Current == Phase.Results && _phaseTime > 1f) Starts(Mode, w - 300f, w);
                    break;
                }
                case Phase.Bracket:
                    _hud.Bracket(_tournament, Ours, ca, _phaseTime);
                    if (_phaseTime > 1f) Starts(Mode, w - 230f, w);
                    break;
            }
            _hud.Draw(GUI.matrix);
        }

        /// <summary>Both hands up starts: a small person a player.</summary>
        void Starts(VolleyMode mode, float x, float w)
        {
            if (mode == VolleyMode.Solo)
            {
                var state = PlayerGate.State(_input);
                bool keys = state == GateState.NoService;
                _hud.Start(x, keys || state != GateState.NoPlayer, false, Color.white, 0, true);
                if (state == GateState.Placing)
                {
                    string hint = PlayerGate.PlacementHint(_input);
                    if (!string.IsNullOrEmpty(hint)) _hud.Say(hint, w * 0.5f, 1020f);
                }
                return;
            }
            Color[] colours = { VolleyLooks.Red, VolleyLooks.Yellow };
            int left = _readySince >= 0f ? Mathf.CeilToInt(JoinWait - (Time.time - _readySince)) : 0;
            float apart = Current == Phase.Bracket ? 0f : 250f;
            for (int k = 0; k < 2; k++)
            {
                var s = _slots[k];
                if (apart <= 0f) { _hud.Start(x, _slots.Present > 0, _slots[0].Ready && _slots[1].Ready, Color.white, 0, false); break; }
                _hud.Start(x - apart * 0.5f + apart * k, s.Present, s.Ready, colours[k], !s.Ready && _slots[1 - k].Ready ? left : 0, false);
            }
            if (_slots.TooClose) _hud.Say(VolleyStrings.StepApart, w * 0.5f, 1020f);
        }

        void Paused(float w)
        {
            if (Mode == VolleyMode.Solo)
            {
                _hud.StepIn(w * 0.5f);
                string hint = PlayerGate.PlacementHint(_input);
                if (!string.IsNullOrEmpty(hint) && _input.HasPlayer) _hud.Say(hint, w * 0.5f, 860f);
                return;
            }
            for (int k = 0; k < 2; k++)
                if (!_slots[k].SeenWithin(0.6f) || !_slots[k].Calibrated) _hud.StepIn(k == 0 ? w * 0.25f : w * 0.75f, 560f, 1f, true, w * 0.5f);
        }
    }
}
