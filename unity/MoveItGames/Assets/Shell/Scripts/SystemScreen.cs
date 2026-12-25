using MoveIt.Games;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.SceneManagement;
using static MoveIt.Games.CommonStrings;

namespace MoveIt.Shell
{
    /// <summary>
    /// What the box itself shows over a game, the same over every one: the pause card (go on, from the start, home), "plug the camera in" while there is none, the count before a game goes on,
    /// and the curtain between a game and the home screen. Remote only. The game stands still meanwhile (<see cref="GamePause"/>).
    /// </summary>
    public sealed class SystemScreen : MonoBehaviour
    {
        public enum Button { GoOn, FromStart, Home, Without, Allow }

        /// <summary>The camera's test shows by itself what is wrong with it.</summary>
        const string Lab = SettingsCard.CameraTestScene;
        const int Front = -1000;
        const float MissesAfter = 1.2f, CurtainFalls = 0.2f, CurtainRises = 0.3f;

        public static SystemScreen Instance { get; private set; }
        /// <summary>The buttons on the card now, and which one is lit (tests).</summary>
        public Button[] Buttons { get; private set; } = System.Array.Empty<Button>();
        public int Focus { get; private set; }
        /// <summary>How far the curtain is down (0 .. 1).</summary>
        public float Curtain { get; private set; }

        HomePaint _paint;
        float _age, _light, _missing, _closing, _behind, _openedAt;
        int _openedFrame, _arrivedFrame;
        bool _without;
        GamePause.Reason _shown;
        HomeGame _game;
        string _name;

        static readonly Button[] Asked = { Button.GoOn, Button.FromStart, Button.Home };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (Instance != null) return;
            var go = new GameObject("System Screen") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SystemScreen>();
        }

        void Awake()
        {
            useGUILayout = false;
            GameNavigation.HasCurtain = true;
            HomeButton.Look(true);
            SceneManager.sceneLoaded += Arrived;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= Arrived;
            GameNavigation.HasCurtain = false;
            _paint?.Dispose();
            if (Instance == this) Instance = null;
        }

        void Arrived(Scene scene, LoadSceneMode mode)
        {
            _without = false;
            _missing = 0f;
            _arrivedFrame = Time.frameCount;
        }

        /// <summary>The box goes to sleep, or Android's own screen comes over a round: it waits for the player. Coming back by the remote's Home is noticed here.</summary>
        void OnApplicationPause(bool away)
        {
            if (Application.platform != RuntimePlatform.Android) return;
            if (away)
            {
                if (GamePause.GameRuns && GamePause.InPlay && !GamePause.Open && PerfSwitches.Get("autoplay") != "1") Open(GamePause.Reason.Asked, false);
                return;
            }
            HomeButton.Look(false);
        }

        void Open(GamePause.Reason why, bool home)
        {
            GamePause.Ask(why, home);
            _openedAt = Time.realtimeSinceStartup;
        }

