using System;
using System.Collections.Generic;
using MoveIt.Games;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.SceneManagement;
using static MoveIt.Games.CommonStrings;

namespace MoveIt.Shell
{
    /// <summary>
    /// The box's home screen (the app is registered as Android's HOME, so the box boots here and the remote's Home button returns here): a row of cards, a ring of nine games, standing in the
    /// chosen game's own world (<see cref="HomeStage"/>). A step to the left or right (or ← →) turns it by one; raise both hands or press OK to play. ↑ reaches the signs at the top: the gear
    /// (settings, remote only) and, for the developer, the key (the shelf with the other games). The first time the box is switched on <see cref="HomeIntro"/> plays.
    /// One pill under the row says the one thing that matters now, beside a small person who moves as the player does (it is the mirror: no skeleton here).
    /// Game Pass: its cards have purple rims; while it isn't active choosing one opens the code screen (<see cref="GamePassPanel"/>). The signed catalog can hide a game (kill switch).
    /// App updates install here only: right after the home screen appears, or after the menu sat idle (never during a game).
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        public enum SettingsItem { Wifi, GamePass, Volume, Language, Camera, Photos, Version, Device, AndroidSettings }
        /// <summary>Where the remote is: on the row, or on one of the signs at the top.</summary>
        public enum Sign { None, Camera, Shelf, Settings }

        [SerializeField] HomeKit kit = new HomeKit();
        [SerializeField] Camera cam;

        /// <summary>A step to a side moves a card (a lane step, 0.55 torso lengths), and hands up plays: down to the waist is enough.</summary>
        static readonly PlayArea Area = new PlayArea(BodyPart.Hips, side: 0.7f);
        /// <summary>An update waiting to install goes in after this long with no remote key and nobody in front of the camera.</summary>
        const float IdleBeforeInstall = 600f;
        /// <summary>Into a game: the card comes at us so long, then the scene changes.</summary>
        const float PushSeconds = 0.55f;
        /// <summary>Albania's, Kosovo's and North Macedonia's clock.</summary>
        const string HomeZone = "Europe/Tirane";

        BodyInput _input;
        MotionDebugOverlay _mirror;
        int _previousLane;
        HomeStage _stage;
        HomePaint _back, _front;
        readonly HomeIntro _intro = new HomeIntro();
        readonly SettingsCard _settings = new SettingsCard();
        readonly GamePassPanel _pass = new GamePassPanel();
        readonly ShelfPanel _shelf = new ShelfPanel();
        readonly FirstStart _start = new FirstStart();
        readonly PhotosPanel _photos = new PhotosPanel();
        HomePaint _over;
        bool _asksFirst;
        readonly List<HomeGame> _shown = new List<HomeGame>(HomeGames.Row);
        float _lastActivity;
        bool _installing;
        AsyncOperation _loading;
        float _launch = -1f;
        string _launching;
        /// <summary>Until when (unscaled time) the "just started" install moment lasts; once per app start, not after each game.</summary>
        static float _startupInstallUntil = -1f;
        static bool _appStarted;
        /// <summary>The box starts without its film and its first questions (tests, measuring).</summary>
        public static bool NoIntro;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()   // the editor keeps statics between Play sessions
        {
            _appStarted = false;
            _lastGame = null;
            NoIntro = false;
            HomeAdmin.Forget();
        }

        /// <summary>The game played last: back on the home screen its card is in the middle again.</summary>
        static string _lastGame;

        public int SelectedGame { get; private set; }
        public string SelectedScene => _shown.Count > 0 ? _shown[SelectedGame].Scene : null;
        public int ShownGames => _shown.Count;
        public Sign Top { get; private set; }
        public bool IntroRunning => _intro.Running;
        public bool SettingsOpen => _settings.Open;
        public SettingsItem SettingsFocus => _settings.Focus;
        public bool AdminUnlocked => _settings.AndroidShown;
        public bool GamePassOpen => _pass.Open;
        /// <summary>The Game Pass code screen (tests read its focus and code).</summary>
        public GamePassPanel GamePass => _pass;
        public ShelfPanel Shelf => _shelf;
        public FirstStart First => _start;
        public PhotosPanel Photos => _photos;
        public bool Launching => _launching != null;
        /// <summary>What the pill under the row says (tests).</summary>
        public string PillText => _pillText;
        public HomeStage Stage => _stage;
        /// <summary>How white the logo in its corner is (below 0: not drawn yet; tests).</summary>
        public float LogoWhite => _white[0];

