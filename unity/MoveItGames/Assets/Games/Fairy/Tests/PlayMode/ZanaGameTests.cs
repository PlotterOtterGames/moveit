using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Fairy.Tests
{
    /// <summary>
    /// Zana! end to end: the game playing itself through a night with a picture of every screen (unity/captures/zana/*.png, 1920 x 1080 as the TV), and a scripted
    /// body (motion-service-py/fake_sender.py, scripts zana and zana_duo) swishing the signs through the whole motion pipeline. ARealPerson_HoldsTheWand plays a recording
    /// of a real person into it (ZANA_POSES, played by replay.py); those pictures stay on this computer.
    /// </summary>
    public class ZanaGameTests
    {
        const int MotionPort = 5029;
        Process _sender;
        ZanaGame _game;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            ZanaGame.Saving = false;
            ZanaGame.Autopilot = false;
            ZanaGame.Seed = 7;
            AudioListener.volume = 0f;
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");
#endif
            SceneManager.LoadScene("Fairy");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<ZanaGame>();
            Assert.IsNotNull(_game, "the Fairy scene has no ZanaGame");
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, MotionPort);
            motion.enabled = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            ZanaGame.Saving = true;
            ZanaGame.Autopilot = false;
            ZanaGame.Seed = 0;
            AudioListener.volume = 1f;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        static IEnumerator Shot(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/zana"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null;
        }

        static string Python(string file)
        {
            string service = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            foreach (string at in new[] { Path.Combine(service, ".venv/Scripts/python.exe"), "D:/Projects/moveit/motion-service-py/.venv/Scripts/python.exe" }) if (File.Exists(at)) return at;
            Assume.That(false, "no Python venv");
            return null;
        }

        void Send(string arguments, string folder = "motion-service-py")
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../..", folder));
            _sender = Process.Start(new ProcessStartInfo(Python(arguments), arguments) { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true });
        }

        IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, what); yield return null; }
        }

        /// <summary>The title, then a night by itself: a picture of everything a player will see.</summary>
        [UnityTest, Timeout(260000)]
        public IEnumerator ANight_ByItself_EveryScreen()
        {
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Shot("1_title");
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Shot("1_title_b");
            ZanaGame.Autopilot = true;
            yield return Until(() => _game.Now == ZanaGame.State.Playing, 5f, "it begins");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("2_begins");
            var seen = new HashSet<string>();
            float start = Time.realtimeSinceStartup;
            int hits = 0;
            // five times as fast between the moments worth a picture, as it is for the picture
            while (_game.Now != ZanaGame.State.Won)
            {
                Assert.Less(Time.realtimeSinceStartup, start + 200f, "the night ends");
                _game.SpeedUp = 5f;
                var n = _game.Night;
                string h = n.Hour.ToString();
                IEnumerator Once(string name, float wait = 0.15f)
                {
                    if (!seen.Add(name)) yield break;
                    _game.SpeedUp = 1f;
                    yield return new WaitForSecondsRealtime(wait);
                    yield return Shot(name);
                }
                if (n.Now == Night.Stage.Waves && n.Shadows.Count(s => s.Seen) >= 2) yield return Once("3_wave_" + h);
                if (n.Shadows.Any(s => s.Doing == Doing.Carries)) yield return Once("4_carried_" + h);
                if (n.Kids.Any(k => k.Is == KidIs.Runs && k.At.y > 0.4f)) yield return Once("4_falls_" + h, 0f);
                if (n.Now == Night.Stage.Great && n.Shadows.Any(s => s.Kind == Being.Great && Mathf.Abs(s.At.x) < 2.6f)) yield return Once("5_great_" + h);
                if (n.Now == Night.Stage.Turning && n.Since > 0.2f) yield return Once("6_turning_" + h);
                if (n.Now == Night.Stage.Turning && n.Since > 2.6f) yield return Once("6_turning_b_" + h);
                if (n.ClockIsFull) yield return Once("7_full_" + h, 1.9f);
                if (n.Firefly != null && n.FireflyAge > 0.4f) yield return Once("8_firefly_" + h);
                if (hits < 3 && n.Shadows.Any(s => s.Doing == Doing.Free && s.Since < 0.12f && Mathf.Abs(s.At.x) < 2.8f))
                {
                    _game.SpeedUp = 1f;
                    for (int i = 0; i < 6; i++) yield return Shot($"3_hit_{hits}{i}");
                    hits++;
                }
                yield return null;
            }
            _game.SpeedUp = 1f;
            yield return new WaitForSecondsRealtime(2.6f);
            yield return Shot("9_won");
            Assert.Greater(_game.Night.Freed.Count, 15, "animals freed");
        }

        /// <summary>A body through the camera's packets: it starts with raised arms, its signs are read, shadows are freed.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator ABody_SwishesSigns_AndFreesThem()
        {
            var cast = new List<(Sign sign, int hit)>();
            _game.Cast += (_, s, n) => cast.Add((s, n));
            Send($"fake_sender.py --script zana --port {MotionPort} --once");
            yield return new WaitForSecondsRealtime(3.0f);
            yield return Shot("a_gate");
            yield return Until(() => _game.Now == ZanaGame.State.Playing, 20f, "both arms up start the night");
            float begun = Time.realtimeSinceStartup, held = 0f, all = 0f;
            int shots = 0;
            while (Time.realtimeSinceStartup < begun + 58f && _game.Now == ZanaGame.State.Playing)
            {
                all += Time.unscaledDeltaTime;
                if (_game.WandAt(0, out _)) held += Time.unscaledDeltaTime;
                if (shots < 6 && _game.WandOf(0).Drawing && Time.realtimeSinceStartup > begun + 6f + shots * 5f) yield return Shot($"a_draws_{shots++}");
                yield return null;
            }
            int hits = cast.Count(c => c.hit > 0);
            UnityEngine.Debug.Log($"[Test] {cast.Count} signs read, {hits} hit, {_game.Night.Freed.Count} freed, the wand in a hand {held / all:0%} of the time; {string.Join(" ", cast.Select(c => c.sign + (c.hit > 0 ? "" : "-")))}");
            Assert.Greater(hits, 6, "its signs hit");
            Assert.Greater(_game.Night.Freed.Count, 4, "shadows are freed");
            Assert.Greater(held / all, 0.7f, "a raised hand holds the wand");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TwoBodies_TwoWands()
        {
            typeof(ZanaGame).GetField("_two", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_game, true);
            int[] hits = new int[2];
            _game.Cast += (k, _, n) => { if (n > 0) hits[k]++; };
            Send($"fake_sender.py --script zana_duo --port {MotionPort} --alternate --once");
            yield return new WaitForSecondsRealtime(2.6f);
            yield return Shot("b_gate");
            yield return Until(() => _game.Now == ZanaGame.State.Playing, 20f, "both players' raised arms start the night");
            Assert.IsTrue(_game.Two);
            float begun = Time.realtimeSinceStartup;
            int shots = 0;
            while (Time.realtimeSinceStartup < begun + 45f && _game.Now == ZanaGame.State.Playing)
            {
                if (shots < 3 && _game.WandAt(0, out _) && _game.WandAt(1, out _) && Time.realtimeSinceStartup > begun + 8f + shots * 7f) yield return Shot($"b_two_{shots++}");
                yield return null;
            }
            UnityEngine.Debug.Log($"[Test] two players hit {hits[0]} and {hits[1]}, {_game.Night.Freed.Count} freed");
            Assert.Greater(hits[0], 2, "player 1's signs hit");
            Assert.Greater(hits[1], 2, "player 2's signs hit");
        }

        /// <summary>A recording of a real person's body on the box (poses only: ZANA_POSES, the .jsonl) holds the wand: does it keep it, what does it read?</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator ARealPerson_HoldsTheWand()
        {
            string poses = Environment.GetEnvironmentVariable("ZANA_POSES");
            if (!File.Exists(poses)) Assert.Ignore("no recording: set ZANA_POSES");
            var cast = new List<string>();
            _game.Cast += (_, s, n) => cast.Add(s + (n > 0 ? "" : "-"));
            Send($"replay.py \"{poses}\" --port {MotionPort}");
            yield return new WaitForSecondsRealtime(3f);
            _game.TestStart(8, known: 63);
            float begun = Time.realtimeSinceStartup, held = 0f, all = 0f, jumps = 0f;
            Vector2 last = default;
            bool had = false;
            int shots = 0;
            while (Time.realtimeSinceStartup < begun + 45f && _game.Now == ZanaGame.State.Playing)
            {
                all += Time.unscaledDeltaTime;
                bool has = _game.WandAt(0, out var at);
                if (has) held += Time.unscaledDeltaTime;
                if (has && had && Vector2.Distance(at, last) > 220f) jumps++;
                had = has;
                last = at;
                if (shots < 8 && _game.WandOf(0).Drawing && Time.realtimeSinceStartup > begun + 3f + shots * 4f) yield return Shot($"r_real_{shots++}");
                yield return null;
            }
            UnityEngine.Debug.Log($"[Test] a real person: the wand in a hand {held / all:0%} of {all:0} s, {jumps} steps over 220 px in a frame, {_game.Night.Freed.Count} freed, signs {string.Join(" ", cast)}");
        }

        /// <summary>The first night: a new sign waits by itself, a small wand shows how it goes.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator ANewSign_IsShown_AndWaits()
        {
            _game.TestStart(1);
            yield return Until(() => _game.Night.Shadows.Any(s => s.Teach && s.Doing == Doing.Waits), 20f, "the first shadow waits with a new sign");
            yield return new WaitForSecondsRealtime(1.1f);
            for (int i = 0; i < 3; i++)
            {
                yield return Shot($"3_teaches_{i}");
                yield return new WaitForSecondsRealtime(0.45f);
            }
            Assert.IsTrue(_game.Night.Shadows.Any(s => s.Teach && s.Doing == Doing.Waits), "it goes on waiting");
        }

        /// <summary>Everybody's kids gone: the night is lost and goes on from the same hour.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator NobodyDraws_TheNightIsLost_AndGoesOn()
        {
            _game.TestStart(6, known: 63);
            _game.SpeedUp = 4f;
            yield return Until(() => _game.Night.Shadows.Any(s => s.Doing == Doing.Carries), 40f, "a kid is carried off");
            _game.SpeedUp = 1f;
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("4_nobody_draws");
            _game.SpeedUp = 4f;
            yield return Until(() => _game.Now == ZanaGame.State.Lost, 60f, "all three carried off");
            yield return new WaitForSecondsRealtime(1.9f);
            yield return Shot("9_lost");
            Assert.AreEqual(Night.Stage.Lost, _game.Night.Now);
        }
    }
}
