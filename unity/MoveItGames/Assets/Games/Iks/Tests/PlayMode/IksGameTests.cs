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

namespace MoveIt.Games.Iks.Tests
{
    /// <summary>
    /// Iks! end to end, with a picture of every screen (unity/captures/iks/*.png, 1920 x 1080 as the TV): the game playing itself, and simulated people before a camera (<see cref="TestCamera"/>) through
    /// the whole motion pipeline: are they judged on exactly the picture they saw? RealPeople_InTheBooth plays a recording of a real person into it (IKS_CLIP, IKS_POSES); those pictures stay on
    /// this computer.
    /// </summary>
    public class IksGameTests
    {
        const int MotionPort = 5046, VideoPort = 5047, ControlPort = 5048;
        Process _sender;
        IksGame _game;
        TestCamera _camera;
        int _video, _control;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            IksGame.Autopilot = false;
            IksGame.Seed = 11;
            AudioListener.volume = 0f;
            _video = CameraFeed.VideoPort;
            _control = CameraFeed.ControlPort;
            CameraFeed.VideoPort = VideoPort;
            CameraFeed.ControlPort = ControlPort;
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");
#endif
            SceneManager.LoadScene("Iks");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<IksGame>();
            Assert.IsNotNull(_game, "the Iks scene has no IksGame");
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
            if (_camera != null) Object.Destroy(_camera.gameObject);
            IksGame.Autopilot = false;
            IksGame.Seed = 0;
            AudioListener.volume = 1f;
            if (_game != null) Object.Destroy(_game.gameObject);
            yield return null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
            CameraFeed.VideoPort = _video;
            CameraFeed.ControlPort = _control;
        }

        static IEnumerator Shot(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/iks"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null;
        }

        IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, what); yield return null; }
        }

        TestCamera People(params IksPilot[] who)
        {
            _camera = new GameObject("Test camera").AddComponent<TestCamera>();
            _camera.Port = MotionPort;
            _camera.Video = VideoPort;
            _camera.Game = _game;
            _camera.Who.AddRange(who);
            _camera.Floor = who.Length == 1 ? new[] { new Vector2(0.55f, 0.10f) } : new[] { new Vector2(0.36f, 0.12f), new Vector2(0.97f, 0.12f) };
            _camera.Unit = who.Select(w => w.Build.Nose > 0.5f ? 0.14f : 0.17f).ToArray();
            _camera.Alternate = who.Length > 1;      // (the box's pose AI takes them by turns)
            return _camera;
        }

        /// <summary>Nobody there: the paintbrush writes the name. Then a run by itself: a picture of everything a player will see.</summary>
        [UnityTest, Timeout(170000)]
        public IEnumerator ARun_ByItself_EveryScreen()
        {
            yield return new WaitForSecondsRealtime(2.4f);
            yield return Shot("1_title_writes");
            yield return new WaitForSecondsRealtime(3.4f);
            yield return Shot("1_title");
            IksGame.Autopilot = true;
            yield return Until(() => _game.Now == IksGame.State.Playing, 5f, "it begins");
            var seen = new HashSet<string>();
            float start = Time.realtimeSinceStartup;
            while (_game.Now != IksGame.State.Results)
            {
                Assert.Less(Time.realtimeSinceStartup, start + 140f, "the run ends");
                var run = _game.Run;
                _game.SpeedUp = 6f;
                IEnumerator Once(string name, float wait = 0f)
                {
                    if (!seen.Add(name)) yield break;
                    _game.SpeedUp = 1f;
                    if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
                    yield return Shot(name);
                }
                var page = run.Page;
                if (run.Now == IksRun.Stage.Painting && run.Number is 0 or 5 && run.At > page.Painted * 0.6f) yield return Once($"2_paints_{run.Number}");
                if (run.Now == IksRun.Stage.Lamps && run.Lamps == 2)
                {
                    if (run.Number is 0 or 2 or 4 or 6 or 9) yield return Once($"3_lamps_{run.Number}");
                    if (page.Marks.Any(m => m.Kind == Kind.O)) yield return Once("3_o");
                    if (page.Marks.Any(m => m.Kind == Kind.Bar)) yield return Once("3_bar_" + page.Move[0]);
                }
                if (run.Deciding && run.Now == IksRun.Stage.Lamps && run.Lamps == 2) yield return Once("6_decides");
                if (run.Now == IksRun.Stage.Shown)
                {
                    int a = run.Who[0].How[^1], b = run.Who[1].How[^1];
                    if (a == 1 && b == 1) yield return Once("4_clean", 0.4f);
                    if (a > 0 && b > 0 && a + b > 2) yield return Once("4_golden", 0.5f);
                    if (a == 0 || b == 0)
                    {
                        yield return Once("5_painted_a", 0.3f);
                        yield return Once("5_painted_b", 0.38f);
                        yield return Once("5_painted_c", 1.3f);
                    }
                }
                yield return null;
            }
            _game.SpeedUp = 1f;
            yield return new WaitForSecondsRealtime(2.9f);
            yield return Shot("9_results");
            Assert.GreaterOrEqual(_game.Run.Number, IksRun.Photos, "ten photos");
        }

        /// <summary>A grown-up and a child before the camera: both hands up begin, pages are painted round them, and each photo is judged on exactly the picture on the screen. A whole match.</summary>
        [UnityTest, Timeout(170000)]
        public IEnumerator TwoPeople_AreJudgedOnThePictureTheySaw()
        {
            People(IksPilot.Good(5), IksPilot.Child(6));
            yield return Plays("a", 125f, 20);
            Assert.AreEqual(IksGame.State.Results, _game.Now, "ten photos and it is over");
        }

        /// <summary>Two children whose legs are behind a table.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator TwoChildren_BehindATable()
        {
            var c = People(IksPilot.Child(4), IksPilot.Child(8));
            c.Floor[0].y = c.Floor[1].y = 0.05f;
            c.Table = true;
            yield return Plays("b", 45f, 8);
        }

        /// <summary>One alone raises both hands, again and again: nothing begins, the other side goes on calling somebody. Then the second comes.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator OneAlone_CantBegin()
        {
            var c = People(IksPilot.Good(3), IksPilot.Good(4));
            c.Gone = 1;
            float end = Time.realtimeSinceStartup + 8.5f;
            bool shot = false;
            while (Time.realtimeSinceStartup < end)
            {
                Assert.AreEqual(IksGame.State.Title, _game.Now, "it takes two");
                if (!shot && Time.realtimeSinceStartup > end - 5f) { shot = true; yield return Shot("c_alone"); }
                yield return null;
            }
            c.Gone = -1;
            yield return Until(() => _game.Now == IksGame.State.Playing, 14f, "with the second it begins");
        }

        IEnumerator Plays(string name, float seconds, int photos)
        {
            var off = new List<float>();
            int judged = 0, clean = 0;
            var how = new List<string>();
            _game.Judged += (page, inPhoto, v) =>
            {
                double at = _game.PhotoAt;
                for (int k = 0; k < v.Length; k++)
                {
                    judged++;
                    if (v[k].Clean) clean++;
                    how.Add($"{page.Move[k]}:{(v[k].Golden ? "gold" : v[k].Clean ? "ok" : v[k].Part.ToString())}");
                    // where they really were when that picture was taken
                    var t = _camera.Truth;
                    int i = t.FindIndex(x => x.at >= at - 0.0006);
                    Assert.Greater(i, 0, "the photo is one of the camera's pictures");
                    foreach (int j in new[] { 0, 5, 6, 9, 10, 11, 12 })
                        if (inPhoto[k].Sure[j]) off.Add(Vector2.Distance(inPhoto[k].J[j], t[i].joints[k][j]) / _camera.Unit[k]);
                }
            };
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot(name + "_1_there");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot(name + "_1_ready");
            yield return Until(() => _game.Now == IksGame.State.Playing, 14f, "both hands up begin");
            float begun = Time.realtimeSinceStartup;
            int shots = 0, last = -1;
            while (Time.realtimeSinceStartup < begun + seconds && _game.Now == IksGame.State.Playing)
            {
                var run = _game.Run;
                if (run.Number != last && run.Number % 2 == 0 && shots < 5 && run.Now == IksRun.Stage.Lamps && run.Lamps == 3)
                {
                    last = run.Number;
                    shots++;
                    yield return Shot($"{name}_2_page_{run.Number}");
                }
                if (run.Now == IksRun.Stage.Shown && run.Since > 0.75f && run.Since < 0.9f && run.Who.Any(w => !w.Last.Clean)) yield return Shot($"{name}_3_painted");
                yield return null;
            }
            if (_game.Now == IksGame.State.Results)
            {
                yield return new WaitForSecondsRealtime(2.8f);
                yield return Shot(name + "_9_results");
            }
            off.Sort();
            UnityEngine.Debug.Log($"[Test] {name}: {judged} judged, {clean} clean, {_game.Again} taken again; the photo's pose {off.Average():0.000} torso lengths off, {off[(int)(off.Count * 0.95f)]:0.000} for 95 %, {off[^1]:0.000} at worst; {string.Join(" ", how)}");
            Assert.GreaterOrEqual(judged, photos, "photos judged");
            Assert.Less(off.Average(), 0.035f, "judged on the picture they saw");
            Assert.Greater(clean, judged * 0.45f, "who moves out of the way is clean");
        }

        /// <summary>One of them walks out of the picture: the game waits for them.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator OneLeaves_TheGameWaits()
        {
            var c = People(IksPilot.Good(3), IksPilot.Good(4));
            yield return Until(() => _game.Now == IksGame.State.Playing && _game.Run.Now == IksRun.Stage.Lamps, 20f, "a page is painted");
            c.Gone = 1;
            yield return Until(() => _game.Paused, 4f, "it waits");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("d_waits");
            int photos = _game.Run.Number;
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(photos, _game.Run.Number, "no photo of nobody");
            c.Gone = -1;
            yield return Until(() => !_game.Paused, 6f, "it goes on");
        }

        /// <summary>A recording of real people (IKS_CLIP the .mjpg, IKS_POSES its .jsonl, IKS_FROM a second of it; unity/captures/iks/two_real.py makes two out of one) stands in the booth: they don't see the paint, so what counts is how it looks and that every photo is judged.</summary>
        [UnityTest, Timeout(150000)]
        public IEnumerator RealPeople_InTheBooth()
        {
            string clip = Environment.GetEnvironmentVariable("IKS_CLIP"), poses = Environment.GetEnvironmentVariable("IKS_POSES"), from = Environment.GetEnvironmentVariable("IKS_FROM") ?? "0";
            if (!File.Exists(clip) || !File.Exists(poses)) Assert.Ignore("no recording: set IKS_CLIP and IKS_POSES");
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
            _sender = Process.Start(new ProcessStartInfo(Path.Combine(repo, "motion-service-py/.venv/Scripts/python.exe"),
                $"tools/motion/clip_replay.py \"{clip}\" --poses \"{poses}\" --from {from} --port {MotionPort} --video-control-port {ControlPort} --loop") { WorkingDirectory = repo, UseShellExecute = false, CreateNoWindow = true });
            yield return Until(() => _game.Mirror.Live && _game.PlayerOf(0).Seen && _game.PlayerOf(1).Seen, 25f, "they are there");
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("r_real_there");
            for (int round = 0; round < 2; round++)
            {
                typeof(IksGame).GetMethod("Begin", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_game, null);
                float begun = Time.realtimeSinceStartup;
                int last = -1;
                while (Time.realtimeSinceStartup < begun + 32f && _game.Now == IksGame.State.Playing)
                {
                    var run = _game.Run;
                    if (run.Now == IksRun.Stage.Lamps && run.Lamps == 3 && last != run.Number) { last = run.Number; yield return Shot($"r_real_{round}{run.Number}_page"); }
                    if (run.Now == IksRun.Stage.Shown && run.Since > 0.8f && last == run.Number) { last = -2 - run.Number; yield return Shot($"r_real_{round}{run.Number}_photo"); }
                    yield return null;
                }
            }
            if (_game.Now == IksGame.State.Results)
            {
                yield return new WaitForSecondsRealtime(2.8f);
                yield return Shot("r_real_results");
            }
            UnityEngine.Debug.Log($"[Test] real people: {_game.Run.Number} photos in the last run, {_game.Again} taken again");
        }
    }
}
