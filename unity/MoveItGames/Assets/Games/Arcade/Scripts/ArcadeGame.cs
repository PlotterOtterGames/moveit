using System;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// Lunapark! (2026-11-09; reworked in 3D on 2026-11-22, the user: "a complete rework of the lunapark game ... very
    /// stylized graphics in 3D ... production ready ... godit should only be horizontal with the hitting, topi never
    /// falls, maybe replace it, muri is fine but the animation of the walls is wrong ... like arcade games of production
    /// ready systems ... designed for production"). A fair at the blue hour, all its bulbs lit, built as code (art/arcade:
    /// Tundu/Fair lights it at the vertices): six stalls in a row on the midway, the ferris wheel turning behind, the
    /// carousel, the big top, and the prize counter where the plush toys won sit. The player is their chibi, mirroring
    /// them.
    /// <list type="bullet">
    /// <item>The hall: the camera glides along the midway to the stall chosen (← → or a step to a side), the chibi walks
    /// there and waves with the player; ↑ ↓ reach the rows (one player or two; one game or a party of five); both hands
    /// up (or OK) plays. Past the last stall: the prize counter.</item>
    /// <item>A round: the camera swoops into the stall, a how-to card, a countdown, a minute (40 s in a party), the
    /// results (points, stars, tickets, a new best, a plush when the tickets reach one). Hands up again, an arrow back.</item>
    /// <item>The booths (rules engine-free, <see cref="MachineRules"/>; drawn by <see cref="BoothView"/>): Godit! (the
    /// whack-a-mole cabinet, a row of five holes), Fruta! (fruit slicing at the fruit stall), Muri! (hole in the wall: the
    /// walls come down a runway behind the chibi, a pool in front), Kap! (sweets in a basket), Zogu! (flap to fly over
    /// the fair), Koshi! (the basketball machine, replacing Topi!).</item>
    /// </list>
    /// </summary>
    public sealed partial class ArcadeGame : MonoBehaviour
    {
        public enum Phase { Hall, HowTo, Countdown, Playing, RoundEnd, PartyEnd }

        [Header("Scene")]
        [SerializeField] Camera cam;
        [SerializeField] Light sun;
        [SerializeField] ArcadeWorld world;
        [SerializeField] ArcadeKit art = new ArcadeKit();

        [Header("Flow")]
        [SerializeField] float roundSeconds = 60f;
        [SerializeField] float howToSeconds = 4.5f;
        [SerializeField] float countdownSeconds = 3f;

        public Phase Current { get; private set; } = Phase.Hall;
        /// <summary>The stall chosen in the hall (0..5 the booths, 6 the prize counter).</summary>
        public int Selected { get; private set; }
        public bool TwoPlayers { get; set; }
        public bool PartyMode { get; set; }
        public Machine Playing { get; private set; }
        public int RoundPlayers { get; private set; } = 1;
        public MachineRules Rules => _view?.Rules;
        public BoothView View => _view;
        public ArcadeParty Party { get; private set; }
        public ArcadeProgress Progress { get; private set; } = new ArcadeProgress();
        public RoundReward LastReward { get; private set; }
        public int[] LastScores { get; private set; } = new int[2];
        public int LastRoundWinner { get; private set; } = -1;
        public ArcadeStage Stage => _stage;
        public PlayerSlots Slots => _slots;
        public ArcadeWorld World => world;
        public Camera Cam => cam;
        /// <summary>Tests: skip the how-to card.</summary>
        public bool SkipHowTo { get; set; }
        /// <summary>Tests: the rounds' seed (null = a new one every round).</summary>
        public int? Seed { get; set; }
        /// <summary>Every booth event as it happens (tests, logs).</summary>
        public event Action<ArcadeEvent> Events;

        const string ProgressKey = "arcade.progress", SelectedKey = "arcade.selected", PlayersKey = "arcade.players", PartyKey = "arcade.party";
        const float JoinWait = 4f;
        static readonly PlayArea HallArea = new PlayArea(BodyPart.Hips, side: 0.7f);
        static readonly PlayArea TwoArea = new PlayArea(BodyPart.Hips, side: 0.5f);

        ArcadeFx _fx;
        readonly ArcadeStage _stage = new ArcadeStage();
        BoothView _view;
        BodyInput _input;
        MotionDebugOverlay _mirror;
        bool _mirrorWasVisible;
        float _mirrorCorner;
        readonly PlayerSlots _slots = new PlayerSlots { Area = TwoArea };
        float _phaseTime, _readySince = -1f;
        int _menuRow, _previousLane;
        bool _paused;
        string _toast;
        float _toastUntil;
        int _prizeShown = -1;
        bool _ticketSound;
        readonly Body[] _bodies = new Body[2];
        readonly KeyBody _keys = new KeyBody();
        readonly ArcadeAvatar[] _avatars = new ArcadeAvatar[2];
        readonly Vector3[] _hallFeet = new Vector3[2];
        Shot _shot, _shotFrom, _shotTo;
        float _shotT = 1f, _shotTime = 1f, _shake;
        bool _followView;

        // ---------------------------------------------------------------- lifecycle

        void Start()
        {
            useGUILayout = false;   // OnGUI uses no GUILayout: no layout event before every repaint
            _input = BodyInput.Instance != null ? BodyInput.Instance : FindAnyObjectByType<BodyInput>();
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null)
            {
                _mirrorWasVisible = _mirror.Visible;
                _mirrorCorner = _mirror.CornerSize;
                _mirror.CornerSize = 0.17f;
            }
            if (world == null) world = new GameObject("World").AddComponent<ArcadeWorld>();
            world.Init(art, sun, cam);
            _fx = ArcadeFx.Create(art, cam, world.transform);
            _avatars[0] = new ArcadeAvatar(world.Things, ChibiLook.CapKid(), "Player 1");
            _avatars[1] = new ArcadeAvatar(world.Things, ChibiLook.HeadphonesKid(), "Player 2");
            Progress = ArcadeProgress.Load(PlayerPrefs.GetString(ProgressKey, ""));
            world.ShowPrizes(Progress);
            Selected = Mathf.Clamp(PlayerPrefs.GetInt(SelectedKey, 0), 0, 6);
            TwoPlayers = PlayerPrefs.GetInt(PlayersKey, 0) == 1;
            PartyMode = PlayerPrefs.GetInt(PartyKey, 0) == 1;
            _shot = HallShot(Selected);
            for (int p = 0; p < 2; p++) _hallFeet[p] = HallFeet(Selected, p);
            ApplyCamera(0f);
            Debug.Log($"[Arcade] Ready: tickets {Progress.Tickets}, prizes {Progress.PrizesWon}");
            EnterHall();
        }

        void OnDestroy()
        {
            _view?.Dispose();
            if (_mirror != null)
            {
                _mirror.Visible = _mirrorWasVisible;
                _mirror.CornerSize = _mirrorCorner;
            }
            _hud?.Dispose();
        }

        // ---------------------------------------------------------------- update

        void Update()
        {
            if (Current != Phase.Hall && RemoteInput.Back)
            {
                GameAudio.Sfx("ui_back", vary: 0f);
                EnterHall();
                return;
            }
            if (GameNavigation.HandleCommonKeys()) return;
            float dt = Time.deltaTime;
            _phaseTime += dt;
            var tracker = MotionSystem.Instance != null ? MotionSystem.Instance.Tracker : null;
            bool inRound = Current is Phase.HowTo or Phase.Countdown or Phase.Playing or Phase.RoundEnd;
            _slots.Locked = inRound && RoundPlayers == 2;
            if (tracker != null) _slots.Update(tracker.Bodies);
            AskForPeople();
            GatherBodies();

            switch (Current)
            {
                case Phase.Hall:
                    UpdateHall(dt);
                    break;
                case Phase.HowTo:
                    TrackBodies(dt, follow: true);
                    PoseIdle(dt);
                    if (_phaseTime >= howToSeconds || SkipHowTo || _phaseTime > 1.2f && StartPressed()) EnterCountdown();
                    break;
                case Phase.Countdown:
                    TrackBodies(dt);
                    _view.Update(_stage.Bodies, Time.time, dt);
                    if (Mathf.FloorToInt(_phaseTime) != Mathf.FloorToInt(_phaseTime - dt) && _phaseTime < countdownSeconds) GameAudio.Sfx("count", vary: 0f);
                    if (_phaseTime >= countdownSeconds)
                    {
                        GameAudio.Sfx("go", vary: 0f);
                        SetPhase(Phase.Playing);
                    }
                    break;
                case Phase.Playing:
                    TrackBodies(dt);
                    _paused = Paused();
                    if (!_paused) StepRules(dt);
                    _view.Update(_stage.Bodies, Time.time, dt);
                    if (Rules.Finished) EndRound();
                    break;
                case Phase.RoundEnd:
                    TrackBodies(dt, follow: true);
                    _view.Update(_stage.Bodies, Time.time, dt);
                    Celebrate(dt);
                    UpdateRoundEnd();
                    break;
                case Phase.PartyEnd:
                    UpdateHallAvatars(dt);
                    if (_phaseTime > 2f && StartPressed()) StartParty();
                    else if (_phaseTime > 1f && (RemoteInput.Left || RemoteInput.Right || RemoteInput.Up || RemoteInput.Down)) EnterHall();
                    break;
            }
            // the chibi is the mirror at the fair: the skeleton only when the camera can't follow the player
            if (_mirror != null)
                _mirror.Visible = _mirrorWasVisible && (_paused || Current == Phase.Hall && !UsingKeys && PlayerGate.State(_input) is GateState.NoPlayer or GateState.Placing);
            Shadows();
            PerfBooth();
            ApplyCamera(dt);
        }

        /// <summary>PerfLab on the box: booth=0..5 plays that booth (players=2 for two) round after round, nothing saved;
        /// stall=0..6 chooses a stall in the hall (the camera there).</summary>
        void PerfBooth()
        {
            string stall = PerfSwitches.Get("stall");
            if (Current == Phase.Hall && int.TryParse(stall, out int st) && st >= 0 && st <= ArcadeWorld.PrizeBooth && st != Selected) Choose(st);
            if (!int.TryParse(PerfSwitches.Get("booth"), out int b) || b < 0 || b > 5)
            {
                _measuring = false;
                return;
            }
            int players = PerfSwitches.Get("players") == "2" ? 2 : 1;
            if (Current == Phase.Hall || Current == Phase.RoundEnd && _phaseTime > 2f || Current == Phase.Playing && (int)Playing != b)
            {
                _measuring = true;
                SkipHowTo = true;
                Party = null;
                StartRound((Machine)b, players);
            }
        }

        bool _measuring;

        bool UsingKeys => RoundPlayers == 1 && (_measuring || _input == null || _input.UsingKeyboard || PlayerGate.State(_input) == GateState.NoService);

        bool StartPressed() => (_input != null && PlayerGate.StartPressed(_input)) || RemoteInput.Confirm;

        void AskForPeople()
        {
            bool two = Current == Phase.Hall ? TwoPlayers : RoundPlayers == 2;
            if (!two)
            {
                var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
                AndroidMotionService.SetPeople(1, keep: body != null ? body.ServiceTrack : 0);
            }
            else AndroidMotionService.SetPeople(2, BoxGraphics.Current.TwoPlayerRuns);
        }

        void GatherBodies()
        {
            if (RoundPlayers == 2 || Current == Phase.Hall && TwoPlayers)
            {
                _bodies[0] = _slots[0].Body;
                _bodies[1] = _slots[1].Body;
            }
            else
            {
                _bodies[0] = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
                _bodies[1] = null;
            }
        }

        bool Paused()
        {
            if (UsingKeys || _measuring) return false;
            if (RoundPlayers == 1) return PlayerGate.ShouldPause(_input);
            for (int p = 0; p < 2; p++)
                if (!_slots[p].Present) return true;
            return false;
        }

        // ---------------------------------------------------------------- the camera

        /// <summary>The midway's camera on stall <paramref name="i"/> (the prize counter closer, to see the toys).</summary>
        static Shot HallShot(int i)
        {
            var c = ArcadeWorld.BoothCentre(i);
            return i == ArcadeWorld.PrizeBooth
                ? new Shot(c + new Vector3(0f, 2.15f, -6.2f), c + new Vector3(0f, 1.75f, 1.5f), 44f)
                : new Shot(c + new Vector3(0f, 2.7f, -9.4f), c + new Vector3(0f, 2.35f, 1.5f), 50f);
        }

        static Shot WideShot => new Shot(new Vector3(3f, 7.5f, -24f), new Vector3(3f, 4f, 6f), 50f);

        /// <summary>Where the chibis stand in the hall: on the midway in front of the stall (all on one line, so they walk
        /// straight along it, in front of Muri!'s pool), side by side for two; up at the prize counter, a little right of
        /// its middle (its card is on the left, the hint on the right).</summary>
        Vector3 HallFeet(int booth, int p)
        {
            var c = ArcadeWorld.BoothCentre(booth);
            float x = TwoPlayers ? (p == 0 ? -0.75f : 0.75f) : 0f;
            return booth == ArcadeWorld.PrizeBooth ? c + new Vector3(x * 0.75f + 0.45f, 0f, -0.95f) : c + new Vector3(x, 0f, HallZ);
        }

        const float HallZ = -3.2f;

        /// <summary>The chibis' soft shadows on the floor (where they stand; small and faint while they fly).</summary>
        void Shadows()
        {
            if (_view != null && !_view.ShowsAvatars) return;
            for (int p = 0; p < 2; p++)
            {
                var a = _avatars[p];
                if (a.Root == null || !a.Root.gameObject.activeInHierarchy) continue;
                var at = a.Root.position;
                float floor = a.Held ? Mathf.Max(0f, a.Home.y) : a.Home.y;
                float up = Mathf.Max(0f, at.y - floor);
                if (at.y < floor - 0.2f) continue;
                float k = Mathf.Clamp01(1f - up / 1.2f);
                _fx.Shadow(new Vector3(at.x, floor, at.z), 0.38f * (0.6f + 0.4f * k), 0.5f * k);
            }
        }

        void MoveCamera(Shot to, float seconds)
        {
            _shotFrom = _shot;
            _shotTo = to;
            _shotT = 0f;
            _shotTime = Mathf.Max(0.01f, seconds);
            _followView = false;
        }

        void ApplyCamera(float dt)
        {
            if (cam == null) return;
            Shot target = _followView && _view != null ? _view.Camera : _shotTo;
            if (_shotT < 1f)
            {
                _shotT = Mathf.Min(1f, _shotT + dt / _shotTime);
                float k = _shotT * _shotT * (3f - 2f * _shotT);
                _shot = Shot.Lerp(_shotFrom, _followView && _view != null ? _view.Camera : _shotTo, k);
            }
            else _shot = target;
            _shake = Mathf.Max(0f, _shake - dt * 2.5f);
            var jolt = _shake > 0f ? UnityEngine.Random.insideUnitSphere * (_shake * _shake * 0.12f) : Vector3.zero;
            cam.transform.position = _shot.Position + jolt;
            cam.transform.LookAt(_shot.Target + jolt * 0.5f);
            cam.fieldOfView = _shot.Fov;
        }

        void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        // ---------------------------------------------------------------- the hall

        void EnterHall()
        {
            _view?.Dispose();
            _view = null;
            Party = null;
            RoundPlayers = 1;
            _fx.Clear();
            PlayerGate.Use(_input, HallArea);
            _previousLane = _input != null ? _input.Lane : 0;
            _slots.ClearReady();
            _readySince = -1f;
            for (int p = 0; p < 2; p++)
            {
                _avatars[p].Front = true;
                _avatars[p].Held = false;
            }
            MoveCamera(HallShot(Selected), 1.0f);
            SetChases();
            for (int i = 0; i <= ArcadeWorld.PrizeBooth; i++) world.ShowStall(i, true);
            GameAudio.PlayMusic("arcade");
            SetPhase(Phase.Hall);
        }

        void SetChases()
        {
            for (int i = 0; i <= ArcadeWorld.PrizeBooth; i++) world.SetChase(i, i == Selected ? 7f : 1.6f, i == Selected ? 0.2f : 0.55f);
        }

        void UpdateHall(float dt)
        {
            int lane = _input != null ? _input.Lane : 0;
            if (lane != _previousLane)
            {
                if (lane != 0 && !TwoPlayers && _input != null && !_input.UsingKeyboard) Choose(Selected + lane);
                _previousLane = lane;
            }
            if (RemoteInput.Up) MoveRow(-1);
            if (RemoteInput.Down) MoveRow(1);
            int step = RemoteInput.Right ? 1 : RemoteInput.Left ? -1 : 0;
            if (step != 0)
            {
                if (_menuRow == 0) Choose(Selected + step);
                else if (_menuRow == 1)
                {
                    bool camera = PlayerGate.State(_input) != GateState.NoService;
                    if (camera || TwoPlayers)
                    {
                        TwoPlayers = !TwoPlayers;
                        PlayerPrefs.SetInt(PlayersKey, TwoPlayers ? 1 : 0);
                        GameAudio.Sfx("ui_select", 0.5f);
                        _slots.ClearReady();
                    }
                }
                else
                {
                    PartyMode = !PartyMode;
                    PlayerPrefs.SetInt(PartyKey, PartyMode ? 1 : 0);
                    GameAudio.Sfx("ui_select", 0.5f);
                }
            }
            UpdateHallAvatars(dt);
            if (ReadyToStart(out bool alone))
            {
                if (alone) TwoPlayers = false;
                if (PartyMode) StartParty();
                else if (Selected < ArcadeWorld.PrizeBooth) StartRound((Machine)Selected, TwoPlayers ? 2 : 1);
                else
                {
                    // the prize counter: back to the first stall
                    Choose(0);
                }
            }
        }

        /// <summary>The chibis on the midway: walking to the chosen stall, mirroring the players there.</summary>
        void UpdateHallAvatars(float dt)
        {
            int count = TwoPlayers ? 2 : 1;
            for (int p = 0; p < 2; p++)
            {
                var a = _avatars[p];
                a.Show(p < count);
                if (p >= count) continue;
                var target = HallFeet(Selected, p);
                _hallFeet[p] = Vector3.MoveTowards(_hallFeet[p], target, dt * 9f);
                a.Chibi.Low = true;   // small on the screen out on the midway (the hall's GPU time on a hot box, 2026-11-22)
                a.Front = true;
                a.Home = _hallFeet[p];
                a.SideScale = 0f;
                var body = _bodies[p];
                if (body != null && body.IsTracking)
                {
                    _stage.Follow(p, body, dt);
                    _stage.Track(p, body, Time.unscaledTimeAsDouble, dt);
                    a.Mirror(_stage.Bodies[p], dt, moveWithHips: false);
                }
                else a.Mirror(null, dt);
            }
        }

        void MoveRow(int d)
        {
            int next = Mathf.Clamp(_menuRow + d, 0, 2);
            if (next != _menuRow) GameAudio.Sfx("ui_move", 0.5f);
            _menuRow = next;
        }

        void Choose(int index)
        {
            int next = Mathf.Clamp(index, 0, ArcadeWorld.PrizeBooth);
            if (next == Selected) return;
            Selected = next;
            PlayerPrefs.SetInt(SelectedKey, Mathf.Min(next, 5));
            GameAudio.Sfx("ui_move");
            MoveCamera(HallShot(Selected), 0.75f);
            SetChases();
        }

        bool ReadyToStart(out bool alone)
        {
            alone = false;
            if (!TwoPlayers)
            {
                _readySince = -1f;
                _slots.ClearReady();
                return StartPressed();
            }
            if (_slots[0].Ready && _slots[1].Ready || RemoteInput.Confirm && _slots.BothCanPlay) return true;
            int ready = _slots[0].Ready ? 0 : _slots[1].Ready ? 1 : -1;
            if (ready < 0 || _slots.Present >= 2)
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

        // ---------------------------------------------------------------- rounds

        void StartParty()
        {
            Party = new ArcadeParty(TwoPlayers ? 2 : 1, UnityEngine.Random.Range(0, 1 << 30));
            Debug.Log($"[Arcade] Party for {Party.Players}: {string.Join(", ", Party.Order)}");
            StartRound(Party.Current, Party.Players);
        }

        /// <summary>Plays booth <paramref name="m"/> (tests start one directly).</summary>
        public void StartRound(Machine m, int players = 1)
        {
            _view?.Dispose();
            Playing = m;
            RoundPlayers = Mathf.Clamp(players, 1, 2);
            GatherBodies();   // the bodies for this many players (the stage is locked on them below)
            if (_input != null && PlayerGate.State(_input) != GateState.NoService) _input.PreferBody();
            float seconds = Party != null ? ArcadeParty.RoundSeconds : roundSeconds;
            int seed = Seed ?? UnityEngine.Random.Range(1, 1 << 30);
            bool two = RoundPlayers == 2;
            MachineRules rules = m switch
            {
                Machine.Whack => new WhackRules(RoundPlayers, seconds, seed, two ? 0.8f : 1f),
                Machine.Slice => new SliceRules(RoundPlayers, seconds, seed, two ? 0.65f : 1f),
                Machine.Wall => new WallRules(RoundPlayers, seconds, seed, steps: !two),
                Machine.Catch => new CatchRules(RoundPlayers, seconds, seed, two ? 1.35f : 2.25f),
                Machine.Flap => new FlapRules(RoundPlayers, seconds, seed),
                _ => new HoopRules(RoundPlayers, seconds, seed),
            };
            _view = rules switch
            {
                WhackRules r => new WhackBooth(r, world, _fx, _avatars),
                SliceRules r => new SliceBooth(r, world, _fx, _avatars),
                WallRules r => new WallBooth(r, world, _fx, _avatars),
                CatchRules r => new CatchBooth(r, world, _fx, _avatars),
                FlapRules r => new FlapBooth(r, world, _fx, _avatars),
                HoopRules r => new HoopBooth(r, world, _fx, _avatars),
                _ => null,
            };
            for (int p = 0; p < 2; p++)
            {
                _avatars[p].Show(_view.ShowsAvatars && p < RoundPlayers);
                if (_avatars[p].Chibi.OverrideMaterials == null) _avatars[p].Chibi.Low = false;
            }
            for (int i = 0; i <= ArcadeWorld.PrizeBooth; i++) world.ShowStall(i, i != (int)m);
            Selected = (int)m;
            SetChases();
            world.SetChase((int)m, 3f);
            _fx.Clear();
            _keys.Reset();
            if (RoundPlayers == 1) PlayerGate.Use(_input, AreaFor(m));
            _slots.Area = TwoArea;
            _slots.ClearReady();
            _prizeShown = -1;
            // the swoop into the stall (Zogu!'s up into the sky above the fair)
            MoveCamera(_view.Camera, m == Machine.Flap ? 1.2f : 1.0f);
            _followView = true;
            GameAudio.PlayMusic("arcade_play");
            GameAudio.Sfx("ui_select", vary: 0f);
            Debug.Log($"[Arcade] {m} for {RoundPlayers} player(s), {seconds:0} s{(Party != null ? $", party round {Party.Round + 1}" : "")}");
            _stage.Lock(_bodies, RoundPlayers);
            SetPhase(SkipHowTo ? Phase.Countdown : Phase.HowTo);
            if (SkipHowTo) LockStage();
        }

        /// <summary>Where a booth needs the player (one player; two only need room beside each other).</summary>
        static PlayArea AreaFor(Machine m) => m switch
        {
            Machine.Whack => new PlayArea(BodyPart.Hips, side: 1.4f, above: 0.6f),
            Machine.Slice => new PlayArea(BodyPart.Hips, side: 1.4f, above: 0.8f),
            Machine.Wall => new PlayArea(BodyPart.Knees, side: 1.2f, above: 0.8f),
            Machine.Catch => new PlayArea(BodyPart.Hips, side: 1.6f, above: 0.4f),
            Machine.Flap => new PlayArea(BodyPart.Hips, side: 1.0f, above: 0.6f),
            _ => new PlayArea(BodyPart.Hips, side: 0.8f, above: 0.9f),
        };

        void EnterCountdown()
        {
            LockStage();
            SetPhase(Phase.Countdown);
        }

        void LockStage()
        {
            _stage.Lock(_bodies, RoundPlayers);
            if (RoundPlayers == 1) _input?.Gestures?.Recenter();
            else _slots.Recenter();
            Debug.Log($"[Arcade] Stage: torso {_stage.Torso[0]:0.000}{(RoundPlayers == 2 ? $" / {_stage.Torso[1]:0.000}" : "")}");
        }

        void TrackBodies(float dt, bool follow = false)
        {
            double now = Time.unscaledTimeAsDouble;
            if (UsingKeys)
            {
                _keys.Auto = _measuring;
                _keys.Update(this, dt);
                _stage.Bodies[0].CopyFrom(_keys.Body);
                return;
            }
            for (int p = 0; p < RoundPlayers; p++)
            {
                if (follow) _stage.Follow(p, _bodies[p], dt);
                _stage.Track(p, _bodies[p], now, dt);
            }
        }

        /// <summary>The how-to: the chibis at their places, mirroring (the booth's things wait).</summary>
        void PoseIdle(float dt)
        {
            if (_view == null) return;
            for (int p = 0; p < RoundPlayers; p++)
                if (_view.ShowsAvatars) _avatars[p].Mirror(_stage.Bodies[p], dt, moveWithHips: false);
        }

        void StepRules(float dt)
        {
            var rules = Rules;
            rules.Events.Clear();
            if (UsingKeys && rules is FlapRules flap && _keys.Flapped) flap.Flap(0);
            if (UsingKeys && rules is HoopRules hoops && _keys.Shot) hoops.Shoot(0, _keys.Aim);
            rules.Step(dt, _stage.Bodies);
            foreach (var e in rules.Events)
            {
                _view.OnEvent(e);
                Events?.Invoke(e);
                if (e.Kind is EventKind.Boom or EventKind.Bad or EventKind.Bump) Shake(0.7f);
                else if (e.Kind == EventKind.Fail) Shake(0.5f);
                if (e.Kind is EventKind.Frenzy or EventKind.Fire or EventKind.Stage) Announce(e);
            }
            rules.Events.Clear();
        }

        void EndRound()
        {
            var rules = Rules;
            for (int p = 0; p < 2; p++) LastScores[p] = p < rules.Players ? rules.Score[p] : 0;
            int best = RoundPlayers == 2 ? Mathf.Max(LastScores[0], LastScores[1]) : LastScores[0];
            // (PerfLab's booth= measures: a copy of the progress, nothing saved)
            if (_measuring) Progress = ArcadeProgress.Load(Progress.Save());
            LastReward = Progress.Record(Playing, best, RoundPlayers == 1 && Party == null);
            LastRoundWinner = Party != null ? Party.Record(LastScores) : RoundPlayers == 2 ? (LastScores[0] == LastScores[1] ? -1 : LastScores[0] > LastScores[1] ? 0 : 1) : -1;
            if (!_measuring)
            {
                PlayerPrefs.SetString(ProgressKey, Progress.Save());
                PlayerPrefs.Save();
            }
            bool good = LastReward.Stars >= 2 || LastReward.NewBest;
            GameAudio.Jingle(good ? "jingle_win" : "jingle_gameover");
            GameAudio.Sfx("box_bell", 0.6f);
            _ticketSound = LastReward.Tickets > 0;
            if (good) _fx.ConfettiRain(80);
            if (LastReward.Prizes.Count > 0)
            {
                _prizeShown = LastReward.Prizes[LastReward.Prizes.Count - 1];
                _toast = ArcadeStrings.WonPrize(_prizeShown);
                _toastUntil = Time.time + 5f;
                GameAudio.Sfx("dress_surprise", 0.9f);
                world.ShowPrizes(Progress);
            }
            for (int p = 0; p < RoundPlayers; p++)
                _avatars[p].Feel(good || LastRoundWinner == p ? Chibi.Face.Happy : Chibi.Face.Smile, 4f);
            string scores = RoundPlayers == 2 ? LastScores[0] + " / " + LastScores[1] : LastScores[0].ToString();
            Debug.Log($"[Arcade] {Playing} over: {scores} points, {LastReward.Stars} stars, " +
                      $"+{LastReward.Tickets} tickets ({Progress.Tickets}){(LastReward.NewBest ? ", a new best" : "")}" +
                      (LastReward.Prizes.Count > 0 ? $", won plush {string.Join(",", LastReward.Prizes)}" : "") +
                      (Party != null ? $"; party round {Party.Round}/{ArcadeParty.Rounds}, wins {string.Join("-", Party.Wins)}" : ""));
            SetPhase(Phase.RoundEnd);
        }

        /// <summary>The results: the chibis cheer when it went well.</summary>
        void Celebrate(float dt)
        {
            if (_view == null || !_view.ShowsAvatars) return;
            bool good = LastReward.Stars >= 2 || LastReward.NewBest;
            for (int p = 0; p < RoundPlayers; p++)
                if (good || LastRoundWinner == p) _avatars[p].ArmsUp(Time.time * 6f + p);
        }

        void UpdateRoundEnd()
        {
            if (_ticketSound && _phaseTime > 0.9f)
            {
                _ticketSound = false;
                GameAudio.Sfx("arcade_ticket", 0.8f, vary: 0f);
            }
            if (Party != null)
            {
                if (_phaseTime < 2f) return;
                if (_phaseTime > 6.5f || StartPressed())
                {
                    if (Party.Over) EnterPartyEnd();
                    else StartRound(Party.Current, Party.Players);
                }
                return;
            }
            if (_phaseTime < 1.5f) return;
            if (RemoteInput.Left || RemoteInput.Right || RemoteInput.Up || RemoteInput.Down)
            {
                EnterHall();
                return;
            }
            if (StartPressed()) StartRound(Playing, RoundPlayers);
        }

        void EnterPartyEnd()
        {
            if (Party.Players == 1 && Party.Total[0] > 0 && Progress.RecordParty(Party.Total[0]))
            {
                PlayerPrefs.SetString(ProgressKey, Progress.Save());
                PlayerPrefs.Save();
            }
            _view?.Dispose();
            _view = null;
            for (int i = 0; i <= ArcadeWorld.PrizeBooth; i++) world.ShowStall(i, true);
            MoveCamera(WideShot, 1.4f);
            _fx.ConfettiRain(120);
            GameAudio.Jingle("jingle_win");
            Debug.Log($"[Arcade] Party over: totals {string.Join(" / ", Party.Total)}, wins {string.Join("-", Party.Wins)}, winner {Party.Winner}");
            SetPhase(Phase.PartyEnd);
        }

        /// <summary>What hands up (or OK) does on the screen showing (tests).</summary>
        public void Continue()
        {
            switch (Current)
            {
                case Phase.Hall:
                    if (PartyMode) StartParty();
                    else StartRound((Machine)Mathf.Min(Selected, 5), TwoPlayers ? 2 : 1);
                    break;
                case Phase.HowTo:
                    EnterCountdown();
                    break;
                case Phase.RoundEnd:
                    if (Party != null)
                    {
                        if (Party.Over) EnterPartyEnd();
                        else StartRound(Party.Current, Party.Players);
                    }
                    else StartRound(Playing, RoundPlayers);
                    break;
                case Phase.PartyEnd:
                    StartParty();
                    break;
            }
        }

        /// <summary>Tests: ends the booth now (its minute is up).</summary>
        public void FinishRound()
        {
            if (Current != Phase.Playing) return;
            Rules.Step(Rules.Duration, _stage.Bodies);
            Rules.Events.Clear();
            EndRound();
        }

        /// <summary>Tests and the hall: chooses stall <paramref name="i"/> (6 = the prize counter).</summary>
        public void Select(int i) => Choose(i);

        /// <summary>Tests: the keys' stand-in strikes Godit!'s hole <paramref name="hole"/> (a hand up over it and down).</summary>
        public void PressStrike(int hole) => _keys.Pending = hole;

        void SetPhase(Phase phase)
        {
            Current = phase;
            _phaseTime = 0f;
            _paused = false;
            if (phase is Phase.Hall or Phase.RoundEnd or Phase.PartyEnd) _slots.ClearReady();
            _readySince = -1f;
            Debug.Log($"[Arcade] {phase}");
        }

        // ---------------------------------------------------------------- the keys (no camera)

        /// <summary>A body moved by the keys, for playing without a camera (development, the remote).</summary>
        sealed class KeyBody
        {
            public readonly StageBody Body = StageBody.Standing();
            public bool Flapped, Shot;
            public float Aim;
            /// <summary>Presses its own keys (PerfLab's booth=: a booth measured while it plays, nobody in front).</summary>
            public bool Auto;
            float _autoT, _autoLast;
            int _autoN;
            float _x;
            int _hole = -1;
            /// <summary>A strike asked for by a test (-1: none).</summary>
            public int Pending = -1;
            float _strike = -1f, _swipe = -1f;
            Vector2 _swipeFrom, _swipeTo;

            public void Reset()
            {
                _x = 0f;
                _hole = -1;
                _strike = -1f;
                _swipe = -1f;
                Aim = 0f;
                Body.SetStanding(Vector2.zero);
            }

            public void Update(ArcadeGame game, float dt)
            {
                var kb = Auto ? null : Keyboard.current;
                Flapped = false;
                Shot = false;
                float move = 0f;
                if (kb != null) move = (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f);
                bool space = kb != null && kb.spaceKey.wasPressedThisFrame || !Auto && RemoteInput.Confirm;
                bool hold = kb != null && kb.spaceKey.isPressed;
                int strike = -1;
                if (Auto)
                {
                    // a steady player: a press every so often, sliding to and fro, holding Muri!'s shapes
                    _autoT += dt;
                    float period = game.Rules is WhackRules ? 0.4f : game.Rules is HoopRules ? 0.7f : 0.45f;
                    space = _autoT - _autoLast >= period;
                    if (space)
                    {
                        _autoLast = _autoT;
                        _autoN++;
                    }
                    move = Mathf.Sin(_autoT * 0.8f);
                    hold = true;
                    if (space && game.Rules is WhackRules auto)
                    {
                        strike = _autoN % WhackRules.Holes.Length;
                        foreach (var c in auto.Boards[0].Critters)
                            if (c.State == WhackRules.State.Up && c.Kind != WhackRules.Kind.Hedgehog) strike = c.Hole;
                    }
                }
                if (game.Rules is HoopRules)
                {
                    Aim = Mathf.Clamp(Aim + move * 1.6f * dt, -1f, 1f);
                    Body.SetStanding(Vector2.zero);
                    Shot = space;
                    return;
                }
                _x = Mathf.Clamp(_x + move * 3f * dt, -2.2f, 2.2f);
                Body.SetStanding(new Vector2(_x, 0f));
                switch (game.Rules)
                {
                    case WhackRules whack:
                        if (Pending >= 0)
                        {
                            strike = Pending;
                            Pending = -1;
                        }
                        if (kb != null)
                        {
                            Key[] keys = { Key.A, Key.S, Key.D, Key.F, Key.G };
                            for (int i = 0; i < keys.Length; i++)
                                if (kb[keys[i]].wasPressedThisFrame) strike = i;
                        }
                        if (strike >= 0)
                        {
                            _hole = strike;
                            _strike = 0f;
                        }
                        if (_strike >= 0f)
                        {
                            // up over the hole, then down past the line: a strike
                            _strike += dt;
                            float y = _strike < 0.1f ? WhackRules.TableY + 0.4f : WhackRules.TableY - 0.25f;
                            var hand = _hole <= 2 ? Part.LeftHand : Part.RightHand;
                            Body[hand] = new Vector2(whack.HoleX(_hole), y);
                            if (_strike > 0.3f) _strike = -1f;
                        }
                        break;
                    case SliceRules slice:
                        if (space)
                        {
                            SliceRules.Fruit nearest = null;
                            foreach (var f in slice.Boards[0].Fruit)
                                if (!f.Sliced && f.Kind != SliceRules.FruitKind.Bomb && (nearest == null || f.Pos.y > nearest.Pos.y)) nearest = f;
                            if (nearest != null)
                            {
                                _swipe = 0f;
                                _swipeFrom = nearest.Pos + new Vector2(-0.8f, 0.1f);
                                _swipeTo = nearest.Pos + new Vector2(0.8f, -0.1f) + nearest.Vel * 0.15f;
                            }
                        }
                        if (_swipe >= 0f)
                        {
                            _swipe += dt;
                            Body[Part.RightHand] = Vector2.Lerp(_swipeFrom, _swipeTo, Mathf.Clamp01(_swipe / 0.15f));
                            if (_swipe > 0.2f) _swipe = -1f;
                        }
                        break;
                    case WallRules wall:
                        var coming = wall.Coming;
                        if (coming != null && hold)
                        {
                            var pose = coming.Pose;
                            var hips = new Vector2(pose.Step, pose.Squat ? -0.45f : 0f);
                            Body.SetStanding(hips);
                            Arm(Part.LeftShoulder, Part.LeftElbow, Part.LeftHand, true, pose.LeftUpper, pose.LeftFore);
                            Arm(Part.RightShoulder, Part.RightElbow, Part.RightHand, false, pose.RightUpper, pose.RightFore);
                            if (pose.Legs)
                            {
                                Body[Part.LeftKnee] = Body[Part.LeftHip] + Geo.Limb(true, pose.LeftThigh) * 0.92f;
                                Body[Part.RightKnee] = Body[Part.RightHip] + Geo.Limb(false, pose.RightThigh) * 0.92f;
                            }
                        }
                        break;
                    case FlapRules _:
                        Flapped = space;
                        break;
                }
            }

            void Arm(Part shoulder, Part elbow, Part hand, bool left, float upper, float fore)
            {
                Body[elbow] = Body[shoulder] + Geo.Limb(left, upper) * 0.585f;
                Body[hand] = Body[elbow] + Geo.Limb(left, fore) * 0.66f;
            }
        }
    }
}
