using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Blade
{
    public enum BladeModeKind { Menu = -1, Duel = 0, Cut = 1 }

    /// <summary>One of Dueli!'s games (or its menu): what happens each frame, what's on the screen.</summary>
    public abstract class BladeMode
    {
        protected readonly BladeGame G;
        protected BladeMode(BladeGame game) { G = game; }
        /// <summary>How many people play.</summary>
        public virtual int People => 1;
        /// <summary>The screen is in two halves just now.</summary>
        public virtual bool Split => false;
        /// <summary>It waits because somebody it needs isn't there.</summary>
        public bool Waiting { get; protected set; }
        public abstract void Step(float dt);
        public abstract void Draw(BladeHud hud);
        public virtual void Leave() { }
        protected static float Smooth(float per, float dt) => 1f - Mathf.Exp(-per * dt);
    }

    /// <summary>
    /// Dueli! (a fresh game on Wii Sports Resort's Swordplay: docs/wii-sword.md; the rules since 2026-12-16, everything else since
    /// 2026-12-22): the duel (<see cref="BladeDuelMode"/>), the cutting (<see cref="BladeCutMode"/>) and the menu they start from
    /// (<see cref="BladeMenuMode"/>). This is the house they live in: the
    /// people in front of the camera, the stage, the effects, the sounds, the screen, the cameras.
    /// </summary>
    public sealed class BladeGame : MonoBehaviour
    {
        [SerializeField] BladeKit kit;

        /// <summary>The person's side plays itself (PerfLab autoplay=1, the P key, tests).</summary>
        public static bool Autoplay;
        /// <summary>Tests: the scene opens straight on this (null = the menu).</summary>
        public static BladeModeKind? StartWith;
        public static int StartOpponent = -1, StartPeople = 1;
        /// <summary>Tests: nothing is remembered.</summary>
        public static bool Saving = true;

        public BladeKit Kit => kit;
        public BladeStage Stage { get; private set; }
        public BladeFx Fx { get; private set; }
        public BladeHud Hud { get; private set; }
        public BladeSounds Sounds { get; private set; }
        public BladeProgress Progress { get; private set; }
        public readonly BladePlayer[] Players = { new BladePlayer(0), new BladePlayer(1) };
        public BladeMode Mode { get; private set; }
        public BladeModeKind Kind { get; private set; } = BladeModeKind.Menu;
        /// <summary>Tests: the first person's side holds this, whatever the camera or keys say.</summary>
        public DuelInput? HeldForTests;
        public Camera View => _camera;
        /// <summary>Seconds since the game opened.</summary>
        public float Clock { get; private set; }

        public BladeDuelMode Duelling => Mode as BladeDuelMode;
        public BladeDuel Duel => Duelling?.Duel;
        public int CameraCuts => Players[0].CameraCuts;
        public string InputSource => Autoplay ? "autoplay" : Players[0].Source;
        public BladeReader Reader => Players[0].Reader;
        public bool Waiting => Mode != null && Mode.Waiting;
        public PlayerSlots Slots => _slots;

        Camera _camera, _second;
        readonly PlayerSlots _slots = new PlayerSlots { Area = new PlayArea(BodyPart.Hips, side: 0.2f, above: 0.2f) };
        int _people = 1;
        bool _lab, _details, _mirrorWasVisible = true;
        MotionDebugOverlay _mirror;
        GUIStyle _small;
        const string Saved = "blade.progress";

        void Start()
        {
            useGUILayout = false;
            _lab = PerfSwitches.Get("autoplay") == "1";
            Autoplay |= _lab;
            _details = PerfSwitches.Get("hud") == "full";
            Progress = BladeProgress.Load(Saving ? PlayerPrefs.GetString(Saved, "") : "", BladeRoster.Opponents.Length);
            _camera = Camera.main;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.nearClipPlane = 0.10f;
            _camera.farClipPlane = 900f;
            Stage = new BladeStage(kit, transform);
            Fx = new BladeFx(transform, kit.effects);
            Hud = new BladeHud(kit.ui, kit.cards);
            Sounds = new BladeSounds(gameObject);
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null) _mirrorWasVisible = _mirror.Visible;
            _busyAt = Time.unscaledTime;   // (the menu rests only after a while with nobody there, not as it opens)
            string game = PerfSwitches.Get("game");
            int.TryParse(PerfSwitches.Get("opponent"), out int foe);
            int people = PerfSwitches.Get("mode") == "versus" ? 2 : StartPeople;
            if (StartWith.HasValue) Open(StartWith.Value, Mathf.Max(0, StartOpponent), people);
            else if (_lab || game != "") Open(game == "cut" ? BladeModeKind.Cut : BladeModeKind.Duel, foe, people);
            else Open(BladeModeKind.Menu);
        }

        void OnDestroy()
        {
            if (_lab) Autoplay = false;
            if (_mirror != null) _mirror.Visible = _mirrorWasVisible;
            BoxGraphics.FpsSetElsewhere = false;
            BoxGraphics.SetSplit(false);
            AndroidMotionService.SetFocus(0);
            if (_people > 1) AndroidMotionService.SetPeople(1);
            Mode?.Leave();
            Fx?.Destroy();
            Hud?.Dispose();
        }

        /// <summary>One of the games against (or at) <paramref name="level"/>, for one or two; or the menu.</summary>
        public void Open(BladeModeKind kind, int level = 0, int people = 1)
        {
            Mode?.Leave();
            Fx.Clear();
            Hud.NoWord();
            Hud.ClearRounds();
            Hud.Fade(0.4f);
            foreach (var p in Players) p.Reset();
            var before = Kind;
            Kind = kind;
            Mode = kind switch
            {
                BladeModeKind.Duel => new BladeDuelMode(this, level, people),
                BladeModeKind.Cut => new BladeCutMode(this, level, people),
                _ => new BladeMenuMode(this, before),
            };
            People(Mode.People);
            BoxGraphics.SetSplit(kind == BladeModeKind.Duel && people > 1);   // (two halves, each a little softer on the box)
        }

        /// <summary>Tests and the number keys: a duel against this one.</summary>
        public void NewMatch(int opponent) => Open(BladeModeKind.Duel, opponent);

        public void Save()
        {
            if (!Saving || Autoplay) return;
            PlayerPrefs.SetString(Saved, Progress.Save());
            PlayerPrefs.Save();
        }

        void People(int n)
        {
            if (n == _people) return;
            _people = n;
            _slots.Clear();
            var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
            if (n == 1) AndroidMotionService.SetPeople(1, keep: body != null ? body.ServiceTrack : 0);
            else AndroidMotionService.SetPeople(2, BoxGraphics.Current.TwoPlayerRuns);
        }

        const float RestsAfter = 30f;
        float _busyAt;

        /// <summary>On the box it keeps its 60 frames a second while someone fights (the sword follows the hand closer); with nobody
        /// there it rests at 30 (the menu after half a minute at 10), and a split screen (everything drawn twice) runs at 30.</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            bool quiet = Kind == BladeModeKind.Menu || Waiting && Players[0].UnseenFor > 10f || _people == 2 && Kind == BladeModeKind.Duel;
            float now = Time.unscaledTime;
            if (Players[0].UnseenFor < 1f || Keyboard.current != null && Keyboard.current.anyKey.isPressed || RemoteInput.Confirm || Kind != BladeModeKind.Menu) _busyAt = now;
            int fps = now - _busyAt > RestsAfter ? 10 : quiet ? 30 : 60;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        void Update()
        {
            KeepPace();
            if (GameNavigation.HandleCommonKeys()) return;
            if (RemoteInput.BackNotBackspace)
            {
                // out of a game into the menu, out of the menu home
                if (Kind != BladeModeKind.Menu && !_lab) { BladeSounds.Play("pick", 0.5f, 0.8f); Open(BladeModeKind.Menu); }
                else if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Menu") { GameNavigation.BackToMenu(); return; }
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < BladeRoster.Opponents.Length; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) NewMatch(i);
                if (kb.pKey.wasPressedThisFrame) Autoplay = !Autoplay;
                if (kb.hKey.wasPressedThisFrame) _details = !_details;
            }
            // how far ahead the sword is drawn, to compare on the TV (without a camera the arrow turns the guard)
            if (Kind != BladeModeKind.Menu && (Application.isMobilePlatform || Players[0].Source == "camera") && RemoteInput.Up) HandAhead.Next();

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            Clock += dt;
            ReadPeople(dt);
            Mode.Step(dt);
            Stage.Step(dt);
            Sounds.Step(dt, Waiting);
            Hud.Step(dt);
            bool split = Mode.Split;
            if (_second != null && _second.enabled != split) _second.enabled = split;
            _camera.rect = split ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0f, 0f, 1f, 1f);
            if (_mirror != null) _mirror.Visible = _details;
        }

        void ReadPeople(float dt)
        {
            var motion = MotionSystem.Instance;
            bool camera = motion != null && motion.IsConnected;
            if (_people == 1)
            {
                Players[0].Read(motion != null ? motion.ActiveBody : null, camera, dt);
                return;
            }
            _slots.Locked = Kind != BladeModeKind.Menu;
            if (motion != null) _slots.Update(motion.Tracker.Bodies);
            for (int i = 0; i < 2; i++) Players[i].Read(_slots[i].Body, camera, dt);
        }

        // ---- the cameras

        public Camera Half(int i)
        {
            if (i == 0) return _camera;
            if (_second == null)
            {
                var go = new GameObject("Second Camera");
                go.transform.SetParent(transform, false);
                _second = go.AddComponent<Camera>();
                _second.CopyFrom(_camera);
                _second.rect = new Rect(0.5f, 0f, 0.5f, 1f);
                _second.depth = _camera.depth + 1f;
                _second.enabled = false;
            }
            return _second;
        }

        /// <summary>A place in the world on the 1080 screen, seen by a half's camera.</summary>
        public Vector2 OnScreen(Vector3 world, int half = 0)
        {
            var c = half == 0 ? _camera : _second;
            var v = c.WorldToViewportPoint(world);
            float x = c.rect.x + v.x * c.rect.width, y = c.rect.y + v.y * c.rect.height;
            return v.z <= 0f ? new Vector2(-1000f, -1000f) : new Vector2(x * Hud.W, (1f - y) * 1080f);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Mode == null) return;
            float w = GameHud.Begin();
            Hud.Begin(w);
            Mode.Draw(Hud);
            Hud.Draw(GUI.matrix);
            if (_details) Details();
        }

        void Details()
        {
            _small ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, fontSize = 22 };
            string text = $"{InputSource}  {(Waiting ? "waiting" : "")}";
            if (Duel != null) text += "\n" + Duelling.Details();
            var r = Reader;
            if (Players[0].Source == "camera")
                text += $"\nguard {r.Guard} {r.GuardAngle:0}  sword {(r.TwoHanded ? "both" : r.SwordHand < 0 ? "L" : "R")} {r.SwordAngle:0} shown {r.SwordShown:0.0}  hands L {r.Left.Speed:0.0} R {r.Right.Speed:0.0} tl/s  cuts {CameraCuts}  jumps {r.Jumps}";
            GameHud.Text(new Rect(30f, 150f, 1300f, 700f), text, _small, TextAnchor.UpperLeft);
        }
    }
}