        /// <summary>
        /// Unity puts the scripts' screens in the order of their GUI.depth only as it lays them out, and a script without that pass keeps the place it had: the games' signs lay over this card. So
        /// the pass is on while something shows (it costs nothing the rest of the time).
        /// </summary>
        void LateUpdate() => useGUILayout = GamePause.Open || GamePause.Count > 0f || Curtain > 0f || _closing > 0f;

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Drape(dt);
            if (GameNavigation.GoingTo != null) return;
            WatchCamera(dt);
            GamePause.Step(dt);
            if (GamePause.Open && _shown != GamePause.Why)
            {
                _shown = GamePause.Why;
                _age = 0f;
                _light = -1f;
                _openedFrame = Time.frameCount;
                if (Time.realtimeSinceStartup - _openedAt > 0.5f) _openedAt = Time.realtimeSinceStartup;
                Buttons = _shown == GamePause.Reason.Asked ? Asked : ForCamera();
                Focus = GamePause.WantsHome ? System.Array.IndexOf(Buttons, Button.Home) : 0;
                Name();
            }
            if (!GamePause.Open)
            {
                _shown = GamePause.Reason.None;
                return;
            }
            if (HomeButton.Take())
            {
                // (the app was sent away and back by it: that opened the card just now; pressed once more it takes one home)
                if (Time.realtimeSinceStartup - _openedAt > 2f)
                {
                    GameNavigation.BackToMenu();
                    return;
                }
                Focus = System.Array.IndexOf(Buttons, Button.Home);
            }
            if (Time.frameCount > _openedFrame) Keys();
        }

        void Keys()
        {
            int to = Focus + (RemoteInput.Right ? 1 : 0) - (RemoteInput.Left ? 1 : 0);
            to = Mathf.Clamp(to, 0, Buttons.Length - 1);
            if (to != Focus)
            {
                Focus = to;
                GameAudio.Ui("ui_move");
            }
            if (RemoteInput.BackNotBackspace)
            {
                if (_shown == GamePause.Reason.Camera) Press(Button.Home);
                else Press(Button.GoOn);
            }
            else if (RemoteInput.Confirm) Press(Buttons[Focus]);
        }

        void Press(Button b)
        {
            switch (b)
            {
                case Button.GoOn:
                    GameAudio.Ui("ui_select");
                    GamePause.GoOn();
                    break;
                case Button.Without:
                    GameAudio.Ui("ui_select");
                    _without = true;
                    GamePause.GoOn();
                    break;
                case Button.FromStart:
                    GameAudio.Ui("ui_select");
                    GamePause.FromTheStart();
                    break;
                case Button.Allow:
                    GameAudio.Ui("ui_select");
                    AndroidMotionService.RequestPermission();
                    break;
                default:
                    GameNavigation.BackToMenu();
                    break;
            }
        }

        // ---------- the camera

        static string CameraState => AndroidMotionService.Current.state;
        static bool Missing => CameraState is "no-camera" or "no-permission" or "error";

        static Button[] ForCamera()
        {
            bool allow = CameraState == "no-permission", admin = BuildKind.IsAdmin;
            return allow ? new[] { Button.Allow, Button.Home } : admin ? new[] { Button.Home, Button.Without } : new[] { Button.Home };
        }

        void WatchCamera(float dt)
        {
            bool missing = Missing && !_without && GamePause.GameRuns && SceneManager.GetActiveScene().name != Lab && PerfSwitches.Get("autoplay") != "1";
            _missing = missing ? _missing + dt : 0f;
            if (GamePause.Why == GamePause.Reason.Camera)
            {
                if (!Missing)
                {
                    GameAudio.Ui("ui_select");
                    GamePause.GoOn();
                }
                else if (Buttons.Length != ForCamera().Length) _shown = GamePause.Reason.None;     // (there now, but not allowed: other buttons)
                return;
            }
            if (missing && _missing > MissesAfter && !GamePause.Open) Open(GamePause.Reason.Camera, false);
        }

        // ---------- the curtain

        void Drape(float dt)
        {
            if (GameNavigation.GoingTo != null)
            {
                Curtain = Mathf.MoveTowards(Curtain, 1f, dt / CurtainFalls);
                if (Curtain < 1f) return;
                _behind += Time.unscaledDeltaTime;
                GameNavigation.CurtainDown();
                return;
            }
            _behind = 0f;
            // (a scene's first pictures come late)
            if (Curtain > 0f && Time.frameCount > _arrivedFrame + 3) Curtain = Mathf.MoveTowards(Curtain, 0f, dt / CurtainRises);
        }

        // ---------- drawing

        void Name()
        {
            string scene = SceneManager.GetActiveScene().name;
            _game = System.Array.Find(HomeGames.Row, g => g.Scene == scene);
            _name = _game == null ? System.Array.Find(HomeGames.Shelf, g => g.Scene == scene).Name : null;
        }

        void OnGUI()
        {
            GUI.depth = Front;
            if (Event.current.type != EventType.Repaint) return;
            bool card = GamePause.Open && _shown != GamePause.Reason.None, count = GamePause.Count > 0f;
            _closing = card ? 1f : Mathf.MoveTowards(_closing, 0f, Time.unscaledDeltaTime / 0.14f);
            if (!card && !count && Curtain <= 0f && _closing <= 0f) return;
            if (_paint == null)
            {
                var kit = SystemKit.Kit;
                if (kit == null || kit.sheet == null) return;
                _paint = new HomePaint(kit);
            }
            float w = GameHud.Begin(), dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _paint.Begin();
            if (card || _closing > 0f)
            {
                _age += dt;
                float dim = card ? Mathf.Clamp01(_age / 0.16f) : _closing;
                _paint.Block(new Rect(-10f, -10f, w + 20f, 1100f), HomePaint.A(HomePaint.Night, 0.55f * dim));
            }
            if (card)
            {
                float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.28f), 3f);
                _paint.Fade = Mathf.Clamp01(_age / 0.14f) * (1f - Curtain);      // (words lie over the curtain)
                _paint.Down = (1f - e) * 80f;
                if (_shown == GamePause.Reason.Asked) DrawPause(w, dt);
                else DrawCamera(w, dt);
                _paint.Fade = 1f;
                _paint.Down = 0f;
            }
            else if (count) DrawCount(w);
            if (Curtain > 0f) DrawCurtain(w);
            _paint.End();
        }

        static string Words(Button b) => b switch
        {
            Button.GoOn => T("Vazhdo", "Go on"),
            Button.FromStart => T("Nga fillimi", "From the start"),
            Button.Without => T("Pa kamerë", "Without it"),
            Button.Allow => T("Lejo kamerën", "Allow the camera"),
            _ => T("Dil", "Home"),
        };

        static HomePicture Sign(Button b) => b switch
        {
            Button.GoOn => HomeSheet.Play,
            Button.FromStart => HomeSheet.Again,
            Button.Without => HomeSheet.Play,
            Button.Allow => HomeSheet.Camera,
            _ => HomeSheet.House,
        };

        void DrawPause(float w, float dt)
        {
            const float wide = 1080f, high = 500f, y = 330f;
            var card = new Rect((w - wide) / 2f, y, wide, high);
            _paint.Shade(card, 60f, 0.5f, 18f);
            _paint.Round(card, 48f, HomePaint.Paper);
            if (_game != null)
            {
                float fit = Mathf.Min(1.1f, 200f / _game.Title.H);
                _paint.Pic(_game.Title, w / 2f, y + 22f, Color.white, fit);
            }
            else _paint.Text(new Rect(card.x, y + 26f, wide, 100f), _name ?? "Tundu", 62, HomePaint.Night, TextAnchor.MiddleCenter);
            Row(card, y + 150f, 300f, 290f, 28f, dt);
        }

        /// <summary>The card's big buttons side by side.</summary>
        void Row(Rect card, float y, float wide, float high, float gap, float dt)
        {
            int n = Buttons.Length;
            float x0 = card.center.x - (n * wide + (n - 1) * gap) / 2f, want = x0 + Focus * (wide + gap);
            _light = _light < 0f ? want : Mathf.Lerp(_light, want, 1f - Mathf.Exp(-dt * 26f));
            for (int i = 0; i < n; i++) _paint.Round(new Rect(x0 + i * (wide + gap), y, wide, high), 40f, HomePaint.Mist);
            _paint.Round(new Rect(_light, y, wide, high), 40f, HomePaint.Sun);
            for (int i = 0; i < n; i++)
            {
                float x = x0 + i * (wide + gap) + wide / 2f;
                bool on = i == Focus;
                float s = on ? 1f + 0.05f * Mathf.Exp(-_age * 3f) : 1f;
                if (high > 200f)
                {
                    _paint.Disc(x, y + high * 0.40f, 72f * s, on ? HomePaint.Night : HomePaint.Paper);
                    _paint.Pic(Sign(Buttons[i]), x, y + high * 0.40f, on ? Color.white : HomePaint.Night, 0.92f * s);
                    _paint.Text(new Rect(x - wide / 2f, y + high * 0.70f, wide, 70f), Words(Buttons[i]), 40, HomePaint.Night, TextAnchor.MiddleCenter);
                }
                else
                {
                    float words = _paint.Width(Words(Buttons[i]), 38), left = x - (words + 66f) / 2f;
                    _paint.Pic(Sign(Buttons[i]), left + 24f, y + high / 2f, HomePaint.Night, 0.56f);
                    _paint.Text(new Rect(left + 66f, y, words + 20f, high), Words(Buttons[i]), 38, HomePaint.Night);
                }
            }
        }

        void DrawCamera(float w, float dt)
        {
            const float wide = 1080f, high = 760f, y = 160f;
            var card = new Rect((w - wide) / 2f, y, wide, high);
            _paint.Shade(card, 60f, 0.5f, 18f);
            _paint.Round(card, 48f, HomePaint.Paper);
            SystemArt.Telly(_paint, new Vector2(w / 2f, y + 268f), 1f, CameraState == "no-camera" ? SystemArt.Cable.Out : SystemArt.Cable.In, _age);
            string text = CameraState switch
            {
                "no-permission" => T("Lejo kamerën", "Allow the camera"),
                "error" => T("Kamera nuk punon: hiqe dhe lidhe përsëri", "The camera isn't working: take it out and plug it in again"),
                _ => T("Lidhe kamerën në USB", "Plug the camera into USB"),
            };
            _paint.Text(new Rect(card.x, y + 500f, wide, 90f), text, CameraState == "error" ? 40 : 54, HomePaint.Night, TextAnchor.MiddleCenter);
            Row(card, y + 624f, 360f, 92f, 28f, dt);
        }

        /// <summary>Three, two, one: time to stand ready again.</summary>
        void DrawCount(float w)
        {
            float beats = GamePause.Count / GamePause.Beat;
            int n = Mathf.Clamp(Mathf.CeilToInt(beats), 1, GamePause.Beats);
            if (n != _said)
            {
                _said = n;
                GameAudio.Ui("ui_move", 1f, 1f + 0.12f * (GamePause.Beats - n));
            }
            float into = n - beats, pop = 1f + 0.35f * Mathf.Exp(-into * 12f);
            var at = new Vector2(w / 2f, 470f);
            _paint.Glow(at.x, at.y, 260f, HomePaint.A(HomePaint.Night, 0.5f));
            _paint.Disc(at.x, at.y, 128f * pop, HomePaint.Night);
            _paint.Arch(at.x, at.y, 113f * pop, 12f, Mathf.Clamp01(1f - into) + 0.001f, HomePaint.Sun);
            _paint.Text(new Rect(at.x - 150f, at.y - 104f, 300f, 200f), Digits[n], 150, Color.white, TextAnchor.MiddleCenter);
        }

        static readonly string[] Digits = { "0", "1", "2", "3", "4" };
        int _said;

        void DrawCurtain(float w)
        {
            float k = Curtain * Curtain * (3f - 2f * Curtain);
            _paint.Block(new Rect(-10f, -10f, w + 20f, 1100f), HomePaint.A(HomePaint.Night, k));
            if (_behind < 0.35f) return;
            for (int i = 0; i < 3; i++)
                _paint.Disc(w / 2f + (i - 1) * 46f, 560f - 20f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 6.5f - i * 0.8f)), 12f,
                            HomePaint.A(i == 0 ? HomePaint.Sun : i == 1 ? HomePaint.Coral : Color.white, Mathf.Clamp01((_behind - 0.35f) / 0.15f)));
        }
    }

    /// <summary>The television with the camera on it, drawn from the sheet's round shapes.</summary>
    public static class SystemArt
    {
        public enum Cable { In, Out }

        /// <summary>Its middle, how big, whether the camera's plug is in, and a clock for what moves.</summary>
        public static void Telly(HomePaint p, Vector2 at, float s, Cable cable, float t)
        {
            var body = new Rect(at.x - 250f * s, at.y - 130f * s, 500f * s, 290f * s);
            p.Round(new Rect(at.x - 90f * s, body.yMax + 22f * s, 180f * s, 20f * s), 10f * s, HomePaint.Night);
            p.Block(new Rect(at.x - 24f * s, body.yMax - 6f * s, 48f * s, 34f * s), HomePaint.Night);
            p.Round(body, 30f * s, HomePaint.Night);
            p.Round(new Rect(body.x + 16f * s, body.y + 16f * s, body.width - 32f * s, body.height - 32f * s), 18f * s, new Color(0.62f, 0.86f, 0.98f));
            // the camera on its top edge
            var c = new Vector2(at.x, body.y - 40f * s);
            p.Round(new Rect(c.x - 40f * s, body.y - 14f * s, 80f * s, 18f * s), 8f * s, HomePaint.Quiet);
            p.Round(new Rect(c.x - 66f * s, c.y - 34f * s, 132f * s, 68f * s), 34f * s, HomePaint.Coral);
            p.Disc(c.x, c.y, 24f * s, Color.white);
            p.Disc(c.x, c.y, 14f * s, HomePaint.Night);
            p.Disc(c.x + 5f * s, c.y - 5f * s, 4.5f * s, Color.white);
            // its cable, round the television to the box
            var box = new Rect(body.xMax + 70f * s, body.yMax - 60f * s, 170f * s, 60f * s);
            p.Round(box, 16f * s, HomePaint.Grape);
            p.Round(new Rect(box.x - 5f * s, box.y + 16f * s, 18f * s, 28f * s), 4f * s, HomePaint.Night);
            // (out: the plug comes, stops short, and goes in, again and again)
            float go = cable == Cable.In ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Repeat(t, 2.2f) / 0.9f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Repeat(t, 2.2f) - 1.7f) / 0.5f)));
            var plug = new Vector2(box.x - Mathf.Lerp(46f, 6f, go) * s, box.y + 30f * s);
            Vector2 a = c + new Vector2(66f * s, 0f), last = a;
            for (int i = 1; i <= 18; i++)
            {
                float k = i / 18f, u = 1f - k;
                Vector2 b = new Vector2(body.xMax + 60f * s, c.y - 10f * s), d = new Vector2(body.xMax + 6f * s, plug.y + 4f * s);
                var q = u * u * u * a + 3f * u * u * k * b + 3f * u * k * k * d + k * k * k * (plug - new Vector2(30f * s, 0f));
                p.Stroke(last, q, 8f * s, HomePaint.Quiet);
                last = q;
            }
            p.Round(new Rect(plug.x - 34f * s, plug.y - 15f * s, 34f * s, 30f * s), 7f * s, HomePaint.Night);
            p.Round(new Rect(plug.x - 4f * s, plug.y - 9f * s, 14f * s, 18f * s), 3f * s, HomePaint.Quiet);
        }
    }
}
