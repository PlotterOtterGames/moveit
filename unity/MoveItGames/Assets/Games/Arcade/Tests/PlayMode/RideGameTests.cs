using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Arcade.Tests
{
    /// <summary>The ride as it is played: simulated people before a camera through the whole motion pipeline (<see cref="RidePeople"/>), one, two by turns, somebody who walks away; the remote alone.</summary>
    public class RideGameTests
    {
        const int Port = 5024;
        RideGame _game;
        RidePeople _people;
        readonly List<RideNews> _news = new List<RideNews>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");
#endif
            Time.timeScale = 1f;
            AudioListener.volume = 0f;
            RideGame.Autoplay = false;
            _news.Clear();
            SceneManager.LoadScene("Arcade");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<RideGame>();
            Assert.IsNotNull(_game, "the Arcade scene has no RideGame");
            Assert.AreEqual("", _game.Sounds.Missing.Trim(), "sounds missing");
            _game.Forget = true;
            _game.Happened += n => _news.Add(n);
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, Port);
            motion.enabled = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_people != null) Object.Destroy(_people.gameObject);
            if (_game != null) Object.Destroy(_game.gameObject);
            yield return null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            AudioListener.volume = 1f;
            yield return null;
        }

        IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, what); yield return null; }
        }

        void People(params RidePilot.Skill[] who)
        {
            _people = new GameObject("People").AddComponent<RidePeople>();
            _people.Port = Port;
            _people.Game = _game;
            for (int i = 0; i < who.Length; i++) _people.Who.Add(new RidePilot(31 + i, who[i]));
        }

        string Told(int seat)
        {
            var mine = _news.Where(n => n.Seat == seat).ToList();
            return string.Join(", ", Enum.GetValues(typeof(RideNewsKind)).Cast<RideNewsKind>().Select(k => $"{k} {mine.Count(n => n.Kind == k)}"));
        }
        int Count(int seat, params RideNewsKind[] kinds) => _news.Count(n => n.Seat == seat && kinds.Contains(n.Kind));
        float Share(int seat)
        {
            int well = Count(seat, RideNewsKind.Pop, RideNewsKind.Big, RideNewsKind.Under, RideNewsKind.Through), badly = Count(seat, RideNewsKind.Missed, RideNewsKind.Bonk, RideNewsKind.Crash);
            return well + badly == 0 ? 0f : (float)well / (well + badly);
        }

        /// <summary>Both hands up, off it goes; arms get balloons, a duck passes under the bar, the boards' shapes are made: through the camera, with its delay.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator OnePerson_RidesWithTheirArms()
        {
            _game.Choose(3);
            People(RidePilot.Skill.Good);
            yield return Until(() => _game.Current == RideGame.Phase.Riding, 14f, "both hands up start it");
            var pictures = new Dictionary<RideKind, string> { { RideKind.Balloon, "one_balloon" }, { RideKind.Bar, "one_bar" }, { RideKind.Board, "one_board" }, { RideKind.Big, "one_big" } };
            float end = Time.realtimeSinceStartup + 46f;
            while (Time.realtimeSinceStartup < end && _game.Current == RideGame.Phase.Riding)
            {
                var t = RideShow.Coming(_game.Run, 0, 0.9f);
                if (t != null && pictures.TryGetValue(t.Kind, out var name)) { pictures.Remove(t.Kind); yield return RidePicturesTests.Picture(name); }
                yield return null;
            }
            Debug.Log($"[RideTest] one person: {Told(0)}; {Share(0):P0}");
            Assert.Greater(Share(0), 0.85f, Told(0));
            Assert.Greater(Count(0, RideNewsKind.Under), 0, "ducked under a bar");
            Assert.Greater(Count(0, RideNewsKind.Through), 0, "made a shape");
            _game.Skip(738f);
            yield return Until(() => _game.Current == RideGame.Phase.Home, 12f, "home");
            yield return new WaitForSeconds(2.4f);
            yield return RidePicturesTests.Picture("one_home");
        }

        /// <summary>Two of them side by side, seen by turns (15 pictures a second each).</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator TwoPeople_EachTheirOwn()
        {
            _game.Choose(3);
            _game.Players = 2;
            _game.ToTitle();
            People(RidePilot.Skill.Good, RidePilot.Skill.Child);
            yield return new WaitForSeconds(2f);
            yield return RidePicturesTests.Picture("two_title");
            yield return Until(() => _game.Current == RideGame.Phase.Riding, 14f, "both raise their hands");
            Assert.AreEqual(2, _game.Players);
            var pictures = new Dictionary<RideKind, string> { { RideKind.Balloon, "two_balloon" }, { RideKind.Bar, "two_bar" }, { RideKind.Board, "two_board" }, { RideKind.Big, "two_big" } };
            float end = Time.realtimeSinceStartup + 46f;
            while (Time.realtimeSinceStartup < end && _game.Current == RideGame.Phase.Riding)
            {
                var t = RideShow.Coming(_game.Run, 0, 0.5f);
                if (t != null && pictures.TryGetValue(t.Kind, out var name)) { pictures.Remove(t.Kind); yield return RidePicturesTests.Picture(name); }
                yield return null;
            }
            Debug.Log($"[RideTest] two people: {Told(0)}; {Share(0):P0} / {Told(1)}; {Share(1):P0}");
            Assert.Greater(Share(0), 0.80f, Told(0));
            Assert.Greater(Share(1), 0.65f, Told(1));
        }

        /// <summary>Whoever walks out of the picture: the car stands and waits, then goes on.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator SomebodyLeaves_ItWaits()
        {
            People(RidePilot.Skill.Good);
            yield return Until(() => _game.Current == RideGame.Phase.Riding, 14f, "it starts");
            yield return new WaitForSeconds(3f);
            _people.Gone = 0;
            yield return Until(() => _game.Paused, 5f, "it waits");
            yield return new WaitForSeconds(0.6f);
            double at = _game.Run.Clock;
            yield return RidePicturesTests.Picture("one_away");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(at, _game.Run.Clock, 0.001, "the car stands");
            _people.Gone = -1;
            yield return Until(() => !_game.Paused && _game.Run.Clock > at + 0.5, 8f, "it goes on");
        }

        /// <summary>No camera: OK starts it, the arrows take a hand to the next balloon.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator TheRemoteAlone()
        {
            var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var real = InputSystem.devices.Where(d => d is Keyboard && d.enabled).ToList();
            foreach (var d in real) InputSystem.DisableDevice(d);
            var remote = InputSystem.AddDevice<Keyboard>("Test remote");
            try
            {
                IEnumerator Press(Key key)
                {
                    InputSystem.QueueStateEvent(remote, new KeyboardState(key));
                    yield return null; yield return null;
                    InputSystem.QueueStateEvent(remote, new KeyboardState());
                    yield return null;
                }
                yield return new WaitForSeconds(0.5f);
                yield return Press(Key.Enter);
                yield return Until(() => _game.Current == RideGame.Phase.Riding, 3f, "OK starts it");
                float end = Time.realtimeSinceStartup + 24f;
                RideThing last = null;
                while (Time.realtimeSinceStartup < end)
                {
                    var t = RideShow.Coming(_game.Run, 0, 0.30f);
                    if (t != null && t != last)
                    {
                        last = t;
                        yield return Press(t.Kind == RideKind.Bar ? Key.DownArrow : t.Kind == RideKind.Balloon ? t.Side < 0 ? Key.LeftArrow : Key.RightArrow : Key.UpArrow);
                    }
                    yield return null;
                }
                Debug.Log($"[RideTest] the remote: {Told(0)}; {Share(0):P0}");
                Assert.Greater(Share(0), 0.85f, Told(0));
            }
            finally
            {
                InputSystem.RemoveDevice(remote);
                foreach (var d in real) InputSystem.EnableDevice(d);
                InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
                InputSystem.settings.backgroundBehavior = background;
            }
        }
    }
}
