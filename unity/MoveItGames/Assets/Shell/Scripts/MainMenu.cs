using System;
using MoveIt.Games;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.SceneManagement;
using static MoveIt.Games.CommonStrings;

namespace MoveIt.Shell
{
    /// <summary>
    /// The box's home screen (the app is registered as Android's HOME, so the box boots here and the remote's Home
    /// button returns here). A row of game tiles (twelve): a step to the left or right (or ← →) moves one tile, stepping back to
    /// the middle keeps it; raise both hands or press OK to play. ↓ reaches the Settings button. Settings is remote-only and shows just what a family
    /// needs. Android's own settings are hidden behind 7 presses on "Device" (like Android's developer-mode trick).
    /// Game Pass: games in Game Pass show a lock while it isn't active; choosing one (or Settings → Game Pass) opens
    /// the code screen (<see cref="GamePassPanel"/>). The signed catalog can hide a game (kill switch). App updates
    /// install here only: right after the home screen appears, or after the menu sat idle (never during a game).
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        struct Entry
        {
            public string Scene;
            public Func<string> Title;
            public Func<string> Description;
            public Color Color;
        }

        public enum SettingsItem { Wifi, GamePass, Volume, Language, Camera, Version, Device, AndroidSettings }

        static readonly Entry[] Games =
        {
            new Entry
            {
                Scene = "Runner", Color = new Color(0.2f, 0.5f, 1f),
                Title = () => T("Vrapo!", "Run!"),
                Description = () => T("Hap anash, kërce dhe ulu për të shmangur pengesat", "Step aside, jump and duck to dodge obstacles"),
            },
            new Entry
            {
                Scene = "Dress", Color = new Color(1f, 0.42f, 0.72f),
                Title = () => T("Vishu!", "Dress Up!"),
                Description = () => T("Vishu me rroba magjike në pasqyrë, pastaj dil në sfilatë", "Dress up in magic clothes in the mirror, then walk the runway"),
            },
            new Entry
            {
                Scene = "Bowling", Color = new Color(0.85f, 0.2f, 0.3f),
                Title = () => "Bowling",
                Description = () => T("Rrëzo kunjat! Deri në 4 lojtarë me radhë", "Knock down the pins! Up to 4 players taking turns"),
            },
            new Entry
            {
                Scene = "Paint", Color = new Color(0.48f, 0.38f, 1f),
                Title = () => T("Pikturo!", "Paint!"),
                Description = () => T("Pikturo me duar në TV, ose mbi veten me kamerën", "Paint on the TV with your hands, or on yourself with the camera"),
            },
            new Entry
            {
                Scene = "Sword", Color = new Color(0.27f, 0.7f, 0.36f),
                Title = () => T("Shpata!", "Swords!"),
                Description = () => T("Duelo me kalorësit mbi ujë dhe shtyji në ujë: nga liqeni deri te retë",
                                      "Duel the knights over the water and push them in: from the lake to the clouds"),
            },
            new Entry
            {
                Scene = "Boxing", Color = new Color(0.12f, 0.62f, 0.85f),
                Title = () => T("Superboks!", "Superboks!"),
                Description = () => T("Bëhu superhero në ring: mund kampionët një nga një, nga palestra deri te yjet",
                                      "Be a superhero in the ring: beat the champions one by one, from the gym to the stars"),
            },
            new Entry
            {
                Scene = "Ring", Color = new Color(0.78f, 0.22f, 0.25f),
                Title = () => T("Boks!", "Boxing!"),
                Description = () => T("Dorezat janë duart e tua: mbaju lart, gjej hapësirën dhe godit",
                                      "The gloves are your hands: keep them up, find the opening and punch"),
            },
            new Entry
            {
                Scene = "Blade", Color = new Color(0.28f, 0.5f, 0.86f),
                Title = () => T("Dueli!", "Duel!"),
                Description = () => T("Mbaje shpatën tërthor goditjes, pastaj godit: shtyje kundërshtarin nga platforma",
                                      "Hold your sword across the cut, then strike: push your rival off the platform"),
            },
            new Entry
            {
                Scene = "Tennis", Color = new Color(0.93f, 0.6f, 0.1f),
                Title = () => T("Tenis!", "Tennis!"),
                Description = () => T("Tund dorën si raketë dhe mund çiftin tjetër në tenis", "Swing your arm like a racket and beat the other pair at tennis"),
            },
            new Entry
            {
                Scene = "Volley", Color = new Color(1f, 0.72f, 0.18f),
                Title = () => T("Volejboll!", "Volleyball!"),
                Description = () => T("Prit, ngrije dhe godite topin në plazh, vetëm ose me një shok", "Receive, set and spike on the beach, alone or with a friend"),
            },
            new Entry
            {
                Scene = "Kart", Color = new Color(0.35f, 0.4f, 0.95f),
                Title = () => T("Gara!", "Race!"),
                Description = () => T("Drejto makinën me një timon në ajër, kërce te rampat, gara me shokët", "Steer your kart with a wheel in the air, jump at the ramps, race your friends"),
            },
            new Entry
            {
                Scene = "Arcade", Color = new Color(0.62f, 0.32f, 0.95f),
                Title = () => T("Lunapark!", "Fun Fair!"),
                Description = () => T("Gjashtë lojëra të shpejta: godit, prit, kap, fluturo... vetëm ose me një shok",
                                      "Six quick games: whack, slice, catch, fly... alone or with a friend"),
            },
            new Entry
            {
                Scene = "Space", Color = new Color(0.3f, 0.28f, 0.82f),
                Title = () => T("Yjet!", "Stars!"),
                Description = () => T("Fluturo si astronaut nga planeti në planet: hap krahët, mblidh yje, ulu në pistë",
                                      "Fly like an astronaut from planet to planet: open your wings, catch stars, land on the pad"),
            },
            new Entry
            {
                Scene = "Fairy", Color = new Color(0.95f, 0.42f, 0.72f),
                Title = () => T("Zana!", "Fairies!"),
                Description = () => T("Fluturo si zanë, vizato forma në ajër dhe hidh magji mbi krijesat e hijes",
                                      "Fly as a fairy, draw shapes in the air and cast spells on the shadow creatures"),
            },
            new Entry
            {
                Scene = "Sports", Color = new Color(0.95f, 0.45f, 0.2f),
                Title = () => T("Sporte!", "Sports!"),
                Description = () => T("Vrapo 100 metra dhe gjuaj në portë", "Run the 100 metres and shoot at goal"),
            },
        };

