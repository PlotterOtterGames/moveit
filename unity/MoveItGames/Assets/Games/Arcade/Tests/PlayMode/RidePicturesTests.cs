using System.Collections;
using System.IO;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MoveIt.Games.Arcade.Tests
{
    /// <summary>Every screen and every place of the ride, to look at (unity/captures/ride). It rides by itself; nothing is remembered. RIDE_SHOTS=20,104,... other places of the way (m).</summary>
    public class RidePicturesTests
    {
        RideGame _game;
        float _volume;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");
#endif
            Time.timeScale = 1f;
            _volume = AudioListener.volume;
            AudioListener.volume = 0f;
            RideGame.Autoplay = false;
            SceneManager.LoadScene("Arcade");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<RideGame>();
            Assert.IsNotNull(_game, "the Arcade scene has no RideGame");
            _game.Forget = true;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            AudioListener.volume = _volume;
            RideGame.Autoplay = false;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        public static IEnumerator Picture(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/ride"));
            Directory.CreateDirectory(dir);
            float scale = Time.timeScale;
            Time.timeScale = 0f;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null;
            Time.timeScale = scale;
        }

        IEnumerator Until(float s)
        {
            float gone = _game.World.Track.Wrap(s - _game.World.Track.Stand), end = Time.realtimeSinceStartup + 60f;
            while (_game.Run.Gone < gone && Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>The places of a whole ride, one after the other.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator TheWay()
        {
            RideGame.Autoplay = true;
            string shots = System.Environment.GetEnvironmentVariable("RIDE_SHOTS");
            if (string.IsNullOrEmpty(shots)) shots = "16,40,66,84,100,108,128,150,175,198,212,232,250,275,298,316,338,350,362,385,410,435,460,490,520,550,580,610,640,670,700,730,752,772";
            int.TryParse(System.Environment.GetEnvironmentVariable("RIDE_RIDE"), out int ride);
            _game.Choose(ride == 0 ? 5 : ride);
            _game.Players = System.Environment.GetEnvironmentVariable("RIDE_TWO") == "1" ? 2 : 1;
            _game.Go();
            foreach (var q in shots.Split(','))
            {
                float s = float.Parse(q, System.Globalization.CultureInfo.InvariantCulture);
                if (_game.World.Track.Wrap(s - _game.World.Track.Stand) - _game.Run.Gone > 14f) { _game.Skip(s - 9f); yield return null; yield return null; }
                yield return Until(s);
                yield return Picture($"way_{(int)s:000}");
            }
        }

        /// <summary>The four hours: the first four rides, at the same places.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator TheHours()
        {
            RideGame.Autoplay = true;
            for (int ride = 1; ride <= 4; ride++)
            {
                _game.Choose(ride);
                _game.Go();
                foreach (float s in new[] { 111f, 318f, 700f })
                {
                    _game.Skip(s - 4f);
                    yield return null;
                    yield return Until(s);
                    yield return Picture($"hour_{ride}_{(int)s}");
                }
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TitleAndHome()
        {
            yield return new WaitForSeconds(1.6f);
            yield return Picture("title");
            _game.Players = 2;
            _game.ToTitle();
            yield return new WaitForSeconds(1.2f);
            yield return Picture("title_two");
            foreach (int players in new[] { 1, 2 })
            {
                RideGame.Autoplay = true;
                _game.Players = players;
                _game.Choose(players == 1 ? 2 : 4);
                _game.Go();
                _game.Skip(_game.World.Track.Shot - 16f);
                yield return Until(_game.World.Track.Shot + 3f);
                _game.Skip(735f);
                float end = Time.realtimeSinceStartup + 40f;
                while (_game.Current != RideGame.Phase.Home && Time.realtimeSinceStartup < end) yield return null;
                yield return new WaitForSeconds(2.6f);
                yield return Picture(players == 1 ? "home" : "home_two");
            }
        }
    }
}
