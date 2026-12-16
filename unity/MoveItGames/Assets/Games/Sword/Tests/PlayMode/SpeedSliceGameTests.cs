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

namespace MoveIt.Games.Sword.Tests
{
    /// <summary>
    /// Shpata!'s Speed Slice in its scene (2026-12-08): the scripted slicer (fake_sender --script sword_slice: a cut every
    /// 3 s, left, right, down, down-left, down-right) starts it from the map with both hands up, and the test shows each
    /// thing's arrow just before the script's next cut (the computer off): every way is read through the camera pipeline
    /// and scores; every third thing shows the way after the script's, so that cut is wrong (stunned, the count over its
    /// head) and the next one scores; to ten points and the results. Screenshots slice_*.png in unity/captures. Then two
    /// players side by side (the split screen).
    /// </summary>
    public class SpeedSliceGameTests
    {
        const int MotionPort = 5036;
        const float Period = 3f;
        static readonly SliceWay[] Cycle = { SliceWay.Left, SliceWay.Right, SliceWay.Down, SliceWay.DownLeft, SliceWay.DownRight };

        Process _sender;
        SwordGame _game;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SwordGame.Saving = false;
            PlayerPrefs.DeleteKey("sword.progress");
            PlayerPrefs.DeleteKey("sword.slice");
            SceneManager.LoadScene("Sword");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<SwordGame>();
            Assert.IsNotNull(_game, "Sword scene has no SwordGame");
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, MotionPort);
            motion.enabled = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            SwordGame.Saving = true;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheScriptedSlicer_CutsEveryWay_ThroughTheCamera_ToTheResults()
        {
            // the map with Speed Slice chosen, Medium (the diagonals too)
            _game.Progress.Game = 1;
            _game.Progress.Difficulty = (int)SwordDifficulty.Medium;
            _game.Choose(SwordDifficulty.Medium, 0);
            yield return new WaitForSeconds(1.2f);
            yield return Screenshot("slice_map.png");
            double lastCut = double.NaN;
            int lastWay = -1;
            var seen = new List<SliceWay>();
            _game.SliceCutSeen += (k, t, way) =>
            {
                if (k != 0) return;
                lastCut = t;
                lastWay = System.Array.IndexOf(Cycle, way);
                seen.Add(way);
            };
            int points = 0, wrong = 0, early = 0;
            var scored = new HashSet<SliceWay>();
            bool cutShot = false, wrongShot = false;
            _game.SliceEvents += e =>
            {
                if (e.Kind == SliceEventKind.Sliced && e.Player == 0) { points++; scored.Add(e.Way); }
                if (e.Kind == SliceEventKind.Wrong && e.Player == 0) wrong++;
                if (e.Kind == SliceEventKind.Early && e.Player == 0) early++;
            };
            StartFakePlayer("sword_slice");
            yield return WaitFor(() => MotionSystem.Instance.ActiveBody != null && MotionSystem.Instance.ActiveBody.IsTracking, 8f);
            Assert.IsNotNull(MotionSystem.Instance.ActiveBody, "the scripted slicer is seen");
            // both hands up on the map start the match
            yield return WaitFor(() => _game.Current == SwordGame.Phase.Slice, 10f);
            if (_game.Current != SwordGame.Phase.Slice) _game.BeginSlice(0);
            Assert.AreEqual(SwordGame.Phase.Slice, _game.Current, "Speed Slice from the map");
            var m = _game.SliceMatch;
            m.CpuOff = true;
            int planned = -1;
            bool arrowShot = false;
            float deadline = Time.realtimeSinceStartup + 120f;
            while (Time.realtimeSinceStartup < deadline && !_game.SliceResults)
            {
                if (m.Phase is SlicePhase.Dropping or SlicePhase.Waiting)
                {
                    if (double.IsNaN(lastCut)) m.ShowArrowAt(double.MaxValue, SliceWay.Left);   // held until the script's beat is known
                    else if (planned != m.Things)
                    {
                        // the script's next cut: one beat after the last one seen (a later one if that's too soon)
                        double next = lastCut + Period;
                        int way = (lastWay + 1) % Cycle.Length;
                        while (next - 0.55 < m.ThingAt + m.Level.Drop + 0.05) { next += Period; way = (way + 1) % Cycle.Length; }
                        // every third thing the arrow is the way after the script's: that cut is wrong, the next scores (three things
                        // take four cuts: the way trapped moves round the five)
                        bool trap = m.Things % 3 == 0;
                        m.ShowArrowAt(next - 0.55, Cycle[(way + (trap ? 1 : 0)) % Cycle.Length]);
                        planned = m.Things;
                        Log($"thing {m.Things} ({m.Thing}): the arrow {Cycle[(way + (trap ? 1 : 0)) % Cycle.Length]} at {next - 0.55:0.00} " +
                            $"for the script's {Cycle[way]} at {next:0.00}{(trap ? " (a trap)" : "")}");
                    }
                }
                if (!arrowShot && m.Phase == SlicePhase.Arrow && m.Time - m.ArrowAt > 0.3)
                {
                    arrowShot = true;
                    yield return Screenshot("slice_arrow.png");
                }
                if (!cutShot && points > 0 && m.Phase == SlicePhase.Cut && m.PhaseTime > 0.25f)
                {
                    cutShot = true;
                    yield return Screenshot("slice_cut.png");
                }
                if (!wrongShot && wrong > 0 && m.Sides[0].Stunned(m.Time))
                {
                    wrongShot = true;
                    yield return Screenshot("slice_wrong.png");
                }
                yield return null;
            }
            Log($"seen {seen.Count} cuts ({string.Join(" ", seen)}); points {points} (ways {string.Join(", ", scored)}), wrong {wrong}, early {early}, " +
                $"wind-ups {m.Sides[0].WindUps}, ignored {m.Sides[0].Ignored}; moves: raises {_game.MovesOf(0).Raises}, returns {_game.MovesOf(0).Returns}, " +
                $"slow {_game.MovesOf(0).Slow}, glitches {_game.MovesOf(0).Swings.Ignored}");
            Assert.GreaterOrEqual(points, 10, "the scripted slicer wins the match");
            Assert.AreEqual(5, scored.Count, "every way scores, the diagonals too");
            Assert.GreaterOrEqual(wrong, 1, "a cut the wrong way bounces off");
            Assert.IsTrue(_game.SliceResults, "the results");
            yield return new WaitForSeconds(1.5f);
            yield return Screenshot("slice_results.png");
            Assert.AreEqual(1, _game.SliceLadder.Beaten[(int)SwordDifficulty.Medium], "the next rival opened");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator TwoPlayers_SideBySide_TheScreenSplit()
        {
            _game.Progress.Game = 1;
            _game.Choose(SwordDifficulty.Easy, 0);
            _game.BeginSlice(1);
            yield return new WaitForSeconds(0.5f);
            Assert.IsNotNull(_game.SplitCamera, "the screen is split");
            Assert.IsTrue(_game.SliceMatch.Level.Versus);
            // nobody in view: paused, still drawn
            yield return new WaitForSeconds(2.5f);
            yield return Screenshot("slice_versus.png");
        }

        static IEnumerator WaitFor(System.Func<bool> done, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline && !done()) yield return null;
        }

        static void Log(string text) => Debug.Log($"[SliceTest] {text}");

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
    }
}
