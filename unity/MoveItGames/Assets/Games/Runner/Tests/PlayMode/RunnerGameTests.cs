using System.Collections;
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

namespace MoveIt.Games.Runner.Tests
{
    /// <summary>
    /// Vrapo! as rebuilt on 2026-12-23. The scripted player (fake_sender.py --script runner: hands up, then steps to both sides, hops, ducks) starts a
    /// run from the title and Dino does what the body does; the game playing itself runs the real course in the real valley without
    /// touching anything, through every hour of the day; a bump with eggs is a stumble, without eggs the end; a jump that comes in the moment of the
    /// touch still saves. Pictures: unity/captures/vrapo/*.png.
    /// </summary>
    public class RunnerGameTests
    {
        const int MotionPort = 5032;
        const string Best = "runner.metres";

        Process _sender;
        RunnerGame _game;
        int _bestBefore;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _bestBefore = PlayerPrefs.GetInt(Best, 0);
            PlayerPrefs.SetInt(Best, 0);
            yield return Open();
        }

        IEnumerator Open()
        {
            SceneManager.LoadScene("Runner");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<RunnerGame>();
            Assert.IsNotNull(_game, "Runner scene has no RunnerGame");
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, MotionPort);
            motion.enabled = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            RunnerGame.TestMetres = -1f;
            RunnerGame.Invincible = RunnerGame.Autopilot = false;
            Time.timeScale = 1f;
            PlayerPrefs.SetInt(Best, _bestBefore);
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheScriptedPlayer_StartsARun_JumpsAndSlides()
        {
            RunnerGame.Invincible = true;
            bool title = false, count = false, run = false, jump = false, slide = false, still = false;
            int jumps = 0, slides = 0, lanes = 0, lane = 0;
            bool inAir = false, sliding = false;
            float phaseFrom = 0f, slideFrom = 0f;
            string phase = "";
            yield return RunFakePlayer(() =>
            {
                if (_game.Phase != phase) { phase = _game.Phase; phaseFrom = Time.time; }
                float into = Time.time - phaseFrom;
                var p = _game.Player;
                if (phase == "Running")
                {
                    if (p.InAir && !inAir) jumps++;
                    if (p.IsSliding && !sliding) { slides++; slideFrom = Time.time; }
                    if (_game.Moves.Lane != lane) { lane = _game.Moves.Lane; lanes++; }
                    inAir = p.InAir;
                    sliding = p.IsSliding;
                }
                if (!still && phase == "Waiting" && PlayerGate.State(BodyInput.Instance) == GateState.Calibrating && BodyInput.Instance.Gestures.CalibrationProgress > 0.4f) { still = true; return "title_still.png"; }
                if (!title && phase == "Waiting" && PlayerGate.State(BodyInput.Instance) == GateState.Ready) { title = true; return "title_ready.png"; }
                if (!count && phase == "Countdown" && into > 1.0f) { count = true; return "countdown.png"; }
                if (!run && phase == "Running" && into > 2.2f) { run = true; return "run_first.png"; }
                if (!jump && phase == "Running" && p.InAir && p.FeetY > 1.2f) { jump = true; return "run_jump.png"; }
                if (!slide && phase == "Running" && p.IsSliding && Time.time - slideFrom > 0.2f) { slide = true; return "run_slide.png"; }
                return null;
            }, "runner", 70f);
            Debug.Log($"[RunnerTest] {jumps} jumps, {slides} slides, {lanes} changes of lane, {_game.Eggs} eggs, {_game.Distance:0} m");
            Assert.IsTrue(run, "the hands up started a run");
            Assert.GreaterOrEqual(jumps, 2, "the hops jumped");
            Assert.GreaterOrEqual(slides, 1, "the duck slid");
            Assert.GreaterOrEqual(lanes, 2, "the steps changed lanes");
            Assert.Greater(_game.Distance, 80f, "the run went on");
        }