        bool PanelOpen => _settings.Open || _pass.Open || _shelf.Open || _start.Open || _photos.Open;

        void Start()
        {
            // OnGUI uses no GUILayout: no layout event before every repaint
            useGUILayout = false;
            _input = BodyInput.Instance != null ? BodyInput.Instance : FindAnyObjectByType<BodyInput>();
            _input?.ResetLane();
            PlayerGate.Use(_input, Area);
            _previousLane = 0;
            // the rig that lives on (this scene's own rig is a duplicate that removes itself at the end of this frame); the small person at the pill is the mirror here
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror == null) _mirror = FindAnyObjectByType<MotionDebugOverlay>();
            if (_mirror != null) _mirror.Visible = false;
            if (cam == null) cam = Camera.main;
            cam.backgroundColor = HomePaint.Night;
            _stage = new HomeStage(kit, cam);
            _back = new HomePaint(kit);
            _front = new HomePaint(kit);
            _over = new HomePaint(kit);
            TunduCloud.SetBusy(false);
            TunduCloud.MarkHealthy();
            _lastActivity = Time.unscaledTime;
            RefreshShownGames(true);
            int last = _lastGame == null ? -1 : _shown.FindIndex(g => g.Scene == _lastGame);
            if (last >= 0) SelectedGame = last;
            _stage.Set(_shown, SelectedGame);
            _title = SelectedScene != null ? _shown[SelectedGame] : null;
            if (!_appStarted)
            {
                _appStarted = true;
                _startupInstallUntil = Time.unscaledTime + 60f;
                AndroidDevice.SetTimeZoneOnce(HomeZone);
                _asksFirst = !NoIntro && FirstStart.Needed;
                if (!NoIntro) _intro.Start(_stage);
            }
            if (_intro.Running) GameAudio.StopMusic(0.05f);
            else
            {
                GameAudio.PlayMusic("menu");
                _stage.ComeUp();
            }
        }

        void OnDestroy()
        {
            _pass.Close();
            _start.Close();
            _photos.Dispose();
            _over?.Dispose();
            _stage?.Dispose();
            _back?.Dispose();
            _front?.Dispose();
            // every other scene's screens show the skeleton in their corner as before
            if (_mirror != null) _mirror.Visible = true;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), width = 1080f * Screen.width / Mathf.Max(1, Screen.height);
            if (!_installing) Think(dt);
            var g = _input != null ? _input.Gestures : null;
            _stage.Lean = g != null && g.HasPlayer && g.IsCalibrated ? g.LateralOffset / 0.7f : 0f;
            _stage.Still = BoxGraphics.Resting;
            _stage.PutAway(PanelOpen || _installing);
            if (_launching != null) Leave(Time.unscaledDeltaTime);
            _stage.Update(width, dt);
        }

        void Think(float dt)
        {
            RefreshShownGames(false);
            TrackActivity();
            MaybeInstallUpdate();
            if (_intro.Running)
            {
                bool key = RemoteInput.Up || RemoteInput.Down || RemoteInput.Left || RemoteInput.Right || RemoteInput.Confirm || RemoteInput.Back;
                if (key) _intro.Skip(_stage);
                else _intro.Update(_stage, dt);
                if (_intro.Signs > 0f) GameAudio.PlayMusic("menu", 1.2f);
                _previousLane = _input != null ? _input.Lane : 0;
                return;
            }
            if (_launching != null) return;
            if (_asksFirst)
            {
                _asksFirst = false;
                _start.Show(_input);
            }
            if (HomeButton.Take()) CloseAll();
            if (_start.Open)
            {
                _start.Update(dt);
                if (!_start.Open) ForgetLane();
                return;
            }
            if (_photos.Open)
            {
                _photos.Update();
                if (!_photos.Open) _settings.Show(SettingsItem.Photos);
                return;
            }
            if (_pass.Open)
            {
                _pass.Update();
                if (!_pass.Open) ForgetLane();
                return;
            }
            GameNavigation.HandleCommonKeys();
            if (_settings.Open) UpdateSettings();
            else if (_shelf.Open) UpdateShelf();
            else UpdateHome();
        }

        /// <summary>The remote's Home on the home screen: the row again, whatever was open (not the first questions: they have a "later").</summary>
        void CloseAll()
        {
            if (!PanelOpen && Top == Sign.None) return;
            if (_start.Open && FirstStart.Needed) return;
            GameAudio.Sfx("ui_back", vary: 0f);
            _pass.Close();
            _settings.Close();
            _shelf.Close();
            _start.Close();
            _photos.Close();
            Top = Sign.None;
            ForgetLane();
        }

        // ---------- Game Pass and updates ----------

        /// <summary>Games the catalog hides (kill switch, scheduled launch) leave the row; the others keep their places.</summary>
        void RefreshShownGames(bool first)
        {
            HomeGames.Look();
            bool same = !first;
            int n = 0;
            foreach (var g in HomeGames.Row)
            {
                if (g.Access == Access.Hidden) continue;
                same &= n < _shown.Count && _shown[n] == g;
                n++;
            }
            if (same && n == _shown.Count) return;
            string selected = SelectedGame < _shown.Count ? _shown[SelectedGame].Scene : null;
            _shown.Clear();
            foreach (var g in HomeGames.Row)
                if (g.Access != Access.Hidden) _shown.Add(g);
            int index = _shown.FindIndex(g => g.Scene == selected);
            SelectedGame = Mathf.Clamp(index >= 0 ? index : SelectedGame, 0, Mathf.Max(0, _shown.Count - 1));
            if (!first) _stage.Set(_shown, SelectedGame);
        }

        void TrackActivity()
        {
            bool remote = RemoteInput.Up || RemoteInput.Down || RemoteInput.Left || RemoteInput.Right || RemoteInput.Confirm || RemoteInput.Back;
            bool someone = PlayerGate.State(_input) is GateState.Ready or GateState.Calibrating or GateState.Placing;
            if (remote || someone) _lastActivity = Time.unscaledTime;
        }

        /// <summary>
        /// In the first minute after the box starts (the family is just sitting down), or when nobody has used the box
        /// for a while. Never after returning from a game, never during one.
        /// </summary>
        void MaybeInstallUpdate()
        {
            if (TunduCloud.Update.state != "ready" || PanelOpen || _launching != null || _intro.Running) return;
            bool startup = Time.unscaledTime < _startupInstallUntil;
            bool idle = Time.unscaledTime - _lastActivity > IdleBeforeInstall;
            if ((startup || idle) && TunduCloud.InstallNow()) _installing = true;
        }

        // ---------- home ----------

        /// <summary>The camera needs a grown-up: it has no leave yet, or it isn't plugged in.</summary>
        static bool CameraWants => AndroidMotionService.NeedsPermission || AndroidMotionService.Current.state == "no-camera";

        void UpdateHome()
        {
            // A step out to the side turns the row by one; stepping back to the middle doesn't turn it back.
            // (← → also change BodyInput.Lane; those are handled as remote keys below, not as steps.)
            int lane = _input != null ? _input.Lane : 0;
            if (lane != _previousLane)
            {
                if (lane != 0 && !_input.UsingKeyboard) Select(SelectedGame + lane);
                _previousLane = lane;
            }
            if (Top == Sign.Camera && !CameraWants) Top = Sign.None;
            if (Top == Sign.None)
            {
                if (RemoteInput.Left) Select(SelectedGame - 1);
                if (RemoteInput.Right) Select(SelectedGame + 1);
                if (RemoteInput.Up) Move(Sign.Settings);
            }
            else
            {
                if (RemoteInput.Left) Move(Beside(Top, -1));
                if (RemoteInput.Right) Move(Beside(Top, 1));
                if (RemoteInput.Down || RemoteInput.Back) Move(Sign.None);
                if (RemoteInput.Confirm)
                {
                    Press(Top);
                    return;
                }
            }
            bool ok = Top == Sign.None && RemoteInput.Confirm;
            if ((ok || _input != null && !_input.UsingKeyboard && _input.ConfirmTriggered) && _shown.Count > 0) Play();
        }

        static bool There(Sign s) => s switch { Sign.Settings => true, Sign.Shelf => HomeAdmin.IsAdmin, Sign.Camera => CameraWants, _ => false };

        static Sign Beside(Sign s, int way)
        {
            for (int i = (int)s + way; i >= (int)Sign.Camera && i <= (int)Sign.Settings; i += way)
                if (There((Sign)i)) return (Sign)i;
            return s;
        }

        void Move(Sign to)
        {
            if (to == Top) return;
            Top = to;
            GameAudio.Sfx("ui_move");
        }

        void Press(Sign s)
        {
            GameAudio.Sfx("ui_select", vary: 0f);
            switch (s)
            {
                case Sign.Settings:
                    _settings.Show(SettingsItem.Wifi);
                    break;
                case Sign.Shelf:
                    _shelf.Show();
                    break;
                case Sign.Camera:
                    if (AndroidMotionService.NeedsPermission) AndroidMotionService.RequestPermission();
                    else _settings.Show(SettingsItem.Camera);
                    break;
            }
        }

        void Play()
        {
            var game = _shown[SelectedGame];
            Top = Sign.None;
            if (HomeGames.AccessTo(game.Scene) == Access.Locked)
            {
                GameAudio.Sfx("ui_select", vary: 0f);
                _pass.Show(game.Name);
                return;
            }
            _lastGame = game.Scene;
            Launch(game.Scene);
        }

        void Select(int index)
        {
            int n = _shown.Count;
            if (n < 2) return;
            index = (index % n + n) % n;
            Top = Sign.None;
            if (index == SelectedGame) return;
            SelectedGame = index;
            _stage.Choose(index);
            GameAudio.Sfx("home_turn", 0.8f);
        }

        void Launch(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                GameAudio.Sfx("ui_back", vary: 0f);
                Debug.LogWarning($"[MainMenu] Scene '{scene}' is not in the build settings (run MoveIt > Build All Scenes).");
                return;
            }
            GameAudio.Sfx("home_play", vary: 0f);
            TunduCloud.SetBusy(true);  // MainMenu.Start clears it when we're back
            _launching = scene;
            _launch = 0f;
        }

        /// <summary>The card comes at us; then the game's scene, while its world and its name stay on the screen.</summary>
        void Leave(float dt)
        {
            bool card = SelectedScene == _launching;
            _launch += Mathf.Min(dt, 0.05f) / PushSeconds;
            if (card) _stage.Push = Mathf.Clamp01(_launch);
            if (_launch < (card ? 1f : 0.5f)) return;
            _loading ??= SceneManager.LoadSceneAsync(_launching);
        }

        /// <summary>← → in a panel also moved the lane; don't turn the row by it after.</summary>
        void ForgetLane() => _previousLane = _input != null ? _input.Lane : 0;

        // ---------- the panels ----------

        void UpdateSettings()
        {
            var did = _settings.Update();
            switch (did)
            {
                case SettingsCard.Did.OpenPass:
                    _pass.Show(null);
                    break;
                case SettingsCard.Did.Install:
                    _installing = true;
                    break;
                case SettingsCard.Did.TestCamera:
                    _settings.Close();
                    // (a family sees where the camera goes and its picture, the developer the pose AI's numbers)
                    if (HomeAdmin.IsAdmin) Launch(SettingsCard.CameraTestScene);
                    else _start.ShowCamera(_input);
                    break;
                case SettingsCard.Did.OpenPhotos:
                    _settings.Close();
                    _photos.Show();
                    break;
                case SettingsCard.Did.Closed:
                    ForgetLane();
                    break;
            }
        }

        void UpdateShelf()
        {
            string scene = _shelf.Update();
            if (!_shelf.Open) ForgetLane();
            if (scene == null) return;
            _shelf.Close();
            Launch(scene);
        }

        // ---------- drawing ----------

        HomeGame _title, _oldTitle;
        float _titleAge = 9f, _pillWide = 300f, _pillSpeed, _pillAge = 9f, _panelAge;
        string _pillText = "";
        HomeGame _pillGame;
        int _drawnFrame = -1;

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || _back == null) return;
            GUI.depth = 10;
            float w = GameHud.Begin();
            float dt = Time.frameCount == _drawnFrame ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _drawnFrame = Time.frameCount;
            _panelAge = Mathf.MoveTowards(_panelAge, PanelOpen || _installing ? 1f : 0f, dt / 0.26f);

            _back.Begin();
            float push = _launching != null ? Mathf.Clamp01(_launch) : 0f, clear = _intro.Signs * (1f - _panelAge);
            var corner = new Rect(64f, 46f, 0f, 66f);
            if (_intro.LogoHome)
            {
                _back.Fade = (1f - _panelAge) * (1f - Mathf.Clamp01(push * 3f));
                DrawLogo(corner, w, dt);
            }
            _back.Fade = clear * (1f - Mathf.Clamp01(push * 3f));
            if (_back.Fade > 0.01f)
            {
                DrawSigns(w, dt);
                DrawPill(w, dt);
                DrawPlaces(w);
            }
            _back.Fade = clear;
            if (_back.Fade > 0.01f) DrawTitle(w, dt, push);
            _back.Fade = 1f;
            _intro.Draw(_back, w, corner, SelectedScene != null && _shown[SelectedGame].DarkLeft);
            _back.End();

            _front.Begin();
            if (_installing) DrawInstalling(w);
            else if (_pass.Open) _pass.Draw(_front, w, dt);
            else if (_settings.Open) _settings.Draw(_front, w, dt);
            else if (_shelf.Open) _shelf.Draw(_front, w, dt);
            else if (_start.Open) _start.Draw(_front, w, dt);
            else if (_photos.Open) _photos.Draw(_front, w, dt);
            _front.End();
            if (_installing || _pass.Open || _settings.Open || _shelf.Open || !_start.Open && !_photos.Open) return;
            // what isn't on the sheet: the camera's picture, the photos
            _over.Begin();
            if (_start.Open) _start.DrawPicture(_over);
            else _photos.DrawPictures(w);
            _over.End();
        }

        /// <summary>How white each thing at the top is (the logo, the clock, the signs): dark on a bright world, white on a dark one; it changes as the next world's window comes over it.</summary>
        readonly float[] _white = { -1f, -1f, -1f, -1f, -1f, -1f };

        float White(int thing, float x, float y, float w, float dt)
        {
            float to = _stage.DarkAt(x - w / 2f, y) ? 1f : 0f;
            // (the first time at once: the boot film hands the logo over in the colour it has)
            return _white[thing] = _white[thing] < 0f ? to : Mathf.MoveTowards(_white[thing], to, dt / 0.08f);
        }

        Color Ink(int thing, float x, float y, float w, float dt) => Color.Lerp(HomePaint.Night, Color.white, White(thing, x, y, w, dt));

        void DrawLogo(Rect at, float w, float dt)
        {
            float f = _back.Fade, white = White(0, at.x + HomeSheet.LogoWide * at.height / 2f, at.center.y, w, dt);
            if (white < 1f)
            {
                _back.Fade = f * (1f - white);
                _back.Logo(at.x, at.y, at.height, false);
            }
            if (white > 0f)
            {
                _back.Fade = f * white;
                _back.Logo(at.x, at.y, at.height, true);
            }
            _back.Fade = f;
        }

        string _clock;
        float _clockAt = -10f, _zoneAt = -20f;

        /// <summary>The time, and the signs one can go to; what is wrong shows only while it is wrong.</summary>
        void DrawSigns(float w, float dt)
        {
            if (_clock == null || Time.unscaledTime - _clockAt >= 1f || Time.unscaledTime < _clockAt)
            {
                if (Time.unscaledTime - _zoneAt > 30f)
                {
                    _zoneAt = Time.unscaledTime;
                    TimeZoneInfo.ClearCachedData();      // (the zone may have been set since)
                }
                _clock = DateTime.Now.ToString("HH:mm");
                _clockAt = Time.unscaledTime;
            }
            const float y = 79f, step = 100f;
            float x = w - 64f - 42f;
            void Item(Sign s, HomePicture p)
            {
                bool on = Top == s;
                if (on)
                {
                    _back.Shade(new Rect(x - 42f, y - 42f, 84f, 84f), 18f, 0.35f, 5f);
                    _back.Disc(x, y, 42f, HomePaint.Sun);
                }
                var ink = Ink(1 + (int)s, x, y, w, dt);
                _back.Pic(p, x, y, on ? HomePaint.Night : ink, on ? 0.60f : 0.66f);
                x -= step;
            }
            Item(Sign.Settings, HomeSheet.Gear);
            if (HomeAdmin.IsAdmin) Item(Sign.Shelf, HomeSheet.Key);
            if (CameraWants)
            {
                bool on = Top == Sign.Camera;
                _back.Disc(x, y, on ? 42f : 36f, on ? HomePaint.Sun : HomePaint.Coral);
                _back.Pic(AndroidMotionService.NeedsPermission ? HomeSheet.Camera : HomeSheet.Plug, x, y, on ? HomePaint.Night : Color.white, 0.55f);
                x -= step;
            }
            x += step - 42f - 34f;
            var r = new Rect(x - 260f, y - 40f, 260f, 80f);
            float wide = _back.Width(_clock, 48);
            _back.Text(r, _clock, 48, Ink(5, x - wide / 2f, y, w, dt), TextAnchor.MiddleRight);
            if (!AndroidDevice.IsOnline) _back.Pic(HomeSheet.WifiOff, x - wide - 56f, y, Ink(1, x - wide - 56f, y, w, dt), 0.62f);
        }

        /// <summary>The chosen game's name; another one pops up where the last was. Going into the game it moves to the middle and stays till the game is there.</summary>
        void DrawTitle(float w, float dt, float push)
        {
            var now = _shown.Count > 0 ? _shown[SelectedGame] : null;
            if (now != _title)
            {
                _oldTitle = _title;
                _title = now;
                _titleAge = 0f;
            }
            _titleAge += dt;
            // (they stand on one line, a little over the pill, whatever their letters do; the tall ones a little smaller)
            float x = w / 2f, y = 0f, fit = 1f;
            void Stand(HomeGame g)
            {
                fit = Mathf.Min(1f, 186f / g.Title.H);
                y = 852f - g.Title.H * fit / 2f;
            }
            if (_launching != null && _launching != SelectedScene) return;
            if (_oldTitle != null && _titleAge < 0.10f)
            {
                float k = _titleAge / 0.10f;
                Stand(_oldTitle);
                _back.Pic(_oldTitle.Title, x, y, HomePaint.A(Color.white, 1f - k), fit * (1f - 0.12f * k));
                return;
            }
            if (_title == null) return;
            Stand(_title);
            float a = Mathf.Max(0f, _titleAge - 0.10f), pop = 1f - 0.45f * Mathf.Exp(-a * 13f) * Mathf.Cos(a * 21f);
            float go = push * push * (3f - 2f * push);
            y = Mathf.Lerp(y, 520f, go);
            _back.Pic(_title.Title, x, y, HomePaint.A(Color.white, Mathf.Clamp01(a / 0.06f)), fit * pop * (1f + 0.28f * go));
            if (push <= 0.6f) return;
            // the game is on its way: three small balls, one after another
            for (int i = 0; i < 3; i++)
            {
                float hop = Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 6.5f - i * 0.8f));
                _back.Disc(x + (i - 1) * 46f, 690f - hop * 20f, 12f, HomePaint.A(i == 0 ? HomePaint.Sun : i == 1 ? HomePaint.Coral : Color.white, (push - 0.6f) / 0.4f));
            }
        }

        /// <summary>
        /// The one thing to say now: play (OK, or both hands up once the camera knows the player), where to stand, or that the game is in Game Pass. The small person on its left end moves as the
        /// player does; when they only stand there for a while it shows them what to do.
        /// </summary>
        void DrawPill(float w, float dt)
        {
            if (_shown.Count == 0) return;
            var game = _shown[SelectedGame];
            var state = PlayerGate.State(_input);
            var g = _input != null ? _input.Gestures : null;
            if (g != null) g.PlacementShownFrame = Time.frameCount;
            bool body = state is GateState.Ready or GateState.Calibrating or GateState.Placing;
            bool placing = body && g.Placement.Blocks, locked = game.Access == Access.Locked;
            string text = locked && !placing ? "Game Pass"
                : placing ? g.Placement.Issue switch
                {
                    PlacementIssue.MoveLeft => MoveLeft,
                    PlacementIssue.MoveRight => MoveRight,
                    _ => StepBack,
                }
                : state == GateState.Calibrating ? T("Qëndro drejt", "Stand still")
                : state == GateState.Ready ? T("Ngri duart", "Hands up")
                : T("Luaj", "Play");
            if (text != _pillText || game != _pillGame)
            {
                (_pillGame, _pillText) = (game, text);
                _pillAge = 0f;
            }
            _pillAge += dt;
            const float y = 914f, h = 88f, disc = 58f;
            const int size = 42;
            bool count = !placing && state != GateState.Calibrating;
            float words = _back.Width(text, size), players = count ? _back.Width(game.Players, 34) + 62f : 0f;
            float want = disc * 2f - 14f + 22f + words + (count ? 34f + players : 0f) + 40f;
            _pillWide = _titleAge > 50f && _pillWide < 10f ? want : Mathf.SmoothDamp(_pillWide, want, ref _pillSpeed, 0.07f, 1e5f, Mathf.Max(dt, 1e-4f));
            bool front = Top == Sign.None;
            Color ground = !front ? HomePaint.Paper : locked && !placing ? HomePaint.Grape : placing || state == GateState.Calibrating ? HomePaint.Paper : HomePaint.Sun;
            Color ink = front && locked && !placing ? Color.white : HomePaint.Night;
            var r = new Rect(w / 2f - _pillWide / 2f, y - h / 2f, _pillWide, h);
            _back.Shade(r, 26f, 0.38f);
            _back.Round(r, h / 2f, ground);
            float cx = r.x + disc - 14f, fade = Mathf.Clamp01(_pillAge / 0.14f);
            _back.Disc(cx, y, disc, HomePaint.Night);
            var middle = new Vector2(cx, y);
            if (body && g.Body != null)
            {
                // nothing happens for a while though they could begin: it shows how
                _waits = state == GateState.Ready && !placing && !locked && !g.AreHandsUp && Mathf.Abs(g.LateralSpeed) < 0.4f ? _waits + dt : 0f;
                float show = _waits > 5f ? Mathf.Repeat(_waits - 5f, 5.5f) : -1f;
                if (show >= 0f && show < 2.4f)
                {
                    float up = Mathf.Clamp01(show / 0.45f) * Mathf.Clamp01((2.4f - show) / 0.45f);
                    _back.Showing(middle, disc, up * up * (3f - 2f * up), HomePaint.Sun);
                }
                else _back.Person(middle, disc, g.Body, Color.white);
                if (state == GateState.Calibrating && !placing) _back.Arch(cx, y, disc - 5f, 6f, Mathf.Max(0.02f, g.CalibrationProgress), HomePaint.Sun);
            }
            else if (locked) _back.Pic(HomeSheet.Lock, cx, y - 2f, Color.white, 0.72f);
            else _back.Pic(HomeSheet.Ok, cx, y, Color.white, 0.86f);
            float tx = r.x + disc * 2f - 14f + 22f;
            _back.Text(new Rect(tx, y - h / 2f, words + 20f, h), text, size, HomePaint.A(ink, fade));
            if (count)
            {
                float px = tx + words + 34f;
                _back.Disc(px - 16f, y, 3.5f, HomePaint.A(ink, 0.45f * fade));
                _back.Pic(game.Players == "1" ? HomeSheet.Person : HomeSheet.Persons, px + 24f, y - 1f, HomePaint.A(ink, 0.8f * fade), 0.50f);
                _back.Text(new Rect(px + 54f, y - h / 2f, 100f, h), game.Players, 34, HomePaint.A(ink, 0.8f * fade));
            }
            // which way to go, or that there is more to both sides
            float near = _pillWide / 2f + 52f, slide = 6f * Mathf.Sin(Time.unscaledTime * 5f);
            if (placing && g.Placement.Issue is PlacementIssue.MoveLeft or PlacementIssue.MoveRight)
            {
                int way = g.Placement.Issue == PlacementIssue.MoveLeft ? -1 : 1;
                _back.Disc(w / 2f + way * (near + slide), y, 36f, HomePaint.Sun);
                _back.Pic(way < 0 ? HomeSheet.Left : HomeSheet.Right, w / 2f + way * (near + slide), y, HomePaint.Night, 0.5f);
            }
            else if (front && _shown.Count > 1)
                for (int way = -1; way <= 1; way += 2)
                {
                    _back.Disc(w / 2f + way * near, y, 30f, HomePaint.A(HomePaint.Paper, 0.92f));
                    _back.Pic(way < 0 ? HomeSheet.Left : HomeSheet.Right, w / 2f + way * near, y, HomePaint.Night, 0.40f);
                }
        }

        float _waits;

        /// <summary>Where in the ring one is: a dot a game, the purple ones Game Pass's.</summary>
        void DrawPlaces(float w)
        {
            const float gap = 30f, y = 1016f;
            int n = _shown.Count;
            float x = w / 2f - (n - 1) * gap / 2f;
            var bar = new Rect(x - 26f, y - 17f, (n - 1) * gap + 52f, 34f);
            _back.Round(bar, 17f, HomePaint.A(HomePaint.Night, 0.42f));
            for (int i = 0; i < n; i++)
            {
                bool on = i == SelectedGame, pass = _shown[i].Pass;
                _back.Disc(x + i * gap, y, on ? 10f : 6f, on ? HomePaint.Sun : pass ? new Color(0.72f, 0.64f, 1f) : HomePaint.A(Color.white, 0.80f));
            }
        }

        void DrawInstalling(float w)
        {
            _front.Block(new Rect(-10f, -10f, w + 20f, 1100f), HomePaint.Night);
            float high = 150f;
            _front.Logo(w / 2f - HomeSheet.LogoWide * high / 2f, 340f, high, true);
            _front.Text(new Rect(0f, 560f, w, 90f), T("Tundu po përditësohet", "Tundu is updating"), 58, Color.white, TextAnchor.MiddleCenter);
            _front.Text(new Rect(0f, 640f, w, 60f), T("Mos e fik kutinë. Rifillon vetë.", "Don't switch the box off. It restarts by itself."), 34, HomePaint.A(Color.white, 0.75f), TextAnchor.MiddleCenter);
            for (int i = 0; i < 3; i++)
                _front.Disc(w / 2f + (i - 1) * 46f, 780f - 20f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 6.5f - i * 0.8f)), 12f, i == 0 ? HomePaint.Sun : i == 1 ? HomePaint.Coral : Color.white);
        }
    }
}
