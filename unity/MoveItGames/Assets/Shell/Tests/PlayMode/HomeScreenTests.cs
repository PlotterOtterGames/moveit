using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
    /// The box's home screen driven with simulated TV-remote keys (D-pad = arrows, OK = Enter, Back = Esc) and with a scripted body (fake_sender --script home); a picture of every state goes to
    /// unity/captures/home/*.png, 1920 x 1080 as on the TV.
    /// </summary>
    public class HomeScreenTests
    {
        const int MotionPort = 5051;
        Keyboard _keyboard;
        Process _sender;
        MainMenu _menu;
#if UNITY_EDITOR
        InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif
        InputSettings.BackgroundBehavior _background;
        readonly List<InputDevice> _realKeyboards = new List<InputDevice>();
        bool _asFamily, _albanian;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            // By default the editor only lets keyboard input through while the Game view has focus, which made
            // this test flaky in full runs (focus is often on another window). The simulated remote must always count.
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");
#endif
            // Losing focus resets and disables keyboards by default: keep the simulated one working.
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // A keyboard of its own: with "all input goes to the game", any real keystroke on the machine (someone typing
            // in another window) replaced the whole simulated keyboard state and the test's key press was lost.
            foreach (var device in InputSystem.devices)
                if (device is Keyboard && device.enabled) _realKeyboards.Add(device);
            foreach (var device in _realKeyboards) InputSystem.DisableDevice(device);
            _keyboard = InputSystem.AddDevice<Keyboard>("Test remote");
            _keyboard.MakeCurrent();
            _asFamily = HomeAdmin.AsFamily;
            _albanian = CommonStrings.Albanian;
            HomeAdmin.AsFamily = false;
            HomeAdmin.IsAdmin = true;
            CommonStrings.Albanian = true;
            MainMenu.NoIntro = true;
            typeof(MainMenu).GetField("_lastGame", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null);
            yield return Load();
        }

        /// <summary>Bowling as the developer's shelf shows it (tools/home/shelf.py cuts it out).</summary>
        [UnityTest, Explicit]
        public IEnumerator Bowling_ForTheShelf()
        {
            SceneManager.LoadScene("Bowling");
            yield return Wait(1.2f);
            // what its camera sees, without the words
            var cam = Camera.main;
            var into = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 };
            cam.targetTexture = into;
            yield return new WaitForEndOfFrame();
            cam.Render();
            RenderTexture.active = into;
            var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/home/bowling.png")), picture.EncodeToPNG());
            Object.Destroy(into);
            Object.Destroy(picture);
        }

        IEnumerator Load()
        {
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;
            _menu = Object.FindAnyObjectByType<MainMenu>();
            Assert.IsNotNull(_menu, "Menu scene has no MainMenu");
            yield return new WaitForSecondsRealtime(0.9f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender = null;
            // The motion rig survives scene loads (DontDestroyOnLoad); remove it so other tests start clean.
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            HomeAdmin.AsFamily = _asFamily;
            HomeAdmin.Forget();
            CommonStrings.Albanian = _albanian;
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

        static IEnumerator Picture(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/home"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Row_NineGames_GoesRound_EachInItsWorld()
        {
            Assert.AreEqual(9, _menu.ShownGames);
            Assert.AreEqual("Runner", _menu.SelectedScene, "starts on Vrapo!");
            string[] scenes = { "Runner", "Dress", "Paint", "Blade", "Volley", "Arcade", "Iks", "Ring", "Tennis" };
            for (int i = 0; i < 9; i++)
            {
                Assert.AreEqual(scenes[i], _menu.SelectedScene);
                yield return Wait(0.9f);
                Assert.IsFalse(_menu.Stage.Turning, "the row has come to rest");
                Assert.IsTrue(_menu.Stage.Alive, $"{scenes[i]}: its figure moves");
                yield return Picture($"row_{i}_{scenes[i]}");
                yield return Press(Key.RightArrow);
                if (i is 0 or 6)      // on the way to the next one
                {
                    yield return Wait(0.10f);
                    yield return Picture($"turning_{i}_a");
                    yield return Wait(0.08f);
                    yield return Picture($"turning_{i}_b");
                }
            }
            Assert.AreEqual("Runner", _menu.SelectedScene, "→ from the last goes on to the first");
            yield return Press(Key.LeftArrow);
            Assert.AreEqual("Tennis", _menu.SelectedScene, "← from the first goes to the last");
            // somebody holds on to the key: every press counts, and the row is where it should be after
            for (int i = 0; i < 5; i++) yield return Press(Key.RightArrow);
            Assert.AreEqual("Volley", _menu.SelectedScene);
            yield return Wait(1.2f);
            yield return Picture("row_after_five");
        }

        [UnityTest]
        public IEnumerator Remote_Signs_Settings_GamePass()
        {
            yield return Press(Key.RightArrow);
            string chosen = _menu.SelectedScene;
            yield return Press(Key.UpArrow);
            Assert.AreEqual(MainMenu.Sign.Settings, _menu.Top, "↑ reaches the gear");
            yield return Wait(0.3f);
            yield return Picture("sign_settings");
            yield return Press(Key.LeftArrow);
            Assert.AreEqual(MainMenu.Sign.Shelf, _menu.Top, "← the key, for the developer");
            yield return Press(Key.DownArrow);
            Assert.AreEqual(MainMenu.Sign.None, _menu.Top, "↓ is back on the row");
            Assert.AreEqual(chosen, _menu.SelectedScene, "and the row hasn't moved");
            yield return Press(Key.UpArrow);
            yield return Press(Key.Enter);
            Assert.IsTrue(_menu.SettingsOpen, "OK opens Settings");
            Assert.AreEqual(MainMenu.SettingsItem.Wifi, _menu.SettingsFocus);
            yield return Wait(0.6f);
            yield return Picture("settings");

            yield return Press(Key.DownArrow);
            Assert.AreEqual(MainMenu.SettingsItem.GamePass, _menu.SettingsFocus);
            yield return Press(Key.Enter);
            Assert.IsTrue(_menu.GamePassOpen, "OK on Game Pass opens the code screen");
            var pass = _menu.GamePass;
            Assert.AreEqual(0, pass.Focus, "the keypad starts on its first key");
            yield return Wait(0.6f);
            yield return Picture("pass");
            for (int i = 0; i < 4; i++) yield return Press(Key.DownArrow);
            Assert.AreEqual(32, pass.Focus, "↓ from the first column reaches Delete, drawn under it");
            yield return Press(Key.RightArrow);
            Assert.AreEqual(33, pass.Focus, "→ from Delete reaches OK");
            yield return Press(Key.UpArrow);
            Assert.AreEqual(26, pass.Focus, "↑ from OK reaches U, drawn above it");

            // A USB keyboard types the code; the 16th character sends it (the editor simulates the server: +30 days).
            string savedPass = PlayerPrefs.GetString(TunduCloud.SimulatedPassKey, "");
            foreach (char c in "tund-utes-tkar-te2") InputSystem.QueueTextEvent(_keyboard, c);
            yield return null;
            yield return null;
            Assert.AreEqual("TUNDUTESTKARTE2", pass.Code, "typed letters count (upper-cased), dashes are skipped");
            yield return Wait(0.3f);
            yield return Picture("pass_typing");
            // a typo in the last character: caught by the check character at once, nothing is sent
            InputSystem.QueueTextEvent(_keyboard, 'S');
            yield return null;
            yield return null;
            Assert.AreEqual(16, pass.Code.Length, "a wrong code stays on screen to be corrected");
            yield return Wait(0.5f);
            yield return Picture("pass_typo");
            yield return Press(Key.Backspace);
            Assert.AreEqual("TUNDUTESTKARTE2", pass.Code, "Backspace deletes the last character");
            InputSystem.QueueTextEvent(_keyboard, 'R');
            float until = Time.realtimeSinceStartup + 3f;
            do yield return null; while (pass.Code.Length > 0 && Time.realtimeSinceStartup < until);
            Assert.AreEqual("", pass.Code, "a valid code is accepted and the field clears");
            Assert.IsTrue(TunduCloud.Pass.active, "the simulated Game Pass is active");
            yield return Wait(1.1f);
            yield return Picture("pass_ok");
            if (savedPass.Length > 0) PlayerPrefs.SetString(TunduCloud.SimulatedPassKey, savedPass);
            else PlayerPrefs.DeleteKey(TunduCloud.SimulatedPassKey);

            yield return Press(Key.Escape);
            Assert.IsFalse(_menu.GamePassOpen, "Back closes the code screen");
            Assert.IsTrue(_menu.SettingsOpen, "...and returns to Settings");

            float before = AndroidDevice.Volume;
            yield return Press(Key.DownArrow);
            Assert.AreEqual(MainMenu.SettingsItem.Volume, _menu.SettingsFocus);
            yield return Press(Key.RightArrow);
            Assert.AreEqual(Mathf.Min(1f, before + 0.1f), AndroidDevice.Volume, 0.001f, "→ raises the volume by 10%");
            yield return Press(Key.DownArrow);
            yield return Press(Key.Enter);
            Assert.IsFalse(CommonStrings.Albanian, "OK changes the language");
            yield return Wait(0.4f);
            yield return Picture("settings_english");
            yield return Press(Key.LeftArrow);
            Assert.IsTrue(CommonStrings.Albanian, "and ← back");

            for (int i = 0; i < 3; i++) yield return Press(Key.DownArrow);
            Assert.AreEqual(MainMenu.SettingsItem.Device, _menu.SettingsFocus);
            Assert.IsFalse(_menu.AdminUnlocked, "Android settings stay hidden by default");
            for (int i = 0; i < 7; i++) yield return Press(Key.Enter);
            Assert.IsTrue(_menu.AdminUnlocked, "7 × OK on Device reveals the Android settings entry");
            yield return Wait(0.4f);
            yield return Picture("settings_android");

            yield return Press(Key.Escape);
            Assert.IsFalse(_menu.SettingsOpen, "Back closes Settings");
            Assert.IsFalse(_menu.AdminUnlocked, "closing Settings hides the Android entry again");
            Assert.AreEqual(chosen, _menu.SelectedScene, "the selected game is unchanged after using → in Settings");
            AndroidDevice.Volume = before;
            yield return Wait(0.7f);
            yield return Picture("back_from_settings");
        }

        [UnityTest]
        public IEnumerator Shelf_IsTheDevelopersOnly_AndGamePassLocksForFamilies()
        {
            yield return Press(Key.UpArrow);
            yield return Press(Key.LeftArrow);
            yield return Press(Key.Enter);
            Assert.IsTrue(_menu.Shelf.Open, "OK on the key opens the shelf");
            yield return Wait(0.6f);
            yield return Picture("shelf");
            Assert.AreEqual(7, HomeGames.Shelf.Length);
            foreach (var g in HomeGames.Shelf)
            {
                Assert.IsTrue(Application.CanStreamedLevelBeLoaded(g.Scene), g.Scene);
                Assert.IsFalse(Array.Exists(HomeGames.Row, r => r.Scene == g.Scene), $"{g.Name} isn't in the row as well");
            }
            foreach (var g in HomeGames.Row) Assert.IsTrue(Application.CanStreamedLevelBeLoaded(g.Scene), g.Scene);
            // Dueli! opens for the developer; with the switch on it is locked as a family sees it
            Assert.AreEqual(Access.Play, HomeGames.AccessTo("Blade"));
            yield return Press(Key.DownArrow);
            yield return Press(Key.DownArrow);
            Assert.AreEqual(8, _menu.Shelf.Focus);
            yield return Press(Key.Enter);
            Assert.IsTrue(HomeAdmin.AsFamily);
            yield return Wait(0.3f);
            yield return Picture("shelf_switch");
            bool active = TunduCloud.Pass.active;
            if (!active) Assert.AreEqual(Access.Locked, HomeGames.AccessTo("Blade"));
            yield return Press(Key.Escape);
            Assert.IsFalse(_menu.Shelf.Open);
            yield return Press(Key.DownArrow);
            for (int i = 0; i < 3; i++) yield return Press(Key.RightArrow);
            Assert.AreEqual("Blade", _menu.SelectedScene);
            yield return Wait(1f);
            yield return Picture("locked");
            if (!active)
            {
                yield return Press(Key.Enter);
                Assert.IsTrue(_menu.GamePassOpen, "a locked game opens the code screen");
                Assert.IsFalse(_menu.Launching);
                yield return Wait(0.5f);
                yield return Picture("pass_for_game");
                yield return Press(Key.Escape);
                Assert.IsFalse(_menu.GamePassOpen || _menu.SettingsOpen, "Back is the row again");
            }
            // a family's box has no key at the top
            HomeAdmin.IsAdmin = false;
            yield return Press(Key.UpArrow);
            Assert.AreEqual(MainMenu.Sign.Settings, _menu.Top);
            yield return Press(Key.LeftArrow);
            Assert.AreEqual(MainMenu.Sign.Settings, _menu.Top, "nothing beside the gear");
            yield return Wait(0.3f);
            yield return Picture("family");
        }

        [UnityTest]
        public IEnumerator Play_TheCardComes_TheGameOpens_AndItsCardIsThereAfter()
        {
            for (int i = 0; i < 2; i++) yield return Press(Key.RightArrow);
            yield return Wait(0.8f);
            Assert.AreEqual("Paint", _menu.SelectedScene);
            yield return Press(Key.Enter);
            Assert.IsTrue(_menu.Launching);
            yield return Wait(0.22f);
            yield return Picture("into_a");
            yield return Wait(0.12f);
            yield return Picture("into_b");
            float until = Time.realtimeSinceStartup + 15f;
            while (SceneManager.GetActiveScene().name != "Paint" && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual("Paint", SceneManager.GetActiveScene().name);
            yield return Wait(0.5f);
            yield return Press(Key.Escape);
            until = Time.realtimeSinceStartup + 10f;
            while (SceneManager.GetActiveScene().name != "Menu" && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            _menu = Object.FindAnyObjectByType<MainMenu>();
            Assert.AreEqual("Paint", _menu.SelectedScene, "back on the card one played");
            yield return Wait(0.25f);
            yield return Picture("back_a");
            yield return Wait(0.8f);
            yield return Picture("back_b");
        }

        [UnityTest]
        public IEnumerator TheBox_IsSwitchedOn()
        {
            typeof(MainMenu).GetField("_appStarted", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, false);
            MainMenu.NoIntro = false;
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;
            _menu = Object.FindAnyObjectByType<MainMenu>();
            Assert.IsTrue(_menu.IntroRunning, "the first start plays the film");
            int n = 0;
            float until = Time.realtimeSinceStartup + 12f;
            while (_menu.IntroRunning && Time.realtimeSinceStartup < until)
            {
                yield return Picture($"boot_{n++:00}");
                yield return LogoStaysDark(0.09f);
            }
            Assert.IsFalse(_menu.IntroRunning, "and ends by itself");
            Assert.AreEqual("Runner", _menu.SelectedScene);
            yield return LogoStaysDark(0.4f);
            yield return Picture("boot_end");
            // again, and a key skips it
            typeof(MainMenu).GetField("_appStarted", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, false);
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;
            _menu = Object.FindAnyObjectByType<MainMenu>();
            Assert.IsTrue(_menu.IntroRunning);
            yield return Wait(0.6f);
            yield return Press(Key.Enter);
            Assert.IsFalse(_menu.IntroRunning, "a key skips it");
            Assert.IsFalse(_menu.Launching, "and does nothing else");
            // (it is white as long as the night is behind it)
            yield return Wait(0.7f);
            yield return LogoStaysDark(0.5f);
            yield return Picture("boot_skipped");
        }

        /// <summary>Every frame: on Vrapo!'s bright world the logo never shows in white (it blinked once as the film handed it over).</summary>
        IEnumerator LogoStaysDark(float seconds)
        {
            for (float until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until;)
            {
                yield return null;
                Assert.LessOrEqual(_menu.LogoWhite, _menu.IntroRunning ? 0f : 0.001f, "the logo in its corner");
            }
        }

        [UnityTest]
        public IEnumerator ABody_IsShownWhereToStand_Steps_AndPlays()
        {
            // the rig listens on a port of its own
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, MotionPort);
            motion.enabled = true;
            string service = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            string python = Path.Combine(service, ".venv/Scripts/python.exe");
            Assume.That(File.Exists(python), $"Python venv not found at {python}");
            _sender = Process.Start(new ProcessStartInfo(python, $"fake_sender.py --script home --port {MotionPort} --once --video-control-port 0")
            {
                WorkingDirectory = service, UseShellExecute = false, CreateNoWindow = true,
            });
            var said = new List<string>();
            var chosen = new List<string>();
            float until = Time.realtimeSinceStartup + 32f, standing = 0f;
            int shows = 0;
            while (!_menu.Launching && Time.realtimeSinceStartup < until)
            {
                string pill = _menu.PillText;
                if (said.Count == 0 || said[^1] != pill)
                {
                    said.Add(pill);
                    yield return Wait(0.35f);
                    yield return Picture($"body_{said.Count}");
                }
                if (chosen.Count == 0 || chosen[^1] != _menu.SelectedScene)
                {
                    chosen.Add(_menu.SelectedScene);
                    if (chosen.Count > 1) yield return Picture($"body_step_{chosen.Count}");
                }
                if (pill == "Ngri duart") standing += Time.unscaledDeltaTime;
                if (standing > 5.7f && shows == 0)
                {
                    shows++;
                    yield return Picture("body_shown_how");
                }
                yield return null;
            }
            UnityEngine.Debug.Log("[Home] said: " + string.Join(" / ", said) + "; cards: " + string.Join(" / ", chosen));
            Assert.IsTrue(_menu.Launching, "both hands up play");
            CollectionAssert.Contains(said, "Bëj një hap pas");
            CollectionAssert.Contains(said, "Qëndro drejt");
            CollectionAssert.Contains(said, "Ngri duart");
            Assert.AreEqual(3, chosen.Count, "a step to each side turned the row by one each");
            Assert.AreEqual("Runner", chosen[2], "and back");
            yield return Wait(0.2f);
        }
    }
}