        const int AdminTapsNeeded = 7;
        const string CameraTestScene = "MotionDebug";
        /// <summary>A step to a side moves a tile (a lane step, 0.55 torso lengths), and hands up plays: down to the waist is enough.</summary>
        static readonly PlayArea Area = new PlayArea(BodyPart.Hips, side: 0.7f);
        /// <summary>An update waiting to install goes in after this long with no remote key and nobody in front of the camera.</summary>
        const float IdleBeforeInstall = 600f;

        BodyInput _input;
        MotionDebugOverlay _mirror;
        int _previousLane;
        int _adminTaps;
        readonly GamePassPanel _pass = new GamePassPanel();
        readonly System.Collections.Generic.List<Entry> _shown = new System.Collections.Generic.List<Entry>(Games);
        float _lastActivity;
        bool _installing;
        /// <summary>Until when (unscaled time) the "just started" install moment lasts; once per app start, not after each game.</summary>
        static float _startupInstallUntil = -1f;
        static bool _appStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()   // the editor keeps statics between Play sessions
        {
            _appStarted = false;
            _lastGame = null;
        }

        /// <summary>The game played last: back on the home screen its tile is selected again (not the default one).</summary>
        static string _lastGame;

        public int SelectedGame { get; private set; } = 1;
        public bool SettingsButtonFocused { get; private set; }
        public bool SettingsOpen { get; private set; }
        public SettingsItem SettingsFocus { get; private set; }
        public bool AdminUnlocked { get; private set; }
        public bool GamePassOpen => _pass.Open;
        /// <summary>The Game Pass code screen (tests read its focus and code).</summary>
        public GamePassPanel GamePass => _pass;

