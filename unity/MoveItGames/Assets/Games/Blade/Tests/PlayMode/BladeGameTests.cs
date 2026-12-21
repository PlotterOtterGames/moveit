using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Blade.Tests
{
    /// <summary>
    /// Dueli! in its scene: a whole match with the person's side playing itself (screenshots blade_*.png in unity/captures),
    /// and the scripted swordsman (fake_sender --script blade: guards upright, level and diagonal, slashes both ways, a chop,
    /// a diagonal cut) read through the camera pipeline into guards and cuts.
    /// </summary>
    public class BladeGameTests
    {
        const int MotionPort = 5045;

        Process _sender;
        BladeGame _game;
        float _volume;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            _volume = AudioListener.volume;
            AudioListener.volume = 0f;
            BladeGame.Autoplay = false;
            BladeGame.StartOpponent = 2;
            SceneManager.LoadScene("Blade");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<BladeGame>();
            Assert.IsNotNull(_game, "Blade scene has no BladeGame");
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, MotionPort);
            motion.enabled = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            AudioListener.volume = _volume;
            BladeGame.Autoplay = false;
            BladeGame.StartOpponent = -1;
            if (_game != null) _game.HeldForTests = null;
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Autoplay_AMatchFromTheStartToItsEnd()
        {
            BladeGame.Autoplay = true;
            _game.NewMatch(2);
            var events = new List<DuelEvent>();
            _game.Duel.OnEvent += events.Add;
            yield return new WaitForSeconds(0.5f);
            yield return Screenshot("blade_start.png");
            var shots = new HashSet<string>();
            int hits = 0, blocks = 0, ringOuts = 0;
            Time.timeScale = 3f;
            float deadline = Time.realtimeSinceStartup + 150f;
            while (Time.realtimeSinceStartup < deadline && _game.Duel.Phase != DuelPhase.Over)
            {
                var me = _game.Duel.Duellists[0];
                var cpu = _game.Duel.Duellists[1];
                string want = null;
                if (!shots.Contains("blade_tell.png") && cpu.Stance == Stance.Windup && cpu.Clock > 0.2f) want = "blade_tell.png";
                else if (!shots.Contains("blade_guard.png") && me.Stance == Stance.Guard && cpu.Stance == Stance.Windup) want = "blade_guard.png";
                else if (!shots.Contains("blade_cut.png") && me.Stance == Stance.Cutting && me.Clock > 0.08f) want = "blade_cut.png";
                else if (!shots.Contains("blade_recoil.png") && (me.Stance == Stance.Recoil || cpu.Stance == Stance.Recoil)) want = "blade_recoil.png";
                else if (!shots.Contains("blade_ringout.png") && (me.Stance == Stance.Falling || cpu.Stance == Stance.Falling) && (me.Clock > 0.4f || cpu.Clock > 0.4f)) want = "blade_ringout.png";
                if (want != null)
                {
                    shots.Add(want);
                    float scale = Time.timeScale;
                    Time.timeScale = 0f;
                    yield return Screenshot(want);
                    Time.timeScale = scale;
                }
                foreach (var e in events)
                {
                    if (e.Kind == DuelEventKind.Hit) hits++;
                    if (e.Kind == DuelEventKind.Blocked) blocks++;
                    if (e.Kind == DuelEventKind.RingOut) ringOuts++;
                }
                events.Clear();
                yield return null;
            }
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.3f);
            yield return Screenshot("blade_over.png");
            Log($"match over: winner {_game.Duel.Winner} after {_game.Duel.Time:0.0} s, rounds {string.Join(",", _game.Duel.Results)}, hits {hits}, blocks {blocks}, ring-outs {ringOuts}, shots {string.Join(" ", shots)}");
            Assert.AreEqual(DuelPhase.Over, _game.Duel.Phase, "the match came to its end");
            Assert.Greater(hits, 3);
            Assert.Greater(ringOuts, 0);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheScriptedSwordsman_ThroughTheCamera_GuardsAndCuts()
        {
            _game.NewMatch(0);
            StartFakePlayer("blade");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && (MotionSystem.Instance.ActiveBody == null || !MotionSystem.Instance.ActiveBody.IsTracking)) yield return null;
            Assert.IsNotNull(MotionSystem.Instance.ActiveBody, "the scripted swordsman is seen");
            _game.NewMatch(0);
            var cuts = new List<DuelEvent>();
            _game.Duel.OnEvent += e => { if (e.Kind == DuelEventKind.Cut && e.Duellist == 0) cuts.Add(e); };
            bool upright = false, level = false, diagonal = false, shotGuard = false, shotCut = false;
            int camera0 = _game.CameraCuts;
            float until = Time.realtimeSinceStartup + 50f;
            while (Time.realtimeSinceStartup < until)
            {
                if (_game.Duel.Phase == DuelPhase.Over) _game.NewMatch(0);
                Assert.AreEqual("camera", _game.InputSource);
                var r = _game.Reader;
                if (r.Guard)
                {
                    upright |= BladeRules.Crossing(r.GuardAngle, 90f) < 15f;
                    level |= BladeRules.Crossing(r.GuardAngle, 0f) < 15f;
                    diagonal |= BladeRules.Crossing(r.GuardAngle, 45f) < 15f;
                    if (!shotGuard && _game.Duel.Duellists[0].Stance == Stance.Guard) { shotGuard = true; yield return Screenshot("blade_camera_guard.png"); }
                }
                if (!shotCut && _game.Duel.Duellists[0].Stance == Stance.Cutting) { shotCut = true; yield return Screenshot("blade_camera_cut.png"); }
                yield return null;
            }
            int read = _game.CameraCuts - camera0;
            var ways = new List<string>();
            foreach (var c in cuts) ways.Add(Mathf.RoundToInt(Mathf.Atan2(c.Way.y, c.Way.x) * Mathf.Rad2Deg).ToString());
            Log($"camera: {read} cuts read, {cuts.Count} started (ways {string.Join(" ", ways)}); guards upright {upright} level {level} diagonal {diagonal}; jumps {_game.Reader.Jumps}");
            Assert.IsTrue(upright && level && diagonal, "every guard read with its line");
            Assert.GreaterOrEqual(read, 8, "the cuts read (four in each ~17 s cycle)");
            Assert.LessOrEqual(read, 16, "and nothing else: the draw-backs, the arms coming down and the guards rising are no cuts");
        }

        void StartFakePlayer(string script)
        {
            string serviceDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            string python = Path.Combine(serviceDir, ".venv/Scripts/python.exe");
            Assume.That(File.Exists(python), $"Python venv not found at {python}");
            _sender = Process.Start(new ProcessStartInfo(python, $"fake_sender.py --script {script} --port {MotionPort}")
            {
                WorkingDirectory = serviceDir,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
        }

        static IEnumerator Screenshot(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
            yield return null;
        }

        static void Log(string message) => Debug.Log("[BladeTest] " + message);
    }
}
