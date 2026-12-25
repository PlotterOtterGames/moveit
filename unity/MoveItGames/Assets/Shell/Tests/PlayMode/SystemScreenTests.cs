using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using MoveIt.Games;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MoveIt.Shell.Tests
{
    /// <summary>
    /// What is the same around every game, with the remote's keys only: the pause (Back, Home), the way home behind the curtain, "plug the camera in", the first start, the photos. Pictures as on
    /// the TV go to unity/captures/system/*.png.
    /// </summary>
    public class SystemScreenTests
    {
        Keyboard _keyboard;
#if UNITY_EDITOR
        InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif
        InputSettings.BackgroundBehavior _background;
        readonly List<InputDevice> _realKeyboards = new List<InputDevice>();
        bool _albanian, _needed;
        float _volume;
        string _photos;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");
#endif
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var device in InputSystem.devices)
                if (device is Keyboard && device.enabled) _realKeyboards.Add(device);
            foreach (var device in _realKeyboards) InputSystem.DisableDevice(device);
            _keyboard = InputSystem.AddDevice<Keyboard>("Test remote");
            _keyboard.MakeCurrent();
            _albanian = CommonStrings.Albanian;
            _needed = FirstStart.Needed;
            _volume = AudioListener.volume;
            AudioListener.volume = 0f;
            CommonStrings.Albanian = true;
            BuildKind.IsAdmin = true;
            MainMenu.NoIntro = true;
            HomeButton.Take();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            AndroidMotionService.Pretend("editor");
            PhotosPanel.Use(null);
            if (_photos != null && Directory.Exists(_photos)) Directory.Delete(_photos, true);
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            BuildKind.Forget();
            CommonStrings.Albanian = _albanian;
            FirstStart.Needed = _needed;
            AudioListener.volume = _volume;
            MainMenu.NoIntro = false;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
#endif
            InputSystem.settings.backgroundBehavior = _background;
            if (_keyboard != null) InputSystem.RemoveDevice(_keyboard);
            foreach (var device in _realKeyboards) InputSystem.EnableDevice(device);
            _realKeyboards.Clear();
            yield return null;
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        static IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

        static IEnumerator Until(Func<bool> so, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!so() && Time.realtimeSinceStartup < until) yield return null;
        }

        static IEnumerator Picture(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/system"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
        }

        /// <summary>The pause card on the TV with nothing of the game's over it: its paper is seen all along its edge and between the buttons.</summary>
        static IEnumerator NothingLiesOverTheCard(string what)
        {
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            var at = new List<Vector2Int>();
            for (int y = 430; y < 790; y += 40) at.AddRange(new[] { new Vector2Int(450, y), new Vector2Int(1470, y) });
            for (int x = 480; x < 1450; x += 40) at.Add(new Vector2Int(x, 812));
            for (int y = 500; y < 760; y += 20) at.AddRange(new[] { new Vector2Int(795, y), new Vector2Int(1125, y) });
            Color32 paper = HomePaint.Paper;
            var over = at.Where(p =>
            {
                Color32 c = t.GetPixel(p.x, t.height - 1 - p.y);
                return Mathf.Max(Mathf.Abs(c.r - paper.r), Mathf.Abs(c.g - paper.g), Mathf.Abs(c.b - paper.b)) > 6;
            }).ToArray();
            Assert.AreEqual(1920, t.width, "a TV's picture");
            Object.Destroy(t);
            Assert.IsEmpty(over, $"{what}: something is drawn over the card");
        }

        static string Scene => SceneManager.GetActiveScene().name;
        static SystemScreen Screen_ => SystemScreen.Instance;

        IEnumerator Open(string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return null;
            Assert.AreEqual(scene, Scene);
            yield return Wait(1.2f);
        }

        /// <summary>
        /// A round of each game: Back stops it whole and shows the card, Back again goes on after the count, "home" goes home with nothing left standing still.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator EveryGame_StandsStill_GoesOn_AndGoesHome(
            [Values("Runner", "Blade", "Volley", "Arcade", "Iks", "Ring", "Tennis", "Dress")] string game)
        {
            yield return Open(game);
            Assert.IsFalse(GamePause.InPlay, "on its title nothing would be lost");
            for (int i = 0; i < 12 && !GamePause.InPlay; i++)
            {
                yield return Press(game == "Dress" ? Key.S : Key.Enter);
                yield return Until(() => GamePause.InPlay, 0.7f);
            }
            Assert.IsTrue(GamePause.InPlay, "a round began");
            yield return Wait(1.5f);
            float scale = Time.timeScale;

            yield return Press(Key.Escape);
            Assert.AreEqual(GamePause.Reason.Asked, GamePause.Why, "Back asks");
            Assert.AreEqual(game, Scene, "and doesn't leave");
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(AudioListener.pause);
            float clock = Time.time;
            yield return Wait(0.6f);
            Assert.AreEqual(clock, Time.time, "the world stands still");
            yield return Picture($"pause_{game}");
            yield return NothingLiesOverTheCard(game);

            yield return Press(Key.Escape);
            Assert.IsFalse(GamePause.Open, "Back once more goes on");
            Assert.Greater(GamePause.Count, 0f, "after a count");
            Assert.AreEqual(0f, Time.timeScale, "still standing");
            yield return Wait(0.35f);
            if (game is "Runner" or "Ring") yield return Picture($"count_{game}");
            yield return Until(() => !GamePause.Blocks, 4f);
            yield return null;
            Assert.AreEqual(scale, Time.timeScale, 0.7f, "it runs again");
            Assert.Greater(Time.timeScale, 0f);
            Assert.IsFalse(AudioListener.pause);
            Assert.AreEqual(game, Scene);
            yield return Wait(0.8f);

            if (!GamePause.InPlay) yield break;     // (it was over by itself meanwhile)
            HomeButton.Press();
            yield return null;
            yield return null;
            Assert.IsTrue(GamePause.Open, "the remote's Home asks too");
            Assert.AreEqual(SystemScreen.Button.Home, Screen_.Buttons[Screen_.Focus], "with home lit");
            yield return Press(Key.Enter);
            yield return Until(() => Scene == "Menu", 15f);
            Assert.AreEqual("Menu", Scene, "home");
            yield return null;
            Assert.IsFalse(GamePause.Blocks);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(AudioListener.pause);
            yield return Until(() => Screen_.Curtain <= 0f, 3f);
            Assert.AreEqual(0f, Screen_.Curtain, "the curtain is up again");
        }

        /// <summary>The games on the developer's shelf: Back asks there too, and "home" goes home.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheShelfsGames_AskToo([Values("Space", "Kart", "Sports", "Bowling", "Boxing", "Sword")] string game)
        {
            yield return Open(game);
            yield return Press(Key.Escape);
            Assert.AreEqual(GamePause.Reason.Asked, GamePause.Why);
            yield return Wait(0.5f);
            yield return Picture($"pause_{game}");
            yield return NothingLiesOverTheCard(game);
            yield return Press(Key.RightArrow);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            yield return Until(() => Scene == "Menu", 20f);
            Assert.AreEqual("Menu", Scene);
            Assert.AreEqual(1f, Time.timeScale);
        }

        /// <summary>Pikturo!: an empty sheet has nothing to lose, a painted one has; nothing runs away there, so no count.</summary>
        [UnityTest]
        public IEnumerator APainting_IsAskedFor_WithoutACount()
        {
            yield return Open("Paint");
            Assert.IsFalse(GamePause.InPlay);
            var game = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).First(m => m.GetType().Name == "PaintGame");
            game.GetType().GetProperty("StrokeCount").SetValue(game, 1);
            yield return null;
            yield return Press(Key.Escape);
            Assert.IsTrue(GamePause.Open);
            yield return Press(Key.Enter);
            Assert.IsFalse(GamePause.Open);
            yield return null;
            Assert.IsFalse(GamePause.Blocks);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual("Paint", Scene);
        }

        /// <summary>From the start: Dueli! and Boks! by their own way to their menu, the others with their scene anew; OK that says so is not the game's.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator FromTheStart_IsTheGamesOwnTitle([Values("Ring", "Blade", "Runner")] string game)
        {
            yield return Open(game);
            for (int i = 0; i < 12 && !GamePause.InPlay; i++)
            {
                yield return Press(Key.Enter);
                yield return Until(() => GamePause.InPlay, 0.7f);
            }
            yield return Wait(0.6f);
            yield return Press(Key.Escape);
            yield return Press(Key.RightArrow);
            Assert.AreEqual(SystemScreen.Button.FromStart, Screen_.Buttons[Screen_.Focus]);
            yield return Press(Key.Enter);
            yield return Until(() => GameNavigation.GoingTo == null, 15f);
            yield return Wait(0.7f);
            Assert.AreEqual(game, Scene);
            Assert.IsFalse(GamePause.InPlay, "its title");
            Assert.AreEqual(1f, Time.timeScale);
            yield return Press(Key.Escape);
            yield return Until(() => Scene == "Menu", 15f);
            Assert.AreEqual("Menu", Scene, "on a title Back goes home at once");
        }

        [UnityTest]
        public IEnumerator TheCamera_PulledOut_TheGameWaits_AndGoesOnWhenItIsBack()
        {
            yield return Open("Runner");
            AndroidMotionService.Pretend("no-camera");
            yield return Until(() => GamePause.Open, 4f);
            Assert.AreEqual(GamePause.Reason.Camera, GamePause.Why);
            yield return Wait(0.9f);
            yield return Picture("camera_out");
            AndroidMotionService.Pretend("running");
            yield return Until(() => !GamePause.Open, 2f);
            Assert.IsFalse(GamePause.Open, "plugged in: on its way by itself");
            yield return null;
            Assert.IsFalse(GamePause.Blocks, "a title needs no count");

            // the developer may go on without one; a family can only go home
            AndroidMotionService.Pretend("no-camera");
            yield return Until(() => GamePause.Open, 4f);
            CollectionAssert.Contains(Screen_.Buttons, SystemScreen.Button.Without);
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            Assert.IsFalse(GamePause.Open);
            yield return Wait(1.6f);
            Assert.IsFalse(GamePause.Open, "and it doesn't ask again");
            BuildKind.IsAdmin = false;
            yield return Open("Iks");
            yield return Until(() => GamePause.Open, 4f);
            CollectionAssert.AreEqual(new[] { SystemScreen.Button.Home }, Screen_.Buttons);
            AndroidMotionService.Pretend("no-permission");
            yield return Wait(0.6f);
            Assert.AreEqual(SystemScreen.Button.Allow, Screen_.Buttons[0]);
            yield return Picture("camera_not_allowed");
            yield return Press(Key.Escape);
            yield return Until(() => Scene == "Menu", 15f);
            Assert.AreEqual("Menu", Scene);
        }

        [UnityTest]
        public IEnumerator TheFirstStart_ThreeSteps()
        {
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            yield return Wait(0.9f);
            FirstStart.Needed = true;
            typeof(MainMenu).GetField("_asksFirst", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(menu, true);
            yield return Wait(0.6f);
            Assert.IsTrue(menu.First.Open);
            Assert.AreEqual(FirstStart.Step.Language, menu.First.Now);
            yield return Picture("first_language");
            yield return Press(Key.RightArrow);
            yield return Press(Key.Enter);
            Assert.IsFalse(CommonStrings.Albanian, "English");
            Assert.AreEqual(FirstStart.Step.Wifi, menu.First.Now);
            yield return Press(Key.Escape);
            Assert.AreEqual(FirstStart.Step.Language, menu.First.Now, "Back is a step back");
            yield return Press(Key.LeftArrow);
            yield return Press(Key.Enter);
            Assert.IsTrue(CommonStrings.Albanian, "back, and Shqip");
            yield return Wait(0.5f);
            yield return Picture("first_wifi");
            yield return Press(Key.Enter);
            Assert.AreEqual(FirstStart.Step.Camera, menu.First.Now);
            yield return Wait(0.6f);
            yield return Picture("first_camera");
            // somebody steps in: too close, then well (fake_sender's body before a drawn room)
            int control = CameraFeed.ControlPort;
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, 5052);
            motion.enabled = true;
            string service = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            var sender = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(service, ".venv/Scripts/python.exe"),
                $"fake_sender.py --script place --port 5052 --once --video-control-port {control}") { WorkingDirectory = service, UseShellExecute = false, CreateNoWindow = true });
            try
            {
                yield return Until(() => { var g = Object.FindAnyObjectByType<BodyGestures>(); return g != null && g.HasPlayer && g.Placement.Blocks; }, 12f);
                yield return Wait(0.8f);
                yield return Picture("first_camera_close");
                yield return Until(() => menu.First.Seen, 25f);
                Assert.IsTrue(menu.First.Seen, "seen from head to knees");
                yield return Wait(0.3f);
                yield return Picture("first_camera_seen");
            }
            finally
            {
                if (!sender.HasExited) sender.Kill();
            }
            AndroidMotionService.Pretend("no-camera");
            yield return Wait(0.6f);
            yield return Picture("first_camera_out");
            HomeButton.Press();
            yield return null;
            yield return null;
            Assert.IsTrue(menu.First.Open, "Home doesn't lose the first questions");
            yield return Press(Key.Enter);
            Assert.IsFalse(menu.First.Open);
            Assert.IsFalse(FirstStart.Needed, "never again");
            yield return Wait(0.4f);
            // the row's own keys work again
            string was = menu.SelectedScene;
            yield return Press(Key.RightArrow);
            Assert.AreNotEqual(was, menu.SelectedScene);
        }

        [UnityTest]
        public IEnumerator Photos_AreShown_AndDeleted()
        {
            _photos = Path.Combine(Path.GetTempPath(), "tundu-photos-test");
            if (Directory.Exists(_photos)) Directory.Delete(_photos, true);
            Directory.CreateDirectory(Path.Combine(_photos, "wall"));
            string brand = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../brand"));
            var some = Directory.GetFiles(brand, "*.png", SearchOption.AllDirectories).Where(f => new FileInfo(f).Length is > 200000 and < 3000000).Take(4).ToArray();
            Assert.IsNotEmpty(some);
            for (int i = 0; i < 10; i++) File.Copy(some[i % some.Length], Path.Combine(_photos, $"tundu-{(i % 3 == 0 ? "vishu-" : "")}20261224-2015{i:00}-120.png"));
            File.WriteAllBytes(Path.Combine(_photos, "wall", "20261224-201509-133.jpg"), new byte[] { 1 });
            File.WriteAllBytes(Path.Combine(_photos, "wall", "20261224-201508-133.jpg"), new byte[] { 1 });
            PhotosPanel.Use(_photos);
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            yield return Wait(0.9f);
            yield return Press(Key.UpArrow);
            yield return Press(Key.Enter);
            for (int i = 0; i < 5; i++) yield return Press(Key.DownArrow);
            Assert.AreEqual(MainMenu.SettingsItem.Photos, menu.SettingsFocus);
            yield return Wait(0.4f);
            yield return Picture("settings_photos");
            yield return Press(Key.Enter);
            Assert.IsTrue(menu.Photos.Open);
            Assert.AreEqual(10, menu.Photos.Count);
            yield return Wait(2.5f);
            yield return Picture("photos");
            yield return Press(Key.Enter);
            Assert.IsTrue(menu.Photos.Large);
            yield return Wait(1f);
            yield return Picture("photo_large");
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Assert.IsTrue(menu.Photos.Asking, "it asks first");
            Assert.AreEqual(10, menu.Photos.Count);
            yield return Wait(0.2f);
            yield return Picture("photo_asks");
            yield return Press(Key.Enter);
            Assert.AreEqual(9, menu.Photos.Count, "one less");
            Assert.IsFalse(File.Exists(Path.Combine(_photos, "tundu-vishu-20261224-201509-120.png")), "the newest");
            Assert.IsFalse(File.Exists(Path.Combine(_photos, "wall", "20261224-201509-133.jpg")), "with its small copy");
            Assert.IsTrue(File.Exists(Path.Combine(_photos, "wall", "20261224-201508-133.jpg")), "and no other's");
            yield return Press(Key.Escape);
            Assert.IsFalse(menu.Photos.Large);
            for (int i = 0; i < 3; i++) yield return Press(Key.DownArrow);
            Assert.AreEqual(-1, menu.Photos.Focus, "all of them");
            yield return Press(Key.Enter);
            Assert.AreEqual(9, menu.Photos.Count);
            yield return Press(Key.Escape);
            Assert.IsTrue(menu.Photos.Open, "Back takes the question away, not the photos");
            Assert.IsFalse(menu.Photos.Asking);
            yield return Press(Key.Enter);
            yield return Press(Key.Enter);
            Assert.AreEqual(0, menu.Photos.Count);
            Assert.IsEmpty(Directory.GetFiles(_photos, "*", SearchOption.AllDirectories));
            yield return Wait(0.3f);
            yield return Picture("photos_none");
            yield return Press(Key.Escape);
            Assert.IsTrue(menu.SettingsOpen, "back in Settings");
        }
    }
}