        [UnityTest, Timeout(100000)]
        public IEnumerator TheGameItself_RunsTheRealCourse_ThroughTheDay()
        {
            PlayerPrefs.SetInt(Best, 230);
            yield return Open();
            yield return Wait(1.2f);
            yield return Screenshot("title.png");
            RunnerGame.Autopilot = true;
            _game.TestStart();
            yield return Until(() => _game.Phase == "Running", 5f);
            // the first seconds as they are: the three moves with their pictures, the gate of the best run so far
            string[] at = { "30", "39", "60", "88", "215" };
            foreach (string metres in at)
            {
                float want = float.Parse(metres);
                yield return Until(() => _game.Distance > want, 25f);
                yield return Screenshot($"run_{metres}m.png");
            }
            string[] hours = { "morning", "day", "golden", "sunset", "night", "dawn" };
            for (int i = 0; i < hours.Length; i++)
            {
                RunnerGame.TestMetres = i * RunnerWorld.HourLength + 60f;
                yield return Wait(0.7f);
                yield return Screenshot($"hour_{hours[i]}.png");
            }
            RunnerGame.TestMetres = -1f;
            Time.timeScale = 3f;
            yield return Until(() => _game.Distance > 900f, 30f);
            Time.timeScale = 1f;
            Debug.Log($"[RunnerTest] {_game.Distance:0} m by itself, {_game.Eggs} eggs, {_game.Bumps} bumps, speed {_game.Speed:0.0}");
            Assert.Greater(_game.Distance, 900f, "it got there");
            Assert.AreEqual(0, _game.Bumps, "nothing touched on the way");
            Assert.Greater(_game.Eggs, 40, "eggs picked up");
        }

        [UnityTest, Timeout(100000)]
        public IEnumerator ABump_CostsTheEggs_TheNextTheRun()
        {
            PlayerPrefs.SetInt(Best, 20);
            yield return Open();
            _game.TestStart();
            yield return Until(() => _game.Phase == "Running", 5f);
            Time.timeScale = 2f;
            // nobody moves: over the eggs in the middle, into the first tree
            yield return Until(() => _game.Bumps == 1, 15f);
            Time.timeScale = 1f;
            Assert.AreEqual("Running", _game.Phase, "the eggs saved him");
            Assert.AreEqual(0, _game.Eggs, "and are gone");
            Assert.IsTrue(_game.Player.Tripping);
            yield return Wait(0.18f);
            yield return Screenshot("bump.png");
            _game.TestEggs(0);
            yield return Until(() => { if (_game.Phase == "Running") _game.TestEggs(0); return _game.Phase == "Down"; }, 20f);
            Assert.AreEqual("Down", _game.Phase);
            yield return Wait(0.8f);
            yield return Screenshot("down.png");
            yield return Until(() => _game.Phase == "Results", 4f);
            yield return Wait(2.4f);
            yield return Screenshot("results_record.png");
            Assert.IsTrue(_game.NewBest);
            // again, not as far: no record
            PlayerPrefs.SetInt(Best, 5000);
            _game.TestStart();
            yield return Until(() => { if (_game.Phase == "Running") _game.TestEggs(0); return _game.Phase == "Results"; }, 20f);
            yield return Wait(2.4f);
            yield return Screenshot("results.png");
            Assert.IsFalse(_game.NewBest);
        }

        static IEnumerator Until(System.Func<bool> so, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!so() && Time.realtimeSinceStartup < until) yield return null;
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        IEnumerator RunFakePlayer(System.Func<string> everyFrame, string script, float seconds)
        {
            string serviceDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            string python = Path.Combine(serviceDir, ".venv/Scripts/python.exe");
            Assume.That(File.Exists(python), $"Python venv not found at {python}");
            _sender = Process.Start(new ProcessStartInfo(python, $"fake_sender.py --script {script} --port {MotionPort} --once --video-control-port 0")
            {
                WorkingDirectory = serviceDir,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!_sender.HasExited && Time.realtimeSinceStartup < deadline)
            {
                string shot = everyFrame();
                if (shot != null) yield return Screenshot(shot);
                else yield return null;
            }
        }

        static IEnumerator Screenshot(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/vrapo"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
            yield return null;
        }
    }
}
