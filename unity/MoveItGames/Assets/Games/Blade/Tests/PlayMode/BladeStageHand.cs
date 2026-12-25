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
    /// <summary>What every play test of Dueli! needs: its scene opened quietly, nothing remembered, pictures of 1920 x 1080 in
    /// unity/captures/blade, the scripted player.</summary>
    public abstract class BladeStageHand
    {
        const int MotionPort = 5045;
        Process _sender;
        protected BladeGame Game;
        float _volume;
        protected virtual BladeModeKind? Opens => null;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");
#endif
            Time.timeScale = 1f;
            _volume = AudioListener.volume;
            AudioListener.volume = 0f;
            BladeGame.Autoplay = false;
            BladeGame.Saving = false;
            BladeGame.StartWith = Opens;
            BladeGame.StartOpponent = 0;
            BladeGame.StartPeople = 1;
            SceneManager.LoadScene("Blade");
            yield return null;
            yield return null;
            Game = Object.FindAnyObjectByType<BladeGame>();
            Assert.IsNotNull(Game, "the Blade scene has no BladeGame");
            Assert.IsTrue(Game.Sounds.Complete, "sounds missing: " + Game.Sounds.Missing);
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
            BladeGame.Saving = true;
            BladeGame.StartWith = null;
            BladeGame.StartOpponent = -1;
            BladeGame.StartPeople = 1;
            if (Game != null) Game.HeldForTests = null;
            StopFakePlayer();
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        protected void StartFakePlayer(string script, string more = "")
        {
            string serviceDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            string python = Path.Combine(serviceDir, ".venv/Scripts/python.exe");
            Assume.That(File.Exists(python), $"Python venv not found at {python}");
            _sender = Process.Start(new ProcessStartInfo(python, $"fake_sender.py --script {script} --port {MotionPort} {more}") { WorkingDirectory = serviceDir, UseShellExecute = false, CreateNoWindow = true });
        }

        protected void StopFakePlayer()
        {
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
        }

        protected static readonly HashSet<string> Taken = new HashSet<string>();

        /// <summary>The picture as the TV would show it now; time stands still for it.</summary>
        protected static IEnumerator Picture(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/blade"));
            Directory.CreateDirectory(dir);
            float scale = Time.timeScale;
            Time.timeScale = 0f;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null;
            Time.timeScale = scale;
            Taken.Add(name);
        }

        /// <summary>Waits until <paramref name="when"/>, at most this many real seconds; true in <see cref="Came"/> if it came.</summary>
        protected IEnumerator Until(System.Func<bool> when, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            Came = false;
            while (Time.realtimeSinceStartup < end)
            {
                if (when()) { Came = true; yield break; }
                yield return null;
            }
        }
        protected bool Came;

        protected static IEnumerator Seconds(float s) { yield return new WaitForSeconds(s); }
        protected static void Log(string message) => Debug.Log("[BladeTest] " + message);
    }
}