        int SettingsCount => AdminUnlocked ? 8 : 7;

        void Start()
        {
            // OnGUI uses no GUILayout: no layout event before every repaint (it ran all the home screen's code twice a
            // frame; key events still come)
            useGUILayout = false;
            _input = BodyInput.Instance != null ? BodyInput.Instance : FindAnyObjectByType<BodyInput>();
            _input?.ResetLane();
            PlayerGate.Use(_input, Area);
            _previousLane = 0;
            // the rig that lives on (this scene's own rig is a duplicate that removes itself at the end of this frame);
            // shown again here, whatever a screen left it as (the settings panel hides it before Settings → Kamera)
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror == null) _mirror = FindAnyObjectByType<MotionDebugOverlay>();
            if (_mirror != null) _mirror.Visible = true;
            // the background is the camera's clear colour: a full-screen box drawn over it cost the box's GPU ~1.5 ms a frame
            if (Camera.main != null) Camera.main.backgroundColor = Brand.Current.BackgroundColor;
            GameAudio.PlayMusic("menu");
            TunduCloud.SetBusy(false);
            TunduCloud.MarkHealthy();
            _lastActivity = Time.unscaledTime;
            if (!_appStarted)
            {
                _appStarted = true;
                _startupInstallUntil = Time.unscaledTime + 60f;
            }
            int last = _lastGame == null ? -1 : _shown.FindIndex(g => g.Scene == _lastGame);
            if (last >= 0) SelectedGame = last;
        }

        void Update()
        {
            if (_installing) return;  // the app is about to restart as the new version
            RefreshShownGames();
            TrackActivity();
            MaybeInstallUpdate();
            if (_pass.Open)
            {
                _pass.Update();
                return;
            }
            GameNavigation.HandleCommonKeys();
            if (SettingsOpen) UpdateSettings();
            else UpdateHome();
        }

        // ---------- Game Pass and updates ----------

        /// <summary>Games the catalog hides (kill switch, scheduled launch) are left out of the row.</summary>
        void RefreshShownGames()
        {
            string selected = SelectedGame < _shown.Count ? _shown[SelectedGame].Scene : null;
            _shown.Clear();
            foreach (var g in Games)
                if (TunduCloud.AccessFor(g.Scene) != Access.Hidden) _shown.Add(g);
            int index = -1;   // a loop, not FindIndex: this runs every frame and a lambda would allocate
            for (int i = 0; i < _shown.Count && index < 0; i++)
                if (_shown[i].Scene == selected) index = i;
            SelectedGame = Mathf.Clamp(index >= 0 ? index : SelectedGame, 0, Mathf.Max(0, _shown.Count - 1));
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
            if (TunduCloud.Update.state != "ready" || _pass.Open || SettingsOpen) return;
            bool startup = Time.unscaledTime < _startupInstallUntil;
            bool idle = Time.unscaledTime - _lastActivity > IdleBeforeInstall;
            if ((startup || idle) && TunduCloud.InstallNow()) _installing = true;
        }

        // ---------- home ----------

        void UpdateHome()
        {
            // A step out to the side moves one tile that way; stepping back to the middle doesn't move it back.
            // (← → also change BodyInput.Lane; those are handled as remote keys below, not as steps.)
            int lane = _input != null ? _input.Lane : 0;
            if (lane != _previousLane)
            {
                if (lane != 0 && !_input.UsingKeyboard) Select(SelectedGame + lane);
                _previousLane = lane;
            }
            if (RemoteInput.Left) Select(SelectedGame - 1);
            if (RemoteInput.Right) Select(SelectedGame + 1);
            if (RemoteInput.Down && !SettingsButtonFocused)
            {
                SettingsButtonFocused = true;
                GameAudio.Sfx("ui_move");
            }
            if (RemoteInput.Up && SettingsButtonFocused)
            {
                SettingsButtonFocused = false;
                GameAudio.Sfx("ui_move");
            }

            bool ok = RemoteInput.Confirm;
            if (SettingsButtonFocused && ok)
            {
                OpenSettings();
                return;
            }
            if ((ok || (_input != null && _input.ConfirmTriggered)) && _shown.Count > 0)
            {
                var game = _shown[SelectedGame];
                if (TunduCloud.AccessFor(game.Scene) == Access.Locked)
                {
                    GameAudio.Sfx("ui_select", vary: 0f);
                    _pass.Show(game.Title());
                }
                else
                {
                    _lastGame = game.Scene;
                    Launch(game.Scene);
                }
            }
        }

        void Select(int index)
        {
            index = Mathf.Clamp(index, 0, Mathf.Max(0, _shown.Count - 1));
            SettingsButtonFocused = false;
            if (index == SelectedGame) return;
            SelectedGame = index;
            GameAudio.Sfx("ui_move");
        }

        static void Launch(string scene)
        {
            GameAudio.Sfx("ui_select", vary: 0f);
            TunduCloud.SetBusy(true);  // MainMenu.Start clears it when we're back
            if (Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
            else Debug.LogWarning($"[MainMenu] Scene '{scene}' is not in the build settings (run MoveIt > Build All Scenes).");
        }

        // ---------- settings ----------

        void OpenSettings()
        {
            GameAudio.Sfx("ui_select", vary: 0f);
            SettingsOpen = true;
            if (_mirror != null) _mirror.Visible = false;  // it would cover the bottom of the panel
            SettingsFocus = SettingsItem.Wifi;
            _adminTaps = 0;
            AdminUnlocked = false;
        }

        void CloseSettings()
        {
            SettingsOpen = false;
            if (_mirror != null) _mirror.Visible = true;
            AdminUnlocked = false;
            _previousLane = _input != null ? _input.Lane : 0;  // ← → in settings also moved the lane; don't jump tiles
        }

        void UpdateSettings()
        {
            if (RemoteInput.Back)
            {
                GameAudio.Sfx("ui_back", vary: 0f);
                CloseSettings();
                return;
            }
            int count = SettingsCount;
            if (RemoteInput.Up) SettingsFocus = (SettingsItem)(((int)SettingsFocus + count - 1) % count);
            if (RemoteInput.Down) SettingsFocus = (SettingsItem)(((int)SettingsFocus + 1) % count);
            int step = (RemoteInput.Right ? 1 : 0) - (RemoteInput.Left ? 1 : 0);
            if (RemoteInput.Up || RemoteInput.Down || step != 0) GameAudio.Sfx("ui_move");
            if (step != 0) Adjust(SettingsFocus, step);
            if (RemoteInput.Confirm)
            {
                GameAudio.Sfx("ui_select", vary: 0f);
                Activate(SettingsFocus);
            }
        }

        void Adjust(SettingsItem item, int step)
        {
            switch (item)
            {
                case SettingsItem.Volume:
                    AndroidDevice.Volume = Mathf.Round((AndroidDevice.Volume + 0.1f * step) * 10f) / 10f;
                    break;
                case SettingsItem.Language:
                    Albanian = !Albanian;
                    break;
            }
        }

        void Activate(SettingsItem item)
        {
            switch (item)
            {
                case SettingsItem.Wifi:
                    AndroidDevice.OpenWifiSettings();
                    break;
                case SettingsItem.GamePass:
                    _pass.Show(null);
                    break;
                case SettingsItem.Language:
                    Albanian = !Albanian;
                    break;
                case SettingsItem.Version:
                    if (TunduCloud.Update.state == "ready" && TunduCloud.InstallNow()) _installing = true;
                    else TunduCloud.CheckNow();
                    break;
                case SettingsItem.Camera:
                    if (AndroidMotionService.NeedsPermission) AndroidMotionService.RequestPermission();
                    else Launch(CameraTestScene);
                    break;
                case SettingsItem.Device:
                    if (++_adminTaps >= AdminTapsNeeded) AdminUnlocked = true;
                    break;
                case SettingsItem.AndroidSettings:
                    AndroidDevice.OpenAndroidSettings();
                    break;
            }
        }

        static string Label(SettingsItem item) => item switch
        {
            SettingsItem.Wifi => "Wi-Fi",
            SettingsItem.GamePass => "Game Pass",
            SettingsItem.Volume => T("Volumi", "Volume"),
            SettingsItem.Language => T("Gjuha", "Language"),
            SettingsItem.Camera => T("Kamera", "Camera"),
            SettingsItem.Version => T("Versioni", "Version"),
            SettingsItem.Device => T("Pajisja", "Device"),
            _ => T("Cilësimet e Android-it", "Android settings"),
        };

        static string Value(SettingsItem item)
        {
            var motion = MotionSystem.Instance;
            return item switch
            {
                SettingsItem.Wifi => AndroidDevice.IsOnline ? T("I lidhur  ·  OK = ndrysho", "Connected  ·  OK = change") : T("Pa lidhje  ·  OK = lidhu", "Not connected  ·  OK = connect"),
                SettingsItem.Volume => $"‹  {Mathf.RoundToInt(AndroidDevice.Volume * 100f)}%  ›",
                SettingsItem.Language => Albanian ? "‹  Shqip  ›" : "‹  English  ›",
                SettingsItem.Camera => CameraValue(motion),
                SettingsItem.GamePass => GamePassPanel.StatusText() + "  ·  " + T("OK = fut kodin", "OK = enter a code"),
                SettingsItem.Version => $"{Application.version}  ·  " + UpdateText(),
                SettingsItem.Device => $"{AndroidDevice.Model}  ·  {AndroidDevice.OperatingSystem}",
                _ => T("Vetëm për mbështetje teknike", "Technical support only"),
            };
        }

        static string UpdateText()
        {
            var u = TunduCloud.Update;
            return u.state switch
            {
                "downloading" => T($"po shkarkohet {u.version} ({Mathf.RoundToInt(u.progress * 100f)}%)", $"downloading {u.version} ({Mathf.RoundToInt(u.progress * 100f)}%)"),
                "ready" => T($"{u.version} gati  ·  OK = instalo tani", $"{u.version} ready  ·  OK = install now"),
                "installing" => T("po instalohet…", "installing…"),
                "failed" => T("përditësimi nuk u krye, do provohet përsëri", "update failed, will retry"),
                _ => T("i fundit  ·  OK = kontrollo", "up to date  ·  OK = check"),
            };
        }

        static string CameraValue(MotionSystem motion)
        {
            var android = AndroidMotionService.Current;
            if (AndroidMotionService.NeedsPermission) return T("Pa leje  ·  OK = lejo kamerën", "No permission  ·  OK = allow camera");
            if (android.state == "no-camera") return T("Nuk ka kamerë  ·  lidh kamerën USB", "No camera  ·  plug in the USB camera");
            if (motion == null || !motion.IsConnected)
                return android.state == "error" ? T($"Gabim: {android.error}", $"Error: {android.error}") : T("Nuk u gjet  ·  OK = provo", "Not found  ·  OK = test");
            string where = string.IsNullOrEmpty(android.camera) ? "" : $"{android.camera}, ";
            string engine = string.IsNullOrEmpty(android.@delegate) ? motion.Model : $"{android.@delegate} {motion.Model}";
            return $"{where}{engine}  {motion.ServiceFps:0} fps, {motion.InferenceMs:0} ms  ·  " + T("OK = provo", "OK = test");
        }

        // ---------- drawing ----------

        GUIStyle _tileTitle, _tileText;
        GUIStyle TileTitle => _tileTitle ??= new GUIStyle(GameHud.Big) { fontSize = 76, wordWrap = false };
        GUIStyle TileText => _tileText ??= new GUIStyle(GameHud.Small);

        void OnGUI()
        {
            GUI.depth = 10;  // draw behind the skeleton mirror (lower depth = on top)
            float w = GameHud.Begin();
            var brand = Brand.Current;
            if (Camera.main == null) GameHud.Box(new Rect(0, 0, w, GameHud.Height), brand.BackgroundColor);
            DrawTopBar(w, brand);
            DrawHome(w, brand);
            if (SettingsOpen) DrawSettings(w, brand);
            if (_pass.Open) _pass.Draw(w, brand);
            if (_installing)
            {
                GameHud.Box(new Rect(0, 0, w, GameHud.Height), brand.BackgroundColor);
                GameHud.Message(w, T("Po përditësohet Tundu…", "Updating Tundu…"), T("Mos e fik kutinë. Rifillon vetë pas pak.", "Don't switch the box off. It restarts by itself shortly."));
            }
        }

        void DrawTopBar(float w, Brand brand)
        {
            GameHud.Text(new Rect(40, 20, 800, 70), brand.name, GameHud.Medium, TextAnchor.MiddleLeft, brand.PrimaryColor);
            GameHud.Text(new Rect(40, 82, 800, 40), brand.Tagline, GameHud.Small, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.7f));

            // made once a second, not every frame (a new string, the clock read through the time zone, the network's state)
            if (_status == null || Time.unscaledTime - _statusAt >= 1f || Time.unscaledTime < _statusAt)
            {
                var motion = MotionSystem.Instance;
                bool camera = motion != null && motion.IsConnected;
                _status = $"Wi-Fi: {(AndroidDevice.IsOnline ? "OK" : "—")}     {T("Kamera", "Camera")}: {(camera ? "OK" : "—")}     {DateTime.Now:HH:mm}";
                _statusAt = Time.unscaledTime;
            }
            GameHud.Text(new Rect(w - 840, 20, 800, 70), _status, GameHud.Small, TextAnchor.MiddleRight);
        }

        string _status;
        float _statusAt;

        void DrawHome(float w, Brand brand)
        {
            GameHud.Text(new Rect(0, 150, w, 70), T("Zgjidh lojën", "Choose a game"), GameHud.Medium);

            const float tileH = 400f;
            int n = Mathf.Max(1, _shown.Count);
            float gap = n > 8 ? 22f : n > 5 ? 28f : 40f;
            float tileW = Mathf.Min(520f, (w - 120f - gap * (n - 1)) / n);
            float x0 = (w - (tileW * n + gap * (n - 1))) / 2f;
            bool tilesFocused = !SettingsButtonFocused && !SettingsOpen;
            for (int i = 0; i < _shown.Count; i++)
            {
                var g = _shown[i];
                bool selected = i == SelectedGame;
                float grow = selected && tilesFocused ? 20f : 0f;
                var r = new Rect(x0 + i * (tileW + gap) - grow, 250 - grow, tileW + grow * 2, tileH + grow * 2);
                if (selected) GameHud.Box(new Rect(r.x - 8, r.y - 8, r.width + 16, r.height + 16), tilesFocused ? Color.white : new Color(1f, 1f, 1f, 0.35f));
                var c = g.Color;
                c.a = selected ? 1f : 0.55f;
                GameHud.Box(r, c);
                // more tiles on a 16:9 TV are narrower: smaller type (eight tiles are ~200 px wide, nine ~180, ten ~160,
                // eleven ~144, twelve ~130, thirteen ~118)
                TileTitle.fontSize = tileW >= 440f ? 76 : tileW >= 300f ? 60 : tileW >= 220f ? 50 : tileW >= 195f ? 36 : tileW >= 172f ? 31 : tileW >= 155f ? 27 : tileW >= 140f ? 24 : tileW >= 125f ? 21 : 19;
                TileText.fontSize = tileW >= 300f ? 32 : tileW >= 220f ? 27 : tileW >= 195f ? 23 : tileW >= 172f ? 21 : tileW >= 155f ? 19 : tileW >= 140f ? 17 : tileW >= 125f ? 15 : 14;
                float inset = tileW >= 172f ? 22f : tileW >= 155f ? 12f : tileW >= 140f ? 8f : tileW >= 125f ? 5f : 4f;
                GameHud.Text(new Rect(r.x, r.y + 40, r.width, 120), g.Title(), TileTitle);
                GameHud.Text(new Rect(r.x + inset, r.y + 190, r.width - inset * 2f, 190), g.Description(), TileText);
                if (TunduCloud.AccessFor(g.Scene) == Access.Locked)
                {
                    var badge = new Rect(r.x + 16, r.y + r.height - 64, r.width - 32, 48);
                    GameHud.Box(badge, new Color(0f, 0f, 0f, 0.45f));
                    GameHud.Text(badge, "GAME PASS", TileText, TextAnchor.MiddleCenter, brand.PrimaryColor);
                }
            }

            var button = new Rect(w / 2f - 200f, 720f, 400f, 70f);
            bool buttonFocused = SettingsButtonFocused && !SettingsOpen;
            GameHud.Box(button, buttonFocused ? brand.PrimaryColor : new Color(1f, 1f, 1f, 0.12f));
            GameHud.Text(button, T("Cilësimet", "Settings"), GameHud.Small, TextAnchor.MiddleCenter,
                buttonFocused ? brand.BackgroundColor : Color.white, shadow: !buttonFocused);

            string hint = AndroidMotionService.NeedsPermission
                ? T("Lejo kamerën: ↓ Cilësimet → Kamera", "Allow the camera: ↓ Settings → Camera")
                : PlayerGate.State(_input) switch
            {
                GateState.NoService => T("← → zgjidh,  OK luaj,  ↓ cilësimet   (kamera nuk është aktive)", "← → choose,  OK play,  ↓ settings   (camera service not running)"),
                GateState.NoPlayer => StepIn,
                GateState.Placing => PlayerGate.PlacementHint(_input),
                GateState.Calibrating => HoldStill,
                _ => PlayerGate.PlacementHint(_input)
                     ?? T("Hap majtas ose djathtas për të zgjedhur, ngri duart lart për të luajtur", "Step left or right to choose, raise both hands to play"),
            };
            // Keep clear of the skeleton mirror in the bottom-right corner.
            GameHud.Text(new Rect(40, 830, w - 680, 140), hint, GameHud.Medium);
        }

        void DrawSettings(float w, Brand brand)
        {
            GameHud.Box(new Rect(0, 0, w, GameHud.Height), new Color(0f, 0f, 0f, 0.75f));
            int count = SettingsCount;
            const float rowH = 86f, panelW = 1300f;
            float panelH = 150f + count * rowH + 90f;
            float x = (w - panelW) / 2f, y = (GameHud.Height - panelH) / 2f;
            GameHud.Box(new Rect(x, y, panelW, panelH), brand.BackgroundColor);
            GameHud.Box(new Rect(x, y, panelW, 6f), brand.PrimaryColor);
            GameHud.Text(new Rect(x + 50, y + 30, panelW - 100, 90), T("Cilësimet", "Settings"), GameHud.Medium, TextAnchor.MiddleLeft);

            for (int i = 0; i < count; i++)
            {
                var item = (SettingsItem)i;
                var row = new Rect(x + 30, y + 140 + i * rowH, panelW - 60, rowH - 10);
                bool focused = item == SettingsFocus;
                GameHud.Box(row, focused ? brand.PrimaryColor : new Color(1f, 1f, 1f, 0.06f));
                var textColor = focused ? brand.BackgroundColor : Color.white;
                GameHud.Text(new Rect(row.x + 24, row.y, 420, row.height), Label(item), GameHud.Small, TextAnchor.MiddleLeft, textColor, shadow: !focused);
                GameHud.Text(new Rect(row.x + 440, row.y, row.width - 464, row.height), Value(item), GameHud.Small, TextAnchor.MiddleRight, textColor, shadow: !focused);
            }

            GameHud.Text(new Rect(x, y + panelH - 80, panelW, 60),
                T("↑ ↓ lëviz    ← → ndrysho    OK zgjidh    MBRAPA mbyll", "↑ ↓ move    ← → change    OK select    BACK close"),
                GameHud.Small, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
        }
    }
}
